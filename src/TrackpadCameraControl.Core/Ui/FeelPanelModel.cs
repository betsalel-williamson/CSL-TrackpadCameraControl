using System.Collections.Generic;

namespace TrackpadCameraControl.Rewrite
{
    /// <summary>
    /// What the Options page and the Debug panel show for each catalog control and its live
    /// value, with no game UI type involved.
    /// </summary>
    public static class FeelPanelModel
    {
        public static IList<FeelPanelEntry> Build(FeelEditor editor)
        {
            return Build(editor, FeelHostKind.Debug);
        }

        public static IList<FeelPanelEntry> Build(FeelEditor editor, FeelHostKind host)
        {
            var list = new List<FeelPanelEntry>();
            if (editor == null || editor.Settings == null)
            {
                return list;
            }

            ModSettings settings = editor.Settings;
            ModSettings factory = ModSettings.CreateFactoryDefaults();
            foreach (FeelControlDescriptor d in OptionsHost.BuildDescriptors(host))
            {
                FeelControlKind toolkit = FeelHostMapping.MapKind(d.Kind);
                var entry = new FeelPanelEntry
                {
                    Section = d.Section,
                    Id = d.Id,
                    Label = d.Label,
                    CatalogKind = d.Kind,
                    ToolkitKind = toolkit,
                };

                switch (d.Id)
                {
                    case "feelPreset":
                        entry.ValueKind = "dropdown";
                        entry.TextValue = settings.ActiveFeelPresetName;
                        break;
                    case "saveAs":
                    case "deletePreset":
                    case "reset":
                        entry.ValueKind = "button";
                        break;
                    case "showDebugPanel":
                        entry.ValueKind = "toggle";
                        entry.BoolValue = settings.AssistUiEnabled;
                        break;
                    case "zoomSensitivity":
                        entry.ValueKind = toolkit == FeelControlKind.Numeric ? "numeric" : "slider";
                        entry.NumericValue =
                            toolkit == FeelControlKind.Numeric
                                ? settings.ZoomGain
                                : FeelMath.GainToSensitivityUi(settings.ZoomGain, factory.ZoomGain);
                        break;
                    case "panSensitivityX":
                        entry.ValueKind = toolkit == FeelControlKind.Numeric ? "numeric" : "slider";
                        entry.NumericValue =
                            toolkit == FeelControlKind.Numeric
                                ? settings.PanGainX
                                : FeelMath.GainToSensitivityUi(settings.PanGainX, factory.PanGainX);
                        break;
                    case "panSensitivityY":
                        entry.ValueKind = toolkit == FeelControlKind.Numeric ? "numeric" : "slider";
                        entry.NumericValue =
                            toolkit == FeelControlKind.Numeric
                                ? settings.PanGainY
                                : FeelMath.GainToSensitivityUi(settings.PanGainY, factory.PanGainY);
                        break;
                    case "rotateSensitivity":
                        entry.ValueKind = toolkit == FeelControlKind.Numeric ? "numeric" : "slider";
                        entry.NumericValue =
                            toolkit == FeelControlKind.Numeric
                                ? settings.RotateGain
                                : FeelMath.GainToSensitivityUi(
                                    settings.RotateGain,
                                    factory.RotateGain
                                );
                        break;
                    case "orbitYawSensitivity":
                        entry.ValueKind = toolkit == FeelControlKind.Numeric ? "numeric" : "slider";
                        entry.NumericValue =
                            toolkit == FeelControlKind.Numeric
                                ? settings.OrbitYawGain
                                : FeelMath.GainToSensitivityUi(
                                    settings.OrbitYawGain,
                                    factory.OrbitYawGain
                                );
                        break;
                    case "orbitPitchSensitivity":
                        entry.ValueKind = toolkit == FeelControlKind.Numeric ? "numeric" : "slider";
                        entry.NumericValue =
                            toolkit == FeelControlKind.Numeric
                                ? settings.OrbitPitchGain
                                : FeelMath.GainToSensitivityUi(
                                    settings.OrbitPitchGain,
                                    factory.OrbitPitchGain
                                );
                        break;
                    case "zoomDeadband":
                        entry.ValueKind = "numeric";
                        entry.NumericValue = settings.PinchDeadband;
                        break;
                    case "panDeadband":
                    case "orbitDeadband":
                        entry.ValueKind = "numeric";
                        entry.NumericValue = settings.MotionDeadband;
                        break;
                    case "rotateDeadband":
                        entry.ValueKind = "numeric";
                        entry.NumericValue = settings.RotateDeadband;
                        break;
                    default:
                        entry.ValueKind =
                            toolkit == FeelControlKind.Button ? "button"
                            : toolkit == FeelControlKind.Dropdown ? "dropdown"
                            : toolkit == FeelControlKind.Checkbox ? "toggle"
                            : "numeric";
                        break;
                }

                list.Add(entry);
            }

            return list;
        }
    }
}
