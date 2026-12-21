using System;
using UnityEngine;
using TacticalBR.Core;

namespace TacticalBR.Player
{
    /// <summary>
    /// Shared health + BGMI-style layered Vest/Helmet durability system implementing IDamageable.
    /// Used by both the local player and AI bots so armor rules and kill events stay unified.
    /// </summary>
    public sealed class PlayerVitals : MonoBehaviour, IDamageable
    {
        [Header("Health")]
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private bool destroyOnDeath;

        private float _currentHealth;
        private int _vestTier;
        private float _vestDurability;
        private int _helmetTier;
        private float _helmetDurability;
        private bool _isAlive = true;

        public bool IsAlive => _isAlive;
        public float CurrentHealth => _currentHealth;
        public float MaxHealth => maxHealth;
        public Transform ActorTransform => transform;

        public int VestTier => _vestTier;
        public float VestDurability => _vestDurability;
        public int HelmetTier => _helmetTier;
        public float HelmetDurability => _helmetDurability;

        public event Action<float, float> OnHealthChanged;
        public event Action<bool, int, float> OnArmorChanged; // isHelmet, tier, durability
        public event Action<bool> OnArmorCracked;             // isHelmet
        public event Action<DamageInfo> OnEliminated;

        private void Awake()
        {
            _currentHealth = maxHealth;
            _isAlive = true;
        }

        public void ResetVitals()
        {
            _currentHealth = maxHealth;
            _vestTier = 0;
            _vestDurability = 0f;
            _helmetTier = 0;
            _helmetDurability = 0f;
            _isAlive = true;
            OnHealthChanged?.Invoke(_currentHealth, maxHealth);
        }

        public int GetArmorTier(bool isHelmet) => isHelmet ? _helmetTier : _vestTier;

        public void EquipArmor(bool isHelmet, int tier)
        {
            int clamped = Mathf.Clamp(tier, 1, 3);
            float maxDurability = GetMaxDurability(isHelmet, clamped);

            if (isHelmet)
            {
                _helmetTier = clamped;
                _helmetDurability = maxDurability;
                OnArmorChanged?.Invoke(true, _helmetTier, _helmetDurability);
            }
            else
            {
                _vestTier = clamped;
                _vestDurability = maxDurability;
                OnArmorChanged?.Invoke(false, _vestTier, _vestDurability);
            }
        }

        public void Heal(float amount)
        {
            if (!_isAlive || amount <= 0f) return;
            _currentHealth = Mathf.Min(maxHealth, _currentHealth + amount);
            OnHealthChanged?.Invoke(_currentHealth, maxHealth);
        }

        public void ApplyDamage(DamageInfo info)
        {
            if (!_isAlive || info.Amount <= 0f) return;

            float finalDamage = info.Amount;

            // Blue Zone damage bypasses armor completely
            if (!info.IsZoneDamage)
            {
                if (info.HitZone == HitZone.Head && _helmetTier > 0 && _helmetDurability > 0f)
                {
                    float reduction = GetDamageReduction(_helmetTier);
                    finalDamage = info.Amount * (1f - reduction);
                    _helmetDurability = Mathf.Max(0f, _helmetDurability - info.Amount * 0.65f);
                    OnArmorChanged?.Invoke(true, _helmetTier, _helmetDurability);

                    if (_helmetDurability <= 0f)
                    {
                        _helmetTier = 0;
                        OnArmorCracked?.Invoke(true);
                    }
                }
                else if (info.HitZone == HitZone.Body && _vestTier > 0 && _vestDurability > 0f)
                {
                    float reduction = GetDamageReduction(_vestTier);
                    finalDamage = info.Amount * (1f - reduction);
                    _vestDurability = Mathf.Max(0f, _vestDurability - info.Amount * 0.65f);
                    OnArmorChanged?.Invoke(false, _vestTier, _vestDurability);

                    if (_vestDurability <= 0f)
                    {
                        _vestTier = 0;
                        OnArmorCracked?.Invoke(false);
                    }
                }
            }

            _currentHealth = Mathf.Max(0f, _currentHealth - finalDamage);
            OnHealthChanged?.Invoke(_currentHealth, maxHealth);

            if (_currentHealth <= 0f)
            {
                _isAlive = false;
                OnEliminated?.Invoke(info);
                GameEvents.RaiseActorEliminated(transform, info.Attacker, info.WeaponId);

                if (destroyOnDeath)
                    gameObject.SetActive(false);
            }
        }

        private static float GetDamageReduction(int tier)
        {
            return tier switch
            {
                1 => 0.30f,
                2 => 0.40f,
                3 => 0.55f,
                _ => 0f
            };
        }

        private static float GetMaxDurability(bool isHelmet, int tier)
        {
            if (isHelmet)
            {
                return tier switch
                {
                    1 => 80f,
                    2 => 150f,
                    3 => 230f,
                    _ => 0f
                };
            }

            return tier switch
            {
                1 => 150f,
                2 => 220f,
                3 => 300f,
                _ => 0f
            };
        }
    }
}
