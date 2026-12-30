using System.Collections.Generic;
using UnityEngine;

namespace ScrapCircuit.Arena
{
    public readonly struct EnemySpawnOption
    {
        public readonly int PoolIndex;
        public readonly float Cost;
        public readonly float Weight;
        public readonly int MinRoomIndex;

        public EnemySpawnOption(int poolIndex, float cost, float weight, int minRoomIndex)
        {
            PoolIndex = poolIndex;
            Cost = Mathf.Max(0.25f, cost);
            Weight = Mathf.Max(0.01f, weight);
            MinRoomIndex = Mathf.Max(0, minRoomIndex);
        }
    }

    public static class EnemyBudgetPlanner
    {
        private const int MaxIterations = 128;

        public static List<int> Plan(IReadOnlyList<EnemySpawnOption> options, float budget, int roomIndex, int maxEnemies, int seed)
        {
            var result = new List<int>();
            if (options == null || options.Count == 0 || maxEnemies <= 0)
            {
                return result;
            }

            var rng = new System.Random(seed);
            float remaining = Mathf.Max(0f, budget);

            for (int i = 0; i < MaxIterations && result.Count < maxEnemies; i++)
            {
                int pick = PickAffordable(options, remaining, roomIndex, rng);
                if (pick < 0)
                {
                    break;
                }

                result.Add(options[pick].PoolIndex);
                remaining -= options[pick].Cost;
            }

            if (result.Count == 0)
            {
                int cheapest = FindCheapestEligible(options, roomIndex);
                if (cheapest >= 0)
                {
                    result.Add(options[cheapest].PoolIndex);
                }
            }

            return result;
        }

        public static float SumCost(IReadOnlyList<EnemySpawnOption> options, IReadOnlyList<int> plannedPoolIndices)
        {
            float total = 0f;
            for (int i = 0; i < plannedPoolIndices.Count; i++)
            {
                for (int j = 0; j < options.Count; j++)
                {
                    if (options[j].PoolIndex == plannedPoolIndices[i])
                    {
                        total += options[j].Cost;
                        break;
                    }
                }
            }

            return total;
        }

        private static bool IsEligible(in EnemySpawnOption option, int roomIndex)
        {
            return roomIndex >= option.MinRoomIndex;
        }

        private static int PickAffordable(IReadOnlyList<EnemySpawnOption> options, float remaining, int roomIndex, System.Random rng)
        {
            double total = 0d;
            for (int i = 0; i < options.Count; i++)
            {
                if (IsEligible(options[i], roomIndex) && options[i].Cost <= remaining + 0.0001f)
                {
                    total += options[i].Weight;
                }
            }

            if (total <= 0d)
            {
                return -1;
            }

            double roll = rng.NextDouble() * total;
            double accumulated = 0d;
            int lastValid = -1;
            for (int i = 0; i < options.Count; i++)
            {
                if (!IsEligible(options[i], roomIndex) || options[i].Cost > remaining + 0.0001f)
                {
                    continue;
                }

                lastValid = i;
                accumulated += options[i].Weight;
                if (roll <= accumulated)
                {
                    return i;
                }
            }

            return lastValid;
        }

        private static int FindCheapestEligible(IReadOnlyList<EnemySpawnOption> options, int roomIndex)
        {
            int best = -1;
            for (int i = 0; i < options.Count; i++)
            {
                if (!IsEligible(options[i], roomIndex))
                {
                    continue;
                }

                if (best < 0 || options[i].Cost < options[best].Cost)
                {
                    best = i;
                }
            }

            return best;
        }
    }
}
