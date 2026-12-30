using System;
using System.Collections.Generic;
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

        [Header("Hand-Crafted Anchors")]
        [SerializeField] private Transform entryPoint;
        [SerializeField] private Transform rewardPoint;
        [SerializeField] private Transform extractionPoint;
        [SerializeField] private Transform bossSpawnPoint;
        [SerializeField] private Transform repairStationPoint;
        [SerializeField] private Transform[] enemySpawnPoints = Array.Empty<Transform>();
        [SerializeField] private Transform[] hazardSlots = Array.Empty<Transform>();

        [Header("References")]
        [SerializeField] private NavMeshSurface navMeshSurface;
        [SerializeField] private Transform dynamicContentRoot;
        [SerializeField] private CircuitExitDoor exitDoorA;
        [SerializeField] private CircuitExitDoor exitDoorB;
        [SerializeField] private Renderer[] roomAccentRenderers = Array.Empty<Renderer>();
        [SerializeField] private Renderer[] routingPanelRenderers = Array.Empty<Renderer>();
        [SerializeField] private Renderer[] bossSocketRenderers = Array.Empty<Renderer>();

        private MaterialPropertyBlock _propertyBlock;

        public Transform EntryPoint => entryPoint;
        public Transform RewardPoint => rewardPoint;
        public Transform ExtractionPoint => extractionPoint;
        public Transform BossSpawnPoint => bossSpawnPoint;
        public Transform RepairStationPoint => repairStationPoint;
        public IReadOnlyList<Transform> EnemySpawnPoints => enemySpawnPoints ?? Array.Empty<Transform>();
        public IReadOnlyList<Transform> HazardSlots => hazardSlots ?? Array.Empty<Transform>();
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

        public Vector3 GetEntryPosition(float y = 0f)
        {
            Vector3 pos = entryPoint != null ? entryPoint.position : transform.TransformPoint(new Vector3(0f, 0f, -8f));
            return new Vector3(pos.x, y, pos.z);
        }

        public Vector3 GetRewardPosition(float y = 0f)
        {
            Vector3 pos = rewardPoint != null ? rewardPoint.position : transform.position;
            return new Vector3(pos.x, y, pos.z);
        }

        public Vector3 GetExtractionPosition(float y = 0f)
        {
            if (extractionPoint != null)
            {
                return new Vector3(extractionPoint.position.x, y, extractionPoint.position.z);
            }

            return GetEntryPosition(y);
        }

        public Vector3 GetBossSpawnPosition(float y = 0f)
        {
            Vector3 pos = bossSpawnPoint != null ? bossSpawnPoint.position : transform.TransformPoint(new Vector3(0f, 0f, 6f));
            return new Vector3(pos.x, y, pos.z);
        }

        public Vector3 GetRepairStationPosition(float y = 0f)
        {
            if (repairStationPoint != null)
            {
                return new Vector3(repairStationPoint.position.x, y, repairStationPoint.position.z);
            }

            Vector3 fallback = GetRewardPosition(y);
            return fallback + new Vector3(0f, 0f, -1.6f);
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

        public void ApplyBossSocketHistory(IReadOnlyList<CircuitBusType> routedHistory)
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

        public void ConfigureSingleCenterExit(bool singleCenterExit)
        {
            if (!singleCenterExit || exitDoorA == null)
            {
                return;
            }

            if (exitDoorB != null)
            {
                Vector3 posA = exitDoorA.transform.localPosition;
                Vector3 posB = exitDoorB.transform.localPosition;
                exitDoorA.transform.localPosition = new Vector3(
                    (posA.x + posB.x) * 0.5f,
                    posA.y,
                    (posA.z + posB.z) * 0.5f);
                exitDoorB.gameObject.SetActive(false);
            }
            else
            {
                Vector3 posA = exitDoorA.transform.localPosition;
                exitDoorA.transform.localPosition = new Vector3(0f, posA.y, posA.z);
            }
        }

        public void ConfigureAnchors(
            Transform entry,
            Transform reward,
            Transform extraction,
            Transform bossSpawn,
            Transform repairStation,
            Transform[] enemySpawns,
            Transform[] hazards)
        {
            entryPoint = entry;
            rewardPoint = reward;
            extractionPoint = extraction;
            bossSpawnPoint = bossSpawn;
            repairStationPoint = repairStation;
            enemySpawnPoints = enemySpawns ?? Array.Empty<Transform>();
            hazardSlots = hazards ?? Array.Empty<Transform>();
        }

        public void ConfigureDoors(CircuitExitDoor doorA, CircuitExitDoor doorB)
        {
            exitDoorA = doorA;
            exitDoorB = doorB;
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

        private void OnDrawGizmosSelected()
        {
            DrawAnchorGizmo(entryPoint, new Color(0.2f, 0.95f, 0.35f, 0.85f), 0.65f);
            DrawAnchorGizmo(rewardPoint, new Color(0.2f, 0.85f, 1f, 0.85f), 0.6f);
            DrawAnchorGizmo(extractionPoint, new Color(0.4f, 0.6f, 1f, 0.85f), 0.55f);
            DrawAnchorGizmo(bossSpawnPoint, new Color(1f, 0.85f, 0.15f, 0.9f), 0.95f);
            DrawAnchorGizmo(repairStationPoint, new Color(0.35f, 1f, 0.55f, 0.85f), 0.55f);

            if (enemySpawnPoints != null)
            {
                for (int i = 0; i < enemySpawnPoints.Length; i++)
                {
                    DrawAnchorGizmo(enemySpawnPoints[i], new Color(1f, 0.25f, 0.2f, 0.85f), 0.5f);
                }
            }

            if (hazardSlots != null)
            {
                for (int i = 0; i < hazardSlots.Length; i++)
                {
                    DrawAnchorGizmo(hazardSlots[i], new Color(1f, 0.55f, 0.1f, 0.85f), 0.7f);
                }
            }
        }

        private static void DrawAnchorGizmo(Transform anchor, Color color, float radius)
        {
            if (anchor == null)
            {
                return;
            }

            Gizmos.color = color;
            Gizmos.DrawWireSphere(anchor.position + Vector3.up * 0.25f, radius);
        }
    }
}
