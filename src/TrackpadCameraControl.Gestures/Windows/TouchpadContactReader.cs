using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace TrackpadCameraControl.Gestures
{
    /// <summary>What a finger on the touchpad did in one report.</summary>
    internal enum TouchpadContactPhase
    {
        Down,
        Move,
        Up,
    }

    /// <summary>One finger on a touchpad, in millimetres from the pad's top-left corner.</summary>
    internal struct TouchpadContact
    {
        public uint Id;
        public float XMm;
        public float YMm;
        public TouchpadContactPhase Phase;
    }

    /// <summary>
    /// Native (Windows). Reads the fingers on a Precision Touchpad from its raw HID reports:
    /// asks Windows for them, and decodes each report using what the touchpad says about
    /// itself. Every member runs on the window's own thread. No gesture knowledge.
    /// </summary>
    internal sealed class TouchpadContactReader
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
        private readonly List<TouchpadContact> _contacts = new List<TouchpadContact>();
        private readonly ushort[] _usages = new ushort[8];
        private IntPtr _buffer;
        private int _bufferSize;
        private bool _registered;

        /// <summary>
        /// The fingers in one report from a touchpad (its device handle first). The list is
        /// reused: read it before returning.
        /// </summary>
        public Action<IntPtr, List<TouchpadContact>> Reported;

        public TouchpadContactReader(IntPtr hwnd, Action<string> log)
        {
            _hwnd = hwnd;
            _log = log;
        }

        /// <summary>Asks Windows to send this window the touchpad's reports (WM_INPUT).</summary>
        public bool Start()
        {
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
                return false;
            }

            _bufferSize = 1024;
            _buffer = Marshal.AllocHGlobal(_bufferSize);
            return true;
        }

        public void Stop()
        {
            if (_registered)
            {
                RawInputDevice[] devices = new RawInputDevice[1];
                devices[0].usagePage = PageDigitizer;
                devices[0].usage = UsageTouchpad;
                devices[0].flags = RidevRemove;
                devices[0].target = IntPtr.Zero;
                RegisterRawInputDevices(devices, 1, (uint)Marshal.SizeOf(typeof(RawInputDevice)));
                _registered = false;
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
        /// registration here produces), so the caller keeps it from the game.
        /// <paramref name="capture"/> false reads nothing from it.
        /// </summary>
        public bool OnRawInput(IntPtr rawInputHandle, bool capture)
        {
            if (_buffer == IntPtr.Zero)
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
                ReadReport(device, deviceHandle, report, reportSize);
            }

            return true;
        }

        private void ReadReport(Device device, IntPtr deviceHandle, IntPtr report, uint size)
        {
            uint count;
            if (
                !Value(
                    device,
                    device.CountLink,
                    PageDigitizer,
                    UsageContactCount,
                    report,
                    size,
                    out count
                )
            )
            {
                return;
            }

            _contacts.Clear();
            for (int i = 0; i < device.Slots.Count && i < count; i++)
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
                TouchpadContact contact = new TouchpadContact();
                contact.Id = id;
                contact.XMm = x * slot.WidthMm / slot.MaxX;
                contact.YMm = y * slot.HeightMm / slot.MaxY;
                contact.Phase =
                    !tip ? TouchpadContactPhase.Up
                    : was ? TouchpadContactPhase.Move
                    : TouchpadContactPhase.Down;
                _contacts.Add(contact);
            }

            Action<IntPtr, List<TouchpadContact>> reported = Reported;
            if (_contacts.Count > 0 && reported != null)
            {
                reported(deviceHandle, _contacts);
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
    }
}
