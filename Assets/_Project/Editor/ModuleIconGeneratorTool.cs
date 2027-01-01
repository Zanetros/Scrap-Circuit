using System.IO;
using ScrapCircuit.Circuit;
using UnityEditor;
using UnityEngine;

namespace ScrapCircuit.Editor
{
    [InitializeOnLoad]
    public static class ModuleIconGeneratorTool
    {
        public const string TorchModelPath = "Assets/_Project/Art/Models/Modules/Torch/Model_TorchModule.fbx";
        public const string TorchMaterialPath = "Assets/_Project/Art/Materials/Modules/Torch/Mat_TorchModule.mat";
        public const string TorchWeaponPrefabPath = "Assets/_Project/Prefabs/Modules/Weapon_TorchModule.prefab";
        public const string TorchModuleAssetPath = "Assets/_Project/Data/Modules/Module_Torch.asset";
        public const string TorchIconPath = "Assets/_Project/Art/Icons/Icon_TorchModule.png";

        private const string PrefKey = "ScrapCircuit.TorchIconGeneratedRev";
        private const int CurrentRev = 2;
        private const int RenderSize = 1024;
        private const int OutputSize = 512;
        private const float PaddingFraction = 0.08f;

        static ModuleIconGeneratorTool()
        {
            if (Application.isBatchMode)
            {
                return;
            }

            EditorApplication.delayCall += GenerateOnceIfPending;
        }

        private static void GenerateOnceIfPending()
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
                GenerateTorchSideIcon();
            }
        }

        [MenuItem("Tools/Scrap Circuit/Generate 3D Torch UI Icon")]
        public static void GenerateTorchSideIcon()
        {
            ModuleMaterialSetupTool.SetupTorchModuleMaterial();

            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(TorchModelPath);
            Material torchMaterial = AssetDatabase.LoadAssetAtPath<Material>(TorchMaterialPath);
            if (modelAsset == null)
            {
                Debug.LogError($"[ModuleIconGenerator] 3D model not found at {TorchModelPath}");
                return;
            }

            Quaternion modelAlign = ResolveAlignedModelRotation();
            Texture2D iconTex = RenderSideProfileIcon(modelAsset, torchMaterial, modelAlign);
            if (iconTex == null)
            {
                Debug.LogError("[ModuleIconGenerator] Failed to render Torch side-profile icon.");
                return;
            }

            try
            {
                string directory = Path.GetDirectoryName(TorchIconPath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                byte[] pngBytes = iconTex.EncodeToPNG();
                File.WriteAllBytes(TorchIconPath, pngBytes);
            }
            finally
            {
                Object.DestroyImmediate(iconTex);
            }

            AssetDatabase.ImportAsset(TorchIconPath, ImportAssetOptions.ForceUpdate);
            ConfigureSpriteImporter(TorchIconPath);
            AssignIconToModuleDefinition(TorchModuleAssetPath, TorchIconPath);

            EditorPrefs.SetInt(PrefKey, CurrentRev);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[ModuleIconGenerator] Generated 3D side-profile icon at {TorchIconPath} and assigned it to {TorchModuleAssetPath}.");
        }

        private static Quaternion ResolveAlignedModelRotation()
        {
            GameObject weaponPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TorchWeaponPrefabPath);
            if (weaponPrefab != null)
            {
                Transform holder = weaponPrefab.transform.Find("TorchModelVisual");
                if (holder != null && holder.childCount > 0)
                {
                    return holder.GetChild(0).localRotation;
                }
            }

            return new Quaternion(-0.7071068f, -0.7071068f, 0f, 0f);
        }

        private static Texture2D RenderSideProfileIcon(GameObject modelAsset, Material overrideMaterial, Quaternion alignToPlusZ)
        {
            PreviewRenderUtility preview = new PreviewRenderUtility();
            RenderTexture rt = null;
            Texture2D blackTex = null;
            Texture2D whiteTex = null;
            GameObject stageRoot = null;
            GameObject rimLightGo = null;

            try
            {
                stageRoot = new GameObject("TorchIconStageRoot");
                GameObject instance = Object.Instantiate(modelAsset, stageRoot.transform);
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = alignToPlusZ;
                instance.transform.localScale = Vector3.one;

                if (overrideMaterial != null)
                {
                    Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
                    for (int i = 0; i < renderers.Length; i++)
                    {
                        if (renderers[i] != null)
                        {
                            renderers[i].sharedMaterial = overrideMaterial;
                        }
                    }
                }

                // Orient side profile: elbow mount on the left (-X), perforated nozzle pointing right (+X),
                // orange housing & main valve on top (+Y), fuel canister below (-Y), with subtle studio 3/4 tilt.
                stageRoot.transform.rotation = Quaternion.Euler(8f, -10f, 0f) * Quaternion.Euler(0f, 90f, 0f);
                preview.AddSingleGO(stageRoot);

                if (!TryComputeHierarchyBounds(stageRoot, out Bounds bounds))
                {
                    return null;
                }

                Camera cam = preview.camera;
                cam.orthographic = true;
                cam.allowHDR = false;
                cam.allowMSAA = false;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 30f;

                float radius = Mathf.Max(bounds.extents.magnitude, 0.1f);
                float halfExtent = Mathf.Max(bounds.extents.x, bounds.extents.y) * 1.18f;
                cam.orthographicSize = Mathf.Max(halfExtent, 0.1f);
                cam.transform.position = bounds.center + new Vector3(0f, 0f, -(radius * 3f + 1.5f));
                cam.transform.rotation = Quaternion.identity;

                ConfigureStudioLighting(preview, out rimLightGo);

                rt = new RenderTexture(RenderSize, RenderSize, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                {
                    antiAliasing = 1
                };
                rt.Create();

                cam.targetTexture = rt;

                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.Render();
                blackTex = ReadRenderTexture(rt);

                cam.backgroundColor = new Color(1f, 1f, 1f, 0f);
                cam.Render();
                whiteTex = ReadRenderTexture(rt);

                cam.targetTexture = null;

                Color[] matted = ComputeDifferenceMatte(blackTex.GetPixels(), whiteTex.GetPixels());
                return CropAndCenterSquare(matted, RenderSize, RenderSize, OutputSize, PaddingFraction);
            }
            finally
            {
                if (preview.camera != null)
                {
                    preview.camera.targetTexture = null;
                }

                if (rt != null)
                {
                    rt.Release();
                    Object.DestroyImmediate(rt);
                }

                if (blackTex != null) Object.DestroyImmediate(blackTex);
                if (whiteTex != null) Object.DestroyImmediate(whiteTex);
                if (rimLightGo != null) Object.DestroyImmediate(rimLightGo);
                if (stageRoot != null) Object.DestroyImmediate(stageRoot);
                preview.Cleanup();
            }
        }

        private static void ConfigureStudioLighting(PreviewRenderUtility preview, out GameObject rimLightGo)
        {
            preview.ambientColor = new Color(0.40f, 0.42f, 0.46f, 1f);

            if (preview.lights != null && preview.lights.Length > 0 && preview.lights[0] != null)
            {
                preview.lights[0].color = new Color(1f, 0.97f, 0.92f, 1f);
                preview.lights[0].intensity = 1.95f;
                preview.lights[0].transform.rotation = Quaternion.Euler(32f, 34f, 0f);
            }

            if (preview.lights != null && preview.lights.Length > 1 && preview.lights[1] != null)
            {
                preview.lights[1].color = new Color(0.78f, 0.88f, 1f, 1f);
                preview.lights[1].intensity = 1.0f;
                preview.lights[1].transform.rotation = Quaternion.Euler(-22f, -45f, 0f);
            }

            rimLightGo = new GameObject("TorchIconRimLight");
            Light rim = rimLightGo.AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.color = new Color(1f, 0.93f, 0.84f, 1f);
            rim.intensity = 1.15f;
            rimLightGo.transform.rotation = Quaternion.Euler(20f, 155f, 0f);
            preview.AddSingleGO(rimLightGo);
        }

        private static bool TryComputeHierarchyBounds(GameObject root, out Bounds bounds)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            bounds = default;
            bool hasBounds = false;

            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                if (!hasBounds)
                {
                    bounds = renderers[i].bounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(renderers[i].bounds);
                }
            }

            return hasBounds;
        }

        private static Texture2D ReadRenderTexture(RenderTexture rt)
        {
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply(false, false);
            RenderTexture.active = previous;
            return tex;
        }

        private static Color[] ComputeDifferenceMatte(Color[] onBlack, Color[] onWhite)
        {
            int count = onBlack.Length;
            Color[] result = new Color[count];
            bool whiteCleared = count > 0 && onWhite[0].r > 0.85f && onWhite[0].g > 0.85f && onWhite[0].b > 0.85f;

            for (int i = 0; i < count; i++)
            {
                Color pb = onBlack[i];
                if (!whiteCleared)
                {
                    float lum = Mathf.Max(pb.r, Mathf.Max(pb.g, pb.b));
                    float fallbackAlpha = pb.a < 0.99f ? pb.a : (lum <= 0.015f ? 0f : 1f);
                    result[i] = fallbackAlpha <= 0.004f ? Color.clear : new Color(pb.r, pb.g, pb.b, fallbackAlpha);
                    continue;
                }

                Color pw = onWhite[i];
                float diff = ((pw.r - pb.r) + (pw.g - pb.g) + (pw.b - pb.b)) / 3f;
                float alpha = Mathf.Clamp01(1f - diff);
                if (alpha <= 0.004f)
                {
                    result[i] = Color.clear;
                }
                else
                {
                    result[i] = new Color(
                        Mathf.Clamp01(pb.r / alpha),
                        Mathf.Clamp01(pb.g / alpha),
                        Mathf.Clamp01(pb.b / alpha),
                        alpha);
                }
            }

            return result;
        }

        private static Texture2D CropAndCenterSquare(Color[] pixels, int srcW, int srcH, int dstSize, float padFraction)
        {
            int minX = srcW;
            int minY = srcH;
            int maxX = -1;
            int maxY = -1;

            for (int y = 0; y < srcH; y++)
            {
                int row = y * srcW;
                for (int x = 0; x < srcW; x++)
                {
                    if (pixels[row + x].a > 0.02f)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }

            Texture2D output = new Texture2D(dstSize, dstSize, TextureFormat.RGBA32, false, false);
            if (maxX < minX || maxY < minY)
            {
                output.SetPixels(pixels);
                output.Apply(false, false);
                return output;
            }

            float contentW = maxX - minX + 1;
            float contentH = maxY - minY + 1;
            float maxDim = Mathf.Max(contentW, contentH);
            float usable = dstSize * (1f - 2f * Mathf.Clamp(padFraction, 0f, 0.35f));
            float scale = usable / Mathf.Max(1f, maxDim);

            float srcCenterX = (minX + maxX) * 0.5f;
            float srcCenterY = (minY + maxY) * 0.5f;
            float dstCenter = (dstSize - 1) * 0.5f;

            Color[] dst = new Color[dstSize * dstSize];
            for (int y = 0; y < dstSize; y++)
            {
                float sy = srcCenterY + (y - dstCenter) / scale;
                int rowOffset = y * dstSize;
                for (int x = 0; x < dstSize; x++)
                {
                    float sx = srcCenterX + (x - dstCenter) / scale;
                    dst[rowOffset + x] = SampleBilinear(pixels, srcW, srcH, sx, sy);
                }
            }

            output.SetPixels(dst);
            output.Apply(false, false);
            return output;
        }

        private static Color SampleBilinear(Color[] src, int w, int h, float x, float y)
        {
            if (x < 0f || y < 0f || x > w - 1 || y > h - 1)
            {
                return Color.clear;
            }

            int x0 = Mathf.FloorToInt(x);
            int y0 = Mathf.FloorToInt(y);
            int x1 = Mathf.Min(x0 + 1, w - 1);
            int y1 = Mathf.Min(y0 + 1, h - 1);
            float tx = x - x0;
            float ty = y - y0;

            Color c00 = src[y0 * w + x0];
            Color c10 = src[y0 * w + x1];
            Color c01 = src[y1 * w + x0];
            Color c11 = src[y1 * w + x1];

            Color bottom = Color.Lerp(c00, c10, tx);
            Color top = Color.Lerp(c01, c11, tx);
            return Color.Lerp(bottom, top, ty);
        }

        private static void ConfigureSpriteImporter(string assetPath)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = OutputSize;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        private static void AssignIconToModuleDefinition(string moduleAssetPath, string iconPath)
        {
            ModuleDefinition definition = AssetDatabase.LoadAssetAtPath<ModuleDefinition>(moduleAssetPath);
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(iconPath);
            if (definition == null || sprite == null)
            {
                Debug.LogWarning($"[ModuleIconGenerator] Could not assign icon (def={definition != null}, sprite={sprite != null}).");
                return;
            }

            definition.icon = sprite;
            EditorUtility.SetDirty(definition);
        }
    }
}
