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
        public void RoomPoolSelector_DrawsWithoutRepetitionAndAvoidsImmediateRepeatAcrossCycles()
        {
            var selector = new RoomPoolSelector(poolSize: 4, seed: 2026);

            var firstCycle = new HashSet<int>();
            int lastFirstCycle = -1;
            for (int i = 0; i < 4; i++)
            {
                int index = selector.DrawNextIndex();
                Assert.That(index, Is.InRange(0, 3));
                Assert.That(firstCycle.Add(index), Is.True, "Room repeated within the same cycle.");
                lastFirstCycle = index;
            }

            int firstOfSecondCycle = selector.DrawNextIndex();
            Assert.That(firstOfSecondCycle, Is.Not.EqualTo(lastFirstCycle), "Reshuffle should avoid immediate back-to-back repeat.");

            var singlePool = new RoomPoolSelector(poolSize: 1, seed: 42);
            Assert.That(singlePool.DrawNextIndex(), Is.EqualTo(0));
            Assert.That(singlePool.DrawNextIndex(), Is.EqualTo(0));

            var emptyPool = new RoomPoolSelector(poolSize: 0, seed: 42);
            Assert.That(emptyPool.DrawNextIndex(), Is.EqualTo(-1));
        }

        [Test]
        public void RoomPoolSelector_IsDeterministicPerSeedAndVariesAcrossSeeds()
        {
            var a1 = new RoomPoolSelector(poolSize: 6, seed: 12345);
            var a2 = new RoomPoolSelector(poolSize: 6, seed: 12345);
            var b = new RoomPoolSelector(poolSize: 6, seed: 99991);

            bool anyDiff = false;
            for (int i = 0; i < 6; i++)
            {
                int v1 = a1.DrawNextIndex();
                int v2 = a2.DrawNextIndex();
                int vb = b.DrawNextIndex();
                Assert.That(v2, Is.EqualTo(v1));
                if (vb != v1)
                {
                    anyDiff = true;
                }
            }

            Assert.That(anyDiff, Is.True);
        }

        [Test]
        public void RoomPoolSelector_PickDistinctIndicesReturnsUniqueClampedSubset()
        {
            int[] picked = RoomPoolSelector.PickDistinctIndices(totalCount: 10, desiredCount: 4, seed: 777);
            Assert.That(picked.Length, Is.EqualTo(4));

            var unique = new HashSet<int>(picked);
            Assert.That(unique.Count, Is.EqualTo(4));
            for (int i = 0; i < picked.Length; i++)
            {
                Assert.That(picked[i], Is.InRange(0, 9));
            }

            int[] clamped = RoomPoolSelector.PickDistinctIndices(totalCount: 3, desiredCount: 8, seed: 777);
            Assert.That(clamped.Length, Is.EqualTo(3));
        }

        [Test]
        public void RoomShell_ResolvesConfiguredAnchorsAndFallbacks()
        {
            var host = new GameObject("RoomShellTestHost");
            try
            {
                RoomShell shell = host.AddComponent<RoomShell>();
                Assert.That(shell.GetExtractionPosition(0f), Is.EqualTo(shell.GetEntryPosition(0f)));

                Transform entry = new GameObject("Entry").transform;
                entry.SetParent(host.transform, false);
                entry.localPosition = new Vector3(1f, 0f, -7f);

                Transform reward = new GameObject("Reward").transform;
                reward.SetParent(host.transform, false);
                reward.localPosition = new Vector3(0f, 0f, 2f);

                Transform repair = new GameObject("Repair").transform;
                repair.SetParent(host.transform, false);
                repair.localPosition = new Vector3(-2f, 0f, -3f);

                Transform boss = new GameObject("Boss").transform;
                boss.SetParent(host.transform, false);
                boss.localPosition = new Vector3(0f, 0f, 8f);

                shell.ConfigureAnchors(entry, reward, null, boss, repair, new[] { reward }, new[] { repair });

                Assert.That(shell.GetEntryPosition(0.5f), Is.EqualTo(new Vector3(1f, 0.5f, -7f)));
                Assert.That(shell.GetRewardPosition(0.75f), Is.EqualTo(new Vector3(0f, 0.75f, 2f)));
                Assert.That(shell.GetExtractionPosition(0f), Is.EqualTo(new Vector3(1f, 0f, -7f)));
                Assert.That(shell.GetRepairStationPosition(0f), Is.EqualTo(new Vector3(-2f, 0f, -3f)));
                Assert.That(shell.GetBossSpawnPosition(0f), Is.EqualTo(new Vector3(0f, 0f, 8f)));
                Assert.That(shell.EnemySpawnPoints.Count, Is.EqualTo(1));
                Assert.That(shell.HazardSlots.Count, Is.EqualTo(1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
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

        [Test]
        public void RoomHazardPress_DamagesEnemiesAndPlayerWithConfiguredValues()
        {
            var pressObj = new GameObject("PressTestHost");
            var enemyObj = new GameObject("EnemyTestHost");
            var playerObj = new GameObject("PlayerTestHost");
            try
            {
                pressObj.transform.position = Vector3.zero;
                RoomHazardPress press = pressObj.AddComponent<RoomHazardPress>();

                enemyObj.transform.position = new Vector3(0.5f, 0f, 0f);
                CapsuleCollider enemyCol = enemyObj.AddComponent<CapsuleCollider>();
                enemyCol.center = new Vector3(0f, 0.9f, 0f);
                enemyCol.radius = 0.5f;
                enemyCol.height = 1.8f;
                HealthComponent enemyHealth = enemyObj.AddComponent<HealthComponent>();

                playerObj.tag = PlayerLocator.PlayerTag;
                playerObj.transform.position = new Vector3(-0.5f, 0f, 0f);
                CapsuleCollider playerCol = playerObj.AddComponent<CapsuleCollider>();
                playerCol.center = new Vector3(0f, 0.9f, 0f);
                playerCol.radius = 0.5f;
                playerCol.height = 1.8f;
                HealthComponent playerHealth = playerObj.AddComponent<HealthComponent>();

                Physics.SyncTransforms();

                float enemyBefore = enemyHealth.CurrentHealth;
                float playerBefore = playerHealth.CurrentHealth;

                press.TriggerSlamImpact();

                Assert.That(enemyHealth.CurrentHealth, Is.EqualTo(Mathf.Max(0f, enemyBefore - press.EnemyDamage)).Within(0.01f));
                Assert.That(playerHealth.CurrentHealth, Is.EqualTo(Mathf.Max(0f, playerBefore - press.PlayerDamage)).Within(0.01f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(pressObj);
                UnityEngine.Object.DestroyImmediate(enemyObj);
                UnityEngine.Object.DestroyImmediate(playerObj);
            }
        }

        [Test]
        public void ScrapWallet_TracksBalanceSpendingAndReset()
        {
            var wallet = new ScrapWallet();
            int lastEventValue = -1;
            wallet.BalanceChanged += v => lastEventValue = v;

            Assert.That(wallet.Balance, Is.EqualTo(0));
            Assert.That(wallet.Add(15), Is.EqualTo(15));
            Assert.That(lastEventValue, Is.EqualTo(15));

            Assert.That(wallet.TrySpend(20), Is.False);
            Assert.That(wallet.Balance, Is.EqualTo(15));

            Assert.That(wallet.TrySpend(10), Is.True);
            Assert.That(wallet.Balance, Is.EqualTo(5));
            Assert.That(lastEventValue, Is.EqualTo(5));

            wallet.Reset();
            Assert.That(wallet.Balance, Is.EqualTo(0));
            Assert.That(lastEventValue, Is.EqualTo(0));
        }

        [Test]
        public void RoomRewardPlanner_OnlyPicksFromRoomEnemiesOrFallsBackToScrap()
        {
            var eligible = new[] { 1, 3 };

            for (int seed = 100; seed < 120; seed++)
            {
                RoomRewardDecision alwaysModule = RoomRewardPlanner.PlanNormalRoomReward(
                    eligible,
                    moduleDropChance: 1f,
                    minScrap: 10,
                    maxScrap: 20,
                    isOverloaded: false,
                    seed: seed);

                Assert.That(alwaysModule.Kind, Is.EqualTo(RoomRewardKind.Module));
                Assert.That(eligible, Does.Contain(alwaysModule.EnemyPoolIndex));
            }

            RoomRewardDecision alwaysScrap = RoomRewardPlanner.PlanNormalRoomReward(
                eligible,
                moduleDropChance: 0f,
                minScrap: 10,
                maxScrap: 20,
                isOverloaded: false,
                seed: 55);
            Assert.That(alwaysScrap.Kind, Is.EqualTo(RoomRewardKind.Scrap));
            Assert.That(alwaysScrap.ScrapAmount, Is.InRange(10, 20));

            RoomRewardDecision noEligibleEnemies = RoomRewardPlanner.PlanNormalRoomReward(
                Array.Empty<int>(),
                moduleDropChance: 1f,
                minScrap: 10,
                maxScrap: 10,
                isOverloaded: true,
                seed: 55);
            Assert.That(noEligibleEnemies.Kind, Is.EqualTo(RoomRewardKind.Scrap));
            Assert.That(noEligibleEnemies.ScrapAmount, Is.EqualTo(15));
        }

        [Test]
        public void HubSceneRules_IdentifiesMainHubOnly()
        {
            Assert.That(HubSceneRules.IsMainHubScene("MainHub"), Is.True);
            Assert.That(HubSceneRules.IsMainHubScene("mainhub"), Is.True);
            Assert.That(HubSceneRules.IsMainHubScene("Stage_Factory"), Is.False);
            Assert.That(HubSceneRules.IsMainHubScene("Gym_Greybox"), Is.False);
            Assert.That(HubSceneRules.IsMainHubScene(string.Empty), Is.False);
            Assert.That(HubSceneRules.IsMainHubScene(null), Is.False);
        }

        [Test]
        public void RoomRewardPlanner_EnforcesRepairStationScarcityAndBlocksBossRoom()
        {
            Assert.That(RoomRewardPlanner.ShouldSpawnRepairStation(
                isBossRoom: true, roomIndex: 5, busAllowsRepair: true, isOverloaded: true,
                spawnedRepairStationsInRun: 0, maxRepairStationsPerRun: 2, baseChance: 1f, seed: 42), Is.False);

            Assert.That(RoomRewardPlanner.ShouldSpawnRepairStation(
                isBossRoom: false, roomIndex: 0, busAllowsRepair: true, isOverloaded: false,
                spawnedRepairStationsInRun: 0, maxRepairStationsPerRun: 1, baseChance: 1f, seed: 42), Is.False);

            Assert.That(RoomRewardPlanner.ShouldSpawnRepairStation(
                isBossRoom: false, roomIndex: 2, busAllowsRepair: false, isOverloaded: false,
                spawnedRepairStationsInRun: 0, maxRepairStationsPerRun: 1, baseChance: 1f, seed: 42), Is.False);

            Assert.That(RoomRewardPlanner.ShouldSpawnRepairStation(
                isBossRoom: false, roomIndex: 2, busAllowsRepair: true, isOverloaded: false,
                spawnedRepairStationsInRun: 1, maxRepairStationsPerRun: 1, baseChance: 1f, seed: 42), Is.False);

            Assert.That(RoomRewardPlanner.ShouldSpawnRepairStation(
                isBossRoom: false, roomIndex: 2, busAllowsRepair: true, isOverloaded: false,
                spawnedRepairStationsInRun: 0, maxRepairStationsPerRun: 1, baseChance: 1f, seed: 42), Is.True);
        }

        [Test]
        public void CircuitExitDoor_RequiresUnlockedPlayerInsideAndInteractInput()
        {
            Assert.That(CircuitExitDoor.CanTriggerDoorInteract(true, false, true, true, 1f), Is.True);
            Assert.That(CircuitExitDoor.CanTriggerDoorInteract(false, false, true, true, 1f), Is.False);
            Assert.That(CircuitExitDoor.CanTriggerDoorInteract(true, true, true, true, 1f), Is.False);
            Assert.That(CircuitExitDoor.CanTriggerDoorInteract(true, false, false, true, 1f), Is.False);
            Assert.That(CircuitExitDoor.CanTriggerDoorInteract(true, false, true, false, 1f), Is.False);
            Assert.That(CircuitExitDoor.CanTriggerDoorInteract(true, false, true, true, 0f), Is.False);
        }

        [Test]
        public void PlayerControlGate_RefCountsLocksAndResetsCleanly()
        {
            PlayerControlGate.Reset();
            Assert.That(PlayerControlGate.IsLocked, Is.False);

            PlayerControlGate.PushLock();
            PlayerControlGate.PushLock();
            Assert.That(PlayerControlGate.IsLocked, Is.True);

            PlayerControlGate.PopLock();
            Assert.That(PlayerControlGate.IsLocked, Is.True);

            PlayerControlGate.PopLock();
            Assert.That(PlayerControlGate.IsLocked, Is.False);

            PlayerControlGate.PopLock();
            Assert.That(PlayerControlGate.IsLocked, Is.False);
        }

        [Test]
        public void RoomShell_ConfigureSingleCenterExitCentersDoorAAndHidesDoorB()
        {
            var host = new GameObject("RoomShellExitTestHost");
            try
            {
                RoomShell shell = host.AddComponent<RoomShell>();

                var doorAObj = new GameObject("ExitDoor_A");
                doorAObj.transform.SetParent(host.transform, false);
                doorAObj.transform.localPosition = new Vector3(-6f, 0f, 8.6f);
                CircuitExitDoor doorA = doorAObj.AddComponent<CircuitExitDoor>();

                var doorBObj = new GameObject("ExitDoor_B");
                doorBObj.transform.SetParent(host.transform, false);
                doorBObj.transform.localPosition = new Vector3(6f, 0f, 8.6f);
                CircuitExitDoor doorB = doorBObj.AddComponent<CircuitExitDoor>();

                shell.ConfigureDoors(doorA, doorB);
                shell.ConfigureSingleCenterExit(true);

                Assert.That(doorAObj.transform.localPosition, Is.EqualTo(new Vector3(0f, 0f, 8.6f)));
                Assert.That(doorBObj.activeSelf, Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void EnemyCrowdCoordinator_DistributesFlankSlotsPrioritiesAndSeparation()
        {
            EnemyCrowdCoordinator.ClearAll();
            var a = new GameObject("EnemyA");
            var b = new GameObject("EnemyB");
            var c = new GameObject("EnemyC");
            try
            {
                a.transform.position = new Vector3(0f, 0f, 0f);
                b.transform.position = new Vector3(0.4f, 0f, 0f);
                c.transform.position = new Vector3(8f, 0f, 0f);

                int pBoss = EnemyCrowdCoordinator.ComputeAvoidancePriority(EnemyCrowdRole.Boss, 0);
                int pClose0 = EnemyCrowdCoordinator.Register(a.transform, EnemyCrowdRole.CloseRange, 1.8f);
                int pClose1 = EnemyCrowdCoordinator.Register(b.transform, EnemyCrowdRole.CloseRange, 1.8f);
                int pChaser = EnemyCrowdCoordinator.Register(c.transform, EnemyCrowdRole.MeleeChaser, 1.4f);

                Assert.That(pBoss, Is.LessThan(pClose0));
                Assert.That(pClose0, Is.Not.EqualTo(pClose1));
                Assert.That(pClose0, Is.LessThan(pChaser));

                Vector3 sepA = EnemyCrowdCoordinator.ComputeSeparationVector(a.transform, 1.8f);
                Vector3 sepB = EnemyCrowdCoordinator.ComputeSeparationVector(b.transform, 1.8f);
                Assert.That(sepA.x, Is.LessThan(0f));
                Assert.That(sepB.x, Is.GreaterThan(0f));

                Vector3 slot0 = EnemyCrowdCoordinator.ComputeRingSlotPosition(Vector3.zero, Vector3.zero, 0, 3, 3f);
                Vector3 slot1 = EnemyCrowdCoordinator.ComputeRingSlotPosition(Vector3.zero, Vector3.zero, 1, 3, 3f);
                Vector3 slot2 = EnemyCrowdCoordinator.ComputeRingSlotPosition(Vector3.zero, Vector3.zero, 2, 3, 3f);
                Assert.That(Vector3.Distance(slot0, slot1), Is.GreaterThan(4.5f));
                Assert.That(Vector3.Distance(slot1, slot2), Is.GreaterThan(4.5f));
            }
            finally
            {
                EnemyCrowdCoordinator.ClearAll();
                UnityEngine.Object.DestroyImmediate(a);
                UnityEngine.Object.DestroyImmediate(b);
                UnityEngine.Object.DestroyImmediate(c);
            }
        }
    }
}
