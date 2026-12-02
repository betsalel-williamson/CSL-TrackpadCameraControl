using System.Text;
using TrackpadCameraControl.Gestures;

namespace TrackpadCameraControl.Rewrite
{
    /// <summary>macOS: trackpad gestures come from AppKit.</summary>
    public sealed class MacPlatform : HostPlatform
    {
        public override string CaptureName
        {
            get { return "AppKit"; }
        }

        public override string OptionKeyLabel
        {
            get { return "Option (⌥)"; }
        }

        public override string CommandKeyLabel
        {
            get { return "Command (⌘)"; }
        }

        public override IGestureSource CreateCaptureSource()
        {
            var apple = new AppleGestureSource();
            apple.ShouldCapture = InputGates.ShouldCaptureGestures;
            apple.PreciseScrollChanged = precise =>
            {
                VanillaCameraSuppress.PreciseTrackpadScroll = precise;
            };
            return apple;
        }

        public override void AppendHardwareModel(StringBuilder sb)
        {
            string model = AppleInputDevices.HardwareModel();
            if (!string.IsNullOrEmpty(model))
            {
                sb.AppendLine("Model: " + model);
            }
        }

        public override void AppendInputDevices(StringBuilder sb)
        {
            AppleInputDevices.Failed = ModLog.WarnOnce;
            if (!AppleInputDevices.AppendInputDevices(sb))
            {
                base.AppendInputDevices(sb);
            }
        }
    }
}
