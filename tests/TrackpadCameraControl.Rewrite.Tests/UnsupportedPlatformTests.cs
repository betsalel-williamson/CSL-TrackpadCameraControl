using TrackpadCameraControl.Rewrite;
using Xunit;

namespace TrackpadCameraControl.Rewrite.Tests
{
    public class UnsupportedPlatformTests
    {
        [Fact]
        public void Applies_OnlyWhereThereIsNoCapture()
        {
            Assert.True(UnsupportedPlatform.Applies(isMac: false, isWindows: false));
            Assert.False(UnsupportedPlatform.Applies(isMac: true, isWindows: false));
            Assert.False(UnsupportedPlatform.Applies(isMac: false, isWindows: true));
        }

        [Fact]
        public void Message_OffersToSwitchOff_AndAsksForHelp()
        {
            string message = UnsupportedPlatform.Message();
            Assert.Contains("Yes: switch the mod off", message);
            Assert.Contains("No: leave it on", message);
            Assert.Contains("Linux", message);
            Assert.Contains("get in touch", message);
            // The game's dialog is narrow: no long unbroken words, and a short title.
            foreach (string word in message.Split(' ', '\n'))
            {
                Assert.True(word.Length <= 20, word);
            }

            Assert.True(UnsupportedPlatform.Title().Length <= 30);
            Assert.Contains("Linux", UnsupportedPlatform.Title());
        }

        [Fact]
        public void AppliesHere_MatchesWhetherCaptureIsSupported()
        {
            Assert.Equal(!GesturePipeline.IsCaptureSupported(), UnsupportedPlatform.AppliesHere);
        }
    }
}
