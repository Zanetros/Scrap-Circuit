using System;
using ScrapCircuit.Core;
using Unity.AI.Navigation;
using UnityEngine;

namespace ScrapCircuit.Arena
{
    [DisallowMultipleComponent]
    public sealed class RoomShell : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [Header("Grid Geometry")]
        [SerializeField] private Vector2Int gridSize = new Vector2Int(11, 11);
        [SerializeField, Min(0.5f)] private float cellSize = 2f;
        [SerializeField] private Vector2Int entryCell = new Vector2Int(5, 1);
        [SerializeField] private Vector2Int panelCell = new Vector2Int(5, 5);
        [SerializeField] private Vector2Int exitACell = new Vector2Int(2, 9);
        [SerializeField] private Vector2Int exitBCell = new Vector2Int(8, 9);
        [SerializeField] private Vector2Int bossSpawnCell = new Vector2Int(5, 8);

        [Header("References")]
        [SerializeField] private NavMeshSurface navMeshSurface;
        [SerializeField] private Transform dynamicContentRoot;
        [SerializeField] private CircuitExitDoor exitDoorA;
        [SerializeField] private CircuitExitDoor exitDoorB;
        [SerializeField] private Renderer[] roomAccentRenderers = Array.Empty<Renderer>();
        [SerializeField] private Renderer[] routingPanelRenderers = Array.Empty<Renderer>();
        [SerializeField] private Renderer[] bossSocketRenderers = Array.Empty<Renderer>();

        private MaterialPropertyBlock _propertyBlock;

        public Vector2Int GridSize => new Vector2Int(Mathf.Max(5, gridSize.x), Mathf.Max(5, gridSize.y));
        public float CellSize => Mathf.Max(0.5f, cellSize);
        public Vector2Int EntryCell => entryCell;
        public Vector2Int PanelCell => panelCell;
        public Vector2Int ExitACell => exitACell;
        public Vector2Int ExitBCell => exitBCell;
        public Vector2Int BossSpawnCell => bossSpawnCell;
        public NavMeshSurface NavMeshSurface => navMeshSurface;
        public CircuitExitDoor ExitDoorA => exitDoorA;
        public CircuitExitDoor ExitDoorB => exitDoorB;

        public Transform DynamicContentRoot
        {
            get
            {
                if (dynamicContentRoot == null)
                {
                    var child = new GameObject("DynamicContent");
                    child.transform.SetParent(transform, false);
                    dynamicContentRoot = child.transform;
                }

                return dynamicContentRoot;
            }
        }

        public Vector2Int[] GetAnchors(bool isBossRoom)
        {
            if (isBossRoom)
            {
                return new[] { entryCell, panelCell, bossSpawnCell };
            }

            return new[] { entryCell, panelCell, exitACell, exitBCell };
        }

        public Vector3 CellToWorld(Vector2Int cell, float y = 0f)
        {
            Vector2Int size = GridSize;
            float halfW = (size.x - 1) * 0.5f;
            float halfH = (size.y - 1) * 0.5f;
            var local = new Vector3((cell.x - halfW) * CellSize, y, (cell.y - halfH) * CellSize);
            return transform.TransformPoint(local);
        }

        public Vector3 FootprintToWorldCenter(Vector2Int origin, Vector2Int footprint, float y = 0f)
        {
            Vector2Int size = GridSize;
            float halfW = (size.x - 1) * 0.5f;
            float halfH = (size.y - 1) * 0.5f;
            float cx = origin.x + (footprint.x - 1) * 0.5f;
            float cy = origin.y + (footprint.y - 1) * 0.5f;
            var local = new Vector3((cx - halfW) * CellSize, y, (cy - halfH) * CellSize);
            return transform.TransformPoint(local);
        }

        public void ApplyActiveBusVisual(CircuitBusType activeBus, bool isOverloaded)
        {
            Color color = CircuitBusInfo.GetColor(activeBus);
            float emission = activeBus == CircuitBusType.None ? 0.15f : (isOverloaded ? 2.2f : 1.25f);
            ApplyColorToRenderers(roomAccentRenderers, color, emission);
        }

        public void SetRoutingPanelActive(bool active)
        {
            Color color = active ? new Color(0.25f, 0.92f, 1f, 1f) : new Color(0.22f, 0.25f, 0.3f, 1f);
            ApplyColorToRenderers(routingPanelRenderers, color, active ? 1.8f : 0.1f);
        }

        public void ApplyBossSocketHistory(System.Collections.Generic.IReadOnlyList<CircuitBusType> routedHistory)
        {
            if (bossSocketRenderers == null || bossSocketRenderers.Length == 0)
            {
                return;
            }

            for (int i = 0; i < bossSocketRenderers.Length; i++)
            {
                Renderer r = bossSocketRenderers[i];
                if (r == null)
                {
                    continue;
                }

                CircuitBusType bus = (routedHistory != null && i < routedHistory.Count)
                    ? routedHistory[i]
                    : CircuitBusType.None;
                Color color = bus == CircuitBusType.None
                    ? new Color(0.2f, 0.22f, 0.26f, 1f)
                    : CircuitBusInfo.GetColor(bus);
                ApplyColorToRenderer(r, color, bus == CircuitBusType.None ? 0.1f : 2.0f);
            }
        }

        public void RebuildNavMesh()
        {
            if (navMeshSurface != null)
            {
                navMeshSurface.BuildNavMesh();
            }
        }

        public void ConfigureGeometry(
            Vector2Int size,
            float cell,
            Vector2Int entry,
            Vector2Int panel,
            Vector2Int exitA,
            Vector2Int exitB,
            Vector2Int bossSpawn)
        {
            gridSize = size;
            cellSize = cell;
            entryCell = entry;
            panelCell = panel;
            exitACell = exitA;
            exitBCell = exitB;
            bossSpawnCell = bossSpawn;
        }

        public void ConfigureReferences(
            NavMeshSurface surface,
            Transform dynamicRoot,
            CircuitExitDoor doorA,
            CircuitExitDoor doorB,
            Renderer[] roomAccents,
            Renderer[] panelAccents,
            Renderer[] bossSockets)
        {
            navMeshSurface = surface;
            dynamicContentRoot = dynamicRoot;
            exitDoorA = doorA;
            exitDoorB = doorB;
            roomAccentRenderers = roomAccents ?? Array.Empty<Renderer>();
            routingPanelRenderers = panelAccents ?? Array.Empty<Renderer>();
            bossSocketRenderers = bossSockets ?? Array.Empty<Renderer>();
        }

        private void ApplyColorToRenderers(Renderer[] renderers, Color color, float emissionIntensity)
        {
            if (renderers == null)
            {
                return;
            }

            for (int i = 0; i < renderers.Length; i++)
            {
                ApplyColorToRenderer(renderers[i], color, emissionIntensity);
            }
        }

        private void ApplyColorToRenderer(Renderer renderer, Color color, float emissionIntensity)
        {
            if (renderer == null)
            {
                return;
            }

            if (_propertyBlock == null)
            {
                _propertyBlock = new MaterialPropertyBlock();
            }

            renderer.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetColor(BaseColorId, color);
            _propertyBlock.SetColor(EmissionColorId, color * emissionIntensity);
            renderer.SetPropertyBlock(_propertyBlock);
        }
    }
}
