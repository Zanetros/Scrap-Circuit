using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ScrapCircuit.Editor
{
    public static class PlayerModelReimportTool
    {
        private const string PlayerModelPath = "Assets/_Project/Art/Models/Player/Player_Model.fbx";

        private static readonly string[] AnimFbxPaths =
        {
            "Assets/_Project/Art/Animations/Player/Player_Idle.fbx",
            "Assets/_Project/Art/Animations/Player/Player_Running.fbx",
            "Assets/_Project/Art/Animations/Player/Player_left_dash.fbx",
            "Assets/_Project/Art/Animations/Player/Player_right_dash.fbx"
        };

        private static readonly string[] TargetScenes =
        {
            "Assets/_Project/Scenes/MainHub.unity",
            "Assets/_Project/Scenes/Stage_Factory.unity",
            "Assets/_Project/Scenes/Gym_Greybox.unity"
        };

        [MenuItem("Tools/Scrap Circuit/Reimport Modular Player Model & Rig")]
        public static void ReimportModularPlayerModelAndRig()
        {
            if (!File.Exists(PlayerModelPath))
            {
                Debug.LogError($"[PlayerModelReimportTool] Missing {PlayerModelPath}.");
                return;
            }

            ModelImporter importer = AssetImporter.GetAtPath(PlayerModelPath) as ModelImporter;
            if (importer != null)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.autoGenerateAvatarMappingIfUnspecified = true;
                importer.humanDescription = CreateDefaultHumanDescription();
                importer.SaveAndReimport();
            }

            Avatar avatar = LoadAvatar(PlayerModelPath);
            bool avatarOk = avatar != null && avatar.isValid && avatar.isHuman;

            for (int i = 0; i < AnimFbxPaths.Length; i++)
            {
                string animPath = AnimFbxPaths[i];
                if (!File.Exists(animPath))
                {
                    continue;
                }

                ModelImporter animImporter = AssetImporter.GetAtPath(animPath) as ModelImporter;
                if (animImporter == null)
                {
                    continue;
                }

                animImporter.animationType = ModelImporterAnimationType.Human;
                animImporter.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                animImporter.sourceAvatar = null;
                animImporter.autoGenerateAvatarMappingIfUnspecified = true;
                animImporter.humanDescription = CreateDefaultHumanDescription();
                animImporter.SaveAndReimport();
            }

            if (avatarOk)
            {
                string prevScene = SceneManager.GetActiveScene().path;
                for (int i = 0; i < TargetScenes.Length; i++)
                {
                    string scenePath = TargetScenes[i];
                    if (!File.Exists(scenePath))
                    {
                        continue;
                    }

                    Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                    Animator[] animators = UnityEngine.Object.FindObjectsByType<Animator>(
                        FindObjectsInactive.Include,
                        FindObjectsSortMode.None);
                    bool dirty = false;
                    for (int a = 0; a < animators.Length; a++)
                    {
                        Animator anim = animators[a];
                        if (anim != null && anim.gameObject.name == "PlayerModelVisual")
                        {
                            anim.avatar = avatar;
                            EditorUtility.SetDirty(anim);
                            dirty = true;
                        }
                    }

                    if (dirty)
                    {
                        EditorSceneManager.SaveScene(scene);
                    }
                }

                if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene))
                {
                    EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
                }
            }

            List<string> meshNames = CollectChildMeshNames(PlayerModelPath);
            string summary =
                $"avatarFound={avatar != null}, isValid={avatar != null && avatar.isValid}, " +
                $"isHuman={avatar != null && avatar.isHuman}, meshes=[{string.Join(", ", meshNames)}]";

            AssetDatabase.SaveAssets();

            if (avatarOk)
            {
                Debug.Log($"[PlayerModelReimportTool] Reimport OK: {summary}");
            }
            else
            {
                Debug.LogError($"[PlayerModelReimportTool] Avatar invalid after reimport: {summary}");
            }
        }

        private static HumanDescription CreateDefaultHumanDescription()
        {
            return new HumanDescription
            {
                upperArmTwist = 0.5f,
                lowerArmTwist = 0.5f,
                upperLegTwist = 0.5f,
                lowerLegTwist = 0.5f,
                armStretch = 0.05f,
                legStretch = 0.05f,
                feetSpacing = 0f,
                hasTranslationDoF = false
            };
        }

        private static Avatar LoadAvatar(string assetPath)
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is Avatar avatar)
                {
                    return avatar;
                }
            }

            return null;
        }

        private static List<string> CollectChildMeshNames(string assetPath)
        {
            List<string> names = new List<string>();
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (root == null)
            {
                return names;
            }

            SkinnedMeshRenderer[] renderers = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                {
                    names.Add(renderers[i].gameObject.name);
                }
            }

            return names;
        }
    }
}
