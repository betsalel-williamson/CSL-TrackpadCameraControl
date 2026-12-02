namespace TrackpadCameraControl.Gestures
{
    /// <summary>
    /// A gesture source that can describe each gesture it handles to its log. Off, it does no
    /// work for it at all.
    /// </summary>
    public interface IDiagnosticSource
    {
        bool Verbose { get; set; }
    }
}
