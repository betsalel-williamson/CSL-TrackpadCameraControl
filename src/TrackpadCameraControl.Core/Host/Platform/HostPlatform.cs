using System;
using System.IO;
using System.Text;
using TrackpadCameraControl.Gestures;

namespace TrackpadCameraControl.Rewrite
{
    /// <summary>
    /// The operating system the game is running on, and everything the mod does differently
    /// there. <see cref="Current"/> is chosen once, here and nowhere else; the rest of the mod
    /// asks it to do the thing rather than asking which system this is. Each system is a
    /// subclass, so one system's code is never run, or loaded, on another.
    /// </summary>
    public abstract class HostPlatform
    {
        /// <summary>
        /// The systems the mod has trackpad capture for, as players read it. Add a system here
        /// when its capture ships; the mod's description and the unsupported-system dialog
        /// both use it.
        /// </summary>
        public const string SupportedSystems = "macOS and Windows";

        private static HostPlatform _current;

        /// <summary>The system the game is running on.</summary>
        public static HostPlatform Current
        {
            get { return _current ?? (_current = Detect()); }
        }

        /// <summary>The capture source's name for the log.</summary>
        public abstract string CaptureName { get; }

        /// <summary>Whether the mod has trackpad capture on this system.</summary>
        public virtual bool HasCapture
        {
            get { return true; }
        }

        /// <summary>This system's capture source, wired to the mod's gates.</summary>
        public abstract IGestureSource CreateCaptureSource();

        /// <summary>What this system's keyboards call the Option / Alt key.</summary>
        public virtual string OptionKeyLabel
        {
            get { return "Alt"; }
        }

        /// <summary>What this system's keyboards call the Command / Windows key.</summary>
        public virtual string CommandKeyLabel
        {
            get { return "Windows key"; }
        }

        /// <summary>
        /// QA report: the operating system, where this system knows better than the game does.
        /// Null to use the game's answer.
        /// </summary>
        public virtual string OperatingSystem
        {
            get { return null; }
        }

        /// <summary>
        /// QA report: the hardware model, when the game could not give one and this system has
        /// another way to ask. Writes nothing otherwise.
        /// </summary>
        public virtual void AppendHardwareModel(StringBuilder sb) { }

        /// <summary>QA report: what the mod can say about input devices on this system.</summary>
        public virtual void AppendInputDevices(StringBuilder sb)
        {
            sb.AppendLine("(the input devices cannot be listed on this system)");
        }

        // The one place that asks which system this is.
        private static HostPlatform Detect()
        {
            try
            {
                PlatformID platform = Environment.OSVersion.Platform;
                if (platform == PlatformID.Win32NT)
                {
                    return new WindowsPlatform();
                }

                // Mono on macOS reports Unix. Do not use File.Exists on the AppKit binary: on
                // modern macOS it lives in the dyld shared cache and the path is a broken
                // symlink; the framework directory exists.
                if (
                    platform == PlatformID.MacOSX
                    || (
                        platform == PlatformID.Unix
                        && Directory.Exists("/System/Library/Frameworks/AppKit.framework")
                    )
                )
                {
                    return new MacPlatform();
                }
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("HostPlatform.Detect", ex);
            }

            return new OtherPlatform();
        }
    }
}
