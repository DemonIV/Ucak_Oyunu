using TMPro;
using UcakOyunu.Flight;
using UnityEngine;
using UnityEngine.UI;

namespace UcakOyunu.UI
{
    /// <summary>Uçuş sırasında hız, irtifa ve boost deposunu gösterir.</summary>
    public sealed class FlightHud : MonoBehaviour
    {
        [SerializeField] private AircraftController target;
        [SerializeField] private TMP_Text speedText;
        [SerializeField] private TMP_Text altitudeText;
        [SerializeField] private TMP_Text aircraftNameText;
        [SerializeField] private Image boostFill;
        [SerializeField] private GameObject crashedPanel;
        [Tooltip("Tutunma kaybı uyarısı (hız çok düştüğünde)")]
        [SerializeField] private GameObject stallWarning;
        [SerializeField] private Color boostReadyColor = new Color(0.2f, 0.85f, 1f);
        [SerializeField] private Color boostActiveColor = new Color(1f, 0.55f, 0.1f);

        private int _lastSpeed = int.MinValue;
        private int _lastAltitude = int.MinValue;

        public void SetTarget(AircraftController aircraft)
        {
            target = aircraft;
            if (aircraftNameText != null)
                aircraftNameText.text = aircraft != null && aircraft.Data != null ? aircraft.Data.displayName : string.Empty;
        }

        private void Start() => SetTarget(target);

        private void Update()
        {
            if (target == null) return;

            int speed = target.DisplaySpeed;
            if (speed != _lastSpeed && speedText != null)
            {
                _lastSpeed = speed;
                speedText.SetText("{0} km/sa", speed);
            }

            int altitude = Mathf.RoundToInt(target.Altitude);
            if (altitude != _lastAltitude && altitudeText != null)
            {
                _lastAltitude = altitude;
                altitudeText.SetText("İRTİFA {0} m", altitude);
            }

            if (boostFill != null)
            {
                boostFill.fillAmount = target.BoostEnergy01;
                boostFill.color = target.IsBoosting ? boostActiveColor : boostReadyColor;
            }

            if (crashedPanel != null && crashedPanel.activeSelf != target.IsCrashed)
                crashedPanel.SetActive(target.IsCrashed);

            bool stalled = target.IsStalled && !target.IsCrashed;
            if (stallWarning != null && stallWarning.activeSelf != stalled) stallWarning.SetActive(stalled);
        }
    }
}
