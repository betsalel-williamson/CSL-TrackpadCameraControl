using TrackpadCameraControl.Gestures;

namespace TrackpadCameraControl.Rewrite
{
    /// <summary>
    /// A system the mod has no trackpad capture for (Linux today): the mod loads, does nothing,
    /// and offers to switch itself off.
    /// </summary>
    public sealed class OtherPlatform : HostPlatform
    {
        public override string CaptureName
        {
            get { return "noop"; }
        }

        public override bool HasCapture
        {
            get { return false; }
        }

        public override IGestureSource CreateCaptureSource()
        {
            return new NoopGestureSource();
        }
    }
}
