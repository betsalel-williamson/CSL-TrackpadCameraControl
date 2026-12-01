using System;
#if HAS_CITIES
using UnityEngine;
#endif

namespace TrackpadCameraControl.Rewrite
{
    /// <summary>
    /// Thin Cities camera adapter: queue-only orbit; CameraController fields come from <see cref="GameInternals.Camera"/>.
    /// </summary>
    public class CitiesCameraAdapter : ICameraController
    {
        private object _cachedController;
        private float _pendingYaw;
        private float _pendingPitch;

        public float Size
        {
            get
            {
                if (!TryGetController(out object cam) || GameInternals.Camera.TargetSize == null)
                {
                    return float.NaN;
                }

                return (float)GameInternals.Camera.TargetSize.GetValue(cam);
            }
            set
            {
                if (!TryGetController(out object cam) || GameInternals.Camera.TargetSize == null)
                {
                    return;
                }

                GameInternals.Camera.TargetSize.SetValue(cam, value);
                if (GameInternals.Camera.CurrentSize != null)
                {
                    GameInternals.Camera.CurrentSize.SetValue(cam, value);
                }
            }
        }

        public float TargetX
        {
            get { return GetPositionComponent(0); }
            set { SetPositionComponent(0, value); }
        }

        public float TargetY
        {
            get { return GetPositionComponent(1); }
            set { SetPositionComponent(1, value); }
        }

        public float TargetZ
        {
            get { return GetPositionComponent(2); }
            set { SetPositionComponent(2, value); }
        }

        public float AngleX
        {
            get { return GetAngleComponent(0); }
            set { SetAngleComponent(0, value); }
        }

        public float AngleY
        {
            get { return GetAngleComponent(1); }
            set { SetAngleComponent(1, value); }
        }

        public void ClampPanTarget(ref float x, ref float z)
        {
#if HAS_CITIES
            try
            {
                GameAreaManager areas = GameAreaManager.instance;
                if (areas == null)
                {
                    return;
                }

                float y = TargetY;
                if (float.IsNaN(y))
                {
                    y = 0f;
                }

                Vector3 position = new Vector3(x, y, z);
                areas.ClampPoint(ref position);
                x = position.x;
                z = position.z;
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("CitiesCameraAdapter.ClampPanTarget", ex);
            }
#endif
        }

        public void AddAngleVelocity(float yawDelta, float pitchDelta)
        {
            if (yawDelta == 0f && pitchDelta == 0f)
            {
                return;
            }

            _pendingYaw += yawDelta;
            _pendingPitch += pitchDelta;
        }

        public void FlushPendingAngleVelocity(float deltaTimeSeconds)
        {
            if (
                (_pendingYaw == 0f && _pendingPitch == 0f)
                || !TryGetController(out object cam)
                || GameInternals.Camera.AngleVelocity == null
            )
            {
                _pendingYaw = 0f;
                _pendingPitch = 0f;
                return;
            }

            float dt = deltaTimeSeconds;
            if (dt < 0.001f)
            {
                dt = 0.001f;
            }

            float yawDelta = _pendingYaw / dt;
            float pitchDelta = _pendingPitch / dt;
            _pendingYaw = 0f;
            _pendingPitch = 0f;

            object vec = GameInternals.Camera.AngleVelocity.GetValue(cam);
            if (vec == null)
            {
                return;
            }

            Type vectorType = GameInternals.Camera.AngleVelocity.FieldType;
            float x = GameInternals.Vectors.Get(vec, 0);
            float y = GameInternals.Vectors.Get(vec, 1);
            if (float.IsNaN(x))
            {
                x = 0f;
            }

            if (float.IsNaN(y))
            {
                y = 0f;
            }

            object next = GameInternals.Vectors.With(vec, vectorType, 0, x + yawDelta);
            next = GameInternals.Vectors.With(next, vectorType, 1, y + pitchDelta);
            GameInternals.Camera.AngleVelocity.SetValue(cam, next);
        }

        public void ClearPendingAngleVelocity()
        {
            _pendingYaw = 0f;
            _pendingPitch = 0f;
        }

        public void ClearAngleVelocity(bool yaw, bool pitch)
        {
            if (yaw)
            {
                _pendingYaw = 0f;
            }

            if (pitch)
            {
                _pendingPitch = 0f;
            }

            if (
                !TryGetController(out object cam)
                || GameInternals.Camera.AngleVelocity == null
                || (!yaw && !pitch)
            )
            {
                return;
            }

            object vec = GameInternals.Camera.AngleVelocity.GetValue(cam);
            if (vec == null)
            {
                return;
            }

            Type vectorType = GameInternals.Camera.AngleVelocity.FieldType;
            float x = GameInternals.Vectors.Get(vec, 0);
            float y = GameInternals.Vectors.Get(vec, 1);
            if (float.IsNaN(x))
            {
                x = 0f;
            }

            if (float.IsNaN(y))
            {
                y = 0f;
            }

            if (yaw)
            {
                x = 0f;
            }

            if (pitch)
            {
                y = 0f;
            }

            object next = GameInternals.Vectors.With(vec, vectorType, 0, x);
            next = GameInternals.Vectors.With(next, vectorType, 1, y);
            GameInternals.Camera.AngleVelocity.SetValue(cam, next);
        }

        private float GetPositionComponent(int index)
        {
            if (!TryGetController(out object cam) || GameInternals.Camera.TargetPosition == null)
            {
                return float.NaN;
            }

            return GameInternals.Vectors.Get(
                GameInternals.Camera.TargetPosition.GetValue(cam),
                index
            );
        }

        private void SetPositionComponent(int index, float value)
        {
            if (!TryGetController(out object cam) || GameInternals.Camera.TargetPosition == null)
            {
                return;
            }

            object vec = GameInternals.Camera.TargetPosition.GetValue(cam);
            vec = GameInternals.Vectors.With(
                vec,
                GameInternals.Camera.TargetPosition.FieldType,
                index,
                value
            );
            GameInternals.Camera.TargetPosition.SetValue(cam, vec);
            if (GameInternals.Camera.CurrentPosition != null)
            {
                GameInternals.Camera.CurrentPosition.SetValue(cam, vec);
            }
        }

        private float GetAngleComponent(int index)
        {
            if (!TryGetController(out object cam) || GameInternals.Camera.TargetAngle == null)
            {
                return float.NaN;
            }

            return GameInternals.Vectors.Get(GameInternals.Camera.TargetAngle.GetValue(cam), index);
        }

        private void SetAngleComponent(int index, float value)
        {
            if (!TryGetController(out object cam) || GameInternals.Camera.TargetAngle == null)
            {
                return;
            }

            Type vectorType = GameInternals.Camera.TargetAngle.FieldType;
            object target = GameInternals.Camera.TargetAngle.GetValue(cam);
            target = GameInternals.Vectors.With(target, vectorType, index, value);
            GameInternals.Camera.TargetAngle.SetValue(cam, target);

            if (GameInternals.Camera.CurrentAngle != null)
            {
                object current = GameInternals.Camera.CurrentAngle.GetValue(cam);
                current = GameInternals.Vectors.With(current, vectorType, index, value);
                GameInternals.Camera.CurrentAngle.SetValue(cam, current);
            }
        }

        private bool TryGetController(out object cam)
        {
            cam = null;
            if (GameInternals.Camera.TargetSize == null)
            {
                return false;
            }

            if (_cachedController != null)
            {
#if HAS_CITIES
                var mb = _cachedController as MonoBehaviour;
                if (mb != null && mb)
                {
                    cam = _cachedController;
                    return true;
                }

                _cachedController = null;
#else
                cam = _cachedController;
                return true;
#endif
            }

#if HAS_CITIES
            cam = UnityEngine.Object.FindObjectOfType<CameraController>();
#else
            cam = null;
#endif
            if (cam == null)
            {
                return false;
            }

            _cachedController = cam;
            return true;
        }
    }
}
