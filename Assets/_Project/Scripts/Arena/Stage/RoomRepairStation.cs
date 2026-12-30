using ScrapCircuit.Core;
using UnityEngine;

namespace ScrapCircuit.Arena
{
    [DisallowMultipleComponent]
    public sealed class RoomRepairStation : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField, Min(5f)] private float healAmount = 35f;
        [SerializeField] private Renderer padRenderer;
        [SerializeField] private TextMesh labelMesh;

        private MaterialPropertyBlock _propertyBlock;
        private bool _consumed;

        public bool IsConsumed => _consumed;

        public void ConfigureOverload(bool overloaded)
        {
            if (overloaded)
            {
                healAmount *= 1.5f;
            }

            RefreshVisual();
        }

        public void ConfigureReferences(Renderer pad, TextMesh label)
        {
            padRenderer = pad;
            labelMesh = label;
            RefreshVisual();
        }

        private void Awake()
        {
            _propertyBlock = new MaterialPropertyBlock();
            RefreshVisual();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_consumed || other == null)
            {
                return;
            }

            HealthComponent health = other.GetComponentInParent<HealthComponent>();
            if (health == null || !health.CompareTag(PlayerLocator.PlayerTag) || health.IsDead)
            {
                return;
            }

            if (health.CurrentHealth >= health.MaxHealth - 0.01f)
            {
                return;
            }

            health.Heal(healAmount);
            _consumed = true;
            RefreshVisual();
        }

        private void RefreshVisual()
        {
            Color color = _consumed
                ? new Color(0.25f, 0.3f, 0.28f, 1f)
                : CircuitBusInfo.GetColor(CircuitBusType.Workshop);

            if (padRenderer != null)
            {
                if (_propertyBlock == null)
                {
                    _propertyBlock = new MaterialPropertyBlock();
                }

                padRenderer.GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetColor(BaseColorId, color);
                _propertyBlock.SetColor(EmissionColorId, color * (_consumed ? 0.1f : 1.6f));
                padRenderer.SetPropertyBlock(_propertyBlock);
            }

            if (labelMesh != null)
            {
                labelMesh.text = _consumed ? "REPARO USADO" : $"REPARO +{Mathf.RoundToInt(healAmount)} HP";
                labelMesh.color = color;
            }
        }
    }
}
