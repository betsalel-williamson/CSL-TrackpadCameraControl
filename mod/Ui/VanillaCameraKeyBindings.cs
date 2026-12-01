using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using ColossalFramework;
using ColossalFramework.Globalization;
using UnityEngine;

namespace TrackpadCameraControl.Rewrite
{
    internal static class VanillaCameraKeyBindings
    {
        private const string KeyNameCategory = "KEYNAME";

        private static CameraController _cachedCamera;

        internal static bool IsWatchedCameraKey(SavedInputKey key)
        {
            if (key == null)
            {
                return false;
            }

            CameraController camera = GetCameraController();
            if (camera == null)
            {
                return false;
            }

            FieldInfo[] keys = GameInternals.Camera.AllKeys;
            for (int i = 0; i < keys.Length; i++)
            {
                if (ReferenceEquals(GameInternals.Camera.ReadKey(camera, keys[i]), key))
                {
                    return true;
                }
            }

            return false;
        }

        internal static string ComputeFingerprint()
        {
            var sb = new StringBuilder(128);
            AppendLocaleFingerprint(sb, "OPTIONS", "mouseWheelZoom");
            AppendLocaleFingerprint(sb, "OPTIONS", "edgeScrolling");
            FieldInfo[] keys = GameInternals.Camera.AllKeys;
            for (int i = 0; i < keys.Length; i++)
            {
                AppendKeyFingerprint(sb, ReadCameraKey(keys[i]));
            }

            return sb.ToString();
        }

        private static void AppendLocaleFingerprint(StringBuilder sb, string category, string key)
        {
            sb.Append(category);
            sb.Append('.');
            sb.Append(key);
            sb.Append('=');
            sb.Append(TryLocale(category, key));
            sb.Append('|');
        }

        private static void AppendKeyFingerprint(StringBuilder sb, SavedInputKey key)
        {
            if (key == null)
            {
                sb.Append('|');
                return;
            }

            try
            {
                sb.Append(key.value);
                sb.Append(':');
                sb.Append(key.Key);
                sb.Append('|');
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("VanillaCameraKeyLabels.Cities.AppendKeyFingerprint", ex);
                sb.Append('|');
            }
        }

        internal static string ResolveZoomVanillaBindings()
        {
            var labels = new List<string>();
            AddLocaleLabel(labels, "OPTIONS", "mouseWheelZoom");
            AddBindingLabel(labels, GameInternals.Camera.ZoomCloserKey);
            AddBindingLabel(labels, GameInternals.Camera.ZoomAwayKey);
            return VanillaCameraKeyLabels.JoinBindingLabels(labels);
        }

        internal static string ResolvePanVanillaBindings()
        {
            var labels = new List<string>();
            AddLocaleLabel(labels, "OPTIONS", "edgeScrolling");
            AddBindingLabel(labels, GameInternals.Camera.MoveForwardKey);
            AddBindingLabel(labels, GameInternals.Camera.MoveBackwardKey);
            AddBindingLabel(labels, GameInternals.Camera.MoveLeftKey);
            AddBindingLabel(labels, GameInternals.Camera.MoveRightKey);
            return VanillaCameraKeyLabels.JoinBindingLabels(labels);
        }

        internal static string ResolveRotateVanillaBindings()
        {
            var labels = new List<string>();
            AddBindingLabel(labels, GameInternals.Camera.RotateLeftKey);
            AddBindingLabel(labels, GameInternals.Camera.RotateRightKey);
            return VanillaCameraKeyLabels.JoinBindingLabels(labels);
        }

        internal static string ResolveOrbitVanillaBindings()
        {
            return FormatBindingLabel(ReadCameraKey(GameInternals.Camera.MouseRotateKey));
        }

        private static void AddBindingLabel(List<string> labels, FieldInfo keyField)
        {
            string label = FormatBindingLabel(ReadCameraKey(keyField));
            if (!string.IsNullOrEmpty(label))
            {
                labels.Add(label);
            }
        }

        private static void AddLocaleLabel(List<string> labels, string category, string key)
        {
            string label = TryLocale(category, key);
            if (!string.IsNullOrEmpty(label))
            {
                labels.Add(label);
            }
        }

        private static string TryLocale(string category, string key)
        {
            try
            {
                if (Locale.Exists(category, key))
                {
                    return Locale.Get(category, key);
                }
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("VanillaCameraKeyLabels.Cities.TryLocale", ex);
            }

            return null;
        }

        private static string FormatBindingLabel(SavedInputKey key)
        {
            if (!IsBound(key))
            {
                return null;
            }

            try
            {
                string label = key.ToLocalizedString(KeyNameCategory);
                return string.IsNullOrEmpty(label) ? null : label;
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("VanillaCameraKeyLabels.Cities.FormatBindingLabel", ex);
                return null;
            }
        }

        private static bool IsBound(SavedInputKey key)
        {
            if (key == null)
            {
                return false;
            }

            try
            {
                if (key.value == SavedInputKey.Empty)
                {
                    return false;
                }

                return key.Key != KeyCode.None;
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("VanillaCameraKeyLabels.Cities.IsBound", ex);
                return false;
            }
        }

        private static SavedInputKey ReadCameraKey(FieldInfo keyField)
        {
            try
            {
                return GameInternals.Camera.ReadKey(GetCameraController(), keyField);
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("VanillaCameraKeyLabels.Cities.ReadCameraKey", ex);
                return null;
            }
        }

        private static CameraController GetCameraController()
        {
            try
            {
                if (_cachedCamera == null)
                {
                    _cachedCamera = UnityEngine.Object.FindObjectOfType<CameraController>();
                }
                else if (!_cachedCamera)
                {
                    _cachedCamera = UnityEngine.Object.FindObjectOfType<CameraController>();
                }
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("VanillaCameraKeyLabels.Cities.GetCameraController", ex);
                _cachedCamera = null;
            }

            return _cachedCamera;
        }
    }
}
