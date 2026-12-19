using TMPro;
using UcakOyunu.UI;
using UnityEngine;
using UnityEngine.UI;

namespace UcakOyunu.EditorTools
{
    /// <summary>Birden çok sahnede kullanılan modal paneller (ayarlar vb.).</summary>
    public static class MenuPanels
    {
        /// <summary>
        /// Tam ekran panel kurar: her zaman aktif bir sahip obje (bileşen burada) + açılıp kapanan "Root"
        /// (karartma + ortadaki kutu). Kutunun Transform'unu döndürür.
        /// </summary>
        public static Transform Modal(Transform canvas, string name, Vector2 size, out GameObject owner, out GameObject root)
        {
            owner = UiKit.Stretch(canvas, name).gameObject;
            root = UiKit.Stretch(owner.transform, "Root").gameObject;
            UiKit.Backdrop(root.transform, "Backdrop", new Color(0f, 0f, 0f, 0.62f));
            var box = UiKit.Image(root.transform, "Box", UiKit.Panel, UiKit.Center, Vector2.zero, size, UiKit.Rounded);
            return box.transform;
        }

        public static TextMeshProUGUI Title(Transform box, string text, float size = 54f, float y = -36f)
        {
            var title = UiKit.Text(box, "Title", text, size, UiKit.TopCenter, new Vector2(0f, y), new Vector2(1100f, size + 20f),
                TextAlignmentOptions.Center);
            title.fontStyle = FontStyles.Bold;
            return title;
        }

        public static SettingsPanel CreateSettings(Transform canvas, bool withReset)
        {
            var box = Modal(canvas, "SettingsPanel", new Vector2(980f, withReset ? 1010f : 910f), out var owner, out var root);
            Title(box, "AYARLAR");

            var scheme = UiKit.Button(box, "SchemeButton", "KONTROL", 34, UiKit.Blue, UiKit.TopCenter, new Vector2(0f, -140f), new Vector2(820f, 92f), out var schemeLabel);
            var invert = UiKit.Button(box, "InvertButton", "DİKEY", 34, UiKit.Grey, UiKit.TopCenter, new Vector2(0f, -250f), new Vector2(820f, 92f), out var invertLabel);
            var level = UiKit.Button(box, "AutoLevelButton", "KANAT", 34, UiKit.Grey, UiKit.TopCenter, new Vector2(0f, -360f), new Vector2(820f, 92f), out var levelLabel);

            var fire = UiKit.Button(box, "AutoFireButton", "ATEŞ", 34, UiKit.Grey, UiKit.TopCenter, new Vector2(0f, -470f), new Vector2(820f, 92f), out var fireLabel);

            var sensitivityLabel = UiKit.Text(box, "SensitivityLabel", "HASSASİYET 1.0", 32, UiKit.TopCenter, new Vector2(0f, -585f),
                new Vector2(820f, 44f), TextAlignmentOptions.Center);
            var slider = UiKit.Slider(box, "SensitivitySlider", UiKit.TopCenter, new Vector2(0f, -645f), new Vector2(780f, 36f));

            Button reset = null;
            TextMeshProUGUI resetLabel = null;
            if (withReset)
                reset = UiKit.Button(box, "ResetButton", "İLERLEMEYİ SIFIRLA", 28, new Color(0.55f, 0.15f, 0.15f, 1f), UiKit.TopCenter,
                    new Vector2(0f, -725f), new Vector2(520f, 76f), out resetLabel);

            var creditsButton = UiKit.Button(box, "CreditsButton", "KREDİLER", 24, new Color(1f, 1f, 1f, 0.08f), UiKit.BottomCenter,
                new Vector2(0f, 156f), new Vector2(260f, 56f), out var creditsLabel);
            creditsLabel.color = new Color(1f, 1f, 1f, 0.7f);
            var close = UiKit.Button(box, "CloseButton", "KAPAT", 36, UiKit.Orange, UiKit.BottomCenter, new Vector2(0f, 40f), new Vector2(400f, 100f));
            var creditsPanel = CreateCredits(canvas); // ayarların üstünde açılsın diye ondan sonra kurulur

            var panel = owner.AddComponent<SettingsPanel>();
            UiKit.Set(panel, ("root", root), ("schemeButton", scheme), ("schemeLabel", schemeLabel), ("invertButton", invert),
                ("invertLabel", invertLabel), ("autoLevelButton", level), ("autoLevelLabel", levelLabel), ("autoFireButton", fire), ("autoFireLabel", fireLabel),
                ("sensitivitySlider", slider), ("sensitivityLabel", sensitivityLabel), ("resetButton", reset),
                ("resetLabel", resetLabel), ("closeButton", close), ("creditsButton", creditsButton), ("creditsPanel", creditsPanel));
            return panel;
        }

        /// <summary>Krediler: CC BY modellerin yazar/link/lisans bilgisi (metin çalışma anında AircraftData'dan gelir).</summary>
        public static CreditsPanel CreateCredits(Transform canvas)
        {
            var box = Modal(canvas, "CreditsPanel", new Vector2(1500f, 960f), out var owner, out var root);
            Title(box, "KREDİLER");
            var body = UiKit.Text(box, "Body", string.Empty, 26, UiKit.TopCenter, new Vector2(0f, -130f), new Vector2(1380f, 660f),
                TextAlignmentOptions.TopLeft);
            body.textWrappingMode = TextWrappingModes.Normal;
            body.enableAutoSizing = true;
            body.fontSizeMin = 15f;
            body.fontSizeMax = 26f;
            body.lineSpacing = 6f;
            var close = UiKit.Button(box, "CloseButton", "KAPAT", 36, UiKit.Orange, UiKit.BottomCenter, new Vector2(0f, 40f), new Vector2(400f, 100f));

            var panel = owner.AddComponent<CreditsPanel>();
            UiKit.Set(panel, ("root", root), ("body", body), ("closeButton", close));
            return panel;
        }

        /// <summary>Yıldız görselleri (yan yana).</summary>
        public static Image[] Stars(Transform parent, Vector2 anchor, Vector2 center, float size, float spacing)
        {
            var sprite = EditorAssetUtil.StarSprite();
            var stars = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                var star = UiKit.Image(parent, $"Star_{i + 1}", new Color(1f, 1f, 1f, 0.15f), anchor,
                    center + new Vector2((i - 1) * spacing, 0f), new Vector2(size, size), sprite, UiKit.Center);
                star.preserveAspect = true;
                stars[i] = star;
            }
            return stars;
        }
    }
}
