using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using ScrapCircuit.Character;
using ScrapCircuit.Circuit;
using UnityEngine;

namespace ScrapCircuit.Tests.EditMode
{
    public sealed class ModularChassisPartControllerTests
    {
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _created.Count - 1; i >= 0; i--)
            {
                if (_created[i] != null)
                {
                    Object.DestroyImmediate(_created[i]);
                }
            }

            _created.Clear();
        }

        [Test]
        public void EquippingModulesInEachSocket_HidesOnlyMatchingDefaultLimbRenderer()
        {
            CreateModularPlayer(out ChassisSocketSystem sockets, out ModularChassisPartController controller, out Dictionary<string, Renderer> renderers);

            ModuleDefinition armDef = CreateModuleDefinition("test_arm", ModuleSlotCategory.Arms);
            ModuleDefinition backDef = CreateModuleDefinition("test_back", ModuleSlotCategory.Back);
            ModuleDefinition feetDef = CreateModuleDefinition("test_feet", ModuleSlotCategory.Feet);

            Assert.IsTrue(sockets.EquipModuleAtSocket(0, armDef));
            Assert.IsFalse(renderers["Arm_Left"].enabled);
            Assert.IsTrue(renderers["Arm_Right"].enabled);
            Assert.IsTrue(renderers["Backpack"].enabled);
            Assert.IsTrue(renderers["Feet"].enabled);
            Assert.IsTrue(renderers["Body_Core"].enabled);

            Assert.IsTrue(sockets.EquipModuleAtSocket(1, armDef));
            Assert.IsFalse(renderers["Arm_Right"].enabled);

            Assert.IsTrue(sockets.EquipModuleAtSocket(2, backDef));
            Assert.IsFalse(renderers["Backpack"].enabled);

            Assert.IsTrue(sockets.EquipModuleAtSocket(3, feetDef));
            Assert.IsFalse(renderers["Feet"].enabled);
            Assert.IsTrue(renderers["Body_Core"].enabled);
        }

        [Test]
        public void SetSocketTransformOverride_ReparentsExistingAndFutureEquippedWeaponToBoneSocket()
        {
            CreateModularPlayer(out ChassisSocketSystem sockets, out _, out _);

            GameObject boneMount = new GameObject("ElbowMount_Left");
            _created.Add(boneMount);

            ModuleDefinition armDef = CreateModuleDefinition("test_torch", ModuleSlotCategory.Arms);
            Assert.IsTrue(sockets.EquipModuleAtSocket(0, armDef));
            WeaponModuleBase equipped = sockets.GetEquippedModule(0);
            Assert.IsNotNull(equipped);

            Assert.IsTrue(sockets.SetSocketTransformOverride(ChassisSocketType.LeftArm, boneMount.transform));
            Assert.AreSame(boneMount.transform, equipped.transform.parent);
            Assert.AreEqual(Vector3.zero, equipped.transform.localPosition);

            ModuleDefinition armDef2 = CreateModuleDefinition("test_torch_2", ModuleSlotCategory.Arms);
            Assert.IsTrue(sockets.EquipModuleAtSocket(0, armDef2));
            WeaponModuleBase equipped2 = sockets.GetEquippedModule(0);
            Assert.IsNotNull(equipped2);
            Assert.AreSame(boneMount.transform, equipped2.transform.parent);
        }

        [Test]
        public void ComputeInverseLossyScale_NormalizesUniformAndNonUniformBoneScale()
        {
            Vector3 inv = PlayerModularArmRigController.ComputeInverseLossyScale(new Vector3(1.8f, 1.8f, 1.8f));
            Assert.AreEqual(1f / 1.8f, inv.x, 0.0001f);
            Assert.AreEqual(1f / 1.8f, inv.y, 0.0001f);
            Assert.AreEqual(1f / 1.8f, inv.z, 0.0001f);

            Vector3 safeZero = PlayerModularArmRigController.ComputeInverseLossyScale(Vector3.zero);
            Assert.AreEqual(Vector3.one, safeZero);
        }

        [Test]
        public void ComputeMountLocalScale_MirrorsOnlyXAxisForBilateralArmSymmetry()
        {
            Vector3 leftScale = PlayerModularArmRigController.ComputeMountLocalScale(new Vector3(2f, 2f, 2f), mirrorX: true);
            Vector3 rightScale = PlayerModularArmRigController.ComputeMountLocalScale(new Vector3(2f, 2f, 2f), mirrorX: false);

            Assert.AreEqual(new Vector3(-0.5f, 0.5f, 0.5f), leftScale);
            Assert.AreEqual(new Vector3(0.5f, 0.5f, 0.5f), rightScale);

            // Verify left (+90 roll + mirrorX) and right (-90 roll) place +Y outward, -Y inward, and +X downward/back.
            Quaternion baseDown = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            Quaternion leftRot = baseDown * Quaternion.AngleAxis(90f, Vector3.forward);
            Quaternion rightRot = baseDown * Quaternion.AngleAxis(-90f, Vector3.forward);

            Vector3 leftValveDir = leftRot * Vector3.up;
            Vector3 rightValveDir = rightRot * Vector3.up;
            Assert.Greater(Vector3.Dot(leftValveDir, Vector3.left), 0.999f);
            Assert.Greater(Vector3.Dot(rightValveDir, Vector3.right), 0.999f);

            Vector3 leftCylinderDir = leftRot * Vector3.down;
            Vector3 rightCylinderDir = rightRot * Vector3.down;
            Assert.Greater(Vector3.Dot(leftCylinderDir, Vector3.right), 0.999f);
            Assert.Greater(Vector3.Dot(rightCylinderDir, Vector3.left), 0.999f);

            Vector3 leftSideValveDir = leftRot * Vector3.left; // mirrored +X
            Vector3 rightSideValveDir = rightRot * Vector3.right;
            Assert.Greater(Vector3.Dot(leftSideValveDir, Vector3.back), 0.999f);
            Assert.Greater(Vector3.Dot(rightSideValveDir, Vector3.back), 0.999f);
        }

        [Test]
        public void ModuleWithKeepDefaultPartVisible_LeavesLimbVisible()
        {
            CreateModularPlayer(out ChassisSocketSystem sockets, out ModularChassisPartController controller, out Dictionary<string, Renderer> renderers);
            ModuleDefinition keepDef = CreateModuleDefinition("test_keep", ModuleSlotCategory.Back, keepDefaultVisible: true);

            Assert.IsTrue(sockets.EquipModuleAtSocket(2, keepDef));
            Assert.IsTrue(renderers["Backpack"].enabled);
            Assert.IsTrue(controller.IsDefaultPartVisible(ChassisSocketType.Back));
        }

        private void CreateModularPlayer(
            out ChassisSocketSystem sockets,
            out ModularChassisPartController controller,
            out Dictionary<string, Renderer> renderers)
        {
            GameObject player = new GameObject("TestModularPlayer");
            _created.Add(player);

            GameObject visualRoot = new GameObject("VisualRoot");
            visualRoot.transform.SetParent(player.transform, false);

            GameObject model = new GameObject("PlayerModelVisual");
            model.transform.SetParent(visualRoot.transform, false);

            renderers = new Dictionary<string, Renderer>();
            string[] partNames = { "Body_Core", "Arm_Left", "Arm_Right", "Backpack", "Feet" };
            for (int i = 0; i < partNames.Length; i++)
            {
                GameObject part = new GameObject(partNames[i]);
                part.transform.SetParent(model.transform, false);
                renderers[partNames[i]] = part.AddComponent<MeshRenderer>();
            }

            GameObject leftSocket = new GameObject("Socket_Left");
            leftSocket.transform.SetParent(visualRoot.transform, false);
            GameObject rightSocket = new GameObject("Socket_Right");
            rightSocket.transform.SetParent(visualRoot.transform, false);

            sockets = player.AddComponent<ChassisSocketSystem>();
            FieldInfo field = typeof(ChassisSocketSystem).GetField("weaponSocketTransforms", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            field.SetValue(sockets, new[] { leftSocket.transform, rightSocket.transform });

            MethodInfo awakeMethod = typeof(ChassisSocketSystem).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(awakeMethod);
            awakeMethod.Invoke(sockets, null);

            controller = player.GetComponent<ModularChassisPartController>();
            Assert.IsNotNull(controller);
            controller.ConfigureRuntime(sockets, visualRoot.transform, null, PartHideMode.DisableRenderers);
        }

        private ModuleDefinition CreateModuleDefinition(string id, ModuleSlotCategory category, bool keepDefaultVisible = false)
        {
            ModuleDefinition def = ScriptableObject.CreateInstance<ModuleDefinition>();
            def.moduleId = id;
            def.displayName = id;
            def.allowedSlotCategory = category;
            def.keepDefaultSocketPartVisible = keepDefaultVisible;

            GameObject prefabGo = new GameObject($"Prefab_{id}");
            _created.Add(prefabGo);
            def.equippedPrefab = prefabGo.AddComponent<PassiveBackModule>();
            _created.Add(def);
            return def;
        }
    }
}
