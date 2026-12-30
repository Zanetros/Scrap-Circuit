using System;
using ScrapCircuit.Core;
using UnityEngine;

namespace ScrapCircuit.Arena
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class ScrapPickup : MonoBehaviour
    {
        [SerializeField, Min(1)] private int scrapAmount = 15;
        [SerializeField] private float floatAmplitude = 0.16f;
        [SerializeField] private float floatFrequency = 2.8f;
        [SerializeField] private float spinSpeed = 110f;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private TextMesh labelMesh;

        private Vector3 _baseVisualLocalPos;
        private bool _collected;

        public event Action<int> Collected;

        public int ScrapAmount => scrapAmount;
        public bool IsCollected => _collected;

        public void Configure(int amount)
        {
            scrapAmount = Mathf.Max(1, amount);
            RefreshLabel();
        }

        public void ConfigureReferences(Transform visual, TextMesh label)
        {
            visualRoot = visual;
            labelMesh = label;
            RefreshLabel();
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

            RefreshLabel();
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
            ProceduralSfx.PlayScrapPickup(transform.position);
            ProceduralSfx.SpawnSparkBurst(transform.position + Vector3.up * 0.55f, new Color(1f, 0.8f, 0.2f, 1f), 14);
            Collected?.Invoke(scrapAmount);
            gameObject.SetActive(false);
        }

        private void RefreshLabel()
        {
            if (labelMesh != null)
            {
                labelMesh.text = $"+{scrapAmount} SUCATA";
            }
        }
    }
}
