using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace TrackpadCameraControl.Gestures
{
    /// <summary>
    /// Two-finger twist on Windows. No Windows gesture API reports a touchpad rotate, but
    /// Windows' own manipulation recogniser (Interaction Context) recognises one from finger
    /// contacts. This reads the touchpad's contacts from its raw HID reports and hands them
    /// to that recogniser; the rotation it reports is passed on. Nothing is recognised here.
    /// Every member runs on the window's own thread.
    /// </summary>
    internal sealed class WindowsTouchpadRotation
    {
        private const uint RidInput = 0x10000003;
        private const uint RidiPreparsedData = 0x20000005;
        private const uint RimTypeHid = 2;
        private const uint RidevRemove = 0x1;
        private const int RawHeaderSize = 24; // RAWINPUTHEADER, 64-bit
        private const int HidpStatusSuccess = 0x00110000;
        private const int HidpInput = 0;
        private const int ValueCapsSize = 72; // HIDP_VALUE_CAPS

        private const ushort PageGenericDesktop = 0x01;
        private const ushort PageDigitizer = 0x0D;
        private const ushort UsageTouchpad = 0x05;
        private const ushort UsageX = 0x30;
        private const ushort UsageY = 0x31;
        private const ushort UsageTipSwitch = 0x42;
        private const ushort UsageContactId = 0x51;
        private const ushort UsageContactCount = 0x54;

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

        // Interaction Context
        private const int InteractionManipulation = 1;
        private const int PropertyFilterPointers = 3;
        private const int ManipulationAll = 0x1 | 0x2 | 0x4 | 0x8 | 0x10; // + translate, rotate, scale
        private const int OutputFlagBegin = 0x1;
        private const int OutputFlagEnd = 0x2;
        private const int OutputRotationOffset = 36; // arguments.manipulation.delta.rotation

        private sealed class ContactSlot
        {
            public ushort Link;
            public int MaxX;
            public int MaxY;
            public float WidthMm;
            public float HeightMm;
        }

        private sealed class Device
        {
            public IntPtr Preparsed;
            public readonly List<ContactSlot> Slots = new List<ContactSlot>();
            public ushort CountLink;
        }

        private readonly IntPtr _hwnd;
        private readonly Action<string> _log;
        private readonly Dictionary<IntPtr, Device> _devices = new Dictionary<IntPtr, Device>();
        private readonly Dictionary<uint, bool> _down = new Dictionary<uint, bool>();
        private readonly List<PointerInfo> _frame = new List<PointerInfo>();
        private readonly ushort[] _usages = new ushort[8];

        private IntPtr _context;
        private OutputCallback _callback;
        private IntPtr _buffer;
        private int _bufferSize;
        private uint _frameId = 1;
        private bool _registered;

        /// <summary>Two or more fingers have started a manipulation.</summary>
        public Action Began;

        /// <summary>Rotation since the last report, in radians; clockwise is positive.</summary>
        public Action<float> Rotated;

        /// <summary>The fingers lifted.</summary>
        public Action Ended;

        public WindowsTouchpadRotation(IntPtr hwnd, Action<string> log)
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

                RawInputDevice[] devices = new RawInputDevice[1];
                devices[0].usagePage = PageDigitizer;
                devices[0].usage = UsageTouchpad;
                devices[0].flags = 0;
                devices[0].target = _hwnd;
                _registered = RegisterRawInputDevices(
                    devices,
                    1,
                    (uint)Marshal.SizeOf(typeof(RawInputDevice))
                );
                if (!_registered)
                {
                    Say("touchpad raw input not available");
                    Stop();
                    return false;
                }

                _bufferSize = 1024;
                _buffer = Marshal.AllocHGlobal(_bufferSize);
                return true;
            }
            catch (Exception ex)
            {
                Say("twist setup failed: " + ex.Message);
                Stop();
                return false;
            }
        }

        public void Stop()
        {
            try
            {
                if (_registered)
                {
                    RawInputDevice[] devices = new RawInputDevice[1];
                    devices[0].usagePage = PageDigitizer;
                    devices[0].usage = UsageTouchpad;
                    devices[0].flags = RidevRemove;
                    devices[0].target = IntPtr.Zero;
                    RegisterRawInputDevices(
                        devices,
                        1,
                        (uint)Marshal.SizeOf(typeof(RawInputDevice))
                    );
                    _registered = false;
                }

                if (_context != IntPtr.Zero)
                {
                    DestroyInteractionContext(_context);
                    _context = IntPtr.Zero;
                }
            }
            catch (Exception ex)
            {
                Say("twist teardown: " + ex.Message);
            }

            if (_buffer != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(_buffer);
                _buffer = IntPtr.Zero;
            }

            foreach (Device device in _devices.Values)
            {
                if (device != null && device.Preparsed != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(device.Preparsed);
                }
            }

            _devices.Clear();
            _down.Clear();
        }

        /// <summary>
        /// Handle a WM_INPUT message. Returns true when it carried a HID report (which only the
        /// touchpad registration here produces), so the caller keeps it from the game.
        /// <paramref name="capture"/> false reads nothing from it.
        /// </summary>
        public bool OnRawInput(IntPtr rawInputHandle, bool capture)
        {
            if (_context == IntPtr.Zero || _buffer == IntPtr.Zero)
            {
                return false;
            }

            uint size = 0;
            GetRawInputData(rawInputHandle, RidInput, IntPtr.Zero, ref size, RawHeaderSize);
            if (size == 0)
            {
                return false;
            }

            if (size > _bufferSize)
            {
                Marshal.FreeHGlobal(_buffer);
                _bufferSize = (int)size * 2;
                _buffer = Marshal.AllocHGlobal(_bufferSize);
            }

            if (
                GetRawInputData(rawInputHandle, RidInput, _buffer, ref size, RawHeaderSize)
                == uint.MaxValue
            )
            {
                return false;
            }

            if ((uint)Marshal.ReadInt32(_buffer, 0) != RimTypeHid)
            {
                return false;
            }

            if (!capture)
            {
                return true;
            }

            IntPtr deviceHandle = Marshal.ReadIntPtr(_buffer, 8);
            Device device = GetDevice(deviceHandle);
            if (device == null)
            {
                return true;
            }

            uint reportSize = (uint)Marshal.ReadInt32(_buffer, RawHeaderSize);
            uint reportCount = (uint)Marshal.ReadInt32(_buffer, RawHeaderSize + 4);
            for (uint i = 0; i < reportCount; i++)
            {
                IntPtr report = new IntPtr(_buffer.ToInt64() + RawHeaderSize + 8 + i * reportSize);
                ProcessReport(device, deviceHandle, report, reportSize);
            }

            return true;
        }

        private void ProcessReport(Device device, IntPtr deviceHandle, IntPtr report, uint size)
        {
            uint contacts;
            if (
                HidP_GetUsageValue(
                    HidpInput,
                    PageDigitizer,
                    device.CountLink,
                    UsageContactCount,
                    out contacts,
                    device.Preparsed,
                    report,
                    size
                ) != HidpStatusSuccess
            )
            {
                return;
            }

            long counter;
            QueryPerformanceCounter(out counter);
            uint now = (uint)Environment.TickCount;
            _frame.Clear();
            for (int i = 0; i < device.Slots.Count && i < contacts; i++)
            {
                ContactSlot slot = device.Slots[i];
                uint x;
                uint y;
                uint id;
                if (
                    !Value(device, slot.Link, PageGenericDesktop, UsageX, report, size, out x)
                    || !Value(device, slot.Link, PageGenericDesktop, UsageY, report, size, out y)
                    || !Value(
                        device,
                        slot.Link,
                        PageDigitizer,
                        UsageContactId,
                        report,
                        size,
                        out id
                    )
                )
                {
                    continue;
                }

                bool tip = TipDown(device, slot.Link, report, size);
                bool was;
                _down.TryGetValue(id, out was);
                if (!tip && !was)
                {
                    continue;
                }

                _down[id] = tip;
                float xMm = x * slot.WidthMm / slot.MaxX;
                float yMm = y * slot.HeightMm / slot.MaxY;
                PointerInfo info = new PointerInfo();
                info.pointerType = PointerTypeTouch;
                info.pointerId = 1000 + id;
                info.frameId = _frameId;
                info.sourceDevice = deviceHandle;
                info.hwndTarget = _hwnd;
                // Himetric is hundredths of a millimetre, the unit the recogniser measures in.
                info.himetricX = (int)(xMm * 100f);
                info.himetricY = (int)(yMm * 100f);
                info.himetricRawX = info.himetricX;
                info.himetricRawY = info.himetricY;
                info.pixelX = (int)(xMm * 10f);
                info.pixelY = (int)(yMm * 10f);
                info.pixelRawX = info.pixelX;
                info.pixelRawY = info.pixelY;
                info.time = now;
                info.historyCount = 1;
                info.performanceCount = (ulong)counter;
                if (tip && !was)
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
                else if (tip)
                {
                    info.pointerFlags =
                        FlagInRange | FlagInContact | FlagFirstButton | FlagConfidence | FlagUpdate;
                }
                else
                {
                    info.pointerFlags = FlagUp;
                    info.buttonChangeType = 2;
                }

                _frame.Add(info);
            }

            if (_frame.Count == 0)
            {
                return;
            }

            _frameId++;
            ProcessPointerFramesInteractionContext(
                _context,
                1,
                (uint)_frame.Count,
                _frame.ToArray()
            );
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

                float[] rotation = new float[1];
                Marshal.Copy(new IntPtr(output.ToInt64() + OutputRotationOffset), rotation, 0, 1);
                if (rotation[0] != 0f && Rotated != null)
                {
                    Rotated(rotation[0]);
                }

                if ((flags & OutputFlagEnd) != 0 && Ended != null)
                {
                    Ended();
                }
            }
            catch (Exception ex)
            {
                Say("twist output: " + ex.Message);
            }
        }

        private static bool Value(
            Device device,
            ushort link,
            ushort page,
            ushort usage,
            IntPtr report,
            uint size,
            out uint value
        )
        {
            return HidP_GetUsageValue(
                    HidpInput,
                    page,
                    link,
                    usage,
                    out value,
                    device.Preparsed,
                    report,
                    size
                ) == HidpStatusSuccess;
        }

        private bool TipDown(Device device, ushort link, IntPtr report, uint size)
        {
            uint length = (uint)_usages.Length;
            if (
                HidP_GetUsages(
                    HidpInput,
                    PageDigitizer,
                    link,
                    _usages,
                    ref length,
                    device.Preparsed,
                    report,
                    size
                ) != HidpStatusSuccess
            )
            {
                return false;
            }

            for (int i = 0; i < length && i < _usages.Length; i++)
            {
                if (_usages[i] == UsageTipSwitch)
                {
                    return true;
                }
            }

            return false;
        }

        // Reads what the touchpad says about itself: which report fields hold each contact's
        // position and id, and the pad's physical size. Null when it describes no contacts.
        private Device GetDevice(IntPtr handle)
        {
            Device device;
            if (_devices.TryGetValue(handle, out device))
            {
                return device;
            }

            _devices[handle] = null;
            uint size = 0;
            GetRawInputDeviceInfoW(handle, RidiPreparsedData, IntPtr.Zero, ref size);
            if (size == 0)
            {
                return null;
            }

            device = new Device();
            device.Preparsed = Marshal.AllocHGlobal((int)size);
            GetRawInputDeviceInfoW(handle, RidiPreparsedData, device.Preparsed, ref size);

            IntPtr caps = Marshal.AllocHGlobal(64); // HIDP_CAPS
            IntPtr valueCaps = IntPtr.Zero;
            try
            {
                if (HidP_GetCaps(device.Preparsed, caps) != HidpStatusSuccess)
                {
                    return Discard(device);
                }

                ushort count = (ushort)Marshal.ReadInt16(caps, 48); // NumberInputValueCaps
                if (count == 0)
                {
                    return Discard(device);
                }

                valueCaps = Marshal.AllocHGlobal(ValueCapsSize * count);
                if (
                    HidP_GetValueCaps(HidpInput, valueCaps, ref count, device.Preparsed)
                    != HidpStatusSuccess
                )
                {
                    return Discard(device);
                }

                Dictionary<ushort, ContactSlot> slots = new Dictionary<ushort, ContactSlot>();
                Dictionary<ushort, bool> hasId = new Dictionary<ushort, bool>();
                for (int i = 0; i < count; i++)
                {
                    IntPtr entry = new IntPtr(valueCaps.ToInt64() + ValueCapsSize * i);
                    ushort page = (ushort)Marshal.ReadInt16(entry, 0);
                    ushort link = (ushort)Marshal.ReadInt16(entry, 6);
                    ushort usage = (ushort)Marshal.ReadInt16(entry, 56);
                    if (page == PageDigitizer && usage == UsageContactCount)
                    {
                        device.CountLink = link;
                    }
                    else if (page == PageDigitizer && usage == UsageContactId)
                    {
                        hasId[link] = true;
                    }
                    else if (page == PageGenericDesktop && (usage == UsageX || usage == UsageY))
                    {
                        ContactSlot slot;
                        if (!slots.TryGetValue(link, out slot))
                        {
                            slot = new ContactSlot();
                            slot.Link = link;
                            slots[link] = slot;
                        }

                        int logicalMax = Marshal.ReadInt32(entry, 44);
                        float mm = PhysicalMm(
                            Marshal.ReadInt32(entry, 52),
                            Marshal.ReadInt32(entry, 36),
                            Marshal.ReadInt32(entry, 32)
                        );
                        if (usage == UsageX)
                        {
                            slot.MaxX = logicalMax;
                            slot.WidthMm = mm;
                        }
                        else
                        {
                            slot.MaxY = logicalMax;
                            slot.HeightMm = mm;
                        }
                    }
                }

                foreach (KeyValuePair<ushort, ContactSlot> pair in slots)
                {
                    ContactSlot slot = pair.Value;
                    if (hasId.ContainsKey(pair.Key) && slot.MaxX > 0 && slot.MaxY > 0)
                    {
                        // A pad that does not state its size: a typical one, so angles stay true.
                        if (slot.WidthMm <= 0f || slot.HeightMm <= 0f)
                        {
                            slot.WidthMm = 110f;
                            slot.HeightMm = 110f * slot.MaxY / slot.MaxX;
                        }

                        device.Slots.Add(slot);
                    }
                }

                if (device.Slots.Count == 0)
                {
                    return Discard(device);
                }

                device.Slots.Sort(
                    delegate(ContactSlot a, ContactSlot b)
                    {
                        return a.Link.CompareTo(b.Link);
                    }
                );
                _devices[handle] = device;
                Say(
                    "touchpad contacts: "
                        + device.Slots.Count
                        + " slots, "
                        + device.Slots[0].WidthMm.ToString("F0")
                        + "x"
                        + device.Slots[0].HeightMm.ToString("F0")
                        + " mm"
                );
                return device;
            }
            finally
            {
                Marshal.FreeHGlobal(caps);
                if (valueCaps != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(valueCaps);
                }
            }
        }

        private static Device Discard(Device device)
        {
            Marshal.FreeHGlobal(device.Preparsed);
            device.Preparsed = IntPtr.Zero;
            return null;
        }

        // HID physical maximum with its unit (centimetres or inches) and power-of-ten exponent.
        private static float PhysicalMm(int physicalMax, int units, int unitsExponent)
        {
            if (physicalMax <= 0)
            {
                return 0f;
            }

            int exponent = unitsExponent & 0xF;
            if (exponent > 7)
            {
                exponent -= 16;
            }

            float unitMm = (units & 0xF) == 3 ? 25.4f : 10f;
            return (float)(physicalMax * Math.Pow(10, exponent) * unitMm);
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
        private struct RawInputDevice
        {
            public ushort usagePage;
            public ushort usage;
            public uint flags;
            public IntPtr target;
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

        [DllImport("user32.dll")]
        private static extern bool RegisterRawInputDevices(
            [In] RawInputDevice[] devices,
            uint count,
            uint size
        );

        [DllImport("user32.dll")]
        private static extern uint GetRawInputData(
            IntPtr rawInput,
            uint command,
            IntPtr data,
            ref uint size,
            uint headerSize
        );

        [DllImport("user32.dll")]
        private static extern uint GetRawInputDeviceInfoW(
            IntPtr device,
            uint command,
            IntPtr data,
            ref uint size
        );

        [DllImport("hid.dll")]
        private static extern int HidP_GetCaps(IntPtr preparsed, IntPtr caps);

        [DllImport("hid.dll")]
        private static extern int HidP_GetValueCaps(
            int reportType,
            IntPtr valueCaps,
            ref ushort length,
            IntPtr preparsed
        );

        [DllImport("hid.dll")]
        private static extern int HidP_GetUsageValue(
            int reportType,
            ushort usagePage,
            ushort linkCollection,
            ushort usage,
            out uint value,
            IntPtr preparsed,
            IntPtr report,
            uint reportLength
        );

        [DllImport("hid.dll")]
        private static extern int HidP_GetUsages(
            int reportType,
            ushort usagePage,
            ushort linkCollection,
            [Out] ushort[] usages,
            ref uint length,
            IntPtr preparsed,
            IntPtr report,
            uint reportLength
        );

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
