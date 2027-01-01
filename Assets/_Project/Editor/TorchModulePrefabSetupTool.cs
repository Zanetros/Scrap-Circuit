using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ScrapCircuit.Editor
{
    [InitializeOnLoad]
    public static class TorchModulePrefabSetupTool
    {
        public const string TorchModelPath = "Assets/_Project/Art/Models/Modules/Torch/Model_TorchModule.fbx";
        public const string TorchMaterialPath = "Assets/_Project/Art/Materials/Modules/Torch/Mat_TorchModule.mat";
        public const string WeaponPrefabPath = "Assets/_Project/Prefabs/Modules/Weapon_TorchModule.prefab";
        public const string PickupPrefabPath = "Assets/_Project/Prefabs/Modules/Pickup_TorchModule.prefab";
        public const string EnemyPrefabPath = "Assets/_Project/Prefabs/Enemies/Enemy_TorchWelder.prefab";

        private const string VisualRootName = "TorchModelVisual";
        private const string PrefKey = "ScrapCircuit.TorchPrefabsAppliedRev";
        private const int CurrentRev = 2;

        private const float PlayerTorchLength = 0.78f;
        private const float PickupTorchLocalLength = 1.15f;
        private const float EnemyTorchLength = 0.84f;

        private readonly struct ModelMetrics
        {
            public readonly Quaternion AlignToPlusZ;
            public readonly float RawLength;
            public readonly Vector3 RotatedMin;
            public readonly Vector3 RotatedCenter;
            public readonly Vector2 CollarCenterXY;
            public readonly Vector2 NozzleCenterXY;
            public readonly int LengthAxis;
            public readonly float NozzleSign;

            public ModelMetrics(
                Quaternion alignToPlusZ,
                float rawLength,
                Vector3 rotatedMin,
                Vector3 rotatedCenter,
                Vector2 collarCenterXY,
                Vector2 nozzleCenterXY,
                int lengthAxis,
                float nozzleSign)
            {
                AlignToPlusZ = alignToPlusZ;
                RawLength = rawLength;
                RotatedMin = rotatedMin;
                RotatedCenter = rotatedCenter;
                CollarCenterXY = collarCenterXY;
                NozzleCenterXY = nozzleCenterXY;
                LengthAxis = lengthAxis;
                NozzleSign = nozzleSign;
            }
        }

        static TorchModulePrefabSetupTool()
        {
            if (Application.isBatchMode)
            {
                return;
            }

            EditorApplication.delayCall += ApplyOnceIfPending;
        }

        private static void ApplyOnceIfPending()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (EditorPrefs.GetInt(PrefKey, 0) >= CurrentRev)
            {
                return;
            }

            if (File.Exists(TorchModelPath))
            {
                ApplyTorchModelToAllPrefabs();
            }
        }

        [MenuItem("Tools/Scrap Circuit/Apply 3D Torch Model To Prefabs")]
        public static void ApplyTorchModelToAllPrefabs()
        {
            ModuleMaterialSetupTool.SetupTorchModuleMaterial();

            GameObject modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TorchModelPath);
            Material torchMaterial = AssetDatabase.LoadAssetAtPath<Material>(TorchMaterialPath);
            if (modelPrefab == null)
            {
                Debug.LogError($"[TorchModulePrefabSetup] Model not found at {TorchModelPath}");
                return;
            }

            if (!TryAnalyzeTorchModel(modelPrefab, out ModelMetrics metrics))
            {
                Debug.LogError($"[TorchModulePrefabSetup] Failed to read mesh bounds from {TorchModelPath}");
                return;
            }

            int updated = 0;
            if (UpdateWeaponPrefab(modelPrefab, torchMaterial, metrics)) updated++;
            if (UpdatePickupPrefab(modelPrefab, torchMaterial, metrics)) updated++;
            if (UpdateEnemyPrefab(modelPrefab, torchMaterial, metrics)) updated++;

            EditorPrefs.SetInt(PrefKey, CurrentRev);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log(
                $"[TorchModulePrefabSetup] Applied 3D Torch model to {updated}/3 prefabs " +
                $"(rawLen={metrics.RawLength:F3}, axis={metrics.LengthAxis}, nozzleSign={metrics.NozzleSign:+0;-0}).");
        }

        private static bool UpdateWeaponPrefab(GameObject modelPrefab, Material torchMaterial, ModelMetrics metrics)
        {
            if (!File.Exists(WeaponPrefabPath)) return false;

            GameObject root = PrefabUtility.LoadPrefabContents(WeaponPrefabPath);
            try
            {
                DisableNamedChild(root.transform, "NozzleBody");
                DisableNamedChild(root.transform, "NozzleTip");

                Transform visualHolder = ReplaceVisualChild(root.transform, modelPrefab, torchMaterial, metrics, PlayerTorchLength, centerPivot: false);
                if (visualHolder == null) return false;

                Transform vfx = root.transform.Find("TorchFlameVFX");
                if (vfx != null)
                {
                    float uniformScale = PlayerTorchLength / Mathf.Max(0.0001f, metrics.RawLength);
                    Vector2 nozzleOffset = (metrics.NozzleCenterXY - metrics.CollarCenterXY) * uniformScale;
                    vfx.localPosition = new Vector3(nozzleOffset.x, nozzleOffset.y, PlayerTorchLength - 0.01f);
                    vfx.localRotation = Quaternion.identity;
                }

                PrefabUtility.SaveAsPrefabAsset(root, WeaponPrefabPath);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static bool UpdatePickupPrefab(GameObject modelPrefab, Material torchMaterial, ModelMetrics metrics)
        {
            if (!File.Exists(PickupPrefabPath)) return false;

            GameObject root = PrefabUtility.LoadPrefabContents(PickupPrefabPath);
            try
            {
                Transform pickupVisual = root.transform.Find("PickupVisual");
                if (pickupVisual == null) pickupVisual = root.transform;

                DisableNamedChild(pickupVisual, "Body");
                DisableNamedChild(pickupVisual, "TipGlow");

                Transform visualHolder = ReplaceVisualChild(pickupVisual, modelPrefab, torchMaterial, metrics, PickupTorchLocalLength, centerPivot: true);
                if (visualHolder == null) return false;

                PrefabUtility.SaveAsPrefabAsset(root, PickupPrefabPath);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static bool UpdateEnemyPrefab(GameObject modelPrefab, Material torchMaterial, ModelMetrics metrics)
        {
            if (!File.Exists(EnemyPrefabPath)) return false;

            GameObject root = PrefabUtility.LoadPrefabContents(EnemyPrefabPath);
            try
            {
                Transform torchArm = FindChildRecursive(root.transform, "TorchArm");
                if (torchArm == null)
                {
                    Debug.LogWarning($"[TorchModulePrefabSetup] TorchArm not found in {EnemyPrefabPath}");
                    return false;
                }

                MeshRenderer armRenderer = torchArm.GetComponent<MeshRenderer>();
                if (armRenderer != null)
                {
                    armRenderer.enabled = false;
                }

                torchArm.localScale = Vector3.one;
                torchArm.localRotation = Quaternion.identity;
                torchArm.localPosition = new Vector3(0.45f, 0.95f, 0.14f);

                Transform visualHolder = ReplaceVisualChild(torchArm, modelPrefab, torchMaterial, metrics, EnemyTorchLength, centerPivot: false);
                if (visualHolder == null) return false;

                Transform vfx = FindChildRecursive(root.transform, "TorchFlameVFX");
                if (vfx != null)
                {
                    vfx.localPosition = new Vector3(0.45f, 0.95f, 0.14f + EnemyTorchLength - 0.01f);
                    vfx.localRotation = Quaternion.identity;
                }

                PrefabUtility.SaveAsPrefabAsset(root, EnemyPrefabPath);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static Transform ReplaceVisualChild(
            Transform parent,
            GameObject modelPrefab,
            Material torchMaterial,
            ModelMetrics metrics,
            float targetLength,
            bool centerPivot)
        {
            Transform existing = parent.Find(VisualRootName);
            if (existing != null)
            {
                Object.DestroyImmediate(existing.gameObject);
            }

            GameObject holder = new GameObject(VisualRootName);
            Transform holderTf = holder.transform;
            holderTf.SetParent(parent, false);
            holderTf.localPosition = Vector3.zero;
            holderTf.localRotation = Quaternion.identity;
            holderTf.localScale = Vector3.one;

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab, holderTf);
            if (instance == null)
            {
                return null;
            }

            float uniformScale = targetLength / Mathf.Max(0.0001f, metrics.RawLength);
            Transform instTf = instance.transform;
            instTf.localRotation = metrics.AlignToPlusZ;
            instTf.localScale = Vector3.one * uniformScale;

            Vector3 pivotRef = centerPivot
                ? metrics.RotatedCenter
                : new Vector3(metrics.CollarCenterXY.x, metrics.CollarCenterXY.y, metrics.RotatedMin.z);
            instTf.localPosition = -pivotRef * uniformScale;

            if (torchMaterial != null)
            {
                Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] != null)
                    {
                        renderers[i].sharedMaterial = torchMaterial;
                    }
                }
            }

            return holderTf;
        }

        private static bool TryAnalyzeTorchModel(GameObject modelPrefab, out ModelMetrics metrics)
        {
            metrics = default;
            List<Vector3> pts = CollectModelVertices(modelPrefab);
            if (pts.Count < 8)
            {
                return false;
            }

            Vector3 min = pts[0];
            Vector3 max = pts[0];
            for (int i = 1; i < pts.Count; i++)
            {
                min = Vector3.Min(min, pts[i]);
                max = Vector3.Max(max, pts[i]);
            }

            Vector3 size = max - min;
            Vector3 center = (min + max) * 0.5f;

            int lengthAxis = 0;
            if (size.y > size[lengthAxis]) lengthAxis = 1;
            if (size.z > size[lengthAxis]) lengthAxis = 2;
            float rawLength = size[lengthAxis];
            if (rawLength < 0.0001f)
            {
                return false;
            }

            int otherA = (lengthAxis + 1) % 3;
            int otherB = (lengthAxis + 2) % 3;
            int upAxis = size[otherA] >= size[otherB] ? otherA : otherB;

            // Compare radial girth of [0.20..0.45] vs [0.55..0.80] along lengthAxis:
            // bulky yellow housing + valve + tank is much wider than the perforated barrel/nozzle.
            float lowRadiusSum = 0f;
            int lowCount = 0;
            float highRadiusSum = 0f;
            int highCount = 0;

            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 p = pts[i];
                float u = (p[lengthAxis] - min[lengthAxis]) / rawLength;
                float da = p[otherA] - center[otherA];
                float db = p[otherB] - center[otherB];
                float r = Mathf.Sqrt(da * da + db * db);

                if (u >= 0.20f && u <= 0.45f)
                {
                    lowRadiusSum += r;
                    lowCount++;
                }
                else if (u >= 0.55f && u <= 0.80f)
                {
                    highRadiusSum += r;
                    highCount++;
                }
            }

            float lowMean = lowCount > 0 ? lowRadiusSum / lowCount : 0f;
            float highMean = highCount > 0 ? highRadiusSum / highCount : 0f;
            float nozzleSign = lowMean >= highMean ? 1f : -1f;

            Vector3 fwdLocal = AxisVector(lengthAxis) * nozzleSign;
            Vector3 upLocal = AxisVector(upAxis);
            Quaternion align = Quaternion.Inverse(Quaternion.LookRotation(fwdLocal, upLocal));

            Vector3 rotMin = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            Vector3 rotMax = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 rp = align * pts[i];
                rotMin = Vector3.Min(rotMin, rp);
                rotMax = Vector3.Max(rotMax, rp);
            }

            Vector3 rotCenter = (rotMin + rotMax) * 0.5f;
            float rotLenZ = Mathf.Max(0.0001f, rotMax.z - rotMin.z);
            Vector2 collarMin = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 collarMax = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            Vector2 nozzleMin = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 nozzleMax = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            bool hasCollar = false;
            bool hasNozzle = false;

            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 rp = align * pts[i];
                float u = (rp.z - rotMin.z) / rotLenZ;
                Vector2 xy = new Vector2(rp.x, rp.y);
                if (u <= 0.14f)
                {
                    collarMin = Vector2.Min(collarMin, xy);
                    collarMax = Vector2.Max(collarMax, xy);
                    hasCollar = true;
                }
                else if (u >= 0.88f)
                {
                    nozzleMin = Vector2.Min(nozzleMin, xy);
                    nozzleMax = Vector2.Max(nozzleMax, xy);
                    hasNozzle = true;
                }
            }

            Vector2 collarCenterXY = hasCollar ? (collarMin + collarMax) * 0.5f : new Vector2(rotCenter.x, rotCenter.y);
            Vector2 nozzleCenterXY = hasNozzle ? (nozzleMin + nozzleMax) * 0.5f : collarCenterXY;

            metrics = new ModelMetrics(align, rawLength, rotMin, rotCenter, collarCenterXY, nozzleCenterXY, lengthAxis, nozzleSign);
            return true;
        }

        private static List<Vector3> CollectModelVertices(GameObject modelPrefab)
        {
            List<Vector3> result = new List<Vector3>(4096);
            MeshFilter[] filters = modelPrefab.GetComponentsInChildren<MeshFilter>(true);
            Matrix4x4 rootInv = modelPrefab.transform.worldToLocalMatrix;

            for (int f = 0; f < filters.Length; f++)
            {
                Mesh mesh = filters[f].sharedMesh;
                if (mesh == null) continue;
                Vector3[] verts = mesh.vertices;
                Matrix4x4 toRoot = rootInv * filters[f].transform.localToWorldMatrix;
                for (int i = 0; i < verts.Length; i++)
                {
                    result.Add(toRoot.MultiplyPoint3x4(verts[i]));
                }
            }

            return result;
        }

        private static Vector3 AxisVector(int axis)
        {
            if (axis == 0) return Vector3.right;
            if (axis == 1) return Vector3.up;
            return Vector3.forward;
        }

        private static void DisableNamedChild(Transform parent, string childName)
        {
            Transform child = parent.Find(childName);
            if (child != null)
            {
                child.gameObject.SetActive(false);
            }
        }

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            if (root == null) return null;
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindChildRecursive(root.GetChild(i), targetName);
                if (found != null) return found;
            }

            return null;
        }
    }
}
