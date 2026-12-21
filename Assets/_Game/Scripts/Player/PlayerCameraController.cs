using UnityEngine;
using TacticalBR.Combat;
using TacticalBR.Persistence;

namespace TacticalBR.Player
{
    /// <summary>
    /// Mobile + PC camera look controller supporting touch drag deltas, optional gyroscope aiming,
    /// WeaponSystem recoil kick, and live sensitivity sync from OfflineSaveManager.
    /// </summary>
    public sealed class PlayerCameraController : MonoBehaviour
    {
        [Header("Targets")]
        [SerializeField] private Transform yawBodyTransform;
        [SerializeField] private Transform pitchCameraPivot;
        [SerializeField] private WeaponSystem weaponSystem;
        [SerializeField] private OfflineSaveManager saveManager;

        [Header("Sensitivity & Limits")]
        [SerializeField] private float generalSensitivity = 1.0f;
        [SerializeField] private float adsSensitivity = 0.85f;
        [SerializeField] private float gyroSensitivity = 0.90f;
        [SerializeField] private bool gyroEnabled;
        [SerializeField] private float minPitch = -68f;
        [SerializeField] private float maxPitch = 62f;

        [Header("3rd-Person (BGMI TPP) & Scope Sway")]
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private bool thirdPersonMode = true;
        [SerializeField] private Vector3 tppLocalOffset = new Vector3(0.55f, 0.25f, -3.1f);
        [SerializeField] private float scopeSwayAmp = 0.08f;

        private float _pitch;
        private Vector2 _pendingLookDelta;

        public float GeneralSensitivity => generalSensitivity;
        public float AdsSensitivity => adsSensitivity;
        public bool GyroEnabled => gyroEnabled;
        public bool IsThirdPerson => thirdPersonMode;

        public void ToggleCameraPerspective() => thirdPersonMode = !thirdPersonMode;

        private void Awake()
        {
            if (yawBodyTransform == null) yawBodyTransform = transform;
            if (weaponSystem == null) weaponSystem = GetComponentInChildren<WeaponSystem>();
            if (saveManager == null) saveManager = OfflineSaveManager.Instance;
            ApplySavedSettings(saveManager != null ? saveManager.ActiveSettings : null);
        }

        private void OnEnable()
        {
            if (weaponSystem != null)
                weaponSystem.OnCameraRecoilKick += HandleRecoilKick;
            if (saveManager != null)
                saveManager.OnSettingsLoaded += ApplySavedSettings;
        }

        private void OnDisable()
        {
            if (weaponSystem != null)
                weaponSystem.OnCameraRecoilKick -= HandleRecoilKick;
            if (saveManager != null)
                saveManager.OnSettingsLoaded -= ApplySavedSettings;
        }

        public void ApplySavedSettings(GameSettingsData settings)
        {
            if (settings == null) return;
            generalSensitivity = Mathf.Clamp(settings.generalSensitivity, 0.2f, 3.0f);
            adsSensitivity = Mathf.Clamp(settings.adsSensitivity, 0.1f, 2.5f);
            gyroSensitivity = Mathf.Clamp(settings.gyroSensitivity, 0.1f, 2.5f);
            SetGyroEnabled(settings.gyroEnabled);
        }

        public void SetSensitivity(float general, float ads, float gyro)
        {
            generalSensitivity = Mathf.Clamp(general, 0.2f, 3.0f);
            adsSensitivity = Mathf.Clamp(ads, 0.1f, 2.5f);
            gyroSensitivity = Mathf.Clamp(gyro, 0.1f, 2.5f);
        }

        public void SetGyroEnabled(bool enabledGyro)
        {
            gyroEnabled = enabledGyro;
            if (SystemInfo.supportsGyroscope)
                Input.gyro.enabled = enabledGyro;
        }

        public void AddTouchLookDelta(Vector2 delta)
        {
            _pendingLookDelta += delta;
        }

        private void HandleRecoilKick(Vector2 kick)
        {
            _pitch = Mathf.Clamp(_pitch - kick.y, minPitch, maxPitch);
            if (yawBodyTransform != null)
                yawBodyTransform.Rotate(Vector3.up, kick.x, Space.World);
        }

        private void Update()
        {
            float sens = (weaponSystem != null && weaponSystem.IsAds) ? adsSensitivity : generalSensitivity;
            Vector2 delta = _pendingLookDelta * (sens * 0.22f);
            _pendingLookDelta = Vector2.zero;

            if (gyroEnabled && SystemInfo.supportsGyroscope)
            {
                Vector3 rot = Input.gyro.rotationRateUnbiased;
                delta.x += -rot.y * gyroSensitivity;
                delta.y += rot.x * gyroSensitivity;
            }

            if (Mathf.Abs(delta.x) > 0.0001f && yawBodyTransform != null)
                yawBodyTransform.Rotate(Vector3.up, delta.x, Space.World);

            if (Mathf.Abs(delta.y) > 0.0001f)
                _pitch = Mathf.Clamp(_pitch - delta.y, minPitch, maxPitch);

            if (pitchCameraPivot != null)
            {
                float swayX = (weaponSystem != null && weaponSystem.IsAds) ? Mathf.Sin(Time.time * 1.4f) * scopeSwayAmp : 0f;
                float swayY = (weaponSystem != null && weaponSystem.IsAds) ? Mathf.Cos(Time.time * 0.9f) * scopeSwayAmp : 0f;
                Vector3 e = pitchCameraPivot.localEulerAngles;
                pitchCameraPivot.localEulerAngles = new Vector3(_pitch + swayX, e.y, e.z + swayY);
            }

            if (cameraTransform != null)
            {
                bool useTpp = thirdPersonMode && (weaponSystem == null || !weaponSystem.IsAds);
                Vector3 targetLocal = useTpp ? tppLocalOffset : Vector3.zero;
                cameraTransform.localPosition = Vector3.Lerp(cameraTransform.localPosition, targetLocal, Time.deltaTime * 12f);
            }
        }
    }
}
