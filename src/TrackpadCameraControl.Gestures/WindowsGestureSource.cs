using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace TrackpadCameraControl.Gestures
{
    /// <summary>
    /// In-process Direct Manipulation on the game window → GestureFrame. Windows recognises
    /// touchpad pan and pinch; when it asks who takes a touchpad contact (DM_POINTERHITTEST)
    /// this hands the contact to a Direct Manipulation viewport and reads the transform it
    /// reports. Fail soft when Direct Manipulation is missing. Optional capture gate and
    /// precise-scroll callback keep game policy out of this type.
    /// </summary>
    public sealed class WindowsGestureSource : IGestureSource, IFramePumpedSource, IDisposable
    {
        private const int GwlpWndProc = -4;
        private const uint WmInput = 0x00FF;
        private const uint WmTimer = 0x0113;
        private const uint DmPointerHitTest = 0x0250;
        private const uint PtTouchpad = 5;
        private const uint SmtoAbortIfHung = 0x0002;

        private const int VkShift = 0x10;
        private const int VkControl = 0x11;
        private const int VkMenu = 0x12;
        private const int VkLWin = 0x5B;
        private const int VkRWin = 0x5C;

        // DIRECTMANIPULATION_CONFIGURATION: interaction, translation x/y, scaling,
        // translation inertia. No rails: a camera pan is free in both axes at once.
        private const int Configuration = 0x1 | 0x2 | 0x4 | 0x10 | 0x20;
        private const int ViewportOptionsManualUpdate = 0x2;
        private const float ViewportSize = 1000f;

        // The content is made far larger than the viewport and the view parked at its centre,
        // so a pan never reaches an edge: at an edge Direct Manipulation resists the fingers
        // and ends inertia at once.
        private const int ContentExtent = 200000;
        private const float ViewOrigin = (ContentExtent - ViewportSize) / 2f;

        private static readonly UIntPtr TimerId = (UIntPtr)0x7CC1u;
        private const uint TimerMs = 8;

        // Keep pumping this many ticks after a gesture so the viewport reset is processed.
        private const int IdleTicksBeforeTimerStops = 30;

        private static Guid ClsidManager = new Guid("54E211B6-3650-4F75-8334-FA359598E1C5");
        private static Guid IidManager = new Guid("FBF5D3B4-70C7-4163-9322-5A6F660D6FBC");
        private static Guid IidUpdateManager = new Guid("B0AE62FD-BE34-46E7-9CAA-D361FACBB9CC");
        private static Guid IidViewport = new Guid("28B85A3D-60A0-48BD-9BA1-5CE8D9EA3A6D");
        private static Guid IidContent = new Guid("B89962CB-3D89-442B-BB58-5098FA0F9F16");
        private static readonly Guid IidViewportEventHandler = new Guid(
            "952121DA-D69F-45F9-B0F9-F23944321A6D"
        );
        private static readonly Guid IidUnknown = new Guid("00000000-0000-0000-C000-000000000046");

        private readonly object _gate = new object();
        private readonly Queue<GestureFrame> _queue = new Queue<GestureFrame>();

        // The share of the movement still owed that each rendered frame passes to the camera.
        // Windows hands a gesture over in steps a frame apart or more; without this the camera
        // jumps from step to step.
        private const float FrameShare = 0.4f;

        private readonly WindowsGestureMapper _mapper = CreateMapper();

        private volatile bool _connected;
        private IntPtr _hwnd;
        private IntPtr _originalWndProc;
        private IntPtr _ourWndProcPtr;
        private WndProcDelegate _wndProc;
        private uint _teardownMessage;

        // Touched only on the window's own thread.
        private bool _dmTried;
        private IntPtr _manager;
        private IntPtr _updateManager;
        private IntPtr _viewport;
        private IntPtr _handler;
        private IntPtr _handlerVtable;
        private IntPtr _transformBuffer;
        private uint _handlerCookie;
        private bool _timerOn;
        private bool _contactActive;
        private bool _roomy;
        private bool _framePumped;
        private WindowsTouchpadRotation _rotation;
        private int _idleTicks;

        // Totals for the gesture in progress, for the Verbose summary.
        private float _sumX;
        private float _sumY;
        private float _sumPinch;
        private float _sumRotate;
        private float _inertiaPan;

        // The last updates of the gesture in progress, for the Verbose trace.
        private const int TraceLength = 140;
        private readonly Queue<string> _trace = new Queue<string>();
        private float _rawX;
        private float _rawY;
        private readonly System.Diagnostics.Stopwatch _traceClock =
            new System.Diagnostics.Stopwatch();
        private int _frames;
        private int _inertiaFrames;
        private bool _sawInertia;
        private QueryInterfaceDelegate _qi;
        private RefCountDelegate _addRef;
        private RefCountDelegate _release;
        private StatusChangedDelegate _onStatus;
        private ViewportUpdatedDelegate _onViewportUpdated;
        private ContentUpdatedDelegate _onContentUpdated;

        /// <summary>When set, a touchpad contact is taken only while this returns true.</summary>
        public Func<bool> ShouldCapture { get; set; }

        /// <summary>True while a touchpad gesture is being handled, false when it ends.</summary>
        public Action<bool> PreciseScrollChanged { get; set; }

        /// <summary>Optional diagnostics sink.</summary>
        public Action<string> Log { get; set; }

        /// <summary>When true, each finished gesture is summarised to <see cref="Log"/>.</summary>
        public bool Verbose { get; set; }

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
                    IntPtr hwnd = TargetWindow != IntPtr.Zero ? TargetWindow : FindUnityWindow();
                    if (hwnd == IntPtr.Zero)
                    {
                        return;
                    }

                    _teardownMessage = RegisterWindowMessageW("TrackpadCameraControl.Teardown");
                    _wndProc = WndProc;
                    _ourWndProcPtr = Marshal.GetFunctionPointerForDelegate(_wndProc);
                    _hwnd = hwnd;
                    _dmTried = false;
                    _originalWndProc = SetWindowLongPtrW(hwnd, GwlpWndProc, _ourWndProcPtr);
                    if (_originalWndProc == IntPtr.Zero)
                    {
                        _hwnd = IntPtr.Zero;
                        return;
                    }

                    _connected = true;
                }
                catch (Exception ex)
                {
                    Say("connect failed: " + ex.Message);
                    _connected = false;
                }
            }
        }

        public void Disconnect()
        {
            IntPtr hwnd;
            lock (_gate)
            {
                if (!_connected)
                {
                    return;
                }

                _connected = false;
                _queue.Clear();
                hwnd = _hwnd;
            }

            try
            {
                // Direct Manipulation and the window procedure belong to the window's thread.
                IntPtr result;
                SendMessageTimeoutW(
                    hwnd,
                    _teardownMessage,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    SmtoAbortIfHung,
                    1000,
                    out result
                );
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
            if (!_connected || !_timerOn)
            {
                return;
            }

            try
            {
                _framePumped = true;
                Pump();
                Tick();
            }
            catch (Exception ex)
            {
                Say("frame pump: " + ex.Message);
            }
        }

        // Releases this frame's share of the movement still owed to the camera.
        private void Tick()
        {
            GestureFrame frame;
            if (_mapper.OnTick(Modifiers(), out frame))
            {
                Pass(frame);
            }
        }

        private void Pass(GestureFrame frame)
        {
            Enqueue(frame);
            _frames++;
            _sumX += frame.centroidDeltaX;
            _sumY += frame.centroidDeltaY;
            _sumPinch += frame.pinchScaleDelta;
            if (_sawInertia)
            {
                _inertiaFrames++;
                _inertiaPan += Math.Abs(frame.centroidDeltaX) + Math.Abs(frame.centroidDeltaY);
            }
        }

        private static WindowsGestureMapper CreateMapper()
        {
            WindowsGestureMapper mapper = new WindowsGestureMapper();
            mapper.Smoothing = FrameShare;
            return mapper;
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
            catch
            {
                // diagnostics only
            }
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

        private IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            IntPtr original = _originalWndProc;
            try
            {
                if (msg == _teardownMessage && _teardownMessage != 0)
                {
                    Teardown();
                    return IntPtr.Zero;
                }

                if (_connected)
                {
                    if (!_dmTried)
                    {
                        _dmTried = true;
                        StartDirectManipulation();
                    }

                    if (msg == WmInput && _rotation != null)
                    {
                        Func<bool> gate = ShouldCapture;
                        if (_rotation.OnRawInput(lParam, gate == null || gate()))
                        {
                            // A touchpad report this source asked for: the game has no use for it.
                            return DefWindowProcW(hwnd, msg, wParam, lParam);
                        }
                    }
                    else if (msg == DmPointerHitTest)
                    {
                        OnPointerHitTest((uint)(wParam.ToInt64() & 0xFFFF));
                    }
                    else if (msg == WmTimer && wParam == (IntPtr)(long)TimerId.ToUInt64())
                    {
                        // The timer only collects movement for a host that never calls OnFrame.
                        if (!_framePumped)
                        {
                            Pump();
                            Tick();
                        }

                        if (!_contactActive && ++_idleTicks >= IdleTicksBeforeTimerStops)
                        {
                            StopTimer();
                        }

                        return IntPtr.Zero;
                    }
                }
            }
            catch (Exception ex)
            {
                Say("window procedure: " + ex.Message);
            }

            return CallWindowProcW(original, hwnd, msg, wParam, lParam);
        }

        private void OnPointerHitTest(uint pointerId)
        {
            if (_viewport == IntPtr.Zero)
            {
                return;
            }

            uint type;
            if (!GetPointerType(pointerId, out type) || type != PtTouchpad)
            {
                return;
            }

            Func<bool> gate = ShouldCapture;
            if (gate != null && !gate())
            {
                return;
            }

            int hr = Vt<ThisUInt>(_viewport, 5)(_viewport, pointerId); // SetContact
            if (hr < 0)
            {
                Say("SetContact failed 0x" + hr.ToString("X8"));
                return;
            }

            _contactActive = true;
            _idleTicks = 0;
            if (!_timerOn)
            {
                _timerOn = SetTimer(_hwnd, TimerId, TimerMs, IntPtr.Zero) != UIntPtr.Zero;
            }
        }

        private void Pump()
        {
            if (_updateManager != IntPtr.Zero)
            {
                Vt<ThisPtr>(_updateManager, 5)(_updateManager, IntPtr.Zero); // Update
            }
        }

        private void StopTimer()
        {
            if (_timerOn)
            {
                KillTimer(_hwnd, TimerId);
                _timerOn = false;
            }
        }

        private void StartDirectManipulation()
        {
            try
            {
                CoInitializeEx(IntPtr.Zero, 0x2); // apartment threaded; fine if already set
                int hr = CoCreateInstance(
                    ref ClsidManager,
                    IntPtr.Zero,
                    1,
                    ref IidManager,
                    out _manager
                );
                if (hr < 0 || _manager == IntPtr.Zero)
                {
                    Say("Direct Manipulation unavailable 0x" + hr.ToString("X8"));
                    return;
                }

                hr = Vt<GetUpdateManagerDelegate>(_manager, 7)(
                    _manager,
                    ref IidUpdateManager,
                    out _updateManager
                );
                Check(hr, "GetUpdateManager");
                hr = Vt<CreateViewportDelegate>(_manager, 8)(
                    _manager,
                    IntPtr.Zero,
                    _hwnd,
                    ref IidViewport,
                    out _viewport
                );
                Check(hr, "CreateViewport");
                Check(
                    Vt<ThisInt>(_viewport, 22)(_viewport, Configuration),
                    "ActivateConfiguration"
                );
                Check(
                    Vt<ThisInt>(_viewport, 19)(_viewport, ViewportOptionsManualUpdate),
                    "SetViewportOptions"
                );

                BuildHandler();
                Check(
                    Vt<AddEventHandlerDelegate>(_viewport, 25)(
                        _viewport,
                        _hwnd,
                        _handler,
                        out _handlerCookie
                    ),
                    "AddEventHandler"
                );

                Rect rect = new Rect();
                rect.right = (int)ViewportSize;
                rect.bottom = (int)ViewportSize;
                Check(Vt<SetRectDelegate>(_viewport, 12)(_viewport, ref rect), "SetViewportRect");
                bool roomy = GiveContentRoom();
                Check(Vt<ThisPtr>(_manager, 3)(_manager, _hwnd), "Activate");
                Check(Vt<ThisOnly>(_viewport, 3)(_viewport), "Enable");
                if (roomy)
                {
                    ParkView();
                }

                Pump();
                _transformBuffer = Marshal.AllocHGlobal(6 * sizeof(float));
                Say("Direct Manipulation ready");
                StartRotation();
            }
            catch (Exception ex)
            {
                Say("Direct Manipulation setup failed: " + ex.Message);
                ReleaseDirectManipulation();
            }
        }

        private void StartRotation()
        {
            WindowsTouchpadRotation rotation = new WindowsTouchpadRotation(_hwnd, Say);
            rotation.Began = _mapper.OnRotationBegan;
            rotation.Rotated = delegate(float radians)
            {
                GestureFrame frame;
                if (_mapper.OnRotation(radians, Modifiers(), out frame))
                {
                    Enqueue(frame);
                    _frames++;
                    _sumRotate += frame.rotateDelta;
                }
            };
            rotation.Ended = delegate
            {
                GestureFrame frame;
                if (_mapper.OnRotationEnded(Modifiers(), out frame))
                {
                    Enqueue(frame);
                    Summarise();
                }
            };
            if (rotation.Start())
            {
                _rotation = rotation;
                Say("twist ready");
            }
        }

        private bool GiveContentRoom()
        {
            IntPtr content;
            int hr = Vt<GetUpdateManagerDelegate>(_viewport, 16)(
                _viewport,
                ref IidContent,
                out content
            ); // GetPrimaryContent
            if (hr < 0 || content == IntPtr.Zero)
            {
                Say("GetPrimaryContent failed 0x" + hr.ToString("X8"));
                return false;
            }

            Rect rect = new Rect();
            rect.right = ContentExtent;
            rect.bottom = ContentExtent;
            hr = Vt<SetRectDelegate>(content, 4)(content, ref rect); // SetContentRect
            Marshal.Release(content);
            if (hr < 0)
            {
                Say("SetContentRect failed 0x" + hr.ToString("X8"));
                return false;
            }

            _roomy = true;
            return true;
        }

        // Back to the starting view, so the next gesture begins from a known transform.
        private void ParkView()
        {
            float origin = _roomy ? ViewOrigin : 0f;
            Vt<ZoomToRectDelegate>(_viewport, 13)(
                _viewport,
                origin,
                origin,
                origin + ViewportSize,
                origin + ViewportSize,
                0
            );
        }

        private static void Check(int hr, string what)
        {
            if (hr < 0)
            {
                throw new InvalidOperationException(what + " 0x" + hr.ToString("X8"));
            }
        }

        private void Teardown()
        {
            StopTimer();
            _contactActive = false;
            if (_rotation != null)
            {
                _rotation.Stop();
                _rotation = null;
            }

            ReleaseDirectManipulation();
            // Put the window procedure back only if nobody subclassed the window after us.
            if (_hwnd != IntPtr.Zero && GetWindowLongPtrW(_hwnd, GwlpWndProc) == _ourWndProcPtr)
            {
                SetWindowLongPtrW(_hwnd, GwlpWndProc, _originalWndProc);
            }

            _mapper.Reset();
            Action<bool> precise = PreciseScrollChanged;
            if (precise != null)
            {
                precise(false);
            }
        }

        private void ReleaseDirectManipulation()
        {
            try
            {
                if (_viewport != IntPtr.Zero)
                {
                    Vt<ThisOnly>(_viewport, 29)(_viewport); // Stop
                    if (_handlerCookie != 0)
                    {
                        Vt<ThisUInt>(_viewport, 26)(_viewport, _handlerCookie); // RemoveEventHandler
                    }

                    Vt<ThisOnly>(_viewport, 30)(_viewport); // Abandon
                    Marshal.Release(_viewport);
                }

                if (_manager != IntPtr.Zero)
                {
                    Vt<ThisPtr>(_manager, 4)(_manager, _hwnd); // Deactivate
                }

                if (_updateManager != IntPtr.Zero)
                {
                    Marshal.Release(_updateManager);
                }

                if (_manager != IntPtr.Zero)
                {
                    Marshal.Release(_manager);
                }
            }
            catch (Exception ex)
            {
                Say("Direct Manipulation release: " + ex.Message);
            }

            _viewport = IntPtr.Zero;
            _updateManager = IntPtr.Zero;
            _manager = IntPtr.Zero;
            _handlerCookie = 0;
            if (_transformBuffer != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(_transformBuffer);
                _transformBuffer = IntPtr.Zero;
            }

            // The handler object and its vtable are left allocated: Windows may still hold them.
        }

        // IDirectManipulationViewportEventHandler, built by hand so no COM interop is needed.
        private void BuildHandler()
        {
            _qi = HandlerQueryInterface;
            _addRef = HandlerRefCount;
            _release = HandlerRefCount;
            _onStatus = HandlerStatusChanged;
            _onViewportUpdated = HandlerViewportUpdated;
            _onContentUpdated = HandlerContentUpdated;

            _handlerVtable = Marshal.AllocHGlobal(6 * IntPtr.Size);
            Marshal.WriteIntPtr(_handlerVtable, 0, Marshal.GetFunctionPointerForDelegate(_qi));
            Marshal.WriteIntPtr(
                _handlerVtable,
                IntPtr.Size,
                Marshal.GetFunctionPointerForDelegate(_addRef)
            );
            Marshal.WriteIntPtr(
                _handlerVtable,
                2 * IntPtr.Size,
                Marshal.GetFunctionPointerForDelegate(_release)
            );
            Marshal.WriteIntPtr(
                _handlerVtable,
                3 * IntPtr.Size,
                Marshal.GetFunctionPointerForDelegate(_onStatus)
            );
            Marshal.WriteIntPtr(
                _handlerVtable,
                4 * IntPtr.Size,
                Marshal.GetFunctionPointerForDelegate(_onViewportUpdated)
            );
            Marshal.WriteIntPtr(
                _handlerVtable,
                5 * IntPtr.Size,
                Marshal.GetFunctionPointerForDelegate(_onContentUpdated)
            );
            _handler = Marshal.AllocHGlobal(IntPtr.Size);
            Marshal.WriteIntPtr(_handler, _handlerVtable);
        }

        private int HandlerQueryInterface(IntPtr self, IntPtr riid, IntPtr ppv)
        {
            try
            {
                Guid iid = (Guid)Marshal.PtrToStructure(riid, typeof(Guid));
                if (iid == IidUnknown || iid == IidViewportEventHandler)
                {
                    Marshal.WriteIntPtr(ppv, self);
                    return 0;
                }

                Marshal.WriteIntPtr(ppv, IntPtr.Zero);
            }
            catch
            {
                // fall through
            }

            return unchecked((int)0x80004002); // E_NOINTERFACE
        }

        private static uint HandlerRefCount(IntPtr self)
        {
            return 1; // lives as long as the process
        }

        private int HandlerStatusChanged(IntPtr self, IntPtr viewport, int current, int previous)
        {
            try
            {
                if (!_contactActive)
                {
                    // Not a touchpad gesture: the viewport being put back to identity.
                    return 0;
                }

                bool wasActive = _mapper.IsActive;
                if (current == WindowsGestureMapper.StatusInertia)
                {
                    _sawInertia = true;
                }

                GestureFrame frame;
                bool ending =
                    current != WindowsGestureMapper.StatusRunning
                    && current != WindowsGestureMapper.StatusInertia;
                if (ending && _mapper.Flush(Modifiers(), out frame))
                {
                    Pass(frame);
                }

                if (_mapper.OnStatus(current, previous, Modifiers(), out frame))
                {
                    Enqueue(frame);
                }

                if (wasActive && !_mapper.IsActive)
                {
                    Summarise();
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
                }

                if (current == WindowsGestureMapper.StatusReady && wasActive)
                {
                    ParkView();
                }
            }
            catch (Exception ex)
            {
                Say("status changed: " + ex.Message);
            }

            return 0;
        }

        private void Summarise()
        {
            if (Verbose && _frames > 0)
            {
                Say(
                    "gesture: frames="
                        + _frames
                        + " inertia="
                        + _inertiaFrames
                        + "("
                        + _inertiaPan.ToString("F0")
                        + "px)"
                        + " pan="
                        + _sumX.ToString("F0")
                        + ","
                        + _sumY.ToString("F0")
                        + " pinch="
                        + _sumPinch.ToString("F3")
                        + " rotate="
                        + _sumRotate.ToString("F0")
                );
            }

            if (Verbose && _trace.Count > 0)
            {
                Say("trace (ms:reported>passed): " + string.Join(" ", _trace.ToArray()));
            }

            _trace.Clear();
            _sumX = 0f;
            _sumY = 0f;
            _sumPinch = 0f;
            _sumRotate = 0f;
            _inertiaPan = 0f;
            _frames = 0;
            _inertiaFrames = 0;
            _sawInertia = false;
        }

        private static int HandlerViewportUpdated(IntPtr self, IntPtr viewport)
        {
            return 0;
        }

        private int HandlerContentUpdated(IntPtr self, IntPtr viewport, IntPtr content)
        {
            try
            {
                if (content == IntPtr.Zero || _transformBuffer == IntPtr.Zero)
                {
                    return 0;
                }

                // GetContentTransform: [scale, 0, 0, scale, x, y]
                int hr = Vt<GetTransformDelegate>(content, 9)(content, _transformBuffer, 6);
                if (hr < 0)
                {
                    return 0;
                }

                float[] m = new float[6];
                Marshal.Copy(_transformBuffer, m, 0, 6);
                GestureFrame frame;
                bool passed = _mapper.OnTransform(m[0], m[4], m[5], Modifiers(), out frame);
                if (Verbose && _contactActive)
                {
                    // What Windows reported since its last update, and after ">" what was
                    // passed on to the camera (nothing when held back).
                    string entry =
                        _traceClock.ElapsedMilliseconds
                        + ":"
                        + (m[4] - _rawX).ToString("F2")
                        + ","
                        + (m[5] - _rawY).ToString("F2")
                        + (
                            passed
                                ? ">"
                                    + frame.centroidDeltaX.ToString("F1")
                                    + ","
                                    + frame.centroidDeltaY.ToString("F1")
                                : ""
                        );
                    if (_trace.Count >= TraceLength)
                    {
                        _trace.Dequeue();
                    }

                    _trace.Enqueue(entry);
                    _traceClock.Reset();
                    _traceClock.Start();
                }

                _rawX = m[4];
                _rawY = m[5];
                if (passed)
                {
                    Pass(frame);
                }
            }
            catch (Exception ex)
            {
                Say("content updated: " + ex.Message);
            }

            return 0;
        }

        private static uint Modifiers()
        {
            uint mods = 0;
            if (GetKeyState(VkMenu) < 0)
            {
                mods |= (uint)GestureModifiers.Option;
            }

            if (GetKeyState(VkShift) < 0)
            {
                mods |= (uint)GestureModifiers.Shift;
            }

            if (GetKeyState(VkControl) < 0)
            {
                mods |= (uint)GestureModifiers.Control;
            }

            if (GetKeyState(VkLWin) < 0 || GetKeyState(VkRWin) < 0)
            {
                mods |= (uint)GestureModifiers.Command;
            }

            return mods;
        }

        private static IntPtr FindUnityWindow()
        {
            uint pid = GetCurrentProcessId();
            IntPtr found = IntPtr.Zero;
            EnumWindowsDelegate each = delegate(IntPtr hwnd, IntPtr unused)
            {
                uint owner;
                GetWindowThreadProcessId(hwnd, out owner);
                if (owner != pid)
                {
                    return true;
                }

                StringBuilder name = new StringBuilder(64);
                GetClassNameW(hwnd, name, name.Capacity);
                if (name.ToString() == "UnityWndClass")
                {
                    found = hwnd;
                    return false;
                }

                return true;
            };
            EnumWindows(each, IntPtr.Zero);
            GC.KeepAlive(each);
            return found;
        }

        private static T Vt<T>(IntPtr comObject, int slot)
            where T : class
        {
            IntPtr vtable = Marshal.ReadIntPtr(comObject);
            IntPtr fn = Marshal.ReadIntPtr(vtable, slot * IntPtr.Size);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(fn, typeof(T));
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect
        {
            public int left;
            public int top;
            public int right;
            public int bottom;
        }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate IntPtr WndProcDelegate(
            IntPtr hwnd,
            uint msg,
            IntPtr wParam,
            IntPtr lParam
        );

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate bool EnumWindowsDelegate(IntPtr hwnd, IntPtr lParam);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int ThisOnly(IntPtr self);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int ThisPtr(IntPtr self, IntPtr arg);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int ThisUInt(IntPtr self, uint arg);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int ThisInt(IntPtr self, int arg);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetUpdateManagerDelegate(IntPtr self, ref Guid riid, out IntPtr obj);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int CreateViewportDelegate(
            IntPtr self,
            IntPtr frameInfo,
            IntPtr hwnd,
            ref Guid riid,
            out IntPtr obj
        );

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int AddEventHandlerDelegate(
            IntPtr self,
            IntPtr hwnd,
            IntPtr handler,
            out uint cookie
        );

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SetRectDelegate(IntPtr self, ref Rect rect);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int ZoomToRectDelegate(
            IntPtr self,
            float left,
            float top,
            float right,
            float bottom,
            int animate
        );

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetTransformDelegate(IntPtr self, IntPtr matrix, uint count);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int QueryInterfaceDelegate(IntPtr self, IntPtr riid, IntPtr ppv);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate uint RefCountDelegate(IntPtr self);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int StatusChangedDelegate(
            IntPtr self,
            IntPtr viewport,
            int current,
            int previous
        );

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int ViewportUpdatedDelegate(IntPtr self, IntPtr viewport);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int ContentUpdatedDelegate(IntPtr self, IntPtr viewport, IntPtr content);

        [DllImport("user32.dll")]
        private static extern IntPtr SetWindowLongPtrW(IntPtr hwnd, int index, IntPtr value);

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindowLongPtrW(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        private static extern IntPtr DefWindowProcW(
            IntPtr hwnd,
            uint msg,
            IntPtr wParam,
            IntPtr lParam
        );

        [DllImport("user32.dll")]
        private static extern IntPtr CallWindowProcW(
            IntPtr previous,
            IntPtr hwnd,
            uint msg,
            IntPtr wParam,
            IntPtr lParam
        );

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint RegisterWindowMessageW(string name);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessageTimeoutW(
            IntPtr hwnd,
            uint msg,
            IntPtr wParam,
            IntPtr lParam,
            uint flags,
            uint timeoutMs,
            out IntPtr result
        );

        [DllImport("user32.dll")]
        private static extern UIntPtr SetTimer(
            IntPtr hwnd,
            UIntPtr id,
            uint elapseMs,
            IntPtr callback
        );

        [DllImport("user32.dll")]
        private static extern bool KillTimer(IntPtr hwnd, UIntPtr id);

        [DllImport("user32.dll")]
        private static extern bool GetPointerType(uint pointerId, out uint pointerType);

        [DllImport("user32.dll")]
        private static extern short GetKeyState(int virtualKey);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsDelegate callback, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassNameW(IntPtr hwnd, StringBuilder name, int max);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentProcessId();

        [DllImport("ole32.dll")]
        private static extern int CoInitializeEx(IntPtr reserved, uint model);

        [DllImport("ole32.dll")]
        private static extern int CoCreateInstance(
            ref Guid clsid,
            IntPtr outer,
            uint context,
            ref Guid iid,
            out IntPtr obj
        );
    }
}
