using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace TrackpadCameraControl.Gestures
{
    /// <summary>
    /// Native (Windows). One Direct Manipulation viewport on a window: Windows recognises a
    /// touchpad pan or pinch on a contact handed to it and reports a status and a content
    /// transform. Called through the COM vtables directly, because the game's Mono runtime has
    /// no dependable COM interop. Every member runs on the window's own thread. No gesture
    /// knowledge beyond passing those reports on.
    /// </summary>
    internal sealed class DirectManipulationViewport
    {
        private const uint PtTouchpad = 5;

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

        private static Guid ClsidManager = new Guid("54E211B6-3650-4F75-8334-FA359598E1C5");
        private static Guid IidManager = new Guid("FBF5D3B4-70C7-4163-9322-5A6F660D6FBC");
        private static Guid IidUpdateManager = new Guid("B0AE62FD-BE34-46E7-9CAA-D361FACBB9CC");
        private static Guid IidViewport = new Guid("28B85A3D-60A0-48BD-9BA1-5CE8D9EA3A6D");
        private static Guid IidContent = new Guid("B89962CB-3D89-442B-BB58-5098FA0F9F16");
        private static readonly Guid IidViewportEventHandler = new Guid(
            "952121DA-D69F-45F9-B0F9-F23944321A6D"
        );
        private static readonly Guid IidUnknown = new Guid("00000000-0000-0000-C000-000000000046");

        private readonly IntPtr _hwnd;
        private readonly Action<string> _log;
        private IntPtr _manager;
        private IntPtr _updateManager;
        private IntPtr _viewport;
        private IntPtr _handler;
        private IntPtr _handlerVtable;
        private IntPtr _transformBuffer;
        private uint _handlerCookie;
        private bool _roomy;
        private QueryInterfaceDelegate _qi;
        private RefCountDelegate _addRef;
        private RefCountDelegate _release;
        private int _handlerReferences;
        private bool _handlerReleasedByUs;

        // Called every frame of a gesture: looked up once, not on every call.
        private ThisPtr _update;
        private GetTransformDelegate _getTransform;
        private IntPtr _getTransformFunction;
        private readonly float[] _matrix = new float[6];

        // Handler objects Windows still holds a reference to, with the viewport whose
        // callbacks they point at, so those callbacks outlive the viewport if they must.
        private static readonly Dictionary<IntPtr, DirectManipulationViewport> LiveHandlers =
            new Dictionary<IntPtr, DirectManipulationViewport>();
        private StatusChangedDelegate _onStatus;
        private ViewportUpdatedDelegate _onViewportUpdated;
        private ContentUpdatedDelegate _onContentUpdated;

        /// <summary>The viewport's DIRECTMANIPULATION_STATUS changed: current, previous.</summary>
        public Action<int, int> StatusChanged;

        /// <summary>The content transform changed: zoom factor, then pan offset x and y in pixels.</summary>
        public TransformHandler Transformed;

        public delegate void TransformHandler(float scale, float x, float y);

        public DirectManipulationViewport(IntPtr hwnd, Action<string> log)
        {
            _hwnd = hwnd;
            _log = log;
        }

        public bool IsStarted
        {
            get { return _viewport != IntPtr.Zero; }
        }

        public bool Start()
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
                    return false;
                }

                hr = Vt<GetInterfaceDelegate>(_manager, 7)(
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
                _roomy = GiveContentRoom();
                Check(Vt<ThisPtr>(_manager, 3)(_manager, _hwnd), "Activate");
                Check(Vt<ThisOnly>(_viewport, 3)(_viewport), "Enable");
                Park();
                Update();
                _transformBuffer = Marshal.AllocHGlobal(6 * sizeof(float));
                return true;
            }
            catch (Exception ex)
            {
                Say("Direct Manipulation setup failed: " + ex.Message);
                Stop();
                return false;
            }
        }

        /// <summary>
        /// Windows asked who takes a pointer (DM_POINTERHITTEST). Hands it to the viewport when
        /// it is a touchpad contact; returns whether it was taken.
        /// </summary>
        public bool TakeTouchpadContact(uint pointerId)
        {
            if (_viewport == IntPtr.Zero)
            {
                return false;
            }

            uint type;
            if (!GetPointerType(pointerId, out type) || type != PtTouchpad)
            {
                return false;
            }

            int hr = Vt<ThisUInt>(_viewport, 5)(_viewport, pointerId); // SetContact
            if (hr < 0)
            {
                Say("SetContact failed 0x" + hr.ToString("X8"));
                return false;
            }

            return true;
        }

        /// <summary>Has Direct Manipulation report what has happened since the last call.</summary>
        public void Update()
        {
            if (_updateManager == IntPtr.Zero)
            {
                return;
            }

            if (_update == null)
            {
                _update = Vt<ThisPtr>(_updateManager, 5); // Update
            }

            _update(_updateManager, IntPtr.Zero);
        }

        /// <summary>Back to the starting view, so the next gesture begins from a known transform.</summary>
        public void Park()
        {
            if (_viewport == IntPtr.Zero)
            {
                return;
            }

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

        public void Stop()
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
                    ReleaseOurHandlerReference();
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
            _update = null;
            _getTransform = null;
            _getTransformFunction = IntPtr.Zero;
            if (_transformBuffer != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(_transformBuffer);
                _transformBuffer = IntPtr.Zero;
            }

            // A setup that failed before the viewport existed never handed the handler out.
            ReleaseOurHandlerReference();
        }

        private bool GiveContentRoom()
        {
            IntPtr content;
            int hr = Vt<GetInterfaceDelegate>(_viewport, 16)(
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

            return true;
        }

        // IDirectManipulationViewportEventHandler, built by hand so no COM interop is needed.
        private void BuildHandler()
        {
            _qi = HandlerQueryInterface;
            _addRef = HandlerAddRef;
            _release = HandlerRelease;
            _onStatus = HandlerStatusChanged;
            _onViewportUpdated = HandlerViewportUpdated;
            _onContentUpdated = HandlerContentUpdated;

            _handlerVtable = Marshal.AllocHGlobal(6 * IntPtr.Size);
            WriteSlot(0, Marshal.GetFunctionPointerForDelegate(_qi));
            WriteSlot(1, Marshal.GetFunctionPointerForDelegate(_addRef));
            WriteSlot(2, Marshal.GetFunctionPointerForDelegate(_release));
            WriteSlot(3, Marshal.GetFunctionPointerForDelegate(_onStatus));
            WriteSlot(4, Marshal.GetFunctionPointerForDelegate(_onViewportUpdated));
            WriteSlot(5, Marshal.GetFunctionPointerForDelegate(_onContentUpdated));
            _handler = Marshal.AllocHGlobal(IntPtr.Size);
            Marshal.WriteIntPtr(_handler, _handlerVtable);
            // One reference is ours. Windows takes and returns its own; the memory is freed, and
            // the callbacks let go, when the last one is returned (HandlerRelease).
            _handlerReferences = 1;
            _handlerReleasedByUs = false;
            lock (LiveHandlers)
            {
                LiveHandlers[_handler] = this;
            }
        }

        private void WriteSlot(int slot, IntPtr function)
        {
            Marshal.WriteIntPtr(_handlerVtable, slot * IntPtr.Size, function);
        }

        private int HandlerQueryInterface(IntPtr self, IntPtr riid, IntPtr ppv)
        {
            try
            {
                Guid iid = (Guid)Marshal.PtrToStructure(riid, typeof(Guid));
                if (iid == IidUnknown || iid == IidViewportEventHandler)
                {
                    Marshal.WriteIntPtr(ppv, self);
                    Interlocked.Increment(ref _handlerReferences);
                    return 0;
                }

                Marshal.WriteIntPtr(ppv, IntPtr.Zero);
            }
            catch (Exception ex)
            {
                Say("handler query: " + ex.Message);
            }

            return unchecked((int)0x80004002); // E_NOINTERFACE
        }

        private uint HandlerAddRef(IntPtr self)
        {
            return (uint)Interlocked.Increment(ref _handlerReferences);
        }

        private uint HandlerRelease(IntPtr self)
        {
            int left = Interlocked.Decrement(ref _handlerReferences);
            if (left == 0)
            {
                // Nobody holds the object any more: free it, and let the callbacks go.
                lock (LiveHandlers)
                {
                    LiveHandlers.Remove(self);
                }

                Marshal.FreeHGlobal(Marshal.ReadIntPtr(self)); // its vtable
                Marshal.FreeHGlobal(self);
            }

            return left < 0 ? 0u : (uint)left;
        }

        private void ReleaseOurHandlerReference()
        {
            if (_handler == IntPtr.Zero || _handlerReleasedByUs)
            {
                return;
            }

            _handlerReleasedByUs = true;
            IntPtr handler = _handler;
            _handler = IntPtr.Zero;
            _handlerVtable = IntPtr.Zero;
            HandlerRelease(handler);
        }

        private int HandlerStatusChanged(IntPtr self, IntPtr viewport, int current, int previous)
        {
            try
            {
                Action<int, int> changed = StatusChanged;
                if (changed != null)
                {
                    changed(current, previous);
                }
            }
            catch (Exception ex)
            {
                Say("status changed: " + ex.Message);
            }

            return 0;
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
                IntPtr function = Marshal.ReadIntPtr(Marshal.ReadIntPtr(content), 9 * IntPtr.Size);
                if (_getTransform == null || function != _getTransformFunction)
                {
                    _getTransform = Vt<GetTransformDelegate>(content, 9);
                    _getTransformFunction = function;
                }

                int hr = _getTransform(content, _transformBuffer, 6);
                if (hr < 0)
                {
                    return 0;
                }

                float[] m = _matrix;
                Marshal.Copy(_transformBuffer, m, 0, 6);
                TransformHandler transformed = Transformed;
                if (transformed != null)
                {
                    transformed(m[0], m[4], m[5]);
                }
            }
            catch (Exception ex)
            {
                Say("content updated: " + ex.Message);
            }

            return 0;
        }

        private static void Check(int hr, string what)
        {
            if (hr < 0)
            {
                throw new InvalidOperationException(what + " 0x" + hr.ToString("X8"));
            }
        }

        private void Say(string line)
        {
            if (_log != null)
            {
                _log(line);
            }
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
        private delegate int ThisOnly(IntPtr self);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int ThisPtr(IntPtr self, IntPtr arg);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int ThisUInt(IntPtr self, uint arg);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int ThisInt(IntPtr self, int arg);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetInterfaceDelegate(IntPtr self, ref Guid riid, out IntPtr obj);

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
        private static extern bool GetPointerType(uint pointerId, out uint pointerType);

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
