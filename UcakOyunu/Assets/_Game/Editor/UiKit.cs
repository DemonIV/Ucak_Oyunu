using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace UcakOyunu.EditorTools
{
    /// <summary>Editörde uGUI + TextMeshPro arayüzünü koddan kurmak için kısa yardımcılar.</summary>
    public static class UiKit
    {
        public static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        public static readonly Vector2 TopCenter = new Vector2(0.5f, 1f);
        public static readonly Vector2 TopRight = new Vector2(1f, 1f);
        public static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
        public static readonly Vector2 BottomLeft = new Vector2(0f, 0f);
        public static readonly Vector2 BottomCenter = new Vector2(0.5f, 0f);
        public static readonly Vector2 BottomRight = new Vector2(1f, 0f);
        public static readonly Vector2 MiddleLeft = new Vector2(0f, 0.5f);

        public static readonly Color Dark = new Color(0.06f, 0.08f, 0.12f, 0.88f);
        public static readonly Color Panel = new Color(0.09f, 0.12f, 0.18f, 0.94f);
        public static readonly Color Orange = new Color(0.95f, 0.55f, 0.1f, 1f);
        public static readonly Color Blue = new Color(0.15f, 0.45f, 0.85f, 1f);
        public static readonly Color Grey = new Color(0.28f, 0.31f, 0.37f, 1f);
        public static readonly Color Purple = new Color(0.55f, 0.3f, 0.85f, 1f);
        public static readonly Color Gold = new Color(1f, 0.82f, 0.3f, 1f);

        public static Sprite Rounded => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        public static Sprite Knob => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        public static Sprite SliderBackground => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");

        public static Canvas CreateCanvas(string name, int sortingOrder = 0)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            // Expand: 1920x1080'lik referans alan her en-boy oranında (20:9 telefon, 4:3 tablet) tamamen ekranda kalır;
            // fazlalık kenarlara dağılır. "Match 0.5" geniş telefonlarda dikey taşmaya yol açıyordu.
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        /// <summary>Canvas + güvenli alan: arayüz telefonun çentiğinin altına girmez. Öğeler dönen Transform'a eklenir.</summary>
        public static Transform CreateScreen(string name)
        {
            var root = Stretch(CreateCanvas(name).transform, "SafeArea");
            root.gameObject.AddComponent<UI.SafeArea>();
            return root;
        }

        public static void CreateEventSystem()
        {
            var go = new GameObject("EventSystem");
            // Ekrandaki joystick/BOOST sanal gamepad'dir: arayüzde "gezin/onayla" sayılıp düğmelere basmasın.
            go.AddComponent<EventSystem>().sendNavigationEvents = false;
            go.AddComponent<InputSystemUIInputModule>();
        }

        /// <summary>Pivot verilmezse çapa noktası pivot olur (konum = çapa köşesinden uzaklık).</summary>
        public static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size,
            Vector2? pivot = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? anchor;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Ebeveyni tamamen kaplayan RectTransform.</summary>
        /// <summary>
        /// Çocuklarını sıralayan kap: gizlenen düğmeler boşluk bırakmaz, kalanlar ortalanır.
        /// Çocukların boyutu korunur (layout yalnızca konumu belirler).
        /// </summary>
        public static RectTransform Group(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size,
            bool vertical, float spacing, TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            var rt = Rect(parent, name, anchor, position, size);
            HorizontalOrVerticalLayoutGroup group = vertical
                ? rt.gameObject.AddComponent<VerticalLayoutGroup>()
                : rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            group.spacing = spacing;
            group.childAlignment = alignment;
            group.childControlWidth = group.childControlHeight = false;
            group.childForceExpandWidth = group.childForceExpandHeight = false;
            return rt;
        }

        public static RectTransform Stretch(Transform parent, string name, float inset = 0f)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        public static Image Image(Transform parent, string name, Color color, Vector2 anchor, Vector2 position,
            Vector2 size, Sprite sprite = null, Vector2? pivot = null)
        {
            var rt = Rect(parent, name, anchor, position, size, pivot);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sprite != null && sprite.border != Vector4.zero ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            image.color = color;
            return image;
        }

        /// <summary>Ebeveyni kaplayan yarı saydam arka plan (dokunuşları da engeller).</summary>
        public static Image Backdrop(Transform parent, string name, Color color)
        {
            // Güvenli alanın dışına da taşsın: çentiğin yanında karartılmamış şerit kalmasın.
            var rt = Stretch(parent, name, -400f);
            var image = rt.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        public static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Vector2 anchor,
            Vector2 position, Vector2 dimensions, TextAlignmentOptions alignment, Vector2? pivot = null)
        {
            var rt = Rect(parent, name, anchor, position, dimensions, pivot);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.alignment = alignment;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.richText = true;
            return tmp;
        }

        /// <summary>Ebeveyni kaplayan ortalanmış metin (düğme etiketi için).</summary>
        public static TextMeshProUGUI Label(Transform parent, string text, float size, Color? color = null)
        {
            var rt = Stretch(parent, "Label", 8f);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color ?? Color.white;
            tmp.fontStyle = FontStyles.Bold;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            return tmp;
        }

        public static Button Button(Transform parent, string name, string label, float fontSize, Color color,
            Vector2 anchor, Vector2 position, Vector2 size, out TextMeshProUGUI labelText, Vector2? pivot = null,
            Sprite sprite = null)
        {
            var image = Image(parent, name, color, anchor, position, size, sprite ?? Rounded, pivot);
            var button = image.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.highlightedColor = new Color(1f, 1f, 1f, 1f);
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.7f);
            colors.fadeDuration = 0.06f;
            button.colors = colors;
            labelText = Label(image.transform, label, fontSize);
            return button;
        }

        public static Button Button(Transform parent, string name, string label, float fontSize, Color color,
            Vector2 anchor, Vector2 position, Vector2 size, Vector2? pivot = null) =>
            Button(parent, name, label, fontSize, color, anchor, position, size, out _, pivot);

        /// <summary>Soldan dolan yatay çubuk. Dolgu Image'ını döndürür.</summary>
        public static Image Bar(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size,
            Color background, Color fill, Vector2? pivot = null)
        {
            var bg = Image(parent, name, background, anchor, position, size, Rounded, pivot);
            const float border = 3f;
            var fillImage = Image(bg.transform, "Fill", fill, MiddleLeft, new Vector2(border, 0f), size - Vector2.one * (border * 2f),
                EditorAssetUtil.WhiteSprite(), MiddleLeft);
            fillImage.type = UnityEngine.UI.Image.Type.Filled;
            fillImage.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fillImage.fillOrigin = 0;
            fillImage.fillAmount = 0.5f;
            return fillImage;
        }

        public static Slider Slider(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var resources = new DefaultControls.Resources
            {
                standard = Rounded,
                background = SliderBackground,
                knob = Knob
            };
            var go = DefaultControls.CreateSlider(resources);
            go.name = name;
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            go.transform.Find("Fill Area/Fill").GetComponent<Image>().color = Orange;
            var handle = go.transform.Find("Handle Slide Area/Handle");
            ((RectTransform)handle).sizeDelta = new Vector2(size.y * 1.6f, 0f);
            return go.GetComponent<Slider>();
        }

        // ---------- SerializedObject bağlama ----------

        public static void Set(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var property = so.FindProperty(field);
            if (property == null) throw new System.ArgumentException($"{target.GetType().Name}.{field} alanı yok.");
            property.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void Set(Object target, params (string field, Object value)[] pairs)
        {
            var so = new SerializedObject(target);
            foreach (var (field, value) in pairs)
            {
                var property = so.FindProperty(field);
                if (property == null) throw new System.ArgumentException($"{target.GetType().Name}.{field} alanı yok.");
                property.objectReferenceValue = value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetArray(Object target, string field, Object[] values)
        {
            var so = new SerializedObject(target);
            var property = so.FindProperty(field);
            if (property == null) throw new System.ArgumentException($"{target.GetType().Name}.{field} alanı yok.");
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetFloat(Object target, string field, float value)
        {
            var so = new SerializedObject(target);
            var property = so.FindProperty(field);
            if (property == null) throw new System.ArgumentException($"{target.GetType().Name}.{field} alanı yok.");
            property.floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetEnum(Object target, string field, int value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).enumValueIndex = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
