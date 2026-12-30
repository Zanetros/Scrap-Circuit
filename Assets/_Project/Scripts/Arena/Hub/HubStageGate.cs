using System;
using ScrapCircuit.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ScrapCircuit.Arena
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class HubStageGate : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [Header("Stage Target")]
        [SerializeField] private string stageId = "stage_factory";
        [SerializeField] private string stageDisplayName = "FASE 1: A FÁBRICA";
        [SerializeField] private string targetSceneName = "Stage_Factory";
        [SerializeField] private string requiredKeyId = string.Empty;
        [SerializeField] private bool startsUnlocked = true;
        [SerializeField] private bool isPlayableScene = true;

        [Header("Interaction")]
        [SerializeField, Min(0.2f)] private float enterDwellSeconds = 0.65f;

        [Header("Visuals")]
        [SerializeField] private GameObject lockedBarrier;
        [SerializeField] private Renderer[] cableRenderers = Array.Empty<Renderer>();
        [SerializeField] private TextMesh titleLabel;
        [SerializeField] private TextMesh statusLabel;

        private MaterialPropertyBlock _propertyBlock;
        private bool _isUnlocked;
        private bool _playerInside;
        private float _dwellTimer;
        private bool _loading;

        public bool IsUnlocked => _isUnlocked;
        public string StageId => stageId;

        public void ConfigureGate(
            string id,
            string displayName,
            string sceneName,
            string keyId,
            bool initiallyUnlocked,
            bool playable)
        {
            stageId = id;
            stageDisplayName = displayName;
            targetSceneName = sceneName;
            requiredKeyId = keyId;
            startsUnlocked = initiallyUnlocked;
            isPlayableScene = playable;
        }

        public void ConfigureReferences(GameObject barrier, Renderer[] cables, TextMesh title, TextMesh status)
        {
            lockedBarrier = barrier;
            cableRenderers = cables ?? Array.Empty<Renderer>();
            titleLabel = title;
            statusLabel = status;
        }

        private void Awake()
        {
            _propertyBlock = new MaterialPropertyBlock();
            Collider col = GetComponent<Collider>();
            if (col != null)
            {
                col.isTrigger = true;
            }
        }

        private void OnEnable()
        {
            RefreshUnlockState();
        }

        private void Update()
        {
            if (!_playerInside || _loading)
            {
                return;
            }

            if (!_isUnlocked)
            {
                TryUnlockWithOwnedKey();
                return;
            }

            if (!isPlayableScene || string.IsNullOrWhiteSpace(targetSceneName))
            {
                return;
            }

            _dwellTimer += Time.deltaTime;
            if (statusLabel != null)
            {
                int pct = Mathf.Clamp(Mathf.RoundToInt((_dwellTimer / enterDwellSeconds) * 100f), 0, 100);
                statusLabel.text = $"ENERGIZANDO... {pct}%";
            }

            if (_dwellTimer >= enterDwellSeconds)
            {
                _loading = true;
                Time.timeScale = 1f;
                AudioListener.pause = false;
                SceneManager.LoadScene(targetSceneName);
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

            if (!_isUnlocked)
            {
                TryUnlockWithOwnedKey();
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (!IsPlayer(other))
            {
                return;
            }

            _playerInside = false;
            _dwellTimer = 0f;
            RefreshVisuals();
        }

        private void RefreshUnlockState()
        {
            if (startsUnlocked || string.IsNullOrWhiteSpace(requiredKeyId))
            {
                _isUnlocked = true;
                StageProgressStore.Shared.UnlockStage(stageId);
            }
            else
            {
                _isUnlocked = StageProgressStore.Shared.IsStageUnlocked(stageId);
            }

            RefreshVisuals();
        }

        private void TryUnlockWithOwnedKey()
        {
            if (StageProgressStore.Shared.TryUnlockStageWithKey(stageId, requiredKeyId))
            {
                StageProgressStore.SaveShared();
                _isUnlocked = true;
                _dwellTimer = 0f;
                RefreshVisuals();
            }
        }

        private void RefreshVisuals()
        {
            if (lockedBarrier != null)
            {
                lockedBarrier.SetActive(!_isUnlocked);
            }

            if (titleLabel != null)
            {
                titleLabel.text = stageDisplayName;
            }

            bool hasKeyWaiting = !_isUnlocked && StageProgressStore.Shared.HasKey(requiredKeyId);
            Color color;
            float emission;
            string status;

            if (_isUnlocked)
            {
                color = isPlayableScene
                    ? new Color(0.24f, 0.92f, 0.48f, 1f)
                    : new Color(0.2f, 0.85f, 1f, 1f);
                emission = 1.6f;
                status = isPlayableScene ? "PISE PARA ENTRAR" : "DESBLOQUEADA (EM BREVE)";
            }
            else if (hasKeyWaiting)
            {
                color = new Color(1f, 0.82f, 0.2f, 1f);
                emission = 2.0f;
                status = "APROXIME PARA USAR CHAVE";
            }
            else
            {
                color = new Color(0.85f, 0.25f, 0.2f, 1f);
                emission = 0.65f;
                status = "TRANCADA · CHAVE DO BOSS";
            }

            if (statusLabel != null)
            {
                statusLabel.text = status;
                statusLabel.color = color;
            }

            if (_propertyBlock == null)
            {
                _propertyBlock = new MaterialPropertyBlock();
            }

            for (int i = 0; i < cableRenderers.Length; i++)
            {
                Renderer r = cableRenderers[i];
                if (r == null)
                {
                    continue;
                }

                r.GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetColor(BaseColorId, color);
                _propertyBlock.SetColor(EmissionColorId, color * emission);
                r.SetPropertyBlock(_propertyBlock);
            }
        }

        private static bool IsPlayer(Collider other)
        {
            return other != null && (other.CompareTag(PlayerLocator.PlayerTag) ||
                (other.transform.root != null && other.transform.root.CompareTag(PlayerLocator.PlayerTag)));
        }
    }
}
