using UnityEngine;

namespace ScrapCircuit.Circuit
{
    [DisallowMultipleComponent]
    public sealed class PickupRangeArrowIndicator : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [Header("Arrow Appearance")]
        [SerializeField, Min(0.05f)] private float triangleWidth = 0.34f;
        [SerializeField, Min(0.05f)] private float triangleHeight = 0.28f;
        [SerializeField] private float heightOffset = 0.85f;
        [SerializeField] private Color arrowColor = new Color(0.22f, 0.74f, 0.97f, 1f);

        [Header("Animation")]
        [SerializeField, Min(0f)] private float bobAmplitude = 0.08f;
        [SerializeField, Min(0f)] private float bobFrequency = 5f;

        private ModulePickup _pickup;
        private Camera _cachedCamera;
        private GameObject _arrowObject;
        private Mesh _triangleMesh;
        private Material _arrowMaterial;

        private void Awake()
        {
            _pickup = GetComponent<ModulePickup>();
            _cachedCamera = Camera.main;
            CreateArrowVisual();
            SetArrowVisible(false);
        }

        private void OnEnable()
        {
            if (_cachedCamera == null)
            {
                _cachedCamera = Camera.main;
            }
        }

        private void OnDisable()
        {
            SetArrowVisible(false);
        }

        private void OnDestroy()
        {
            if (_triangleMesh != null)
            {
                Destroy(_triangleMesh);
            }

            if (_arrowMaterial != null)
            {
                Destroy(_arrowMaterial);
            }
        }

        private void LateUpdate()
        {
            if (_arrowObject == null || _pickup == null)
            {
                return;
            }

            bool shouldShow = _pickup.IsPlayerInRange && !_pickup.IsCollected;
            SetArrowVisible(shouldShow);

            if (!shouldShow)
            {
                return;
            }

            float bob = Mathf.Sin(Time.time * bobFrequency) * bobAmplitude;
            _arrowObject.transform.position = transform.position + Vector3.up * (heightOffset + bob);

            if (_cachedCamera != null)
            {
                _arrowObject.transform.rotation = _cachedCamera.transform.rotation;
            }
        }

        private void SetArrowVisible(bool visible)
        {
            if (_arrowObject != null && _arrowObject.activeSelf != visible)
            {
                _arrowObject.SetActive(visible);
            }
        }

        private void CreateArrowVisual()
        {
            _arrowObject = new GameObject("RangeArrowIndicator");
            _arrowObject.transform.SetParent(transform, false);

            MeshFilter meshFilter = _arrowObject.AddComponent<MeshFilter>();
            MeshRenderer meshRenderer = _arrowObject.AddComponent<MeshRenderer>();

            _triangleMesh = BuildDownwardTriangleMesh(triangleWidth, triangleHeight);
            meshFilter.sharedMesh = _triangleMesh;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }

            _arrowMaterial = new Material(shader);
            if (_arrowMaterial.HasProperty(BaseColorId))
            {
                _arrowMaterial.SetColor(BaseColorId, arrowColor);
            }

            if (_arrowMaterial.HasProperty(ColorId))
            {
                _arrowMaterial.SetColor(ColorId, arrowColor);
            }

            meshRenderer.sharedMaterial = _arrowMaterial;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
        }

        private static Mesh BuildDownwardTriangleMesh(float width, float height)
        {
            float halfW = width * 0.5f;
            Mesh mesh = new Mesh { name = "PickupArrowTriangle" };
            mesh.vertices = new[]
            {
                new Vector3(-halfW, height, 0f),
                new Vector3(halfW, height, 0f),
                new Vector3(0f, 0f, 0f)
            };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 1 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
