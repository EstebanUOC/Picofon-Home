namespace Picofon.Activities.Feedback
{
    using Cysharp.Threading.Tasks;
    using Picofon.Components;
    using Picofon.Core.Navigation;
    using Picofon.Utils;
    using PrimeTween;
    using TMPro;
    using UnityEngine;
    using UnityEngine.EventSystems;
    using UnityEngine.UI;

    /// <summary>
    /// Punto 42: cierre de nivel. Lluni salta sobre el cielo de su galaxia y dice
    /// que el nivel está terminado; debajo, las oralnitas ganadas. Quien aún no
    /// lee lo entiende por la fiesta, el confeti y el "tirin". Un tick verde vuelve al mapa (o se cierra solo a los 8 s).
    /// </summary>
    public static class LevelCelebration
    {
        private const float AutoCloseSeconds = 8f;

        public static async UniTask Show(int oralnitas)
        {
            Picofon.Core.Navigation.BackButton.Blocked = true;
            Picofon.Core.Navigation.BackButton.CloseOverlay?.Invoke();

            GameObject canvasObject = new("Level Celebration", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;

            if (EventSystem.current == null)
            {
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            }

            Transform root = canvasObject.transform;

            AddBackdrop(root);

            // Rayos de luz girando y estrellas alrededor de la tarjeta.
            Image rays = NewImage("Rays", root, Resources.Load<Sprite>("Images/Galaxy/Rays"), new Color32(255, 226, 130, 200));
            rays.rectTransform.sizeDelta = new Vector2(1500, 1500);
            rays.rectTransform.anchoredPosition = new Vector2(-480, -60);
            Tween.LocalRotation(rays.transform, Vector3.zero, new Vector3(0, 0, 180), 14f, Ease.Linear, cycles: -1);

            Sprite starSprite = Resources.Load<Sprite>("Images/Galaxy/Star");

            for (int i = 0; i < 14; i++)
            {
                Image star = NewImage("Star", root, starSprite, i % 2 == 0 ? new Color32(255, 201, 38, 255) : Color.white);
                float angle = i / 14f * Mathf.PI * 2f;
                float size = Random.Range(60f, 130f);
                star.rectTransform.sizeDelta = new Vector2(size, size);
                star.rectTransform.anchoredPosition = new Vector2(-480 + Mathf.Cos(angle) * 400f, -60 + Mathf.Sin(angle) * 420f);
                Tween.Scale(star.transform, 0.3f, 1.1f, Random.Range(0.6f, 1.1f), Ease.InOutSine, cycles: -1, cycleMode: CycleMode.Yoyo);
            }

            // Lluni, grande y saltando, cuenta que el nivel está terminado.
            Image lluniImage = NewImage("Lluni", root, Resources.Load<Sprite>("Images/CrossRiver/Lluni"), Color.white);
            lluniImage.preserveAspect = true;
            lluniImage.rectTransform.sizeDelta = new Vector2(560, 680);
            lluniImage.rectTransform.anchoredPosition = new Vector2(-480, -110);
            Tween.UIAnchoredPositionY(lluniImage.rectTransform, -50, 0.45f, Ease.OutQuad, cycles: -1, cycleMode: CycleMode.Yoyo, startDelay: 0.5f);
            Tween.LocalRotation(lluniImage.transform, new Vector3(0, 0, -4), new Vector3(0, 0, 4), 0.9f, Ease.InOutSine, cycles: -1, cycleMode: CycleMode.Yoyo);

            RectTransform bubble = AddSpeech(root, new Vector2(330, 190), new Vector2(1000, 400));

            // Pico del bocadillo hacia Lluni.
            Image tail = NewImage("Tail", bubble, null, Color.white);
            tail.rectTransform.sizeDelta = new Vector2(80, 80);
            tail.rectTransform.anchoredPosition = new Vector2(-490, -70);
            tail.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);

            // Oralnitas ganadas en el nivel.
            Sprite oralnita = Resources.Load<Sprite>("Images/BasketSprites/Oralnita");
            Image oralnitaImage = NewImage("Oralnita", root, oralnita, Color.white);
            oralnitaImage.preserveAspect = true;
            oralnitaImage.rectTransform.sizeDelta = new Vector2(180, 180);
            oralnitaImage.rectTransform.anchoredPosition = new Vector2(70, -150);

            TMP_Text count = NewText(root, oralnitas.ToString(), 150, Color.white);
            count.rectTransform.anchoredPosition = new Vector2(260, -150);

            // Tick verde grande para volver.
            Image button = NewRounded("Continue", root, Color.white);
            button.raycastTarget = true;
            button.rectTransform.sizeDelta = new Vector2(190, 190);
            button.rectTransform.anchoredPosition = new Vector2(560, -330);
            Image fill = NewRounded("Fill", button.transform, new Color32(76, 186, 80, 255));
            fill.rectTransform.sizeDelta = new Vector2(166, 166);
            Image tickShort = NewImage("Tick", button.transform, null, Color.white);
            tickShort.rectTransform.sizeDelta = new Vector2(62, 26);
            tickShort.rectTransform.anchoredPosition = new Vector2(-28, -6);
            tickShort.rectTransform.localRotation = Quaternion.Euler(0, 0, -45);
            Image tickLong = NewImage("Tick", button.transform, null, Color.white);
            tickLong.rectTransform.sizeDelta = new Vector2(112, 26);
            tickLong.rectTransform.anchoredPosition = new Vector2(16, 10);
            tickLong.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            button.transform.localScale = Vector3.zero;
            Tween.Scale(button.transform, Vector3.one, 0.4f, Ease.OutBack, startDelay: 0.8f);

            bool pressed = false;
            button.gameObject.AddComponent<Button>().onClick.AddListener(() => pressed = true);

            AudioClip win = Resources.Load<AudioClip>("Audio/Ludic/ludic_win");

            if (win != null)
            {
                AudioSource source = canvasObject.AddComponent<AudioSource>();
                source.PlayOneShot(win);
            }

            SpawnConfetti(root);

            float until = Time.time + AutoCloseSeconds;
            await UniTask.WaitUntil(() => pressed || canvasObject == null || Time.time >= until);

            if (canvasObject != null)
            {
                Object.Destroy(canvasObject);
            }
        }

        /// <summary>Cielo de la galaxia del nivel (o la Tierra en el último) a pantalla completa.</summary>
        public static void AddBackdrop(Transform root)
        {
            Image sky = NewImage("Sky", root, Resources.Load<Sprite>("Images/PanelFeedback/back_correct"), Color.white);

            // También bloquea los toques al nivel.
            sky.raycastTarget = true;
            sky.rectTransform.anchorMin = Vector2.zero;
            sky.rectTransform.anchorMax = Vector2.one;
            sky.rectTransform.offsetMin = sky.rectTransform.offsetMax = Vector2.zero;
            GalaxyAmbience.AddToPanel(sky.rectTransform, 0f);

            CanvasGroup group = sky.gameObject.AddComponent<CanvasGroup>();
            Tween.Alpha(group, 0f, 1f, 0.35f);
        }

        /// <summary>Bocadillo que dice qué nivel se ha terminado.</summary>
        public static RectTransform AddSpeech(Transform root, Vector2 position, Vector2 size)
        {
            Image bubble = NewRounded("Speech", root, Color.white);
            bubble.rectTransform.sizeDelta = size;
            bubble.rectTransform.anchoredPosition = position;

            bool last = GalaxyJourney.IsLastLevel;
            int level = GalaxyJourney.Level + 1;

            string title = last
                ? UiLanguage.Text("¡Llegamos a la Tierra!", "Hem arribat a la Terra!")
                : UiLanguage.Text("¡Lo lograste!", "Ho has aconseguit!");

            string message = last
                ? UiLanguage.Text("Has terminado el último nivel", "Has acabat l'últim nivell")
                : UiLanguage.Text($"Has terminado el nivel {level}", $"Has acabat el nivell {level}");

            Vector2 area = new(size.x - 100, size.y * 0.42f);
            KidsUi.Text(bubble.transform, title, 96f, KidsUi.DarkTeal, area, new Vector2(0, size.y * 0.2f)).fontStyle = FontStyles.Bold;
            KidsUi.Text(bubble.transform, message, 64f, KidsUi.Ink, area, new Vector2(0, -size.y * 0.2f));

            Tween.Scale(bubble.transform, Vector3.zero, Vector3.one, 0.45f, Ease.OutBack, startDelay: 0.25f);
            return bubble.rectTransform;
        }

        private static void SpawnConfetti(Transform root)
        {
            Color32[] colors =
            {
                new(255, 214, 64, 255),
                new(255, 105, 135, 255),
                new(90, 200, 250, 255),
                new(120, 220, 120, 255),
                new(190, 130, 255, 255),
            };

            for (int i = 0; i < 70; i++)
            {
                Image piece = NewImage("Confetti", root, null, colors[i % colors.Length]);
                piece.rectTransform.sizeDelta = new Vector2(Random.Range(14, 26), Random.Range(24, 40));
                float x = Random.Range(-980f, 980f);
                piece.rectTransform.anchoredPosition = new Vector2(x, 620 + Random.Range(0f, 300f));
                piece.rectTransform.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));

                float duration = Random.Range(2.2f, 3.6f);
                float delay = Random.Range(0f, 0.8f);

                Tween.UIAnchoredPosition(piece.rectTransform, new Vector2(x + Random.Range(-160f, 160f), -650), duration, Ease.InQuad, startDelay: delay);
                Tween.LocalRotation(piece.transform, new Vector3(0, 0, Random.Range(360f, 900f)), duration, startDelay: delay);
            }
        }

        // Tarjetas y botones con las esquinas redondeadas de la interfaz.
        private static Image NewRounded(string name, Transform parent, Color color)
        {
            Image image = NewImage(name, parent, Resources.Load<Sprite>("Images/Auth/Shadow"), color);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1.6f;
            return image;
        }

        private static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
        {
            GameObject go = new(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            return image;
        }

        private static TMP_Text NewText(Transform parent, string value, float size, Color color)
        {
            GameObject go = new("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
            text.text = value;
            text.fontSize = size;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.color = color;
            text.outlineWidth = 0.2f;
            text.outlineColor = new Color32(36, 24, 54, 255);
            text.raycastTarget = false;
            text.enableWordWrapping = false;
            RectTransform rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(240, 200);
            return text;
        }
    }
}
