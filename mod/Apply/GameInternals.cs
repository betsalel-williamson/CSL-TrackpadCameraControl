using System;
using System.Collections.Generic;
using System.Reflection;
using ColossalFramework;
using HarmonyLib;

namespace TrackpadCameraControl.Rewrite
{
    /// <summary>
    /// The one place the mod names the game's private members. Each handle is looked up once, when
    /// its group is first used; a member the game no longer has leaves its handle null and is listed
    /// by <see cref="LogMissingOnce"/>. Callers check for null and fail soft.
    /// </summary>
    public static class GameInternals
    {
        private const BindingFlags AnyInstance =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly List<string> MissingMembers = new List<string>();
        private static bool _missingLogged;

        /// <summary>
        /// Looks up every handle and writes one warning naming those the game does not have.
        /// Call once the game's types and Harmony are loaded (after patching). Does nothing the second time.
        /// </summary>
        public static void LogMissingOnce()
        {
            if (_missingLogged)
            {
                return;
            }

            _missingLogged = true;
            try
            {
                Camera.Touch();
                BuildingPlacement.Touch();
                KeymappingPanel.Touch();
                Input.Touch();
                string[] missing;
                lock (MissingMembers)
                {
                    missing = MissingMembers.ToArray();
                }

                if (missing.Length > 0)
                {
                    ModLog.Warn(
                        "game members not found (the related feature is off): "
                            + string.Join(", ", missing)
                    );
                }
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("GameInternals.LogMissingOnce", ex);
            }
        }

        /// <summary>CameraController: where the camera is heading, and its key bindings.</summary>
        public static class Camera
        {
            public static readonly FieldInfo TargetSize = Field(
                typeof(CameraController),
                "m_targetSize"
            );
            public static readonly FieldInfo CurrentSize = Field(
                typeof(CameraController),
                "m_currentSize"
            );
            public static readonly FieldInfo TargetPosition = Field(
                typeof(CameraController),
                "m_targetPosition"
            );
            public static readonly FieldInfo CurrentPosition = Field(
                typeof(CameraController),
                "m_currentPosition"
            );
            public static readonly FieldInfo TargetAngle = Field(
                typeof(CameraController),
                "m_targetAngle"
            );
            public static readonly FieldInfo CurrentAngle = Field(
                typeof(CameraController),
                "m_currentAngle"
            );
            public static readonly FieldInfo AngleVelocity = Field(
                typeof(CameraController),
                "m_angleVelocity"
            );

            public static readonly FieldInfo ZoomCloserKey = Field(
                typeof(CameraController),
                "m_cameraZoomCloser"
            );
            public static readonly FieldInfo ZoomAwayKey = Field(
                typeof(CameraController),
                "m_cameraZoomAway"
            );
            public static readonly FieldInfo MoveForwardKey = Field(
                typeof(CameraController),
                "m_cameraMoveForward"
            );
            public static readonly FieldInfo MoveBackwardKey = Field(
                typeof(CameraController),
                "m_cameraMoveBackward"
            );
            public static readonly FieldInfo MoveLeftKey = Field(
                typeof(CameraController),
                "m_cameraMoveLeft"
            );
            public static readonly FieldInfo MoveRightKey = Field(
                typeof(CameraController),
                "m_cameraMoveRight"
            );
            public static readonly FieldInfo RotateLeftKey = Field(
                typeof(CameraController),
                "m_cameraRotateLeft"
            );
            public static readonly FieldInfo RotateRightKey = Field(
                typeof(CameraController),
                "m_cameraRotateRight"
            );
            public static readonly FieldInfo MouseRotateKey = Field(
                typeof(CameraController),
                "m_cameraMouseRotate"
            );

            /// <summary>Every key binding above, in a fixed order.</summary>
            public static readonly FieldInfo[] AllKeys =
            {
                ZoomCloserKey,
                ZoomAwayKey,
                MoveForwardKey,
                MoveBackwardKey,
                MoveLeftKey,
                MoveRightKey,
                RotateLeftKey,
                RotateRightKey,
                MouseRotateKey,
            };

            /// <summary>The binding held in <paramref name="keyField"/>, or null.</summary>
            public static SavedInputKey ReadKey(CameraController camera, FieldInfo keyField)
            {
                if (camera == null || keyField == null)
                {
                    return null;
                }

                return keyField.GetValue(camera) as SavedInputKey;
            }

            /// <summary>Forces the lookups above to run now.</summary>
            internal static bool Touch()
            {
                return TargetSize != null;
            }
        }

        /// <summary>The game methods the mod patches to share input with the game's camera.</summary>
        public static class Input
        {
            /// <summary>CameraController: the wheel zooming the camera.</summary>
            public static readonly MethodInfo CameraScrollWheel = Method(
                typeof(CameraController),
                "HandleScrollWheelEvent"
            );

            /// <summary>CameraController: mouse drags turning and tilting the camera.</summary>
            public static readonly MethodInfo CameraMouse = Method(
                typeof(CameraController),
                "HandleMouseEvents"
            );

            /// <summary>UIComponent: the wheel handed to the control under the pointer.</summary>
            public static readonly MethodInfo UiWheelDelivery = Method(
                typeof(ColossalFramework.UI.UIComponent),
                "OnMouseWheelEvenIfInactive"
            );

            /// <summary>SavedInputKey: a key binding being changed.</summary>
            public static readonly MethodInfo KeyBindingSetter = Setter(
                typeof(SavedInputKey),
                "value"
            );

            private static MethodInfo Setter(Type type, string property)
            {
                MethodInfo setter = null;
                try
                {
                    setter = AccessTools.PropertySetter(type, property);
                }
                catch (Exception ex)
                {
                    ModLog.WarnOnce("GameInternals." + type.Name + "." + property, ex);
                }

                if (setter == null)
                {
                    NoteMissing(type.Name + "." + property + " (set)");
                }

                return setter;
            }

            /// <summary>Forces the lookups above to run now. Needs Harmony to be loaded.</summary>
            internal static bool Touch()
            {
                return CameraScrollWheel != null;
            }
        }

        /// <summary>BuildingTool: the angles its placement ghost is drawn with.</summary>
        public static class BuildingPlacement
        {
            private static readonly FieldInfo MouseAngle = Field(
                typeof(BuildingTool),
                "m_mouseAngle"
            );
            private static readonly FieldInfo CachedAngle = Field(
                typeof(BuildingTool),
                "m_cachedAngle"
            );
            private static readonly FieldInfo AngleChanged = Field(
                typeof(BuildingTool),
                "m_angleChanged"
            );

            /// <summary>Turns the ghost the tool is drawing by <paramref name="deltaRadians"/>.</summary>
            public static void TurnGhost(BuildingTool tool, float deltaRadians)
            {
                AddToFloat(MouseAngle, tool, deltaRadians);
                AddToFloat(CachedAngle, tool, deltaRadians);
                if (AngleChanged != null)
                {
                    AngleChanged.SetValue(tool, true);
                }
            }

            private static void AddToFloat(FieldInfo field, object target, float delta)
            {
                if (field == null)
                {
                    return;
                }

                object raw = field.GetValue(target);
                if (raw is float value)
                {
                    field.SetValue(target, value + delta);
                }
            }

            /// <summary>The angles the tool holds, for the dev log and in-game scenarios.</summary>
            public static string Describe(BuildingTool tool)
            {
                return "angle="
                    + tool.m_angle
                    + " mouse="
                    + (MouseAngle != null ? MouseAngle.GetValue(tool) : "?")
                    + " cached="
                    + (CachedAngle != null ? CachedAngle.GetValue(tool) : "?")
                    + " relocate="
                    + tool.m_relocate;
            }

            /// <summary>The angle the ghost is drawn at, in radians; NaN when unknown.</summary>
            public static float DrawnAngle(BuildingTool tool)
            {
                object raw = CachedAngle != null ? CachedAngle.GetValue(tool) : null;
                return raw is float value ? value : float.NaN;
            }

            /// <summary>Forces the lookups above to run now.</summary>
            internal static bool Touch()
            {
                return MouseAngle != null;
            }
        }

        /// <summary>The Options pages' methods that run when key bindings change.</summary>
        public static class KeymappingPanel
        {
            // Refreshing is the key mapping page's own; resetting and clearing every binding are
            // buttons on the Misc page.
            public static readonly MethodInfo Refresh = PanelMethod(
                "OptionsKeymappingPanel",
                "RefreshKeyMapping"
            );
            public static readonly MethodInfo Reset = PanelMethod(
                "OptionsMiscPanel",
                "ResetKeyMapping"
            );
            public static readonly MethodInfo Clear = PanelMethod(
                "OptionsMiscPanel",
                "OnClearKeyMapping"
            );

            private static MethodInfo PanelMethod(string typeName, string name)
            {
                MethodInfo method = null;
                try
                {
                    Type type = AccessTools.TypeByName(typeName);
                    method = type == null ? null : AccessTools.Method(type, name);
                }
                catch (Exception ex)
                {
                    ModLog.WarnOnce("GameInternals.KeymappingPanel." + name, ex);
                }

                if (method == null)
                {
                    NoteMissing(typeName + "." + name);
                }

                return method;
            }

            /// <summary>Forces the lookups above to run now. Needs Harmony to be loaded.</summary>
            internal static bool Touch()
            {
                return Refresh != null;
            }
        }

        /// <summary>
        /// UIComponent: the game's own delivery of the mouse wheel to the control under the
        /// pointer. Used by the dev game tests to send a wheel event the way the game does.
        /// </summary>
        public static class UiWheel
        {
            private static MethodInfo Deliver
            {
                get { return Input.UiWheelDelivery; }
            }

            /// <summary>Sends <paramref name="notches"/> of wheel to the control. False if it cannot.</summary>
            public static bool Send(ColossalFramework.UI.UIComponent control, float notches)
            {
                if (Deliver == null || control == null)
                {
                    return false;
                }

                ConstructorInfo best = null;
                foreach (
                    ConstructorInfo c in typeof(ColossalFramework.UI.UIMouseEventParameter).GetConstructors(
                        AnyInstance
                    )
                )
                {
                    if (best == null || c.GetParameters().Length > best.GetParameters().Length)
                    {
                        best = c;
                    }
                }

                if (best == null)
                {
                    return false;
                }

                ParameterInfo[] ps = best.GetParameters();
                object[] args = new object[ps.Length];
                for (int i = 0; i < ps.Length; i++)
                {
                    Type t = ps[i].ParameterType;
                    if (t == typeof(ColossalFramework.UI.UIComponent))
                    {
                        args[i] = control;
                    }
                    else if (t == typeof(float))
                    {
                        args[i] = notches;
                    }
                    else
                    {
                        args[i] = t.IsValueType ? Activator.CreateInstance(t) : null;
                    }
                }

                Deliver.Invoke(control, new object[] { best.Invoke(args) });
                return true;
            }
        }

        private static MethodInfo Method(Type type, string name)
        {
            MethodInfo method = null;
            try
            {
                method = AccessTools.Method(type, name);
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("GameInternals." + type.Name + "." + name, ex);
            }

            if (method == null)
            {
                NoteMissing(type.Name + "." + name);
            }

            return method;
        }

        private static FieldInfo Field(Type type, string name)
        {
            FieldInfo field = null;
            try
            {
                field = type.GetField(name, AnyInstance);
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("GameInternals." + type.Name + "." + name, ex);
            }

            if (field == null)
            {
                NoteMissing(type.Name + "." + name);
            }

            return field;
        }

        private static void NoteMissing(string member)
        {
            lock (MissingMembers)
            {
                MissingMembers.Add(member);
            }
        }
    }
}
