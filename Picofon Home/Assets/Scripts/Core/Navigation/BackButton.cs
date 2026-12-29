namespace Picofon.Core.Navigation
{
    using System;
    using Picofon.Utils;
    using UnityEngine;
    using UnityEngine.EventSystems;
    using UnityEngine.UI;

    /// <summary>
    /// Flecha para volver atrás, siempre a la vista arriba a la izquierda. El
    /// botón o gesto "atrás" de Android hace lo mismo; en iOS se usa la flecha.
    /// </summary>
    public class BackButton : MonoBehaviour
    {
        /// <summary>Cierra el aviso abierto; mientras exista, "atrás" lo cierra primero.</summary>
        public static Action CloseOverlay;

        /// <summary>Evita salir mientras se celebra el final y se guarda el nivel.</summary>
        public static bool Blocked;

        private Action _onBack;
        private bool _confirm;
        private RectTransform _menu;
        private CanvasGroup _group;

        /// <param name="menu">Si se indica, la flecha solo se ve cuando ese menú está en pantalla.</param>
        public static void Create(Transform parent, Vector2 position, bool confirm, Action onBack, RectTransform menu = null)
        {
            Blocked = false;
            CloseOverlay = null;

            if (EventSystem.current == null && FindObjectOfType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            Vector2 size = new(110f, 110f);
            Image border = KidsUi.Rounded("Back", parent, KidsUi.Teal, size, position);
            RectTransform rect = border.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = position;

            Image fill = KidsUi.Rounded("Fill", border.transform, Color.white, size - new Vector2(14f, 14f), Vector2.zero);

            for (int i = -1; i <= 1; i += 2)
            {
                Image bar = KidsUi.Picture("Arrow", fill.transform, null, KidsUi.DarkTeal, new Vector2(42f, 13f), new Vector2(-4f, i * 12.5f));
                bar.rectTransform.localRotation = Quaternion.Euler(0f, 0f, i * 45f);
            }

            BackButton back = border.gameObject.AddComponent<BackButton>();
            back._onBack = onBack;
            back._confirm = confirm;
            back._menu = menu;
            back._group = border.gameObject.AddComponent<CanvasGroup>();
            KidsUi.Clickable(border, back.Press);
            back.Refresh();
        }

        public void Update()
        {
            Refresh();

            if (!Input.GetKeyDown(KeyCode.Escape))
                return;

            if (CloseOverlay != null)
                CloseOverlay();
            else if (_group.interactable)
                Press();
        }

        private void Refresh()
        {
            bool visible = _menu == null || _menu.anchoredPosition.x >= 0f;
            _group.alpha = visible ? 1f : 0f;
            _group.interactable = _group.blocksRaycasts = visible;
        }

        private void Press()
        {
            if (Blocked || CloseOverlay != null)
                return;

            if (_confirm)
                AskToLeave();
            else
                Leave();
        }

        private void Leave()
        {
            Blocked = true;
            _onBack();
        }

        private void AskToLeave()
        {
            RectTransform root = null;

            void Close()
            {
                CloseOverlay = null;
                Destroy(root.gameObject);
            }

            root = KidsUi.Overlay("Leave Dialog", Close);
            CloseOverlay = Close;

            RectTransform card = KidsUi.Card(root, new Vector2(1120f, 620f), KidsUi.Teal);

            Image lluni = KidsUi.Picture("Lluni", card, Resources.Load<Sprite>("Images/CrossRiver/Lluni"), Color.white, new Vector2(280f, 340f), new Vector2(-370f, 80f));
            lluni.preserveAspect = true;

            KidsUi.Text(card, UiLanguage.Text("¿Volvemos al mapa?", "Tornem al mapa?"), 66f, KidsUi.Ink, new Vector2(680f, 100f), new Vector2(150f, 170f));
            KidsUi.Text(
                card,
                UiLanguage.Text("Este juego volverá a empezar la próxima vez.", "Aquest joc tornarà a començar la pròxima vegada."),
                42f,
                KidsUi.DarkTeal,
                new Vector2(660f, 130f),
                new Vector2(150f, 45f)
            );

            KidsUi.Button(card, UiLanguage.Text("Seguir jugando", "Continuar jugant"), KidsUi.Teal, Color.white, new Vector2(560f, 140f), new Vector2(215f, -185f), Close);
            KidsUi.Button(
                card,
                UiLanguage.Text("Volver", "Tornar"),
                new Color32(217, 240, 242, 255),
                KidsUi.DarkTeal,
                new Vector2(380f, 140f),
                new Vector2(-290f, -185f),
                () =>
                {
                    Close();
                    Leave();
                }
            );
        }
    }
}
