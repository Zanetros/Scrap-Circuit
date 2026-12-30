using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using ScrapCircuit.Arena;
using ScrapCircuit.Core;
using ScrapCircuit.Enemies;
using UnityEngine;
using UnityEngine.AI;

namespace ScrapCircuit.Tests.EditMode
{
    public sealed class CircuitStageSystemTests
    {
        private static readonly Vector2Int[] StandardAnchors =
        {
            new Vector2Int(5, 1),
            new Vector2Int(5, 5),
            new Vector2Int(2, 9),
            new Vector2Int(8, 9)
        };

        private static readonly ObstacleSpec[] StandardObstacles =
        {
            new ObstacleSpec(0, new Vector2Int(1, 1), 2.2f, 4),
            new ObstacleSpec(1, new Vector2Int(2, 1), 1.5f, 2),
            new ObstacleSpec(2, new Vector2Int(2, 2), 1.0f, 1)
        };

        [Test]
        public void StageProgressStore_RequiresKeyAndPersistsToDisk()
        {
            var store = new StageProgressStore();
            Assert.That(store.TryUnlockStageWithKey("stage_foundry", "key_factory_boss"), Is.False);

            Assert.That(store.GrantKey("key_factory_boss"), Is.True);
            Assert.That(store.GrantKey("key_factory_boss"), Is.False);
            Assert.That(store.MarkStageCompleted("stage_factory"), Is.True);
            Assert.That(store.TryUnlockStageWithKey("stage_foundry", "key_factory_boss"), Is.True);

            string tempPath = Path.Combine(Path.GetTempPath(), $"sc_stage_progress_{Guid.NewGuid():N}.json");
            try
            {
                store.SaveToFile(tempPath);

                var loaded = new StageProgressStore();
                Assert.That(loaded.LoadFromFile(tempPath), Is.True);
                Assert.That(loaded.HasKey("key_factory_boss"), Is.True);
                Assert.That(loaded.IsStageUnlocked("stage_foundry"), Is.True);
                Assert.That(loaded.IsStageCompleted("stage_factory"), Is.True);
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
        }

        [Test]
        public void CircuitRunState_TracksFiveRoomsOverloadStreakAndBossTransition()
        {
            var run = new CircuitRunState(normalRoomCount: 5, runSeed: 2026);
            Assert.That(run.CurrentRoomIndex, Is.EqualTo(0));
            Assert.That(run.EnterBossRoom(), Is.False);

            run.GetRouteOptions(0, out CircuitBusType optA, out CircuitBusType optB);
            Assert.That(optA, Is.Not.EqualTo(CircuitBusType.None));
            Assert.That(optB, Is.Not.EqualTo(CircuitBusType.None));
            Assert.That(optA, Is.Not.EqualTo(optB));

            Assert.That(run.AdvanceToNextRoom(CircuitBusType.HighVoltage), Is.True);
            Assert.That(run.OverloadStreak, Is.EqualTo(1));
            Assert.That(run.IsOverloaded, Is.False);

            Assert.That(run.AdvanceToNextRoom(CircuitBusType.HighVoltage), Is.True);
            Assert.That(run.OverloadStreak, Is.EqualTo(2));
            Assert.That(run.IsOverloaded, Is.True);

            Assert.That(run.AdvanceToNextRoom(CircuitBusType.Hydraulic), Is.True);
            Assert.That(run.OverloadStreak, Is.EqualTo(1));
            Assert.That(run.IsOverloaded, Is.False);

            Assert.That(run.AdvanceToNextRoom(CircuitBusType.Workshop), Is.True);
            Assert.That(run.IsFinalNormalRoom, Is.True);
            Assert.That(run.AdvanceToNextRoom(CircuitBusType.HighVoltage), Is.False);
            Assert.That(run.GetDominantBus(), Is.EqualTo(CircuitBusType.HighVoltage));

            Assert.That(run.EnterBossRoom(), Is.True);
            Assert.That(run.IsBossRoom, Is.True);
        }

        [Test]
        public void RoomLayoutGenerator_AlwaysPreservesConnectivityAndDisjointCells()
        {
            for (int seed = 500; seed < 525; seed++)
            {
                var request = new RoomLayoutRequest
                {
                    Width = 11,
                    Height = 11,
                    Seed = seed,
                    Anchors = StandardAnchors,
                    AnchorClearance = 1,
                    Obstacles = StandardObstacles,
                    MinObstacles = 5,
                    MaxObstacles = 8,
                    MaxObstacleCoverage = 0.22f,
                    SpawnCount = 7,
                    MinSpawnDistanceFromEntry = 3,
                    HazardCount = 3
                };

                RoomLayout layout = RoomLayoutGenerator.Generate(request);
                Assert.That(RoomLayoutGenerator.AreAnchorsConnected(layout, StandardAnchors), Is.True, $"Seed {seed} disconnected");
                Assert.That(layout.Obstacles.Count, Is.GreaterThan(0));
                Assert.That(layout.SpawnCells.Count, Is.EqualTo(7));
                Assert.That(layout.HazardCells.Count, Is.EqualTo(3));

                var hazardSet = new HashSet<Vector2Int>(layout.HazardCells);
                for (int i = 0; i < layout.SpawnCells.Count; i++)
                {
                    Vector2Int cell = layout.SpawnCells[i];
                    Assert.That(layout.GetCell(cell.x, cell.y), Is.EqualTo(RoomCellState.Empty));
                    Assert.That(hazardSet.Contains(cell), Is.False);
                }
            }
        }

        [Test]
        public void RoomLayoutGenerator_IsDeterministicPerSeedAndVariesAcrossSeeds()
        {
            var reqA = new RoomLayoutRequest
            {
                Width = 11,
                Height = 11,
                Seed = 12345,
                Anchors = StandardAnchors,
                AnchorClearance = 1,
                Obstacles = StandardObstacles,
                MinObstacles = 5,
                MaxObstacles = 8,
                MaxObstacleCoverage = 0.2f,
                SpawnCount = 6,
                MinSpawnDistanceFromEntry = 3,
                HazardCount = 2
            };

            RoomLayout first = RoomLayoutGenerator.Generate(reqA);
            RoomLayout duplicate = RoomLayoutGenerator.Generate(reqA);
            reqA.Seed = 99991;
            RoomLayout different = RoomLayoutGenerator.Generate(reqA);

            Assert.That(duplicate.Obstacles.Count, Is.EqualTo(first.Obstacles.Count));
            for (int i = 0; i < first.Obstacles.Count; i++)
            {
                Assert.That(duplicate.Obstacles[i].Origin, Is.EqualTo(first.Obstacles[i].Origin));
                Assert.That(duplicate.Obstacles[i].PoolIndex, Is.EqualTo(first.Obstacles[i].PoolIndex));
            }

            bool anyDiff = different.Obstacles.Count != first.Obstacles.Count;
            for (int i = 0; !anyDiff && i < first.Obstacles.Count; i++)
            {
                if (different.Obstacles[i].Origin != first.Obstacles[i].Origin ||
                    different.Obstacles[i].PoolIndex != first.Obstacles[i].PoolIndex)
                {
                    anyDiff = true;
                }
            }

            Assert.That(anyDiff, Is.True);
        }

        [Test]
        public void RoomLayoutGenerator_RespectsObstaclePaddingFromPerimeterAndNeighbors()
        {
            var req = new RoomLayoutRequest
            {
                Width = 13,
                Height = 13,
                Seed = 7777,
                Anchors = new[] { new Vector2Int(6, 1), new Vector2Int(6, 6), new Vector2Int(3, 11), new Vector2Int(9, 11) },
                AnchorClearance = 2,
                Obstacles = StandardObstacles,
                MinObstacles = 3,
                MaxObstacles = 5,
                MaxObstacleCoverage = 0.12f,
                ObstaclePadding = 1,
                SpawnCount = 6,
                MinSpawnDistanceFromEntry = 3,
                HazardCount = 2
            };

            RoomLayout layout = RoomLayoutGenerator.Generate(req);
            Assert.That(layout.Obstacles.Count, Is.GreaterThan(0));

            for (int i = 0; i < layout.Obstacles.Count; i++)
            {
                PlacedObstacle a = layout.Obstacles[i];
                Assert.That(a.Origin.x, Is.GreaterThanOrEqualTo(1));
                Assert.That(a.Origin.y, Is.GreaterThanOrEqualTo(1));
                Assert.That(a.Origin.x + a.Footprint.x, Is.LessThanOrEqualTo(layout.Width - 1));
                Assert.That(a.Origin.y + a.Footprint.y, Is.LessThanOrEqualTo(layout.Height - 1));

                for (int j = i + 1; j < layout.Obstacles.Count; j++)
                {
                    PlacedObstacle b = layout.Obstacles[j];
                    bool separatedX = (a.Origin.x + a.Footprint.x + 1 <= b.Origin.x) || (b.Origin.x + b.Footprint.x + 1 <= a.Origin.x);
                    bool separatedY = (a.Origin.y + a.Footprint.y + 1 <= b.Origin.y) || (b.Origin.y + b.Footprint.y + 1 <= a.Origin.y);
                    Assert.That(separatedX || separatedY, Is.True, "Obstacles should keep at least 1 empty cell between them.");
                }
            }
        }

        [Test]
        public void EnemyBudgetPlanner_RespectsMinRoomIndexBudgetAndCap()
        {
            var options = new[]
            {
                new EnemySpawnOption(0, 0.75f, 2f, 0),
                new EnemySpawnOption(1, 1.5f, 1.5f, 0),
                new EnemySpawnOption(2, 2.5f, 1f, 2)
            };

            List<int> room0 = EnemyBudgetPlanner.Plan(options, budget: 4.5f, roomIndex: 0, maxEnemies: 8, seed: 42);
            Assert.That(room0.Count, Is.GreaterThan(0));
            Assert.That(room0, Has.No.Member(2));
            Assert.That(EnemyBudgetPlanner.SumCost(options, room0), Is.LessThanOrEqualTo(4.5f + 0.001f));

            List<int> capped = EnemyBudgetPlanner.Plan(options, budget: 50f, roomIndex: 4, maxEnemies: 5, seed: 42);
            Assert.That(capped.Count, Is.EqualTo(5));
        }

        [Test]
        public void FactorySupervisorBoss_ReactsToDominantCircuitBus()
        {
            var host = new GameObject("BossTestHost");
            try
            {
                host.AddComponent<NavMeshAgent>();
                host.AddComponent<HealthComponent>();
                FactorySupervisorBossController boss = host.AddComponent<FactorySupervisorBossController>();

                boss.ApplyCircuitModifier(CircuitBusType.HighVoltage);
                Assert.That(boss.DominantBus, Is.EqualTo(CircuitBusType.HighVoltage));
                Assert.That(boss.SpeedMultiplier, Is.GreaterThan(1f));
                Assert.That(boss.CooldownMultiplier, Is.LessThan(1f));

                boss.ApplyCircuitModifier(CircuitBusType.Hydraulic);
                Assert.That(boss.DominantBus, Is.EqualTo(CircuitBusType.Hydraulic));
                Assert.That(boss.ChargeDamageMultiplier, Is.GreaterThan(1f));

                boss.ApplyCircuitModifier(CircuitBusType.Workshop);
                Assert.That(boss.DominantBus, Is.EqualTo(CircuitBusType.Workshop));
                Assert.That(boss.SpeedMultiplier, Is.EqualTo(1f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }
    }
}
