using System;
using System.Globalization;
using System.Reflection;

namespace TrackpadCameraControl.Rewrite
{
    /// <summary>The mod's name and version as shown to players and in QA reports.</summary>
    public static class BuildIdentity
    {
        /// <summary>
        /// The assembly whose version identifies the build. The mod sets this to its own assembly;
        /// until then it is this library, which is built alongside it.
        /// </summary>
        public static Assembly ModAssembly;

        /// <summary>
        /// The mod's name with no version. It carried a "(macOS)" tag while macOS was the only
        /// platform with capture; copies from then are still recognised by
        /// <see cref="DuplicateCopies"/>.
        /// </summary>
        public const string ProductName = "Trackpad Camera Control";

        /// <summary>The line under the mod's name in Content Manager.</summary>
        public const string Description =
            "Trackpad camera — pan, pinch zoom, orbit. No middle mouse. "
            + HostPlatform.SupportedSystems
            + "; Linux not supported yet.";

        /// <summary>
        /// The mod's name in Content Manager and on its Options page. A dev build
        /// (<c>install-mod-local.sh --dev</c>) shows the full assembly version, which changes on
        /// every build, so a test build can be told from the released one at a glance.
        /// </summary>
        public static string OptionsTitle
        {
            get { return DebugPanelTitle; }
        }

        public static string DebugPanelTitle
        {
            get
            {
                // Product semver by default; assembly Major.Minor.Build.Revision only when DevBuildIdentity=true.
                string version = BuildInfo.ShowDevBuildIdentity
                    ? GetAssemblyIdentityDisplay()
                    : GetProductVersionDisplay();
                if (string.IsNullOrEmpty(version))
                {
                    return ProductName;
                }

                return ProductName + " " + version;
            }
        }

        public static bool IsDevBuild
        {
            get { return BuildInfo.ShowDevBuildIdentity; }
        }

        public static string GetProductVersionDisplay()
        {
            const string product = BuildInfo.ProductVersion;
            return string.IsNullOrEmpty(product) ? null : product;
        }

        public static string GetAssemblyBuildTimestampUtcDisplay()
        {
            const string built = BuildInfo.BuildTimestampUtc;
            return string.IsNullOrEmpty(built) ? null : built;
        }

        public static string GetAssemblyIdentityDisplay()
        {
            try
            {
                Assembly assembly = ModAssembly ?? typeof(BuildIdentity).Assembly;
                Version v = assembly.GetName().Version;
                if (v == null)
                {
                    return null;
                }

                return v.ToString();
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("BuildIdentity.GetAssemblyIdentityDisplay", ex);
                return null;
            }
        }

        public static string GetBuildInfoFooterDisplay()
        {
            if (!BuildInfo.ShowDevBuildIdentity)
            {
                return null;
            }

            string built = GetAssemblyBuildTimestampUtcDisplay();
            if (string.IsNullOrEmpty(built))
            {
                return null;
            }

            return "Built (UTC): " + built;
        }

        public static string GetBuildInfoPanelDisplay()
        {
            if (!BuildInfo.ShowDevBuildIdentity)
            {
                return null;
            }

            string builtUtc = GetAssemblyBuildTimestampUtcDisplay();
            if (string.IsNullOrEmpty(builtUtc))
            {
                return null;
            }

            if (
                !DateTime.TryParse(
                    builtUtc,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
                    out DateTime utc
                )
            )
            {
                return "Built (local): " + builtUtc;
            }

            DateTime local = utc.ToLocalTime();
            return "Built (local): "
                + local.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        }
    }
}
