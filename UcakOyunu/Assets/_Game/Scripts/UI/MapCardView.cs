using System;
using TMPro;
using UcakOyunu.World;
using UnityEngine;
using UnityEngine.UI;

namespace UcakOyunu.UI
{
    /// <summary>Harita seçiminde tek bir harita kartı: önizleme, ad, modlar, kilit ve altında GÜNDÜZ / GECE düğmeleri.</summary>
    public sealed class MapCardView : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image frame;
        [SerializeField] private Image preview;
        [SerializeField] private Image previewShade;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text infoText;
        [SerializeField] private GameObject lockBadge;
        [SerializeField] private TMP_Text lockText;
        [SerializeField] private Button dayButton;
        [SerializeField] private Button nightButton;
        [SerializeField] private Image dayImage;
        [SerializeField] private Image nightImage;
        [SerializeField] private Color selectedFrame = new Color(0.95f, 0.55f, 0.1f, 1f);
        [SerializeField] private Color idleFrame = new Color(0.12f, 0.16f, 0.22f, 0.95f);
        [SerializeField] private Color timeActive = new Color(0.95f, 0.55f, 0.1f, 1f);
        [SerializeField] private Color timeIdle = new Color(0.18f, 0.21f, 0.27f, 0.95f);

        private MapData _map;

        public MapData Map => _map;
        public event Action<MapData> Clicked;
        public event Action<MapData, bool> TimeClicked;

        private void Awake()
        {
            button.onClick.AddListener(() => { if (_map != null) Clicked?.Invoke(_map); });
            dayButton.onClick.AddListener(() => { if (_map != null) TimeClicked?.Invoke(_map, false); });
            nightButton.onClick.AddListener(() => { if (_map != null) TimeClicked?.Invoke(_map, true); });
        }

        public void Show(MapData map, bool unlocked, bool selected, bool night, string modes)
        {
            _map = map;
            gameObject.SetActive(map != null);
            if (map == null) return;

            nameText.text = TextUtil.UpperTr(map.displayName);
            infoText.text = modes;
            var sprite = map.Preview(night);
            preview.sprite = sprite;
            preview.color = sprite != null ? Color.white : map.accent * 0.55f + new Color(0f, 0f, 0f, 0.45f);
            if (previewShade != null) previewShade.color = new Color(0f, 0f, 0f, unlocked ? 0f : 0.55f);
            frame.color = selected ? selectedFrame : idleFrame;
            lockBadge.SetActive(!unlocked);
            if (lockText != null) lockText.text = $"SEVİYE {map.requiredLevel}";
            bool showTime = unlocked;
            dayButton.gameObject.SetActive(showTime);
            nightButton.gameObject.SetActive(showTime);
            dayImage.color = selected && !night ? timeActive : timeIdle;
            nightImage.color = selected && night ? timeActive : timeIdle;
        }
    }
}
