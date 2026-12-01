using System;
using System.Collections.Generic;
using TrackpadCameraControl.Rewrite;
using Xunit;

namespace TrackpadCameraControl.Rewrite.Tests
{
    /// <summary>
    /// <see cref="ModLog.Warn"/> and <see cref="ModLog.WarnOnce"/> through the test sink. Other
    /// tests may log at the same time, so each test looks only for lines naming its own site.
    /// </summary>
    public sealed class ModLogTests : IDisposable
    {
        private readonly List<string> _lines = new List<string>();

        public ModLogTests()
        {
            ModLog.ResetWarnOnce();
            ModLog.TestSink = line =>
            {
                lock (_lines)
                {
                    _lines.Add(line);
                }
            };
        }

        public void Dispose()
        {
            ModLog.ClearTestSink();
            ModLog.ResetWarnOnce();
        }

        [Fact]
        public void Warn_writes_prefixed_warning()
        {
            ModLog.Warn("ModLogTests.warn something odd");

            string line = Assert.Single(LinesNaming("ModLogTests.warn"));
            Assert.StartsWith(ModLog.Prefix + "WARN ", line);
        }

        [Fact]
        public void WarnOnce_reports_exception_type_and_message()
        {
            ModLog.WarnOnce("ModLogTests.detail", new InvalidOperationException("boom"));

            string line = Assert.Single(LinesNaming("ModLogTests.detail"));
            Assert.Contains("InvalidOperationException: boom", line);
        }

        [Fact]
        public void WarnOnce_reports_a_site_only_the_first_time()
        {
            for (int i = 0; i < 5; i++)
            {
                ModLog.WarnOnce("ModLogTests.repeat", new Exception("again"));
            }

            Assert.Single(LinesNaming("ModLogTests.repeat"));
        }

        [Fact]
        public void WarnOnce_reports_each_site_separately()
        {
            ModLog.WarnOnce("ModLogTests.siteA", new Exception("a"));
            ModLog.WarnOnce("ModLogTests.siteB", new Exception("b"));

            Assert.Single(LinesNaming("ModLogTests.siteA"));
            Assert.Single(LinesNaming("ModLogTests.siteB"));
        }

        [Fact]
        public void WarnOnce_does_not_throw_on_null_arguments()
        {
            ModLog.WarnOnce(null, null);
            ModLog.WarnOnce("ModLogTests.nullEx", null);

            Assert.Single(LinesNaming("ModLogTests.nullEx"));
        }

        private List<string> LinesNaming(string site)
        {
            lock (_lines)
            {
                return _lines.FindAll(l => l.Contains(site));
            }
        }
    }
}
