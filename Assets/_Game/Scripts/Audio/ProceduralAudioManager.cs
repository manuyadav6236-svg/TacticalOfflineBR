using UnityEngine;
using TacticalBR.Core;

namespace TacticalBR.Audio
{
    /// <summary>
    /// Self-contained procedural fallback audio synthesizer using AudioClip.Create.
    /// Generates gunshot, suppressed shot, Gloo Wall deploy, reload, footstep, explosion,
    /// and hitmarker/headshot clips in memory so the project plays crisp audio with ZERO external MP3/WAV files.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class ProceduralAudioManager : MonoBehaviour
    {
        [Header("Playback Volume")]
        [Range(0f, 1f)][SerializeField] private float masterVolume = 0.65f;
        [SerializeField] private int sampleRate = 22050;

        private AudioSource _audioSource;
        private AudioClip _gunshotClip;
        private AudioClip _suppressedClip;
        private AudioClip _glooDeployClip;
        private AudioClip _reloadClip;
        private AudioClip _footstepClip;
        private AudioClip _explosionClip;
        private AudioClip _hitmarkerClip;
        private AudioClip _headshotPingClip;

        private void Awake()
        {
            _audioSource = GetComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0f;

            _gunshotClip = CreateNoiseBurst("SFX_Gunshot", 0.14f, 14f, 190f);
            _suppressedClip = CreateNoiseBurst("SFX_Suppressed", 0.08f, 26f, 110f);
            _glooDeployClip = CreateToneSweep("SFX_GlooWall", 0.28f, 220f, 880f, 0.45f);
            _reloadClip = CreateDoubleClick("SFX_Reload", 0.18f);
            _footstepClip = CreateNoiseBurst("SFX_Footstep", 0.06f, 38f, 75f);
            _explosionClip = CreateNoiseBurst("SFX_Explosion", 0.45f, 5.5f, 65f);
            _hitmarkerClip = CreateToneSweep("SFX_Hitmarker", 0.055f, 1650f, 1200f, 0.55f);
            _headshotPingClip = CreateToneSweep("SFX_HeadshotPing", 0.11f, 2200f, 2950f, 0.65f);
        }

        private void OnEnable()
        {
            GameEvents.OnSoundEmitted += HandleSoundEmitted;
            GameEvents.OnHitConfirmed += HandleHitConfirmed;
        }

        private void OnDisable()
        {
            GameEvents.OnSoundEmitted -= HandleSoundEmitted;
            GameEvents.OnHitConfirmed -= HandleHitConfirmed;
        }

        public void SetMasterVolume(float volume)
        {
            masterVolume = Mathf.Clamp01(volume);
        }

        public void PlayGlooWallDeploy()
        {
            PlayClip(_glooDeployClip, 0.85f);
        }

        private void HandleSoundEmitted(SoundEvent evt)
        {
            switch (evt.Type)
            {
                case SoundType.Gunshot: PlayClip(_gunshotClip, 0.85f); break;
                case SoundType.SuppressedShot: PlayClip(_suppressedClip, 0.60f); break;
                case SoundType.Reload: PlayClip(_reloadClip, 0.65f); break;
                case SoundType.Footstep: PlayClip(_footstepClip, 0.28f); break;
                case SoundType.Explosion: PlayClip(_explosionClip, 0.95f); break;
            }
        }

        private void HandleHitConfirmed(IDamageable target, DamageInfo info)
        {
            if (info.IsZoneDamage) return;
            if (info.HitZone == HitZone.Head)
                PlayClip(_headshotPingClip, 0.90f);
            else
                PlayClip(_hitmarkerClip, 0.72f);
        }

        private void PlayClip(AudioClip clip, float scale)
        {
            if (_audioSource != null && clip != null)
                _audioSource.PlayOneShot(clip, masterVolume * scale);
        }

        private AudioClip CreateNoiseBurst(string clipName, float duration, float decayRate, float punchHz)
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
                data[i] = Mathf.Clamp((noise * 0.55f + thump * 0.65f) * env, -1f, 1f);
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

                if (d1 >= 0 && d1 < 320)
                    val += (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-d1 / 70f) * 0.7f;
                if (d2 >= 0 && d2 < 420)
                    val += (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-d2 / 90f) * 0.85f;

                data[i] = Mathf.Clamp(val, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(clipName, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
