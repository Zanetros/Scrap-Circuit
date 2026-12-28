using NUnit.Framework;
using ScrapCircuit.Core;
using UnityEngine;

namespace ScrapCircuit.Tests.EditMode
{
    public sealed class HealthComponentTests
    {
        private GameObject _host;
        private HealthComponent _health;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("HealthTestHost");
            _health = _host.AddComponent<HealthComponent>();
            _health.ResetHealth();
        }

        [TearDown]
        public void TearDown()
        {
            if (_host != null)
            {
                Object.DestroyImmediate(_host);
            }
        }

        [Test]
        public void TakeDamage_NeverDropsBelowZero_AndFiresDiedOnce()
        {
            int diedCount = 0;
            _health.Died += () => diedCount++;

            _health.TakeDamage(5000f);
            _health.TakeDamage(10f);

            Assert.That(_health.CurrentHealth, Is.EqualTo(0f));
            Assert.That(_health.IsDead, Is.True);
            Assert.That(_health.NormalizedHealth, Is.EqualTo(0f));
            Assert.That(diedCount, Is.EqualTo(1));
        }

        [TestCase(0f)]
        [TestCase(-15f)]
        public void TakeDamage_NonPositiveAmount_IsIgnored(float invalidDamage)
        {
            float initial = _health.CurrentHealth;
            bool damagedFired = false;
            _health.Damaged += _ => damagedFired = true;

            _health.TakeDamage(invalidDamage);

            Assert.That(_health.CurrentHealth, Is.EqualTo(initial));
            Assert.That(damagedFired, Is.False);
            Assert.That(_health.IsDead, Is.False);
        }

        [Test]
        public void Heal_ClampsToMaxHealth_AndIgnoredWhenDead()
        {
            _health.TakeDamage(40f);
            _health.Heal(999f);
            Assert.That(_health.CurrentHealth, Is.EqualTo(_health.MaxHealth));

            _health.TakeDamage(_health.MaxHealth + 10f);
            _health.Heal(50f);
            Assert.That(_health.CurrentHealth, Is.EqualTo(0f));
            Assert.That(_health.IsDead, Is.True);
        }

        [Test]
        public void AddMaxHealthUpgrade_IncreasesMaxAndOptionalCurrent_WithinBounds()
        {
            float beforeMax = _health.MaxHealth;
            _health.TakeDamage(20f);
            float beforeCurrent = _health.CurrentHealth;

            _health.AddMaxHealthUpgrade(25f, healAddedAmount: true);

            Assert.That(_health.MaxHealth, Is.EqualTo(beforeMax + 25f));
            Assert.That(_health.CurrentHealth, Is.EqualTo(beforeCurrent + 25f));
            Assert.That(_health.NormalizedHealth, Is.InRange(0f, 1f));
        }

        [Test]
        public void ResetHealth_RestoresFullHealthAndClearsDeadState()
        {
            _health.TakeDamage(_health.MaxHealth + 50f);
            Assert.That(_health.IsDead, Is.True);

            _health.ResetHealth();

            Assert.That(_health.IsDead, Is.False);
            Assert.That(_health.CurrentHealth, Is.EqualTo(_health.MaxHealth));
            Assert.That(_health.NormalizedHealth, Is.EqualTo(1f));
        }
    }
}
