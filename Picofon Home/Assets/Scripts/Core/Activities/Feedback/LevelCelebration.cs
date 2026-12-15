namespace Picofon.Activities.Feedback
{
    using Cysharp.Threading.Tasks;
    using PrimeTween;
    using TMPro;
    using UnityEngine;
    using UnityEngine.EventSystems;
    using UnityEngine.UI;

    /// <summary>
    /// Punto 42: cierre de nivel sin texto, porque los niños aún no leen.
    /// Lluni saltando, la oralnita con las ganadas en el nivel, confeti y un
    /// "tirin". Un tick verde vuelve al mapa (o se cierra solo a los 8 s).
    /// </summary>
    public static class LevelCelebration
    {
        private const float AutoCloseSeconds = 8f;

        public static async UniTask Show(int oralnitas)
        {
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

            // Fondo oscuro que también bloquea los toques al nivel.
            Image dim = NewImage("Dim", root, null, new Color(0.05f, 0.03f, 0.15f, 0f));
            dim.raycastTarget = true;
            dim.rectTransform.anchorMin = Vector2.zero;
            dim.rectTransform.anchorMax = Vector2.one;
            dim.rectTransform.offsetMin = dim.rectTransform.offsetMax = Vector2.zero;
            Tween.Alpha(dim, 0.7f, 0.4f);

            // Tarjeta central.
            Image card = NewImage("Card", root, null, new Color32(92, 70, 190, 255));
            card.rectTransform.sizeDelta = new Vector2(1000, 500);
            Image border = NewImage("Border", card.transform, null, Color.white);
            border.rectTransform.sizeDelta = new Vector2(960, 460);
            Image inner = NewImage("Inner", card.transform, null, new Color32(72, 52, 160, 255));
            inner.rectTransform.sizeDelta = new Vector2(940, 440);
            card.transform.localScale = Vector3.zero;
            Tween.Scale(card.transform, Vector3.one, 0.5f, Ease.OutBack);

            // Lluni saltando a la izquierda.
            Sprite lluni = Resources.Load<Sprite>("Images/CrossRiver/Lluni");
            Image lluniImage = NewImage("Lluni", card.transform, lluni, Color.white);
            lluniImage.preserveAspect = true;
            lluniImage.rectTransform.sizeDelta = new Vector2(230, 270);
            lluniImage.rectTransform.anchoredPosition = new Vector2(-250, -10);
            Tween.LocalPositionY(lluniImage.transform, 30, 0.45f, Ease.OutQuad, cycles: -1, cycleMode: CycleMode.Yoyo, startDelay: 0.5f);

            // Oralnita grande + número de las ganadas en el nivel.
            Sprite oralnita = Resources.Load<Sprite>("Images/BasketSprites/Oralnita");
            Image oralnitaImage = NewImage("Oralnita", card.transform, oralnita, Color.white);
            oralnitaImage.preserveAspect = true;
            oralnitaImage.rectTransform.sizeDelta = new Vector2(190, 190);
            oralnitaImage.rectTransform.anchoredPosition = new Vector2(40, -10);

            TMP_Text count = NewText(card.transform, oralnitas.ToString(), 160, Color.white);
            count.rectTransform.anchoredPosition = new Vector2(250, -10);
            count.rectTransform.sizeDelta = new Vector2(260, 200);

            // Tick verde grande para volver.
            Image button = NewImage("Continue", root, null, Color.white);
            button.raycastTarget = true;
            button.rectTransform.sizeDelta = new Vector2(190, 190);
            button.rectTransform.anchoredPosition = new Vector2(0, -380);
            Image fill = NewImage("Fill", button.transform, null, new Color32(76, 186, 80, 255));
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
            text.outlineColor = new Color32(40, 30, 90, 255);
            text.raycastTarget = false;
            text.enableWordWrapping = false;
            RectTransform rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(240, 200);
            return text;
        }
    }
}
