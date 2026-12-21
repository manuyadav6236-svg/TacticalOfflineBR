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
        Reload = 5,
        EmptyClick = 6,
        GlooDeploy = 7,
        GlooShatter = 8,
        TireScreech = 9,
        UiClick = 10,
        AirstrikeSiren = 11,
        VehicleCrash = 12
    }

    public enum VfxType
    {
        MuzzleFlash = 0,
        Tracer = 1,
        ShellEject = 2,
        ImpactSpark = 3,
        HeadshotBurst = 4,
        GlooSpawn = 5,
        GlooHit = 6,
        GlooShatter = 7,
        Explosion = 8,
        VehicleSmoke = 9,
        BulletHoleDecal = 10,
        HitMist = 11,
        Shockwave = 12,
        RedSmoke = 13,
        FireZone = 14,
        SmokeScreen = 15,
        VehicleFire = 16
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
        public readonly string Tag;

        public SoundEvent(SoundType type, Vector3 origin, float radius, Transform source, string tag = "")
        {
            Type = type;
            Origin = origin;
            Radius = radius;
            Source = source;
            Tag = tag ?? string.Empty;
        }
    }

    public readonly struct VfxEvent
    {
        public readonly VfxType Type;
        public readonly Vector3 StartPosition;
        public readonly Vector3 EndPosition;
        public readonly Vector3 Normal;
        public readonly float Scale;

        public VfxEvent(VfxType type, Vector3 startPosition, Vector3 endPosition, Vector3 normal, float scale = 1f)
        {
            Type = type;
            StartPosition = startPosition;
            EndPosition = endPosition;
            Normal = normal;
            Scale = scale;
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
    /// Lightweight zero-allocation event hub connecting combat, AI, VFX, vehicles, zone, drop plane, and audio/UI.
    /// </summary>
    public static class GameEvents
    {
        public static event Action<SoundEvent> OnSoundEmitted;
        public static event Action<VfxEvent> OnVfxEmitted;
        public static event Action<Vector3, float, int> OnZoneUpdated;
        public static event Action<Transform, Transform, string> OnActorEliminated;
        public static event Action<IDamageable, DamageInfo> OnHitConfirmed;
        public static event Action<Transform> OnPlayerLanded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            OnSoundEmitted = null;
            OnVfxEmitted = null;
            OnZoneUpdated = null;
            OnActorEliminated = null;
            OnHitConfirmed = null;
            OnPlayerLanded = null;
        }

        public static void RaiseSound(SoundEvent evt) => OnSoundEmitted?.Invoke(evt);

        public static void RaiseVfx(VfxEvent evt) => OnVfxEmitted?.Invoke(evt);

        public static void RaiseZoneUpdated(Vector3 center, float currentRadius, int phaseIndex)
            => OnZoneUpdated?.Invoke(center, currentRadius, phaseIndex);

        public static void RaiseActorEliminated(Transform victim, Transform killer, string weaponId)
            => OnActorEliminated?.Invoke(victim, killer, weaponId);

        public static void RaiseHitConfirmed(IDamageable target, DamageInfo info)
            => OnHitConfirmed?.Invoke(target, info);

        public static void RaisePlayerLanded(Transform player) => OnPlayerLanded?.Invoke(player);
    }
}
