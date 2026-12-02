using System;
using System.Runtime.InteropServices;

namespace TrackpadCameraControl.Gestures
{
    /// <summary>
    /// Native (Windows). The Windows version and processor the game is really running on, for
    /// the QA report. The game's own answer cannot be used: its engine predates Windows 11 and
    /// calls it Windows 10, and an emulated game sees the emulated processor. Call on Windows
    /// only.
    /// </summary>
    public static class WindowsSystemInfo
    {
        private const int VersionInfoBytes = 284;
        private const ushort MachineArm64 = 0xAA64;
        private const ushort MachineX64 = 0x8664;
        private const ushort MachineX86 = 0x014C;

        /// <summary>Told when the version cannot be read: where, and the error.</summary>
        public static Action<string, Exception> Failed;

        /// <summary>"Windows 11 (10.0.26100) ARM64", or null when Windows will not say.</summary>
        public static string Describe()
        {
            try
            {
                IntPtr info = Marshal.AllocHGlobal(VersionInfoBytes);
                try
                {
                    for (int i = 0; i < VersionInfoBytes; i += 4)
                    {
                        Marshal.WriteInt32(info, i, 0);
                    }

                    Marshal.WriteInt32(info, VersionInfoBytes);
                    if (RtlGetVersion(info) != 0)
                    {
                        return null;
                    }

                    return Format(
                        Marshal.ReadInt32(info, 4),
                        Marshal.ReadInt32(info, 8),
                        Marshal.ReadInt32(info, 12),
                        NativeMachine()
                    );
                }
                finally
                {
                    Marshal.FreeHGlobal(info);
                }
            }
            catch (Exception ex)
            {
                Action<string, Exception> failed = Failed;
                if (failed != null)
                {
                    failed("WindowsSystemInfo.Describe", ex);
                }

                return null;
            }
        }

        /// <summary>
        /// Windows 11 kept version 10.0 and is told apart by its build number, 22000 or later.
        /// </summary>
        public static string Format(int major, int minor, int build, ushort machine)
        {
            string name =
                major == 10 && minor == 0
                    ? (build >= 22000 ? "Windows 11" : "Windows 10")
                    : "Windows " + major + "." + minor;
            string text = name + " (" + major + "." + minor + "." + build + ")";
            string processor = MachineName(machine);
            return processor == null ? text : text + " " + processor;
        }

        private static string MachineName(ushort machine)
        {
            switch (machine)
            {
                case MachineArm64:
                    return "ARM64";
                case MachineX64:
                    return "x64";
                case MachineX86:
                    return "x86";
                default:
                    return null;
            }
        }

        // The processor Windows itself runs on, which an emulated game does not see. Zero when
        // this Windows is too old to say.
        private static ushort NativeMachine()
        {
            try
            {
                ushort process;
                ushort native;
                return IsWow64Process2(GetCurrentProcess(), out process, out native)
                    ? native
                    : (ushort)0;
            }
            catch (EntryPointNotFoundException)
            {
                return 0;
            }
        }

        [DllImport("ntdll.dll")]
        private static extern int RtlGetVersion(IntPtr versionInfo);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        private static extern bool IsWow64Process2(
            IntPtr process,
            out ushort processMachine,
            out ushort nativeMachine
        );
    }
}
