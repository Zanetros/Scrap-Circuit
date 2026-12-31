#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using ScrapCircuit.Arena;
using ScrapCircuit.Character;
using ScrapCircuit.Circuit;
using ScrapCircuit.Core;
using ScrapCircuit.Enemies;
using ScrapCircuit.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace ScrapCircuit.EditorTools
{
    public static class TrainingGymBuilder
    {
        private const string MainHubScenePath = "Assets/_Project/Scenes/MainHub.unity";
        private const string GymScenePath = "Assets/_Project/Scenes/Gym_Greybox.unity";
        private const string MaterialsCircuitRoot = "Assets/_Project/Art/Materials/Circuit";
        private const string MaterialsGreyboxRoot = "Assets/_Project/Art/Materials/Greybox";

        private const string HubTrainingGateName = "Gate_TrainingGym";
        private const string GymReturnGateName = "Gate_Return_MainHub";
        private const string TrainingRootName = "TrainingGymSetup";

        [MenuItem("Tools/Scrap Circuit/Setup Training Gym & Hub Gate")]
        [MenuItem("Scrap Circuit/Setup Training Gym & Hub Gate")]
        public static void SetupTrainingGymAndHubGate()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            if (!File.Exists(MainHubScenePath) || !File.Exists(GymScenePath))
            {
                Debug.LogError("[TrainingGymBuilder] Missing MainHub.unity or Gym_Greybox.unity.");
                return;
            }

            Material wallMat = FactoryStagePrefabFactory.EnsureMaterial(
                $"{MaterialsCircuitRoot}/Mat_Circuit_Wall.mat", new Color(0.28f, 0.31f, 0.36f, 1f), Color.black, 0.25f);
            Material accentMat = FactoryStagePrefabFactory.EnsureMaterial(
                $"{MaterialsCircuitRoot}/Mat_Circuit_Accent.mat", new Color(0.2f, 0.85f, 1f, 1f), new Color(0.1f, 0.4f, 0.5f, 1f), 0.5f);
            Material warnMat = FactoryStagePrefabFactory.EnsureMaterial(
                $"{MaterialsCircuitRoot}/Mat_Circuit_Warn.mat", new Color(1f, 0.52f, 0.12f, 1f), new Color(0.45f, 0.2f, 0.04f, 1f), 0.4f);
            Material dummyMat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsGreyboxRoot}/Mat_Greybox_EnemyChassis.mat") ?? wallMat;

            string previousScenePath = SceneManager.GetActiveScene().path;

            AddTrainingGateToMainHub(wallMat, accentMat);
            ConfigureGymScene(wallMat, accentMat, warnMat, dummyMat);

            EnsureSceneInBuildSettings(MainHubScenePath);
            EnsureSceneInBuildSettings(GymScenePath);

            if (!string.IsNullOrEmpty(previousScenePath) && File.Exists(previousScenePath))
            {
                EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[TrainingGymBuilder] Configured Hub training gate -> Gym_Greybox, infinite TrainingDummy, infinite module pickups, and return gate -> MainHub.");
        }

        private static void AddTrainingGateToMainHub(Material frameMat, Material cableMat)
        {
            Scene hubScene = EditorSceneManager.OpenScene(MainHubScenePath, OpenSceneMode.Single);
            RemoveRootIfExists(hubScene, HubTrainingGateName);

            float eastX = 11.2f;
            GameObject eastWall = GameObject.Find("Wall_East");
            if (eastWall != null)
            {
                eastX = eastWall.transform.position.x - 1.4f;
            }

            HubStageGate gate = FactoryStagePrefabFactory.CreateHubGateInScene(
                HubTrainingGateName,
                new Vector3(eastX, 0f, 0f),
                "training_gym",
                "ARENA DE TREINO",
                "Gym_Greybox",
                string.Empty,
                startsUnlocked: true,
                playable: true,
                frameMat,
                cableMat);

            gate.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            OrientGateLabelsForIsoCamera(gate.transform);

            EditorSceneManager.MarkSceneDirty(hubScene);
            EditorSceneManager.SaveScene(hubScene, MainHubScenePath);
        }

        private static void ConfigureGymScene(Material frameMat, Material accentMat, Material warnMat, Material dummyMat)
        {
            Scene gymScene = EditorSceneManager.OpenScene(GymScenePath, OpenSceneMode.Single);

            RemoveRootIfExists(gymScene, TrainingRootName);
            RemoveRootIfExists(gymScene, GymReturnGateName);
            RemoveLegacyCombatObjects(gymScene);

            GameObject setupRoot = new GameObject(TrainingRootName);

            PlayerMotor playerMotor = UnityEngine.Object.FindFirstObjectByType<PlayerMotor>();
            if (playerMotor != null)
            {
                playerMotor.transform.position = new Vector3(0f, 0f, -3.5f);
                EditorUtility.SetDirty(playerMotor.gameObject);
            }

            BuildTrainingDummy(setupRoot.transform, new Vector3(0f, 0f, 3.0f), dummyMat, warnMat, frameMat);

            SpawnInfiniteModuleStation(
                setupRoot.transform,
                "Station_TorchModule",
                "Assets/_Project/Prefabs/Modules/Pickup_TorchModule.prefab",
                new Vector3(-6.2f, 0f, 2.2f),
                "MAÇARICO",
                warnMat);
            SpawnInfiniteModuleStation(
                setupRoot.transform,
                "Station_RivetCannonModule",
                "Assets/_Project/Prefabs/Modules/Pickup_RivetCannonModule.prefab",
                new Vector3(-6.2f, 0f, -2.0f),
                "CANHÃO DE REBITE",
                warnMat);
            SpawnInfiniteModuleStation(
                setupRoot.transform,
                "Station_JetpackModule",
                "Assets/_Project/Prefabs/Modules/Pickup_JetpackModule.prefab",
                new Vector3(6.2f, 0f, 2.2f),
                "JETPACK",
                accentMat);
            SpawnInfiniteModuleStation(
                setupRoot.transform,
                "Station_SpeedBootsModule",
                "Assets/_Project/Prefabs/Modules/Pickup_SpeedBootsModule.prefab",
                new Vector3(6.2f, 0f, -2.0f),
                "BOTAS VELOZES",
                accentMat);

            float northZ = 10.5f;
            GameObject northWall = GameObject.Find("Wall_North");
            if (northWall != null)
            {
                northZ = northWall.transform.position.z - 1.4f;
            }

            HubStageGate returnGate = FactoryStagePrefabFactory.CreateHubGateInScene(
                GymReturnGateName,
                new Vector3(0f, 0f, northZ),
                "main_hub_return",
                "VOLTAR AO HUB",
                "MainHub",
                string.Empty,
                startsUnlocked: true,
                playable: true,
                frameMat,
                accentMat);
            OrientGateLabelsForIsoCamera(returnGate.transform);

            EnsureModulePickupModalExists();

            EditorSceneManager.MarkSceneDirty(gymScene);
            EditorSceneManager.SaveScene(gymScene, GymScenePath);
        }

        private static void BuildTrainingDummy(
            Transform parent,
            Vector3 position,
            Material bodyMat,
            Material accentMat,
            Material baseMat)
        {
            GameObject root = new GameObject("TrainingDummy");
            root.transform.SetParent(parent, false);
            root.transform.position = position;

            CapsuleCollider col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 1.05f, 0f);
            col.radius = 0.62f;
            col.height = 2.1f;

            GameObject visual = new GameObject("VisualRoot");
            visual.transform.SetParent(root.transform, false);

            CreatePrimitive(visual.transform, "Pedestal", PrimitiveType.Cylinder, new Vector3(0f, 0.1f, 0f), new Vector3(1.4f, 0.1f, 1.4f), baseMat);
            CreatePrimitive(visual.transform, "Pole", PrimitiveType.Cylinder, new Vector3(0f, 0.65f, 0f), new Vector3(0.24f, 0.55f, 0.24f), baseMat);
            CreatePrimitive(visual.transform, "Torso", PrimitiveType.Cube, new Vector3(0f, 1.25f, 0f), new Vector3(0.95f, 0.95f, 0.65f), bodyMat);
            CreatePrimitive(visual.transform, "TargetCore", PrimitiveType.Sphere, new Vector3(0f, 1.28f, -0.34f), new Vector3(0.36f, 0.36f, 0.16f), accentMat);
            CreatePrimitive(visual.transform, "ShoulderBar", PrimitiveType.Cube, new Vector3(0f, 1.48f, 0f), new Vector3(1.45f, 0.24f, 0.34f), baseMat);
            CreatePrimitive(visual.transform, "Head", PrimitiveType.Cube, new Vector3(0f, 1.92f, 0f), new Vector3(0.55f, 0.45f, 0.5f), bodyMat);
            CreatePrimitive(visual.transform, "Visor", PrimitiveType.Cube, new Vector3(0f, 1.94f, -0.26f), new Vector3(0.42f, 0.12f, 0.08f), accentMat);

            HealthComponent health = root.AddComponent<HealthComponent>();
            SerializedObject hso = new SerializedObject(health);
            hso.FindProperty("baseMaxHealth").floatValue = 1000f;
            hso.FindProperty("neverDie").boolValue = true;
            hso.ApplyModifiedPropertiesWithoutUndo();

            HitFlashFeedback flash = root.AddComponent<HitFlashFeedback>();
            SerializedObject fso = new SerializedObject(flash);
            fso.FindProperty("visualRoot").objectReferenceValue = visual.transform;
            fso.ApplyModifiedPropertiesWithoutUndo();

            TextMesh label = CreateWorldLabel(root.transform, "StatsLabel", new Vector3(0f, 2.75f, 0f), "ALVO DE TREINO\nVIDA INFINITA", new Color(1f, 0.88f, 0.35f, 1f), 42);

            TrainingDummy dummy = root.AddComponent<TrainingDummy>();
            dummy.ConfigureReferences(visual.transform, label);
        }

        private static void SpawnInfiniteModuleStation(
            Transform parent,
            string stationName,
            string pickupPrefabPath,
            Vector3 position,
            string caption,
            Material padMat)
        {
            GameObject station = new GameObject(stationName);
            station.transform.SetParent(parent, false);
            station.transform.position = position;

            CreatePrimitive(station.transform, "PedestalPad", PrimitiveType.Cylinder, new Vector3(0f, 0.05f, 0f), new Vector3(1.65f, 0.05f, 1.65f), padMat);
            CreateWorldLabel(station.transform, "ModuleLabel", new Vector3(0f, 2.05f, 0f), $"{caption}\n[Q] TROCAR", Color.white, 34);

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(pickupPrefabPath);
            if (prefab == null)
            {
                Debug.LogWarning($"[TrainingGymBuilder] Missing pickup prefab: {pickupPrefabPath}");
                return;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, station.transform);
            instance.transform.localPosition = new Vector3(0f, 0.75f, 0f);

            ModulePickup pickup = instance.GetComponent<ModulePickup>();
            if (pickup != null)
            {
                SerializedObject so = new SerializedObject(pickup);
                so.FindProperty("infiniteReusable").boolValue = true;
                so.FindProperty("reuseCooldown").floatValue = 0.45f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void RemoveLegacyCombatObjects(Scene gymScene)
        {
            GameObject[] roots = gymScene.GetRootGameObjects();
            for (int i = roots.Length - 1; i >= 0; i--)
            {
                GameObject go = roots[i];
                string n = go.name;
                bool isLegacyEnemyOrSpawner = n.StartsWith("Enemy_", StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("Pickup_", StringComparison.OrdinalIgnoreCase)
                    || n.IndexOf("WaveSpawner", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("SpawnPoint", StringComparison.OrdinalIgnoreCase) >= 0;

                if (isLegacyEnemyOrSpawner || go.GetComponent<ModulePickup>() != null || go.GetComponent<TrainingDummy>() != null)
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
        }

        private static void EnsureModulePickupModalExists()
        {
            if (UnityEngine.Object.FindFirstObjectByType<ModulePickupUiController>() != null)
            {
                return;
            }

            GameObject uiObj = new GameObject("UI_ModulePickupModal");
            UIDocument doc = uiObj.AddComponent<UIDocument>();
            doc.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/_Project/UI/HUD/PanelSettings_HUD.asset");
            doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/_Project/UI/Modals/ModulePickupModal.uxml");
            doc.sortingOrder = 50;
            uiObj.AddComponent<ModulePickupUiController>();
        }

        private static void OrientGateLabelsForIsoCamera(Transform gateTransform)
        {
            TextMesh[] labels = gateTransform.GetComponentsInChildren<TextMesh>(true);
            for (int i = 0; i < labels.Length; i++)
            {
                labels[i].transform.rotation = Quaternion.Euler(45f, 0f, 0f);
            }
        }

        private static void CreatePrimitive(Transform parent, string name, PrimitiveType type, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject obj = GameObject.CreatePrimitive(type);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPos;
            obj.transform.localScale = localScale;
            Collider col = obj.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            Renderer r = obj.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
        }

        private static TextMesh CreateWorldLabel(Transform parent, string name, Vector3 localPos, string text, Color color, int fontSize)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPos;
            obj.transform.rotation = Quaternion.Euler(45f, 0f, 0f);
            obj.transform.localScale = Vector3.one * 0.09f;

            TextMesh mesh = obj.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.fontSize = fontSize;
            mesh.fontStyle = FontStyle.Bold;
            mesh.alignment = TextAlignment.Center;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.color = color;
            return mesh;
        }

        private static void RemoveRootIfExists(Scene scene, string rootName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = roots.Length - 1; i >= 0; i--)
            {
                if (roots[i].name == rootName) UnityEngine.Object.DestroyImmediate(roots[i]);
            }
        }

        private static void EnsureSceneInBuildSettings(string scenePath)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path == scenePath)
                {
                    scenes[i].enabled = true;
                    EditorBuildSettings.scenes = scenes.ToArray();
                    return;
                }
            }

            scenes.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
#endif
