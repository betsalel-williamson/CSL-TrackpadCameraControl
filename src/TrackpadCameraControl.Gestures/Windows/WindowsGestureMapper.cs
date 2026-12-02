using System;

namespace TrackpadCameraControl.Gestures
{
    /// <summary>
    /// Mapping (Windows). What Windows reports of a touchpad gesture → GestureFrame: Direct
    /// Manipulation's viewport status and content transform for pan and pinch, and the
    /// manipulation recogniser's rotation for twist. Successive values become deltas; the
    /// conditioning classes decide what is passed on and when. No camera ops, no native calls.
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

        private enum Owner
        {
            None,
            Pan,
            Pinch,
            Twist,
        }

        private readonly PanRestFilter _rest = new PanRestFilter();
        private readonly FrameShareSmoother _smoother = new FrameShareSmoother();
        private bool _active;
        private bool _inertia;
        private bool _emitted;
        private Owner _owner;
        private float _scale = 1f;
        private float _x;
        private float _y;
        private float _rotationTotal;
        private float _contactSpread;

        /// <summary>
        /// Windows hands over a gesture's movement in a few large steps a second. With a value
        /// between 0 and 1, pan and pinch are not passed on as they arrive: each
        /// <see cref="OnTick"/> releases this share of what is still owed, so the camera
        /// glides through a step instead of jumping. 0 (the default) passes them straight on.
        /// </summary>
        public float Smoothing
        {
            get { return _smoother.Share; }
            set { _smoother.Share = value; }
        }

        /// <summary>Diagnostics: which of pan, pinch and twist has the gesture, if any.</summary>
        internal string OwnerName
        {
            get { return _owner.ToString(); }
        }

        /// <summary>Diagnostics: how far the fingers have turned so far, in radians.</summary>
        internal float RotationTotal
        {
            get { return _rotationTotal; }
        }

        /// <summary>Diagnostics: the recogniser's view of how far the fingers have spread (log).</summary>
        internal float ContactSpread
        {
            get { return _contactSpread; }
        }

        /// <summary>True from the fingers starting a manipulation until it (and any inertia) ends.</summary>
        public bool IsActive
        {
            get { return _active; }
        }

        public void Reset()
        {
            _active = false;
            _inertia = false;
            _emitted = false;
            _owner = Owner.None;
            _scale = 1f;
            _x = 0f;
            _y = 0f;
            _rotationTotal = 0f;
            _contactSpread = 0f;
            _rest.Reset();
            _smoother.Reset();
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

            frame = Frame(GesturePhase.Ended, 0, 0f, 0f, 0f, 0f, modifiers);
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
                // The viewport being put back to its starting view between gestures.
                return false;
            }

            if (_owner == Owner.Twist)
            {
                return false;
            }

            bool scaled = Math.Abs(scale - 1f) > ScaleEpsilon;
            if (_owner == Owner.Pan && scaled)
            {
                // Windows began it as a pan and now reports the fingers spreading or closing.
                _owner = Owner.None;
            }

            if (_owner != Owner.Pinch && scaled)
            {
                if (!PinchTwistRule.PinchTakes(SpreadTravel(), _rotationTotal))
                {
                    return false;
                }

                _owner = Owner.Pinch;
            }

            if (_owner == Owner.Pinch)
            {
                // A zoom moves the offset too (it scales about the fingers), so the offset is
                // not a pan while pinching.
                if (_inertia || scale == lastScale)
                {
                    return false;
                }

                // The change in spread as a fraction of the spread, like AppKit's magnification,
                // taken as a logarithm so that pinching in and out by the same finger travel
                // zooms by the same amount.
                float pinch = (float)Math.Log(scale / lastScale);
                if (_smoother.Enabled)
                {
                    _smoother.DropPan();
                    _smoother.AddPinch(pinch);
                    return false;
                }

                frame = Frame(NextPhase(), ActiveFingerCount, 0f, 0f, pinch, 0f, modifiers);
                return true;
            }

            bool wentToRest;
            bool passed = _rest.Accept(ref dx, ref dy, _inertia, _smoother.Enabled, out wentToRest);
            if (wentToRest)
            {
                _smoother.DropPan();
            }

            if (!passed)
            {
                return false;
            }

            _owner = Owner.Pan;
            if (_smoother.Enabled)
            {
                _smoother.AddPan(dx, dy);
                return false;
            }

            frame = Frame(NextPhase(), ActiveFingerCount, dx, dy, 0f, 0f, modifiers);
            return true;
        }

        /// <summary>
        /// Once per rendered frame while smoothing: releases part of the pan or pinch still owed.
        /// </summary>
        public bool OnTick(uint modifiers, out GestureFrame frame)
        {
            frame = default(GestureFrame);
            if (!_smoother.Enabled || !_active)
            {
                return false;
            }

            return Release(_smoother.Share, _rest.Unsure, modifiers, out frame);
        }

        /// <summary>Releases everything still owed, before the gesture ends.</summary>
        public bool Flush(uint modifiers, out GestureFrame frame)
        {
            frame = default(GestureFrame);
            if (_rest.LiftedWhileUnsure())
            {
                // The fingers lifted straight after a small start from rest: a lift, not a pan.
                _smoother.DropPan();
            }

            return _active && Release(1f, false, modifiers, out frame);
        }

        /// <summary>The recogniser saw two fingers start moving.</summary>
        public void OnRotationBegan()
        {
            _rotationTotal = 0f;
            _contactSpread = 0f;
        }

        /// <summary>
        /// The recogniser reports the fingers turned by <paramref name="radians"/> (clockwise
        /// positive) since its last report.
        /// </summary>
        public bool OnRotation(float radians, uint modifiers, out GestureFrame frame)
        {
            return OnManipulation(radians, 1f, modifiers, out frame);
        }

        /// <summary>
        /// The recogniser reports, since its last report, the fingers turned by
        /// <paramref name="radians"/> (clockwise positive) and their spread changed by the
        /// factor <paramref name="spreadFactor"/>. Both come from the same finger positions at
        /// the same instant, which is what makes them comparable: Direct Manipulation reports
        /// its zoom a frame or more later, and on its own a pinch would look like a twist until
        /// it did.
        /// </summary>
        public bool OnManipulation(
            float radians,
            float spreadFactor,
            uint modifiers,
            out GestureFrame frame
        )
        {
            frame = default(GestureFrame);
            _rotationTotal += radians;
            if (spreadFactor > 0f)
            {
                _contactSpread += (float)Math.Log(spreadFactor);
            }

            // Windows called the gesture a pan, a pinch took it, or it is coasting.
            if (_owner == Owner.Pan || _owner == Owner.Pinch || _inertia)
            {
                return false;
            }

            if (_owner == Owner.None)
            {
                // The recogniser's spread only holds a twist back. It does not make the gesture
                // a pinch: fingers drift apart a little in a pan too, and whether this is a pan
                // or a zoom is Direct Manipulation's call.
                if (!PinchTwistRule.TwistTakes(SpreadTravel(), _rotationTotal))
                {
                    return false;
                }

                _owner = Owner.Twist;
            }

            // AppKit's rotation: degrees, counter-clockwise positive.
            float degrees = -radians * (float)(180.0 / Math.PI);
            frame = Frame(NextPhase(), ActiveFingerCount, 0f, 0f, 0f, degrees, modifiers);
            return true;
        }

        // How far the fingertips have moved apart or together: the larger of what Direct
        // Manipulation and the recogniser each say, since one of them reports later.
        private float SpreadTravel()
        {
            return Math.Max(PinchTwistRule.PinchTravel(_scale), Math.Abs(_contactSpread));
        }

        /// <summary>
        /// The recogniser saw the fingers lift. Ends the gesture when Direct Manipulation never
        /// took it (a twist with no pan or pinch in it).
        /// </summary>
        public bool OnRotationEnded(uint modifiers, out GestureFrame frame)
        {
            frame = default(GestureFrame);
            _rotationTotal = 0f;
            _contactSpread = 0f;
            if (_active || !_emitted)
            {
                return false;
            }

            Reset();
            frame = Frame(GesturePhase.Ended, 0, 0f, 0f, 0f, 0f, modifiers);
            return true;
        }

        private bool Release(float share, bool holdPan, uint modifiers, out GestureFrame frame)
        {
            frame = default(GestureFrame);
            float dx;
            float dy;
            float pinch;
            if (!_smoother.Release(share, holdPan, out dx, out dy, out pinch))
            {
                return false;
            }

            frame = Frame(NextPhase(), ActiveFingerCount, dx, dy, pinch, 0f, modifiers);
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
            float rotate,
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
            frame.rotateDelta = rotate;
            frame.modifiers = modifiers;
            return frame;
        }
    }
}
