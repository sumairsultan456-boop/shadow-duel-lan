using UnityEngine;
using ProjectCypher.Combat;

namespace ProjectCypher.Presentation
{
    /// <summary>
    /// 2D orthographic fighting camera that tracks the midpoint between both fighters,
    /// zooms smoothly based on separation distance, and applies impact screen shake on heavy hits.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class FightCameraController : MonoBehaviour
    {
        public float MinOrthoSize = 2.45f;
        public float MaxOrthoSize = 3.55f;
        public float VerticalOffset = 1.15f;
        public float FollowLerpSpeed = 10f;
        public float StageCameraBound = 4.2f;

        private Camera _cam;
        private float _shakeTimer;
        private float _shakeIntensity;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            _cam.orthographic = true;
            _cam.backgroundColor = new Color(0.06f, 0.05f, 0.07f, 1f);
        }

        public void TriggerShake(float intensity, float duration)
        {
            if (intensity > _shakeIntensity || _shakeTimer <= 0f)
            {
                _shakeIntensity = intensity;
                _shakeTimer = duration;
            }
        }

        public void UpdateCamera(FighterState f0, FighterState f1, float dt)
        {
            if (f0 == null || f1 == null || _cam == null)
                return;

            float midX = Mathf.Clamp((f0.PosX + f1.PosX) * 0.5f, -StageCameraBound, StageCameraBound);
            float midY = VerticalOffset + Mathf.Max(f0.PosY, f1.PosY) * 0.25f;

            float separation = Mathf.Abs(f0.PosX - f1.PosX);
            float t = Mathf.InverseLerp(1.6f, 6.8f, separation);
            float targetSize = Mathf.Lerp(MinOrthoSize, MaxOrthoSize, t);

            Vector3 targetPos = new Vector3(midX, midY, -10f);
            transform.position = Vector3.Lerp(transform.position, targetPos, dt * FollowLerpSpeed);
            _cam.orthographicSize = Mathf.Lerp(_cam.orthographicSize, targetSize, dt * FollowLerpSpeed);

            if (_shakeTimer > 0f)
            {
                _shakeTimer -= dt;
                Vector2 offset = Random.insideUnitCircle * _shakeIntensity;
                transform.position += new Vector3(offset.x, offset.y, 0f);
                if (_shakeTimer <= 0f)
                    _shakeIntensity = 0f;
            }
        }
    }
}
