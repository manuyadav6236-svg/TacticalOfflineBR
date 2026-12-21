using System;
using System.Collections.Generic;
using UnityEngine;
using TacticalBR.Core;

namespace TacticalBR.Match
{
    [Serializable]
    public struct ZonePhaseConfig
    {
        public float waitSeconds;
        public float shrinkSeconds;
        public float targetRadius;
        public float damagePerSecond;
    }

    public enum ZoneStage { Waiting, Shrinking, FinalHold }

    /// <summary>
    /// Multi-phase shrinking Safe Zone (Blue Zone) for 2x2 km Battle Royale matches.
    /// Broadcasts updates via GameEvents so Bot AI, Minimap, and HUD stay synchronized.
    /// </summary>
    public sealed class ZoneController : MonoBehaviour
    {
        [Header("Initial Circle (2x2 km Default)")]
        [SerializeField] private Vector3 mapCenter = Vector3.zero;
        [SerializeField] private float initialRadius = 1100f;
        [SerializeField] private bool autoStartOnStart = true;

        [Header("Phases (Fast 10-15 Min Match Pacing)")]
        [SerializeField] private ZonePhaseConfig[] phases =
        {
            new ZonePhaseConfig { waitSeconds = 75f, shrinkSeconds = 60f, targetRadius = 620f, damagePerSecond = 2f },
            new ZonePhaseConfig { waitSeconds = 60f, shrinkSeconds = 45f, targetRadius = 340f, damagePerSecond = 4f },
            new ZonePhaseConfig { waitSeconds = 45f, shrinkSeconds = 40f, targetRadius = 170f, damagePerSecond = 8f },
            new ZonePhaseConfig { waitSeconds = 35f, shrinkSeconds = 30f, targetRadius = 70f,  damagePerSecond = 14f },
            new ZonePhaseConfig { waitSeconds = 25f, shrinkSeconds = 25f, targetRadius = 12f,  damagePerSecond = 22f }
        };

        [Header("Damage & Visuals")]
        [SerializeField] private float damageTickInterval = 1.0f;
        [SerializeField] private Transform zoneCylinderVisual;
        [SerializeField] private float cylinderHeight = 260f;

        private readonly List<IDamageable> _trackedActors = new List<IDamageable>(104);

        private Vector3 _currentCenter;
        private float _currentRadius;
        private Vector3 _startCenter;
        private float _startRadius;
        private Vector3 _nextCenter;
        private float _nextRadius;

        private int _phaseIndex = -1;
        private ZoneStage _stage = ZoneStage.Waiting;
        private float _stageTimer;
        private float _damageTickTimer;
        private bool _running;

        public Vector3 CurrentCenter => _currentCenter;
        public float CurrentRadius => _currentRadius;
        public Vector3 NextCenter => _nextCenter;
        public float NextRadius => _nextRadius;
        public int CurrentPhaseIndex => _phaseIndex;
        public ZoneStage Stage => _stage;
        public float StageTimeRemaining => Mathf.Max(0f, _stageTimer);

        public event Action<int, ZoneStage, float> OnStageChanged;

        private void Start()
        {
            _currentCenter = mapCenter;
            _currentRadius = initialRadius;
            UpdateVisualTransform();

            if (autoStartOnStart)
                BeginMatchZones();
        }

        public void RegisterActor(IDamageable actor)
        {
            if (actor != null && !_trackedActors.Contains(actor))
                _trackedActors.Add(actor);
        }

        public void UnregisterActor(IDamageable actor)
        {
            if (actor != null) _trackedActors.Remove(actor);
        }

        public void BeginMatchZones()
        {
            if (phases == null || phases.Length == 0) return;
            _currentCenter = mapCenter;
            _currentRadius = initialRadius;
            _running = true;
            AdvanceToNextPhase();
        }

        public bool IsOutsideSafeZone(Vector3 worldPos)
        {
            float dx = worldPos.x - _currentCenter.x;
            float dz = worldPos.z - _currentCenter.z;
            return (dx * dx + dz * dz) > (_currentRadius * _currentRadius);
        }

        private void Update()
        {
            if (!_running) return;

            float dt = Time.deltaTime;
            _stageTimer -= dt;

            if (_stage == ZoneStage.Waiting)
            {
                if (_stageTimer <= 0f)
                {
                    _stage = ZoneStage.Shrinking;
                    _stageTimer = Mathf.Max(0.1f, phases[_phaseIndex].shrinkSeconds);
                    OnStageChanged?.Invoke(_phaseIndex, _stage, _stageTimer);
                }
            }
            else if (_stage == ZoneStage.Shrinking)
            {
                float shrinkLen = Mathf.Max(0.1f, phases[_phaseIndex].shrinkSeconds);
                float t = 1f - Mathf.Clamp01(_stageTimer / shrinkLen);
                _currentCenter = Vector3.Lerp(_startCenter, _nextCenter, t);
                _currentRadius = Mathf.Lerp(_startRadius, _nextRadius, t);
                UpdateVisualTransform();
                GameEvents.RaiseZoneUpdated(_currentCenter, _currentRadius, _phaseIndex);

                if (_stageTimer <= 0f)
                {
                    AdvanceToNextPhase();
                }
            }

            TickZoneDamage(dt);
        }

        private void AdvanceToNextPhase()
        {
            _phaseIndex++;
            if (_phaseIndex >= phases.Length)
            {
                _phaseIndex = phases.Length - 1;
                _stage = ZoneStage.FinalHold;
                _stageTimer = 0f;
                GameEvents.RaiseZoneUpdated(_currentCenter, _currentRadius, _phaseIndex);
                OnStageChanged?.Invoke(_phaseIndex, _stage, 0f);
                return;
            }

            _startCenter = _currentCenter;
            _startRadius = _currentRadius;
            _nextRadius = Mathf.Min(_currentRadius, phases[_phaseIndex].targetRadius);

            float maxOffset = Mathf.Max(0f, _startRadius - _nextRadius);
            Vector2 randomShift = UnityEngine.Random.insideUnitCircle * maxOffset;
            _nextCenter = _startCenter + new Vector3(randomShift.x, 0f, randomShift.y);

            _stage = ZoneStage.Waiting;
            _stageTimer = Mathf.Max(0.1f, phases[_phaseIndex].waitSeconds);

            GameEvents.RaiseZoneUpdated(_nextCenter, _nextRadius, _phaseIndex);
            OnStageChanged?.Invoke(_phaseIndex, _stage, _stageTimer);
        }

        private void TickZoneDamage(float dt)
        {
            _damageTickTimer += dt;
            if (_damageTickTimer < damageTickInterval) return;
            _damageTickTimer = 0f;

            if (_phaseIndex < 0 || phases == null || phases.Length == 0) return;
            float dmg = phases[_phaseIndex].damagePerSecond * damageTickInterval;

            for (int i = _trackedActors.Count - 1; i >= 0; i--)
            {
                IDamageable actor = _trackedActors[i];
                if (actor == null || actor.ActorTransform == null || !actor.IsAlive)
                {
                    _trackedActors.RemoveAt(i);
                    continue;
                }

                Vector3 pos = actor.ActorTransform.position;
                if (IsOutsideSafeZone(pos))
                {
                    actor.ApplyDamage(new DamageInfo(
                        dmg,
                        HitZone.Body,
                        pos,
                        Vector3.up,
                        Vector3.down,
                        null,
                        "blue_zone",
                        isZoneDamage: true));
                }
            }
        }

        private void UpdateVisualTransform()
        {
            if (zoneCylinderVisual == null) return;
            float diameter = _currentRadius * 2f;
            zoneCylinderVisual.position = new Vector3(_currentCenter.x, mapCenter.y, _currentCenter.z);
            zoneCylinderVisual.localScale = new Vector3(diameter, cylinderHeight, diameter);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.15f, 0.65f, 1f, 0.85f);
            Vector3 c = Application.isPlaying ? _currentCenter : mapCenter;
            float r = Application.isPlaying ? _currentRadius : initialRadius;
            Gizmos.DrawWireSphere(c, r);

            if (Application.isPlaying)
            {
                Gizmos.color = Color.white;
                Gizmos.DrawWireSphere(_nextCenter, _nextRadius);
            }
        }
    }
}
