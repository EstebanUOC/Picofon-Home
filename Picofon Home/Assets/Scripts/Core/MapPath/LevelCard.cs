namespace Picofon.Core.MapPath
{
    using System;
    using Picofon.Components;
    using Picofon.Core.Navigation;
    using Picofon.Utils;
    using PrimeTween;
    using UnityEngine;
    using UnityEngine.UI;

    /// <summary>
    /// Tarjeta que se abre al tocar un nivel: jugar el que toca o repetir uno
    /// ya superado. Se cierra tocando fuera.
    /// </summary>
    public static class LevelCard
    {
        public static void Show(Sprite icon, int index, bool completed, Action onPlay)
        {
            if (BackButton.CloseOverlay != null || BackButton.Blocked)
                return;

            RectTransform root = null;

            void Close()
            {
                BackButton.CloseOverlay = null;
                UnityEngine.Object.Destroy(root.gameObject);
            }

            root = KidsUi.Overlay("Level Card", Close);
            BackButton.CloseOverlay = Close;

            Color32 color = GalaxyJourney.ButtonColor(index);
            RectTransform card = KidsUi.Card(root, new Vector2(800f, 760f), color);

            Image circle = KidsUi.Rounded("Icon", card, color, new Vector2(230f, 230f), new Vector2(0f, 200f));
            KidsUi.Picture("Image", circle.transform, icon, Color.white, new Vector2(160f, 160f), Vector2.zero).preserveAspect = true;

            KidsUi.Text(card, UiLanguage.Text("Nivel ", "Nivell ") + (index + 1), 72f, KidsUi.Ink, new Vector2(640f, 100f), new Vector2(0f, 20f));

            Sprite star = Resources.Load<Sprite>("Images/Galaxy/Star");

            for (int i = -1; i <= 1; i++)
            {
                Color32 tint = completed ? new Color32(255, 201, 38, 255) : new Color32(217, 230, 236, 255);
                Image image = KidsUi.Picture("Star", card, star, tint, new Vector2(110f, 110f), new Vector2(i * 120f, -85f));

                if (completed)
                    Tween.Scale(image.transform, 0f, 1f, 0.35f, Ease.OutBack, startDelay: 0.15f + (i + 1) * 0.12f);
            }

            KidsUi.Button(
                card,
                completed ? UiLanguage.Text("¡Otra vez!", "Una altra vegada!") : UiLanguage.Text("¡A jugar!", "A jugar!"),
                KidsUi.Teal,
                Color.white,
                new Vector2(600f, 150f),
                new Vector2(0f, -250f),
                () =>
                {
                    Close();
                    BackButton.Blocked = true;
                    onPlay();
                }
            );
        }
    }
}
