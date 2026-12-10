using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UcakOyunu.UI
{
    /// <summary>Kaza sonrası: reklamla devam et / tekrar / bitir.</summary>
    public sealed class CrashPanel : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private TMP_Text infoText;
        [SerializeField] private Button reviveButton;
        [SerializeField] private Button retryButton;
        [SerializeField] private Button giveUpButton;
        [Tooltip("Panel kutusu: devam hakkı yokken kısaltılır (boşluk kalmasın)")]
        [SerializeField] private RectTransform box;
        [SerializeField] private float heightWithoutRevive = 410f;

        private float _fullHeight = -1f;

        public event Action ReviveClicked;
        public event Action RetryClicked;
        public event Action GiveUpClicked;

        private void Awake()
        {
            reviveButton.onClick.AddListener(() => ReviveClicked?.Invoke());
            retryButton.onClick.AddListener(() => RetryClicked?.Invoke());
            giveUpButton.onClick.AddListener(() => GiveUpClicked?.Invoke());
            Hide();
        }

        /// <param name="progress">Şimdiye kadarki ilerleme ("Halka 3/10").</param>
        public void Show(bool canRevive, string progress)
        {
            root.SetActive(true);
            reviveButton.gameObject.SetActive(canRevive);
            if (box != null)
            {
                if (_fullHeight < 0f) _fullHeight = box.sizeDelta.y;
                box.sizeDelta = new Vector2(box.sizeDelta.x, canRevive ? _fullHeight : heightWithoutRevive);
            }
            if (infoText != null)
                infoText.text = canRevive
                    ? $"{progress}  ·  Kısa bir reklamla kaldığın yerden devam et!"
                    : $"{progress}  ·  Bu turdaki devam hakkını kullandın.";
        }

        public void Hide() => root.SetActive(false);
    }
}
