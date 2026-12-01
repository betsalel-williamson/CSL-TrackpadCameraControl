namespace TrackpadCameraControl.Rewrite
{
    /// <summary>
    /// What to say when the game runs on a system the mod has no trackpad capture for (Linux
    /// today): the mod loads and does nothing, so the player is offered to switch it off, and
    /// asked for help adding that system. The dialog is the game's own Yes / No.
    /// </summary>
    public static class UnsupportedPlatform
    {
        /// <summary>No capture source exists for this combination of systems.</summary>
        public static bool Applies(bool isMac, bool isWindows)
        {
            return !isMac && !isWindows;
        }

        /// <summary>Whether the system the game is running on now has no capture source.</summary>
        public static bool AppliesHere
        {
            get { return Applies(HostPlatform.IsMac, HostPlatform.IsWindows); }
        }

        /// <summary>One short line: the dialog's title bar does not wrap.</summary>
        public static string Title()
        {
            return "Linux is not supported yet";
        }

        /// <summary>
        /// Short lines: the game's dialog is narrow, and a long unbroken word such as a web
        /// address squeezes everything else. The address is in the mod's description instead.
        /// </summary>
        public static string Message()
        {
            return "Trackpad Camera Control works on "
                + HostPlatform.SupportedSystems
                + " only, so here it does nothing.\n\n"
                + "Can you help add Linux touchpad support? Please get in touch on the mod's GitHub or Workshop page.\n\n"
                + "Yes: switch the mod off\n"
                + "No: leave it on";
        }
    }
}
