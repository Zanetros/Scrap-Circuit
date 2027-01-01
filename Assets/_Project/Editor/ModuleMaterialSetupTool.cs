using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ScrapCircuit.Editor
{
    [InitializeOnLoad]
    public static class ModuleMaterialSetupTool
    {
        public readonly struct ModulePbrConfig
        {
            public readonly string ModelPath;
            public readonly string MaterialPath;
            public readonly string MaterialName;
            public readonly string BaseColorPath;
            public readonly string NormalPath;
            public readonly string MetallicSmoothnessPath;

            public ModulePbrConfig(
                string modelPath,
                string materialPath,
                string materialName,
                string baseColorPath,
                string normalPath,
                string metallicSmoothnessPath)
            {
                ModelPath = modelPath;
                MaterialPath = materialPath;
                MaterialName = materialName;
                BaseColorPath = baseColorPath;
                NormalPath = normalPath;
                MetallicSmoothnessPath = metallicSmoothnessPath;
            }
        }

        public static readonly ModulePbrConfig TorchConfig = new ModulePbrConfig(
            "Assets/_Project/Art/Models/Modules/Torch/Model_TorchModule.fbx",
            "Assets/_Project/Art/Materials/Modules/Torch/Mat_TorchModule.mat",
            "Mat_TorchModule",
            "Assets/_Project/Art/Textures/Modules/Torch/T_TorchModule_BaseColor.png",
            "Assets/_Project/Art/Textures/Modules/Torch/T_TorchModule_Normal.png",
            "Assets/_Project/Art/Textures/Modules/Torch/T_TorchModule_MetallicSmoothness.png");

        private const string UrpLitShaderName = "Universal Render Pipeline/Lit";
        private const string TorchSetupPrefKey = "ScrapCircuit.TorchMaterialSetupRev";
        private const int CurrentTorchSetupRev = 1;

        static ModuleMaterialSetupTool()
        {
            if (Application.isBatchMode)
            {
                return;
            }

            EditorApplication.delayCall += EnsureTorchMaterialAppliedOnce;
        }

        private static void EnsureTorchMaterialAppliedOnce()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            bool hasMaterial = File.Exists(TorchConfig.MaterialPath);
            if (hasMaterial && EditorPrefs.GetInt(TorchSetupPrefKey, 0) >= CurrentTorchSetupRev)
            {
                return;
            }

            if (File.Exists(TorchConfig.ModelPath))
            {
                SetupTorchModuleMaterial();
            }
        }

        [MenuItem("Tools/Scrap Circuit/Setup Torch Module Material")]
        public static void SetupTorchModuleMaterial()
        {
            if (SetupModuleMaterial(TorchConfig))
            {
                EditorPrefs.SetInt(TorchSetupPrefKey, CurrentTorchSetupRev);
            }
        }

        public static bool SetupModuleMaterial(ModulePbrConfig cfg)
        {
            ConfigureTextureImporter(cfg.BaseColorPath, TextureImporterType.Default, true);
            ConfigureTextureImporter(cfg.NormalPath, TextureImporterType.NormalMap, false);
            ConfigureTextureImporter(cfg.MetallicSmoothnessPath, TextureImporterType.Default, false);

            Material material = LoadOrCreateMaterial(cfg.MaterialPath, cfg.MaterialName);
            if (material == null)
            {
                return false;
            }

            BindUrpLitTextures(material, cfg.BaseColorPath, cfg.NormalPath, cfg.MetallicSmoothnessPath);
            RemapModelMaterial(cfg.ModelPath, material);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[ModuleMaterialSetup] Applied {cfg.MaterialPath} to {cfg.ModelPath}.");
            return true;
        }

        private static void ConfigureTextureImporter(string assetPath, TextureImporterType textureType, bool isSrgb)
        {
            if (!File.Exists(assetPath))
            {
                Debug.LogWarning($"[ModuleMaterialSetup] Texture not found: {assetPath}");
                return;
            }

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                return;
            }

            bool dirty = false;
            if (importer.textureType != textureType)
            {
                importer.textureType = textureType;
                dirty = true;
            }

            if (importer.sRGBTexture != isSrgb)
            {
                importer.sRGBTexture = isSrgb;
                dirty = true;
            }

            if (importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = false;
                dirty = true;
            }

            if (dirty)
            {
                importer.SaveAndReimport();
            }
        }

        private static Material LoadOrCreateMaterial(string materialPath, string materialName)
        {
            Shader shader = Shader.Find(UrpLitShaderName);
            if (shader == null)
            {
                Debug.LogError($"[ModuleMaterialSetup] Shader not found: {UrpLitShaderName}");
                return null;
            }

            string folder = Path.GetDirectoryName(materialPath);
            if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
            }

            Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(shader) { name = materialName };
                AssetDatabase.CreateAsset(material, materialPath);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            return material;
        }

        private static void BindUrpLitTextures(
            Material material,
            string baseColorPath,
            string normalPath,
            string metallicSmoothnessPath)
        {
            Texture2D baseColor = AssetDatabase.LoadAssetAtPath<Texture2D>(baseColorPath);
            Texture2D normalMap = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            Texture2D metallicSmoothness = AssetDatabase.LoadAssetAtPath<Texture2D>(metallicSmoothnessPath);

            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BaseMap", baseColor);
            material.SetTexture("_MainTex", baseColor);

            material.SetTexture("_BumpMap", normalMap);
            material.SetFloat("_BumpScale", 1f);
            SetKeyword(material, "_NORMALMAP", normalMap != null);

            material.SetTexture("_MetallicGlossMap", metallicSmoothness);
            material.SetFloat("_Metallic", 1f);
            material.SetFloat("_Smoothness", 1f);
            material.SetFloat("_SmoothnessTextureChannel", 0f);
            SetKeyword(material, "_METALLICSPECGLOSSMAP", metallicSmoothness != null);

            EditorUtility.SetDirty(material);
        }

        private static void RemapModelMaterial(string modelPath, Material material)
        {
            if (!File.Exists(modelPath))
            {
                Debug.LogWarning($"[ModuleMaterialSetup] Model not found: {modelPath}");
                return;
            }

            ModelImporter importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (importer == null)
            {
                return;
            }

            bool settingsChanged = false;
            if (importer.materialImportMode != ModelImporterMaterialImportMode.ImportStandard)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                settingsChanged = true;
            }

            if (importer.materialLocation != ModelImporterMaterialLocation.InPrefab)
            {
                importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
                settingsChanged = true;
            }

            if (importer.animationType != ModelImporterAnimationType.None)
            {
                importer.animationType = ModelImporterAnimationType.None;
                settingsChanged = true;
            }

            if (settingsChanged)
            {
                importer.SaveAndReimport();
            }

            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(modelPath);
            int remapped = 0;

            for (int i = 0; i < subAssets.Length; i++)
            {
                if (subAssets[i] is Material embeddedMat)
                {
                    AssetImporter.SourceAssetIdentifier id =
                        new AssetImporter.SourceAssetIdentifier(typeof(Material), embeddedMat.name);
                    importer.AddRemap(id, material);
                    remapped++;
                }
            }

            Dictionary<AssetImporter.SourceAssetIdentifier, UnityEngine.Object> externalMap = importer.GetExternalObjectMap();
            foreach (KeyValuePair<AssetImporter.SourceAssetIdentifier, UnityEngine.Object> entry in externalMap)
            {
                if (entry.Key.type == typeof(Material) && entry.Value != material)
                {
                    importer.AddRemap(entry.Key, material);
                    remapped++;
                }
            }

            if (remapped > 0)
            {
                importer.SaveAndReimport();
            }
        }

        private static void SetKeyword(Material material, string keyword, bool enabled)
        {
            if (enabled)
            {
                material.EnableKeyword(keyword);
            }
            else
            {
                material.DisableKeyword(keyword);
            }
        }
    }
}
