namespace Picofon.Activities.Feedback
{
    using Picofon.Utils;
    using PrimeTween;
    using TMPro;
    using UnityEngine;
    using UnityEngine.UI;

    /// <summary>
    /// Animaciones del panel de respuesta. Al acertar hay fiesta; al fallar,
    /// Lluni anima con calma: se nota que no era, pero sin tristeza ni rojos.
    /// </summary>
    public class FeedbackFx : MonoBehaviour
    {
        private static readonly Color32[] Palette =
        {
            new(255, 201, 38, 255),
            new(61, 181, 230, 255),
            new(255, 122, 122, 255),
            new(158, 226, 230, 255),
            new(255, 255, 255, 255),
        };

        private static readonly (string es, string ca)[] Cheers =
        {
            ("¡Genial!", "Genial!"),
            ("¡Muy bien!", "Molt bé!"),
            ("¡Lo lograste!", "Ho has aconseguit!"),
        };

        private static readonly (string es, string ca)[] Encouragements =
        {
            ("¡Uy, casi!", "Ui, gairebé!"),
            ("¡Buen intento!", "Bon intent!"),
            ("¡Seguimos probando!", "Continuem provant!"),
        };

        private static int _message;

        private RectTransform _lluni;
        private RectTransform _cloud;
        private Vector2 _lluniPosition;
        private GameObject _back;
        private GameObject _front;

        public static void Play(GameObject panel, bool isPositive)
        {
            if (!panel.TryGetComponent(out FeedbackFx fx))
            {
                fx = panel.AddComponent<FeedbackFx>();
                fx.FindParts();
            }

            fx.Restart(isPositive);
        }

        public void OnDisable()
        {
            Clear();
        }

        private void FindParts()
        {
            _lluni = transform.Find("Lunni") as RectTransform;
            _cloud = transform.Find("Cloud") as RectTransform;

            if (_lluni != null)
                _lluniPosition = _lluni.anchoredPosition;
        }

        private void Clear()
        {
            if (_lluni != null)
            {
                Tween.StopAll(_lluni);
                _lluni.anchoredPosition = _lluniPosition;
                _lluni.localRotation = Quaternion.identity;
            }

            if (_cloud != null)
            {
                Tween.StopAll(_cloud);
                _cloud.localScale = Vector3.one;
            }

            if (_back != null)
                Destroy(_back);

            if (_front != null)
                Destroy(_front);
        }

        private void Restart(bool isPositive)
        {
            Clear();

            _back = NewLayer("Fx Back");
            _back.transform.SetAsFirstSibling();
            _front = NewLayer("Fx Front");

            _message++;

            if (isPositive)
                PlayPositive();
            else
                PlayNeutral();
        }

        private void PlayPositive()
        {
            Image rays = NewImage("Rays", _back.transform, "Images/Galaxy/Rays", new Color32(255, 226, 130, 200));
            rays.rectTransform.sizeDelta = new Vector2(1900f, 1900f);
            rays.rectTransform.anchoredPosition = new Vector2(80f, 175f);
            Tween.LocalRotation(rays.transform, Vector3.zero, new Vector3(0f, 0f, 180f), 14f, Ease.Linear, cycles: -1);

            Burst(new Vector2(80f, 175f), 28, 850f);
            Confetti();

            if (_lluni != null)
            {
                Tween.UIAnchoredPositionY(_lluni, _lluniPosition.y, _lluniPosition.y + 70f, 0.32f, Ease.OutQuad, cycles: 8, cycleMode: CycleMode.Yoyo);
                Tween.LocalRotation(_lluni, new Vector3(0f, 0f, -4f), new Vector3(0f, 0f, 4f), 0.32f, Ease.InOutSine, cycles: 8, cycleMode: CycleMode.Yoyo);
            }

            (string es, string ca) = Cheers[_message % Cheers.Length];
            Bubble(UiLanguage.Text(es, ca), new Color32(255, 201, 38, 255));
        }

        private void PlayNeutral()
        {
            // Estrellitas que suben despacio alrededor de Lluni.
            for (int i = 0; i < 10; i++)
            {
                Image star = NewImage("Star", _back.transform, "Images/Galaxy/Star", Palette[i % Palette.Length]);
                RectTransform rect = star.rectTransform;
                rect.anchorMin = rect.anchorMax = Vector2.zero;
                float size = Random.Range(36f, 80f);
                rect.sizeDelta = new Vector2(size, size);

                Vector2 from = _lluniPosition + new Vector2(Random.Range(0f, 480f), Random.Range(280f, 420f));
                float duration = Random.Range(2.2f, 3.4f);
                Tween.UIAnchoredPosition(rect, from, from + new Vector2(Random.Range(-60f, 60f), 420f), duration, Ease.OutSine, cycles: -1, startDelay: i * 0.18f);
                Tween.Alpha(star, 1f, 0f, duration, Ease.InQuad, cycles: -1, startDelay: i * 0.18f);
            }

            if (_lluni != null)
                Tween.LocalRotation(_lluni, new Vector3(0f, 0f, -3f), new Vector3(0f, 0f, 3f), 0.8f, Ease.InOutSine, cycles: -1, cycleMode: CycleMode.Yoyo);

            if (_cloud != null)
                Tween.Scale(_cloud, Vector3.one * 0.85f, Vector3.one, 0.6f, Ease.OutBack);

            (string es, string ca) = Encouragements[_message % Encouragements.Length];
            Bubble(UiLanguage.Text(es, ca), new Color32(61, 181, 230, 255));
        }

        private void Burst(Vector2 center, int count, float distance)
        {
            for (int i = 0; i < count; i++)
            {
                Image star = NewImage("Star", _front.transform, "Images/Galaxy/Star", Palette[i % Palette.Length]);
                float size = Random.Range(50f, 120f);
                star.rectTransform.sizeDelta = new Vector2(size, size);

                float angle = (i + Random.value * 0.6f) / count * Mathf.PI * 2f;
                Vector2 target = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance * Random.Range(0.55f, 1f);
                float duration = Random.Range(0.9f, 1.5f);

                Tween.UIAnchoredPosition(star.rectTransform, center, target, duration, Ease.OutCubic);
                Tween.LocalRotation(star.transform, Vector3.zero, new Vector3(0f, 0f, 180f), duration);
                Tween.Alpha(star, 1f, 0f, duration, Ease.InQuad);
            }
        }

        private void Confetti()
        {
            for (int i = 0; i < 36; i++)
            {
                Image piece = NewImage("Confetti", _front.transform, "Images/Auth/Shadow", Palette[i % Palette.Length]);
                piece.rectTransform.sizeDelta = new Vector2(Random.Range(16f, 28f), Random.Range(26f, 42f));

                Vector2 from = new(Random.Range(-1100f, 1100f), 640f + Random.Range(0f, 260f));
                float duration = Random.Range(2f, 3.4f);
                float delay = Random.Range(0f, 0.6f);

                Tween.UIAnchoredPosition(piece.rectTransform, from, new Vector2(from.x + Random.Range(-160f, 160f), -700f), duration, Ease.InQuad, startDelay: delay);
                Tween.LocalRotation(piece.transform, Vector3.zero, new Vector3(0f, 0f, Random.Range(360f, 900f)), duration, startDelay: delay);
            }
        }

        // Bocadillo redondeado encima de Lluni.
        private void Bubble(string message, Color32 color)
        {
            Image border = NewRounded("Bubble", _front.transform, color);
            RectTransform rect = border.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.sizeDelta = new Vector2(440f, 124f);
            rect.anchoredPosition = _lluniPosition + new Vector2(240f, 625f);

            Image fill = NewRounded("Fill", border.transform, Color.white);
            fill.rectTransform.sizeDelta = new Vector2(424f, 108f);

            TMP_Text reference = GetComponentInChildren<Button>(true) != null
                ? GetComponentInChildren<Button>(true).GetComponentInChildren<TMP_Text>(true)
                : null;

            GameObject go = new("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(border.transform, false);
            TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();

            if (reference != null)
                text.font = reference.font;

            text.text = message;
            text.color = new Color32(36, 24, 54, 255);
            text.alignment = TextAlignmentOptions.Center;
            text.enableWordWrapping = false;
            text.enableAutoSizing = true;
            text.fontSizeMin = 24f;
            text.fontSizeMax = 52f;
            text.raycastTarget = false;
            text.rectTransform.sizeDelta = new Vector2(380f, 96f);

            Tween.Scale(rect, Vector3.zero, Vector3.one, 0.45f, Ease.OutBack, startDelay: 0.15f);
        }

        private GameObject NewLayer(string name)
        {
            GameObject go = new(name, typeof(RectTransform));
            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return go;
        }

        private static Image NewRounded(string name, Transform parent, Color color)
        {
            Image image = NewImage(name, parent, "Images/Auth/Shadow", color);
            image.type = Image.Type.Sliced;
            return image;
        }

        private static Image NewImage(string name, Transform parent, string path, Color color)
        {
            GameObject go = new(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image image = go.GetComponent<Image>();
            image.sprite = Resources.Load<Sprite>(path);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }
    }
}
