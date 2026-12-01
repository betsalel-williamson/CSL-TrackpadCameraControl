using System;

namespace TrackpadCameraControl.Gestures
{
    /// <summary>
    /// Direct Manipulation's report of a touchpad gesture (viewport status + content transform)
    /// → GestureFrame. Windows recognises the pan or pinch; this only turns successive
    /// transforms into deltas. No camera ops. Windows reports no touchpad rotate.
    /// </summary>
    public sealed class WindowsGestureMapper
    {
        // DIRECTMANIPULATION_STATUS
        public const int StatusRunning = 3;
        public const int StatusInertia = 4;
        public const int StatusReady = 5;

        /// <summary>Direct Manipulation takes two-finger touchpad gestures.</summary>
        public const int ActiveFingerCount = 2;

        private const float ScaleEpsilon = 0.00001f;

        private bool _active;
        private bool _inertia;
        private bool _pinching;
        private bool _emitted;
        private float _scale = 1f;
        private float _x;
        private float _y;

        /// <summary>True from the fingers starting a manipulation until it (and any inertia) ends.</summary>
        public bool IsActive
        {
            get { return _active; }
        }

        public void Reset()
        {
            _active = false;
            _inertia = false;
            _pinching = false;
            _emitted = false;
            _scale = 1f;
            _x = 0f;
            _y = 0f;
        }

        /// <summary>The viewport changed status. Returns true when a frame should be queued.</summary>
        public bool OnStatus(int current, int previous, uint modifiers, out GestureFrame frame)
        {
            frame = default(GestureFrame);
            if (current == previous)
            {
                return false;
            }

            if (current == StatusRunning)
            {
                _active = true;
                _inertia = false;
                return false;
            }

            if (current == StatusInertia)
            {
                _active = true;
                _inertia = true;
                return false;
            }

            // Ready, disabled or suspended: the manipulation is over.
            bool ended = _active && _emitted;
            Reset();
            if (!ended)
            {
                return false;
            }

            frame = Frame(GesturePhase.Ended, 0, 0f, 0f, 0f, modifiers);
            return true;
        }

        /// <summary>
        /// The content transform changed: <paramref name="scale"/> is the zoom factor since the
        /// manipulation began, <paramref name="x"/> / <paramref name="y"/> the pan offset in pixels.
        /// </summary>
        public bool OnTransform(
            float scale,
            float x,
            float y,
            uint modifiers,
            out GestureFrame frame
        )
        {
            frame = default(GestureFrame);
            if (scale <= 0f)
            {
                return false;
            }

            float lastScale = _scale;
            float dx = x - _x;
            float dy = y - _y;
            _scale = scale;
            _x = x;
            _y = y;

            if (!_active)
            {
                // The viewport being put back to identity between gestures.
                return false;
            }

            if (!_pinching && Math.Abs(scale - 1f) > ScaleEpsilon)
            {
                _pinching = true;
            }

            if (_pinching)
            {
                // A zoom moves the offset too (it scales about the fingers), so the offset is
                // not a pan while pinching.
                if (_inertia || scale == lastScale)
                {
                    return false;
                }

                // AppKit's magnification: the change in spread as a fraction of the spread.
                frame = Frame(
                    NextPhase(),
                    ActiveFingerCount,
                    0f,
                    0f,
                    scale / lastScale - 1f,
                    modifiers
                );
                return true;
            }

            if (dx == 0f && dy == 0f)
            {
                return false;
            }

            frame = Frame(NextPhase(), ActiveFingerCount, dx, dy, 0f, modifiers);
            return true;
        }

        private GesturePhase NextPhase()
        {
            if (_emitted)
            {
                return GesturePhase.Changed;
            }

            _emitted = true;
            return GesturePhase.Began;
        }

        private static GestureFrame Frame(
            GesturePhase phase,
            int fingers,
            float dx,
            float dy,
            float pinch,
            uint modifiers
        )
        {
            GestureFrame frame = new GestureFrame();
            frame.magic = GestureFrame.Magic;
            frame.version = GestureFrame.Version;
            frame.timestampNs = 0;
            frame.fingerCount = fingers;
            frame.phase = (int)phase;
            frame.centroidDeltaX = dx;
            frame.centroidDeltaY = dy;
            frame.pinchScaleDelta = pinch;
            frame.rotateDelta = 0f;
            frame.modifiers = modifiers;
            return frame;
        }
    }
}
