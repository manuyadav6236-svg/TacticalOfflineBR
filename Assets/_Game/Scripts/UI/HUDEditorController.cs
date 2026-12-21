using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TacticalBR.Combat;
using TacticalBR.Persistence;
using TacticalBR.Player;

namespace TacticalBR.UI
{
    public enum ClawPreset { TwoFinger = 0, ThreeFinger = 1, FourFingerClaw = 2 }

    /// <summary>
    /// Custom HUD Editor supporting 2-finger, 3-finger, and 4-finger claw presets,
    /// drag positioning within Screen.safeArea, Size (50%-200%) & Opacity (10%-100%) sliders,
    /// Reset/Save via OfflineSaveManager, and Left-Fire / Sprint hooks to combat scripts.
    /// </summary>
    public sealed class HUDEditorController : MonoBehaviour
    {
        [Header("HUD Elements & Editor Panel")]
        [SerializeField] private RectTransform canvasRoot;
        [SerializeField] private GameObject editorToolbarPanel;
        [SerializeField] private HUDDraggableElement[] managedElements;

        [Header("Sliders & Labels")]
        [SerializeField] private Slider sizeSlider;      // Range: 0.50 .. 2.00
        [SerializeField] private Slider opacitySlider;   // Range: 0.10 .. 1.00
        [SerializeField] private Slider posXSlider;      // Range: 0.02 .. 0.98
        [SerializeField] private Slider posYSlider;      // Range: 0.02 .. 0.98
        [SerializeField] private Text selectedNameLabel;

        [Header("Connected Systems")]
        [SerializeField] private OfflineSaveManager saveManager;
        [SerializeField] private WeaponSystem weaponSystem;
        [SerializeField] private PlayerMovementController movementController;
        [SerializeField] private PlayerCameraController cameraController;
        [SerializeField] private Slider sensitivitySlider;

        private HUDDraggableElement _selected;
        private LeftFireMode _leftFireMode = LeftFireMode.AlwaysOn;
        private JoystickMode _joystickMode = JoystickMode.Floating;
        private bool _isEditMode;
        private bool _suppressSliderCallbacks;

        public bool IsEditMode => _isEditMode;
        public LeftFireMode CurrentLeftFireMode => _leftFireMode;

        public event Action<bool> OnEditModeChanged;

        private void Awake()
        {
            if (saveManager == null) saveManager = OfflineSaveManager.Instance;
            if (weaponSystem == null) weaponSystem = GetComponentInParent<WeaponSystem>();
            if (movementController == null) movementController = GetComponentInParent<PlayerMovementController>();
            if (cameraController == null) cameraController = GetComponentInParent<PlayerCameraController>();

            ConfigureSliderRanges();
            BindAllElements();
        }

        private void Start()
        {
            LoadAndApplySavedProfile();
            SetEditMode(false);
        }

        private void ConfigureSliderRanges()
        {
            if (sizeSlider != null) { sizeSlider.minValue = 0.5f; sizeSlider.maxValue = 2.0f; sizeSlider.onValueChanged.AddListener(OnSizeSliderChanged); }
            if (opacitySlider != null) { opacitySlider.minValue = 0.1f; opacitySlider.maxValue = 1.0f; opacitySlider.onValueChanged.AddListener(OnOpacitySliderChanged); }
            if (posXSlider != null) { posXSlider.minValue = 0.02f; posXSlider.maxValue = 0.98f; posXSlider.onValueChanged.AddListener(OnPosXSliderChanged); }
            if (posYSlider != null) { posYSlider.minValue = 0.02f; posYSlider.maxValue = 0.98f; posYSlider.onValueChanged.AddListener(OnPosYSliderChanged); }
            if (sensitivitySlider != null) { sensitivitySlider.minValue = 0.3f; sensitivitySlider.maxValue = 2.5f; sensitivitySlider.onValueChanged.AddListener(OnSensitivitySliderChanged); }
        }

        private void BindAllElements()
        {
            if (managedElements == null) return;
            for (int i = 0; i < managedElements.Length; i++)
            {
                if (managedElements[i] != null)
                    managedElements[i].BindEditor(this);
            }
        }

        public void SetEditMode(bool enabledEdit)
        {
            _isEditMode = enabledEdit;
            if (editorToolbarPanel != null) editorToolbarPanel.SetActive(_isEditMode);
            if (!_isEditMode) _selected = null;

            // Pause live player locomotion/firing while dragging buttons
            if (movementController != null) movementController.SetMovementEnabled(!_isEditMode);
            if (_isEditMode && weaponSystem != null) weaponSystem.SetFireTriggerHeld(false);

            OnEditModeChanged?.Invoke(_isEditMode);
        }

        public void SelectElement(HUDDraggableElement element)
        {
            _selected = element;
            if (_selected == null) return;

            _suppressSliderCallbacks = true;
            if (selectedNameLabel != null) selectedNameLabel.text = _selected.ElementId;
            if (sizeSlider != null) sizeSlider.value = _selected.Scale;
            if (opacitySlider != null) opacitySlider.value = _selected.Opacity;
            if (posXSlider != null) posXSlider.value = _selected.NormPos.x;
            if (posYSlider != null) posYSlider.value = _selected.NormPos.y;
            _suppressSliderCallbacks = false;
        }

        public void HandleElementDragged(HUDDraggableElement element, Vector2 screenDelta)
        {
            if (canvasRoot == null || element == null) return;
            Rect safeRect = Screen.safeArea;
            float w = Mathf.Max(1f, safeRect.width);
            float h = Mathf.Max(1f, safeRect.height);

            Vector2 nextNorm = element.NormPos + new Vector2(screenDelta.x / w, screenDelta.y / h);
            element.SetNormPosition(nextNorm, GetNormalizedSafeArea());

            if (_selected == element)
            {
                _suppressSliderCallbacks = true;
                if (posXSlider != null) posXSlider.value = element.NormPos.x;
                if (posYSlider != null) posYSlider.value = element.NormPos.y;
                _suppressSliderCallbacks = false;
            }
        }

        public void ApplyClawPreset(int presetIndex)
        {
            ClawPreset preset = (ClawPreset)Mathf.Clamp(presetIndex, 0, 2);
            HUDProfileData data = BuildPresetProfile(preset);
            ApplyProfile(data);
        }

        public void SaveCurrentLayout()
        {
            HUDProfileData profile = new HUDProfileData
            {
                profileName = "Custom Layout",
                leftFireMode = _leftFireMode,
                joystickMode = _joystickMode,
                elements = new List<HUDElementLayoutData>(managedElements != null ? managedElements.Length : 0)
            };

            if (managedElements != null)
            {
                for (int i = 0; i < managedElements.Length; i++)
                {
                    if (managedElements[i] != null)
                        profile.SetOrAddElement(managedElements[i].CaptureData());
                }
            }

            if (saveManager != null)
                saveManager.SaveHUDProfile(profile);
        }

        public void ResetLayout()
        {
            Rect safeNorm = GetNormalizedSafeArea();
            if (managedElements != null)
            {
                for (int i = 0; i < managedElements.Length; i++)
                {
                    if (managedElements[i] != null)
                        managedElements[i].ResetToDefault(safeNorm);
                }
            }

            if (saveManager != null)
                saveManager.DeleteSavedHUDProfile();

            if (_selected != null) SelectElement(_selected);
        }

        public void LoadAndApplySavedProfile()
        {
            if (saveManager != null && saveManager.ActiveHUDProfile != null && saveManager.ActiveHUDProfile.elements.Count > 0)
            {
                ApplyProfile(saveManager.ActiveHUDProfile);
            }
            else
            {
                ApplyClawPreset((int)ClawPreset.FourFingerClaw);
            }
        }

        public bool ShouldLeftFireButtonTrigger()
        {
            if (_leftFireMode == LeftFireMode.Off) return false;
            if (_leftFireMode == LeftFireMode.ScopeOnly)
                return weaponSystem != null && weaponSystem.IsAds;
            return true;
        }

        private void ApplyProfile(HUDProfileData profile)
        {
            if (profile == null) return;
            _leftFireMode = profile.leftFireMode;
            _joystickMode = profile.joystickMode;
            Rect safeNorm = GetNormalizedSafeArea();

            if (managedElements == null) return;
            for (int i = 0; i < managedElements.Length; i++)
            {
                HUDDraggableElement el = managedElements[i];
                if (el == null) continue;
                HUDElementLayoutData entry = profile.FindElement(el.ElementId);
                if (entry != null) el.ApplyData(entry, safeNorm);
            }
        }

        private void OnSizeSliderChanged(float val)
        {
            if (_suppressSliderCallbacks || _selected == null) return;
            _selected.SetScale(val);
        }

        private void OnOpacitySliderChanged(float val)
        {
            if (_suppressSliderCallbacks || _selected == null) return;
            _selected.SetOpacity(val);
        }

        private void OnPosXSliderChanged(float val)
        {
            if (_suppressSliderCallbacks || _selected == null) return;
            _selected.SetNormPosition(new Vector2(val, _selected.NormPos.y), GetNormalizedSafeArea());
        }

        private void OnPosYSliderChanged(float val)
        {
            if (_suppressSliderCallbacks || _selected == null) return;
            _selected.SetNormPosition(new Vector2(_selected.NormPos.x, val), GetNormalizedSafeArea());
        }

        private void OnSensitivitySliderChanged(float val)
        {
            if (cameraController != null)
                cameraController.SetSensitivity(val, val * 0.85f, val * 0.90f);

            if (saveManager != null && saveManager.ActiveSettings != null)
            {
                saveManager.ActiveSettings.generalSensitivity = val;
                saveManager.ActiveSettings.adsSensitivity = val * 0.85f;
                saveManager.ActiveSettings.gyroSensitivity = val * 0.90f;
                saveManager.SaveSettings(saveManager.ActiveSettings);
            }
        }

        private static Rect GetNormalizedSafeArea()
        {
            Rect sa = Screen.safeArea;
            float sw = Mathf.Max(1f, Screen.width);
            float sh = Mathf.Max(1f, Screen.height);
            return new Rect(sa.xMin / sw, sa.yMin / sh, sa.width / sw, sa.height / sh);
        }

        private static HUDProfileData BuildPresetProfile(ClawPreset preset)
        {
            var p = new HUDProfileData { profileName = preset.ToString() };

            // Shared baseline matching our 16:9 / 20:9 coordinate table
            p.SetOrAddElement(new HUDElementLayoutData { elementId = "Minimap_Expandable", normX = 0.085f, normY = 0.855f, scale = 1.00f, opacity = 0.90f });
            p.SetOrAddElement(new HUDElementLayoutData { elementId = "Virtual_Joystick", normX = 0.135f, normY = 0.240f, scale = 1.05f, opacity = 0.60f });
            p.SetOrAddElement(new HUDElementLayoutData { elementId = "Right_Fire_Btn", normX = 0.840f, normY = 0.265f, scale = 1.15f, opacity = 0.75f });
            p.SetOrAddElement(new HUDElementLayoutData { elementId = "ADS_Scope_Btn", normX = 0.925f, normY = 0.430f, scale = 1.05f, opacity = 0.80f });
            p.SetOrAddElement(new HUDElementLayoutData { elementId = "Peek_Lean_Left", normX = 0.720f, normY = 0.560f, scale = 1.00f, opacity = 0.75f });
            p.SetOrAddElement(new HUDElementLayoutData { elementId = "Peek_Lean_Right", normX = 0.785f, normY = 0.560f, scale = 1.00f, opacity = 0.75f });
            p.SetOrAddElement(new HUDElementLayoutData { elementId = "Active_Skill_Btn", normX = 0.735f, normY = 0.340f, scale = 1.05f, opacity = 0.90f });
            p.SetOrAddElement(new HUDElementLayoutData { elementId = "Crouch_Slide_Btn", normX = 0.865f, normY = 0.110f, scale = 1.00f, opacity = 0.80f });
            p.SetOrAddElement(new HUDElementLayoutData { elementId = "Jump_Vault_Btn", normX = 0.935f, normY = 0.255f, scale = 1.05f, opacity = 0.80f });

            switch (preset)
            {
                case ClawPreset.TwoFinger:
                    p.leftFireMode = LeftFireMode.ScopeOnly;
                    p.SetOrAddElement(new HUDElementLayoutData { elementId = "Left_Fire_Btn", normX = 0.115f, normY = 0.625f, scale = 1.00f, opacity = 0.75f, hidden = true });
                    p.SetOrAddElement(new HUDElementLayoutData { elementId = "Right_Fire_Btn", normX = 0.835f, normY = 0.265f, scale = 1.25f, opacity = 0.80f });
                    break;

                case ClawPreset.ThreeFinger:
                    p.leftFireMode = LeftFireMode.AlwaysOn;
                    p.SetOrAddElement(new HUDElementLayoutData { elementId = "Left_Fire_Btn", normX = 0.115f, normY = 0.720f, scale = 1.20f, opacity = 0.80f });
                    p.SetOrAddElement(new HUDElementLayoutData { elementId = "Minimap_Expandable", normX = 0.225f, normY = 0.870f, scale = 0.85f, opacity = 0.90f });
                    break;

                case ClawPreset.FourFingerClaw:
                    p.leftFireMode = LeftFireMode.AlwaysOn;
                    p.SetOrAddElement(new HUDElementLayoutData { elementId = "Left_Fire_Btn", normX = 0.110f, normY = 0.740f, scale = 1.20f, opacity = 0.80f });
                    p.SetOrAddElement(new HUDElementLayoutData { elementId = "ADS_Scope_Btn", normX = 0.915f, normY = 0.730f, scale = 1.10f, opacity = 0.80f });
                    p.SetOrAddElement(new HUDElementLayoutData { elementId = "Peek_Lean_Left", normX = 0.760f, normY = 0.720f, scale = 1.00f, opacity = 0.75f });
                    p.SetOrAddElement(new HUDElementLayoutData { elementId = "Peek_Lean_Right", normX = 0.835f, normY = 0.720f, scale = 1.00f, opacity = 0.75f });
                    break;
            }

            return p;
        }
    }
}
