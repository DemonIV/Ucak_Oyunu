using TMPro;
using UcakOyunu.Meta;
using UnityEngine;
using UnityEngine.UI;

namespace UcakOyunu.UI
{
    /// <summary>Ayarlar panelinden açılan Krediler ekranı (model ve yazı tipi lisans kredileri).</summary>
    public sealed class CreditsPanel : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private TMP_Text body;
        [SerializeField] private Button closeButton;

        private void Awake()
        {
            closeButton.onClick.AddListener(Hide);
            root.SetActive(false);
        }

        public void Show()
        {
            // Kayıt servisini başlatmadan sadece veriyi oku.
            var config = Resources.Load<GameConfig>(GameConfig.ResourcePath);
            body.text = CreditsText.Build(config != null ? config.aircraft : null);
            transform.SetAsLastSibling(); // sahne kurucuları ayarlar panelini sona taşıyor; krediler onun üstünde açılmalı
            root.SetActive(true);
        }

        public void Hide() => root.SetActive(false);
    }
}
