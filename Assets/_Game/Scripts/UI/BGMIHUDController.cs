using UnityEngine;
using UnityEngine.UI;
using TacticalBR.AI;
using TacticalBR.Combat;
using TacticalBR.Core;
using TacticalBR.Player;
using TacticalBR.Tactical;

namespace TacticalBR.UI
{
    /// <summary>
    /// BGMI-style Tactical HUD binding: top compass heading, alive/kills/cash counters,
    /// Helmet/Vest armor bars, weapon ammo readout, hitmarker X flash, and blood damage vignette.
    /// </summary>
    public sealed class BGMIHUDController : MonoBehaviour
    {
        [Header("Connected Gameplay Systems")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private PlayerVitals playerVitals;
        [SerializeField] private WeaponSystem weaponSystem;
        [SerializeField] private BotManager botManager;
        [SerializeField] private ScorestreakManager scorestreakManager;

        [Header("BGMI HUD Elements (Optional)")]
        [SerializeField] private Text compassText;
        [SerializeField] private Text aliveText;
        [SerializeField] private Text killsText;
        [SerializeField] private Text weaponBoxText;
        [SerializeField] private Image helmetFill;
        [SerializeField] private Image vestFill;
        [SerializeField] private Image hitmarkerImage;
        [SerializeField] private Image damageVignetteImage;

        private int _kills;
        private float _hitTimer;
        private float _hurtTimer;

        private void OnEnable()
        {
            GameEvents.OnHitConfirmed += HandleHitConfirmed;
            GameEvents.OnActorEliminated += HandleActorEliminated;
            if (playerVitals != null) playerVitals.OnHealthChanged += HandleHealthChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnHitConfirmed -= HandleHitConfirmed;
            GameEvents.OnActorEliminated -= HandleActorEliminated;
            if (playerVitals != null) playerVitals.OnHealthChanged -= HandleHealthChanged;
        }

        private void HandleHitConfirmed(IDamageable target, DamageInfo info)
        {
            if (info.IsZoneDamage || playerTransform == null) return;
            if (info.Attacker != null && info.Attacker.root == playerTransform.root)
            {
                _hitTimer = 0.18f;
                if (hitmarkerImage != null)
                    hitmarkerImage.color = info.HitZone == HitZone.Head ? new Color(1f, 0.85f, 0.1f, 1f) : Color.white;
            }
        }

        private void HandleActorEliminated(Transform victim, Transform killer, string weaponId)
        {
            if (playerTransform != null && killer != null && killer.root == playerTransform.root)
                _kills++;
        }

        private void HandleHealthChanged(float current, float max)
        {
            if (current < max) _hurtTimer = 0.35f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (compassText != null && playerTransform != null)
            {
                int deg = Mathf.RoundToInt(Mathf.Repeat(playerTransform.eulerAngles.y, 360f));
                string cardinal = deg < 23 || deg >= 338 ? "N" :
                                  deg < 68 ? "NE" :
                                  deg < 113 ? "E" :
                                  deg < 158 ? "SE" :
                                  deg < 203 ? "S" :
                                  deg < 248 ? "SW" :
                                  deg < 293 ? "W" : "NW";
                compassText.text = $"{cardinal} · {deg:000}°";
            }

            if (aliveText != null && botManager != null)
                aliveText.text = $"ALIVE {botManager.AliveBotCount + (playerVitals != null && playerVitals.IsAlive ? 1 : 0)}";

            if (killsText != null)
                killsText.text = $"KILLS {_kills}";

            if (weaponBoxText != null && weaponSystem != null)
            {
                string wName = string.IsNullOrEmpty(weaponSystem.Stats.weaponId) ? "M416" : weaponSystem.Stats.weaponId.ToUpperInvariant();
                weaponBoxText.text = $"{wName}  {weaponSystem.CurrentAmmoInMag}/{weaponSystem.ReserveAmmo}";
            }

            if (playerVitals != null)
            {
                if (helmetFill != null) helmetFill.fillAmount = playerVitals.HelmetTier > 0 ? Mathf.Clamp01(playerVitals.HelmetDurability / 230f) : 0f;
                if (vestFill != null) vestFill.fillAmount = playerVitals.VestTier > 0 ? Mathf.Clamp01(playerVitals.VestDurability / 300f) : 0f;
            }

            if (hitmarkerImage != null)
            {
                if (_hitTimer > 0f) _hitTimer -= dt;
                Color c = hitmarkerImage.color;
                c.a = _hitTimer > 0f ? Mathf.Clamp01(_hitTimer / 0.18f) : 0f;
                hitmarkerImage.color = c;
            }

            if (damageVignetteImage != null)
            {
                if (_hurtTimer > 0f) _hurtTimer -= dt;
                Color vc = damageVignetteImage.color;
                vc.a = _hurtTimer > 0f ? Mathf.Clamp01(_hurtTimer / 0.35f) * 0.45f : 0f;
                damageVignetteImage.color = vc;
            }
        }
    }
}
