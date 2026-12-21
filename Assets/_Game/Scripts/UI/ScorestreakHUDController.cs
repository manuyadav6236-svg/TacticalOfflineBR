using UnityEngine;
using UnityEngine.UI;
using TacticalBR.Tactical;

namespace TacticalBR.UI
{
    /// <summary>
    /// Connects ScorestreakManager cash, UAV/CarePackage/Airstrike callout buttons, and warning banner.
    /// </summary>
    public sealed class ScorestreakHUDController : MonoBehaviour
    {
        [SerializeField] private ScorestreakManager scorestreakManager;
        [SerializeField] private Text cashText;
        [SerializeField] private Text calloutBannerText;
        [SerializeField] private Button uavButton;
        [SerializeField] private Button carePackageButton;
        [SerializeField] private Button airstrikeButton;

        private float _bannerTimer;

        private void Awake()
        {
            if (scorestreakManager == null)
                scorestreakManager = GetComponentInParent<ScorestreakManager>();

            if (uavButton != null && scorestreakManager != null)
                uavButton.onClick.AddListener(scorestreakManager.TriggerUavFromUI);
            if (carePackageButton != null && scorestreakManager != null)
                carePackageButton.onClick.AddListener(scorestreakManager.TriggerCarePackageFromUI);
            if (airstrikeButton != null && scorestreakManager != null)
                airstrikeButton.onClick.AddListener(scorestreakManager.TriggerAirstrikeFromUI);
        }

        private void OnEnable()
        {
            if (scorestreakManager == null) return;
            scorestreakManager.OnCashChanged += HandleCashChanged;
            scorestreakManager.OnStreakTriggered += HandleStreakTriggered;
            scorestreakManager.OnAirstrikeWarning += HandleAirstrikeWarning;
            HandleCashChanged(scorestreakManager.CurrentCash);
        }

        private void OnDisable()
        {
            if (scorestreakManager == null) return;
            scorestreakManager.OnCashChanged -= HandleCashChanged;
            scorestreakManager.OnStreakTriggered -= HandleStreakTriggered;
            scorestreakManager.OnAirstrikeWarning -= HandleAirstrikeWarning;
        }

        private void HandleCashChanged(int cash)
        {
            if (cashText != null) cashText.text = $"${cash}";
            if (scorestreakManager == null) return;
            if (uavButton != null) uavButton.interactable = cash >= scorestreakManager.UavCost;
            if (carePackageButton != null) carePackageButton.interactable = cash >= scorestreakManager.CarePackageCost;
            if (airstrikeButton != null) airstrikeButton.interactable = cash >= scorestreakManager.AirstrikeCost;
        }

        private void HandleStreakTriggered(ScorestreakType streak)
        {
            ShowCallout(streak switch
            {
                ScorestreakType.UavScan => "UAV SCAN ACTIVE!",
                ScorestreakType.CarePackage => "CARE PACKAGE INBOUND!",
                _ => "AIRSTRIKE CALLED!"
            }, 2.5f);
        }

        private void HandleAirstrikeWarning(Vector3 target)
        {
            ShowCallout("INCOMING AIRSTRIKE!", 2.5f);
        }

        private void ShowCallout(string message, float duration)
        {
            if (calloutBannerText == null) return;
            calloutBannerText.text = message;
            calloutBannerText.gameObject.SetActive(true);
            _bannerTimer = duration;
        }

        private void Update()
        {
            if (_bannerTimer <= 0f || calloutBannerText == null) return;
            _bannerTimer -= Time.deltaTime;
            if (_bannerTimer <= 0f)
                calloutBannerText.gameObject.SetActive(false);
        }
    }
}
