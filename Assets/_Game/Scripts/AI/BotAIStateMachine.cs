using UnityEngine;
using UnityEngine.AI;
using TacticalBR.Combat;
using TacticalBR.Core;
using TacticalBR.Player;

namespace TacticalBR.AI
{
    public enum BotDifficulty { Rookie, Tactical, Veteran, Nightmare }
    public enum BotState { Skydive, Loot, RotateToZone, Engage, TakeCoverAndHeal, ReviveTeammate }

    [System.Serializable]
    public struct BotDifficultyProfile
    {
        public float aimReactionTime;
        public float aimSpreadDegrees;
        public float detectRange;
        public float hearGunshotRange;
        public float healThresholdHp;
        public bool canFlank;
        public bool canDeployGlooShield;
        public bool canUseGrenades;
    }

    /// <summary>
    /// 4-Tier Offline Bot AI State Machine connected to PlayerVitals, WeaponSystem, and GameEvents.
    /// Automatically reacts to gunshots/footsteps and shrinking Safe Zone updates with zero-GC vision scans.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(PlayerVitals))]
    public sealed class BotAIStateMachine : MonoBehaviour
    {
        [Header("AI Profile")]
        [SerializeField] private BotDifficulty difficulty = BotDifficulty.Tactical;
        [SerializeField] private LayerMask targetMask = ~0;
        [SerializeField] private LayerMask obstructionMask = ~0;
        [SerializeField] private WeaponSystem weaponSystem;

        [Header("Tactical Options")]
        [SerializeField] private float botDamagePerBullet = 16f;
        [SerializeField] private GameObject optionalGlooShieldPrefab;

        // Pre-allocated buffer => zero GC during AI vision scans
        private readonly Collider[] _visionBuffer = new Collider[12];

        private NavMeshAgent _agent;
        private PlayerVitals _vitals;
        private BotDifficultyProfile _profile;
        private BotState _state = BotState.Loot;
        private Transform _currentTarget;
        private Vector3 _lastKnownTargetPos;
        private Vector3 _safeZoneCenter;
        private float _safeZoneRadius = 900f;

        private int _medkits = 2;
        private float _healTimer;
        private float _fireTimer;
        private float _reactionTimer;
        private float _nextThinkTime;
        private float _thinkInterval = 0.15f;
        private bool _hasPrimaryWeapon;

        public BotState CurrentState => _state;
        public BotDifficulty Difficulty => difficulty;
        public PlayerVitals Vitals => _vitals;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _vitals = GetComponent<PlayerVitals>();
            if (weaponSystem == null)
                weaponSystem = GetComponentInChildren<WeaponSystem>();

            ApplyDifficultyProfile(difficulty);
        }

        private void OnEnable()
        {
            GameEvents.OnSoundEmitted += HandleSoundEmitted;
            GameEvents.OnZoneUpdated += HandleZoneUpdated;
        }

        private void OnDisable()
        {
            GameEvents.OnSoundEmitted -= HandleSoundEmitted;
            GameEvents.OnZoneUpdated -= HandleZoneUpdated;
        }

        public void ApplyDifficultyProfile(BotDifficulty tier)
        {
            difficulty = tier;
            _profile = tier switch
            {
                BotDifficulty.Rookie => new BotDifficultyProfile
                {
                    aimReactionTime = 0.90f, aimSpreadDegrees = 10.5f, detectRange = 42f,
                    hearGunshotRange = 60f, healThresholdHp = 35f
                },
                BotDifficulty.Tactical => new BotDifficultyProfile
                {
                    aimReactionTime = 0.48f, aimSpreadDegrees = 5.2f, detectRange = 65f,
                    hearGunshotRange = 100f, healThresholdHp = 50f, canDeployGlooShield = true
                },
                BotDifficulty.Veteran => new BotDifficultyProfile
                {
                    aimReactionTime = 0.28f, aimSpreadDegrees = 2.8f, detectRange = 85f,
                    hearGunshotRange = 140f, healThresholdHp = 60f, canFlank = true,
                    canDeployGlooShield = true, canUseGrenades = true
                },
                _ => new BotDifficultyProfile
                {
                    aimReactionTime = 0.15f, aimSpreadDegrees = 1.4f, detectRange = 105f,
                    hearGunshotRange = 180f, healThresholdHp = 68f, canFlank = true,
                    canDeployGlooShield = true, canUseGrenades = true
                }
            };
        }

        public void SetZoneInfo(Vector3 center, float radius)
        {
            _safeZoneCenter = center;
            _safeZoneRadius = radius;
        }

        public void SetThinkLod(bool isNearPlayer)
        {
            _thinkInterval = isNearPlayer ? 0.12f : 0.80f;
        }

        private void HandleZoneUpdated(Vector3 center, float radius, int phaseIndex)
        {
            _safeZoneCenter = center;
            _safeZoneRadius = radius;
        }

        private void HandleSoundEmitted(SoundEvent evt)
        {
            if (!_vitals.IsAlive || evt.Source == null || evt.Source.root == transform.root) return;
            if (evt.Type != SoundType.Gunshot && evt.Type != SoundType.Footstep && evt.Type != SoundType.Explosion)
                return;

            float effectiveRange = Mathf.Min(evt.Radius, _profile.hearGunshotRange);
            if (Vector3.Distance(transform.position, evt.Origin) <= effectiveRange)
            {
                _lastKnownTargetPos = evt.Origin;
                if (_currentTarget == null)
                {
                    _currentTarget = evt.Source;
                    _state = _vitals.CurrentHealth < _profile.healThresholdHp
                        ? BotState.TakeCoverAndHeal
                        : BotState.Engage;
                }
            }
        }

        private void Update()
        {
            if (!_vitals.IsAlive || Time.time < _nextThinkTime) return;
            _nextThinkTime = Time.time + _thinkInterval;

            bool outsideZone = Vector3.Distance(transform.position, _safeZoneCenter) > _safeZoneRadius * 0.90f;
            if (outsideZone && _state != BotState.TakeCoverAndHeal)
                _state = BotState.RotateToZone;

            switch (_state)
            {
                case BotState.Skydive:
                    _state = BotState.Loot;
                    break;
                case BotState.Loot:
                    TickLoot();
                    break;
                case BotState.RotateToZone:
                    TickRotateToZone();
                    break;
                case BotState.Engage:
                    TickEngage();
                    break;
                case BotState.TakeCoverAndHeal:
                    TickCoverAndHeal();
                    break;
                case BotState.ReviveTeammate:
                    _state = BotState.Loot;
                    break;
            }
        }

        private void TickLoot()
        {
            if (ScanForEnemy())
            {
                _state = BotState.Engage;
                return;
            }

            if (!_agent.hasPath || _agent.remainingDistance < 1.5f)
            {
                Vector3 wander = transform.position + Random.insideUnitSphere * 20f;
                wander.y = transform.position.y;
                if (NavMesh.SamplePosition(wander, out NavMeshHit hit, 12f, NavMesh.AllAreas))
                    _agent.SetDestination(hit.position);
            }

            if (!_hasPrimaryWeapon) _hasPrimaryWeapon = true;
        }

        private void TickRotateToZone()
        {
            Vector3 randomInner = _safeZoneCenter +
                new Vector3(Random.Range(-0.4f, 0.4f), 0f, Random.Range(-0.4f, 0.4f)) * _safeZoneRadius;

            if (!_agent.hasPath || _agent.remainingDistance < 3f)
            {
                if (NavMesh.SamplePosition(randomInner, out NavMeshHit hit, 25f, NavMesh.AllAreas))
                    _agent.SetDestination(hit.position);
            }

            if (Vector3.Distance(transform.position, _safeZoneCenter) < _safeZoneRadius * 0.72f)
                _state = BotState.Loot;
        }

        private void TickEngage()
        {
            if (_vitals.CurrentHealth < _profile.healThresholdHp && _medkits > 0)
            {
                if (_profile.canDeployGlooShield) DeployCoverShield();
                SeekCoverAwayFromTarget();
                _state = BotState.TakeCoverAndHeal;
                _healTimer = 3.2f;
                return;
            }

            if (_currentTarget == null || !IsTargetAlive(_currentTarget) || !HasLineOfSight(_currentTarget))
            {
                if (!ScanForEnemy())
                {
                    if (NavMesh.SamplePosition(_lastKnownTargetPos, out NavMeshHit hit, 6f, NavMesh.AllAreas))
                        _agent.SetDestination(hit.position);

                    if (Vector3.Distance(transform.position, _lastKnownTargetPos) < 3f)
                        _state = BotState.RotateToZone;
                    return;
                }
            }

            _lastKnownTargetPos = _currentTarget.position;
            Vector3 toTarget = _currentTarget.position - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.1f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toTarget), 0.35f);

            if (_profile.canFlank && (!_agent.hasPath || _agent.remainingDistance < 1.2f))
            {
                Vector3 flank = _currentTarget.position +
                    Vector3.Cross(Vector3.up, toTarget.normalized) * Random.Range(-9f, 9f);
                if (NavMesh.SamplePosition(flank, out NavMeshHit hit, 8f, NavMesh.AllAreas))
                    _agent.SetDestination(hit.position);
            }

            _reactionTimer += _thinkInterval;
            _fireTimer -= _thinkInterval;
            if (_reactionTimer >= _profile.aimReactionTime && _fireTimer <= 0f)
            {
                FireBurstAtTarget(_currentTarget.position);
                _fireTimer = Random.Range(0.28f, 0.55f);
            }
        }

        private void TickCoverAndHeal()
        {
            _agent.isStopped = true;
            _healTimer -= _thinkInterval;
            if (_healTimer <= 0f)
            {
                _vitals.Heal(75f);
                _medkits--;
                _agent.isStopped = false;
                _state = _currentTarget != null ? BotState.Engage : BotState.RotateToZone;
            }
        }

        private bool ScanForEnemy()
        {
            int count = Physics.OverlapSphereNonAlloc(transform.position, _profile.detectRange, _visionBuffer, targetMask);
            for (int i = 0; i < count; i++)
            {
                Collider col = _visionBuffer[i];
                if (col == null || col.transform.root == transform.root) continue;

                IDamageable damageable = col.GetComponentInParent<IDamageable>();
                if (damageable == null || !damageable.IsAlive) continue;

                if (HasLineOfSight(damageable.ActorTransform))
                {
                    _currentTarget = damageable.ActorTransform;
                    _reactionTimer = 0f;
                    return true;
                }
            }
            return false;
        }

        private bool IsTargetAlive(Transform t)
        {
            IDamageable d = t.GetComponentInParent<IDamageable>();
            return d != null && d.IsAlive;
        }

        private bool HasLineOfSight(Transform t)
        {
            Vector3 origin = transform.position + Vector3.up * 1.5f;
            Vector3 end = t.position + Vector3.up * 1.2f;
            if (Physics.Linecast(origin, end, out RaycastHit hit, obstructionMask, QueryTriggerInteraction.Ignore))
                return hit.transform.root == t.root;
            return true;
        }

        private void FireBurstAtTarget(Vector3 targetPos)
        {
            Vector3 origin = transform.position + Vector3.up * 1.45f;
            Vector3 dir = (targetPos + Vector3.up * 1.1f) - origin;
            dir = Quaternion.Euler(
                Random.Range(-_profile.aimSpreadDegrees, _profile.aimSpreadDegrees),
                Random.Range(-_profile.aimSpreadDegrees, _profile.aimSpreadDegrees),
                0f) * dir.normalized;

            if (weaponSystem != null)
            {
                weaponSystem.FireExternalRay(origin, dir, transform.root, botDamagePerBullet);
            }
            else
            {
                Debug.DrawRay(origin, dir * 25f, Color.red, 0.15f);
            }
        }

        private void DeployCoverShield()
        {
            if (optionalGlooShieldPrefab == null || _currentTarget == null) return;
            Vector3 towardThreat = (_currentTarget.position - transform.position).normalized;
            towardThreat.y = 0f;
            Vector3 spawnPos = transform.position + towardThreat * 2.2f;
            Instantiate(optionalGlooShieldPrefab, spawnPos, Quaternion.LookRotation(towardThreat));
            GameEvents.RaiseVfx(new VfxEvent(VfxType.GlooSpawn, spawnPos + Vector3.up * 0.6f, spawnPos, Vector3.up));
            GameEvents.RaiseSound(new SoundEvent(SoundType.GlooDeploy, spawnPos, 24f, transform));
        }

        private void SeekCoverAwayFromTarget()
        {
            if (_currentTarget == null) return;
            Vector3 away = (transform.position - _currentTarget.position).normalized;
            away.y = 0f;
            Vector3 lateral = Vector3.Cross(Vector3.up, away) * (Random.value < 0.5f ? -1f : 1f);
            Vector3 desired = transform.position + (away * 6f) + (lateral * 4f);
            if (NavMesh.SamplePosition(desired, out NavMeshHit hit, 10f, NavMesh.AllAreas))
                _agent.SetDestination(hit.position);
        }
    }
}
