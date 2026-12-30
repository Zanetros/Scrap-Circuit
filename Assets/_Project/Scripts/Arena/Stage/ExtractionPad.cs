using ScrapCircuit.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ScrapCircuit.Arena
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class ExtractionPad : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private string hubSceneName = "MainHub";
        [SerializeField, Min(0.2f)] private float dwellSeconds = 0.6f;
        [SerializeField] private Renderer padRenderer;
        [SerializeField] private TextMesh labelMesh;

        private MaterialPropertyBlock _propertyBlock;
        private bool _isReady;
        private bool _playerInside;
        private float _dwellTimer;
        private bool _triggered;

        public void Configure(string targetHubScene, bool ready)
        {
            hubSceneName = string.IsNullOrWhiteSpace(targetHubScene) ? "MainHub" : targetHubScene;
            SetReady(ready);
        }

        public void SetReady(bool ready)
        {
            _isReady = ready;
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
            Collider col = GetComponent<Collider>();
            if (col != null)
            {
                col.isTrigger = true;
            }

            RefreshVisual();
        }

        private void Update()
        {
            if (!_isReady || !_playerInside || _triggered)
            {
                return;
            }

            _dwellTimer += Time.deltaTime;
            if (_dwellTimer >= dwellSeconds)
            {
                _triggered = true;
                Time.timeScale = 1f;
                AudioListener.pause = false;
                SceneManager.LoadScene(hubSceneName);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!IsPlayer(other))
            {
                return;
            }

            _playerInside = true;
            _dwellTimer = 0f;
        }

        private void OnTriggerExit(Collider other)
        {
            if (!IsPlayer(other))
            {
                return;
            }

            _playerInside = false;
            _dwellTimer = 0f;
        }

        private static bool IsPlayer(Collider other)
        {
            return other != null && (other.CompareTag(PlayerLocator.PlayerTag) ||
                (other.transform.root != null && other.transform.root.CompareTag(PlayerLocator.PlayerTag)));
        }

        private void RefreshVisual()
        {
            Color color = _isReady
                ? new Color(0.2f, 0.9f, 1f, 1f)
                : new Color(0.25f, 0.28f, 0.34f, 1f);

            if (padRenderer != null)
            {
                if (_propertyBlock == null)
                {
                    _propertyBlock = new MaterialPropertyBlock();
                }

                padRenderer.GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetColor(BaseColorId, color);
                _propertyBlock.SetColor(EmissionColorId, color * (_isReady ? 2.0f : 0.1f));
                padRenderer.SetPropertyBlock(_propertyBlock);
            }

            if (labelMesh != null)
            {
                labelMesh.text = _isReady ? "EXTRATOR\nVOLTAR AO HUB" : "PEGUE A CHAVE";
                labelMesh.color = color;
            }
        }
    }
}
