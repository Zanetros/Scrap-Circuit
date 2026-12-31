using NUnit.Framework;
using ScrapCircuit.Circuit;
using ScrapCircuit.Core;
using ScrapCircuit.Enemies;
using UnityEngine;

namespace ScrapCircuit.Tests.EditMode
{
    public sealed class TrainingGymTests
    {
        [Test]
        public void HealthComponent_WithNeverDie_FiresDamagedWithoutDying()
        {
            GameObject go = new GameObject("DummyHealthTest");
            try
            {
                HealthComponent health = go.AddComponent<HealthComponent>();
                health.SetNeverDie(true);

                float totalDamaged = 0f;
                bool died = false;
                health.Damaged += dmg => totalDamaged += dmg;
                health.Died += () => died = true;

                health.TakeDamage(500f);
                health.TakeDamage(9999f);

                Assert.AreEqual(10499f, totalDamaged, 0.001f);
                Assert.IsFalse(died);
                Assert.IsFalse(health.IsDead);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ModulePickup_WhenInfiniteReusable_StaysActiveAfterConsume()
        {
            GameObject go = new GameObject("InfinitePickupTest");
            try
            {
                go.AddComponent<SphereCollider>();
                ModulePickup pickup = go.AddComponent<ModulePickup>();
                pickup.SetInfiniteReusable(true);

                pickup.Consume();

                Assert.IsTrue(pickup.IsInfiniteReusable);
                Assert.IsFalse(pickup.IsCollected);
                Assert.IsTrue(go.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void TrainingDummy_ComputeWindowDps_ClampsMinWindowAndHandlesZero()
        {
            Assert.AreEqual(0f, TrainingDummy.ComputeWindowDps(0f, 1f), 0.001f);
            Assert.AreEqual(100f, TrainingDummy.ComputeWindowDps(25f, 0.05f), 0.001f);
            Assert.AreEqual(50f, TrainingDummy.ComputeWindowDps(150f, 3f), 0.001f);
        }
    }
}
