using System.Collections.Generic;
using ScrapCircuit.Core;
using UnityEngine;

namespace ScrapCircuit.Arena
{
    public sealed class BuiltRoomInstance
    {
        public RoomShell Shell { get; }
        public List<RoomHazardPress> Hazards { get; } = new List<RoomHazardPress>();
        public RoomRepairStation RepairStation { get; set; }

        public BuiltRoomInstance(RoomShell shell)
        {
            Shell = shell;
        }
    }

    [DisallowMultipleComponent]
    public sealed class ProceduralRoomBuilder : MonoBehaviour
    {
        [SerializeField] private Transform roomContainer;

        public BuiltRoomInstance BuildRoom(
            StageDefinition stage,
            RoomShell roomPrefab,
            int roomSeed,
            CircuitBusType activeBus,
            bool isOverloaded,
            bool isBossRoom,
            CircuitBusType bossDominantBus,
            IReadOnlyList<CircuitBusType> routedHistory,
            bool spawnRepairStation)
        {
            ClearCurrentRoom();

            if (roomPrefab == null)
            {
                Debug.LogError("[ProceduralRoomBuilder] Missing RoomShell prefab in StageDefinition.");
                return null;
            }

            Transform parent = EnsureContainer();
            RoomShell shell = Instantiate(roomPrefab, Vector3.zero, Quaternion.identity, parent);
            shell.name = isBossRoom ? $"ActiveRoom_Boss_{roomPrefab.name}" : $"ActiveRoom_{roomPrefab.name}_{roomSeed}";

            CircuitBusType effectiveBus = isBossRoom ? bossDominantBus : activeBus;
            CircuitBusProfile busProfile = CircuitBusInfo.GetProfile(effectiveBus);

            shell.ApplyActiveBusVisual(effectiveBus, !isBossRoom && isOverloaded);
            shell.SetRoutingPanelActive(false);
            shell.ApplyBossSocketHistory(routedHistory);

            var instance = new BuiltRoomInstance(shell);

            int desiredHazards = busProfile.SpawnsHydraulicHazards && stage.HydraulicPressPrefab != null
                ? (isBossRoom ? 3 : (isOverloaded ? 4 : 2))
                : 0;

            SpawnHazards(stage, instance, desiredHazards, roomSeed, isOverloaded && !isBossRoom);
            SpawnRepairStationIfNeeded(stage, instance, !isBossRoom && spawnRepairStation, !isBossRoom && isOverloaded);

            Physics.SyncTransforms();
            shell.RebuildNavMesh();

            return instance;
        }

        public void ClearCurrentRoom()
        {
            if (roomContainer == null)
            {
                return;
            }

            for (int i = roomContainer.childCount - 1; i >= 0; i--)
            {
                GameObject child = roomContainer.GetChild(i).gameObject;
                if (Application.isPlaying)
                {
                    Destroy(child);
                }
                else
                {
                    DestroyImmediate(child);
                }
            }
        }

        private Transform EnsureContainer()
        {
            if (roomContainer == null)
            {
                var container = new GameObject("ActiveRoomContainer");
                container.transform.SetParent(transform, false);
                roomContainer = container.transform;
            }

            return roomContainer;
        }

        private static void SpawnHazards(
            StageDefinition stage,
            BuiltRoomInstance instance,
            int desiredCount,
            int roomSeed,
            bool overloaded)
        {
            if (desiredCount <= 0 || stage.HydraulicPressPrefab == null)
            {
                return;
            }

            IReadOnlyList<Transform> slots = instance.Shell.HazardSlots;
            if (slots.Count == 0)
            {
                return;
            }

            int[] chosenIndices = RoomPoolSelector.PickDistinctIndices(slots.Count, desiredCount, roomSeed ^ 0x2B91);
            Transform root = instance.Shell.DynamicContentRoot;

            for (int i = 0; i < chosenIndices.Length; i++)
            {
                Transform slot = slots[chosenIndices[i]];
                if (slot == null)
                {
                    continue;
                }

                Vector3 pos = new Vector3(slot.position.x, 0f, slot.position.z);
                RoomHazardPress press = Instantiate(stage.HydraulicPressPrefab, pos, Quaternion.identity, root);
                press.ConfigureOverload(overloaded, 0.7f + i * 0.55f);
                instance.Hazards.Add(press);
            }
        }

        private static void SpawnRepairStationIfNeeded(
            StageDefinition stage,
            BuiltRoomInstance instance,
            bool shouldSpawn,
            bool isOverloaded)
        {
            if (!shouldSpawn || stage.RepairStationPrefab == null)
            {
                return;
            }

            Vector3 pos = instance.Shell.GetRepairStationPosition(0f);
            RoomRepairStation station = Instantiate(stage.RepairStationPrefab, pos, Quaternion.identity, instance.Shell.DynamicContentRoot);
            station.ConfigureOverload(isOverloaded);
            instance.RepairStation = station;
        }
    }
}
