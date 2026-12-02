using System;
using System.Text;

namespace TrackpadCameraControl.Rewrite
{
    /// <summary>
    /// The system part of the QA report: operating system, hardware model, and what the mod
    /// can say about input devices on this system, which the platform object answers.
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
            string known = HostPlatform.Current.OperatingSystem;
            if (!string.IsNullOrEmpty(known))
            {
                sb.AppendLine("OS: " + known);
                return;
            }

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

            // The game could not say; this system may have another way to ask.
            HostPlatform.Current.AppendHardwareModel(sb);
        }

        private static void AppendInputDevices(StringBuilder sb)
        {
            HostPlatform.Current.AppendInputDevices(sb);
        }
    }
}
