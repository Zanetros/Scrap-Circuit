using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ScrapCircuit.Arena
{
    [DisallowMultipleComponent]
    public sealed class EnemySpawnIndicator : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int SurfaceId = Shader.PropertyToID("_Surface");
        private static readonly int BlendId = Shader.PropertyToID("_Blend");
        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
        private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");

        private const int CircleSegments = 36;
        private const float InnerRingRatio = 0.82f;
        private const float MinFillScale = 0.15f;

        private float _radius = 1.05f;
        private float _groundOffset = 0.04f;
        private Color _ringColor = new Color(1f, 0.28f, 0.14f, 0.92f);
        private Color _fillColor = new Color(1f, 0.25f, 0.12f, 0.28f);
        private float _progress;
        private bool _visualsBuilt;

        private Transform _ringTransform;
        private Transform _fillTransform;
        private Mesh _ringMesh;
        private Mesh _fillMesh;
        private Material _ringMaterial;
        private Material _fillMaterial;

        public float Radius => _radius;
        public float Progress => _progress;
        public bool IsVisible => gameObject.activeSelf;

        public void Configure(float circleRadius, float verticalOffset, Color ringColor, Color fillColor)
        {
            float clampedRadius = Mathf.Max(0.2f, circleRadius);
            float clampedOffset = Mathf.Max(0.005f, verticalOffset);
            bool radiusChanged = !Mathf.Approximately(_radius, clampedRadius);
            bool ringColorChanged = _ringColor != ringColor;
            bool fillColorChanged = _fillColor != fillColor;

            _radius = clampedRadius;
            _groundOffset = clampedOffset;
            _ringColor = ringColor;
            _fillColor = fillColor;

            if (_visualsBuilt)
            {
                if (radiusChanged)
                {
                    RebuildMeshes();
                }

                if (ringColorChanged)
                {
                    ApplyMaterialColor(_ringMaterial, _ringColor);
                }

                if (fillColorChanged)
                {
                    ApplyMaterialColor(_fillMaterial, _fillColor);
                }
            }
        }

        public void Show(Vector3 worldPosition)
        {
            EnsureVisuals();
            transform.SetPositionAndRotation(
                new Vector3(worldPosition.x, worldPosition.y + _groundOffset, worldPosition.z),
                Quaternion.identity);
            SetProgress(0f);
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }
        }

        public void SetProgress(float normalizedProgress)
        {
            _progress = Mathf.Clamp01(normalizedProgress);
            if (!_visualsBuilt)
            {
                return;
            }

            float ringIntroScale = Mathf.Lerp(0.75f, 1f, Mathf.Clamp01(_progress / 0.2f));
            float ringPulse = 1f + Mathf.Sin(_progress * Mathf.PI * 4f) * 0.035f;
            float ringScale = ringIntroScale * ringPulse;
            if (_ringTransform != null)
            {
                _ringTransform.localScale = new Vector3(ringScale, 1f, ringScale);
            }

            float fillScale = Mathf.Lerp(MinFillScale, 1f, _progress);
            if (_fillTransform != null)
            {
                _fillTransform.localScale = new Vector3(fillScale, 1f, fillScale);
            }
        }

        public void Hide()
        {
            _progress = 0f;
            if (gameObject.activeSelf)
            {
                gameObject.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            DestroyResource(_ringMesh);
            DestroyResource(_fillMesh);
            DestroyResource(_ringMaterial);
            DestroyResource(_fillMaterial);
        }

        private void EnsureVisuals()
        {
            if (_visualsBuilt)
            {
                return;
            }

            _ringMaterial = CreateTransparentUnlitMaterial(_ringColor);
            _fillMaterial = CreateTransparentUnlitMaterial(_fillColor);

            GameObject fillObj = CreateMeshChild("FillDisc", _fillMaterial, out MeshFilter fillFilter);
            _fillTransform = fillObj.transform;

            GameObject ringObj = CreateMeshChild("OuterRing", _ringMaterial, out MeshFilter ringFilter);
            ringObj.transform.localPosition = new Vector3(0f, 0.005f, 0f);
            _ringTransform = ringObj.transform;

            _fillMesh = BuildDiscMesh(_radius * InnerRingRatio, CircleSegments);
            _ringMesh = BuildRingMesh(_radius * InnerRingRatio, _radius, CircleSegments);

            fillFilter.sharedMesh = _fillMesh;
            ringFilter.sharedMesh = _ringMesh;

            _visualsBuilt = true;
        }

        private void RebuildMeshes()
        {
            DestroyResource(_ringMesh);
            DestroyResource(_fillMesh);

            _fillMesh = BuildDiscMesh(_radius * InnerRingRatio, CircleSegments);
            _ringMesh = BuildRingMesh(_radius * InnerRingRatio, _radius, CircleSegments);

            if (_fillTransform != null && _fillTransform.TryGetComponent(out MeshFilter fillFilter))
            {
                fillFilter.sharedMesh = _fillMesh;
            }

            if (_ringTransform != null && _ringTransform.TryGetComponent(out MeshFilter ringFilter))
            {
                ringFilter.sharedMesh = _ringMesh;
            }
        }

        private GameObject CreateMeshChild(string childName, Material material, out MeshFilter meshFilter)
        {
            GameObject child = new GameObject(childName);
            child.transform.SetParent(transform, false);

            meshFilter = child.AddComponent<MeshFilter>();
            MeshRenderer meshRenderer = child.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = material;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            return child;
        }

        private static Material CreateTransparentUnlitMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }

            Material material = new Material(shader);
            if (material.HasProperty(SurfaceId))
            {
                material.SetFloat(SurfaceId, 1f);
            }

            if (material.HasProperty(BlendId))
            {
                material.SetFloat(BlendId, 0f);
            }

            if (material.HasProperty(SrcBlendId))
            {
                material.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
            }

            if (material.HasProperty(DstBlendId))
            {
                material.SetFloat(DstBlendId, (float)BlendMode.OneMinusSrcAlpha);
            }

            if (material.HasProperty(ZWriteId))
            {
                material.SetFloat(ZWriteId, 0f);
            }

            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            ApplyMaterialColor(material, color);
            return material;
        }

        private static void ApplyMaterialColor(Material material, Color color)
        {
            if (material == null)
            {
                return;
            }

            if (material.HasProperty(BaseColorId))
            {
                material.SetColor(BaseColorId, color);
            }

            if (material.HasProperty(ColorId))
            {
                material.SetColor(ColorId, color);
            }
        }

        private static Mesh BuildDiscMesh(float radius, int segments)
        {
            Vector3[] vertices = new Vector3[segments + 1];
            int[] triangles = new int[segments * 3];

            vertices[0] = Vector3.zero;
            float angleStep = (Mathf.PI * 2f) / segments;

            for (int i = 0; i < segments; i++)
            {
                float angle = i * angleStep;
                vertices[i + 1] = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);

                int next = (i + 1) % segments;
                int triIdx = i * 3;
                triangles[triIdx] = 0;
                triangles[triIdx + 1] = next + 1;
                triangles[triIdx + 2] = i + 1;
            }

            Mesh mesh = new Mesh { name = "SpawnIndicatorDisc" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildRingMesh(float innerRadius, float outerRadius, int segments)
        {
            Vector3[] vertices = new Vector3[segments * 2];
            int[] triangles = new int[segments * 6];
            float angleStep = (Mathf.PI * 2f) / segments;

            for (int i = 0; i < segments; i++)
            {
                float angle = i * angleStep;
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);

                int vIdx = i * 2;
                vertices[vIdx] = new Vector3(cos * innerRadius, 0f, sin * innerRadius);
                vertices[vIdx + 1] = new Vector3(cos * outerRadius, 0f, sin * outerRadius);

                int next = (i + 1) % segments;
                int nextVIdx = next * 2;
                int tIdx = i * 6;

                triangles[tIdx] = vIdx;
                triangles[tIdx + 1] = nextVIdx + 1;
                triangles[tIdx + 2] = vIdx + 1;

                triangles[tIdx + 3] = vIdx;
                triangles[tIdx + 4] = nextVIdx;
                triangles[tIdx + 5] = nextVIdx + 1;
            }

            Mesh mesh = new Mesh { name = "SpawnIndicatorRing" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void DestroyResource(Object resource)
        {
            if (resource == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(resource);
            }
            else
            {
                DestroyImmediate(resource);
            }
        }
    }

    internal sealed class EnemySpawnIndicatorPool
    {
        private readonly Stack<EnemySpawnIndicator> _pool = new Stack<EnemySpawnIndicator>(32);
        private readonly Transform _parent;
        private int _createdCount;

        public EnemySpawnIndicatorPool(Transform parent)
        {
            _parent = parent;
        }

        public void Prewarm(int count, float radius, float groundOffset, Color ringColor, Color fillColor)
        {
            while (_pool.Count < count)
            {
                _pool.Push(CreateInstance(radius, groundOffset, ringColor, fillColor));
            }
        }

        public EnemySpawnIndicator Acquire(float radius, float groundOffset, Color ringColor, Color fillColor)
        {
            EnemySpawnIndicator indicator = _pool.Count > 0
                ? _pool.Pop()
                : CreateInstance(radius, groundOffset, ringColor, fillColor);

            indicator.Configure(radius, groundOffset, ringColor, fillColor);
            return indicator;
        }

        public void Release(EnemySpawnIndicator indicator)
        {
            if (indicator == null)
            {
                return;
            }

            indicator.Hide();
            _pool.Push(indicator);
        }

        private EnemySpawnIndicator CreateInstance(float radius, float groundOffset, Color ringColor, Color fillColor)
        {
            _createdCount++;
            GameObject indicatorObj = new GameObject($"SpawnIndicator_Pooled_{_createdCount}");
            indicatorObj.transform.SetParent(_parent, false);
            EnemySpawnIndicator indicator = indicatorObj.AddComponent<EnemySpawnIndicator>();
            indicator.Configure(radius, groundOffset, ringColor, fillColor);
            indicator.Hide();
            return indicator;
        }
    }
}
