#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using ScrapCircuit.Arena;
using ScrapCircuit.Combat;
using ScrapCircuit.UI;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace ScrapCircuit.EditorTools
{
    public static class FactoryStageBuilder
    {
        private const string MainHubScenePath = "Assets/_Project/Scenes/MainHub.unity";
        private const string FactoryScenePath = "Assets/_Project/Scenes/Stage_Factory.unity";
        private const string StageAssetPath = "Assets/_Project/Data/Stages/Stage_Factory.asset";
        private const string MaterialsRoot = "Assets/_Project/Art/Materials/Circuit";
        private const string ArenaPrefabsRoot = "Assets/_Project/Prefabs/Arena";
        private const string ShellsRoot = "Assets/_Project/Prefabs/Arena/Shells";
        private const string ObstaclesRoot = "Assets/_Project/Prefabs/Arena/Obstacles";

        [MenuItem("Scrap Circuit/Build Factory Stage")]
        public static void BuildFactoryStage()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            EnsureFolder("Assets/_Project/Art/Materials/Circuit");
            EnsureFolder("Assets/_Project/Prefabs/Arena");
            EnsureFolder("Assets/_Project/Prefabs/Arena/Shells");
            EnsureFolder("Assets/_Project/Prefabs/Arena/Obstacles");
            EnsureFolder("Assets/_Project/Data/Stages");

            Material floorMat = FactoryStagePrefabFactory.EnsureMaterial($"{MaterialsRoot}/Mat_Circuit_Floor.mat", new Color(0.18f, 0.2f, 0.24f, 1f), Color.black, 0.2f);
            Material wallMat = FactoryStagePrefabFactory.EnsureMaterial($"{MaterialsRoot}/Mat_Circuit_Wall.mat", new Color(0.28f, 0.31f, 0.36f, 1f), Color.black, 0.25f);
            Material obstacleMat = FactoryStagePrefabFactory.EnsureMaterial($"{MaterialsRoot}/Mat_Circuit_Obstacle.mat", new Color(0.36f, 0.33f, 0.3f, 1f), Color.black, 0.3f);
            Material accentMat = FactoryStagePrefabFactory.EnsureMaterial($"{MaterialsRoot}/Mat_Circuit_Accent.mat", new Color(0.2f, 0.85f, 1f, 1f), new Color(0.1f, 0.4f, 0.5f, 1f), 0.5f);
            Material warnMat = FactoryStagePrefabFactory.EnsureMaterial($"{MaterialsRoot}/Mat_Circuit_Warn.mat", new Color(1f, 0.52f, 0.12f, 1f), new Color(0.45f, 0.2f, 0.04f, 1f), 0.4f);
            Material greenMat = FactoryStagePrefabFactory.EnsureMaterial($"{MaterialsRoot}/Mat_Circuit_Repair.mat", new Color(0.28f, 0.92f, 0.45f, 1f), new Color(0.12f, 0.42f, 0.18f, 1f), 0.5f);
            Material goldMat = FactoryStagePrefabFactory.EnsureMaterial($"{MaterialsRoot}/Mat_Circuit_Gold.mat", new Color(1f, 0.82f, 0.2f, 1f), new Color(0.55f, 0.4f, 0.06f, 1f), 0.7f);
            Material bossBodyMat = FactoryStagePrefabFactory.EnsureMaterial($"{MaterialsRoot}/Mat_Boss_Chassis.mat", new Color(0.24f, 0.2f, 0.22f, 1f), Color.black, 0.4f);

            GameObject pillar = FactoryStagePrefabFactory.BuildObstaclePrefab($"{ObstaclesRoot}/Obstacle_Pillar_1x1.prefab", "Obstacle_Pillar_1x1", new Vector3(1.6f, 2.4f, 1.6f), obstacleMat, wallMat);
            GameObject crates = FactoryStagePrefabFactory.BuildObstaclePrefab($"{ObstaclesRoot}/Obstacle_CrateStack_1x1.prefab", "Obstacle_CrateStack_1x1", new Vector3(1.7f, 1.35f, 1.7f), obstacleMat, warnMat);
            GameObject conveyor = FactoryStagePrefabFactory.BuildObstaclePrefab($"{ObstaclesRoot}/Obstacle_Conveyor_2x1.prefab", "Obstacle_Conveyor_2x1", new Vector3(3.6f, 0.95f, 1.6f), wallMat, accentMat);
            GameObject machinery = FactoryStagePrefabFactory.BuildObstaclePrefab($"{ObstaclesRoot}/Obstacle_Machinery_2x2.prefab", "Obstacle_Machinery_2x2", new Vector3(3.4f, 2.1f, 3.4f), obstacleMat, accentMat);

            RoomHazardPress pressPrefab = FactoryStagePrefabFactory.BuildHydraulicPressPrefab($"{ArenaPrefabsRoot}/Hazard_HydraulicPress.prefab", wallMat, warnMat);
            RoomRepairStation repairPrefab = FactoryStagePrefabFactory.BuildRepairStationPrefab($"{ArenaPrefabsRoot}/Station_WorkshopRepair.prefab", wallMat, greenMat);
            BossKeyPickup keyPrefab = FactoryStagePrefabFactory.BuildBossKeyPrefab($"{ArenaPrefabsRoot}/Pickup_BossKey.prefab", goldMat);
            ExtractionPad extractionPrefab = FactoryStagePrefabFactory.BuildExtractionPadPrefab($"{ArenaPrefabsRoot}/Pad_Extraction.prefab", accentMat);

            RoomShell squareShell = FactoryStagePrefabFactory.BuildRoomShellPrefab($"{ShellsRoot}/Shell_Factory_Square.prefab", "Shell_Factory_Square", new Vector2Int(11, 11), 2.15f, false, floorMat, wallMat, accentMat, wallMat);
            RoomShell wideShell = FactoryStagePrefabFactory.BuildRoomShellPrefab($"{ShellsRoot}/Shell_Factory_Wide.prefab", "Shell_Factory_Wide", new Vector2Int(13, 11), 2.15f, false, floorMat, wallMat, accentMat, wallMat);
            RoomShell longShell = FactoryStagePrefabFactory.BuildRoomShellPrefab($"{ShellsRoot}/Shell_Factory_Long.prefab", "Shell_Factory_Long", new Vector2Int(11, 13), 2.15f, false, floorMat, wallMat, accentMat, wallMat);
            RoomShell bossShell = FactoryStagePrefabFactory.BuildRoomShellPrefab($"{ShellsRoot}/Shell_Factory_Boss.prefab", "Shell_Factory_Boss", new Vector2Int(13, 13), 2.15f, true, floorMat, wallMat, accentMat, wallMat);

            BasicProjectile rivetProj = AssetDatabase.LoadAssetAtPath<BasicProjectile>("Assets/_Project/Prefabs/Combat/Projectile_Rivet.prefab");
            GameObject scrapOrb = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_ScrapOrb.prefab");
            GameObject bossPrefab = FactoryStagePrefabFactory.BuildBossPrefab("Assets/_Project/Prefabs/Enemies/Enemy_FactorySupervisor.prefab", bossBodyMat, accentMat, rivetProj, scrapOrb);

            StageDefinition stageDef = CreateOrUpdateStageDefinition(
                new[] { squareShell, wideShell, longShell },
                bossShell,
                new[]
                {
                    new StageObstacleEntry { prefab = pillar, footprint = new Vector2Int(1, 1), weight = 2.4f, maxPerRoom = 4 },
                    new StageObstacleEntry { prefab = crates, footprint = new Vector2Int(1, 1), weight = 2.0f, maxPerRoom = 4 },
                    new StageObstacleEntry { prefab = conveyor, footprint = new Vector2Int(2, 1), weight = 1.4f, maxPerRoom = 2 },
                    new StageObstacleEntry { prefab = machinery, footprint = new Vector2Int(2, 2), weight = 0.9f, maxPerRoom = 1 }
                },
                bossPrefab,
                pressPrefab,
                repairPrefab,
                keyPrefab,
                extractionPrefab);

            AssetDatabase.SaveAssets();

            BuildFactoryStageScene(stageDef);
            AddGatesToMainHub(wallMat, accentMat);
            EnsureSceneInBuildSettings(MainHubScenePath);
            EnsureSceneInBuildSettings(FactoryScenePath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[FactoryStageBuilder] Factory Stage, Boss, Prefabs, Stage_Factory.unity, and MainHub gates built successfully.");
        }

        private static StageDefinition CreateOrUpdateStageDefinition(
            RoomShell[] shells,
            RoomShell bossShell,
            StageObstacleEntry[] obstacles,
            GameObject bossPrefab,
            RoomHazardPress pressPrefab,
            RoomRepairStation repairPrefab,
            BossKeyPickup keyPrefab,
            ExtractionPad extractionPrefab)
        {
            StageDefinition def = AssetDatabase.LoadAssetAtPath<StageDefinition>(StageAssetPath);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<StageDefinition>();
                AssetDatabase.CreateAsset(def, StageAssetPath);
            }

            var enemies = new List<StageEnemyEntry>();
            TryAddEnemy(enemies, "Assets/_Project/Prefabs/Enemies/Enemy_ScrapOrb.prefab", 0.75f, 2.2f, 0);
            TryAddEnemy(enemies, "Assets/_Project/Prefabs/Enemies/Enemy_TorchWelder.prefab", 1.5f, 1.8f, 0);
            TryAddEnemy(enemies, "Assets/_Project/Prefabs/Enemies/Enemy_RivetGunner.prefab", 2.0f, 1.4f, 1);
            TryAddEnemy(enemies, "Assets/_Project/Prefabs/Enemies/Enemy_JetpackBomber.prefab", 2.5f, 1.0f, 2);

            var bonusPickups = new List<GameObject>();
            TryAddAsset(bonusPickups, "Assets/_Project/Prefabs/Modules/Pickup_TorchModule.prefab");
            TryAddAsset(bonusPickups, "Assets/_Project/Prefabs/Modules/Pickup_RivetCannonModule.prefab");
            TryAddAsset(bonusPickups, "Assets/_Project/Prefabs/Modules/Pickup_SpeedBootsModule.prefab");
            TryAddAsset(bonusPickups, "Assets/_Project/Prefabs/Modules/Pickup_JetpackModule.prefab");

            var so = new SerializedObject(def);
            so.FindProperty("stageId").stringValue = "stage_factory";
            so.FindProperty("displayName").stringValue = "Fase 1: A Fábrica";
            so.FindProperty("sceneName").stringValue = "Stage_Factory";
            so.FindProperty("hubSceneName").stringValue = "MainHub";
            so.FindProperty("requiredUnlockKeyId").stringValue = string.Empty;
            so.FindProperty("bossRewardKeyId").stringValue = "key_factory_boss";
            so.FindProperty("normalRoomCount").intValue = 5;
            so.FindProperty("minObstaclesPerRoom").intValue = 3;
            so.FindProperty("maxObstaclesPerRoom").intValue = 5;
            so.FindProperty("maxObstacleCoverage").floatValue = 0.1f;
            so.FindProperty("anchorClearanceRadius").intValue = 1;
            so.FindProperty("obstaclePadding").intValue = 1;

            SetObjectArray(so.FindProperty("roomShellPrefabs"), shells);
            so.FindProperty("bossRoomShellPrefab").objectReferenceValue = bossShell;
            SetObstacleArray(so.FindProperty("obstaclePool"), obstacles);
            SetEnemyArray(so.FindProperty("enemyPool"), enemies);
            so.FindProperty("bossEnemyPrefab").objectReferenceValue = bossPrefab;
            so.FindProperty("hydraulicPressPrefab").objectReferenceValue = pressPrefab;
            so.FindProperty("repairStationPrefab").objectReferenceValue = repairPrefab;
            so.FindProperty("bossKeyPickupPrefab").objectReferenceValue = keyPrefab;
            so.FindProperty("extractionPadPrefab").objectReferenceValue = extractionPrefab;
            SetObjectArray(so.FindProperty("bonusModulePickupPrefabs"), bonusPickups.ToArray());

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(def);
            return def;
        }

        private static void BuildFactoryStageScene(StageDefinition stageDef)
        {
            if (!File.Exists(MainHubScenePath))
            {
                Debug.LogError($"[FactoryStageBuilder] Missing base scene: {MainHubScenePath}");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(MainHubScenePath, OpenSceneMode.Single);

            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = roots.Length - 1; i >= 0; i--)
            {
                GameObject root = roots[i];
                string n = root.name;
                if (n == "Environment" || n.StartsWith("Floor_") || n.StartsWith("Wall_") || n.StartsWith("Landmark_") || n.StartsWith("Gate_Stage") || n == "CircuitRunManager" || n == "UI_CircuitRunHUD")
                {
                    Object.DestroyImmediate(root);
                }
            }

            NavMeshSurface[] straySurfaces = Object.FindObjectsByType<NavMeshSurface>(FindObjectsSortMode.None);
            for (int i = 0; i < straySurfaces.Length; i++)
            {
                Object.DestroyImmediate(straySurfaces[i]);
            }

            var managerObj = new GameObject("CircuitRunManager");
            ProceduralRoomBuilder builder = managerObj.AddComponent<ProceduralRoomBuilder>();
            CircuitRunController runController = managerObj.AddComponent<CircuitRunController>();
            runController.Configure(stageDef, builder);

            PanelSettings panelSettings = FindExistingPanelSettings();
            var hudObj = new GameObject("UI_CircuitRunHUD");
            UIDocument hudDoc = hudObj.AddComponent<UIDocument>();
            if (panelSettings != null)
            {
                hudDoc.panelSettings = panelSettings;
            }

            CircuitRunHudController hud = hudObj.AddComponent<CircuitRunHudController>();
            hud.SetRunController(runController);

            GameOverScreenController gameOver = Object.FindFirstObjectByType<GameOverScreenController>();
            if (gameOver != null)
            {
                var goSo = new SerializedObject(gameOver);
                goSo.FindProperty("restartTargetSceneName").stringValue = "MainHub";
                goSo.FindProperty("restartButtonLabelOverride").stringValue = "Voltar ao Hub";
                goSo.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorSceneManager.SaveScene(scene, FactoryScenePath);
        }

        private static void AddGatesToMainHub(Material frameMat, Material cableMat)
        {
            if (!File.Exists(MainHubScenePath))
            {
                return;
            }

            Scene hubScene = EditorSceneManager.OpenScene(MainHubScenePath, OpenSceneMode.Single);
            RemoveRootIfExists(hubScene, "Gate_Stage1_Factory");
            RemoveRootIfExists(hubScene, "Gate_Stage2_Foundry");

            float northZ = 10.5f;
            GameObject northWall = GameObject.Find("Wall_North");
            if (northWall != null)
            {
                northZ = northWall.transform.position.z - 1.4f;
            }

            FactoryStagePrefabFactory.CreateHubGateInScene(
                "Gate_Stage1_Factory",
                new Vector3(-4.5f, 0f, northZ),
                "stage_factory",
                "FASE 1: A FÁBRICA",
                "Stage_Factory",
                string.Empty,
                startsUnlocked: true,
                playable: true,
                frameMat,
                cableMat);

            FactoryStagePrefabFactory.CreateHubGateInScene(
                "Gate_Stage2_Foundry",
                new Vector3(4.5f, 0f, northZ),
                "stage_foundry",
                "FASE 2: A FUNDIÇÃO",
                string.Empty,
                "key_factory_boss",
                startsUnlocked: false,
                playable: false,
                frameMat,
                cableMat);

            EditorSceneManager.MarkSceneDirty(hubScene);
            EditorSceneManager.SaveScene(hubScene, MainHubScenePath);
        }

        private static void RemoveRootIfExists(Scene scene, string rootName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = roots.Length - 1; i >= 0; i--)
            {
                if (roots[i].name == rootName)
                {
                    Object.DestroyImmediate(roots[i]);
                }
            }
        }

        private static PanelSettings FindExistingPanelSettings()
        {
            UIDocument existing = Object.FindFirstObjectByType<UIDocument>();
            if (existing != null && existing.panelSettings != null)
            {
                return existing.panelSettings;
            }

            string[] guids = AssetDatabase.FindAssets("t:PanelSettings");
            if (guids.Length > 0)
            {
                return AssetDatabase.LoadAssetAtPath<PanelSettings>(AssetDatabase.GUIDToAssetPath(guids[0]));
            }

            return null;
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

        private static void EnsureFolder(string assetFolderPath)
        {
            string[] parts = assetFolderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }

        private static void TryAddEnemy(List<StageEnemyEntry> list, string assetPath, float cost, float weight, int minRoom)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab != null)
            {
                list.Add(new StageEnemyEntry { enemyPrefab = prefab, threatCost = cost, weight = weight, minRoomIndex = minRoom });
            }
        }

        private static void TryAddAsset(List<GameObject> list, string assetPath)
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (asset != null)
            {
                list.Add(asset);
            }
        }

        private static void SetObjectArray<T>(SerializedProperty prop, T[] values) where T : Object
        {
            prop.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }

        private static void SetObstacleArray(SerializedProperty prop, StageObstacleEntry[] values)
        {
            prop.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                SerializedProperty el = prop.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("prefab").objectReferenceValue = values[i].prefab;
                el.FindPropertyRelative("footprint").vector2IntValue = values[i].footprint;
                el.FindPropertyRelative("weight").floatValue = values[i].weight;
                el.FindPropertyRelative("maxPerRoom").intValue = values[i].maxPerRoom;
            }
        }

        private static void SetEnemyArray(SerializedProperty prop, List<StageEnemyEntry> values)
        {
            prop.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++)
            {
                SerializedProperty el = prop.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("enemyPrefab").objectReferenceValue = values[i].enemyPrefab;
                el.FindPropertyRelative("threatCost").floatValue = values[i].threatCost;
                el.FindPropertyRelative("weight").floatValue = values[i].weight;
                el.FindPropertyRelative("minRoomIndex").intValue = values[i].minRoomIndex;
            }
        }
    }
}
#endif
