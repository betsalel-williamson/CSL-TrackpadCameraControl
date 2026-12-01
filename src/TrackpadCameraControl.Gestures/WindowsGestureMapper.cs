using System;

namespace TrackpadCameraControl.Gestures
{
    /// <summary>
    /// Windows' reports of a touchpad gesture → GestureFrame. Direct Manipulation recognises
    /// the pan or pinch (viewport status + content transform) and Windows' manipulation
    /// recogniser the twist; this turns successive values into deltas and lets one of pinch
    /// and twist own the gesture, as AppKit does before it sends its events. No camera ops.
    /// </summary>
    public sealed class WindowsGestureMapper
    {
        // DIRECTMANIPULATION_STATUS
        public const int StatusRunning = 3;
        public const int StatusInertia = 4;
        public const int StatusReady = 5;

        /// <summary>Direct Manipulation takes two-finger touchpad gestures.</summary>
        public const int ActiveFingerCount = 2;

        /// <summary>
        /// Fingers turn a little during any pinch. A twist owns the gesture once the rotation
        /// has added up to this much (radians) and outweighs the pinch so far.
        /// </summary>
        public const float RotationStartRadians = 0.14f;

        /// <summary>
        /// A pinch owns the gesture once the fingers have moved apart or together by this
        /// fraction of their spread and that outweighs any rotation so far.
        /// </summary>
        public const float PinchStartTravel = 0.03f;

        /// <summary>
        /// Resting fingers wobble by a fraction of a pixel, and one pixel of pan is a visible
        /// step of the camera. From rest, pan starts only once the fingers have clearly moved
        /// this far (pixels); the wobble never adds up to it.
        /// </summary>
        public const float PanStartPixels = 2f;

        /// <summary>
        /// Fingers shift a pixel or two as they lift. A pan that starts from rest with less
        /// than this (pixels) is held until the fingers keep moving, and dropped if they lift
        /// instead. Only while <see cref="Smoothing"/> is on, which is what holds it.
        /// </summary>
        public const float SureStartPixels = 6f;

        // Updates of continued movement that confirm a small start.
        private const int ConfirmUpdates = 2;

        // Movement short of a start fades, so wobble cannot creep up to it over time.
        private const float PendingKeep = 0.93f;

        // Pan goes back to rest after this many updates in a row smaller than RestPixels.
        private const int RestUpdates = 6;
        private const float RestPixels = 0.5f;

        // Left-over movement smaller than this is released in one go.
        private const float BacklogFloorPixels = 0.25f;
        private const float BacklogFloorPinch = 0.0005f;

        private const float ScaleEpsilon = 0.00001f;

        private enum Owner
        {
            None,
            Pan,
            Pinch,
            Twist,
        }

        private bool _active;
        private bool _inertia;
        private bool _emitted;
        private Owner _owner;
        private float _scale = 1f;
        private float _x;
        private float _y;
        private float _pendingX;
        private float _pendingY;
        private bool _panMoving;
        private bool _unconfirmed;
        private int _updatesSinceStart;
        private int _quietUpdates;
        private float _backlogX;
        private float _backlogY;
        private float _backlogPinch;
        private float _rotationTotal;

        /// <summary>
        /// Windows hands over a gesture's movement in a few large steps a second. With a value
        /// between 0 and 1, pan and pinch are not passed on as they arrive: each
        /// <see cref="OnTick"/> releases this fraction of what is still owed, so the camera
        /// glides through a step instead of jumping. 0 (the default) passes them straight on.
        /// </summary>
        public float Smoothing { get; set; }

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
            _pendingX = 0f;
            _pendingY = 0f;
            _panMoving = false;
            _unconfirmed = false;
            _updatesSinceStart = 0;
            _quietUpdates = 0;
            _backlogX = 0f;
            _backlogY = 0f;
            _backlogPinch = 0f;
            _rotationTotal = 0f;
        }

        private bool Smoothed
        {
            get { return Smoothing > 0f && Smoothing < 1f; }
        }

        /// <summary>
        /// Once per rendered frame while smoothing: releases part of the pan or pinch still owed.
        /// </summary>
        public bool OnTick(uint modifiers, out GestureFrame frame)
        {
            frame = default(GestureFrame);
            if (!Smoothed || !_active)
            {
                return false;
            }

            return Release(Smoothing, modifiers, out frame);
        }

        /// <summary>Releases everything still owed, before the gesture ends.</summary>
        public bool Flush(uint modifiers, out GestureFrame frame)
        {
            frame = default(GestureFrame);
            if (_unconfirmed)
            {
                // The fingers lifted straight after a small start from rest: a lift, not a pan.
                _unconfirmed = false;
                _backlogX = 0f;
                _backlogY = 0f;
                return false;
            }

            return _active && Release(1f, modifiers, out frame);
        }

        private bool Release(float share, uint modifiers, out GestureFrame frame)
        {
            frame = default(GestureFrame);
            if (_backlogPinch != 0f)
            {
                float pinch =
                    Math.Abs(_backlogPinch) <= BacklogFloorPinch
                        ? _backlogPinch
                        : _backlogPinch * share;
                _backlogPinch -= pinch;
                frame = Frame(NextPhase(), ActiveFingerCount, 0f, 0f, pinch, 0f, modifiers);
                return true;
            }

            if (_unconfirmed || (_backlogX == 0f && _backlogY == 0f))
            {
                return false;
            }

            bool small =
                _backlogX * _backlogX + _backlogY * _backlogY
                <= BacklogFloorPixels * BacklogFloorPixels;
            float dx = small ? _backlogX : _backlogX * share;
            float dy = small ? _backlogY : _backlogY * share;
            _backlogX -= dx;
            _backlogY -= dy;
            frame = Frame(NextPhase(), ActiveFingerCount, dx, dy, 0f, 0f, modifiers);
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
                // Windows has stopped calling this a pan. It is a pinch once that is clear and
                // the fingers have not turned further than they have spread.
                float travel = PinchTravel();
                if (travel < PinchStartTravel || travel < Math.Abs(_rotationTotal))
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
                if (Smoothed)
                {
                    _backlogX = 0f;
                    _backlogY = 0f;
                    _backlogPinch += pinch;
                    return false;
                }

                frame = Frame(NextPhase(), ActiveFingerCount, 0f, 0f, pinch, 0f, modifiers);
                return true;
            }

            if (!_panMoving)
            {
                _pendingX = _pendingX * PendingKeep + dx;
                _pendingY = _pendingY * PendingKeep + dy;
                if (_pendingX * _pendingX + _pendingY * _pendingY < PanStartPixels * PanStartPixels)
                {
                    return false;
                }

                _panMoving = true;
                _quietUpdates = 0;
                _updatesSinceStart = 0;
                _unconfirmed =
                    Smoothed
                    && _pendingX * _pendingX + _pendingY * _pendingY
                        < SureStartPixels * SureStartPixels;
                dx = _pendingX;
                dy = _pendingY;
                _pendingX = 0f;
                _pendingY = 0f;
            }
            else
            {
                if (_unconfirmed && ++_updatesSinceStart >= ConfirmUpdates)
                {
                    _unconfirmed = false;
                }

                if (!_inertia)
                {
                    // Fingers that have stopped: back to rest, so their wobble is not a pan.
                    bool quiet = dx * dx + dy * dy < RestPixels * RestPixels;
                    _quietUpdates = quiet ? _quietUpdates + 1 : 0;
                    if (_quietUpdates >= RestUpdates)
                    {
                        _panMoving = false;
                        if (_unconfirmed)
                        {
                            _unconfirmed = false;
                            _backlogX = 0f;
                            _backlogY = 0f;
                        }

                        return false;
                    }
                }
            }

            if (dx == 0f && dy == 0f)
            {
                return false;
            }

            _owner = Owner.Pan;
            if (Smoothed)
            {
                _backlogX += dx;
                _backlogY += dy;
                return false;
            }

            frame = Frame(NextPhase(), ActiveFingerCount, dx, dy, 0f, 0f, modifiers);
            return true;
        }

        /// <summary>The recogniser saw two fingers start moving.</summary>
        public void OnRotationBegan()
        {
            _rotationTotal = 0f;
        }

        /// <summary>
        /// The recogniser reports the fingers turned by <paramref name="radians"/> (clockwise
        /// positive) since its last report.
        /// </summary>
        public bool OnRotation(float radians, uint modifiers, out GestureFrame frame)
        {
            frame = default(GestureFrame);
            _rotationTotal += radians;
            // Windows called the gesture a pan, a pinch took it, or it is coasting.
            if (_owner == Owner.Pan || _owner == Owner.Pinch || _inertia)
            {
                return false;
            }

            if (_owner == Owner.None)
            {
                float turned = Math.Abs(_rotationTotal);
                if (turned < RotationStartRadians || turned <= PinchTravel())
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

        /// <summary>
        /// The recogniser saw the fingers lift. Ends the gesture when Direct Manipulation never
        /// took it (a twist with no pan or pinch in it).
        /// </summary>
        public bool OnRotationEnded(uint modifiers, out GestureFrame frame)
        {
            frame = default(GestureFrame);
            _rotationTotal = 0f;
            if (_active || !_emitted)
            {
                return false;
            }

            Reset();
            frame = Frame(GesturePhase.Ended, 0, 0f, 0f, 0f, 0f, modifiers);
            return true;
        }

        // How far the fingertips have moved apart or together so far, as a fraction of their
        // spread: the same measure as an angle in radians is of their travel around each other.
        private float PinchTravel()
        {
            return _scale > 0f ? (float)Math.Abs(Math.Log(_scale)) : 0f;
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
