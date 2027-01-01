#if UNITY_EDITOR
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ScrapCircuit.Tests.EditMode
{
    public sealed class PlayerModularMeshTests
    {
        private const string PlayerModelPath = "Assets/_Project/Art/Models/Player/Player_Model.fbx";

        private static readonly string[] ExpectedParts =
        {
            "Body_Core",
            "Arm_Left",
            "Arm_Right",
            "Feet",
            "Backpack"
        };

        [Test]
        public void PlayerModel_HasValidHumanoidAvatar()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(PlayerModelPath);
            Avatar avatar = null;
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is Avatar found)
                {
                    avatar = found;
                    break;
                }
            }

            Assert.IsNotNull(avatar, $"Expected Humanoid Avatar in {PlayerModelPath}.");
            Assert.IsTrue(avatar.isValid, "Player Avatar must be valid.");
            Assert.IsTrue(avatar.isHuman, "Player Avatar must be Humanoid.");
        }

        [Test]
        public void PlayerModel_HasAllFiveSkinnedModularSubmeshesWithMaterials()
        {
            GameObject modelRoot = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerModelPath);
            Assert.IsNotNull(modelRoot, $"Expected model prefab at {PlayerModelPath}.");

            SkinnedMeshRenderer[] renderers = modelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Dictionary<string, SkinnedMeshRenderer> byName = new Dictionary<string, SkinnedMeshRenderer>(renderers.Length);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                {
                    byName[renderers[i].gameObject.name] = renderers[i];
                }
            }

            Assert.AreEqual(ExpectedParts.Length, byName.Count, "Expected exactly 5 skinned modular mesh parts.");

            for (int i = 0; i < ExpectedParts.Length; i++)
            {
                string partName = ExpectedParts[i];
                Assert.IsTrue(byName.TryGetValue(partName, out SkinnedMeshRenderer smr), $"Missing skinned part '{partName}'.");
                Assert.IsNotNull(smr.sharedMesh, $"Part '{partName}' missing sharedMesh.");
                Assert.Greater(smr.sharedMesh.vertexCount, 100, $"Part '{partName}' has unexpectedly few vertices.");
                Assert.IsNotNull(smr.bones, $"Part '{partName}' missing bone bindings.");
                Assert.Greater(smr.bones.Length, 0, $"Part '{partName}' has 0 bound bones.");
                Assert.IsNotNull(smr.sharedMaterial, $"Part '{partName}' missing material.");
            }
        }
    }
}
#endif
