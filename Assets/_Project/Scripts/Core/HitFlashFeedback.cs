using UnityEngine;

namespace ScrapCircuit.Core
{
    /// <summary>
    /// Flashes renderers red using MaterialPropertyBlock (zero GC, no material instances)
    /// whenever HealthComponent takes damage. Works on both Player and Enemies.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(HealthComponent))]
    public sealed class HitFlashFeedback : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [Header("References")]
        [SerializeField] private Transform visualRoot;

        [Header("Flash Settings")]
        [SerializeField] private Color flashColor = new Color(1f, 0.14f, 0.14f, 1f);
        [SerializeField, Min(0.02f)] private float flashDuration = 0.1f;

        private HealthComponent _health;
        private MeshRenderer[] _renderers;
        private MaterialPropertyBlock _propertyBlock;
        private float _flashTimer;
        private bool _isFlashing;

        private void Awake()
        {
            _health = GetComponent<HealthComponent>();
            _propertyBlock = new MaterialPropertyBlock();

            Transform root = visualRoot != null ? visualRoot : transform.Find("VisualRoot");
            if (root == null) root = transform;
            _renderers = root.GetComponentsInChildren<MeshRenderer>(true);
        }

        private void OnEnable()
        {
            if (_health != null)
            {
                _health.Damaged += OnDamaged;
            }

            ClearFlash();
        }

        private void OnDisable()
        {
            if (_health != null)
            {
                _health.Damaged -= OnDamaged;
            }

            ClearFlash();
        }

        private void Update()
        {
            if (!_isFlashing)
            {
                return;
            }

            _flashTimer -= Time.deltaTime;
            if (_flashTimer <= 0f)
            {
                ClearFlash();
            }
        }

        private void OnDamaged(float _)
        {
            _flashTimer = flashDuration;
            if (!_isFlashing)
            {
                _isFlashing = true;
                ApplyFlashColor();
            }
        }

        private void ApplyFlashColor()
        {
            if (_renderers == null) return;

            _propertyBlock.SetColor(BaseColorId, flashColor);
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null)
                {
                    _renderers[i].SetPropertyBlock(_propertyBlock);
                }
            }
        }

        private void ClearFlash()
        {
            _isFlashing = false;
            _flashTimer = 0f;
            if (_renderers == null) return;

            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null)
                {
                    _renderers[i].SetPropertyBlock(null);
                }
            }
        }
    }
}
