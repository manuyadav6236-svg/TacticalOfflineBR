using System;
using UnityEngine;

namespace TacticalBR.Combat
{
    public enum WeaponTier
    {
        Common_Grey = 1,
        Rare_Blue = 2,
        Epic_Purple = 3,
        Legendary_Gold = 4,
        Mythic_Red = 5
    }

    public enum FireMode
    {
        Single = 0,
        Burst = 1,
        Auto = 2
    }

    public enum AmmoType
    {
        NineMM = 0,
        FiveFiveSix = 1,
        SevenSixTwo = 2,
        TwelveGauge = 3,
        SniperMagnum = 4
    }

    public enum AttachmentSlot
    {
        Optic = 0,
        Muzzle = 1,
        Grip = 2,
        Magazine = 3,
        Stock = 4
    }

    [CreateAssetMenu(menuName = "TacticalBR/Weapon Attachment Data", fileName = "Attachment_")]
    public sealed class AttachmentDataSO : ScriptableObject
    {
        [Header("Identity")]
        public string attachmentId;
        public string displayName;
        public AttachmentSlot slot;
        public GameObject attachmentPrefab;

        [Header("Stat Multipliers (1.0 = No Change)")]
        [Range(0.6f, 1.3f)] public float adsTimeMultiplier = 1f;
        [Range(0.5f, 1.2f)] public float verticalRecoilMultiplier = 1f;
        [Range(0.5f, 1.2f)] public float horizontalRecoilMultiplier = 1f;
        [Range(0.2f, 1.2f)] public float soundRadiusMultiplier = 1f;
        [Range(0.6f, 1.3f)] public float reloadTimeMultiplier = 1f;
        [Range(0.8f, 1.3f)] public float adsMoveSpeedMultiplier = 1f;
        [Range(0.5f, 1.2f)] public float swayMultiplier = 1f;

        [Header("Magazine & Optics")]
        public int magCapacityBonus;
        [Range(15f, 75f)] public float opticFov = 55f;
        public bool overridesOpticFov;
        public bool isSuppressor;
        public bool hasThermalSight;
    }

    [CreateAssetMenu(menuName = "TacticalBR/Weapon Data", fileName = "Weapon_")]
    public sealed class WeaponDataSO : ScriptableObject
    {
        [Header("Identity")]
        public string weaponId = "m4_tac";
        public string displayName = "M4-Tac";
        public WeaponTier tier = WeaponTier.Epic_Purple;
        public FireMode defaultFireMode = FireMode.Auto;
        public AmmoType ammoType = AmmoType.FiveFiveSix;

        [Header("Damage & Ballistics")]
        public float bodyDamage = 31f;
        public float headshotMultiplier = 2.0f;
        public float limbMultiplier = 0.78f;
        public float fireRateRpm = 700f;
        public int magazineSize = 30;
        public float muzzleVelocity = 860f;
        public float instantHitRange = 40f;
        public float maxRange = 350f;
        public float gravityDropFactor = 1.0f;
        public int pelletsPerShot = 1;
        public int burstCount = 3;
        public float burstInterval = 0.065f;

        [Header("Handling & Recoil")]
        [Tooltip("Base aim-down-sight time in seconds.")]
        public float baseAdsTime = 0.235f;
        public float baseReloadTime = 2.0f;
        public float baseAdsFov = 50f;
        public float baseVerticalRecoil = 1.15f;
        public float baseHorizontalRecoil = 0.45f;
        public float hipfireSpreadDeg = 2.8f;
        public float adsSpreadDeg = 0.35f;
        public float recoilRecoverySpeed = 12f;
        [Tooltip("Optional deterministic spray kick curve: X = horizontal, Y = vertical.")]
        public Vector2[] recoilPattern;

        [Header("Audio & Traits")]
        public float soundRadius = 115f;
        public bool isBuiltInSuppressed;
        public bool hasThermalSight;

        [Header("Gunsmith Slots")]
        public AttachmentSlot[] allowedSlots =
        {
            AttachmentSlot.Optic,
            AttachmentSlot.Muzzle,
            AttachmentSlot.Grip,
            AttachmentSlot.Magazine,
            AttachmentSlot.Stock
        };

        [Header("Visuals & Audio")]
        public GameObject worldPrefab;
        public GameObject viewModelPrefab;
        public AudioClip fireClip;
        public AudioClip reloadClip;
    }

    [Serializable]
    public struct ComputedWeaponStats
    {
        public string weaponId;
        public float bodyDamage;
        public float headshotMultiplier;
        public float limbMultiplier;
        public float fireRateRpm;
        public int magazineSize;
        public float muzzleVelocity;
        public float instantHitRange;
        public float maxRange;
        public float gravityDropFactor;
        public int pelletsPerShot;
        public float adsTime;
        public float reloadTime;
        public float adsFov;
        public float verticalRecoil;
        public float horizontalRecoil;
        public float hipfireSpreadDeg;
        public float adsSpreadDeg;
        public float soundRadius;
        public float swayMultiplier;
        public float adsMoveSpeedMultiplier;
        public bool isSuppressed;
        public bool hasThermalSight;
        public Vector2[] recoilPattern;

        public float SecondsPerShot => 60f / Mathf.Max(1f, fireRateRpm);
    }
}
