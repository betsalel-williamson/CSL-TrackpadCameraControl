using System;
using System.Collections.Generic;
using TrackpadCameraControl.Rewrite;
using Xunit;

namespace TrackpadCameraControl.Rewrite.Tests
{
    public sealed class DuplicateCopiesTests
    {
        private static readonly ModCopy Workshop = new ModCopy
        {
            Name = "Trackpad Camera Control (macOS) 1.0.2",
            Version = new Version(1, 0, 9756, 28350),
            Workshop = true,
            Path = "/workshop/3796575080",
        };

        private static readonly ModCopy Local = new ModCopy
        {
            Name = "Trackpad Camera Control (macOS) 1.0.9831.18037",
            Version = new Version(1, 0, 9831, 18037),
            Workshop = false,
            Path = "/Mods/TrackpadCameraControl",
        };

        [Fact]
        public void One_copy_is_no_conflict()
        {
            Assert.False(DuplicateCopies.Conflict(new List<ModCopy> { Local }));
            Assert.False(DuplicateCopies.Conflict(new List<ModCopy>()));
            Assert.False(DuplicateCopies.Conflict(null));
            Assert.Empty(DuplicateCopies.ToSwitchOff(new List<ModCopy> { Local }, true));
        }

        [Fact]
        public void The_newest_copy_is_suggested_whatever_the_order()
        {
            var both = new List<ModCopy> { Workshop, Local };
            Assert.True(DuplicateCopies.Conflict(both));
            Assert.Same(Local, DuplicateCopies.Suggested(both));
            Assert.Same(Local, DuplicateCopies.Suggested(new List<ModCopy> { Local, Workshop }));
        }

        [Fact]
        public void On_a_tie_the_local_copy_is_suggested()
        {
            var sameBuild = new ModCopy
            {
                Name = Workshop.Name,
                Version = Workshop.Version,
                Workshop = false,
                Path = "/Mods/TrackpadCameraControl",
            };
            Assert.Same(
                sameBuild,
                DuplicateCopies.Suggested(new List<ModCopy> { Workshop, sameBuild })
            );
        }

        [Fact]
        public void Yes_keeps_the_suggested_copy_and_No_keeps_the_other()
        {
            var both = new List<ModCopy> { Workshop, Local };
            Assert.Equal(new[] { Workshop }, DuplicateCopies.ToSwitchOff(both, true).ToArray());
            Assert.Equal(new[] { Local }, DuplicateCopies.ToSwitchOff(both, false).ToArray());
        }

        [Fact]
        public void With_three_copies_No_changes_nothing()
        {
            var third = new ModCopy
            {
                Name = Workshop.Name,
                Version = new Version(1, 0, 9000, 1),
                Path = "/Mods/TrackpadCameraControl copy",
            };
            var all = new List<ModCopy> { Workshop, Local, third };
            Assert.Equal(2, DuplicateCopies.ToSwitchOff(all, true).Count);
            Assert.DoesNotContain(Local, DuplicateCopies.ToSwitchOff(all, true));
            Assert.Empty(DuplicateCopies.ToSwitchOff(all, false));
        }

        [Fact]
        public void The_message_says_what_each_answer_keeps()
        {
            Assert.Equal(
                "Two copies are switched on and both would move the camera.\n\n"
                    + "Yes: keep 1.0.9831.18037 (local)\nNo: keep 1.0.2 (Workshop)",
                DuplicateCopies.Message(new List<ModCopy> { Workshop, Local })
            );
            Assert.Equal("Trackpad Camera Control is switched on twice", DuplicateCopies.Title());
        }

        [Fact]
        public void The_message_fits_the_games_dialog()
        {
            // The game's Yes / No dialog shows about five lines of some 45 characters.
            string message = DuplicateCopies.Message(new List<ModCopy> { Workshop, Local });
            int lines = 0;
            foreach (string line in message.Split('\n'))
            {
                lines += Math.Max(1, (line.Length + 44) / 45);
            }

            Assert.True(lines <= 5, "the message takes " + lines + " lines");
        }

        [Fact]
        public void With_more_than_two_copies_the_message_counts_them()
        {
            var third = new ModCopy { Name = Workshop.Name, Path = "/Mods/copy" };
            string message = DuplicateCopies.Message(new List<ModCopy> { Workshop, Local, third });
            Assert.StartsWith("3 copies are switched on", message);
            Assert.Contains("Yes: keep only 1.0.9831.18037 (local)", message);
        }

        [Fact]
        public void A_copy_named_without_the_macOS_tag_reads_the_same()
        {
            Assert.Equal(
                "1.1.0 (local)",
                DuplicateCopies.Describe(new ModCopy { Name = "Trackpad Camera Control 1.1.0" })
            );
            Assert.Equal(
                "unknown version (Workshop)",
                DuplicateCopies.Describe(
                    new ModCopy { Name = "Trackpad Camera Control", Workshop = true }
                )
            );
        }

        [Fact]
        public void A_copy_without_a_version_in_its_name_still_reads()
        {
            Assert.Equal(
                "unknown version (local)",
                DuplicateCopies.Describe(new ModCopy { Path = "/x" })
            );
            Assert.Equal(
                "unknown version (Workshop)",
                DuplicateCopies.Describe(
                    new ModCopy { Name = "Trackpad Camera Control (macOS)", Workshop = true }
                )
            );
        }
    }
}
