#if UNITY_EDITOR
using System.Collections.Generic;
using ScrapCircuit.Arena;
using ScrapCircuit.Combat;
using ScrapCircuit.Core;
using ScrapCircuit.Enemies;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace ScrapCircuit.EditorTools
{
    internal static class FactoryStagePrefabFactory
    {
        public static Material EnsureMaterial(string assetPath, Color baseColor, Color emissionColor, float smoothness = 0.35f)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.SetColor("_EmissionColor", emissionColor);
                if (emissionColor.maxColorComponent > 0.001f)
                {
                    mat.EnableKeyword("_EMISSION");
                }
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static GameObject BuildObstaclePrefab(string assetPath, string name, Vector3 size, Material bodyMat, Material accentMat)
        {
            var root = new GameObject(name);
            GameObject body = CreatePrimitiveChild(root.transform, "Body", PrimitiveType.Cube, new Vector3(0f, size.y * 0.5f, 0f), size, bodyMat, true);
            CreatePrimitiveChild(body.transform, "TopTrim", PrimitiveType.Cube, new Vector3(0f, 0.51f, 0f), new Vector3(0.92f, 0.08f, 0.92f), accentMat, false);
            return SaveAndDestroyPrefab(root, assetPath);
        }

        public static RoomHazardPress BuildHydraulicPressPrefab(string assetPath, Material frameMat, Material warnMat)
        {
            var root = new GameObject("Hazard_HydraulicPress");
            GameObject pad = CreatePrimitiveChild(root.transform, "WarningPad", PrimitiveType.Cylinder, new Vector3(0f, 0.03f, 0f), new Vector3(2.8f, 0.04f, 2.8f), warnMat, false);
            GameObject head = CreatePrimitiveChild(root.transform, "PressHead", PrimitiveType.Cube, new Vector3(0f, 3.2f, 0f), new Vector3(2.1f, 0.9f, 2.1f), frameMat, false);
            CreatePrimitiveChild(head.transform, "PistonRod", PrimitiveType.Cylinder, new Vector3(0f, 1.8f, 0f), new Vector3(0.32f, 1.6f, 0.32f), frameMat, false);

            RoomHazardPress press = root.AddComponent<RoomHazardPress>();
            press.ConfigureReferences(head.transform, pad.GetComponent<Renderer>());

            GameObject saved = SaveAndDestroyPrefab(root, assetPath);
            return saved.GetComponent<RoomHazardPress>();
        }

        public static RoomRepairStation BuildRepairStationPrefab(string assetPath, Material frameMat, Material greenMat)
        {
            var root = new GameObject("Station_WorkshopRepair");
            SphereCollider trigger = root.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 1.45f;

            GameObject pad = CreatePrimitiveChild(root.transform, "Pad", PrimitiveType.Cylinder, new Vector3(0f, 0.06f, 0f), new Vector3(2.4f, 0.08f, 2.4f), greenMat, false);
            CreatePrimitiveChild(root.transform, "Console", PrimitiveType.Cube, new Vector3(0f, 0.55f, 0.95f), new Vector3(0.9f, 1.1f, 0.45f), frameMat, false);
            TextMesh label = CreateWorldLabel(root.transform, "Label", new Vector3(0f, 1.65f, 0.95f), "REPARO +35 HP", new Color(0.3f, 0.95f, 0.45f, 1f), 42);

            RoomRepairStation station = root.AddComponent<RoomRepairStation>();
            station.ConfigureReferences(pad.GetComponent<Renderer>(), label);

            GameObject saved = SaveAndDestroyPrefab(root, assetPath);
            return saved.GetComponent<RoomRepairStation>();
        }

        public static BossKeyPickup BuildBossKeyPrefab(string assetPath, Material goldMat)
        {
            var root = new GameObject("Pickup_BossKey");
            SphereCollider trigger = root.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 1.4f;

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            visual.localPosition = new Vector3(0f, 0.7f, 0f);
            CreatePrimitiveChild(visual, "KeyCard", PrimitiveType.Cube, Vector3.zero, new Vector3(0.75f, 1.0f, 0.16f), goldMat, false);
            CreatePrimitiveChild(visual, "KeyRing", PrimitiveType.Cylinder, new Vector3(0f, 0.55f, 0f), new Vector3(0.45f, 0.08f, 0.45f), goldMat, false);
            CreateWorldLabel(root.transform, "Label", new Vector3(0f, 1.85f, 0f), "CHAVE DO SETOR 2", new Color(1f, 0.85f, 0.25f, 1f), 44);

            BossKeyPickup pickup = root.AddComponent<BossKeyPickup>();
            pickup.ConfigureVisualRoot(visual);

            GameObject saved = SaveAndDestroyPrefab(root, assetPath);
            return saved.GetComponent<BossKeyPickup>();
        }

        public static ExtractionPad BuildExtractionPadPrefab(string assetPath, Material cyanMat)
        {
            var root = new GameObject("Pad_Extraction");
            SphereCollider trigger = root.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 1.75f;

            GameObject pad = CreatePrimitiveChild(root.transform, "PadRing", PrimitiveType.Cylinder, new Vector3(0f, 0.06f, 0f), new Vector3(3.2f, 0.1f, 3.2f), cyanMat, false);
            TextMesh label = CreateWorldLabel(root.transform, "Label", new Vector3(0f, 1.9f, 0f), "EXTRATOR\nVOLTAR AO HUB", new Color(0.2f, 0.9f, 1f, 1f), 46);

            ExtractionPad extraction = root.AddComponent<ExtractionPad>();
            extraction.ConfigureReferences(pad.GetComponent<Renderer>(), label);

            GameObject saved = SaveAndDestroyPrefab(root, assetPath);
            return saved.GetComponent<ExtractionPad>();
        }

        public static ScrapPickup BuildScrapPickupPrefab(string assetPath, Material scrapMat, Material accentMat)
        {
            var root = new GameObject("Pickup_Scrap");
            SphereCollider trigger = root.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 1.35f;

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            visual.localPosition = new Vector3(0f, 0.55f, 0f);
            CreatePrimitiveChild(visual, "GearCore", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.85f, 0.14f, 0.85f), scrapMat, false);
            CreatePrimitiveChild(visual, "ScrapPlateA", PrimitiveType.Cube, new Vector3(0.28f, 0.18f, 0.12f), new Vector3(0.45f, 0.16f, 0.32f), accentMat, false);
            CreatePrimitiveChild(visual, "ScrapPlateB", PrimitiveType.Cube, new Vector3(-0.24f, 0.22f, -0.15f), new Vector3(0.38f, 0.18f, 0.38f), scrapMat, false);
            TextMesh label = CreateWorldLabel(root.transform, "Label", new Vector3(0f, 1.65f, 0f), "+15 SUCATA", new Color(1f, 0.78f, 0.24f, 1f), 42);

            ScrapPickup pickup = root.AddComponent<ScrapPickup>();
            pickup.ConfigureReferences(visual, label);

            GameObject saved = SaveAndDestroyPrefab(root, assetPath);
            return saved.GetComponent<ScrapPickup>();
        }

        public static RoomShell BuildHandcraftedRoomPrefab(
            HandcraftedRoomSpec spec,
            Material floorMat,
            Material wallMat,
            Material accentMat,
            Material doorMat)
        {
            var root = new GameObject(spec.Name);
            float widthMeters = spec.ArenaSize.x;
            float depthMeters = spec.ArenaSize.y;

            CreatePrimitiveChild(root.transform, "Floor", PrimitiveType.Cube, new Vector3(0f, -0.25f, 0f), new Vector3(widthMeters, 0.5f, depthMeters), floorMat, true);

            float backWallHeight = 2.2f;
            float frontWallHeight = 0.9f;
            float wallThick = 0.8f;
            CreatePrimitiveChild(root.transform, "Wall_North", PrimitiveType.Cube, new Vector3(0f, backWallHeight * 0.5f, depthMeters * 0.5f + wallThick * 0.5f), new Vector3(widthMeters + wallThick * 2f, backWallHeight, wallThick), wallMat, true);
            CreatePrimitiveChild(root.transform, "Wall_South", PrimitiveType.Cube, new Vector3(0f, frontWallHeight * 0.5f, -depthMeters * 0.5f - wallThick * 0.5f), new Vector3(widthMeters + wallThick * 2f, frontWallHeight, wallThick), wallMat, true);
            CreatePrimitiveChild(root.transform, "Wall_East", PrimitiveType.Cube, new Vector3(widthMeters * 0.5f + wallThick * 0.5f, backWallHeight * 0.5f, 0f), new Vector3(wallThick, backWallHeight, depthMeters), wallMat, true);
            CreatePrimitiveChild(root.transform, "Wall_West", PrimitiveType.Cube, new Vector3(-widthMeters * 0.5f - wallThick * 0.5f, frontWallHeight * 0.5f, 0f), new Vector3(wallThick, frontWallHeight, depthMeters), wallMat, true);

            var roomAccents = new List<Renderer>
            {
                CreatePrimitiveChild(root.transform, "Trim_West", PrimitiveType.Cube, new Vector3(-widthMeters * 0.5f + 0.1f, 0.12f, 0f), new Vector3(0.22f, 0.14f, depthMeters - 1f), accentMat, false).GetComponent<Renderer>(),
                CreatePrimitiveChild(root.transform, "Trim_East", PrimitiveType.Cube, new Vector3(widthMeters * 0.5f - 0.1f, 0.12f, 0f), new Vector3(0.22f, 0.14f, depthMeters - 1f), accentMat, false).GetComponent<Renderer>()
            };

            var panelAccents = new List<Renderer>();
            var bossSockets = new List<Renderer>();

            RoomShell shell = root.AddComponent<RoomShell>();

            GameObject panelStrip = CreatePrimitiveChild(root.transform, "RoutingPanelFloor", PrimitiveType.Cylinder, new Vector3(spec.RewardPosition.x, 0.03f, spec.RewardPosition.z), new Vector3(2.2f, 0.05f, 2.2f), accentMat, false);
            panelAccents.Add(panelStrip.GetComponent<Renderer>());

            PlaceStaticCover(root.transform, spec.StaticCover);

            Transform markersRoot = CreateMarker(root.transform, "Markers", Vector3.zero);
            Transform entryPoint = CreateMarker(markersRoot, "EntryPoint", spec.EntryPosition);
            Transform rewardPoint = CreateMarker(markersRoot, "RewardPoint", spec.RewardPosition);
            Transform extractionPoint = CreateMarker(markersRoot, "ExtractionPoint", spec.EntryPosition);
            Transform bossSpawnPoint = CreateMarker(markersRoot, "BossSpawnPoint", spec.BossSpawnPosition);
            Transform repairStationPoint = CreateMarker(markersRoot, "RepairStationPoint", spec.RepairStationPosition);

            Transform[] enemySpawns = CreateMarkerGroup(markersRoot, "EnemySpawns", "Spawn", spec.EnemySpawnPositions);
            Transform[] hazardSlots = CreateMarkerGroup(markersRoot, "HazardSlots", "Hazard", spec.HazardSlotPositions);
            shell.ConfigureAnchors(entryPoint, rewardPoint, extractionPoint, bossSpawnPoint, repairStationPoint, enemySpawns, hazardSlots);

            CircuitExitDoor doorA = null;
            CircuitExitDoor doorB = null;
            if (!spec.IsBossRoom)
            {
                doorA = CreateExitDoor(root.transform, "ExitDoor_A", spec.ExitAPosition, doorMat, accentMat);
                doorB = CreateExitDoor(root.transform, "ExitDoor_B", spec.ExitBPosition, doorMat, accentMat);
            }
            else
            {
                for (int i = 0; i < 4; i++)
                {
                    float x = (i - 1.5f) * 2.2f;
                    GameObject sock = CreatePrimitiveChild(root.transform, $"BossSocket_{i + 1}", PrimitiveType.Cylinder, new Vector3(x, 1.5f, depthMeters * 0.5f - 0.1f), new Vector3(0.75f, 0.2f, 0.75f), accentMat, false);
                    sock.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    bossSockets.Add(sock.GetComponent<Renderer>());
                }
            }

            var dynamicRoot = new GameObject("DynamicContent").transform;
            dynamicRoot.SetParent(root.transform, false);

            NavMeshSurface surface = root.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;

            shell.ConfigureReferences(surface, dynamicRoot, doorA, doorB, roomAccents.ToArray(), panelAccents.ToArray(), bossSockets.ToArray());

            GameObject saved = SaveAndDestroyPrefab(root, spec.AssetPath);
            return saved.GetComponent<RoomShell>();
        }

        private static void PlaceStaticCover(Transform parent, StaticPropPlacement[] cover)
        {
            if (cover == null || cover.Length == 0)
            {
                return;
            }

            var coverRoot = new GameObject("StaticCover").transform;
            coverRoot.SetParent(parent, false);

            for (int i = 0; i < cover.Length; i++)
            {
                StaticPropPlacement item = cover[i];
                if (item.Prefab == null)
                {
                    continue;
                }

                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(item.Prefab, coverRoot);
                instance.name = $"{item.Prefab.name}_{i + 1:00}";
                instance.transform.localPosition = item.LocalPosition;
                instance.transform.localRotation = Quaternion.Euler(0f, item.YawDegrees, 0f);
            }
        }

        private static Transform CreateMarker(Transform parent, string name, Vector3 localPosition)
        {
            var marker = new GameObject(name).transform;
            marker.SetParent(parent, false);
            marker.localPosition = localPosition;
            return marker;
        }

        private static Transform[] CreateMarkerGroup(Transform parent, string groupName, string prefix, Vector3[] positions)
        {
            Transform group = CreateMarker(parent, groupName, Vector3.zero);
            if (positions == null || positions.Length == 0)
            {
                return System.Array.Empty<Transform>();
            }

            var markers = new Transform[positions.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                markers[i] = CreateMarker(group, $"{prefix}_{i + 1:00}", positions[i]);
            }

            return markers;
        }

        public static GameObject BuildBossPrefab(
            string assetPath,
            Material bodyMat,
            Material accentMat,
            BasicProjectile rivetProjectile,
            GameObject scrapOrbPrefab)
        {
            var root = new GameObject("Enemy_FactorySupervisor");
            CapsuleCollider col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 1.25f, 0f);
            col.radius = 0.9f;
            col.height = 2.5f;

            NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.9f;
            agent.height = 2.4f;
            agent.speed = 4.2f;

            HealthComponent health = root.AddComponent<HealthComponent>();
            SetSerializedFloat(health, "baseMaxHealth", 420f);

            var visualRoot = new GameObject("VisualRoot").transform;
            visualRoot.SetParent(root.transform, false);
            CreatePrimitiveChild(visualRoot, "Torso", PrimitiveType.Cube, new Vector3(0f, 1.25f, 0f), new Vector3(1.7f, 1.8f, 1.4f), bodyMat, false);
            CreatePrimitiveChild(visualRoot, "Shoulder_L", PrimitiveType.Cube, new Vector3(-1.15f, 1.75f, 0f), new Vector3(0.65f, 0.75f, 0.9f), bodyMat, false);
            CreatePrimitiveChild(visualRoot, "Shoulder_R", PrimitiveType.Cube, new Vector3(1.15f, 1.75f, 0f), new Vector3(0.65f, 0.75f, 0.9f), bodyMat, false);
            Renderer visor = CreatePrimitiveChild(visualRoot, "VisorCore", PrimitiveType.Cube, new Vector3(0f, 1.65f, 0.74f), new Vector3(1.1f, 0.32f, 0.16f), accentMat, false).GetComponent<Renderer>();
            Renderer core = CreatePrimitiveChild(visualRoot, "ChestCore", PrimitiveType.Cylinder, new Vector3(0f, 1.05f, 0.74f), new Vector3(0.5f, 0.1f, 0.5f), accentMat, false).GetComponent<Renderer>();
            core.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var muzzle = new GameObject("MuzzlePoint").transform;
            muzzle.SetParent(root.transform, false);
            muzzle.localPosition = new Vector3(0f, 1.2f, 1.15f);

            HitFlashFeedback flash = root.AddComponent<HitFlashFeedback>();
            SetSerializedObject(flash, "visualRoot", visualRoot);
            root.AddComponent<DeathSmokeOnDeath>();

            BuildBossWorldHealthBar(root.transform, health);

            FactorySupervisorBossController controller = root.AddComponent<FactorySupervisorBossController>();
            controller.ConfigurePrefabs(rivetProjectile, scrapOrbPrefab, muzzle, new[] { visor, core });

            return SaveAndDestroyPrefab(root, assetPath);
        }

        public static HubStageGate CreateHubGateInScene(
            string objectName,
            Vector3 position,
            string stageId,
            string displayName,
            string targetScene,
            string requiredKeyId,
            bool startsUnlocked,
            bool playable,
            Material frameMat,
            Material cableMat)
        {
            var root = new GameObject(objectName);
            root.transform.position = position;

            BoxCollider trigger = root.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 1.1f, -0.6f);
            trigger.size = new Vector3(3.6f, 2.2f, 2.6f);

            CreatePrimitiveChild(root.transform, "Pillar_L", PrimitiveType.Cube, new Vector3(-2.0f, 1.7f, 0f), new Vector3(0.6f, 3.4f, 0.8f), frameMat, true);
            CreatePrimitiveChild(root.transform, "Pillar_R", PrimitiveType.Cube, new Vector3(2.0f, 1.7f, 0f), new Vector3(0.6f, 3.4f, 0.8f), frameMat, true);
            CreatePrimitiveChild(root.transform, "Header", PrimitiveType.Cube, new Vector3(0f, 3.4f, 0f), new Vector3(4.6f, 0.6f, 0.9f), frameMat, true);

            GameObject barrier = CreatePrimitiveChild(root.transform, "LockedBarrier", PrimitiveType.Cube, new Vector3(0f, 1.5f, 0f), new Vector3(3.4f, 3.0f, 0.25f), frameMat, true);
            Renderer pad = CreatePrimitiveChild(root.transform, "GatePad", PrimitiveType.Cube, new Vector3(0f, 0.04f, -0.9f), new Vector3(3.2f, 0.08f, 2.0f), cableMat, false).GetComponent<Renderer>();
            Renderer cable = CreatePrimitiveChild(root.transform, "FloorCable", PrimitiveType.Cube, new Vector3(0f, 0.03f, -2.9f), new Vector3(0.35f, 0.06f, 2.4f), cableMat, false).GetComponent<Renderer>();

            TextMesh title = CreateWorldLabel(root.transform, "TitleLabel", new Vector3(0f, 4.25f, -0.2f), displayName, Color.white, 52);
            TextMesh status = CreateWorldLabel(root.transform, "StatusLabel", new Vector3(0f, 3.65f, -0.2f), startsUnlocked ? "PISE PARA ENTRAR" : "TRANCADA", Color.yellow, 40);

            HubStageGate gate = root.AddComponent<HubStageGate>();
            gate.ConfigureGate(stageId, displayName, targetScene, requiredKeyId, startsUnlocked, playable);
            gate.ConfigureReferences(barrier, new[] { pad, cable }, title, status);
            return gate;
        }

        private static CircuitExitDoor CreateExitDoor(Transform parent, string name, Vector3 localPos, Material frameMat, Material accentMat)
        {
            var doorRoot = new GameObject(name);
            doorRoot.transform.SetParent(parent, false);
            doorRoot.transform.localPosition = localPos;

            BoxCollider trigger = doorRoot.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 1.0f, 0f);
            trigger.size = new Vector3(2.8f, 2.0f, 2.2f);

            CreatePrimitiveChild(doorRoot.transform, "Frame_L", PrimitiveType.Cube, new Vector3(-1.55f, 1.4f, 0.6f), new Vector3(0.4f, 2.8f, 0.6f), frameMat, false);
            CreatePrimitiveChild(doorRoot.transform, "Frame_R", PrimitiveType.Cube, new Vector3(1.55f, 1.4f, 0.6f), new Vector3(0.4f, 2.8f, 0.6f), frameMat, false);
            CreatePrimitiveChild(doorRoot.transform, "Frame_Top", PrimitiveType.Cube, new Vector3(0f, 2.8f, 0.6f), new Vector3(3.5f, 0.45f, 0.6f), frameMat, false);

            GameObject barrier = CreatePrimitiveChild(doorRoot.transform, "LockedBarrier", PrimitiveType.Cube, new Vector3(0f, 1.3f, 0.6f), new Vector3(2.7f, 2.5f, 0.25f), frameMat, true);
            Renderer pad = CreatePrimitiveChild(doorRoot.transform, "DoorPad", PrimitiveType.Cube, new Vector3(0f, 0.04f, -0.15f), new Vector3(2.6f, 0.08f, 1.8f), accentMat, false).GetComponent<Renderer>();

            var emblemObj = new GameObject("DoorEmblem");
            emblemObj.transform.SetParent(doorRoot.transform, false);
            emblemObj.transform.localPosition = new Vector3(0f, 1.45f, 0.42f);
            emblemObj.transform.localRotation = Quaternion.identity;
            emblemObj.transform.localScale = Vector3.one * 1.35f;
            SpriteRenderer emblem = emblemObj.AddComponent<SpriteRenderer>();
            emblem.sortingOrder = 5;

            CircuitExitDoor door = doorRoot.AddComponent<CircuitExitDoor>();
            door.ConfigureReferences(trigger, barrier, new[] { pad }, null, emblem);
            return door;
        }

        private static void BuildBossWorldHealthBar(Transform bossRoot, HealthComponent health)
        {
            var barRoot = new GameObject("WorldHealthBar");
            barRoot.transform.SetParent(bossRoot, false);
            barRoot.transform.localPosition = new Vector3(0f, 3.1f, 0f);

            Material bgMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Greybox/Mat_UI_HealthBarBg.mat");
            Material fillMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Greybox/Mat_UI_HealthBarFill.mat");

            CreatePrimitiveChild(barRoot.transform, "Bg", PrimitiveType.Quad, Vector3.zero, new Vector3(2.4f, 0.24f, 1f), bgMat, false);
            GameObject fill = CreatePrimitiveChild(barRoot.transform, "Fill", PrimitiveType.Quad, new Vector3(0f, 0f, -0.01f), new Vector3(2.3f, 0.18f, 1f), fillMat, false);

            WorldHealthBar bar = barRoot.AddComponent<WorldHealthBar>();
            SetSerializedObject(bar, "health", health);
            SetSerializedObject(bar, "fillTransform", fill.transform);
            SetSerializedObject(bar, "fillRenderer", fill.GetComponent<MeshRenderer>());
            SetSerializedFloat(bar, "barWidth", 2.3f);
        }

        private static GameObject CreatePrimitiveChild(
            Transform parent,
            string name,
            PrimitiveType primitive,
            Vector3 localPos,
            Vector3 localScale,
            Material material,
            bool keepCollider)
        {
            GameObject obj = GameObject.CreatePrimitive(primitive);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPos;
            obj.transform.localScale = localScale;

            if (!keepCollider)
            {
                Collider col = obj.GetComponent<Collider>();
                if (col != null)
                {
                    Object.DestroyImmediate(col);
                }
            }

            if (material != null)
            {
                Renderer r = obj.GetComponent<Renderer>();
                if (r != null)
                {
                    r.sharedMaterial = material;
                }
            }

            return obj;
        }

        private static TextMesh CreateWorldLabel(Transform parent, string name, Vector3 localPos, string text, Color color, int fontSize)
        {
            var labelObj = new GameObject(name);
            labelObj.transform.SetParent(parent, false);
            labelObj.transform.localPosition = localPos;
            labelObj.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
            labelObj.transform.localScale = Vector3.one * 0.1f;

            TextMesh mesh = labelObj.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.color = color;
            mesh.fontSize = fontSize;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.fontStyle = FontStyle.Bold;
            return mesh;
        }

        private static GameObject SaveAndDestroyPrefab(GameObject instance, string assetPath)
        {
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(instance, assetPath);
            Object.DestroyImmediate(instance);
            return saved;
        }

        private static void SetSerializedFloat(Object target, string propertyName, float value)
        {
            var so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop != null)
            {
                prop.floatValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void SetSerializedObject(Object target, string propertyName, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop != null)
            {
                prop.objectReferenceValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
#endif
