using System;
using UnityEngine;

namespace TacticalBR.Core
{
    public enum HitZone
    {
        Body = 0,
        Head = 1,
        Limb = 2
    }

    public enum SoundType
    {
        Footstep = 0,
        Gunshot = 1,
        SuppressedShot = 2,
        Vehicle = 3,
        Explosion = 4,
        Reload = 5
    }

    public readonly struct DamageInfo
    {
        public readonly float Amount;
        public readonly HitZone HitZone;
        public readonly Vector3 HitPoint;
        public readonly Vector3 HitNormal;
        public readonly Vector3 Direction;
        public readonly Transform Attacker;
        public readonly string WeaponId;
        public readonly bool IsZoneDamage;

        public DamageInfo(
            float amount,
            HitZone hitZone,
            Vector3 hitPoint,
            Vector3 hitNormal,
            Vector3 direction,
            Transform attacker,
            string weaponId,
            bool isZoneDamage = false)
        {
            Amount = amount;
            HitZone = hitZone;
            HitPoint = hitPoint;
            HitNormal = hitNormal;
            Direction = direction;
            Attacker = attacker;
            WeaponId = weaponId;
            IsZoneDamage = isZoneDamage;
        }
    }

    public readonly struct SoundEvent
    {
        public readonly SoundType Type;
        public readonly Vector3 Origin;
        public readonly float Radius;
        public readonly Transform Source;

        public SoundEvent(SoundType type, Vector3 origin, float radius, Transform source)
        {
            Type = type;
            Origin = origin;
            Radius = radius;
            Source = source;
        }
    }

    public interface IDamageable
    {
        bool IsAlive { get; }
        float CurrentHealth { get; }
        float MaxHealth { get; }
        Transform ActorTransform { get; }
        void ApplyDamage(DamageInfo info);
    }

    /// <summary>
    /// Lightweight zero-allocation event hub connecting combat, AI, zone, drop plane, and audio/UI.
    /// </summary>
    public static class GameEvents
    {
        public static event Action<SoundEvent> OnSoundEmitted;
        public static event Action<Vector3, float, int> OnZoneUpdated;
        public static event Action<Transform, Transform, string> OnActorEliminated;
        public static event Action<IDamageable, DamageInfo> OnHitConfirmed;
        public static event Action<Transform> OnPlayerLanded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            OnSoundEmitted = null;
            OnZoneUpdated = null;
            OnActorEliminated = null;
            OnHitConfirmed = null;
            OnPlayerLanded = null;
        }

        public static void RaiseSound(SoundEvent evt) => OnSoundEmitted?.Invoke(evt);

        public static void RaiseZoneUpdated(Vector3 center, float currentRadius, int phaseIndex)
            => OnZoneUpdated?.Invoke(center, currentRadius, phaseIndex);

        public static void RaiseActorEliminated(Transform victim, Transform killer, string weaponId)
            => OnActorEliminated?.Invoke(victim, killer, weaponId);

        public static void RaiseHitConfirmed(IDamageable target, DamageInfo info)
            => OnHitConfirmed?.Invoke(target, info);

        public static void RaisePlayerLanded(Transform player) => OnPlayerLanded?.Invoke(player);
    }
}
