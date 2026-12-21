using System;
using System.Collections.Generic;
using UnityEngine;

namespace TacticalBR.Combat
{
    /// <summary>
    /// Modular Gunsmith builder supporting Optic, Muzzle, Grip, Magazine, and Stock attachments.
    /// Computes an immutable ComputedWeaponStats snapshot without mutating ScriptableObject assets.
    /// </summary>
    public sealed class GunsmithBuilder : MonoBehaviour
    {
        [Header("Base Weapon")]
        [SerializeField] private WeaponDataSO baseWeapon;
        [SerializeField] private AttachmentDataSO[] startingAttachments;

        [Header("Optional Visual Sockets")]
        [SerializeField] private Transform opticSocket;
        [SerializeField] private Transform muzzleSocket;
        [SerializeField] private Transform gripSocket;
        [SerializeField] private Transform magazineSocket;
        [SerializeField] private Transform stockSocket;

        private readonly Dictionary<AttachmentSlot, AttachmentDataSO> _equipped =
            new Dictionary<AttachmentSlot, AttachmentDataSO>(5);

        private readonly Dictionary<AttachmentSlot, GameObject> _spawnedModels =
            new Dictionary<AttachmentSlot, GameObject>(5);

        public WeaponDataSO BaseWeapon => baseWeapon;
        public ComputedWeaponStats CurrentStats { get; private set; }
        public Transform MuzzleSocket => muzzleSocket;

        public event Action<ComputedWeaponStats> OnStatsRebuilt;

        private void Awake()
        {
            if (baseWeapon != null)
            {
                SetBaseWeapon(baseWeapon, startingAttachments);
            }
        }

        public void SetBaseWeapon(WeaponDataSO weapon, AttachmentDataSO[] initialAttachments = null)
        {
            baseWeapon = weapon;
            ClearAllAttachmentModels();
            _equipped.Clear();

            if (baseWeapon == null)
            {
                CurrentStats = default;
                OnStatsRebuilt?.Invoke(CurrentStats);
                return;
            }

            if (initialAttachments != null)
            {
                for (int i = 0; i < initialAttachments.Length; i++)
                {
                    if (initialAttachments[i] != null)
                        TryEquipAttachmentInternal(initialAttachments[i]);
                }
            }

            RebuildStats();
        }

        public bool IsSlotAllowed(AttachmentSlot slot)
        {
            if (baseWeapon == null || baseWeapon.allowedSlots == null) return false;
            for (int i = 0; i < baseWeapon.allowedSlots.Length; i++)
            {
                if (baseWeapon.allowedSlots[i] == slot) return true;
            }
            return false;
        }

        public bool TryEquipAttachment(AttachmentDataSO attachment)
        {
            if (!TryEquipAttachmentInternal(attachment)) return false;
            RebuildStats();
            return true;
        }

        public bool RemoveAttachment(AttachmentSlot slot)
        {
            if (!_equipped.Remove(slot)) return false;
            DestroyAttachmentModel(slot);
            RebuildStats();
            return true;
        }

        public AttachmentDataSO GetAttachment(AttachmentSlot slot)
        {
            _equipped.TryGetValue(slot, out AttachmentDataSO attachment);
            return attachment;
        }

        private bool TryEquipAttachmentInternal(AttachmentDataSO attachment)
        {
            if (attachment == null || baseWeapon == null) return false;
            if (!IsSlotAllowed(attachment.slot)) return false;

            _equipped[attachment.slot] = attachment;
            AttachVisualModel(attachment);
            return true;
        }

        private void RebuildStats()
        {
            if (baseWeapon == null) return;

            float adsTime = baseWeapon.baseAdsTime;
            float reloadTime = baseWeapon.baseReloadTime;
            float vertRecoil = baseWeapon.baseVerticalRecoil;
            float horizRecoil = baseWeapon.baseHorizontalRecoil;
            float soundRadius = baseWeapon.soundRadius;
            float swayMult = 1f;
            float moveMult = 1f;
            float adsFov = baseWeapon.baseAdsFov;
            int magBonus = 0;
            bool suppressed = baseWeapon.isBuiltInSuppressed;
            bool thermal = baseWeapon.hasThermalSight;

            foreach (KeyValuePair<AttachmentSlot, AttachmentDataSO> pair in _equipped)
            {
                AttachmentDataSO att = pair.Value;
                if (att == null) continue;

                adsTime *= att.adsTimeMultiplier;
                reloadTime *= att.reloadTimeMultiplier;
                vertRecoil *= att.verticalRecoilMultiplier;
                horizRecoil *= att.horizontalRecoilMultiplier;
                soundRadius *= att.soundRadiusMultiplier;
                swayMult *= att.swayMultiplier;
                moveMult *= att.adsMoveSpeedMultiplier;
                magBonus += att.magCapacityBonus;

                if (att.overridesOpticFov) adsFov = att.opticFov;
                if (att.isSuppressor) suppressed = true;
                if (att.hasThermalSight) thermal = true;
            }

            if (suppressed && soundRadius > baseWeapon.soundRadius * 0.45f)
                soundRadius = baseWeapon.soundRadius * 0.35f;

            CurrentStats = new ComputedWeaponStats
            {
                weaponId = baseWeapon.weaponId,
                bodyDamage = baseWeapon.bodyDamage,
                headshotMultiplier = baseWeapon.headshotMultiplier,
                limbMultiplier = baseWeapon.limbMultiplier,
                fireRateRpm = baseWeapon.fireRateRpm,
                magazineSize = Mathf.Max(1, baseWeapon.magazineSize + magBonus),
                muzzleVelocity = baseWeapon.muzzleVelocity,
                instantHitRange = baseWeapon.instantHitRange,
                maxRange = baseWeapon.maxRange,
                gravityDropFactor = baseWeapon.gravityDropFactor,
                pelletsPerShot = Mathf.Max(1, baseWeapon.pelletsPerShot),
                adsTime = Mathf.Clamp(adsTime, 0.08f, 0.85f),
                reloadTime = Mathf.Clamp(reloadTime, 0.6f, 6.0f),
                adsFov = Mathf.Clamp(adsFov, 12f, 75f),
                verticalRecoil = Mathf.Max(0.05f, vertRecoil),
                horizontalRecoil = Mathf.Max(0.0f, horizRecoil),
                hipfireSpreadDeg = baseWeapon.hipfireSpreadDeg,
                adsSpreadDeg = baseWeapon.adsSpreadDeg,
                soundRadius = Mathf.Max(12f, soundRadius),
                swayMultiplier = Mathf.Clamp(swayMult, 0.3f, 1.5f),
                adsMoveSpeedMultiplier = Mathf.Clamp(moveMult, 0.7f, 1.35f),
                isSuppressed = suppressed,
                hasThermalSight = thermal,
                recoilPattern = baseWeapon.recoilPattern
            };

            OnStatsRebuilt?.Invoke(CurrentStats);
        }

        private void AttachVisualModel(AttachmentDataSO attachment)
        {
            DestroyAttachmentModel(attachment.slot);
            if (attachment.attachmentPrefab == null) return;

            Transform socket = GetSocket(attachment.slot);
            if (socket == null) return;

            GameObject instance = Instantiate(attachment.attachmentPrefab, socket);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            _spawnedModels[attachment.slot] = instance;
        }

        private void DestroyAttachmentModel(AttachmentSlot slot)
        {
            if (_spawnedModels.TryGetValue(slot, out GameObject existing) && existing != null)
            {
                Destroy(existing);
            }
            _spawnedModels.Remove(slot);
        }

        private void ClearAllAttachmentModels()
        {
            foreach (KeyValuePair<AttachmentSlot, GameObject> pair in _spawnedModels)
            {
                if (pair.Value != null) Destroy(pair.Value);
            }
            _spawnedModels.Clear();
        }

        private Transform GetSocket(AttachmentSlot slot)
        {
            return slot switch
            {
                AttachmentSlot.Optic => opticSocket,
                AttachmentSlot.Muzzle => muzzleSocket,
                AttachmentSlot.Grip => gripSocket,
                AttachmentSlot.Magazine => magazineSocket,
                AttachmentSlot.Stock => stockSocket,
                _ => null
            };
        }
    }
}
