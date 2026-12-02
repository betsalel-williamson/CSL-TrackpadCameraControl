using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace TrackpadCameraControl.Gestures
{
    /// <summary>
    /// Native (Windows). Lists the keyboards, mice and Precision Touchpads Windows knows of,
    /// for the QA report. Read-only: it asks Raw Input for the device list and each device for
    /// its name. Call on Windows only.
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

        /// <summary>"Name (VID:PID)", or whichever half is known.</summary>
        public static string FormatDevice(string name, string ids)
        {
            bool hasName = !string.IsNullOrEmpty(name);
            bool hasIds = !string.IsNullOrEmpty(ids);
            if (hasName && hasIds)
            {
                return name + " (" + ids + ")";
            }

            return hasName ? name
                : hasIds ? ids
                : "(unnamed)";
        }

        /// <summary>"05AC:0324" from a device path that carries VID_05AC&amp;PID_0324; else null.</summary>
        public static string IdsFromPath(string path)
        {
            string vendor = HexAfter(path, "VID_");
            string product = HexAfter(path, "PID_");
            return vendor != null && product != null ? vendor + ":" + product : null;
        }

        private static string HexAfter(string path, string tag)
        {
            if (path == null)
            {
                return null;
            }

            int at = path.IndexOf(tag, StringComparison.OrdinalIgnoreCase);
            if (at < 0 || at + tag.Length + 4 > path.Length)
            {
                return null;
            }

            string hex = path.Substring(at + tag.Length, 4).ToUpperInvariant();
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

                        string ids =
                            ((uint)Marshal.ReadInt32(info, 8)).ToString("X4")
                            + ":"
                            + ((uint)Marshal.ReadInt32(info, 12)).ToString("X4");
                        touchpads.Add(
                            FormatDevice(ProductName(path), ids + " · Precision Touchpad")
                        );
                    }
                    else if (type == TypeKeyboard || type == TypeMouse)
                    {
                        string line = FormatDevice(ProductName(path), IdsFromPath(path));
                        (type == TypeKeyboard ? keyboards : mice).Add(line);
                    }
                }
            }
            finally
            {
                Marshal.FreeHGlobal(info);
                Marshal.FreeHGlobal(list);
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
