using UnityEngine;
using UnityEngine.UI;
using TacticalBR.Vehicles;

namespace TacticalBR.UI
{
    /// <summary>
    /// Binds an active VehicleController's speed (km/h), HP, fuel, tire count, and Exit button to HUD.
    /// Automatically shows/hides the vehicle overlay panel when the player enters or exits.
    /// </summary>
    public sealed class VehicleHUDController : MonoBehaviour
    {
        [SerializeField] private GameObject vehiclePanelRoot;
        [SerializeField] private Text speedText;
        [SerializeField] private Image healthFillImage;
        [SerializeField] private Image fuelFillImage;
        [SerializeField] private Text tiresText;
        [SerializeField] private Button exitButton;
        [SerializeField] private VehicleController activeVehicle;

        private void Awake()
        {
            if (exitButton != null)
                exitButton.onClick.AddListener(TriggerExitFromUI);

            if (activeVehicle != null)
                BindVehicle(activeVehicle);
            else if (vehiclePanelRoot != null)
                vehiclePanelRoot.SetActive(false);
        }

        public void BindVehicle(VehicleController vehicle)
        {
            if (activeVehicle != null)
                activeVehicle.OnOccupancyChanged -= HandleOccupancyChanged;

            activeVehicle = vehicle;
            if (activeVehicle != null)
            {
                activeVehicle.OnOccupancyChanged += HandleOccupancyChanged;
                if (vehiclePanelRoot != null)
                    vehiclePanelRoot.SetActive(activeVehicle.IsOccupied);
            }
            else if (vehiclePanelRoot != null)
            {
                vehiclePanelRoot.SetActive(false);
            }
        }

        public void TriggerExitFromUI()
        {
            if (activeVehicle != null && activeVehicle.IsOccupied)
                activeVehicle.ExitVehicle();
        }

        private void HandleOccupancyChanged(VehicleController v, bool occupied)
        {
            if (vehiclePanelRoot != null)
                vehiclePanelRoot.SetActive(occupied);
        }

        private void Update()
        {
            if (activeVehicle == null || !activeVehicle.IsOccupied) return;

            if (speedText != null)
                speedText.text = $"{Mathf.RoundToInt(activeVehicle.CurrentSpeedKmh)} km/h";
            if (healthFillImage != null)
                healthFillImage.fillAmount = activeVehicle.HealthNormalized;
            if (fuelFillImage != null)
                fuelFillImage.fillAmount = activeVehicle.FuelNormalized;
            if (tiresText != null)
                tiresText.text = $"TIRES {activeVehicle.IntactTireCount}";
        }
    }
}
