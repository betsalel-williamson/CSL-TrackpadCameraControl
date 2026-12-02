using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace TrackpadCameraControl.Gestures
{
    /// <summary>
    /// Native (Windows). Lists the keyboards, mice and Precision Touchpads Windows knows of,
    /// for the QA report. Read-only: it asks Raw Input for the device list and each device for
    /// its name, ids and connection. Call on Windows only.
    /// </summary>
    public static class WindowsInputDevices
    {
        private const uint RidiDeviceName = 0x20000007;
        private const uint RidiDeviceInfo = 0x2000000b;
        private const uint TypeMouse = 0;
        private const uint TypeKeyboard = 1;
        private const uint TypeHid = 2;
        private const ushort DigitizerPage = 0x0D;
        private const ushort TouchpadUsage = 0x05;
        private const int DeviceInfoSize = 32;
        private const uint ShareReadWrite = 0x3;
        private const uint OpenExisting = 3;
        private static readonly IntPtr InvalidHandle = new IntPtr(-1);

        private static readonly Guid DeviceKeys = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0");
        private static readonly DevPropKey DescriptionKey = new DevPropKey(DeviceKeys, 2);
        private static readonly DevPropKey HardwareIdsKey = new DevPropKey(DeviceKeys, 3);
        private static readonly DevPropKey BusReportedNameKey = new DevPropKey(
            new Guid("540b947e-8b40-45bc-a8a2-6a0b894cbda2"),
            4
        );

        /// <summary>Told when the list cannot be read: where, and the error.</summary>
        public static Action<string, Exception> Failed;

        /// <summary>Writes one line per kind of device; false, writing nothing, on failure.</summary>
        public static bool AppendInputDevices(StringBuilder sb)
        {
            try
            {
                List<string> keyboards = new List<string>();
                List<string> mice = new List<string>();
                List<string> touchpads = new List<string>();
                Collect(keyboards, mice, touchpads);
                AppendGroup(sb, "Keyboard", keyboards);
                AppendGroup(sb, "Mouse", mice);
                AppendGroup(sb, "Trackpad", touchpads);
                if (touchpads.Count == 0)
                {
                    sb.AppendLine("Trackpad: (no Precision Touchpad found)");
                }

                return true;
            }
            catch (Exception ex)
            {
                Action<string, Exception> failed = Failed;
                if (failed != null)
                {
                    failed("WindowsInputDevices.AppendInputDevices", ex);
                }

                return false;
            }
        }

        /// <summary>
        /// "Name (05AC:0324 · rev 0510 · USB)", in the order the Mac report uses. Parts the
        /// system did not give are left out.
        /// </summary>
        public static string FormatDevice(
            string name,
            string ids,
            string revision,
            string transport,
            string kind
        )
        {
            List<string> parts = new List<string>();
            if (!string.IsNullOrEmpty(ids))
            {
                parts.Add(ids);
            }

            if (!string.IsNullOrEmpty(revision))
            {
                parts.Add("rev " + revision);
            }

            if (!string.IsNullOrEmpty(transport))
            {
                parts.Add(transport);
            }

            if (!string.IsNullOrEmpty(kind))
            {
                parts.Add(kind);
            }

            string detail = string.Join(" · ", parts.ToArray());
            if (string.IsNullOrEmpty(name))
            {
                return detail.Length > 0 ? detail : "(unnamed)";
            }

            return detail.Length > 0 ? name + " (" + detail + ")" : name;
        }

        /// <summary>
        /// "05AC:0324" from a device id that carries VID_05AC&amp;PID_0324 (USB) or
        /// VID&amp;000205AC_PID&amp;0265 (Bluetooth); else null.
        /// </summary>
        public static string IdsFromPath(string path)
        {
            string vendor = HexAfter(path, "VID_", 0) ?? HexAfter(path, "VID&", 4);
            string product = HexAfter(path, "PID_", 0) ?? HexAfter(path, "PID&", 0);
            return vendor != null && product != null ? vendor + ":" + product : null;
        }

        /// <summary>"0510" from a hardware id that carries REV_0510; else null.</summary>
        public static string RevisionFromHardwareId(string hardwareId)
        {
            return HexAfter(hardwareId, "REV_", 0);
        }

        /// <summary>
        /// The device instance id inside a device path:
        /// <c>\\?\HID#VID_05AC&amp;PID_0324#8&amp;1#{guid}</c> gives
        /// <c>HID\VID_05AC&amp;PID_0324\8&amp;1</c>. Null when the path has another shape.
        /// </summary>
        public static string InstanceIdFromPath(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return null;
            }

            int start = path.StartsWith(@"\\?\", StringComparison.Ordinal) ? 4 : 0;
            int end = path.LastIndexOf("#{", StringComparison.Ordinal);
            if (end <= start)
            {
                return null;
            }

            return path.Substring(start, end - start).Replace('#', '\\');
        }

        /// <summary>How a device is connected, from the bus that found it; else null.</summary>
        public static string TransportOf(string enumerator)
        {
            switch ((enumerator ?? "").ToUpperInvariant())
            {
                case "USB":
                    return "USB";
                case "BTHENUM":
                case "BTHLE":
                case "BTHLEDEVICE":
                case "BTH":
                    return "Bluetooth";
                case "ACPI":
                    return "built-in";
                default:
                    return null;
            }
        }

        private static string HexAfter(string path, string tag, int skip)
        {
            if (path == null)
            {
                return null;
            }

            int at = path.IndexOf(tag, StringComparison.OrdinalIgnoreCase);
            if (at < 0 || at + tag.Length + skip + 4 > path.Length)
            {
                return null;
            }

            string hex = path.Substring(at + tag.Length + skip, 4).ToUpperInvariant();
            foreach (char c in hex)
            {
                if (!Uri.IsHexDigit(c))
                {
                    return null;
                }
            }

            return hex;
        }

        private static void AppendGroup(StringBuilder sb, string label, List<string> devices)
        {
            // The same device often appears once per interface: show it once, with a count.
            Dictionary<string, int> counts = new Dictionary<string, int>();
            List<string> order = new List<string>();
            foreach (string device in devices)
            {
                int n;
                if (counts.TryGetValue(device, out n))
                {
                    counts[device] = n + 1;
                }
                else
                {
                    counts[device] = 1;
                    order.Add(device);
                }
            }

            foreach (string device in order)
            {
                sb.AppendLine(
                    label + ": " + device + (counts[device] > 1 ? " ×" + counts[device] : "")
                );
            }
        }

        private static void Collect(
            List<string> keyboards,
            List<string> mice,
            List<string> touchpads
        )
        {
            uint entrySize = (uint)(IntPtr.Size * 2);
            uint count = 0;
            GetRawInputDeviceList(IntPtr.Zero, ref count, entrySize);
            if (count == 0)
            {
                return;
            }

            IntPtr list = Marshal.AllocHGlobal((int)(count * entrySize));
            IntPtr info = Marshal.AllocHGlobal(DeviceInfoSize);
            try
            {
                uint got = GetRawInputDeviceList(list, ref count, entrySize);
                if (got == uint.MaxValue)
                {
                    return;
                }

                for (uint i = 0; i < got; i++)
                {
                    IntPtr entry = new IntPtr(list.ToInt64() + i * entrySize);
                    IntPtr device = Marshal.ReadIntPtr(entry);
                    uint type = (uint)Marshal.ReadInt32(entry, IntPtr.Size);
                    string path = DevicePath(device);
                    if (type == TypeHid)
                    {
                        Marshal.WriteInt32(info, DeviceInfoSize);
                        uint size = DeviceInfoSize;
                        uint read = GetRawInputDeviceInfoW(device, RidiDeviceInfo, info, ref size);
                        if (read == uint.MaxValue || read == 0)
                        {
                            continue;
                        }

                        ushort page = (ushort)Marshal.ReadInt16(info, 20);
                        ushort usage = (ushort)Marshal.ReadInt16(info, 22);
                        if (page != DigitizerPage || usage != TouchpadUsage)
                        {
                            continue;
                        }

                        touchpads.Add(Describe(path, "Precision Touchpad"));
                    }
                    else if (type == TypeKeyboard || type == TypeMouse)
                    {
                        (type == TypeKeyboard ? keyboards : mice).Add(Describe(path, null));
                    }
                }
            }
            finally
            {
                Marshal.FreeHGlobal(info);
                Marshal.FreeHGlobal(list);
            }
        }

        // Walks from the device up to the bus that found it. The name the bus read from the
        // hardware is the dependable one: a driver in between may report its own.
        private static string Describe(string path, string kind)
        {
            string name = null;
            string ids = null;
            string revision = null;
            string transport = null;
            string fallbackName = null;
            uint node;
            string instance = InstanceIdFromPath(path);
            if (instance != null && CM_Locate_DevNodeW(out node, instance, 0) == 0)
            {
                for (int depth = 0; depth < 5; depth++)
                {
                    string id = depth == 0 ? instance : DeviceId(node);
                    if (id == null)
                    {
                        break;
                    }

                    int slash = id.IndexOf('\\');
                    string enumerator = slash > 0 ? id.Substring(0, slash) : id;
                    // The highest node names the whole device ("Magic Trackpad"); one below it
                    // names a single interface of it ("Trackpad / Boot").
                    name = Property(node, BusReportedNameKey) ?? name;
                    ids = ids ?? IdsFromPath(id);
                    revision = revision ?? RevisionFromHardwareId(Property(node, HardwareIdsKey));
                    fallbackName = fallbackName ?? Property(node, DescriptionKey);
                    transport = TransportOf(enumerator);
                    uint parent;
                    if (
                        (
                            !string.Equals(enumerator, "HID", StringComparison.OrdinalIgnoreCase)
                            && id.IndexOf("&MI_", StringComparison.OrdinalIgnoreCase) < 0
                        )
                        || CM_Get_Parent(out parent, node, 0) != 0
                    )
                    {
                        break;
                    }

                    node = parent;
                }
            }

            name = name ?? ProductName(path) ?? fallbackName;
            return FormatDevice(name, ids ?? IdsFromPath(path), revision, transport, kind);
        }

        private static string DeviceId(uint node)
        {
            StringBuilder id = new StringBuilder(400);
            return CM_Get_Device_IDW(node, id, (uint)id.Capacity, 0) == 0 ? id.ToString() : null;
        }

        // A text property of a device; for a list of texts, the first.
        private static string Property(uint node, DevPropKey key)
        {
            const int Bytes = 1024;
            IntPtr buffer = Marshal.AllocHGlobal(Bytes);
            try
            {
                Marshal.WriteInt16(buffer, 0);
                uint type;
                uint size = Bytes - 2;
                if (CM_Get_DevNode_PropertyW(node, ref key, out type, buffer, ref size, 0) != 0)
                {
                    return null;
                }

                Marshal.WriteInt16(buffer, (int)Math.Min(size, Bytes - 2), 0);
                string text = Marshal.PtrToStringUni(buffer);
                return string.IsNullOrEmpty(text) ? null : text.Trim();
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        private static string DevicePath(IntPtr device)
        {
            uint chars = 0;
            GetRawInputDeviceInfoW(device, RidiDeviceName, IntPtr.Zero, ref chars);
            if (chars == 0 || chars > 4096)
            {
                return null;
            }

            IntPtr buffer = Marshal.AllocHGlobal((int)(chars + 1) * 2);
            try
            {
                uint read = GetRawInputDeviceInfoW(device, RidiDeviceName, buffer, ref chars);
                return read == uint.MaxValue || read == 0 ? null : Marshal.PtrToStringUni(buffer);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        // The name the device gives itself. Opened with no access rights, which Windows allows
        // even for keyboards and mice it holds exclusively. Null when it has none to give.
        private static string ProductName(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return null;
            }

            IntPtr file = CreateFileW(
                path,
                0,
                ShareReadWrite,
                IntPtr.Zero,
                OpenExisting,
                0,
                IntPtr.Zero
            );
            if (file == InvalidHandle || file == IntPtr.Zero)
            {
                return null;
            }

            const int Bytes = 512;
            IntPtr buffer = Marshal.AllocHGlobal(Bytes);
            try
            {
                Marshal.WriteInt16(buffer, 0);
                if (!HidD_GetProductString(file, buffer, Bytes))
                {
                    return null;
                }

                string name = Marshal.PtrToStringUni(buffer);
                return string.IsNullOrEmpty(name) ? null : name.Trim();
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
                CloseHandle(file);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DevPropKey
        {
            public Guid Category;
            public uint Id;

            public DevPropKey(Guid category, uint id)
            {
                Category = category;
                Id = id;
            }
        }

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        private static extern uint CM_Locate_DevNodeW(out uint node, string deviceId, uint flags);

        [DllImport("cfgmgr32.dll")]
        private static extern uint CM_Get_Parent(out uint parent, uint node, uint flags);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        private static extern uint CM_Get_Device_IDW(
            uint node,
            StringBuilder buffer,
            uint length,
            uint flags
        );

        [DllImport("cfgmgr32.dll")]
        private static extern uint CM_Get_DevNode_PropertyW(
            uint node,
            ref DevPropKey key,
            out uint type,
            IntPtr buffer,
            ref uint size,
            uint flags
        );

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetRawInputDeviceList(IntPtr list, ref uint count, uint size);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetRawInputDeviceInfoW(
            IntPtr device,
            uint command,
            IntPtr data,
            ref uint size
        );

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateFileW(
            string name,
            uint access,
            uint share,
            IntPtr security,
            uint disposition,
            uint flags,
            IntPtr template
        );

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);

        [DllImport("hid.dll")]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool HidD_GetProductString(IntPtr file, IntPtr buffer, uint length);
    }
}
