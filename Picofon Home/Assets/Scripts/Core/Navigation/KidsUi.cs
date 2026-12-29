namespace Picofon.Core.Navigation
{
    using PrimeTween;
    using TMPro;
    using UnityEngine;
    using UnityEngine.Events;
    using UnityEngine.UI;

    /// <summary>Piezas redondeadas comunes a los avisos y botones creados en código.</summary>
    public static class KidsUi
    {
        public static readonly Color32 Ink = new(36, 24, 54, 255);
        public static readonly Color32 Teal = new(78, 168, 175, 255);
        public static readonly Color32 DarkTeal = new(47, 127, 134, 255);
        public static readonly Color32 Light = new(248, 250, 253, 255);

        /// <summary>Capa a pantalla completa que oscurece lo de detrás y bloquea los toques.</summary>
        public static RectTransform Overlay(string name, UnityAction onOutside)
        {
            GameObject go = new(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 400;

            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;

            Image dim = Picture("Dim", go.transform, null, new Color(0.14f, 0.09f, 0.21f, 0f), Vector2.zero, Vector2.zero);
            dim.rectTransform.anchorMin = Vector2.zero;
            dim.rectTransform.anchorMax = Vector2.one;
            dim.rectTransform.offsetMin = dim.rectTransform.offsetMax = Vector2.zero;
            Tween.Alpha(dim, 0.65f, 0.2f);
            Clickable(dim, onOutside);

            return (RectTransform)go.transform;
        }

        /// <summary>Tarjeta blanca con borde que aparece con un pequeño rebote.</summary>
        public static RectTransform Card(Transform parent, Vector2 size, Color border)
        {
            Image card = Rounded("Card", parent, border, size, Vector2.zero);
            card.raycastTarget = true;
            Rounded("Fill", card.transform, Light, size - new Vector2(28, 28), Vector2.zero);
            Tween.Scale(card.transform, Vector3.one * 0.7f, Vector3.one, 0.3f, Ease.OutBack);
            return card.rectTransform;
        }

        public static void Button(Transform parent, string label, Color color, Color text, Vector2 size, Vector2 position, UnityAction onClick)
        {
            Image shadow = Rounded("Button", parent, Color.Lerp(color, Ink, 0.35f), size, position);
            Image fill = Rounded("Fill", shadow.transform, color, size - new Vector2(0, 14), new Vector2(0, 7));
            Text(fill.transform, label, 54, text, size - new Vector2(60, 30), Vector2.zero);
            Clickable(shadow, onClick);
        }

        public static Image Rounded(string name, Transform parent, Color color, Vector2 size, Vector2 position)
        {
            Image image = Picture(name, parent, Resources.Load<Sprite>("Images/Auth/Shadow"), color, size, position);
            image.type = Image.Type.Sliced;
            return image;
        }

        public static Image Picture(string name, Transform parent, Sprite sprite, Color color, Vector2 size, Vector2 position)
        {
            GameObject go = new(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);

            Image image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            image.rectTransform.sizeDelta = size;
            image.rectTransform.anchoredPosition = position;
            return image;
        }

        public static TMP_Text Text(Transform parent, string content, float size, Color color, Vector2 area, Vector2 position)
        {
            // Se toma la letra de la propia pantalla.
            TMP_Text reference = Object.FindObjectOfType<TMP_Text>(true);

            GameObject go = new("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);

            TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();

            if (reference != null)
                text.font = reference.font;

            text.text = content;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.enableAutoSizing = true;
            text.fontSizeMin = 24f;
            text.fontSizeMax = size;
            text.raycastTarget = false;
            text.rectTransform.sizeDelta = area;
            text.rectTransform.anchoredPosition = position;
            return text;
        }

        public static void Clickable(Image image, UnityAction onClick)
        {
            image.raycastTarget = true;
            Button button = image.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(onClick);
        }
    }
}
