using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace TrackpadCameraControl.Rewrite
{
    /// <summary>
    /// Dev build only. While a trackpad gesture runs, records what the game's camera does each
    /// rendered frame, and writes the last frames to the dev log when the gesture ends. Shows
    /// whether the camera moves when the mod has passed it nothing.
    /// </summary>
    internal sealed class DevCameraMonitor : MonoBehaviour
    {
        private const int Keep = 150;

        private readonly Queue<string> _frames = new Queue<string>();
        private CameraController _camera;
        private bool _wasActive;
        private Vector3 _target;
        private Vector3 _current;
        private Vector2 _targetAngle;
        private Vector2 _currentAngle;
        private float _targetSize;
        private float _currentSize;

        private void Update()
        {
            try
            {
                bool active = VanillaCameraSuppress.PreciseTrackpadScroll;
                if (!active && !_wasActive)
                {
                    return;
                }

                if (_camera == null)
                {
                    _camera = FindObjectOfType<CameraController>();
                    if (_camera == null)
                    {
                        return;
                    }
                }

                Vector3 target = (Vector3)GameInternals.Camera.TargetPosition.GetValue(_camera);
                Vector3 current = (Vector3)GameInternals.Camera.CurrentPosition.GetValue(_camera);
                Vector2 targetAngle = (Vector2)GameInternals.Camera.TargetAngle.GetValue(_camera);
                Vector2 currentAngle = (Vector2)GameInternals.Camera.CurrentAngle.GetValue(_camera);
                float targetSize = (float)GameInternals.Camera.TargetSize.GetValue(_camera);
                float currentSize = (float)GameInternals.Camera.CurrentSize.GetValue(_camera);

                if (_wasActive)
                {
                    var line = new StringBuilder();
                    line.Append((int)(Time.unscaledDeltaTime * 1000f));
                    Part(line, "T", target - _target);
                    Part(line, "C", current - _current);
                    Part(line, "aT", targetAngle - _targetAngle);
                    Part(line, "aC", currentAngle - _currentAngle);
                    if (Mathf.Abs(targetSize - _targetSize) > 0.0005f)
                    {
                        line.Append(" sT").Append(Number(targetSize - _targetSize));
                    }

                    if (Mathf.Abs(currentSize - _currentSize) > 0.0005f)
                    {
                        line.Append(" sC").Append(Number(currentSize - _currentSize));
                    }

                    if (_frames.Count >= Keep)
                    {
                        _frames.Dequeue();
                    }

                    _frames.Enqueue(line.ToString());
                }

                _target = target;
                _current = current;
                _targetAngle = targetAngle;
                _currentAngle = currentAngle;
                _targetSize = targetSize;
                _currentSize = currentSize;

                if (_wasActive && !active)
                {
                    // ms per frame, then what changed: T/C target and current position (x,y,z),
                    // aT/aC angles, sT/sC size. A bare number is a frame where nothing moved.
                    ModLog.Info("camera: " + string.Join(" | ", _frames.ToArray()));
                    _frames.Clear();
                }

                _wasActive = active;
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("DevCameraMonitor.Update", ex);
            }
        }

        private static void Part(StringBuilder line, string name, Vector3 d)
        {
            if (d.sqrMagnitude < 0.0000001f)
            {
                return;
            }

            line.Append(' ')
                .Append(name)
                .Append(Number(d.x))
                .Append(',')
                .Append(Number(d.y))
                .Append(',')
                .Append(Number(d.z));
        }

        private static void Part(StringBuilder line, string name, Vector2 d)
        {
            if (d.sqrMagnitude < 0.0000001f)
            {
                return;
            }

            line.Append(' ').Append(name).Append(Number(d.x)).Append(',').Append(Number(d.y));
        }

        private static string Number(float value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }
    }
}
