using System;
using System.Collections.Generic;
using UnityEngine;
using TacticalBR.Core;
using TacticalBR.Loot;
using TacticalBR.Player;

namespace TacticalBR.Tactical
{
    public enum ScorestreakType
    {
        UavScan = 0,
        CarePackage = 1,
        PrecisionAirstrike = 2
    }

    /// <summary>
    /// CoD: Mobile style Scorestreak controller funded by match cash (kills, survival, bonuses).
    /// Supports UAV Scan, Care Package supply drop, and Precision Airstrike.
    /// </summary>
    public sealed class ScorestreakManager : MonoBehaviour
    {
        [Header("Cash Economy")]
        [SerializeField] private int startingCash = 600;
        [SerializeField] private int cashPerKill = 300;
        [SerializeField] private int uavCost = 400;
        [SerializeField] private int carePackageCost = 750;
        [SerializeField] private int airstrikeCost = 1200;

        [Header("UAV Tuning")]
        [SerializeField] private float uavRadius = 260f;
        [SerializeField] private LayerMask targetMask = ~0;

        [Header("Care Package Tuning")]
        [SerializeField] private GameObject carePackagePrefab;
        [SerializeField] private float dropDistanceAhead = 8f;
        [SerializeField] private float dropHeight = 45f;
        [SerializeField] private float dropSpeed = 14f;

        [Header("Precision Airstrike Tuning")]
        [SerializeField] private float airstrikeMaxRange = 160f;
        [SerializeField] private float airstrikeDelaySeconds = 2.5f;
        [SerializeField] private float airstrikeRadius = 11f;
        [SerializeField] private float airstrikeDamage = 135f;

        [Header("Connected Systems")]
        [SerializeField] private Transform aimTransform;
        [SerializeField] private PlayerVitals playerVitals;
        [SerializeField] private LootSpawnerAndAutoPickup lootInventory;

        private readonly Collider[] _overlapBuffer = new Collider[32];
        private readonly List<Transform> _uavTargets = new List<Transform>(24);

        private int _currentCash;
        private bool _airstrikePending;
        private float _airstrikeTimer;
        private Vector3 _airstrikeTargetPos;

        private GameObject _fallingCrate;
        private Vector3 _crateGroundTarget;

        public int CurrentCash => _currentCash;
        public int UavCost => uavCost;
        public int CarePackageCost => carePackageCost;
        public int AirstrikeCost => airstrikeCost;

        public event Action<int> OnCashChanged;
        public event Action<ScorestreakType> OnStreakTriggered;
        public event Action<List<Transform>> OnUavTargetsDetected;
        public event Action<Vector3> OnAirstrikeWarning;
        public event Action<Vector3> OnAirstrikeDetonated;

        private void Awake()
        {
            _currentCash = startingCash;
            if (aimTransform == null) aimTransform = transform;
            if (playerVitals == null) playerVitals = GetComponentInParent<PlayerVitals>();
            if (lootInventory == null) lootInventory = GetComponentInParent<LootSpawnerAndAutoPickup>();
        }

        private void OnEnable()
        {
            GameEvents.OnActorEliminated += HandleActorEliminated;
        }

        private void OnDisable()
        {
            GameEvents.OnActorEliminated -= HandleActorEliminated;
        }

        private void HandleActorEliminated(Transform victim, Transform killer, string weaponId)
        {
            if (killer != null && killer.root == transform.root && victim != transform.root)
            {
                AddCash(cashPerKill);
            }
        }

        public void AddCash(int amount)
        {
            if (amount <= 0) return;
            _currentCash += amount;
            OnCashChanged?.Invoke(_currentCash);
        }

        // Void wrappers for direct UnityEvent / Button.onClick Inspector wiring
        public void TriggerUavFromUI() => TryCallUav();
        public void TriggerCarePackageFromUI() => TryCallCarePackage();
        public void TriggerAirstrikeFromUI() => TryCallAirstrike();

        public bool TryCallUav()
        {
            if (_currentCash < uavCost) return false;
            _currentCash -= uavCost;
            OnCashChanged?.Invoke(_currentCash);

            _uavTargets.Clear();
            int count = Physics.OverlapSphereNonAlloc(transform.position, uavRadius, _overlapBuffer, targetMask);
            for (int i = 0; i < count; i++)
            {
                Collider col = _overlapBuffer[i];
                if (col == null || col.transform.root == transform.root) continue;

                IDamageable target = col.GetComponentInParent<IDamageable>();
                if (target != null && target.IsAlive && !_uavTargets.Contains(target.ActorTransform))
                    _uavTargets.Add(target.ActorTransform);
            }

            GameEvents.RaiseSound(new SoundEvent(SoundType.Reload, transform.position, 20f, transform.root));
            OnUavTargetsDetected?.Invoke(_uavTargets);
            OnStreakTriggered?.Invoke(ScorestreakType.UavScan);
            return true;
        }

        public bool TryCallCarePackage()
        {
            if (_currentCash < carePackageCost || _fallingCrate != null) return false;
            _currentCash -= carePackageCost;
            OnCashChanged?.Invoke(_currentCash);

            Vector3 forward = aimTransform != null ? aimTransform.forward : transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) forward = transform.forward;
            forward.Normalize();

            Vector3 target = transform.position + forward * dropDistanceAhead;
            if (Physics.Raycast(target + Vector3.up * 20f, Vector3.down, out RaycastHit hit, 50f, ~0, QueryTriggerInteraction.Ignore))
                _crateGroundTarget = hit.point + Vector3.up * 0.5f;
            else
                _crateGroundTarget = target + Vector3.up * 0.5f;

            if (carePackagePrefab != null)
            {
                _fallingCrate = Instantiate(carePackagePrefab, _crateGroundTarget + Vector3.up * dropHeight, Quaternion.identity);
            }
            else
            {
                GameObject placeholder = GameObject.CreatePrimitive(PrimitiveType.Cube);
                placeholder.name = "CarePackage_Drop";
                placeholder.transform.position = _crateGroundTarget + Vector3.up * dropHeight;
                placeholder.transform.localScale = new Vector3(1.5f, 1.2f, 1.5f);
                _fallingCrate = placeholder;
            }

            OnStreakTriggered?.Invoke(ScorestreakType.CarePackage);
            return true;
        }

        public bool TryCallAirstrike()
        {
            if (_currentCash < airstrikeCost || _airstrikePending) return false;
            _currentCash -= airstrikeCost;
            OnCashChanged?.Invoke(_currentCash);

            Vector3 origin = aimTransform != null ? aimTransform.position : transform.position + Vector3.up * 1.6f;
            Vector3 dir = aimTransform != null ? aimTransform.forward : transform.forward;

            if (Physics.Raycast(origin, dir, out RaycastHit hit, airstrikeMaxRange, ~0, QueryTriggerInteraction.Ignore))
                _airstrikeTargetPos = hit.point;
            else
                _airstrikeTargetPos = origin + dir * 45f;

            _airstrikePending = true;
            _airstrikeTimer = airstrikeDelaySeconds;
            GameEvents.RaiseSound(new SoundEvent(SoundType.AirstrikeSiren, _airstrikeTargetPos, 180f, transform.root));
            OnAirstrikeWarning?.Invoke(_airstrikeTargetPos);
            OnStreakTriggered?.Invoke(ScorestreakType.PrecisionAirstrike);
            return true;
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (_fallingCrate != null)
            {
                _fallingCrate.transform.position = Vector3.MoveTowards(
                    _fallingCrate.transform.position,
                    _crateGroundTarget,
                    dropSpeed * dt);

                if (Vector3.Distance(_fallingCrate.transform.position, _crateGroundTarget) <= 0.05f)
                {
                    GameEvents.RaiseSound(new SoundEvent(SoundType.Explosion, _crateGroundTarget, 45f, transform.root));
                    // Instant tactical supply bonus on touchdown
                    if (playerVitals != null && playerVitals.VestTier < 3)
                        playerVitals.EquipArmor(false, 3);
                    if (playerVitals != null && playerVitals.HelmetTier < 3)
                        playerVitals.EquipArmor(true, 3);
                    _fallingCrate = null;
                }
            }

            if (_airstrikePending)
            {
                _airstrikeTimer -= dt;
                if (_airstrikeTimer <= 0f)
                {
                    _airstrikePending = false;
                    ExecuteAirstrikeImpact(_airstrikeTargetPos);
                }
            }
        }

        private void ExecuteAirstrikeImpact(Vector3 center)
        {
            GameEvents.RaiseVfx(new VfxEvent(VfxType.Explosion, center, center, Vector3.up, 2.0f));
            GameEvents.RaiseSound(new SoundEvent(SoundType.Explosion, center, 160f, transform.root));
            OnAirstrikeDetonated?.Invoke(center);

            int count = Physics.OverlapSphereNonAlloc(center, airstrikeRadius, _overlapBuffer, targetMask);
            for (int i = 0; i < count; i++)
            {
                Collider col = _overlapBuffer[i];
                if (col == null) continue;

                IDamageable target = col.GetComponentInParent<IDamageable>();
                if (target == null || !target.IsAlive) continue;

                float dist = Vector3.Distance(center, target.ActorTransform.position);
                float falloff = Mathf.Clamp01(1f - (dist / airstrikeRadius) * 0.65f);
                Vector3 dir = (target.ActorTransform.position - center).normalized;

                target.ApplyDamage(new DamageInfo(
                    airstrikeDamage * falloff,
                    HitZone.Body,
                    target.ActorTransform.position,
                    Vector3.up,
                    dir,
                    transform.root,
                    "precision_airstrike"));
            }
        }
    }
}
