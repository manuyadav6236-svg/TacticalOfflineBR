using UnityEngine;
using TacticalBR.Core;

namespace TacticalBR.Player
{
    public enum PostureState { Standing, Crouched, Prone, Sliding }

    /// <summary>
    /// Mobile + PC CharacterController supporting Sprint/Lock, Crouch, Prone, Jump/Vault,
    /// CoD-style Slide-Cancel, BGMI-style Peek & Lean with wall-clip raycast, and footstep sound events.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerMovementController : MonoBehaviour
    {
        [Header("Movement Speeds (m/s)")]
        [SerializeField] private float walkSpeed = 4.2f;
        [SerializeField] private float sprintSpeed = 7.4f;
        [SerializeField] private float crouchSpeed = 2.6f;
        [SerializeField] private float proneSpeed = 1.4f;
        [SerializeField] private float jumpHeight = 1.25f;
        [SerializeField] private float gravity = -22f;

        [Header("Slide-Cancel (CoD: Mobile Style)")]
        [SerializeField] private float slideInitialSpeed = 10.6f;
        [SerializeField] private float slideEndSpeed = 4.5f;
        [SerializeField] private float slideDuration = 0.62f;
        [SerializeField] private float slideCooldown = 0.35f;

        [Header("Peek & Lean (BGMI Style)")]
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private Transform upperBodyPivot;
        [SerializeField] private float leanOffsetX = 0.42f;
        [SerializeField] private float leanAngleZ = 14f;
        [SerializeField] private float leanSmoothSpeed = 12f;
        [SerializeField] private LayerMask wallMask = ~0;

        [Header("Capsule Heights")]
        [SerializeField] private float standingHeight = 1.80f;
        [SerializeField] private float crouchHeight = 1.15f;
        [SerializeField] private float proneHeight = 0.55f;

        [Header("Footstep Sound Emission")]
        [SerializeField] private float walkStepInterval = 0.48f;
        [SerializeField] private float sprintStepInterval = 0.32f;
        [SerializeField] private float footstepSoundRadius = 26f;

        private CharacterController _controller;
        private Vector2 _moveInput;
        private float _verticalVelocity;
        private bool _sprintLock;
        private bool _isSprinting;
        private bool _movementEnabled = true;
        private bool _usingKeyboardMove;
        private bool _usingKeyboardLean;
        private float _externalSpeedMultiplier = 1f;
        private float _slideTimer;
        private float _slideCooldownTimer;
        private Vector3 _slideDir;
        private int _leanInput; // -1 Left, 0 Neutral, +1 Right
        private float _currentLean;
        private float _stepTimer;
        private Vector3 _pivotBaseLocalPos;

        public PostureState Posture { get; private set; } = PostureState.Standing;
        public bool IsGrounded => _controller != null && _controller.isGrounded;
        public bool IsSprinting => _isSprinting;
        public bool IsLeaning => Mathf.Abs(_currentLean) > 0.05f;
        public bool IsMovementEnabled => _movementEnabled;
        public float ExternalSpeedMultiplier => _externalSpeedMultiplier;

        public void SetSpeedMultiplier(float multiplier)
        {
            _externalSpeedMultiplier = Mathf.Clamp(multiplier, 0.4f, 1.8f);
        }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            if (cameraPivot != null) _pivotBaseLocalPos = cameraPivot.localPosition;
        }

        private void Update()
        {
            if (!_movementEnabled) return;

            float dt = Time.deltaTime;
            if (_slideCooldownTimer > 0f) _slideCooldownTimer -= dt;

            PollKeyboardFallback();
            UpdateSprintState();
            UpdateMovementAndSlide(dt);
            UpdateCapsuleHeight(dt);
            UpdatePeekAndLean(dt);
            UpdateFootstepEvents(dt);
        }

        #region Control Handoff (PlaneDropController / Vehicles)
        public void SetMovementEnabled(bool isEnabled)
        {
            _movementEnabled = isEnabled;
            if (_controller != null) _controller.enabled = isEnabled;
            if (!isEnabled)
            {
                _verticalVelocity = 0f;
                _isSprinting = false;
                _leanInput = 0;
            }
        }

        public void TeleportTo(Vector3 position, Quaternion rotation)
        {
            bool wasEnabled = _controller.enabled;
            _controller.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            _verticalVelocity = 0f;
            _controller.enabled = wasEnabled;
        }
        #endregion

        #region Public UI / Input Hooks (Connect to Virtual Joystick & HUD Buttons)
        public void SetMoveInput(Vector2 input) => _moveInput = Vector2.ClampMagnitude(input, 1f);
        public void ToggleSprintLock() => _sprintLock = !_sprintLock;
        public void SetSprintLock(bool locked) => _sprintLock = locked;
        public void SetLeanInput(int direction) => _leanInput = Mathf.Clamp(direction, -1, 1);

        public void OnJumpOrVaultPressed()
        {
            if (!_movementEnabled) return;

            // CoD Slide-Cancel: Jump during slide immediately restores standing sprint momentum
            if (Posture == PostureState.Sliding)
            {
                CancelSlide(preserveMomentum: true);
                return;
            }

            if (Posture == PostureState.Crouched || Posture == PostureState.Prone)
            {
                Posture = PostureState.Standing;
                return;
            }

            if (_controller.isGrounded)
            {
                _verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }
        }

        public void OnCrouchOrSlidePressed()
        {
            if (!_movementEnabled) return;

            if (_isSprinting && _controller.isGrounded && _slideCooldownTimer <= 0f && Posture == PostureState.Standing)
            {
                StartSlide();
                return;
            }

            if (Posture == PostureState.Sliding)
            {
                CancelSlide(preserveMomentum: false);
                Posture = PostureState.Crouched;
                return;
            }

            Posture = Posture == PostureState.Crouched ? PostureState.Standing : PostureState.Crouched;
        }

        public void OnPronePressed()
        {
            if (!_movementEnabled) return;
            if (Posture == PostureState.Sliding) CancelSlide(preserveMomentum: false);
            Posture = Posture == PostureState.Prone ? PostureState.Standing : PostureState.Prone;
            _leanInput = 0;
        }
        #endregion

        private void StartSlide()
        {
            Posture = PostureState.Sliding;
            _slideTimer = slideDuration;
            _slideDir = (transform.forward * _moveInput.y + transform.right * _moveInput.x).normalized;
            if (_slideDir.sqrMagnitude < 0.01f) _slideDir = transform.forward;
            _leanInput = 0;
        }

        private void CancelSlide(bool preserveMomentum)
        {
            Posture = PostureState.Standing;
            _slideTimer = 0f;
            _slideCooldownTimer = slideCooldown;

            if (preserveMomentum && (_moveInput.y > 0.2f || _sprintLock))
            {
                _isSprinting = true;
                _controller.Move(_slideDir * 0.18f);
            }
        }

        private void UpdateSprintState()
        {
            bool forwardPush = _moveInput.y > 0.65f || _sprintLock;
            _isSprinting = forwardPush && Posture == PostureState.Standing && _leanInput == 0;
        }

        private void UpdateMovementAndSlide(float dt)
        {
            Vector3 horizontalVel;

            if (Posture == PostureState.Sliding)
            {
                _slideTimer -= dt;
                float t = 1f - Mathf.Clamp01(_slideTimer / slideDuration);
                float curvedSpeed = Mathf.Lerp(slideInitialSpeed, slideEndSpeed, t * t);
                horizontalVel = _slideDir * curvedSpeed;

                if (_slideTimer <= 0f)
                {
                    Posture = PostureState.Crouched;
                    _slideCooldownTimer = slideCooldown;
                }
            }
            else
            {
                Vector3 localDir = _sprintLock && _moveInput.sqrMagnitude < 0.05f
                    ? transform.forward
                    : (transform.forward * _moveInput.y + transform.right * _moveInput.x);

                float speed = Posture switch
                {
                    PostureState.Crouched => crouchSpeed,
                    PostureState.Prone => proneSpeed,
                    _ => _isSprinting ? sprintSpeed : walkSpeed
                };

                horizontalVel = localDir * (speed * _externalSpeedMultiplier);
            }

            if (_controller.isGrounded && _verticalVelocity < 0f)
                _verticalVelocity = -2f;

            _verticalVelocity += gravity * dt;
            horizontalVel.y = _verticalVelocity;
            _controller.Move(horizontalVel * dt);
        }

        private void UpdateCapsuleHeight(float dt)
        {
            float targetH = Posture switch
            {
                PostureState.Crouched or PostureState.Sliding => crouchHeight,
                PostureState.Prone => proneHeight,
                _ => standingHeight
            };

            if (Mathf.Abs(_controller.height - targetH) > 0.005f)
            {
                _controller.height = Mathf.Lerp(_controller.height, targetH, dt * 14f);
                _controller.center = new Vector3(0f, _controller.height * 0.5f, 0f);
            }
        }

        private void UpdatePeekAndLean(float dt)
        {
            if (cameraPivot == null) return;

            int desired = Posture == PostureState.Standing || Posture == PostureState.Crouched ? _leanInput : 0;
            if (_isSprinting) desired = 0;

            _currentLean = Mathf.Lerp(_currentLean, desired, dt * leanSmoothSpeed);

            float safeOffset = _currentLean * leanOffsetX;
            if (Mathf.Abs(safeOffset) > 0.02f)
            {
                Vector3 origin = transform.TransformPoint(_pivotBaseLocalPos);
                Vector3 dir = transform.right * Mathf.Sign(safeOffset);
                float dist = Mathf.Abs(safeOffset) + 0.16f;
                if (Physics.Raycast(origin, dir, out RaycastHit hit, dist, wallMask, QueryTriggerInteraction.Ignore))
                {
                    if (hit.transform.root != transform.root)
                        safeOffset = Mathf.Sign(safeOffset) * Mathf.Max(0f, hit.distance - 0.16f);
                }
            }

            Vector3 camTarget = _pivotBaseLocalPos + new Vector3(safeOffset, -Mathf.Abs(_currentLean) * 0.06f, 0f);
            cameraPivot.localPosition = new Vector3(
                camTarget.x,
                Mathf.Lerp(cameraPivot.localPosition.y, _controller.height - 0.18f, dt * 14f),
                camTarget.z);
            cameraPivot.localRotation = Quaternion.Euler(
                cameraPivot.localRotation.eulerAngles.x,
                0f,
                -_currentLean * leanAngleZ);

            if (upperBodyPivot != null)
                upperBodyPivot.localRotation = Quaternion.Euler(0f, 0f, -_currentLean * (leanAngleZ * 0.85f));
        }

        private void UpdateFootstepEvents(float dt)
        {
            bool moving = _controller.isGrounded && (_moveInput.sqrMagnitude > 0.05f || _sprintLock) && Posture != PostureState.Prone;
            if (!moving || Posture == PostureState.Sliding)
            {
                _stepTimer = 0f;
                return;
            }

            float interval = _isSprinting ? sprintStepInterval : walkStepInterval;
            _stepTimer -= dt;
            if (_stepTimer <= 0f)
            {
                _stepTimer = interval;
                float radius = Posture == PostureState.Crouched ? footstepSoundRadius * 0.45f : footstepSoundRadius;
                GameEvents.RaiseSound(new SoundEvent(SoundType.Footstep, transform.position, radius, transform));
            }
        }

        private void PollKeyboardFallback()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            bool anyKey = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.D);
            if (anyKey)
            {
                _usingKeyboardMove = true;
                _moveInput = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")).normalized;
            }
            else if (_usingKeyboardMove)
            {
                _usingKeyboardMove = false;
                _moveInput = Vector2.zero;
            }

            if (Input.GetKeyDown(KeyCode.Space)) OnJumpOrVaultPressed();
            if (Input.GetKeyDown(KeyCode.C)) OnCrouchOrSlidePressed();
            if (Input.GetKeyDown(KeyCode.Z)) OnPronePressed();
            if (Input.GetKey(KeyCode.Q))
            {
                _usingKeyboardLean = true;
                _leanInput = -1;
            }
            else if (Input.GetKey(KeyCode.E))
            {
                _usingKeyboardLean = true;
                _leanInput = 1;
            }
            else if (_usingKeyboardLean)
            {
                _usingKeyboardLean = false;
                _leanInput = 0;
            }
#endif
        }
    }
}
