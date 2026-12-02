namespace TrackpadCameraControl.Gestures
{
    /// <summary>
    /// Conditioning (any platform). Keeps the movement of fingers that are resting or lifting
    /// out of a pan. A touchpad reports resting fingers wobbling by a fraction of a pixel, and
    /// fingers shifting a pixel or two as they lift; AppKit rejects both itself. Pure.
    /// </summary>
    public sealed class PanRestFilter
    {
        /// <summary>From rest, pan starts once the fingers have clearly moved this far (pixels).</summary>
        public const float StartPixels = 2f;

        /// <summary>
        /// A start smaller than this (pixels) is not sure: it is held until the fingers keep
        /// moving, and dropped if they lift instead.
        /// </summary>
        public const float SureStartPixels = 6f;

        // Movement short of a start fades, so wobble cannot creep up to it over time.
        private const float PendingKeep = 0.93f;

        // Updates of continued movement that confirm a start that was not sure.
        private const int ConfirmUpdates = 2;

        // Pan goes back to rest after this many updates in a row smaller than RestPixels.
        private const int RestUpdates = 6;
        private const float RestPixels = 0.5f;

        private float _pendingX;
        private float _pendingY;
        private bool _moving;
        private bool _unsure;
        private int _updatesSinceStart;
        private int _quietUpdates;

        /// <summary>The pan started small and the fingers have not yet kept moving.</summary>
        public bool Unsure
        {
            get { return _unsure; }
        }

        public void Reset()
        {
            _pendingX = 0f;
            _pendingY = 0f;
            _moving = false;
            _unsure = false;
            _updatesSinceStart = 0;
            _quietUpdates = 0;
        }

        /// <summary>
        /// One update of pan movement. Returns true when <paramref name="dx"/> /
        /// <paramref name="dy"/> (replaced by what had built up, on a start) should be passed
        /// on. <paramref name="doubtSmallStarts"/>: whether the caller can hold a small start
        /// back. <paramref name="wentToRest"/>: the fingers stopped while a start was still
        /// unsure, so whatever was held for it should be dropped.
        /// </summary>
        public bool Accept(
            ref float dx,
            ref float dy,
            bool coasting,
            bool doubtSmallStarts,
            out bool wentToRest
        )
        {
            wentToRest = false;
            if (!_moving)
            {
                _pendingX = _pendingX * PendingKeep + dx;
                _pendingY = _pendingY * PendingKeep + dy;
                float moved = _pendingX * _pendingX + _pendingY * _pendingY;
                if (moved < StartPixels * StartPixels)
                {
                    return false;
                }

                _moving = true;
                _quietUpdates = 0;
                _updatesSinceStart = 0;
                _unsure = doubtSmallStarts && moved < SureStartPixels * SureStartPixels;
                dx = _pendingX;
                dy = _pendingY;
                _pendingX = 0f;
                _pendingY = 0f;
                return true;
            }

            if (_unsure && ++_updatesSinceStart >= ConfirmUpdates)
            {
                _unsure = false;
            }

            if (!coasting)
            {
                // Fingers that have stopped: back to rest, so their wobble is not a pan.
                bool quiet = dx * dx + dy * dy < RestPixels * RestPixels;
                _quietUpdates = quiet ? _quietUpdates + 1 : 0;
                if (_quietUpdates >= RestUpdates)
                {
                    _moving = false;
                    wentToRest = _unsure;
                    _unsure = false;
                    return false;
                }
            }

            return dx != 0f || dy != 0f;
        }

        /// <summary>
        /// The fingers lifted. Returns true when the pan was still an unsure start: a lift, not
        /// a pan, so whatever was held for it should be dropped.
        /// </summary>
        public bool LiftedWhileUnsure()
        {
            bool unsure = _unsure;
            _unsure = false;
            return unsure;
        }
    }
}
