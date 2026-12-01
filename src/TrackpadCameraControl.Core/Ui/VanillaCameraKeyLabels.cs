using System;
using System.Collections.Generic;

namespace TrackpadCameraControl.Rewrite
{
    /// <summary>
    /// Builds op-section body copy: gesture bindings (style table) + live Cities keymapping labels.
    /// Options uses <see cref="OpDescriptionZoom"/> etc.; Debug may use OpHeading* (title + body).
    /// </summary>
    internal static class VanillaCameraKeyLabels
    {
        internal static string JoinBindingLabels(IEnumerable<string> labels)
        {
            if (labels == null)
            {
                return null;
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var parts = new List<string>();
            foreach (string label in labels)
            {
                if (string.IsNullOrEmpty(label) || !seen.Add(label))
                {
                    continue;
                }

                parts.Add(label);
            }

            return parts.Count == 0 ? null : string.Join(" · ", parts.ToArray());
        }

        /// <summary>
        /// Keymapping line. Prefer <c>Keymapping(s): {bindings}</c>;
        /// when unbound, still name the concept (<c>Keymapping(s): none</c>).
        /// </summary>
        internal static string FormatVanillaActionLine(string bindings)
        {
            if (string.IsNullOrEmpty(bindings))
            {
                return "Keymapping(s): none";
            }

            return "Keymapping(s): " + bindings;
        }

        /// <summary>Gesture line from a settings binding pair.</summary>
        internal static string FormatGestureLine(TrackpadGestureBinding binding)
        {
            string label = TrackpadGestureCatalog.ToDisplayLabel(binding);
            if (string.IsNullOrEmpty(label))
            {
                return "Gesture(s): none";
            }

            return "Gesture(s): " + label;
        }

        /// <summary>Gesture line for an op from the live style table.</summary>
        internal static string FormatGestureLineForOp(ModSettings settings, CameraOp op)
        {
            return FormatGestureLine(TrackpadGestureCatalog.GetBinding(settings, op));
        }

        /// <summary>
        /// Options body: Gesture(s) + Keymapping(s) only. Group title is separate;
        /// meaning stays out so the section stays compact.
        /// </summary>
        private static string BuildDescription(string gestureLine, string keymappingBindings)
        {
            return gestureLine + "\n" + FormatVanillaActionLine(keymappingBindings);
        }

        private static ModSettings LabelSettings()
        {
            try
            {
                return ModState.Settings ?? ModSettings.CreateFactoryDefaults();
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("VanillaCameraKeyLabels.LabelSettings", ex);
                return ModSettings.CreateFactoryDefaults();
            }
        }

        public static string OpDescriptionZoom =>
            BuildDescription(
                FormatGestureLineForOp(LabelSettings(), CameraOp.Zoom),
                GameServices.Text(GameServices.ZoomKeys)
            );

        public static string OpHeadingZoom => "Zoom\n" + OpDescriptionZoom;

        public static string OpDescriptionPan =>
            BuildDescription(
                FormatGestureLineForOp(LabelSettings(), CameraOp.Pan),
                GameServices.Text(GameServices.PanKeys)
            );

        public static string OpHeadingPan => "Pan\n" + OpDescriptionPan;

        public static string OpDescriptionRotate =>
            BuildDescription(
                FormatGestureLineForOp(LabelSettings(), CameraOp.Rotate),
                GameServices.Text(GameServices.RotateKeys)
            );

        public static string OpHeadingRotate => "Rotate\n" + OpDescriptionRotate;

        public static string OpDescriptionOrbit =>
            BuildDescription(
                FormatGestureLineForOp(LabelSettings(), CameraOp.Orbit),
                GameServices.Text(GameServices.OrbitKeys)
            );

        public static string OpHeadingOrbit => "Orbit\n" + OpDescriptionOrbit;
    }
}
