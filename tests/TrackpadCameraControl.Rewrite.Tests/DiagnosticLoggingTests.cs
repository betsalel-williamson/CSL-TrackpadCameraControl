using System.Collections.Generic;
using TrackpadCameraControl.Gestures;
using TrackpadCameraControl.Rewrite;
using Xunit;

namespace TrackpadCameraControl.Rewrite.Tests
{
    // The switch is one static for the whole mod, and every pipeline tick sets it: these tests
    // must not run alongside others.
    [Collection(VanillaCameraSuppressCollection.Name)]
    public class DiagnosticLoggingTests
    {
        private sealed class DescribingSource : IGestureSource, IDiagnosticSource
        {
            public bool Verbose { get; set; }

            public bool IsConnected
            {
                get { return true; }
            }

            public void Connect() { }

            public void Disconnect() { }

            public bool TryDequeue(out GestureFrame frame)
            {
                frame = default(GestureFrame);
                return false;
            }
        }

        [Fact]
        public void Detail_is_logged_only_while_diagnostics_are_on()
        {
            var lines = new List<string>();
            ModLog.TestSink = lines.Add;
            try
            {
                ModLog.Diagnostics = false;
                ModLog.Detail("quiet");
                ModLog.CaptureTrace("quiet trace");
                Assert.Empty(lines);

                ModLog.Diagnostics = true;
                ModLog.Detail("gesture: pan");
                ModLog.CaptureTrace("frame");
                Assert.Equal(2, lines.Count);
                Assert.Contains("gesture: pan", lines[0]);

                // Start, stop and failures are logged either way.
                ModLog.Diagnostics = false;
                ModLog.Info("mod enabled");
                ModLog.Warn("something failed");
                Assert.Equal(4, lines.Count);
            }
            finally
            {
                ModLog.Diagnostics = false;
                ModLog.ClearTestSink();
            }
        }

        [Fact]
        public void Off_by_default_and_copied_with_the_settings()
        {
            Assert.False(new ModSettings().DiagnosticLogging);

            var from = new ModSettings { DiagnosticLogging = true };
            var to = new ModSettings();
            to.CopyFrom(from);
            Assert.True(to.DiagnosticLogging);
        }

        [Fact]
        public void The_switch_reaches_the_log_and_the_source_on_the_next_tick()
        {
            if (BuildIdentity.IsDevBuild)
            {
                return; // a dev build logs everything whatever the switch says
            }

            var settings = new ModSettings();
            var source = new DescribingSource();
            var pipeline = new GesturePipeline(settings, source, new FakeCameraController());
            try
            {
                pipeline.Tick();
                Assert.False(ModLog.Diagnostics);
                Assert.False(source.Verbose);

                settings.DiagnosticLogging = true;
                pipeline.Tick();
                Assert.True(ModLog.Diagnostics);
                Assert.True(source.Verbose);

                settings.DiagnosticLogging = false;
                pipeline.Tick();
                Assert.False(ModLog.Diagnostics);
                Assert.False(source.Verbose);
            }
            finally
            {
                ModLog.Diagnostics = false;
            }
        }
    }
}
