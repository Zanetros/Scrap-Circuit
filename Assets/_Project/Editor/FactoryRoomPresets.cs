#if UNITY_EDITOR
using UnityEngine;

namespace ScrapCircuit.EditorTools
{
    internal readonly struct StaticPropPlacement
    {
        public readonly GameObject Prefab;
        public readonly Vector3 LocalPosition;
        public readonly float YawDegrees;

        public StaticPropPlacement(GameObject prefab, Vector3 localPosition, float yawDegrees = 0f)
        {
            Prefab = prefab;
            LocalPosition = localPosition;
            YawDegrees = yawDegrees;
        }
    }

    internal sealed class HandcraftedRoomSpec
    {
        public string AssetPath;
        public string Name;
        public Vector2 ArenaSize;
        public bool IsBossRoom;
        public Vector3 EntryPosition;
        public Vector3 RewardPosition;
        public Vector3 RepairStationPosition;
        public Vector3 BossSpawnPosition;
        public Vector3 ExitAPosition;
        public Vector3 ExitBPosition;
        public Vector3[] EnemySpawnPositions;
        public Vector3[] HazardSlotPositions;
        public StaticPropPlacement[] StaticCover;
    }

    internal static class FactoryRoomPresets
    {
        public static HandcraftedRoomSpec CreateCourtyardSquare(
            string assetPath,
            GameObject pillar,
            GameObject crates)
        {
            return new HandcraftedRoomSpec
            {
                AssetPath = assetPath,
                Name = "Shell_Factory_Square",
                ArenaSize = new Vector2(23.65f, 23.65f),
                IsBossRoom = false,
                EntryPosition = new Vector3(0f, 0f, -8.6f),
                RewardPosition = new Vector3(0f, 0f, 0f),
                RepairStationPosition = new Vector3(0f, 0f, -3.2f),
                BossSpawnPosition = new Vector3(0f, 0f, 6.4f),
                ExitAPosition = new Vector3(-6.45f, 0f, 8.6f),
                ExitBPosition = new Vector3(6.45f, 0f, 8.6f),
                StaticCover = new[]
                {
                    new StaticPropPlacement(pillar, new Vector3(-4.5f, 0f, -3.5f)),
                    new StaticPropPlacement(pillar, new Vector3(4.5f, 0f, -3.5f)),
                    new StaticPropPlacement(pillar, new Vector3(-4.5f, 0f, 3.5f)),
                    new StaticPropPlacement(pillar, new Vector3(4.5f, 0f, 3.5f)),
                    new StaticPropPlacement(crates, new Vector3(-8.2f, 0f, 0f), 90f),
                    new StaticPropPlacement(crates, new Vector3(8.2f, 0f, 0f), 90f)
                },
                EnemySpawnPositions = new[]
                {
                    new Vector3(-8.2f, 0f, 6.2f),
                    new Vector3(0f, 0f, 7.2f),
                    new Vector3(8.2f, 0f, 6.2f),
                    new Vector3(-8.4f, 0f, 3.0f),
                    new Vector3(8.4f, 0f, 3.0f),
                    new Vector3(-2.4f, 0f, 4.6f),
                    new Vector3(2.4f, 0f, 4.6f),
                    new Vector3(-7.8f, 0f, -3.5f),
                    new Vector3(7.8f, 0f, -3.5f),
                    new Vector3(0f, 0f, 2.2f)
                },
                HazardSlotPositions = new[]
                {
                    new Vector3(-4.5f, 0f, 0f),
                    new Vector3(4.5f, 0f, 0f),
                    new Vector3(0f, 0f, 5.0f),
                    new Vector3(0f, 0f, -5.2f)
                }
            };
        }

        public static HandcraftedRoomSpec CreateAssemblyWide(
            string assetPath,
            GameObject conveyor,
            GameObject crates,
            GameObject pillar)
        {
            return new HandcraftedRoomSpec
            {
                AssetPath = assetPath,
                Name = "Shell_Factory_Wide",
                ArenaSize = new Vector2(27.95f, 23.65f),
                IsBossRoom = false,
                EntryPosition = new Vector3(0f, 0f, -8.6f),
                RewardPosition = new Vector3(0f, 0f, 0f),
                RepairStationPosition = new Vector3(0f, 0f, -3.4f),
                BossSpawnPosition = new Vector3(0f, 0f, 6.4f),
                ExitAPosition = new Vector3(-6.45f, 0f, 8.6f),
                ExitBPosition = new Vector3(6.45f, 0f, 8.6f),
                StaticCover = new[]
                {
                    new StaticPropPlacement(conveyor, new Vector3(-6.0f, 0f, 1.5f), 0f),
                    new StaticPropPlacement(conveyor, new Vector3(6.0f, 0f, -1.5f), 0f),
                    new StaticPropPlacement(crates, new Vector3(-10.2f, 0f, -4.2f), 0f),
                    new StaticPropPlacement(crates, new Vector3(10.2f, 0f, 4.2f), 180f),
                    new StaticPropPlacement(pillar, new Vector3(0f, 0f, 4.8f))
                },
                EnemySpawnPositions = new[]
                {
                    new Vector3(-10.6f, 0f, 6.4f),
                    new Vector3(-4.2f, 0f, 6.6f),
                    new Vector3(4.2f, 0f, 6.6f),
                    new Vector3(10.6f, 0f, 6.4f),
                    new Vector3(-10.6f, 0f, 1.5f),
                    new Vector3(10.6f, 0f, -1.5f),
                    new Vector3(-5.8f, 0f, -4.5f),
                    new Vector3(5.8f, 0f, 4.5f),
                    new Vector3(-10.0f, 0f, -7.2f),
                    new Vector3(10.0f, 0f, -6.4f)
                },
                HazardSlotPositions = new[]
                {
                    new Vector3(-6.0f, 0f, -2.5f),
                    new Vector3(6.0f, 0f, 2.5f),
                    new Vector3(-10.5f, 0f, 4.0f),
                    new Vector3(10.5f, 0f, -4.0f)
                }
            };
        }

        public static HandcraftedRoomSpec CreateMachineryLong(
            string assetPath,
            GameObject machinery,
            GameObject pillar,
            GameObject crates)
        {
            return new HandcraftedRoomSpec
            {
                AssetPath = assetPath,
                Name = "Shell_Factory_Long",
                ArenaSize = new Vector2(23.65f, 27.95f),
                IsBossRoom = false,
                EntryPosition = new Vector3(0f, 0f, -10.75f),
                RewardPosition = new Vector3(0f, 0f, 0f),
                RepairStationPosition = new Vector3(0f, 0f, -4.2f),
                BossSpawnPosition = new Vector3(0f, 0f, 7.5f),
                ExitAPosition = new Vector3(-6.45f, 0f, 10.75f),
                ExitBPosition = new Vector3(6.45f, 0f, 10.75f),
                StaticCover = new[]
                {
                    new StaticPropPlacement(machinery, new Vector3(-4.2f, 0f, -3.5f)),
                    new StaticPropPlacement(machinery, new Vector3(4.2f, 0f, 3.8f)),
                    new StaticPropPlacement(pillar, new Vector3(5.4f, 0f, -5.2f)),
                    new StaticPropPlacement(pillar, new Vector3(-5.4f, 0f, 5.6f)),
                    new StaticPropPlacement(crates, new Vector3(0f, 0f, 7.2f))
                },
                EnemySpawnPositions = new[]
                {
                    new Vector3(-8.4f, 0f, 8.6f),
                    new Vector3(8.4f, 0f, 8.6f),
                    new Vector3(-8.5f, 0f, 3.5f),
                    new Vector3(0f, 0f, 3.8f),
                    new Vector3(8.6f, 0f, -0.5f),
                    new Vector3(-8.6f, 0f, -0.5f),
                    new Vector3(0f, 0f, -3.6f),
                    new Vector3(8.5f, 0f, -3.6f),
                    new Vector3(-8.4f, 0f, -7.8f),
                    new Vector3(8.4f, 0f, -7.8f)
                },
                HazardSlotPositions = new[]
                {
                    new Vector3(4.2f, 0f, -1.0f),
                    new Vector3(-4.2f, 0f, 1.5f),
                    new Vector3(0f, 0f, 4.5f),
                    new Vector3(0f, 0f, -6.5f)
                }
            };
        }

        public static HandcraftedRoomSpec CreateSupervisorBoss(
            string assetPath,
            GameObject pillar)
        {
            return new HandcraftedRoomSpec
            {
                AssetPath = assetPath,
                Name = "Shell_Factory_Boss",
                ArenaSize = new Vector2(27.95f, 27.95f),
                IsBossRoom = true,
                EntryPosition = new Vector3(0f, 0f, -10.75f),
                RewardPosition = new Vector3(0f, 0f, 0f),
                RepairStationPosition = new Vector3(0f, 0f, -6.0f),
                BossSpawnPosition = new Vector3(0f, 0f, 6.45f),
                ExitAPosition = Vector3.zero,
                ExitBPosition = Vector3.zero,
                StaticCover = new[]
                {
                    new StaticPropPlacement(pillar, new Vector3(-7.0f, 0f, -5.0f)),
                    new StaticPropPlacement(pillar, new Vector3(7.0f, 0f, -5.0f)),
                    new StaticPropPlacement(pillar, new Vector3(-7.0f, 0f, 5.0f)),
                    new StaticPropPlacement(pillar, new Vector3(7.0f, 0f, 5.0f))
                },
                EnemySpawnPositions = new[]
                {
                    new Vector3(-9.5f, 0f, 8.0f),
                    new Vector3(9.5f, 0f, 8.0f),
                    new Vector3(-9.5f, 0f, -1.5f),
                    new Vector3(9.5f, 0f, -1.5f)
                },
                HazardSlotPositions = new[]
                {
                    new Vector3(-5.5f, 0f, 0f),
                    new Vector3(5.5f, 0f, 0f),
                    new Vector3(0f, 0f, 2.5f)
                }
            };
        }
    }
}
#endif
