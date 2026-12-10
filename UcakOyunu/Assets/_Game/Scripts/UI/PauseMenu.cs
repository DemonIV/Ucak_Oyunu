using System;
using UnityEngine;
using UnityEngine.UI;

namespace UcakOyunu.UI
{
    public sealed class PauseMenu : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button hangarButton;
        [SerializeField] private SettingsPanel settings;

        public event Action ResumeClicked;
        public event Action RestartClicked;
        public event Action HangarClicked;

        private void Awake()
        {
            resumeButton.onClick.AddListener(() => ResumeClicked?.Invoke());
            restartButton.onClick.AddListener(() => RestartClicked?.Invoke());
            hangarButton.onClick.AddListener(() => HangarClicked?.Invoke());
            if (settingsButton != null && settings != null) settingsButton.onClick.AddListener(settings.Show);
            Hide();
        }

        public void Show() => root.SetActive(true);

        public void Hide()
        {
            root.SetActive(false);
            if (settings != null) settings.Hide();
        }
    }
}
