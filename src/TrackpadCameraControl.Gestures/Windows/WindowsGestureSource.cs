using System;
using System.Collections.Generic;

namespace TrackpadCameraControl.Gestures
{
    /// <summary>
    /// Windows touchpad gestures on the game window → GestureFrame. Windows recognises them:
    /// pan and pinch through Direct Manipulation, twist through its manipulation recogniser
    /// fed with the touchpad's contacts. This type only connects the native pieces to the
    /// mapper and queues what comes out. Fail soft when a piece is missing. Optional capture
    /// gate and precise-scroll callback keep game policy out of this type.
    /// </summary>
    public sealed class WindowsGestureSource
        : IGestureSource,
            IFramePumpedSource,
            IDiagnosticSource,
            IDisposable
    {
        // The share of the movement still owed that each rendered frame passes to the camera.
        // Windows hands a gesture over in steps a frame apart or more; without this the camera
        // jumps from step to step.
        private const float FrameShare = 0.4f;

        private const uint TimerMs = 8;

        // Keep collecting this many timer ticks after a gesture so the viewport reset is seen.
        private const int IdleTicksBeforeTimerStops = 30;

        private readonly object _gate = new object();
        private readonly Queue<GestureFrame> _queue = new Queue<GestureFrame>();
        private readonly WindowsGestureMapper _mapper = new WindowsGestureMapper();
        private readonly WindowsGestureTrace _trace = new WindowsGestureTrace();

        private volatile bool _connected;
        private WindowHook _hook;

        // Touched only on the window's own thread.
        private bool _started;
        private DirectManipulationViewport _viewport;
        private TouchpadContactReader _contacts;
        private ManipulationRecognizer _recognizer;
        private bool _contactActive;
        private bool _framePumped;
        private int _idleTicks;
        private float _lastScale = 1f;

        public WindowsGestureSource()
        {
            _mapper.Smoothing = FrameShare;
        }

        /// <summary>When set, a touchpad contact is taken only while this returns true.</summary>
        public Func<bool> ShouldCapture { get; set; }

        /// <summary>True while a touchpad gesture is being handled, false when it ends.</summary>
        public Action<bool> PreciseScrollChanged { get; set; }

        /// <summary>Optional diagnostics sink.</summary>
        public Action<string> Log { get; set; }

        /// <summary>When true, each finished gesture is summarised to <see cref="Log"/>.</summary>
        public bool Verbose
        {
            get { return _trace.Enabled; }
            set { _trace.Enabled = value; }
        }

        /// <summary>The window to watch. Zero (default): this process's Unity window.</summary>
        public IntPtr TargetWindow { get; set; }

        public bool IsConnected
        {
            get { return _connected; }
        }

        public void Connect()
        {
            lock (_gate)
            {
                if (_connected)
                {
                    return;
                }

                try
                {
                    WindowHook hook = new WindowHook(Say);
                    hook.Message = OnMessage;
                    hook.Timer = OnTimer;
                    hook.Removing = OnRemoving;
                    _started = false;
                    _hook = hook;
                    _connected = hook.Install(TargetWindow);
                    if (!_connected)
                    {
                        _hook = null;
                    }
                }
                catch (Exception ex)
                {
                    Say("connect failed: " + ex.Message);
                    _connected = false;
                    _hook = null;
                }
            }
        }

        public void Disconnect()
        {
            WindowHook hook;
            lock (_gate)
            {
                if (!_connected)
                {
                    return;
                }

                _connected = false;
                _queue.Clear();
                hook = _hook;
            }

            try
            {
                // Everything native belongs to the window's thread; the hook takes it down there.
                if (hook != null)
                {
                    hook.Remove();
                }
            }
            catch (Exception ex)
            {
                Say("disconnect failed: " + ex.Message);
            }
        }

        /// <summary>
        /// Collect this frame's gesture movement. Windows timers are served only when the
        /// window has nothing else to do, which during a gesture is a few times a second;
        /// asking once per rendered frame gives the camera an even stream.
        /// </summary>
        public void OnFrame()
        {
            WindowHook hook = _hook;
            if (!_connected || hook == null || !hook.TimerOn)
            {
                return;
            }

            try
            {
                _framePumped = true;
                Collect();
            }
            catch (Exception ex)
            {
                Say("frame collect: " + ex.Message);
            }
        }

        public bool TryDequeue(out GestureFrame frame)
        {
            lock (_gate)
            {
                if (_queue.Count == 0)
                {
                    frame = default(GestureFrame);
                    return false;
                }

                frame = _queue.Dequeue();
                return true;
            }
        }

        public void Dispose()
        {
            Disconnect();
        }

        private bool OnMessage(uint msg, IntPtr wParam, IntPtr lParam, out IntPtr result)
        {
            result = IntPtr.Zero;
            if (!_connected)
            {
                return false;
            }

            if (!_started)
            {
                _started = true;
                Start();
            }

            if (_trace.Enabled && msg >= 0x0200 && msg <= 0x0205)
            {
                TraceMouse(msg);
            }

            if (msg == WindowHook.WmInput && _contacts != null)
            {
                if (_contacts.OnRawInput(lParam, Capturing()))
                {
                    // A touchpad report this source asked for: the game has no use for it.
                    result = _hook.Default(msg, wParam, lParam);
                    return true;
                }
            }
            else if (msg == WindowHook.DmPointerHitTest)
            {
                OnPointerHitTest((uint)(wParam.ToInt64() & 0xFFFF));
            }

            return false;
        }

        private int _dragMoves;
        private int _dragContacts;

        // Dev trace: whether a button press reaches the window, how far the pointer moved while
        // it was down, and how many touchpad contacts this source took meanwhile.
        private void TraceMouse(uint msg)
        {
            if (msg == 0x0200)
            {
                _dragMoves++;
            }
            else if (msg == 0x0201 || msg == 0x0204)
            {
                _dragMoves = 0;
                _dragContacts = 0;
                Say("mouse: button down");
            }
            else if (msg == 0x0202 || msg == 0x0205)
            {
                Say(
                    "mouse: button up after "
                        + _dragMoves
                        + " moves, contacts taken "
                        + _dragContacts
                );
            }
        }

        private void OnTimer()
        {
            if (!_connected)
            {
                return;
            }

            // The timer only collects movement for a host that never calls OnFrame.
            if (!_framePumped)
            {
                Collect();
            }

            if (!_contactActive && ++_idleTicks >= IdleTicksBeforeTimerStops)
            {
                _hook.StopTimer();
            }
        }

        // On the window's own thread, at its first message after connecting.
        private void Start()
        {
            DirectManipulationViewport viewport = new DirectManipulationViewport(_hook.Window, Say);
            viewport.StatusChanged = OnStatus;
            viewport.Transformed = OnTransform;
            if (!viewport.Start())
            {
                return;
            }

            _viewport = viewport;
            Say("Direct Manipulation ready");
            if (_trace.Enabled)
            {
                System.Threading.Thread thread = System.Threading.Thread.CurrentThread;
                Say(
                    "threads: window messages on thread "
                        + thread.ManagedThreadId
                        + " ("
                        + (thread.Name ?? "unnamed")
                        + ")"
                );
            }
            StartTwist();
        }

        private void StartTwist()
        {
            ManipulationRecognizer recognizer = new ManipulationRecognizer(_hook.Window, Say);
            recognizer.Began = _mapper.OnRotationBegan;
            recognizer.Moved = delegate(float radians, float spreadFactor)
            {
                GestureFrame frame;
                if (
                    _mapper.OnManipulation(
                        radians,
                        spreadFactor,
                        WindowsKeys.Modifiers(),
                        out frame
                    )
                )
                {
                    Pass(frame);
                }

                _trace.Contest(
                    _lastScale,
                    _mapper.ContactSpread,
                    _mapper.RotationTotal,
                    _mapper.OwnerName
                );
            };
            recognizer.Ended = delegate
            {
                GestureFrame frame;
                if (_mapper.OnRotationEnded(WindowsKeys.Modifiers(), out frame))
                {
                    Enqueue(frame);
                    _trace.Finish(Say);
                }
            };
            if (!recognizer.Start())
            {
                return;
            }

            TouchpadContactReader contacts = new TouchpadContactReader(_hook.Window, Say);
            contacts.Reported = recognizer.Process;
            if (!contacts.Start())
            {
                Say("touchpad raw input not available");
                recognizer.Stop();
                return;
            }

            _recognizer = recognizer;
            _contacts = contacts;
            Say("twist ready");
        }

        private void OnPointerHitTest(uint pointerId)
        {
            if (_viewport == null || !Capturing() || !_viewport.TakeTouchpadContact(pointerId))
            {
                return;
            }

            _dragContacts++;
            _contactActive = true;
            _idleTicks = 0;
            _hook.StartTimer(TimerMs);
        }

        // Has Direct Manipulation report, then releases this frame's share to the camera.
        private void Collect()
        {
            if (_viewport == null)
            {
                return;
            }

            _viewport.Update();
            GestureFrame frame;
            if (_mapper.OnTick(WindowsKeys.Modifiers(), out frame))
            {
                Pass(frame);
            }
        }

        private void OnStatus(int current, int previous)
        {
            if (!_contactActive)
            {
                // Not a touchpad gesture: the viewport being put back to its starting view.
                return;
            }

            bool wasActive = _mapper.IsActive;
            if (current == WindowsGestureMapper.StatusInertia)
            {
                _trace.Coasting();
            }

            uint modifiers = WindowsKeys.Modifiers();
            GestureFrame frame;
            bool ending =
                current != WindowsGestureMapper.StatusRunning
                && current != WindowsGestureMapper.StatusInertia;
            if (ending && _mapper.Flush(modifiers, out frame))
            {
                Pass(frame);
            }

            if (_mapper.OnStatus(current, previous, modifiers, out frame))
            {
                Enqueue(frame);
            }

            if (wasActive && !_mapper.IsActive)
            {
                _trace.Finish(Say);
            }

            if (_mapper.IsActive != wasActive)
            {
                Action<bool> precise = PreciseScrollChanged;
                if (precise != null)
                {
                    precise(_mapper.IsActive);
                }
            }

            if (current == WindowsGestureMapper.StatusReady)
            {
                _contactActive = false;
                _idleTicks = 0;
                if (wasActive)
                {
                    _viewport.Park();
                }
            }
        }

        private void OnTransform(float scale, float x, float y)
        {
            _lastScale = scale;
            GestureFrame frame;
            bool passed = _mapper.OnTransform(scale, x, y, WindowsKeys.Modifiers(), out frame);
            _trace.Reported(x, y, _contactActive, passed, frame);
            _trace.Contest(scale, _mapper.ContactSpread, _mapper.RotationTotal, _mapper.OwnerName);
            if (passed)
            {
                Pass(frame);
            }
        }

        // On the window's own thread, as the hook comes off.
        private void OnRemoving()
        {
            _contactActive = false;
            if (_contacts != null)
            {
                _contacts.Stop();
                _contacts = null;
            }

            if (_recognizer != null)
            {
                _recognizer.Stop();
                _recognizer = null;
            }

            if (_viewport != null)
            {
                _viewport.Stop();
                _viewport = null;
            }

            _mapper.Reset();
            Action<bool> precise = PreciseScrollChanged;
            if (precise != null)
            {
                precise(false);
            }
        }

        private bool Capturing()
        {
            Func<bool> gate = ShouldCapture;
            return gate == null || gate();
        }

        private void Pass(GestureFrame frame)
        {
            Enqueue(frame);
            _trace.Passed(frame);
        }

        private void Enqueue(GestureFrame frame)
        {
            lock (_gate)
            {
                if (_connected && _queue.Count < 64)
                {
                    _queue.Enqueue(frame);
                }
            }
        }

        private void Say(string line)
        {
            Action<string> log = Log;
            if (log == null)
            {
                return;
            }

            try
            {
                log(line);
            }
            catch (Exception)
            {
                // diagnostics only: a failing log sink must not stop capture
            }
        }
    }
}
