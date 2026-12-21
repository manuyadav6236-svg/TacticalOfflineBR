using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TacticalBR.Combat;
using TacticalBR.Core;
using TacticalBR.Player;

namespace TacticalBR.Tactical
{
    public enum ActiveSkillType
    {
        SpeedBoost = 0,
        HealingAura = 1,
        RadarScan = 2
    }

    [Serializable]
    public struct ActiveSkillConfig
    {
        public ActiveSkillType skillType;
        public string displayName;
        public float duration;
        public float cooldown;
        public float powerValue; // Speed mult (e.g. 1.30), Heal/sec (e.g. 12), or Radar radius (e.g. 95)
    }

    /// <summary>
    /// Free Fire style Active Character Skill controller with cooldown ring UI sync.
    /// Connects directly to PlayerMovementController, WeaponSystem, and PlayerVitals.
    /// </summary>
    public sealed class AbilityController : MonoBehaviour
    {
        [Header("Equipped Skill")]
        [SerializeField] private ActiveSkillConfig equippedSkill = new ActiveSkillConfig
        {
            skillType = ActiveSkillType.SpeedBoost,
            displayName = "Overdrive Sprint",
            duration = 6f,
            cooldown = 32f,
            powerValue = 1.30f
        };

        [Header("Optional Cooldown Ring UI")]
        [SerializeField] private Image cooldownRingImage;
        [SerializeField] private Text cooldownSecondsText;

        [Header("Connected Player Systems")]
        [SerializeField] private PlayerMovementController movementController;
        [SerializeField] private WeaponSystem weaponSystem;
        [SerializeField] private PlayerVitals playerVitals;
        [SerializeField] private LayerMask radarTargetMask = ~0;

        private readonly Collider[] _radarBuffer = new Collider[24];
        private readonly List<Transform> _scannedEnemies = new List<Transform>(16);

        private float _activeTimer;
        private float _cooldownTimer;
        private float _healPulseTimer;
        private bool _isActive;

        public ActiveSkillType EquippedSkillType => equippedSkill.skillType;
        public bool IsActive => _isActive;
        public bool IsReady => !_isActive && _cooldownTimer <= 0f;
        public float CooldownRemaining => Mathf.Max(0f, _cooldownTimer);
        public float CooldownFillNormalized => equippedSkill.cooldown > 0.01f
            ? Mathf.Clamp01(_cooldownTimer / equippedSkill.cooldown)
            : 0f;

        public event Action<ActiveSkillType> OnSkillActivated;
        public event Action<ActiveSkillType> OnSkillEnded;
        public event Action<List<Transform>> OnRadarPulseDetected;

        private void Awake()
        {
            if (movementController == null) movementController = GetComponentInParent<PlayerMovementController>();
            if (weaponSystem == null) weaponSystem = GetComponentInParent<WeaponSystem>();
            if (playerVitals == null) playerVitals = GetComponentInParent<PlayerVitals>();
            UpdateCooldownUI();
        }

        private void OnDisable()
        {
            if (_isActive && equippedSkill.skillType == ActiveSkillType.SpeedBoost)
                RevertSpeedBoost();
        }

        public void EquipSkill(ActiveSkillConfig config)
        {
            if (_isActive) EndActiveSkill();
            equippedSkill = config;
            _cooldownTimer = 0f;
            UpdateCooldownUI();
        }

        public bool TryActivateSkill()
        {
            if (!IsReady) return false;
            if (playerVitals != null && !playerVitals.IsAlive) return false;

            _isActive = true;
            _activeTimer = Mathf.Max(0.1f, equippedSkill.duration);
            _healPulseTimer = 0f;

            switch (equippedSkill.skillType)
            {
                case ActiveSkillType.SpeedBoost:
                    float mult = Mathf.Max(1.05f, equippedSkill.powerValue);
                    if (movementController != null) movementController.SetSpeedMultiplier(mult);
                    if (weaponSystem != null) weaponSystem.SetExternalAdsSpeedMultiplier(1.20f);
                    break;

                case ActiveSkillType.HealingAura:
                    // Handled continuously in Update while active
                    break;

                case ActiveSkillType.RadarScan:
                    ExecuteRadarPulse();
                    break;
            }

            OnSkillActivated?.Invoke(equippedSkill.skillType);
            UpdateCooldownUI();
            return true;
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (_isActive)
            {
                _activeTimer -= dt;

                if (equippedSkill.skillType == ActiveSkillType.HealingAura)
                {
                    _healPulseTimer -= dt;
                    if (_healPulseTimer <= 0f)
                    {
                        _healPulseTimer = 0.5f;
                        if (playerVitals != null)
                            playerVitals.Heal(equippedSkill.powerValue * 0.5f);
                    }
                }

                if (_activeTimer <= 0f)
                    EndActiveSkill();
            }
            else if (_cooldownTimer > 0f)
            {
                _cooldownTimer = Mathf.Max(0f, _cooldownTimer - dt);
            }

            UpdateCooldownUI();
        }

        private void EndActiveSkill()
        {
            if (equippedSkill.skillType == ActiveSkillType.SpeedBoost)
                RevertSpeedBoost();

            _isActive = false;
            _cooldownTimer = Mathf.Max(1f, equippedSkill.cooldown);
            OnSkillEnded?.Invoke(equippedSkill.skillType);
        }

        private void RevertSpeedBoost()
        {
            if (movementController != null) movementController.SetSpeedMultiplier(1.0f);
            if (weaponSystem != null) weaponSystem.SetExternalAdsSpeedMultiplier(1.0f);
        }

        private void ExecuteRadarPulse()
        {
            _scannedEnemies.Clear();
            float radius = Mathf.Max(25f, equippedSkill.powerValue);
            int count = Physics.OverlapSphereNonAlloc(transform.position, radius, _radarBuffer, radarTargetMask);

            for (int i = 0; i < count; i++)
            {
                Collider col = _radarBuffer[i];
                if (col == null || col.transform.root == transform.root) continue;

                IDamageable target = col.GetComponentInParent<IDamageable>();
                if (target != null && target.IsAlive && !_scannedEnemies.Contains(target.ActorTransform))
                    _scannedEnemies.Add(target.ActorTransform);
            }

            OnRadarPulseDetected?.Invoke(_scannedEnemies);
        }

        private void UpdateCooldownUI()
        {
            if (cooldownRingImage != null)
            {
                if (_isActive && equippedSkill.duration > 0.01f)
                    cooldownRingImage.fillAmount = Mathf.Clamp01(_activeTimer / equippedSkill.duration);
                else
                    cooldownRingImage.fillAmount = CooldownFillNormalized;
            }

            if (cooldownSecondsText != null)
            {
                if (_isActive)
                    cooldownSecondsText.text = Mathf.CeilToInt(_activeTimer).ToString();
                else if (_cooldownTimer > 0f)
                    cooldownSecondsText.text = Mathf.CeilToInt(_cooldownTimer).ToString();
                else
                    cooldownSecondsText.text = string.Empty;
            }
        }
    }
}
