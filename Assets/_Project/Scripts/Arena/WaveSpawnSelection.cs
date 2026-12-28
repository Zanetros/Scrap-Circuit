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
            float contactChaserDefaultWeight,
            float jetpackEnemyDefaultWeight = 0.65f)
        {
            if (explicitWeights != null && index >= 0 && index < explicitWeights.Length && explicitWeights[index] > 0f)
            {
                return explicitWeights[index];
            }

            if (prefabs != null && index >= 0 && index < prefabs.Length && prefabs[index] != null)
            {
                if (prefabs[index].GetComponent<ContactChaserEnemyController>() != null)
                {
                    return Mathf.Max(0.01f, contactChaserDefaultWeight);
                }

                if (prefabs[index].GetComponent<JetpackMissileEnemyController>() != null)
                {
                    return Mathf.Max(0.01f, jetpackEnemyDefaultWeight);
                }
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
        private const string JetpackBomberPrefabPath = "Assets/_Project/Prefabs/Enemies/Enemy_JetpackBomber.prefab";

        [UnityEditor.InitializeOnLoadMethod]
        private static void ScheduleOpenSceneWavePoolSync()
        {
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    return;
                }

                WaveSpawner[] spawners = Object.FindObjectsByType<WaveSpawner>(FindObjectsSortMode.None);
                for (int i = 0; i < spawners.Length; i++)
                {
                    if (spawners[i] != null)
                    {
                        spawners[i].SyncEditorWavePoolIfNeeded();
                    }
                }
            };
        }

        public static bool TryAutoRegisterNewEnemies(
            ref GameObject[] enemyPrefabs,
            ref float[] enemySpawnWeights,
            float contactChaserWeight,
            float jetpackWeight,
            bool forceSyncSpecialWeights = false)
        {
            if (enemyPrefabs == null || enemyPrefabs.Length == 0)
            {
                return false;
            }

            bool changed = false;
            changed |= EnsurePrefabPresent(ref enemyPrefabs, ScrapOrbPrefabPath);
            changed |= EnsurePrefabPresent(ref enemyPrefabs, JetpackBomberPrefabPath);

            if (changed || forceSyncSpecialWeights || enemySpawnWeights == null || enemySpawnWeights.Length != enemyPrefabs.Length)
            {
                float[] updatedWeights = new float[enemyPrefabs.Length];
                for (int i = 0; i < enemyPrefabs.Length; i++)
                {
                    GameObject prefab = enemyPrefabs[i];
                    if (forceSyncSpecialWeights && prefab != null && prefab.GetComponent<ContactChaserEnemyController>() != null)
                    {
                        updatedWeights[i] = Mathf.Max(0.05f, contactChaserWeight);
                    }
                    else if (forceSyncSpecialWeights && prefab != null && prefab.GetComponent<JetpackMissileEnemyController>() != null)
                    {
                        updatedWeights[i] = Mathf.Max(0.05f, jetpackWeight);
                    }
                    else
                    {
                        updatedWeights[i] = ResolveWeight(enemyPrefabs, enemySpawnWeights, i, contactChaserWeight, jetpackWeight);
                    }
                }

                enemySpawnWeights = updatedWeights;
                changed = true;
            }

            return changed;
        }

        private static bool EnsurePrefabPresent(ref GameObject[] enemyPrefabs, string prefabPath)
        {
            GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                return false;
            }

            for (int i = 0; i < enemyPrefabs.Length; i++)
            {
                if (enemyPrefabs[i] == prefab)
                {
                    return false;
                }
            }

            int oldLength = enemyPrefabs.Length;
            GameObject[] updated = new GameObject[oldLength + 1];
            for (int i = 0; i < oldLength; i++)
            {
                updated[i] = enemyPrefabs[i];
            }

            updated[oldLength] = prefab;
            enemyPrefabs = updated;
            return true;
        }
#endif
    }
}
