using System;
using System.Collections.Generic;

namespace ScrapCircuit.Arena
{
    public enum RoomRewardKind
    {
        None = 0,
        Module = 1,
        Scrap = 2
    }

    public readonly struct RoomRewardDecision
    {
        public readonly RoomRewardKind Kind;
        public readonly int EnemyPoolIndex;
        public readonly int ScrapAmount;

        public RoomRewardDecision(RoomRewardKind kind, int enemyPoolIndex, int scrapAmount)
        {
            Kind = kind;
            EnemyPoolIndex = enemyPoolIndex;
            ScrapAmount = scrapAmount;
        }
    }

    public static class RoomRewardPlanner
    {
        public static RoomRewardDecision PlanNormalRoomReward(
            IReadOnlyList<int> eligibleEnemyPoolIndices,
            float moduleDropChance,
            int minScrap,
            int maxScrap,
            bool isOverloaded,
            int seed)
        {
            var rng = new System.Random(seed ^ 0x6C4D);
            bool hasEligibleModules = eligibleEnemyPoolIndices != null && eligibleEnemyPoolIndices.Count > 0;
            float clampedChance = moduleDropChance < 0f ? 0f : (moduleDropChance > 1f ? 1f : moduleDropChance);

            if (hasEligibleModules && rng.NextDouble() < clampedChance)
            {
                int chosenIndex = eligibleEnemyPoolIndices[rng.Next(0, eligibleEnemyPoolIndices.Count)];
                return new RoomRewardDecision(RoomRewardKind.Module, chosenIndex, 0);
            }

            int safeMin = Math.Max(1, minScrap);
            int safeMax = Math.Max(safeMin, maxScrap);
            int amount = rng.Next(safeMin, safeMax + 1);
            if (isOverloaded)
            {
                amount = (int)Math.Ceiling(amount * 1.5f);
            }

            return new RoomRewardDecision(RoomRewardKind.Scrap, -1, amount);
        }
    }
}
