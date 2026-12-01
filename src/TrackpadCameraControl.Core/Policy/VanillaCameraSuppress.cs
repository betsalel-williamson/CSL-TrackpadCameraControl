namespace TrackpadCameraControl.Rewrite
{
    /// <summary>
    /// Per-frame Harmony buffers — not preferences. Policy lives in <see cref="InputGates"/>.
    /// </summary>
    public static class VanillaCameraSuppress
    {
        public static bool PreciseTrackpadScroll { get; set; }

        /// <summary>A menu is open, or the pointer is over the window the player last pressed on.</summary>
        public static bool MenuOrOverUi { get; set; }
    }
}
