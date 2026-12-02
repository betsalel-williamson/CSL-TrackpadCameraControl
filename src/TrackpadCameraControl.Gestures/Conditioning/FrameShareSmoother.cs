using System;

namespace TrackpadCameraControl.Gestures
{
    /// <summary>
    /// Conditioning (any platform). Turns movement that arrives in a few large steps into an
    /// even stream: movement is added as it arrives, and each rendered frame releases a share
    /// of what is still owed. Nothing is lost; the rest is released on a flush. Pure.
    /// </summary>
    public sealed class FrameShareSmoother
    {
        // Left-over movement smaller than this is released in one go.
        private const float FloorPixels = 0.25f;
        private const float FloorPinch = 0.0005f;

        private float _panX;
        private float _panY;
        private float _pinch;

        /// <summary>
        /// The share of what is owed that each frame releases, between 0 and 1. Outside that
        /// range smoothing is off.
        /// </summary>
        public float Share { get; set; }

        public bool Enabled
        {
            get { return Share > 0f && Share < 1f; }
        }

        public bool OwesPan
        {
            get { return _panX != 0f || _panY != 0f; }
        }

        public void Reset()
        {
            _panX = 0f;
            _panY = 0f;
            _pinch = 0f;
        }

        public void AddPan(float dx, float dy)
        {
            _panX += dx;
            _panY += dy;
        }

        public void AddPinch(float pinch)
        {
            _pinch += pinch;
        }

        public void DropPan()
        {
            _panX = 0f;
            _panY = 0f;
        }

        /// <summary>
        /// Releases <paramref name="share"/> of the pinch owed, or failing that of the pan owed
        /// (unless <paramref name="holdPan"/>). Returns false when nothing was released.
        /// </summary>
        public bool Release(float share, bool holdPan, out float dx, out float dy, out float pinch)
        {
            dx = 0f;
            dy = 0f;
            pinch = 0f;
            if (_pinch != 0f)
            {
                pinch = Math.Abs(_pinch) <= FloorPinch ? _pinch : _pinch * share;
                _pinch -= pinch;
                return true;
            }

            if (holdPan || !OwesPan)
            {
                return false;
            }

            bool small = _panX * _panX + _panY * _panY <= FloorPixels * FloorPixels;
            dx = small ? _panX : _panX * share;
            dy = small ? _panY : _panY * share;
            _panX -= dx;
            _panY -= dy;
            return true;
        }
    }
}
