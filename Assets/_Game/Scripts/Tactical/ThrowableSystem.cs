using UnityEngine;
using TacticalBR.Core;

namespace TacticalBR.Tactical
{
    public enum ThrowableType
    {
        FragGrenade = 0,
        Molotov = 1,
        SmokeGrenade = 2
    }

    /// <summary>
    /// Handles Frag Grenade (fuse + blast + shockwave), Molotov (lingering fire DoT),
    /// and Smoke Grenade (volumetric smoke screen) using pooled ProceduralVFXManager events.
    /// </summary>
    public sealed class ThrowableSystem : MonoBehaviour
    {
        [Header("Throw Setup")]
        [SerializeField] private Transform throwOrigin;
        [SerializeField] private float throwSpeed = 19f;
        [SerializeField] private float fragRadius = 10f;
        [SerializeField] private float fragDamage = 125f;
        [SerializeField] private float molotovDuration = 6f;
        [SerializeField] private float molotovDps = 22f;
        [SerializeField] private LayerMask targetMask = ~0;

        private readonly Collider[] _buffer = new Collider[24];
        private bool _active;
        private ThrowableType _activeType;
        private Vector3 _effectCenter;
        private float _effectTimer;
        private float _tickTimer;

        public void Throw(ThrowableType type)
        {
            Vector3 origin = throwOrigin != null ? throwOrigin.position : transform.position + Vector3.up * 1.4f;
            Vector3 fwd = throwOrigin != null ? throwOrigin.forward : transform.forward;
            Vector3 landing = origin + fwd * (throwSpeed * 0.85f);

            if (Physics.Raycast(landing + Vector3.up * 12f, Vector3.down, out RaycastHit hit, 35f, ~0, QueryTriggerInteraction.Ignore))
                landing = hit.point;
            else
                landing.y = transform.position.y;

            _active = true;
            _activeType = type;
            _effectCenter = landing;
            _tickTimer = 0f;

            switch (type)
            {
                case ThrowableType.FragGrenade:
                    _effectTimer = 2.0f;
                    GameEvents.RaiseSound(new SoundEvent(SoundType.Reload, origin, 18f, transform.root));
                    break;
                case ThrowableType.Molotov:
                    _effectTimer = molotovDuration;
                    GameEvents.RaiseSound(new SoundEvent(SoundType.GlooShatter, landing, 35f, transform.root));
                    break;
                case ThrowableType.SmokeGrenade:
                    _effectTimer = 8.0f;
                    GameEvents.RaiseSound(new SoundEvent(SoundType.GlooDeploy, landing, 24f, transform.root));
                    break;
            }
        }

        private void Update()
        {
            if (!_active) return;
            float dt = Time.deltaTime;
            _effectTimer -= dt;
            _tickTimer -= dt;

            if (_activeType == ThrowableType.FragGrenade)
            {
                if (_effectTimer <= 0f)
                {
                    _active = false;
                    DetonateFrag(_effectCenter);
                }
            }
            else if (_activeType == ThrowableType.Molotov)
            {
                if (_tickTimer <= 0f)
                {
                    _tickTimer = 0.5f;
                    GameEvents.RaiseVfx(new VfxEvent(VfxType.FireZone, _effectCenter, _effectCenter, Vector3.up, 1.3f));
                    ApplyRadialDamage(_effectCenter, 5.2f, molotovDps * 0.5f, "molotov");
                }
                if (_effectTimer <= 0f) _active = false;
            }
            else if (_activeType == ThrowableType.SmokeGrenade)
            {
                if (_tickTimer <= 0f)
                {
                    _tickTimer = 0.65f;
                    GameEvents.RaiseVfx(new VfxEvent(VfxType.SmokeScreen, _effectCenter, _effectCenter, Vector3.up, 1.4f));
                }
                if (_effectTimer <= 0f) _active = false;
            }
        }

        private void DetonateFrag(Vector3 center)
        {
            GameEvents.RaiseVfx(new VfxEvent(VfxType.Explosion, center, center, Vector3.up, 1.4f));
            GameEvents.RaiseVfx(new VfxEvent(VfxType.Shockwave, center, center, Vector3.up, 1.6f));
            GameEvents.RaiseSound(new SoundEvent(SoundType.Explosion, center, 150f, transform.root));
            ApplyRadialDamage(center, fragRadius, fragDamage, "frag_grenade");
        }

        private void ApplyRadialDamage(Vector3 center, float radius, float maxDamage, string weaponId)
        {
            int count = Physics.OverlapSphereNonAlloc(center, radius, _buffer, targetMask);
            for (int i = 0; i < count; i++)
            {
                Collider col = _buffer[i];
                if (col == null) continue;
                IDamageable d = col.GetComponentInParent<IDamageable>();
                if (d == null || !d.IsAlive) continue;

                float dist = Vector3.Distance(center, d.ActorTransform.position);
                float falloff = Mathf.Clamp01(1f - (dist / radius) * 0.65f);
                Vector3 dir = (d.ActorTransform.position - center).normalized;
                d.ApplyDamage(new DamageInfo(maxDamage * falloff, HitZone.Body, d.ActorTransform.position, Vector3.up, dir, transform.root, weaponId));
            }
        }
    }
}
