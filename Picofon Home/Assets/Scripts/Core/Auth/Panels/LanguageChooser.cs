using Picofon.Utils;

namespace Picofon.Core.Auth.Panels
{
    using System;
    using TMPro;
    using UnityEngine;
    using UnityEngine.UI;

    /// <summary>
    /// Punto 26: la primera vez que se abre la app se elige el idioma con dos
    /// banderas antes de ver el login. Se construye en código (no hay prefab) y
    /// copia el estilo (fuente y tarjeta) del panel de login.
    /// </summary>
    public class LanguageChooser : MonoBehaviour
    {
        private const float CardWidth = 860f;
        private const float CardHeight = 900f;

        private static readonly Color Red = Rgb(218, 18, 26);
        private static readonly Color SpainRed = Rgb(170, 21, 27);
        private static readonly Color Yellow = Rgb(252, 221, 9);
        private static readonly Color SpainYellow = Rgb(241, 191, 0);

        private Action _onChosen;

        private static Color Rgb(byte r, byte g, byte b) => new Color32(r, g, b, 255);

        /// <summary>Crea la pantalla (oculta) dentro de <paramref name="parent"/>.</summary>
        public static LanguageChooser Create(RectTransform parent, RectTransform styleSource)
        {
            TMP_Text template = styleSource.GetComponentInChildren<TMP_Text>(true);
            Image cardTemplate = FindCardImage(styleSource);

            GameObject root = new("Panel Language", typeof(RectTransform));
            RectTransform rootRect = (RectTransform)root.transform;
            rootRect.SetParent(parent, false);
            Stretch(rootRect);

            // Justo encima del login: los avisos y la carga siguen quedando delante.
            rootRect.SetSiblingIndex(styleSource.GetSiblingIndex() + 1);

            LanguageChooser chooser = root.AddComponent<LanguageChooser>();

            RectTransform card = NewImage("Card", rootRect, cardTemplate, Color.white);
            card.sizeDelta = new Vector2(CardWidth, CardHeight);

            TMP_Text title = NewText("Title", card, template, "Elige tu idioma", 66f, FontStyles.Bold);
            Place(title.rectTransform, 0f, 330f, CardWidth - 80f, 90f);

            TMP_Text subtitle = NewText("Subtitle", card, template, "Tria el teu idioma", 50f, FontStyles.Normal);
            Place(subtitle.rectTransform, 0f, 245f, CardWidth - 80f, 70f);

            chooser.NewOption(card, cardTemplate, template, "Castellano", SpainFlag(), 40f, LanguageID.Spanish);
            chooser.NewOption(card, cardTemplate, template, "Català", CatalanFlag(), -230f, LanguageID.Catalan);

            root.SetActive(false);

            return chooser;
        }

        public void Show(Action onChosen)
        {
            _onChosen = onChosen;
            gameObject.SetActive(true);
        }

        private void Choose(LanguageID language)
        {
            GamePrefs.PreferredLanguage = language == LanguageID.Catalan ? "CA" : "ES";
            GamePrefs.HasChosenLanguage = true;

            gameObject.SetActive(false);

            Action callback = _onChosen;
            _onChosen = null;
            callback?.Invoke();
        }

        private void NewOption(
            RectTransform card,
            Image cardTemplate,
            TMP_Text template,
            string label,
            Sprite flag,
            float y,
            LanguageID language
        )
        {
            RectTransform button = NewImage(label, card, cardTemplate, new Color32(240, 242, 247, 255));
            Place(button, 0f, y, 700f, 220f);

            RectTransform flagRect = NewImage("Flag", button, null, Color.white);
            Image flagImage = flagRect.GetComponent<Image>();
            flagImage.sprite = flag;
            flagImage.type = Image.Type.Simple;
            flagImage.raycastTarget = false;
            Place(flagRect, -190f, 0f, 210f, 140f);

            TMP_Text text = NewText("Label", button, template, label, 62f, FontStyles.Bold);
            text.alignment = TextAlignmentOptions.MidlineLeft;
            Place(text.rectTransform, 135f, 0f, 370f, 120f);

            Button uiButton = button.gameObject.AddComponent<Button>();
            uiButton.targetGraphic = button.GetComponent<Image>();
            uiButton.onClick.AddListener(() => Choose(language));
        }

        private static Image FindCardImage(RectTransform source)
        {
            foreach (Image image in source.GetComponentsInChildren<Image>(true))
            {
                if (image.sprite != null && image.type == Image.Type.Sliced)
                {
                    return image;
                }
            }

            return null;
        }

        private static RectTransform NewImage(string name, RectTransform parent, Image template, Color color)
        {
            GameObject go = new(name, typeof(RectTransform), typeof(Image));
            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);

            Image image = go.GetComponent<Image>();
            image.color = color;

            if (template != null)
            {
                image.sprite = template.sprite;
                image.type = template.type;
                image.pixelsPerUnitMultiplier = template.pixelsPerUnitMultiplier;
            }

            return rect;
        }

        private static TMP_Text NewText(
            string name,
            RectTransform parent,
            TMP_Text template,
            string value,
            float size,
            FontStyles style
        )
        {
            GameObject go = new(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();

            if (template != null)
            {
                text.font = template.font;
                text.fontSharedMaterial = template.fontSharedMaterial;
            }

            text.color = new Color32(51, 51, 68, 255);
            text.text = value;
            text.fontSize = size;
            text.fontStyle = style;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;

            return text;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        // Banderas dibujadas como franjas horizontales (de arriba abajo).
        private static Sprite SpainFlag()
        {
            return StripeSprite(SpainRed, SpainYellow, SpainYellow, SpainRed);
        }

        private static Sprite CatalanFlag()
        {
            return StripeSprite(Yellow, Red, Yellow, Red, Yellow, Red, Yellow, Red, Yellow);
        }

        private static Sprite StripeSprite(params Color[] topToBottom)
        {
            int height = topToBottom.Length;
            Texture2D texture = new(1, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };

            for (int i = 0; i < height; i++)
            {
                texture.SetPixel(0, height - 1 - i, topToBottom[i]);
            }

            texture.Apply();

            return Sprite.Create(texture, new Rect(0, 0, 1, height), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
