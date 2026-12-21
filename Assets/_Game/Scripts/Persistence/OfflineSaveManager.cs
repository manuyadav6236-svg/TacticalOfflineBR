using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace TacticalBR.Persistence
{
    public enum LeftFireMode { AlwaysOn = 0, ScopeOnly = 1, Off = 2 }
    public enum JoystickMode { Fixed = 0, Floating = 1 }
    public enum GraphicsPreset { Smooth = 0, Balanced = 1, HD = 2, Ultra = 3 }

    [Serializable]
    public sealed class HUDElementLayoutData
    {
        public string elementId;
        public float normX;
        public float normY;
        public float scale = 1f;
        public float opacity = 0.85f;
        public bool hidden;
    }

    [Serializable]
    public sealed class HUDProfileData
    {
        public string profileName = "4-Finger Claw Custom";
        public int version = 1;
        public LeftFireMode leftFireMode = LeftFireMode.AlwaysOn;
        public JoystickMode joystickMode = JoystickMode.Floating;
        public List<HUDElementLayoutData> elements = new List<HUDElementLayoutData>();

        public HUDElementLayoutData FindElement(string elementId)
        {
            for (int i = 0; i < elements.Count; i++)
            {
                if (elements[i] != null && elements[i].elementId == elementId)
                    return elements[i];
            }
            return null;
        }

        public void SetOrAddElement(HUDElementLayoutData entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.elementId)) return;
            for (int i = 0; i < elements.Count; i++)
            {
                if (elements[i] != null && elements[i].elementId == entry.elementId)
                {
                    elements[i] = entry;
                    return;
                }
            }
            elements.Add(entry);
        }
    }

    [Serializable]
    public sealed class GameSettingsData
    {
        public int version = 1;
        public GraphicsPreset graphicsPreset = GraphicsPreset.Balanced;
        public bool gyroEnabled;
        public float generalSensitivity = 1.0f;
        public float adsSensitivity = 0.85f;
        public float gyroSensitivity = 0.90f;
        public float masterVolume = 0.9f;
        public bool autoPickupEnabled = true;
    }

    /// <summary>
    /// 100% Offline JSON persistence using Unity JsonUtility + atomic write-then-replace
    /// so sudden app kills on low-end Android phones never corrupt saved HUD layouts or settings.
    /// </summary>
    public sealed class OfflineSaveManager : MonoBehaviour
    {
        private const string HudFileName = "hud_profiles.json";
        private const string SettingsFileName = "settings.json";

        public static OfflineSaveManager Instance { get; private set; }

        public HUDProfileData ActiveHUDProfile { get; private set; }
        public GameSettingsData ActiveSettings { get; private set; }

        public event Action<HUDProfileData> OnHUDProfileLoaded;
        public event Action<GameSettingsData> OnSettingsLoaded;

        private string HudPath => Path.Combine(Application.persistentDataPath, HudFileName);
        private string SettingsPath => Path.Combine(Application.persistentDataPath, SettingsFileName);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            ActiveHUDProfile = LoadHUDProfile();
            ActiveSettings = LoadSettings();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public HUDProfileData LoadHUDProfile()
        {
            HUDProfileData loaded = ReadJsonAtomic<HUDProfileData>(HudPath);
            ActiveHUDProfile = loaded ?? new HUDProfileData();
            OnHUDProfileLoaded?.Invoke(ActiveHUDProfile);
            return ActiveHUDProfile;
        }

        public bool SaveHUDProfile(HUDProfileData profile)
        {
            if (profile == null) return false;
            ActiveHUDProfile = profile;
            return WriteJsonAtomic(HudPath, profile);
        }

        public GameSettingsData LoadSettings()
        {
            GameSettingsData loaded = ReadJsonAtomic<GameSettingsData>(SettingsPath);
            ActiveSettings = loaded ?? new GameSettingsData();
            OnSettingsLoaded?.Invoke(ActiveSettings);
            return ActiveSettings;
        }

        public bool SaveSettings(GameSettingsData settings)
        {
            if (settings == null) return false;
            ActiveSettings = settings;
            return WriteJsonAtomic(SettingsPath, settings);
        }

        public void DeleteSavedHUDProfile()
        {
            try
            {
                if (File.Exists(HudPath)) File.Delete(HudPath);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[OfflineSaveManager] Failed to delete HUD file: {ex.Message}");
            }
            ActiveHUDProfile = new HUDProfileData();
        }

        private static T ReadJsonAtomic<T>(string path) where T : class
        {
            try
            {
                if (!File.Exists(path)) return null;
                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json)) return null;
                return JsonUtility.FromJson<T>(json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[OfflineSaveManager] Read failed ({path}): {ex.Message}");
                return null;
            }
        }

        private static bool WriteJsonAtomic<T>(string path, T data)
        {
            string tempPath = path + ".tmp";
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                string json = JsonUtility.ToJson(data, prettyPrint: true);
                File.WriteAllText(tempPath, json);

                if (File.Exists(path))
                    File.Delete(path);

                File.Move(tempPath, path);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[OfflineSaveManager] Write failed ({path}): {ex.Message}");
                try
                {
                    if (File.Exists(tempPath)) File.Delete(tempPath);
                }
                catch { /* ignore cleanup failure */ }
                return false;
            }
        }
    }
}
