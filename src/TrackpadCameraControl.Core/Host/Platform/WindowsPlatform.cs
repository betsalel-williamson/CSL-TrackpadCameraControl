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

        public override void AppendInputDevices(StringBuilder sb)
        {
            // Windows recognises the gestures; the mod never sees the devices themselves.
            sb.AppendLine("Trackpad capture: Windows touchpad gestures (pan, pinch, twist)");
        }
    }
}
