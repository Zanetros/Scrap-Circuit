using System.Collections.Generic;
using ScrapCircuit.Enemies;
using UnityEngine;

namespace ScrapCircuit.Arena
{
    public static class WaveSpawnSelection
    {
        public static float ResolveWeight(
            GameObject[] prefabs,
            float[] explicitWeights,
            int index,
            float contactChaserDefaultWeight)
        {
            if (explicitWeights != null && index >= 0 && index < explicitWeights.Length && explicitWeights[index] > 0f)
            {
                return explicitWeights[index];
            }

            if (prefabs != null &&
                index >= 0 &&
                index < prefabs.Length &&
                prefabs[index] != null &&
                prefabs[index].GetComponent<ContactChaserEnemyController>() != null)
            {
                return Mathf.Max(0.01f, contactChaserDefaultWeight);
            }

            return 1f;
        }

        public static int SelectWeightedTypeIndex(
            IReadOnlyList<float> weights,
            IReadOnlyList<int> availableCounts,
            float normalizedRoll)
        {
            if (weights == null || availableCounts == null)
            {
                return -1;
            }

            int count = Mathf.Min(weights.Count, availableCounts.Count);
            float totalWeight = 0f;
            int lastAvailable = -1;

            for (int i = 0; i < count; i++)
            {
                if (availableCounts[i] <= 0)
                {
                    continue;
                }

                float w = weights[i] > 0f ? weights[i] : 0f;
                if (w <= 0f)
                {
                    continue;
                }

                totalWeight += w;
                lastAvailable = i;
            }

            if (totalWeight <= 0f || lastAvailable < 0)
            {
                return -1;
            }

            float target = Mathf.Clamp01(normalizedRoll) * totalWeight;
            float cumulative = 0f;

            for (int i = 0; i < count; i++)
            {
                if (availableCounts[i] <= 0 || weights[i] <= 0f)
                {
                    continue;
                }

                cumulative += weights[i];
                if (target <= cumulative)
                {
                    return i;
                }
            }

            return lastAvailable;
        }

#if UNITY_EDITOR
        private const string ScrapOrbPrefabPath = "Assets/_Project/Prefabs/Enemies/Enemy_ScrapOrb.prefab";

        public static bool TryAutoRegisterScrapOrb(
            ref GameObject[] enemyPrefabs,
            ref float[] enemySpawnWeights,
            float contactChaserWeight)
        {
            if (enemyPrefabs == null || enemyPrefabs.Length == 0)
            {
                return false;
            }

            GameObject scrapOrbPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(ScrapOrbPrefabPath);
            if (scrapOrbPrefab == null)
            {
                return false;
            }

            bool alreadyPresent = false;
            for (int i = 0; i < enemyPrefabs.Length; i++)
            {
                if (enemyPrefabs[i] == scrapOrbPrefab)
                {
                    alreadyPresent = true;
                    break;
                }
            }

            bool changed = false;
            if (!alreadyPresent)
            {
                int oldLength = enemyPrefabs.Length;
                GameObject[] updatedPrefabs = new GameObject[oldLength + 1];
                for (int i = 0; i < oldLength; i++)
                {
                    updatedPrefabs[i] = enemyPrefabs[i];
                }

                updatedPrefabs[oldLength] = scrapOrbPrefab;
                enemyPrefabs = updatedPrefabs;
                changed = true;
            }

            if (enemySpawnWeights == null || enemySpawnWeights.Length != enemyPrefabs.Length)
            {
                float[] updatedWeights = new float[enemyPrefabs.Length];
                for (int i = 0; i < enemyPrefabs.Length; i++)
                {
                    updatedWeights[i] = ResolveWeight(enemyPrefabs, enemySpawnWeights, i, contactChaserWeight);
                }

                enemySpawnWeights = updatedWeights;
                changed = true;
            }

            return changed;
        }
#endif
    }
}
