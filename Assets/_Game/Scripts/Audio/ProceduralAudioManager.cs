using System;
using UnityEngine;
using UnityEngine.Audio;
using TacticalBR.Core;
using TacticalBR.Persistence;

namespace TacticalBR.Audio
{
    /// <summary>
    /// Complete zero-external-asset procedural audio system with optional AudioMixerGroup routing.
    /// Synthesizes weapon classes, empty mag click, vehicle engine & tire screech, footsteps,
    /// Gloo Wall deploy/shatter, Blue Zone hum, explosion, hitmarker/headshot, kill chime, and UI clicks.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class ProceduralAudioManager : MonoBehaviour
    {
        [Header("Volume & Mixer Routing (Optional)")]
        [Range(0f, 1f)][SerializeField] private float masterVolume = 0.65f;
        [SerializeField] private int sampleRate = 22050;
        [SerializeField] private AudioMixerGroup weaponsGroup;
        [SerializeField] private AudioMixerGroup vehiclesGroup;
        [SerializeField] private AudioMixerGroup uiGroup;
        [SerializeField] private AudioMixerGroup ambienceGroup;
        [SerializeField] private OfflineSaveManager saveManager;

        private AudioSource _sfxSource;
        private AudioSource _engineLoopSource;
        private AudioSource _zoneHumSource;

        private AudioClip _arShotClip;
        private AudioClip _smgShotClip;
        private AudioClip _sniperShotClip;
        private AudioClip _shotgunClip;
        private AudioClip _suppressedClip;
        private AudioClip _emptyClickClip;
        private AudioClip _glooDeployClip;
        private AudioClip _glooShatterClip;
        private AudioClip _reloadClip;
        private AudioClip _footstepClip;
        private AudioClip _tireScreechClip;
        private AudioClip _explosionClip;
        private AudioClip _hitmarkerClip;
        private AudioClip _headshotPingClip;
        private AudioClip _killChimeClip;
        private AudioClip _uiClickClip;
        private AudioClip _airstrikeSirenClip;
        private AudioClip _vehicleCrashClip;
        private AudioClip _engineLoopClip;
        private AudioClip _zoneHumClip;

        private void Awake()
        {
            _sfxSource = GetComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;
            if (weaponsGroup != null) _sfxSource.outputAudioMixerGroup = weaponsGroup;

            if (saveManager == null) saveManager = OfflineSaveManager.Instance;
            if (saveManager != null && saveManager.ActiveSettings != null)
                masterVolume = Mathf.Clamp01(saveManager.ActiveSettings.masterVolume);

            SynthesizeAllClips();
            BuildLoopSources();
        }

        private void SynthesizeAllClips()
        {
            _arShotClip = CreateNoiseBurst("SFX_AR", 0.14f, 14f, 190f, 0.55f);
            _smgShotClip = CreateNoiseBurst("SFX_SMG", 0.09f, 22f, 260f, 0.50f);
            _sniperShotClip = CreateNoiseBurst("SFX_Sniper", 0.30f, 7.5f, 110f, 0.85f);
            _shotgunClip = CreateNoiseBurst("SFX_Shotgun", 0.24f, 9.5f, 95f, 0.85f);
            _suppressedClip = CreateNoiseBurst("SFX_Suppressed", 0.08f, 26f, 110f, 0.35f);
            _emptyClickClip = CreateToneSweep("SFX_Empty", 0.045f, 920f, 640f, 0.35f);
            _glooDeployClip = CreateToneSweep("SFX_GlooDeploy", 0.28f, 220f, 880f, 0.45f);
            _glooShatterClip = CreateNoiseBurst("SFX_GlooShatter", 0.22f, 11f, 620f, 0.65f);
            _reloadClip = CreateDoubleClick("SFX_Reload", 0.18f);
            _footstepClip = CreateNoiseBurst("SFX_Footstep", 0.06f, 38f, 75f, 0.35f);
            _tireScreechClip = CreateNoiseBurst("SFX_Screech", 0.25f, 5.0f, 1450f, 0.40f);
            _explosionClip = CreateNoiseBurst("SFX_Explosion", 0.48f, 5.2f, 62f, 0.90f);
            _hitmarkerClip = CreateToneSweep("SFX_Hitmarker", 0.055f, 1650f, 1200f, 0.55f);
            _headshotPingClip = CreateToneSweep("SFX_HeadshotPing", 0.11f, 2200f, 2950f, 0.65f);
            _killChimeClip = CreateToneSweep("SFX_KillChime", 0.19f, 660f, 1320f, 0.55f);
            _uiClickClip = CreateToneSweep("SFX_UIClick", 0.04f, 1200f, 900f, 0.30f);
            _airstrikeSirenClip = CreateToneSweep("SFX_AirstrikeSiren", 0.85f, 480f, 920f, 0.55f);
            _vehicleCrashClip = CreateNoiseBurst("SFX_VehicleCrash", 0.28f, 8.5f, 85f, 0.80f);
            _engineLoopClip = CreateLoopTone("SFX_EngineLoop", 0.40f, 68f);
            _zoneHumClip = CreateLoopTone("SFX_ZoneHum", 0.55f, 112f);
        }

        private void BuildLoopSources()
        {
            GameObject engGo = new GameObject("EngineLoopAudio");
            engGo.transform.SetParent(transform, false);
            _engineLoopSource = engGo.AddComponent<AudioSource>();
            _engineLoopSource.clip = _engineLoopClip;
            _engineLoopSource.loop = true;
            _engineLoopSource.playOnAwake = false;
            _engineLoopSource.volume = 0f;
            if (vehiclesGroup != null) _engineLoopSource.outputAudioMixerGroup = vehiclesGroup;

            GameObject humGo = new GameObject("BlueZoneHumAudio");
            humGo.transform.SetParent(transform, false);
            _zoneHumSource = humGo.AddComponent<AudioSource>();
            _zoneHumSource.clip = _zoneHumClip;
            _zoneHumSource.loop = true;
            _zoneHumSource.playOnAwake = false;
            _zoneHumSource.volume = 0f;
            if (ambienceGroup != null) _zoneHumSource.outputAudioMixerGroup = ambienceGroup;
        }

        private void OnEnable()
        {
            GameEvents.OnSoundEmitted += HandleSoundEmitted;
            GameEvents.OnHitConfirmed += HandleHitConfirmed;
            GameEvents.OnActorEliminated += HandleActorEliminated;
        }

        private void OnDisable()
        {
            GameEvents.OnSoundEmitted -= HandleSoundEmitted;
            GameEvents.OnHitConfirmed -= HandleHitConfirmed;
            GameEvents.OnActorEliminated -= HandleActorEliminated;
        }

        public void SetMasterVolume(float volume) => masterVolume = Mathf.Clamp01(volume);
        public void PlayGlooWallDeploy() => PlayClip(_glooDeployClip, 0.85f);
        public void PlayEmptyClick() => PlayClip(_emptyClickClip, 0.55f);
        public void PlayUiClick() => PlayClip(_uiClickClip, 0.45f);
        public void PlayTireScreech() => PlayClip(_tireScreechClip, 0.55f);

        public void UpdateVehicleEngine(bool occupied, float speedNormalized)
        {
            if (_engineLoopSource == null) return;
            if (occupied && !_engineLoopSource.isPlaying) _engineLoopSource.Play();
            if (!occupied && _engineLoopSource.isPlaying) _engineLoopSource.Stop();
            _engineLoopSource.pitch = Mathf.Lerp(0.8f, 2.2f, Mathf.Clamp01(speedNormalized));
            _engineLoopSource.volume = occupied ? masterVolume * 0.25f : 0f;
        }

        public void UpdateZoneHum(bool active)
        {
            if (_zoneHumSource == null) return;
            if (active && !_zoneHumSource.isPlaying) _zoneHumSource.Play();
            if (!active && _zoneHumSource.isPlaying) _zoneHumSource.Stop();
            _zoneHumSource.volume = active ? masterVolume * 0.20f : 0f;
        }

        private void HandleSoundEmitted(SoundEvent evt)
        {
            switch (evt.Type)
            {
                case SoundType.Gunshot: PlayClip(SelectWeaponClip(evt.Tag), 0.85f); break;
                case SoundType.SuppressedShot: PlayClip(_suppressedClip, 0.60f); break;
                case SoundType.Reload: PlayClip(_reloadClip, 0.65f); break;
                case SoundType.EmptyClick: PlayClip(_emptyClickClip, 0.55f); break;
                case SoundType.Footstep: PlayClip(_footstepClip, 0.26f); break;
                case SoundType.GlooDeploy: PlayClip(_glooDeployClip, 0.82f); break;
                case SoundType.GlooShatter: PlayClip(_glooShatterClip, 0.80f); break;
                case SoundType.TireScreech: PlayClip(_tireScreechClip, 0.55f); break;
                case SoundType.Explosion: PlayClip(_explosionClip, 0.95f); break;
                case SoundType.UiClick: PlayClip(_uiClickClip, 0.45f); break;
                case SoundType.AirstrikeSiren: PlayClip(_airstrikeSirenClip, 0.85f); break;
                case SoundType.VehicleCrash: PlayClip(_vehicleCrashClip, 0.85f); break;
            }
        }

        private AudioClip SelectWeaponClip(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return _arShotClip;
            if (tag.IndexOf("awm", StringComparison.OrdinalIgnoreCase) >= 0 || tag.IndexOf("kar", StringComparison.OrdinalIgnoreCase) >= 0)
                return _sniperShotClip;
            if (tag.IndexOf("m870", StringComparison.OrdinalIgnoreCase) >= 0 || tag.IndexOf("shot", StringComparison.OrdinalIgnoreCase) >= 0)
                return _shotgunClip;
            if (tag.IndexOf("mp", StringComparison.OrdinalIgnoreCase) >= 0 || tag.IndexOf("p90", StringComparison.OrdinalIgnoreCase) >= 0 || tag.IndexOf("vec", StringComparison.OrdinalIgnoreCase) >= 0)
                return _smgShotClip;
            return _arShotClip;
        }

        private void HandleHitConfirmed(IDamageable target, DamageInfo info)
        {
            if (info.IsZoneDamage) return;
            PlayClip(info.HitZone == HitZone.Head ? _headshotPingClip : _hitmarkerClip, info.HitZone == HitZone.Head ? 0.90f : 0.72f);
        }

        private void HandleActorEliminated(Transform victim, Transform killer, string weaponId)
        {
            if (killer != null) PlayClip(_killChimeClip, 0.72f);
        }

        private void PlayClip(AudioClip clip, float scale)
        {
            if (_sfxSource != null && clip != null)
                _sfxSource.PlayOneShot(clip, masterVolume * scale);
        }

        private AudioClip CreateNoiseBurst(string clipName, float duration, float decayRate, float punchHz, float noiseMix)
        {
            int samples = Mathf.Max(64, Mathf.RoundToInt(sampleRate * duration));
            float[] data = new float[samples];
            var rng = new System.Random(clipName.GetHashCode());

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float env = Mathf.Exp(-t * decayRate);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float thump = Mathf.Sin(2f * Mathf.PI * punchHz * t) * Mathf.Exp(-t * decayRate * 1.4f);
                data[i] = Mathf.Clamp((noise * noiseMix + thump * 0.65f) * env, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(clipName, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip CreateToneSweep(string clipName, float duration, float startHz, float endHz, float amplitude)
        {
            int samples = Mathf.Max(64, Mathf.RoundToInt(sampleRate * duration));
            float[] data = new float[samples];
            float phase = 0f;

            for (int i = 0; i < samples; i++)
            {
                float progress = (float)i / samples;
                float hz = Mathf.Lerp(startHz, endHz, progress);
                phase += (2f * Mathf.PI * hz) / sampleRate;
                float env = Mathf.Sin(progress * Mathf.PI);
                data[i] = Mathf.Sin(phase) * env * amplitude;
            }

            AudioClip clip = AudioClip.Create(clipName, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip CreateLoopTone(string clipName, float duration, float baseHz)
        {
            int samples = Mathf.Max(128, Mathf.RoundToInt(sampleRate * duration));
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                data[i] = (Mathf.Sin(2f * Mathf.PI * baseHz * t) * 0.55f +
                           Mathf.Sin(2f * Mathf.PI * baseHz * 2f * t) * 0.25f) * 0.6f;
            }

            AudioClip clip = AudioClip.Create(clipName, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip CreateDoubleClick(string clipName, float duration)
        {
            int samples = Mathf.Max(64, Mathf.RoundToInt(sampleRate * duration));
            float[] data = new float[samples];
            var rng = new System.Random(7731);
            int firstClick = samples / 5;
            int secondClick = (samples * 3) / 5;

            for (int i = 0; i < samples; i++)
            {
                float val = 0f;
                int d1 = i - firstClick;
                int d2 = i - secondClick;
                if (d1 >= 0 && d1 < 320) val += (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-d1 / 70f) * 0.7f;
                if (d2 >= 0 && d2 < 420) val += (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-d2 / 90f) * 0.85f;
                data[i] = Mathf.Clamp(val, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(clipName, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
