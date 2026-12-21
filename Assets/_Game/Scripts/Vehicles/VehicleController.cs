using System;
using UnityEngine;
using TacticalBR.Core;
using TacticalBR.Player;

namespace TacticalBR.Vehicles
{
    public enum VehicleType
    {
        JeepSUV = 0,
        Buggy = 1,
        DirtBike = 2
    }

    /// <summary>
    /// Drivable Jeep/SUV and Dirt Bike controller using lightweight raycast suspension (zero WheelCollider quirks).
    /// Includes steering, acceleration, handbrake drift, fuel system, destructible tires,
    /// smooth Enter/Exit control handoff with PlayerMovementController, and 0 HP explosion splash damage.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class VehicleController : MonoBehaviour, IDamageable
    {
        [Header("Vehicle Profile")]
        [SerializeField] private VehicleType vehicleType = VehicleType.JeepSUV;
        [SerializeField] private float maxHealth = 600f;
        [SerializeField] private float maxFuel = 100f;
        [SerializeField] private float fuelBurnPerSecond = 2.8f;

        [Header("Driving Dynamics")]
        [SerializeField] private float maxSpeedKmh = 95f;
        [SerializeField] private float motorForce = 24f;
        [SerializeField] private float brakeForce = 32f;
        [SerializeField] private float steerSpeed = 68f;
        [SerializeField] private float suspensionRestLength = 0.85f;
        [SerializeField] private float suspensionSpring = 38f;
        [SerializeField] private float suspensionDamper = 7.5f;
        [SerializeField] private Transform[] suspensionPoints;
        [SerializeField] private LayerMask groundMask = ~0;

        [Header("Seat & Exit")]
        [SerializeField] private Transform driverSeat;
        [SerializeField] private Transform exhaustPoint;
        [SerializeField] private float exitOffsetX = 2.1f;

        [Header("Explosion Settings")]
        [SerializeField] private float explosionRadius = 11f;
        [SerializeField] private float explosionMaxDamage = 135f;
        [SerializeField] private LayerMask explosionTargetMask = ~0;

        private Rigidbody _rb;
        private readonly Collider[] _blastBuffer = new Collider[24];
        private float[] _tireHealth;
        private float _currentHealth;
        private float _currentFuel;
        private bool _isAlive = true;

        private PlayerMovementController _driver;
        private Transform _driverTransform;
        private float _throttleInput;
        private float _steerInput;
        private bool _handbrake;
        private bool _usingKeyboard;
        private float _soundTimer;
        private float _smokeTimer;

        public VehicleType Type => vehicleType;
        public bool IsAlive => _isAlive;
        public float CurrentHealth => _currentHealth;
        public float MaxHealth => maxHealth;
        public Transform ActorTransform => transform;
        public bool IsOccupied => _driver != null;
        public float CurrentFuel => _currentFuel;
        public float FuelNormalized => maxFuel > 0.01f ? Mathf.Clamp01(_currentFuel / maxFuel) : 0f;
        public float HealthNormalized => maxHealth > 0.01f ? Mathf.Clamp01(_currentHealth / maxHealth) : 0f;
        public float CurrentSpeedKmh => _rb != null ? _rb.velocity.magnitude * 3.6f : 0f;
        public int IntactTireCount
        {
            get
            {
                if (_tireHealth == null) return 0;
                int ok = 0;
                for (int i = 0; i < _tireHealth.Length; i++)
                    if (_tireHealth[i] > 0f) ok++;
                return ok;
            }
        }

        public event Action<VehicleController, bool> OnOccupancyChanged;
        public event Action<VehicleController> OnVehicleExploded;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.mass = vehicleType == VehicleType.DirtBike ? 220f : 1200f;
            _rb.drag = 0.65f;
            _rb.angularDrag = 2.4f;

            if (vehicleType == VehicleType.DirtBike && maxSpeedKmh < 105f) maxSpeedKmh = 115f;

            _currentHealth = maxHealth;
            _currentFuel = maxFuel;
            int tires = vehicleType == VehicleType.DirtBike ? 2 : 4;
            _tireHealth = new float[tires];
            for (int i = 0; i < tires; i++) _tireHealth[i] = 100f;
        }

        #region Public Controls & Enter/Exit
        public void SetDriveInput(float throttle, float steer)
        {
            _throttleInput = Mathf.Clamp(throttle, -1f, 1f);
            _steerInput = Mathf.Clamp(steer, -1f, 1f);
        }

        public void SetHandbrake(bool active) => _handbrake = active;

        public void Refuel(float amount) => _currentFuel = Mathf.Clamp(_currentFuel + amount, 0f, maxFuel);

        public void DamageTire(int index, float damage)
        {
            if (_tireHealth == null || index < 0 || index >= _tireHealth.Length) return;
            _tireHealth[index] = Mathf.Max(0f, _tireHealth[index] - damage);
        }

        public bool TryEnterVehicle(PlayerMovementController player)
        {
            if (!_isAlive || IsOccupied || player == null) return false;
            _driver = player;
            _driverTransform = player.transform;
            _driver.SetMovementEnabled(false);

            if (driverSeat != null)
            {
                _driverTransform.SetParent(driverSeat, false);
                _driverTransform.localPosition = Vector3.zero;
                _driverTransform.localRotation = Quaternion.identity;
            }

            OnOccupancyChanged?.Invoke(this, true);
            return true;
        }

        public void ExitVehicle()
        {
            if (_driver == null) return;

            Transform exitActor = _driverTransform;
            PlayerMovementController prevDriver = _driver;
            _driver = null;
            _driverTransform = null;
            _throttleInput = 0f;
            _steerInput = 0f;
            _handbrake = false;

            exitActor.SetParent(null, true);
            Vector3 exitPos = FindSafeExitPosition();
            prevDriver.TeleportTo(exitPos, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
            prevDriver.SetMovementEnabled(true);

            OnOccupancyChanged?.Invoke(this, false);
        }
        #endregion

        private void Update()
        {
            if (!_isAlive) return;
            if (IsOccupied) PollKeyboardFallback();

            float dt = Time.deltaTime;
            float speedNorm = Mathf.Clamp01(CurrentSpeedKmh / Mathf.Max(1f, maxSpeedKmh));

            if (IsOccupied && _currentFuel > 0f)
            {
                _soundTimer -= dt;
                if (_soundTimer <= 0f)
                {
                    _soundTimer = _handbrake && speedNorm > 0.2f ? 0.35f : 0.65f;
                    SoundType sType = _handbrake && speedNorm > 0.2f ? SoundType.TireScreech : SoundType.Vehicle;
                    GameEvents.RaiseSound(new SoundEvent(sType, transform.position, 48f + speedNorm * 40f, transform));
                }
            }

            // Progressive engine damage VFX: white exhaust -> dark grey smoke -> fire!
            if ((IsOccupied && Mathf.Abs(_throttleInput) > 0.1f) || HealthNormalized < 0.65f)
            {
                _smokeTimer -= dt;
                if (_smokeTimer <= 0f)
                {
                    _smokeTimer = HealthNormalized < 0.30f ? 0.14f : (HealthNormalized < 0.65f ? 0.24f : 0.35f);
                    Vector3 pos = exhaustPoint != null ? exhaustPoint.position : transform.position - transform.forward * 1.8f;
                    VfxType vt = HealthNormalized < 0.30f ? VfxType.VehicleFire : VfxType.VehicleSmoke;
                    GameEvents.RaiseVfx(new VfxEvent(vt, pos, pos, Vector3.up, HealthNormalized < 0.30f ? 1.7f : 1.0f));
                }
            }
        }

        private void FixedUpdate()
        {
            if (!_isAlive) return;

            bool grounded = ApplySuspensionForces();
            if (!grounded || !IsOccupied) return;

            float dt = Time.fixedDeltaTime;
            int totalTires = _tireHealth != null ? _tireHealth.Length : 4;
            float tireRatio = totalTires > 0 ? (float)IntactTireCount / totalTires : 1f;
            float puncturedPull = (1f - tireRatio) * 0.22f;

            bool hasFuel = _currentFuel > 0f;
            if (hasFuel && Mathf.Abs(_throttleInput) > 0.05f)
                _currentFuel = Mathf.Max(0f, _currentFuel - fuelBurnPerSecond * Mathf.Abs(_throttleInput) * dt);

            float allowedMaxMs = (maxSpeedKmh / 3.6f) * Mathf.Lerp(0.50f, 1.0f, tireRatio);
            float forwardSpeed = Vector3.Dot(_rb.velocity, transform.forward);

            if (hasFuel && !_handbrake && Mathf.Abs(_throttleInput) > 0.01f && Mathf.Abs(forwardSpeed) < allowedMaxMs)
            {
                _rb.AddForce(transform.forward * (_throttleInput * motorForce), ForceMode.Acceleration);
            }

            if (_handbrake)
            {
                Vector3 brake = -_rb.velocity.normalized * brakeForce;
                brake.y = 0f;
                _rb.AddForce(brake, ForceMode.Acceleration);
            }

            float steerFactor = Mathf.Clamp(Mathf.Abs(forwardSpeed) / 3.5f, 0f, 1f) * (forwardSpeed >= -0.1f ? 1f : -1f);
            float steerCmd = _steerInput + puncturedPull;
            float turnDeg = steerCmd * steerSpeed * steerFactor * (_handbrake ? 1.35f : 1f) * dt;
            _rb.MoveRotation(_rb.rotation * Quaternion.Euler(0f, turnDeg, 0f));

            // Kill excess lateral slip for arcade-tactical handling
            Vector3 localVel = transform.InverseTransformDirection(_rb.velocity);
            float grip = _handbrake ? 0.96f : 0.82f;
            localVel.x *= grip;
            _rb.velocity = transform.TransformDirection(localVel);
        }

        private bool ApplySuspensionForces()
        {
            if (suspensionPoints == null || suspensionPoints.Length == 0)
            {
                return Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, 1.4f, groundMask, QueryTriggerInteraction.Ignore);
            }

            int hits = 0;
            for (int i = 0; i < suspensionPoints.Length; i++)
            {
                Transform pt = suspensionPoints[i];
                if (pt == null) continue;
                if (Physics.Raycast(pt.position, -transform.up, out RaycastHit hit, suspensionRestLength, groundMask, QueryTriggerInteraction.Ignore))
                {
                    hits++;
                    float compression = suspensionRestLength - hit.distance;
                    float pointVelY = Vector3.Dot(_rb.GetPointVelocity(pt.position), transform.up);
                    float force = (compression * suspensionSpring) - (pointVelY * suspensionDamper);
                    _rb.AddForceAtPosition(transform.up * Mathf.Max(0f, force), pt.position, ForceMode.Acceleration);
                }
            }
            return hits > 0;
        }

        public void ApplyDamage(DamageInfo info)
        {
            if (!_isAlive || info.Amount <= 0f) return;

            // Chance to puncture a tire on limb/low shots
            if (!info.IsZoneDamage && info.HitPoint.y < transform.position.y + 0.45f && _tireHealth != null && _tireHealth.Length > 0)
            {
                DamageTire(UnityEngine.Random.Range(0, _tireHealth.Length), info.Amount);
            }

            _currentHealth = Mathf.Max(0f, _currentHealth - info.Amount);
            if (_currentHealth <= 0f)
                Explode();
        }

        private void Explode()
        {
            if (!_isAlive) return;
            _isAlive = false;

            if (IsOccupied) ExitVehicle();

            GameEvents.RaiseVfx(new VfxEvent(VfxType.Explosion, transform.position, transform.position, Vector3.up, 1.8f));
            GameEvents.RaiseVfx(new VfxEvent(VfxType.Shockwave, transform.position, transform.position, Vector3.up, 2.0f));
            GameEvents.RaiseSound(new SoundEvent(SoundType.Explosion, transform.position, 175f, transform));

            int count = Physics.OverlapSphereNonAlloc(transform.position, explosionRadius, _blastBuffer, explosionTargetMask);
            for (int i = 0; i < count; i++)
            {
                Collider col = _blastBuffer[i];
                if (col == null || col.transform.root == transform.root) continue;
                IDamageable target = col.GetComponentInParent<IDamageable>();
                if (target == null || !target.IsAlive) continue;

                float dist = Vector3.Distance(transform.position, target.ActorTransform.position);
                float falloff = Mathf.Clamp01(1f - (dist / explosionRadius) * 0.7f);
                Vector3 dir = (target.ActorTransform.position - transform.position).normalized;
                target.ApplyDamage(new DamageInfo(
                    explosionMaxDamage * falloff,
                    HitZone.Body,
                    target.ActorTransform.position,
                    Vector3.up,
                    dir,
                    null,
                    "vehicle_explosion"));
            }

            OnVehicleExploded?.Invoke(this);
            gameObject.SetActive(false);
        }

        private Vector3 FindSafeExitPosition()
        {
            Vector3 left = transform.position - transform.right * exitOffsetX + Vector3.up * 0.6f;
            if (!Physics.CheckSphere(left, 0.45f, groundMask, QueryTriggerInteraction.Ignore))
                return left;

            Vector3 right = transform.position + transform.right * exitOffsetX + Vector3.up * 0.6f;
            return right;
        }

        private void PollKeyboardFallback()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            bool anyKey = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.D);
            if (anyKey)
            {
                _usingKeyboard = true;
                _throttleInput = Input.GetAxisRaw("Vertical");
                _steerInput = Input.GetAxisRaw("Horizontal");
            }
            else if (_usingKeyboard)
            {
                _usingKeyboard = false;
                _throttleInput = 0f;
                _steerInput = 0f;
            }
            _handbrake = Input.GetKey(KeyCode.Space);
            if (Input.GetKeyDown(KeyCode.F)) ExitVehicle();
#endif
        }
    }
}
