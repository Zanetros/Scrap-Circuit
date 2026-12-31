using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ScrapCircuit.Editor
{
    public static class PlayerMaterialSetupTool
    {
        public const string PlayerModelPath = "Assets/_Project/Art/Models/Player/Player_Model.fbx";
        public const string PlayerMaterialPath = "Assets/_Project/Art/Materials/Player/Mat_Player.mat";
        public const string BaseColorPath = "Assets/_Project/Art/Textures/Player/T_Player_BaseColor.png";
        public const string NormalPath = "Assets/_Project/Art/Textures/Player/T_Player_Normal.png";
        public const string MetallicSmoothnessPath = "Assets/_Project/Art/Textures/Player/T_Player_MetallicSmoothness.png";

        private const string UrpLitShaderName = "Universal Render Pipeline/Lit";

        [MenuItem("Tools/Scrap Circuit/Setup Player Material")]
        public static void SetupPlayerMaterial()
        {
            ConfigureTextureImporter(BaseColorPath, TextureImporterType.Default, true);
            ConfigureTextureImporter(NormalPath, TextureImporterType.NormalMap, false);
            ConfigureTextureImporter(MetallicSmoothnessPath, TextureImporterType.Default, false);

            Material material = LoadOrCreatePlayerMaterial();
            if (material == null)
            {
                return;
            }

            BindMaterialTextures(material);
            RemapModelMaterial(material);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[PlayerMaterialSetup] Applied {PlayerMaterialPath} to {PlayerModelPath}.");
        }

        private static void ConfigureTextureImporter(string assetPath, TextureImporterType textureType, bool isSrgb)
        {
            if (!File.Exists(assetPath))
            {
                Debug.LogWarning($"[PlayerMaterialSetup] Texture not found: {assetPath}");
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

        private static Material LoadOrCreatePlayerMaterial()
        {
            Shader shader = Shader.Find(UrpLitShaderName);
            if (shader == null)
            {
                Debug.LogError($"[PlayerMaterialSetup] Shader not found: {UrpLitShaderName}");
                return null;
            }

            string folder = Path.GetDirectoryName(PlayerMaterialPath);
            if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
            }

            Material material = AssetDatabase.LoadAssetAtPath<Material>(PlayerMaterialPath);
            if (material == null)
            {
                material = new Material(shader) { name = "Mat_Player" };
                AssetDatabase.CreateAsset(material, PlayerMaterialPath);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            return material;
        }

        private static void BindMaterialTextures(Material material)
        {
            Texture2D baseColor = AssetDatabase.LoadAssetAtPath<Texture2D>(BaseColorPath);
            Texture2D normalMap = AssetDatabase.LoadAssetAtPath<Texture2D>(NormalPath);
            Texture2D metallicSmoothness = AssetDatabase.LoadAssetAtPath<Texture2D>(MetallicSmoothnessPath);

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

        private static void RemapModelMaterial(Material material)
        {
            if (!File.Exists(PlayerModelPath))
            {
                Debug.LogWarning($"[PlayerMaterialSetup] Player model not found: {PlayerModelPath}");
                return;
            }

            ModelImporter importer = AssetImporter.GetAtPath(PlayerModelPath) as ModelImporter;
            if (importer == null)
            {
                return;
            }

            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(PlayerModelPath);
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
