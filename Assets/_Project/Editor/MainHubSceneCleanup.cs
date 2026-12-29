#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ScrapCircuit.EditorTools
{
    public static class MainHubSceneCleanup
    {
        [MenuItem("Scrap Circuit/Clean Wave Objects From Active Scene")]
        public static void CleanWaveObjectsFromActiveScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
            {
                Debug.LogWarning("[MainHubSceneCleanup] No valid active scene.");
                return;
            }

            int removedObjects = 0;
            int removedMissingScripts = 0;

            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform[] allTransforms = roots[i].GetComponentsInChildren<Transform>(true);
                for (int j = allTransforms.Length - 1; j >= 0; j--)
                {
                    if (allTransforms[j] == null) continue;
                    GameObject go = allTransforms[j].gameObject;
                    string objName = go.name;

                    if (objName.IndexOf("WaveSpawner", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        objName.IndexOf("WaveBanner", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        objName.IndexOf("WaveManager", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        Undo.DestroyObjectImmediate(go);
                        removedObjects++;
                        continue;
                    }

                    int missingCount = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                    if (missingCount > 0)
                    {
                        Undo.RegisterCompleteObjectUndo(go, "Remove Missing Scripts");
                        GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
                        removedMissingScripts += missingCount;
                    }
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[MainHubSceneCleanup] Scene '{scene.name}': removed {removedObjects} wave object(s) and {removedMissingScripts} missing script(s). Remember to Save (Ctrl+S).");
        }
    }
}
#endif
