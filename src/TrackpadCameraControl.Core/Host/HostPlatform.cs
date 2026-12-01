using System;
using System.IO;

namespace TrackpadCameraControl.Rewrite
{
    /// <summary>
    /// Which operating system the game is running on. The one place that asks: everything that
    /// differs by platform (which capture source, key names, the QA report) goes through here,
    /// so code written for one system is never run on another.
    /// </summary>
    public static class HostPlatform
    {
        /// <summary>
        /// The systems the mod has trackpad capture for, as players read it. Add a system here
        /// when its capture ships; the mod's description and the unsupported-system dialog
        /// both use it.
        /// </summary>
        public const string SupportedSystems = "macOS and Windows";

        /// <summary>Windows: touchpad gestures come from Direct Manipulation.</summary>
        public static bool IsWindows
        {
            get
            {
                try
                {
                    return Environment.OSVersion.Platform == PlatformID.Win32NT;
                }
                catch (Exception ex)
                {
                    ModLog.WarnOnce("HostPlatform.IsWindows", ex);
                    return false;
                }
            }
        }

        /// <summary>
        /// macOS with AppKit: trackpad gestures come from AppKit. Do not use <c>File.Exists</c>
        /// on the AppKit binary: on modern macOS it lives in the dyld shared cache and the path
        /// is a broken symlink.
        /// </summary>
        public static bool IsMac
        {
            get
            {
                try
                {
                    PlatformID platform = Environment.OSVersion.Platform;
                    if (platform == PlatformID.MacOSX)
                    {
                        return true;
                    }

                    // Mono on macOS reports Unix; the framework directory exists even when the
                    // binary path does not resolve on disk.
                    return platform == PlatformID.Unix
                        && Directory.Exists("/System/Library/Frameworks/AppKit.framework");
                }
                catch (Exception ex)
                {
                    ModLog.WarnOnce("HostPlatform.IsMac", ex);
                    return false;
                }
            }
        }
    }
}
