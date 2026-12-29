namespace Picofon.Core.MapPath
{
    using Picofon.Utils;
    using PrimeTween;
    using TMPro;
    using UnityEngine;
    using UnityEngine.Localization.Components;
    using UnityEngine.UI;

    public class Marker : MonoBehaviour
    {
        private readonly Vector2 offset = new(0f, 240f);

        private RectTransform _rectTransform;

        public void Awake()
        {
            const float moveAmount = 30f;

            Transform content = transform.GetChild(0);

            Tween.LocalPositionY(
                content,
                moveAmount,
                0.8f,
                cycles: -1,
                cycleMode: CycleMode.Yoyo,
                ease: Ease.InOutSine
            );

            _rectTransform = transform.GetComponent<RectTransform>();

            SetLabel(content);
            AnimateColors(content);
            AddGuide();
        }

        private static void SetLabel(Transform content)
        {
            TMP_Text label = content.GetComponentInChildren<TMP_Text>(true);

            if (label == null)
                return;

            if (label.TryGetComponent(out LocalizeStringEvent localized))
                localized.enabled = false;

            label.color = new Color32(36, 24, 54, 255);
            label.text = UiLanguage.Text("¡A jugar!", "A jugar!");
        }

        // La burbuja va pasando por los colores de Picofon.
        private static void AnimateColors(Transform content)
        {
            Color32[] colors =
            {
                new(125, 214, 245, 255),
                new(255, 201, 38, 255),
                new(134, 218, 214, 255),
                new(255, 158, 148, 255),
            };

            foreach (Image image in content.GetComponentsInChildren<Image>(true))
            {
                image.color = colors[0];

                Sequence sequence = Sequence.Create(cycles: -1);

                for (int i = 1; i <= colors.Length; i++)
                {
                    sequence.ChainDelay(1.6f);
                    sequence.Chain(Tween.Color(image, colors[i % colors.Length], 0.8f, Ease.InOutSine));
                }
            }
        }

        // Lluni acompaña al nivel que toca, a la izquierda del camino.
        private void AddGuide()
        {
            Sprite sprite = Resources.Load<Sprite>("Images/CrossRiver/Lluni");

            if (sprite == null)
                return;

            GameObject guide = new("Lluni", typeof(RectTransform), typeof(Image));
            guide.transform.SetParent(transform, false);

            Image image = guide.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;

            RectTransform rect = image.rectTransform;
            rect.sizeDelta = new Vector2(230f, 260f);
            rect.anchoredPosition = new Vector2(-270f, -190f);

            Tween.LocalRotation(
                rect,
                new Vector3(0f, 0f, -4f),
                new Vector3(0f, 0f, 4f),
                1.2f,
                Ease.InOutSine,
                cycles: -1,
                cycleMode: CycleMode.Yoyo
            );
        }

        public void PositionMarker(Vector2 position)
        {
            _rectTransform.anchoredPosition = position + offset;
        }

        public void MoveMarker(Vector2 position, in Sequence sequence)
        {
            sequence.Chain(
                Tween.UIAnchoredPosition(_rectTransform, position + offset, 1f, Ease.InOutBack)
            );
        }
    }
}
