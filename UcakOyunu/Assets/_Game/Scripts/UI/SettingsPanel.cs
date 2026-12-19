using System;
using TMPro;
using UcakOyunu.Core;
using UnityEngine;
using UnityEngine.UI;

namespace UcakOyunu.UI
{
    /// <summary>Kontrol ayarları (joystick/eğim, ters dikey, hassasiyet, kanat düzeltme, otomatik ateş), ilerleme sıfırlama, krediler.</summary>
    public sealed class SettingsPanel : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private Button schemeButton;
        [SerializeField] private TMP_Text schemeLabel;
        [SerializeField] private Button invertButton;
        [SerializeField] private TMP_Text invertLabel;
        [SerializeField] private Button autoLevelButton;
        [SerializeField] private TMP_Text autoLevelLabel;
        [SerializeField] private Button autoFireButton;
        [SerializeField] private TMP_Text autoFireLabel;
        [SerializeField] private Slider sensitivitySlider;
        [SerializeField] private TMP_Text sensitivityLabel;
        [SerializeField] private Button resetButton;
        [SerializeField] private TMP_Text resetLabel;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button creditsButton;
        [SerializeField] private CreditsPanel creditsPanel;

        private float _resetArmedUntil;

        /// <summary>İlerleme sıfırlandığında (Hangar ekranı yenilensin diye).</summary>
        public event Action ProgressReset;

        private void Awake()
        {
            schemeButton.onClick.AddListener(() =>
            {
                GameSettings.ControlScheme = GameSettings.ControlScheme == ControlScheme.Joystick
                    ? ControlScheme.Tilt
                    : ControlScheme.Joystick;
                Refresh();
            });
            invertButton.onClick.AddListener(() =>
            {
                GameSettings.InvertPitch = !GameSettings.InvertPitch;
                Refresh();
            });
            autoLevelButton.onClick.AddListener(() =>
            {
                GameSettings.AutoLevel = !GameSettings.AutoLevel;
                Refresh();
            });
            autoFireButton.onClick.AddListener(() =>
            {
                GameSettings.AutoFire = !GameSettings.AutoFire;
                Refresh();
            });
            sensitivitySlider.minValue = 0.5f;
            sensitivitySlider.maxValue = 2f;
            sensitivitySlider.onValueChanged.AddListener(v =>
            {
                GameSettings.Sensitivity = v;
                sensitivityLabel.SetText("HASSASİYET  {0:1}", v);
            });
            if (resetButton != null) resetButton.onClick.AddListener(OnResetClicked);
            closeButton.onClick.AddListener(Hide);
            if (creditsButton != null && creditsPanel != null) creditsButton.onClick.AddListener(creditsPanel.Show);
            root.SetActive(false);
        }

        public void Show()
        {
            root.SetActive(true);
            _resetArmedUntil = 0f;
            Refresh();
        }

        public void Hide() => root.SetActive(false);

        private void Refresh()
        {
            schemeLabel.text = GameSettings.ControlScheme == ControlScheme.Joystick
                ? "KONTROL: JOYSTICK"
                : "KONTROL: TELEFONU EĞ";
            invertLabel.text = GameSettings.InvertPitch ? "DİKEY EKSEN: TERS" : "DİKEY EKSEN: NORMAL";
            autoLevelLabel.text = GameSettings.AutoLevel ? "KANAT DÜZELTME: AÇIK" : "KANAT DÜZELTME: KAPALI";
            autoFireLabel.text = GameSettings.AutoFire ? "OTOMATİK ATEŞ: AÇIK" : "OTOMATİK ATEŞ: KAPALI";
            sensitivitySlider.SetValueWithoutNotify(GameSettings.Sensitivity);
            sensitivityLabel.SetText("HASSASİYET  {0:1}", GameSettings.Sensitivity);
            if (resetLabel != null) resetLabel.text = "İLERLEMEYİ SIFIRLA";
        }

        private void OnResetClicked()
        {
            // İki aşamalı onay: ilk dokunuş uyarır, 3 sn içinde ikinci dokunuş siler.
            if (Time.unscaledTime > _resetArmedUntil)
            {
                _resetArmedUntil = Time.unscaledTime + 3f;
                resetLabel.text = "EMİN MİSİN? TEKRAR DOKUN";
                return;
            }

            GameServices.ResetProgress();
            _resetArmedUntil = 0f;
            resetLabel.text = "SIFIRLANDI";
            ProgressReset?.Invoke();
        }
    }
}
