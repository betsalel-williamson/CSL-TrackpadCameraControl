using System;
using System.Runtime.InteropServices;
using System.Text;

namespace TrackpadCameraControl.Gestures
{
    /// <summary>
    /// Native (Windows). Watches a window's messages by standing in front of its window
    /// procedure, and runs a timer on it. Every message goes on to the window unless the
    /// handler takes it. No gesture knowledge.
    /// </summary>
    internal sealed class WindowHook
    {
        public const uint WmInput = 0x00FF;
        public const uint DmPointerHitTest = 0x0250;

        private const int GwlpWndProc = -4;
        private const uint WmTimer = 0x0113;
        private const uint SmtoAbortIfHung = 0x0002;
        private static readonly UIntPtr TimerId = (UIntPtr)0x7CC1u;

        /// <summary>
        /// A message for the window, on the window's own thread. Return true with a result to
        /// keep it from the window.
        /// </summary>
        public delegate bool MessageHandler(
            uint msg,
            IntPtr wParam,
            IntPtr lParam,
            out IntPtr result
        );

        private readonly Action<string> _log;
        private IntPtr _hwnd;
        private IntPtr _original;
        private IntPtr _oursPointer;
        private WndProcDelegate _ours;
        private uint _removeMessage;
        private bool _timerOn;

        public MessageHandler Message;

        /// <summary>The timer fired, on the window's own thread.</summary>
        public Action Timer;

        /// <summary>The hook is about to come off, on the window's own thread.</summary>
        public Action Removing;

        public WindowHook(Action<string> log)
        {
            _log = log;
        }

        public IntPtr Window
        {
            get { return _hwnd; }
        }

        public bool TimerOn
        {
            get { return _timerOn; }
        }

        /// <summary>Hooks <paramref name="window"/>, or this process's Unity window when zero.</summary>
        public bool Install(IntPtr window)
        {
            IntPtr hwnd = window != IntPtr.Zero ? window : FindUnityWindow();
            if (hwnd == IntPtr.Zero)
            {
                return false;
            }

            _removeMessage = RegisterWindowMessageW("TrackpadCameraControl.Teardown");
            _ours = WndProc;
            _oursPointer = Marshal.GetFunctionPointerForDelegate(_ours);
            _hwnd = hwnd;
            _original = SetWindowLongPtrW(hwnd, GwlpWndProc, _oursPointer);
            if (_original == IntPtr.Zero)
            {
                _hwnd = IntPtr.Zero;
                return false;
            }

            return true;
        }

        /// <summary>
        /// Takes the hook off. From any thread: the work is done on the window's own thread.
        /// </summary>
        public void Remove()
        {
            if (_hwnd == IntPtr.Zero)
            {
                return;
            }

            IntPtr result;
            SendMessageTimeoutW(
                _hwnd,
                _removeMessage,
                IntPtr.Zero,
                IntPtr.Zero,
                SmtoAbortIfHung,
                1000,
                out result
            );
        }

        public void StartTimer(uint milliseconds)
        {
            if (!_timerOn)
            {
                _timerOn = SetTimer(_hwnd, TimerId, milliseconds, IntPtr.Zero) != UIntPtr.Zero;
            }
        }

        public void StopTimer()
        {
            if (_timerOn)
            {
                KillTimer(_hwnd, TimerId);
                _timerOn = false;
            }
        }

        /// <summary>Windows' own handling of a message, bypassing the window.</summary>
        public IntPtr Default(uint msg, IntPtr wParam, IntPtr lParam)
        {
            return DefWindowProcW(_hwnd, msg, wParam, lParam);
        }

        private IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            IntPtr original = _original;
            try
            {
                if (msg == _removeMessage && _removeMessage != 0)
                {
                    Unhook();
                    return IntPtr.Zero;
                }

                if (msg == WmTimer && wParam == (IntPtr)(long)TimerId.ToUInt64())
                {
                    Action timer = Timer;
                    if (timer != null)
                    {
                        timer();
                    }

                    return IntPtr.Zero;
                }

                MessageHandler handler = Message;
                IntPtr result;
                if (handler != null && handler(msg, wParam, lParam, out result))
                {
                    return result;
                }
            }
            catch (Exception ex)
            {
                if (_log != null)
                {
                    _log("window procedure: " + ex.Message);
                }
            }

            return CallWindowProcW(original, hwnd, msg, wParam, lParam);
        }

        private void Unhook()
        {
            StopTimer();
            Action removing = Removing;
            if (removing != null)
            {
                removing();
            }

            // Put the window procedure back only if nobody subclassed the window after us.
            if (_hwnd != IntPtr.Zero && GetWindowLongPtrW(_hwnd, GwlpWndProc) == _oursPointer)
            {
                SetWindowLongPtrW(_hwnd, GwlpWndProc, _original);
            }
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

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate IntPtr WndProcDelegate(
            IntPtr hwnd,
            uint msg,
            IntPtr wParam,
            IntPtr lParam
        );

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate bool EnumWindowsDelegate(IntPtr hwnd, IntPtr lParam);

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
        private static extern bool EnumWindows(EnumWindowsDelegate callback, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassNameW(IntPtr hwnd, StringBuilder name, int max);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentProcessId();
    }
}
