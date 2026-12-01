using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace TrackpadCameraControl.Gestures
{
    /// <summary>
    /// Native (Windows). Windows' own manipulation recogniser (Interaction Context), given the
    /// fingers on a touchpad. No Windows gesture message reports a touchpad rotate, but this
    /// recogniser recognises one from contacts; the rotation it reports is passed on. Nothing
    /// is recognised here. Every member runs on the window's own thread.
    /// </summary>
    internal sealed class ManipulationRecognizer
    {
        // POINTER_FLAGS
        private const uint FlagNew = 0x1;
        private const uint FlagInRange = 0x2;
        private const uint FlagInContact = 0x4;
        private const uint FlagFirstButton = 0x10;
        private const uint FlagConfidence = 0x4000;
        private const uint FlagDown = 0x10000;
        private const uint FlagUpdate = 0x20000;
        private const uint FlagUp = 0x40000;
        private const uint PointerTypeTouch = 2;

        private const int InteractionManipulation = 1;
        private const int PropertyFilterPointers = 3;
        private const int ManipulationAll = 0x1 | 0x2 | 0x4 | 0x8 | 0x10; // + translate, rotate, scale
        private const int OutputFlagBegin = 0x1;
        private const int OutputFlagEnd = 0x2;
        private const int OutputScaleOffset = 28; // arguments.manipulation.delta.scale
        private const int OutputRotationOffset = 36; // arguments.manipulation.delta.rotation

        private readonly IntPtr _hwnd;
        private readonly Action<string> _log;

        // Reused for every report: nothing is allocated while a gesture runs.
        private PointerInfo[] _frame = new PointerInfo[8];
        private readonly float[] _delta = new float[3]; // scale, expansion, rotation
        private IntPtr _context;
        private OutputCallback _callback;
        private uint _frameId = 1;

        /// <summary>Two or more fingers have started a manipulation.</summary>
        public Action Began;

        /// <summary>
        /// Since the last report: rotation in radians (clockwise positive), and the factor the
        /// fingers' spread changed by.
        /// </summary>
        public Action<float, float> Moved;

        /// <summary>The fingers lifted.</summary>
        public Action Ended;

        public ManipulationRecognizer(IntPtr hwnd, Action<string> log)
        {
            _hwnd = hwnd;
            _log = log;
        }

        public bool Start()
        {
            try
            {
                Check(CreateInteractionContext(out _context), "CreateInteractionContext");
                // Take contacts this code describes, not only ones Windows registered itself.
                Check(
                    SetPropertyInteractionContext(_context, PropertyFilterPointers, 0),
                    "SetPropertyInteractionContext"
                );
                InteractionConfiguration[] configuration = new InteractionConfiguration[1];
                configuration[0].interactionId = InteractionManipulation;
                configuration[0].enable = ManipulationAll;
                Check(
                    SetInteractionConfigurationInteractionContext(_context, 1, configuration),
                    "SetInteractionConfigurationInteractionContext"
                );
                _callback = OnOutput;
                Check(
                    RegisterOutputCallbackInteractionContext(_context, _callback, IntPtr.Zero),
                    "RegisterOutputCallbackInteractionContext"
                );
                return true;
            }
            catch (Exception ex)
            {
                Say("manipulation recogniser setup failed: " + ex.Message);
                Stop();
                return false;
            }
        }

        public void Stop()
        {
            try
            {
                if (_context != IntPtr.Zero)
                {
                    DestroyInteractionContext(_context);
                }
            }
            catch (Exception ex)
            {
                Say("manipulation recogniser teardown: " + ex.Message);
            }

            _context = IntPtr.Zero;
        }

        /// <summary>The fingers in one touchpad report, described to the recogniser as pointers.</summary>
        public void Process(IntPtr device, List<TouchpadContact> contacts)
        {
            if (_context == IntPtr.Zero || contacts.Count == 0)
            {
                return;
            }

            long counter;
            QueryPerformanceCounter(out counter);
            uint now = (uint)Environment.TickCount;
            if (contacts.Count > _frame.Length)
            {
                _frame = new PointerInfo[contacts.Count * 2];
            }

            for (int i = 0; i < contacts.Count; i++)
            {
                TouchpadContact contact = contacts[i];
                PointerInfo info = new PointerInfo();
                info.pointerType = PointerTypeTouch;
                info.pointerId = 1000 + contact.Id;
                info.frameId = _frameId;
                info.sourceDevice = device;
                info.hwndTarget = _hwnd;
                // Himetric is hundredths of a millimetre, the unit the recogniser measures in.
                info.himetricX = (int)(contact.XMm * 100f);
                info.himetricY = (int)(contact.YMm * 100f);
                info.himetricRawX = info.himetricX;
                info.himetricRawY = info.himetricY;
                info.pixelX = (int)(contact.XMm * 10f);
                info.pixelY = (int)(contact.YMm * 10f);
                info.pixelRawX = info.pixelX;
                info.pixelRawY = info.pixelY;
                info.time = now;
                info.historyCount = 1;
                info.performanceCount = (ulong)counter;
                if (contact.Phase == TouchpadContactPhase.Down)
                {
                    info.pointerFlags =
                        FlagNew
                        | FlagInRange
                        | FlagInContact
                        | FlagFirstButton
                        | FlagConfidence
                        | FlagDown;
                    info.buttonChangeType = 1;
                }
                else if (contact.Phase == TouchpadContactPhase.Move)
                {
                    info.pointerFlags =
                        FlagInRange | FlagInContact | FlagFirstButton | FlagConfidence | FlagUpdate;
                }
                else
                {
                    info.pointerFlags = FlagUp;
                    info.buttonChangeType = 2;
                }

                _frame[i] = info;
            }

            _frameId++;
            ProcessPointerFramesInteractionContext(_context, 1, (uint)contacts.Count, _frame);
        }

        private void OnOutput(IntPtr clientData, IntPtr output)
        {
            try
            {
                if (
                    output == IntPtr.Zero
                    || Marshal.ReadInt32(output, 0) != InteractionManipulation
                )
                {
                    return;
                }

                int flags = Marshal.ReadInt32(output, 4);
                if ((flags & OutputFlagBegin) != 0 && Began != null)
                {
                    Began();
                }

                float[] delta = _delta;
                Marshal.Copy(new IntPtr(output.ToInt64() + OutputScaleOffset), delta, 0, 3);
                float scale = delta[0] > 0f ? delta[0] : 1f;
                float rotation = delta[2];
                if ((rotation != 0f || scale != 1f) && Moved != null)
                {
                    Moved(rotation, scale);
                }

                if ((flags & OutputFlagEnd) != 0 && Ended != null)
                {
                    Ended();
                }
            }
            catch (Exception ex)
            {
                Say("manipulation output: " + ex.Message);
            }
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

        [StructLayout(LayoutKind.Sequential)]
        private struct InteractionConfiguration
        {
            public int interactionId;
            public int enable;
        }

        // POINTER_INFO
        [StructLayout(LayoutKind.Sequential)]
        private struct PointerInfo
        {
            public uint pointerType;
            public uint pointerId;
            public uint frameId;
            public uint pointerFlags;
            public IntPtr sourceDevice;
            public IntPtr hwndTarget;
            public int pixelX;
            public int pixelY;
            public int himetricX;
            public int himetricY;
            public int pixelRawX;
            public int pixelRawY;
            public int himetricRawX;
            public int himetricRawY;
            public uint time;
            public uint historyCount;
            public int inputData;
            public uint keyStates;
            public ulong performanceCount;
            public int buttonChangeType;
        }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate void OutputCallback(IntPtr clientData, IntPtr output);

        [DllImport("ninput.dll")]
        private static extern int CreateInteractionContext(out IntPtr context);

        [DllImport("ninput.dll")]
        private static extern int DestroyInteractionContext(IntPtr context);

        [DllImport("ninput.dll")]
        private static extern int SetPropertyInteractionContext(
            IntPtr context,
            int property,
            uint value
        );

        [DllImport("ninput.dll")]
        private static extern int SetInteractionConfigurationInteractionContext(
            IntPtr context,
            uint count,
            [In] InteractionConfiguration[] configuration
        );

        [DllImport("ninput.dll")]
        private static extern int RegisterOutputCallbackInteractionContext(
            IntPtr context,
            OutputCallback callback,
            IntPtr clientData
        );

        [DllImport("ninput.dll")]
        private static extern int ProcessPointerFramesInteractionContext(
            IntPtr context,
            uint entries,
            uint pointers,
            [In] PointerInfo[] pointerInfo
        );

        [DllImport("kernel32.dll")]
        private static extern bool QueryPerformanceCounter(out long value);
    }
}
