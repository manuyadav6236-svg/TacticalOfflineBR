using System;
using UnityEngine;
using TacticalBR.Core;
using TacticalBR.Player;

namespace TacticalBR.Combat
{
    /// <summary>
    /// Hybrid ballistics WeaponSystem: crisp hitscan close-range + simulated bullet drop beyond instantHitRange.
    /// Zero-GC projectile buffer, Gunsmith stats binding, RecoilPatternSolver, and shared Bot/Player fire path.
    /// </summary>
    [RequireComponent(typeof(GunsmithBuilder))]
    public sealed class WeaponSystem : MonoBehaviour
    {
        private struct ActiveProjectile
        {
            public bool active;
            public Vector3 position;
            public Vector3 velocity;
            public float distanceTraveled;
            public float maxRange;
            public float gravityScale;
            public float baseDamage;
            public float headshotMult;
            public float limbMult;
            public Transform attacker;
            public string weaponId;
        }

        [Header("References")]
        [SerializeField] private Transform aimCameraTransform;
        [SerializeField] private Camera aimCamera;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private PlayerMovementController movementController;
        [SerializeField] private LayerMask hitMask = ~0;

        [Header("Ammo & Simulation")]
        [SerializeField] private int startingReserveAmmo = 120;
        [SerializeField] private float defaultHipFov = 68f;
        [SerializeField] private int maxActiveProjectiles = 48;

        private GunsmithBuilder _gunsmith;
        private readonly RecoilPatternSolver _recoil = new RecoilPatternSolver();
        private ActiveProjectile[] _projectiles;

        private ComputedWeaponStats _stats;
        private FireMode _currentFireMode = FireMode.Auto;
        private int _currentAmmoInMag;
        private int _reserveAmmo;
        private bool _isReloading;
        private float _reloadTimer;
        private float _nextFireTime;
        private bool _isAds;
        private int _burstRemaining;
        private float _burstTimer;
        private bool _fireHeld;
        private bool _fireJustPressed;
        private float _externalAdsSpeedMultiplier = 1f;

        public ComputedWeaponStats Stats => _stats;
        public RecoilPatternSolver Recoil => _recoil;
        public FireMode CurrentFireMode => _currentFireMode;
        public int CurrentAmmoInMag => _currentAmmoInMag;
        public int ReserveAmmo => _reserveAmmo;
        public bool IsReloading => _isReloading;
        public bool IsAds => _isAds;
        public bool IsSuppressed => _stats.isSuppressed;

        public void SetExternalAdsSpeedMultiplier(float multiplier)
        {
            _externalAdsSpeedMultiplier = Mathf.Clamp(multiplier, 0.5f, 1.8f);
        }

        public event Action<int, int> OnAmmoChanged;
        public event Action<Vector2> OnCameraRecoilKick;
        public event Action<bool> OnReloadStateChanged;
        public event Action<FireMode> OnFireModeChanged;

        private void Awake()
        {
            _gunsmith = GetComponent<GunsmithBuilder>();
            _projectiles = new ActiveProjectile[Mathf.Max(8, maxActiveProjectiles)];
            _reserveAmmo = startingReserveAmmo;

            if (movementController == null)
                movementController = GetComponentInParent<PlayerMovementController>();

            _gunsmith.OnStatsRebuilt += HandleStatsRebuilt;
            if (_gunsmith.BaseWeapon != null)
            {
                HandleStatsRebuilt(_gunsmith.CurrentStats);
            }
        }

        private void OnDestroy()
        {
            if (_gunsmith != null)
                _gunsmith.OnStatsRebuilt -= HandleStatsRebuilt;
        }

        private void HandleStatsRebuilt(ComputedWeaponStats newStats)
        {
            bool weaponChanged = _stats.weaponId != newStats.weaponId;
            _stats = newStats;

            if (weaponChanged && _gunsmith.BaseWeapon != null)
            {
                _currentFireMode = _gunsmith.BaseWeapon.defaultFireMode;
                _currentAmmoInMag = newStats.magazineSize;
                _isReloading = false;
                _recoil.ResetPattern();
                OnFireModeChanged?.Invoke(_currentFireMode);
            }
            else
            {
                _currentAmmoInMag = Mathf.Min(_currentAmmoInMag, newStats.magazineSize);
            }

            OnAmmoChanged?.Invoke(_currentAmmoInMag, _reserveAmmo);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float recovery = _gunsmith.BaseWeapon != null ? _gunsmith.BaseWeapon.recoilRecoverySpeed : 12f;
            _recoil.TickRecovery(dt, recovery);

            UpdateReload(dt);
            UpdateAdsFov(dt);
            UpdateBurstFire(dt);
            UpdateContinuousFire();
            SimulateProjectiles(dt);

            _fireJustPressed = false;
        }

        #region Public Player Input Hooks
        public void SetFireTriggerHeld(bool held)
        {
            if (held && !_fireHeld) _fireJustPressed = true;
            _fireHeld = held;
        }

        public void SetAdsState(bool ads)
        {
            _isAds = ads;
        }

        public void ToggleFireMode()
        {
            _currentFireMode = _currentFireMode switch
            {
                FireMode.Auto => FireMode.Burst,
                FireMode.Burst => FireMode.Single,
                _ => FireMode.Auto
            };
            OnFireModeChanged?.Invoke(_currentFireMode);
        }

        public void RequestReload()
        {
            if (_isReloading || _reserveAmmo <= 0 || _currentAmmoInMag >= _stats.magazineSize) return;
            _isReloading = true;
            _reloadTimer = _stats.reloadTime;
            _burstRemaining = 0;
            OnReloadStateChanged?.Invoke(true);

            if (audioSource != null && _gunsmith.BaseWeapon != null && _gunsmith.BaseWeapon.reloadClip != null)
                audioSource.PlayOneShot(_gunsmith.BaseWeapon.reloadClip);

            GameEvents.RaiseSound(new SoundEvent(SoundType.Reload, transform.position, 14f, transform.root));
        }

        public void CancelReload()
        {
            if (!_isReloading) return;
            _isReloading = false;
            _reloadTimer = 0f;
            OnReloadStateChanged?.Invoke(false);
        }

        public void AddReserveAmmo(int amount)
        {
            if (amount <= 0) return;
            _reserveAmmo += amount;
            OnAmmoChanged?.Invoke(_currentAmmoInMag, _reserveAmmo);
        }

        public void EquipWeapon(WeaponDataSO newWeapon, AttachmentDataSO[] attachments = null)
        {
            _gunsmith.SetBaseWeapon(newWeapon, attachments);
        }
        #endregion

        /// <summary>
        /// Shared fire entry point for BotAIStateMachine so bots use the exact same damage & sound pipeline.
        /// </summary>
        public void FireExternalRay(Vector3 origin, Vector3 direction, Transform attacker, float damageOverride = -1f)
        {
            float dmg = damageOverride > 0f ? damageOverride : Mathf.Max(10f, _stats.bodyDamage);
            float headMult = _stats.headshotMultiplier > 0f ? _stats.headshotMultiplier : 2f;
            float limbMult = _stats.limbMultiplier > 0f ? _stats.limbMultiplier : 0.78f;
            float range = _stats.maxRange > 0f ? _stats.maxRange : 180f;
            string weaponId = string.IsNullOrEmpty(_stats.weaponId) ? "bot_weapon" : _stats.weaponId;
            float soundRad = _stats.soundRadius > 0f ? _stats.soundRadius : 110f;

            ResolveHitscanSegment(origin, direction.normalized, range, dmg, headMult, limbMult, attacker, weaponId);
            EmitGunshotFeedback(origin, soundRad, _stats.isSuppressed, attacker);
        }

        private void UpdateReload(float dt)
        {
            if (!_isReloading) return;
            _reloadTimer -= dt;
            if (_reloadTimer <= 0f)
            {
                int needed = _stats.magazineSize - _currentAmmoInMag;
                int loaded = Mathf.Min(needed, _reserveAmmo);
                _currentAmmoInMag += loaded;
                _reserveAmmo -= loaded;
                _isReloading = false;
                OnReloadStateChanged?.Invoke(false);
                OnAmmoChanged?.Invoke(_currentAmmoInMag, _reserveAmmo);
            }
        }

        private void UpdateAdsFov(float dt)
        {
            if (aimCamera == null) return;
            float targetFov = _isAds ? _stats.adsFov : defaultHipFov;
            float blendSpeed = (_stats.adsTime > 0.01f ? (1f / _stats.adsTime) * 2.2f : 12f) * _externalAdsSpeedMultiplier;
            aimCamera.fieldOfView = Mathf.Lerp(aimCamera.fieldOfView, targetFov, dt * blendSpeed);
        }

        private void UpdateContinuousFire()
        {
            if (_gunsmith.BaseWeapon == null || aimCameraTransform == null) return;
            if (Time.time < _nextFireTime) return;

            bool wantsShot = _currentFireMode == FireMode.Auto ? _fireHeld : _fireJustPressed;
            if (!wantsShot) return;

            if (_isReloading)
            {
                // Reload cancel when player taps fire with bullets left in mag
                if (_currentAmmoInMag > 0) CancelReload();
                else return;
            }

            if (_currentAmmoInMag <= 0)
            {
                if (_reserveAmmo <= 0)
                {
                    _nextFireTime = Time.time + 0.25f;
                    GameEvents.RaiseSound(new SoundEvent(SoundType.EmptyClick, transform.position, 4f, transform.root));
                }
                else
                {
                    RequestReload();
                }
                return;
            }

            if (_currentFireMode == FireMode.Burst)
            {
                _burstRemaining = Mathf.Max(1, _gunsmith.BaseWeapon.burstCount);
                _burstTimer = 0f;
            }
            else
            {
                FireSingleShot();
            }
        }

        private void UpdateBurstFire(float dt)
        {
            if (_burstRemaining <= 0 || _gunsmith.BaseWeapon == null) return;
            _burstTimer -= dt;
            if (_burstTimer > 0f) return;

            if (_currentAmmoInMag <= 0)
            {
                _burstRemaining = 0;
                RequestReload();
                return;
            }

            FireSingleShot();
            _burstRemaining--;
            _burstTimer = _gunsmith.BaseWeapon.burstInterval;
        }

        private void FireSingleShot()
        {
            _currentAmmoInMag--;
            _nextFireTime = Time.time + _stats.SecondsPerShot;
            OnAmmoChanged?.Invoke(_currentAmmoInMag, _reserveAmmo);

            bool isCrouched = movementController != null && movementController.Posture == PostureState.Crouched;
            bool isProne = movementController != null && movementController.Posture == PostureState.Prone;
            bool isMoving = movementController != null && movementController.IsSprinting;

            Vector3 origin = aimCameraTransform.position;
            Transform attackerRoot = transform.root;

            Vector3 muzzlePos = _gunsmith.MuzzleSocket != null ? _gunsmith.MuzzleSocket.position : (origin + aimCameraTransform.forward * 0.55f);
            GameEvents.RaiseVfx(new VfxEvent(VfxType.MuzzleFlash, muzzlePos, muzzlePos, aimCameraTransform.forward, 1f));
            GameEvents.RaiseVfx(new VfxEvent(VfxType.ShellEject, muzzlePos - aimCameraTransform.forward * 0.25f, muzzlePos, aimCameraTransform.right, 1f));

            for (int p = 0; p < _stats.pelletsPerShot; p++)
            {
                float spread = _recoil.ComputeSpreadDegrees(_stats, _isAds, isCrouched, isProne, isMoving);
                Vector3 dir = ApplySpread(aimCameraTransform.forward, spread);

                // Close-range crisp hitscan (CoD feel)
                if (ResolveHitscanSegment(origin, dir, _stats.instantHitRange, _stats.bodyDamage,
                    _stats.headshotMultiplier, _stats.limbMultiplier, attackerRoot, _stats.weaponId))
                {
                    GameEvents.RaiseVfx(new VfxEvent(VfxType.Tracer, muzzlePos, origin + dir * _stats.instantHitRange, dir));
                    continue;
                }

                GameEvents.RaiseVfx(new VfxEvent(VfxType.Tracer, muzzlePos, origin + dir * Mathf.Min(85f, _stats.maxRange), dir));

                // Beyond instantHitRange, spawn zero-GC ballistic projectile with bullet drop (BGMI feel)
                SpawnProjectile(
                    origin + dir * _stats.instantHitRange,
                    dir * _stats.muzzleVelocity,
                    _stats.instantHitRange,
                    _stats.maxRange,
                    _stats.gravityDropFactor,
                    _stats.bodyDamage,
                    _stats.headshotMultiplier,
                    _stats.limbMultiplier,
                    attackerRoot,
                    _stats.weaponId);
            }

            Vector2 kick = _recoil.EvaluateShotKick(_stats, _isAds, isCrouched, isProne, isMoving);
            OnCameraRecoilKick?.Invoke(kick);

            EmitGunshotFeedback(origin, _stats.soundRadius, _stats.isSuppressed, attackerRoot);
        }

        private void EmitGunshotFeedback(Vector3 origin, float radius, bool suppressed, Transform source)
        {
            if (audioSource != null && _gunsmith.BaseWeapon != null && _gunsmith.BaseWeapon.fireClip != null)
                audioSource.PlayOneShot(_gunsmith.BaseWeapon.fireClip);

            GameEvents.RaiseSound(new SoundEvent(
                suppressed ? SoundType.SuppressedShot : SoundType.Gunshot,
                origin,
                radius,
                source,
                _stats.weaponId));
        }

        private void SpawnProjectile(
            Vector3 startPos,
            Vector3 startVel,
            float traveled,
            float maxRange,
            float gravityScale,
            float baseDamage,
            float headMult,
            float limbMult,
            Transform attacker,
            string weaponId)
        {
            for (int i = 0; i < _projectiles.Length; i++)
            {
                if (_projectiles[i].active) continue;
                _projectiles[i] = new ActiveProjectile
                {
                    active = true,
                    position = startPos,
                    velocity = startVel,
                    distanceTraveled = traveled,
                    maxRange = maxRange,
                    gravityScale = gravityScale,
                    baseDamage = baseDamage,
                    headshotMult = headMult,
                    limbMult = limbMult,
                    attacker = attacker,
                    weaponId = weaponId
                };
                return;
            }
        }

        private void SimulateProjectiles(float dt)
        {
            Vector3 gravityVec = Physics.gravity;
            for (int i = 0; i < _projectiles.Length; i++)
            {
                if (!_projectiles[i].active) continue;

                ref ActiveProjectile p = ref _projectiles[i];
                p.velocity += gravityVec * (p.gravityScale * dt);
                Vector3 step = p.velocity * dt;
                float stepDist = step.magnitude;

                if (stepDist > 0.001f)
                {
                    Vector3 dir = step / stepDist;
                    if (ResolveHitscanSegment(p.position, dir, stepDist, p.baseDamage,
                        p.headshotMult, p.limbMult, p.attacker, p.weaponId))
                    {
                        p.active = false;
                        continue;
                    }
                }

                p.position += step;
                p.distanceTraveled += stepDist;
                if (p.distanceTraveled >= p.maxRange)
                    p.active = false;
            }
        }

        private bool ResolveHitscanSegment(
            Vector3 origin,
            Vector3 direction,
            float distance,
            float baseDamage,
            float headshotMult,
            float limbMult,
            Transform attacker,
            string weaponId)
        {
            if (!Physics.Raycast(origin, direction, out RaycastHit hit, distance, hitMask, QueryTriggerInteraction.Ignore))
                return false;

            if (attacker != null && hit.transform.root == attacker.root)
                return false;

            IDamageable damageable = hit.collider.GetComponentInParent<IDamageable>();
            if (damageable != null && damageable.IsAlive)
            {
                HitZone zone = DetermineHitZone(hit.collider);
                float mult = zone switch
                {
                    HitZone.Head => headshotMult,
                    HitZone.Limb => limbMult,
                    _ => 1f
                };

                DamageInfo info = new DamageInfo(
                    baseDamage * mult,
                    zone,
                    hit.point,
                    hit.normal,
                    direction,
                    attacker,
                    weaponId);

                damageable.ApplyDamage(info);
                GameEvents.RaiseHitConfirmed(damageable, info);
            }
            else
            {
                GameEvents.RaiseVfx(new VfxEvent(VfxType.ImpactSpark, hit.point, hit.point, hit.normal));
            }

            return true;
        }

        private static HitZone DetermineHitZone(Collider col)
        {
            string colName = col.name;
            if (colName.IndexOf("Head", StringComparison.OrdinalIgnoreCase) >= 0)
                return HitZone.Head;
            if (colName.IndexOf("Arm", StringComparison.OrdinalIgnoreCase) >= 0 ||
                colName.IndexOf("Leg", StringComparison.OrdinalIgnoreCase) >= 0)
                return HitZone.Limb;
            return HitZone.Body;
        }

        private static Vector3 ApplySpread(Vector3 forward, float spreadDeg)
        {
            if (spreadDeg <= 0.001f) return forward;
            Vector2 offset = UnityEngine.Random.insideUnitCircle * spreadDeg;
            return (Quaternion.Euler(offset.y, offset.x, 0f) * forward).normalized;
        }
    }
}
