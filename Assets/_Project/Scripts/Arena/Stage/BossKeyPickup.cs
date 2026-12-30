using System;
using ScrapCircuit.Core;
using UnityEngine;

namespace ScrapCircuit.Arena
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class BossKeyPickup : MonoBehaviour
    {
        [SerializeField] private string keyId = "key_factory_boss";
        [SerializeField] private string completedStageId = "stage_factory";
        [SerializeField] private float floatAmplitude = 0.18f;
        [SerializeField] private float floatFrequency = 2.5f;
        [SerializeField] private float spinSpeed = 95f;
        [SerializeField] private Transform visualRoot;

        private Vector3 _baseVisualLocalPos;
        private bool _collected;

        public event Action<string> Collected;

        public string KeyId => keyId;
        public bool IsCollected => _collected;

        public void Configure(string rewardKeyId, string stageId)
        {
            keyId = rewardKeyId;
            completedStageId = stageId;
        }

        public void ConfigureVisualRoot(Transform visual)
        {
            visualRoot = visual;
        }

        private void Awake()
        {
            Collider col = GetComponent<Collider>();
            if (col != null)
            {
                col.isTrigger = true;
            }

            if (visualRoot != null)
            {
                _baseVisualLocalPos = visualRoot.localPosition;
            }
        }

        private void Update()
        {
            if (_collected || visualRoot == null)
            {
                return;
            }

            float offset = Mathf.Sin(Time.time * floatFrequency) * floatAmplitude;
            visualRoot.localPosition = _baseVisualLocalPos + new Vector3(0f, offset, 0f);
            visualRoot.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.Self);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_collected || other == null)
            {
                return;
            }

            bool isPlayer = other.CompareTag(PlayerLocator.PlayerTag) ||
                (other.transform.root != null && other.transform.root.CompareTag(PlayerLocator.PlayerTag));
            if (!isPlayer)
            {
                return;
            }

            _collected = true;
            StageProgressStore.Shared.GrantKey(keyId);
            StageProgressStore.Shared.MarkStageCompleted(completedStageId);
            StageProgressStore.SaveShared();

            Collected?.Invoke(keyId);
            gameObject.SetActive(false);
        }
    }
}
