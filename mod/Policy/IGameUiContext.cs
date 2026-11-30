namespace TrackpadCameraControl.Rewrite
{
    /// <summary>Per-frame game UI / focus queries for <see cref="InputGates"/>.</summary>
    public interface IGameUiContext
    {
        bool IsMenuOrOptionsOpen();

        /// <summary>
        /// Pointer over the game window the player last pressed on. A window merely under the
        /// pointer does not count: gestures over it still move the camera.
        /// </summary>
        bool IsPointerOverSelectedUi();

        bool IsGameFocused();
    }
}
