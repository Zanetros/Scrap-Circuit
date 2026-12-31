using System;
using UnityEngine;

namespace ScrapCircuit.Core
{
    [DisallowMultipleComponent]
    public sealed class HealthComponent : MonoBehaviour, IDamageable
    {
        [Header("Health")]
        [SerializeField, Min(1f)] private float baseMaxHealth = 100f;
        [SerializeField, Min(0f)] private float bonusMaxHealth = 0f;
        [SerializeField] private bool neverDie = false;

        private float _currentHealth;
        private bool _isDead;

        public event Action<float, float> HealthChanged;
        public event Action<float> Damaged;
        public event Action Died;

        public float BaseMaxHealth => baseMaxHealth;
        public float BonusMaxHealth => bonusMaxHealth;
        public float MaxHealth => Mathf.Max(1f, baseMaxHealth + bonusMaxHealth);
        public float CurrentHealth => _currentHealth;
        public float NormalizedHealth => MaxHealth > 0f ? _currentHealth / MaxHealth : 0f;
        public bool IsDead => _isDead;
        public bool NeverDie => neverDie;

        public void SetNeverDie(bool value)
        {
            neverDie = value;
            if (neverDie && _isDead)
            {
                ResetHealth();
            }
        }

        private void Awake()
        {
            _currentHealth = MaxHealth;
            _isDead = false;
        }

        private void Start()
        {
            HealthChanged?.Invoke(_currentHealth, MaxHealth);
        }

        public void TakeDamage(float amount)
        {
            if (_isDead || amount <= 0f)
            {
                return;
            }

            if (neverDie)
            {
                Damaged?.Invoke(amount);
                HealthChanged?.Invoke(_currentHealth, MaxHealth);
                return;
            }

            _currentHealth = Mathf.Max(0f, _currentHealth - amount);
            Damaged?.Invoke(amount);
            HealthChanged?.Invoke(_currentHealth, MaxHealth);

            if (_currentHealth <= 0f)
            {
                _isDead = true;
                Died?.Invoke();
            }
        }

        public void Heal(float amount)
        {
            if (_isDead || amount <= 0f)
            {
                return;
            }

            float previous = _currentHealth;
            _currentHealth = Mathf.Min(MaxHealth, _currentHealth + amount);
            if (!Mathf.Approximately(previous, _currentHealth))
            {
                HealthChanged?.Invoke(_currentHealth, MaxHealth);
            }
        }

        public void AddMaxHealthUpgrade(float amount, bool healAddedAmount = true)
        {
            if (amount <= 0f)
            {
                return;
            }

            bonusMaxHealth += amount;
            if (healAddedAmount && !_isDead)
            {
                _currentHealth = Mathf.Min(MaxHealth, _currentHealth + amount);
            }

            HealthChanged?.Invoke(_currentHealth, MaxHealth);
        }

        public void ResetHealth()
        {
            _isDead = false;
            _currentHealth = MaxHealth;
            HealthChanged?.Invoke(_currentHealth, MaxHealth);
        }
    }
}
