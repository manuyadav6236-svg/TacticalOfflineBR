using UnityEngine;
using TacticalBR.Persistence;

namespace TacticalBR.Core
{
    /// <summary>
    /// Applies Smooth -> Ultra graphics presets and lightweight dynamic LOD / shadow scaling
    /// so low-end Android devices sustain stable 45-60 FPS offline.
    /// </summary>
    public sealed class MobilePerformanceOptimizer : MonoBehaviour
    {
        [Header("Default Preset & Dynamic Scaling")]
        [SerializeField] private GraphicsPreset defaultPreset = GraphicsPreset.Balanced;
        [SerializeField] private bool enableDynamicFpsScaling = true;
        [SerializeField] private float minAcceptableFps = 38f;
        [SerializeField] private float checkInterval = 3.0f;

        [Header("References")]
        [SerializeField] private OfflineSaveManager saveManager;

        private GraphicsPreset _activePreset;
        private float _accumulatedTime;
        private int _frameCount;
        private float _nextCheckTime;
        private bool _autoScaledDown;

        public GraphicsPreset ActivePreset => _activePreset;

        private void Awake()
        {
            if (saveManager == null) saveManager = OfflineSaveManager.Instance;
            GraphicsPreset initial = saveManager != null && saveManager.ActiveSettings != null
                ? saveManager.ActiveSettings.graphicsPreset
                : defaultPreset;
            ApplyPreset(initial);
        }

        private void OnEnable()
        {
            if (saveManager != null)
                saveManager.OnSettingsLoaded += HandleSettingsLoaded;
        }

        private void OnDisable()
        {
            if (saveManager != null)
                saveManager.OnSettingsLoaded -= HandleSettingsLoaded;
        }

        private void HandleSettingsLoaded(GameSettingsData settings)
        {
            if (settings != null)
                ApplyPreset(settings.graphicsPreset);
        }

        public void ApplyPreset(GraphicsPreset preset)
        {
            _activePreset = preset;
            _autoScaledDown = false;
            QualitySettings.vSyncCount = 0;

            switch (preset)
            {
                case GraphicsPreset.Smooth:
                    Application.targetFrameRate = 60;
                    QualitySettings.shadowDistance = 0f;
                    QualitySettings.shadows = ShadowQuality.Disable;
                    QualitySettings.lodBias = 0.65f;
                    QualitySettings.globalTextureMipmapLimit = 1;
                    break;

                case GraphicsPreset.Balanced:
                    Application.targetFrameRate = 60;
                    QualitySettings.shadowDistance = 38f;
                    QualitySettings.shadows = ShadowQuality.HardOnly;
                    QualitySettings.lodBias = 0.95f;
                    QualitySettings.globalTextureMipmapLimit = 0;
                    break;

                case GraphicsPreset.HD:
                    Application.targetFrameRate = 60;
                    QualitySettings.shadowDistance = 75f;
                    QualitySettings.shadows = ShadowQuality.All;
                    QualitySettings.lodBias = 1.30f;
                    QualitySettings.globalTextureMipmapLimit = 0;
                    break;

                case GraphicsPreset.Ultra:
                    Application.targetFrameRate = 120;
                    QualitySettings.shadowDistance = 140f;
                    QualitySettings.shadows = ShadowQuality.All;
                    QualitySettings.lodBias = 1.75f;
                    QualitySettings.globalTextureMipmapLimit = 0;
                    break;
            }
        }

        private void Update()
        {
            if (!enableDynamicFpsScaling) return;

            _accumulatedTime += Time.unscaledDeltaTime;
            _frameCount++;

            if (Time.unscaledTime < _nextCheckTime || _accumulatedTime < 0.25f) return;
            _nextCheckTime = Time.unscaledTime + checkInterval;

            float avgFps = _frameCount / _accumulatedTime;
            _accumulatedTime = 0f;
            _frameCount = 0;

            if (avgFps < minAcceptableFps && !_autoScaledDown)
            {
                _autoScaledDown = true;
                QualitySettings.shadowDistance = Mathf.Max(0f, QualitySettings.shadowDistance * 0.55f);
                QualitySettings.lodBias = Mathf.Max(0.55f, QualitySettings.lodBias * 0.78f);
            }
        }
    }
}
