using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using ScrapCircuit.Character;
using ScrapCircuit.Circuit;
using ScrapCircuit.Combat;
using UnityEngine;

namespace ScrapCircuit.Tests.EditMode
{
    public sealed class WeaponArmSyncTests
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
        public void StepAimProgress_ReachesReadyDeterministically_AndHoldsBeforeLowering()
        {
            float progress = 0f;
            float holdTimer = 0f;

            // Halfway through raise (0.05s / 0.10s) -> not ready yet.
            progress = PlayerModularArmRigController.StepAimProgress(progress, true, ref holdTimer, 0.05f, 0.10f, 0.20f, 0.30f);
            Assert.AreEqual(0.5f, progress, 0.001f);
            Assert.IsFalse(PlayerModularArmRigController.IsAimProgressReady(progress, 0.98f));

            // Release trigger right away: hold timer must still finish raising the arm to 1.0!
            progress = PlayerModularArmRigController.StepAimProgress(progress, false, ref holdTimer, 0.06f, 0.10f, 0.20f, 0.30f);
            Assert.AreEqual(1f, progress, 0.001f);
            Assert.IsTrue(PlayerModularArmRigController.IsAimProgressReady(progress, 0.98f));

            // Still within hold window (0.10s elapsed < 0.30s) -> stays raised.
            progress = PlayerModularArmRigController.StepAimProgress(progress, false, ref holdTimer, 0.10f, 0.10f, 0.20f, 0.30f);
            Assert.AreEqual(1f, progress, 0.001f);

            // Hold expires (total > 0.30s) -> lowers smoothly.
            progress = PlayerModularArmRigController.StepAimProgress(progress, false, ref holdTimer, 0.25f, 0.10f, 0.20f, 0.30f);
            Assert.Less(progress, 1f);
        }

        [Test]
        public void TorchWeaponModule_DoesNotIgniteOrPlayAudio_UntilAimPoseIsReady()
        {
            GameObject owner = new GameObject("TestTorchSyncOwner");
            _created.Add(owner);

            GameObject weaponGo = new GameObject("TestTorch");
            weaponGo.transform.SetParent(owner.transform, false);
            TorchWeaponModule torch = weaponGo.AddComponent<TorchWeaponModule>();

            GameObject vfxGo = new GameObject("TorchFlameVFX");
            vfxGo.transform.SetParent(weaponGo.transform, false);
            ParticleSystem ps = vfxGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            AudioSource audio = weaponGo.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            AudioClip clip = AudioClip.Create("TestTorchLoop", 4410, 1, 44100, false);
            _created.Add(clip);
            audio.clip = clip;

            SetPrivateField(torch, "flameParticles", ps);
            SetPrivateField(torch, "flameLoopAudio", audio);

            ModuleDefinition def = ScriptableObject.CreateInstance<ModuleDefinition>();
            def.moduleId = "torch_sync";
            _created.Add(def);

            torch.Initialize(def, owner.transform, ~0);
            torch.SetAimPoseReady(false);

            // Even after holding longer than maxIgnitionDelay, arm is not raised -> stays silent & unlit.
            for (int i = 0; i < 10; i++)
            {
                torch.TickWeapon(true, Vector3.forward, Vector3.forward * 5f, 0.02f);
            }

            Assert.IsFalse(ps.isPlaying);
            Assert.IsFalse(audio.isPlaying);

            // Arm finishes raising -> flame ignites immediately on next tick.
            torch.SetAimPoseReady(true);
            torch.TickWeapon(true, Vector3.forward, Vector3.forward * 5f, 0.02f);
            Assert.IsTrue(ps.isPlaying);
        }

        [Test]
        public void RivetCannonWeaponModule_BuffersClickWhileArmRaising_AndFiresWhenReady()
        {
            GameObject owner = new GameObject("TestRivetSyncOwner");
            _created.Add(owner);

            GameObject projPrefabGo = new GameObject("TestRivetPrefab");
            _created.Add(projPrefabGo);
            BasicProjectile projPrefab = projPrefabGo.AddComponent<BasicProjectile>();

            GameObject weaponGo = new GameObject("TestRivetCannon");
            weaponGo.transform.SetParent(owner.transform, false);
            RivetCannonWeaponModule cannon = weaponGo.AddComponent<RivetCannonWeaponModule>();

            SetPrivateField(cannon, "projectilePrefab", projPrefab);
            SetPrivateField(cannon, "initialPoolSize", 4);
            SetPrivateField(cannon, "maxPoolSize", 8);

            ModuleDefinition def = ScriptableObject.CreateInstance<ModuleDefinition>();
            def.moduleId = "rivet_sync";
            _created.Add(def);

            cannon.Initialize(def, owner.transform, ~0);
            cannon.SetAimPoseReady(false);

            // Quick 1-frame click while arm is still down -> must NOT fire yet (cooldown remains 0).
            cannon.TickWeapon(true, Vector3.forward, Vector3.forward * 5f, 0.016f);
            Assert.AreEqual(0f, GetPrivateFloat(cannon, "_cooldownTimer"), 0.0001f);

            // Button released while arm continues raising -> still must NOT fire yet.
            cannon.TickWeapon(false, Vector3.forward, Vector3.forward * 5f, 0.05f);
            Assert.AreEqual(0f, GetPrivateFloat(cannon, "_cooldownTimer"), 0.0001f);

            // Arm finishes raising -> buffered shot fires immediately (cooldown starts > 0)!
            cannon.SetAimPoseReady(true);
            cannon.TickWeapon(false, Vector3.forward, Vector3.forward * 5f, 0.016f);
            Assert.Greater(GetPrivateFloat(cannon, "_cooldownTimer"), 0.1f);
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"Missing field {fieldName}");
            field.SetValue(target, value);
        }

        private static float GetPrivateFloat(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"Missing field {fieldName}");
            return (float)field.GetValue(target);
        }
    }
}
