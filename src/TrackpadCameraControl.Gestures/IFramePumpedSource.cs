namespace TrackpadCameraControl.Gestures
{
    /// <summary>
    /// A gesture source that collects its gestures when asked, once per rendered frame, on the
    /// thread that owns the game window. Without the call it falls back to its own timer.
    /// </summary>
    public interface IFramePumpedSource
    {
        void OnFrame();
    }
}
