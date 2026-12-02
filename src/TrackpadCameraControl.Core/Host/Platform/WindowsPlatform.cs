using System.Text;
using TrackpadCameraControl.Gestures;

namespace TrackpadCameraControl.Rewrite
{
    /// <summary>Windows: touchpad gestures come from Windows' own recognisers.</summary>
    public sealed class WindowsPlatform : HostPlatform
    {
        public override string CaptureName
        {
            get { return "DirectManipulation"; }
        }

        public override IGestureSource CreateCaptureSource()
        {
            var windows = new WindowsGestureSource();
            windows.ShouldCapture = InputGates.ShouldCaptureGestures;
            windows.PreciseScrollChanged = precise =>
            {
                VanillaCameraSuppress.PreciseTrackpadScroll = precise;
            };
            windows.Log = line => ModLog.Info("capture: " + line);
            return windows;
        }

        public override string OperatingSystem
        {
            get
            {
                // The game's engine predates Windows 11 and reports it as Windows 10.
                WindowsSystemInfo.Failed = ModLog.WarnOnce;
                return WindowsSystemInfo.Describe();
            }
        }

        public override void AppendInputDevices(StringBuilder sb)
        {
            WindowsInputDevices.Failed = ModLog.WarnOnce;
            if (!WindowsInputDevices.AppendInputDevices(sb))
            {
                base.AppendInputDevices(sb);
            }
        }
    }
}
