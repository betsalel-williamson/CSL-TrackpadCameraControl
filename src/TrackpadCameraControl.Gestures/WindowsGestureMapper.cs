using System;

namespace TrackpadCameraControl.Gestures
{
    /// <summary>
    /// Direct Manipulation's report of a touchpad gesture (viewport status + content transform)
    /// → GestureFrame. Windows recognises the pan or pinch; this only turns successive
    /// transforms into deltas. No camera ops. A two-finger twist comes separately, from
    /// Windows' manipulation recogniser, and is passed on once it is clearly a twist.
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

        /// <summary>
        /// Fingers turn a little during any pinch. Rotation is passed on once it has added up
        /// to this much (radians), as AppKit holds back its rotate events until a twist is clear.
        /// </summary>
        public const float RotationStartRadians = 0.14f;

        private bool _active;
        private bool _inertia;
        private bool _pinching;
        private bool _emitted;
        private float _scale = 1f;
        private float _x;
        private float _y;
        private float _rotationTotal;
        private bool _rotating;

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
            _rotationTotal = 0f;
            _rotating = false;
        }

        /// <summary>The recogniser saw two fingers start moving.</summary>
        public void OnRotationBegan()
        {
            _rotationTotal = 0f;
            _rotating = false;
        }

        /// <summary>
        /// The recogniser reports the fingers turned by <paramref name="radians"/> (clockwise
        /// positive) since its last report.
        /// </summary>
        public bool OnRotation(float radians, uint modifiers, out GestureFrame frame)
        {
            frame = default(GestureFrame);
            // Windows has called this gesture a pan, or the fingers have lifted and it coasts.
            if ((_emitted && !_pinching && !_rotating) || _inertia)
            {
                return false;
            }

            _rotationTotal += radians;
            if (!_rotating)
            {
                if (Math.Abs(_rotationTotal) < RotationStartRadians)
                {
                    return false;
                }

                _rotating = true;
            }

            // AppKit's rotation: degrees, counter-clockwise positive.
            float degrees = -radians * (float)(180.0 / Math.PI);
            frame = Frame(NextPhase(), ActiveFingerCount, 0f, 0f, 0f, modifiers);
            frame.rotateDelta = degrees;
            return true;
        }

        /// <summary>
        /// The recogniser saw the fingers lift. Ends the gesture when Direct Manipulation never
        /// took it (a twist with no pan or pinch in it).
        /// </summary>
        public bool OnRotationEnded(uint modifiers, out GestureFrame frame)
        {
            frame = default(GestureFrame);
            _rotationTotal = 0f;
            _rotating = false;
            if (_active || !_emitted)
            {
                return false;
            }

            Reset();
            frame = Frame(GesturePhase.Ended, 0, 0f, 0f, 0f, modifiers);
            return true;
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
