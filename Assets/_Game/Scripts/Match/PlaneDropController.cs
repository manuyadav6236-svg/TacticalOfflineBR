using System;
using UnityEngine;
using TacticalBR.Core;
using TacticalBR.Player;

namespace TacticalBR.Match
{
    public enum DropPhase { WaitingInPlane, Skydiving, Parachuting, Landed }

    /// <summary>
    /// BGMI / Free Fire style Cargo Plane drop flow: random 2x2 km flight chord, manual/auto eject,
    /// steerable skydive curve, auto/manual parachute deploy, and clean handoff to PlayerMovementController.
    /// </summary>
    public sealed class PlaneDropController : MonoBehaviour
    {
        [Header("Cargo Plane Route")]
        [SerializeField] private Transform cargoPlaneTransform;
        [SerializeField] private Vector3 mapCenter = Vector3.zero;
        [SerializeField] private float mapHalfSize = 1000f;
        [SerializeField] private float cruiseAltitude = 260f;
        [SerializeField] private float planeSpeed = 62f;
        [SerializeField] private float dropOpenProgress = 0.12f;
        [SerializeField] private float forceEjectProgress = 0.88f;

        [Header("Player Drop Targets")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private PlayerMovementController playerMovement;
        [SerializeField] private LayerMask groundMask = ~0;

        [Header("Skydive & Parachute Tuning")]
        [SerializeField] private float skydiveFallSpeed = 38f;
        [SerializeField] private float skydiveSteerSpeed = 24f;
        [SerializeField] private float parachuteFallSpeed = 7.5f;
        [SerializeField] private float parachuteSteerSpeed = 14f;
        [SerializeField] private float autoDeployAltitude = 70f;
        [SerializeField] private float landingCheckDistance = 2.0f;

        private Vector3 _routeStart;
        private Vector3 _routeEnd;
        private float _flightDuration;
        private float _flightElapsed;
        private DropPhase _phase = DropPhase.WaitingInPlane;
        private Vector2 _steerInput;
        private float _currentAltitude;

        public DropPhase CurrentPhase => _phase;
        public float FlightProgress => _flightDuration > 0.01f ? Mathf.Clamp01(_flightElapsed / _flightDuration) : 0f;
        public bool CanEject => _phase == DropPhase.WaitingInPlane && FlightProgress >= dropOpenProgress;
        public float CurrentAltitude => _currentAltitude;

        public event Action<DropPhase> OnDropPhaseChanged;

        private void Start()
        {
            if (playerMovement == null && playerTransform != null)
                playerMovement = playerTransform.GetComponent<PlayerMovementController>();

            GenerateRandomRoute();
            StartDropSequence();
        }

        public void GenerateRandomRoute()
        {
            float entryAngle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float exitAngle = entryAngle + Mathf.PI + UnityEngine.Random.Range(-0.45f, 0.45f);
            float radius = mapHalfSize * 1.15f;

            _routeStart = mapCenter + new Vector3(Mathf.Cos(entryAngle) * radius, cruiseAltitude, Mathf.Sin(entryAngle) * radius);
            _routeEnd = mapCenter + new Vector3(Mathf.Cos(exitAngle) * radius, cruiseAltitude, Mathf.Sin(exitAngle) * radius);
            _flightDuration = Vector3.Distance(_routeStart, _routeEnd) / Mathf.Max(5f, planeSpeed);
            _flightElapsed = 0f;

            if (cargoPlaneTransform != null)
            {
                cargoPlaneTransform.position = _routeStart;
                cargoPlaneTransform.rotation = Quaternion.LookRotation((_routeEnd - _routeStart).normalized);
            }
        }

        public void StartDropSequence()
        {
            _phase = DropPhase.WaitingInPlane;
            if (playerMovement != null)
                playerMovement.SetMovementEnabled(false);

            OnDropPhaseChanged?.Invoke(_phase);
        }

        #region Public UI / Mobile Input Hooks
        public void SetSteerInput(Vector2 input) => _steerInput = Vector2.ClampMagnitude(input, 1f);

        public void RequestJumpFromPlane()
        {
            if (!CanEject) return;
            _phase = DropPhase.Skydiving;
            OnDropPhaseChanged?.Invoke(_phase);
        }

        public void RequestOpenParachute()
        {
            if (_phase != DropPhase.Skydiving) return;
            _phase = DropPhase.Parachuting;
            OnDropPhaseChanged?.Invoke(_phase);
        }
        #endregion

        private void Update()
        {
            float dt = Time.deltaTime;
            UpdatePlaneFlight(dt);

            if (playerTransform == null) return;

            switch (_phase)
            {
                case DropPhase.WaitingInPlane:
                    if (cargoPlaneTransform != null)
                    {
                        playerTransform.position = cargoPlaneTransform.position + Vector3.down * 3f;
                        playerTransform.rotation = cargoPlaneTransform.rotation;
                    }
                    if (FlightProgress >= forceEjectProgress)
                        RequestJumpFromPlane();
                    break;

                case DropPhase.Skydiving:
                    UpdateAirborne(dt, skydiveFallSpeed, skydiveSteerSpeed, checkAutoParachute: true);
                    break;

                case DropPhase.Parachuting:
                    UpdateAirborne(dt, parachuteFallSpeed, parachuteSteerSpeed, checkAutoParachute: false);
                    break;
            }
        }

        private void UpdatePlaneFlight(float dt)
        {
            if (_flightDuration <= 0.01f || cargoPlaneTransform == null) return;
            _flightElapsed += dt;
            float t = Mathf.Clamp01(_flightElapsed / _flightDuration);
            cargoPlaneTransform.position = Vector3.Lerp(_routeStart, _routeEnd, t);
        }

        private void UpdateAirborne(float dt, float fallSpeed, float steerSpeed, bool checkAutoParachute)
        {
            Vector3 forward = playerTransform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            forward.Normalize();

            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            Vector3 steerVec = (forward * _steerInput.y + right * _steerInput.x) * steerSpeed;
            Vector3 velocity = steerVec + Vector3.down * fallSpeed;

            playerTransform.position += velocity * dt;

            if (Physics.Raycast(playerTransform.position, Vector3.down, out RaycastHit hit, 500f, groundMask, QueryTriggerInteraction.Ignore))
            {
                _currentAltitude = hit.distance;

                if (checkAutoParachute && _currentAltitude <= autoDeployAltitude)
                {
                    _phase = DropPhase.Parachuting;
                    OnDropPhaseChanged?.Invoke(_phase);
                }

                if (_currentAltitude <= landingCheckDistance)
                {
                    CompleteLanding(hit.point + Vector3.up * 0.1f);
                }
            }
        }

        private void CompleteLanding(Vector3 landPos)
        {
            _phase = DropPhase.Landed;
            if (playerMovement != null)
            {
                playerMovement.TeleportTo(landPos, playerTransform.rotation);
                playerMovement.SetMovementEnabled(true);
            }
            else
            {
                playerTransform.position = landPos;
            }

            OnDropPhaseChanged?.Invoke(_phase);
            GameEvents.RaisePlayerLanded(playerTransform);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            if (Application.isPlaying)
            {
                Gizmos.DrawLine(_routeStart, _routeEnd);
                Gizmos.DrawWireSphere(_routeStart, 18f);
                Gizmos.DrawWireSphere(_routeEnd, 18f);
            }
            else
            {
                Gizmos.DrawWireCube(mapCenter + Vector3.up * cruiseAltitude, new Vector3(mapHalfSize * 2f, 2f, mapHalfSize * 2f));
            }
        }
    }
}
