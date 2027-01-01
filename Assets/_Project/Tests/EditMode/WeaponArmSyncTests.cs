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

        [Test]
        public void ReadyCarryStance_EnabledOnlyOnTorch_TiltsSlightlyDownwardAndSwaysWhileWalking()
        {
            GameObject torchGo = new GameObject("TestTorchStance");
            _created.Add(torchGo);
            TorchWeaponModule torch = torchGo.AddComponent<TorchWeaponModule>();

            GameObject cannonGo = new GameObject("TestCannonStance");
            _created.Add(cannonGo);
            RivetCannonWeaponModule cannon = cannonGo.AddComponent<RivetCannonWeaponModule>();

            Assert.IsTrue(torch.HasReadyCarryStance);
            Assert.IsFalse(cannon.HasReadyCarryStance);

            Vector3 idleReady = PlayerModularArmRigController.ComputeReadyCarryDirection(
                Vector3.forward, -17f, 0f, 0f, 3.2f, 4.5f, 0f);
            Assert.Less(idleReady.y, -0.25f);
            Assert.Greater(idleReady.y, -0.35f);
            Assert.AreEqual(0f, idleReady.x, 0.001f);

            // Walking adds subtle lateral sway with opposite phase between left and right arms.
            Vector3 leftWalk = PlayerModularArmRigController.ComputeReadyCarryDirection(
                Vector3.forward, -17f, Mathf.PI * 0.5f, 1f, 3.2f, 4.5f, 0f);
            Vector3 rightWalk = PlayerModularArmRigController.ComputeReadyCarryDirection(
                Vector3.forward, -17f, Mathf.PI * 0.5f, 1f, 3.2f, 4.5f, Mathf.PI);
            Assert.Greater(leftWalk.x, 0.05f);
            Assert.Less(rightWalk.x, -0.05f);
        }

        [Test]
        public void ChestForwardAndFireConeClamp_PreventArmsFromTwistingBehindTorso()
        {
            // Shoulders aligned along X -> chest faces +Z.
            Vector3 chestNorth = PlayerArmRigMath.ComputeChestForward(
                new Vector3(-0.3f, 1.3f, 0f),
                new Vector3(0.3f, 1.3f, 0f),
                Vector3.back);
            Assert.Greater(Vector3.Dot(chestNorth, Vector3.forward), 0.999f);

            // Shoulders rotated 90 deg clockwise -> chest faces +X.
            Vector3 chestEast = PlayerArmRigMath.ComputeChestForward(
                new Vector3(0f, 1.3f, 0.3f),
                new Vector3(0f, 1.3f, -0.3f),
                Vector3.forward);
            Assert.Greater(Vector3.Dot(chestEast, Vector3.right), 0.999f);

            // Aiming 180 deg behind torso gets clamped strictly to <= 55 deg from chest forward.
            Vector3 clampedBehind = PlayerArmRigMath.ClampFlatDirectionToCone(Vector3.back, Vector3.forward, 55f);
            Assert.AreEqual(55f, Vector3.Angle(Vector3.forward, clampedBehind), 0.1f);
            Assert.Greater(Vector3.Dot(clampedBehind, Vector3.forward), 0.5f);

            // Aiming within 30 deg passes through untouched.
            Vector3 slightRight = Quaternion.AngleAxis(30f, Vector3.up) * Vector3.forward;
            Vector3 passThrough = PlayerArmRigMath.ClampFlatDirectionToCone(slightRight, Vector3.forward, 55f);
            Assert.Greater(Vector3.Dot(passThrough, slightRight), 0.999f);
        }

        [Test]
        public void TorchWeaponModule_RapidRefireWhileLingeringParticlesAlive_RestartsEmission()
        {
            GameObject owner = new GameObject("TestTorchRapidOwner");
            _created.Add(owner);

            GameObject weaponGo = new GameObject("TestTorchRapid");
            weaponGo.transform.SetParent(owner.transform, false);
            TorchWeaponModule torch = weaponGo.AddComponent<TorchWeaponModule>();

            GameObject vfxGo = new GameObject("TorchFlameVFX");
            vfxGo.transform.SetParent(weaponGo.transform, false);
            ParticleSystem ps = vfxGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.startLifetime = 0.4f;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            SetPrivateField(torch, "flameParticles", ps);

            ModuleDefinition def = ScriptableObject.CreateInstance<ModuleDefinition>();
            def.moduleId = "torch_rapid";
            _created.Add(def);

            torch.Initialize(def, owner.transform, ~0);
            torch.SetAimPoseReady(true);

            // Start firing and ensure at least one live particle exists.
            torch.TickWeapon(true, Vector3.forward, Vector3.forward * 5f, 0.02f);
            ps.Emit(1);
            Assert.IsTrue(ps.isEmitting);

            // Release trigger: StopEmitting leaves isPlaying==true while lingering particle is alive, but isEmitting==false.
            torch.TickWeapon(false, Vector3.forward, Vector3.forward * 5f, 0.02f);
            Assert.IsFalse(ps.isEmitting);

            // Immediately press trigger again before lingering particles die (and before arm lowers) -> MUST resume emission!
            torch.TickWeapon(true, Vector3.forward, Vector3.forward * 5f, 0.02f);
            Assert.IsTrue(ps.isEmitting);
        }

        [Test]
        public void ComputeBentElbowUpperArmDirection_KeepsUpperArmDownWithOutwardClearance()
        {
            Vector3 leftUpper = PlayerArmRigMath.ComputeBentElbowUpperArmDirection(
                Vector3.forward, Vector3.forward, -1f, 0.12f, 0.22f);
            Vector3 rightUpper = PlayerArmRigMath.ComputeBentElbowUpperArmDirection(
                Vector3.forward, Vector3.forward, 1f, 0.12f, 0.22f);

            // Upper arm stays pointed mostly downward (bent-elbow L-pose, not stretched horizontally forward).
            Assert.Less(leftUpper.y, -0.9f);
            Assert.Less(rightUpper.y, -0.9f);

            // Symmetric outward clearance away from torso.
            Assert.Less(leftUpper.x, -0.15f);
            Assert.Greater(rightUpper.x, 0.15f);
            Assert.AreEqual(-leftUpper.x, rightUpper.x, 0.0001f);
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
