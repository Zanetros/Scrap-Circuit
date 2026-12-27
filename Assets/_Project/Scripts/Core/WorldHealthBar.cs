using UnityEngine;

namespace ScrapCircuit.Core
{
    /// <summary>
    /// Lightweight, zero-GC world-space health bar rendered with quads and MaterialPropertyBlock.
    /// Updates fill and color only when HealthComponent fires HealthChanged.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldHealthBar : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [Header("References")]
        [SerializeField] private HealthComponent health;
        [SerializeField] private Transform fillTransform;
        [SerializeField] private MeshRenderer fillRenderer;

        [Header("Layout")]
        [SerializeField, Min(0.1f)] private float barWidth = 1.2f;
        [SerializeField] private bool hideWhenFull = false;

        [Header("Colors")]
        [SerializeField] private Color highHealthColor = new Color(0.22f, 0.85f, 0.45f, 1f);
        [SerializeField] private Color midHealthColor = new Color(0.96f, 0.65f, 0.12f, 1f);
        [SerializeField] private Color lowHealthColor = new Color(0.92f, 0.22f, 0.22f, 1f);

        private Camera _cachedCamera;
        private MaterialPropertyBlock _propertyBlock;
        private Vector3 _initialFillScale;
        private float _lastRatio = -1f;

        private void Awake()
        {
            _propertyBlock = new MaterialPropertyBlock();
            _cachedCamera = Camera.main;

            if (health == null)
            {
                health = GetComponentInParent<HealthComponent>();
            }

            if (fillTransform != null)
            {
                _initialFillScale = fillTransform.localScale;
            }
        }

        private void OnEnable()
        {
            if (_cachedCamera == null)
            {
                _cachedCamera = Camera.main;
            }

            if (health != null)
            {
                health.HealthChanged += OnHealthChanged;
                RefreshBar(health.CurrentHealth, health.MaxHealth);
            }
        }

        private void OnDisable()
        {
            if (health != null)
            {
                health.HealthChanged -= OnHealthChanged;
            }
        }

        private void LateUpdate()
        {
            if (_cachedCamera == null)
            {
                _cachedCamera = Camera.main;
                if (_cachedCamera == null)
                {
                    return;
                }
            }

            // Face camera cleanly for isometric readability without per-frame allocations.
            transform.rotation = _cachedCamera.transform.rotation;
        }

        private void OnHealthChanged(float current, float max)
        {
            RefreshBar(current, max);
        }

        private void RefreshBar(float current, float max)
        {
            float ratio = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            if (Mathf.Approximately(ratio, _lastRatio))
            {
                return;
            }

            _lastRatio = ratio;

            if (hideWhenFull)
            {
                bool shouldShow = ratio < 0.999f && ratio > 0f;
                if (gameObject.activeSelf != shouldShow)
                {
                    gameObject.SetActive(shouldShow);
                }
            }

            if (fillTransform != null)
            {
                Vector3 scale = _initialFillScale;
                scale.x = barWidth * ratio;
                fillTransform.localScale = scale;

                // Keep left edge anchored so the bar drains from right to left.
                float offsetX = -barWidth * 0.5f * (1f - ratio);
                Vector3 pos = fillTransform.localPosition;
                pos.x = offsetX;
                fillTransform.localPosition = pos;
            }

            if (fillRenderer != null)
            {
                Color color = ratio > 0.5f
                    ? highHealthColor
                    : (ratio > 0.25f ? midHealthColor : lowHealthColor);

                _propertyBlock.SetColor(BaseColorId, color);
                fillRenderer.SetPropertyBlock(_propertyBlock);
            }
        }
    }
}
