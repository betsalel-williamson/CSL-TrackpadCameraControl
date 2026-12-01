using System;
using System.Text;
using TrackpadCameraControl.Gestures;

namespace TrackpadCameraControl.Rewrite
{
    /// <summary>
    /// The system part of the QA report: operating system, hardware model, and what the mod
    /// can say about input devices on this system. Reading the devices is native code, in the
    /// gesture library.
    /// </summary>
    internal static class QaSystemInfo
    {
        internal static void AppendSection(StringBuilder sb)
        {
            sb.AppendLine();
            sb.AppendLine("--- System ---");
            AppendOperatingSystem(sb);
            AppendHardware(sb);
            sb.AppendLine();
            sb.AppendLine("--- Input devices ---");
            AppendInputDevices(sb);
        }

        private static void AppendOperatingSystem(StringBuilder sb)
        {
            try
            {
                string os = GameServices.Text(GameServices.OperatingSystem);
                if (!string.IsNullOrEmpty(os))
                {
                    sb.AppendLine("OS: " + os);
                    return;
                }
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("QaSystemInfo.AppendOperatingSystem", ex);
            }

            sb.AppendLine("OS: " + Environment.OSVersion);
        }

        private static void AppendHardware(StringBuilder sb)
        {
            try
            {
                string model = GameServices.Text(GameServices.DeviceModel);
                if (!string.IsNullOrEmpty(model))
                {
                    sb.AppendLine("Model: " + model);
                    return;
                }
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("QaSystemInfo.AppendHardware", ex);
            }

            string macModel = AppleInputDevices.HardwareModel();
            if (!string.IsNullOrEmpty(macModel))
            {
                sb.AppendLine("Model: " + macModel);
            }
        }

        private static void AppendInputDevices(StringBuilder sb)
        {
            if (HostPlatform.IsWindows)
            {
                // Windows recognises the gestures; the mod never sees the devices themselves.
                sb.AppendLine("Trackpad capture: Windows touchpad gestures (pan, pinch, twist)");
                return;
            }

            AppleInputDevices.Failed = ModLog.WarnOnce;
            if (!AppleInputDevices.AppendInputDevices(sb))
            {
                sb.AppendLine("(the input devices cannot be listed on this system)");
            }
        }
    }
}
