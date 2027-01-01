using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using ScrapCircuit.Circuit;
using UnityEngine;

namespace ScrapCircuit.Tests.EditMode
{
    public sealed class TorchWeaponEmitterAlignmentTests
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
        public void Initialize_DetachesFlameEmitterToOwnerRoot_AndSurvivesAnimatedBoneReset()
        {
            CreateTorchRig(
                out GameObject ownerRoot,
                out Transform armBone,
                out TorchWeaponModule torch,
                out ParticleSystem flameParticles);

            // Simulate raised firing pose.
            armBone.localRotation = Quaternion.identity;
            Vector3 aimDir = Vector3.forward;

            torch.TickWeapon(true, aimDir, ownerRoot.transform.position + aimDir * 5f, 0.016f);
            torch.SyncFlameEmitterTransform(useAimRotation: true);

            Assert.AreSame(ownerRoot.transform, flameParticles.transform.parent);
            Assert.IsFalse(flameParticles.transform.IsChildOf(armBone));
            Assert.Greater(Vector3.Dot(flameParticles.transform.forward, aimDir), 0.999f);
            Assert.AreEqual(0f, flameParticles.transform.forward.y, 0.001f);

            // Simulate Animator resetting the arm bone to point straight down before ParticleSystemBeginUpdateAll.
            armBone.localRotation = Quaternion.Euler(90f, 0f, 0f);

            Assert.Greater(Vector3.Dot(flameParticles.transform.forward, aimDir), 0.999f);
            Assert.AreEqual(0f, flameParticles.transform.forward.y, 0.001f);
            Assert.AreEqual(1.2f, flameParticles.transform.position.y, 0.01f);
        }

        [Test]
        public void TickWeapon_WaitsUntilArmRaisesOrMaxDelay_BeforeIgnitingDownwardBarrel()
        {
            CreateTorchRig(
                out GameObject ownerRoot,
                out Transform armBone,
                out TorchWeaponModule torch,
                out ParticleSystem flameParticles);

            // Start with arm hanging straight down.
            armBone.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Vector3 aimDir = Vector3.forward;

            // Frame 1: barrel still points down -> should not ignite yet.
            torch.TickWeapon(true, aimDir, ownerRoot.transform.position + aimDir * 5f, 0.016f);
            Assert.IsFalse(flameParticles.isPlaying);

            // Raise arm horizontally -> should ignite immediately on next tick.
            armBone.localRotation = Quaternion.identity;
            torch.SyncFlameEmitterTransform(useAimRotation: true);
            torch.TickWeapon(true, aimDir, ownerRoot.transform.position + aimDir * 5f, 0.016f);
            Assert.IsTrue(flameParticles.isPlaying);
            Assert.Greater(Vector3.Dot(flameParticles.transform.forward, aimDir), 0.999f);
        }

        [Test]
        public void DestroyingTorchWeapon_CleansUpDetachedFlameEmitter()
        {
            CreateTorchRig(
                out GameObject ownerRoot,
                out _,
                out TorchWeaponModule torch,
                out ParticleSystem flameParticles);

            GameObject emitterGo = flameParticles.gameObject;
            Assert.AreSame(ownerRoot.transform, emitterGo.transform.parent);

            Object.DestroyImmediate(torch.gameObject);

            Assert.IsTrue(emitterGo == null);
        }

        private void CreateTorchRig(
            out GameObject ownerRoot,
            out Transform armBone,
            out TorchWeaponModule torch,
            out ParticleSystem flameParticles)
        {
            ownerRoot = new GameObject("TestTorchOwner");
            _created.Add(ownerRoot);

            GameObject armGo = new GameObject("LeftLowerArm");
            armBone = armGo.transform;
            armBone.SetParent(ownerRoot.transform, false);
            armBone.localPosition = new Vector3(-0.35f, 1.2f, 0f);

            GameObject weaponGo = new GameObject("Weapon_TorchModule");
            weaponGo.transform.SetParent(armBone, false);
            torch = weaponGo.AddComponent<TorchWeaponModule>();

            GameObject vfxGo = new GameObject("TorchFlameVFX");
            vfxGo.transform.SetParent(weaponGo.transform, false);
            vfxGo.transform.localPosition = new Vector3(0f, 0f, 0.77f);
            flameParticles = vfxGo.AddComponent<ParticleSystem>();
            var main = flameParticles.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            flameParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            FieldInfo field = typeof(TorchWeaponModule).GetField("flameParticles", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            field.SetValue(torch, flameParticles);

            ModuleDefinition def = ScriptableObject.CreateInstance<ModuleDefinition>();
            def.moduleId = "test_torch_vfx";
            _created.Add(def);

            torch.Initialize(def, ownerRoot.transform, ~0);
        }
    }
}
