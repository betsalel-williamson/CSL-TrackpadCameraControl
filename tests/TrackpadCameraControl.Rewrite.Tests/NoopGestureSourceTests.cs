using System;
using TrackpadCameraControl.Gestures;
using TrackpadCameraControl.Rewrite;
using Xunit;

namespace TrackpadCameraControl.Rewrite.Tests
{
    public class NoopGestureSourceTests
    {
        [Fact]
        public void Noop_NeverConnectsOrDequeues()
        {
            var source = new NoopGestureSource();
            Assert.False(source.IsConnected);
            source.Connect();
            Assert.False(source.IsConnected);
            Assert.False(source.TryDequeue(out _));
            source.Disconnect();
            Assert.False(source.IsConnected);
        }

        [Fact]
        public void CreateFailSoftCaptureSource_IsNoop()
        {
            IGestureSource source = GesturePipeline.CreateFailSoftCaptureSource();
            Assert.IsType<NoopGestureSource>(source);
            Assert.False(source.IsConnected);
        }

        [Fact]
        public void CurrentPlatform_OnMac_IsFoundWithoutTheAppKitBinaryFile()
        {
            // Regression: File.Exists(…/AppKit) is false under dyld shared cache.
            if (!System.IO.Directory.Exists("/System/Library/Frameworks/AppKit.framework"))
            {
                return;
            }

            Assert.IsType<MacPlatform>(HostPlatform.Current);
            Assert.IsType<AppleGestureSource>(GesturePipeline.CreateDefaultCaptureSource());
        }

        [Fact]
        public void CreateDefaultCaptureSource_IsNoopOnlyWhereThereIsNoCapture()
        {
            IGestureSource source = GesturePipeline.CreateDefaultCaptureSource();
            Assert.Equal(!HostPlatform.Current.HasCapture, source is NoopGestureSource);
        }

        [Fact]
        public void EachPlatform_NamesItsCaptureAndItsKeys()
        {
            Assert.Equal("AppKit", new MacPlatform().CaptureName);
            Assert.Equal("Option (⌥)", new MacPlatform().OptionKeyLabel);
            Assert.Equal("Command (⌘)", new MacPlatform().CommandKeyLabel);
            Assert.Equal("DirectManipulation", new WindowsPlatform().CaptureName);
            Assert.Equal("Alt", new WindowsPlatform().OptionKeyLabel);
            Assert.Equal("Windows key", new WindowsPlatform().CommandKeyLabel);
            Assert.Equal("noop", new OtherPlatform().CaptureName);
            Assert.IsType<NoopGestureSource>(new OtherPlatform().CreateCaptureSource());
        }

        [Fact]
        public void QaReport_OnASystemWithoutCapture_SaysDevicesCannotBeListed()
        {
            var sb = new System.Text.StringBuilder();
            new OtherPlatform().AppendHardwareModel(sb);
            Assert.Equal("", sb.ToString());
            new OtherPlatform().AppendInputDevices(sb);
            Assert.Contains("cannot be listed", sb.ToString());
        }

        [Fact]
        public void WindowsDeviceLine_ShowsNameAndIds()
        {
            Assert.Equal(
                "05AC:0324",
                WindowsInputDevices.IdsFromPath(
                    @"\\?\HID#VID_05AC&PID_0324&MI_01#7&1a2b&0&0000#{guid}"
                )
            );
            Assert.Equal("046D:C24E", WindowsInputDevices.IdsFromPath("hid#vid_046d&pid_c24e#x"));
            Assert.Null(WindowsInputDevices.IdsFromPath(@"\\?\ACPI#PNP0303#4&1"));
            Assert.Null(WindowsInputDevices.IdsFromPath(null));
            Assert.Equal(
                "Magic Trackpad (05AC:0324)",
                WindowsInputDevices.FormatDevice("Magic Trackpad", "05AC:0324")
            );
            Assert.Equal("05AC:0324", WindowsInputDevices.FormatDevice(null, "05AC:0324"));
            Assert.Equal("(unnamed)", WindowsInputDevices.FormatDevice(null, null));
        }
    }
}
