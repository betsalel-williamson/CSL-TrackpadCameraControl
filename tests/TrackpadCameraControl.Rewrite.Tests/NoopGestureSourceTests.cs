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
        public void WindowsVersion_TellsWindows11FromWindows10ByBuild()
        {
            Assert.Equal(
                "Windows 11 (10.0.26100) ARM64",
                WindowsSystemInfo.Format(10, 0, 26100, 0xAA64)
            );
            Assert.Equal(
                "Windows 10 (10.0.19045) x64",
                WindowsSystemInfo.Format(10, 0, 19045, 0x8664)
            );
            Assert.Equal("Windows 6.3 (6.3.9600)", WindowsSystemInfo.Format(6, 3, 9600, 0));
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
                "05AC:0265",
                WindowsInputDevices.IdsFromPath(
                    @"HID\{00001124-0000-1000-8000-00805f9b34fb}_VID&000205ac_PID&0265\8&1"
                )
            );
            Assert.Equal(
                "0510",
                WindowsInputDevices.RevisionFromHardwareId(@"USB\VID_05AC&PID_0324&REV_0510&MI_01")
            );
            Assert.Equal(
                @"HID\VID_05AC&PID_0324&MI_01&Col01\8&9345add&0&0000",
                WindowsInputDevices.InstanceIdFromPath(
                    @"\\?\HID#VID_05AC&PID_0324&MI_01&Col01#8&9345add&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}"
                )
            );
            Assert.Null(WindowsInputDevices.InstanceIdFromPath("no braces here"));
            Assert.Equal("USB", WindowsInputDevices.TransportOf("usb"));
            Assert.Equal("Bluetooth", WindowsInputDevices.TransportOf("BTHENUM"));
            Assert.Equal("built-in", WindowsInputDevices.TransportOf("ACPI"));
            Assert.Null(WindowsInputDevices.TransportOf("ROOT"));
            Assert.Equal(
                "Magic Trackpad (05AC:0324 · rev 0510 · USB · Precision Touchpad)",
                WindowsInputDevices.FormatDevice(
                    "Magic Trackpad",
                    "05AC:0324",
                    "0510",
                    "USB",
                    "Precision Touchpad"
                )
            );
            Assert.Equal(
                "05AC:0324",
                WindowsInputDevices.FormatDevice(null, "05AC:0324", null, null, null)
            );
            Assert.Equal(
                "(unnamed)",
                WindowsInputDevices.FormatDevice(null, null, null, null, null)
            );
        }
    }
}
