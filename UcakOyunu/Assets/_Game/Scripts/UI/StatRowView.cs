using System;
using TMPro;
using UcakOyunu.Data;
using UnityEngine;
using UnityEngine.UI;

namespace UcakOyunu.UI
{
    /// <summary>Garajda bir stat satırı: çubuk (taban + yükseltme), değer, seviye noktaları, yükselt düğmesi.</summary>
    public sealed class StatRowView : MonoBehaviour
    {
        [SerializeField] private StatType stat;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private Image baseFill;
        [SerializeField] private Image upgradeFill;
        [SerializeField] private TMP_Text valueText;
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private Button upgradeButton;
        [SerializeField] private TMP_Text costText;
        [SerializeField] private Color affordableColor = new Color(1f, 0.85f, 0.35f);
        [SerializeField] private Color expensiveColor = new Color(1f, 0.45f, 0.4f);

        public event Action<StatType> UpgradeClicked;
        public StatType Stat => stat;

        private void Awake()
        {
            upgradeButton.onClick.AddListener(() => UpgradeClicked?.Invoke(stat));
            if (nameText != null) nameText.text = StatNames.Get(stat);
        }

        /// <param name="cost">-1 = maks seviye</param>
        public void Show(int baseValue, int upgradedValue, int level, int maxLevel, int cost, bool owned, bool canAfford)
        {
            baseFill.fillAmount = baseValue / 100f;
            upgradeFill.fillAmount = upgradedValue / 100f;
            int bonus = upgradedValue - baseValue;
            valueText.text = bonus > 0 ? $"{upgradedValue} <color=#7CFF8A>+{bonus}</color>" : upgradedValue.ToString();

            levelText.text = new string('●', Mathf.Clamp(level, 0, maxLevel)) + new string('○', Mathf.Max(0, maxLevel - level));

            bool maxed = cost < 0;
            upgradeButton.gameObject.SetActive(owned && !maxed);
            if (owned && !maxed)
            {
                costText.text = TextUtil.Coins(cost);
                costText.color = canAfford ? affordableColor : expensiveColor;
            }
        }
    }

    public static class StatNames
    {
        public static string Get(StatType stat) => stat switch
        {
            StatType.Speed => "HIZ",
            StatType.Acceleration => "İVME",
            StatType.Maneuver => "MANEVRA",
            StatType.Durability => "DAYANIKLILIK",
            StatType.Firepower => "ATEŞ GÜCÜ",
            _ => stat.ToString()
        };
    }
}
