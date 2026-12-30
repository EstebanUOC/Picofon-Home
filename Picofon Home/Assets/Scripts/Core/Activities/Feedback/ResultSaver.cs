using Picofon.Core.Auth;
using Picofon.Core.Navigation;
using Picofon.Core.Network;
using Picofon.Utils;

namespace Picofon.Activities.Feedback
{
    using System;
    using Cysharp.Threading.Tasks;
    using UnityEngine;
    using UnityEngine.EventSystems;
    using UnityEngine.UI;

    /// <summary>
    /// Guarda el resultado de un nivel sin perderlo si falla la conexión: avisa
    /// mientras se guarda y, si no se consigue, deja reintentar o volver al mapa.
    /// </summary>
    public static class ResultSaver
    {
        // Por encima de la celebración del nivel.
        private const int SortingOrder = 600;

        private const float NoticeDelaySeconds = 1.5f;

        /// <returns>false si no se guardó: el nivel sigue pendiente.</returns>
        public static async UniTask<bool> Save(Func<UniTask<ApiResult>> send)
        {
            while (true)
            {
                ApiResult result = await SendWithNotice(send);

                if (result.Success)
                    return true;

                if (result.Error != null)
                {
                    // El servidor no lo admite: manda el estado que él tenga.
                    PerformanceLog.LogError($"Resultado rechazado: {result.Error}");
                    MapPathPayload.NextAction = NextAction.Reload;
                    return true;
                }

                if (!await AskToRetry())
                    return false;
            }
        }

        private static async UniTask<ApiResult> SendWithNotice(Func<UniTask<ApiResult>> send)
        {
            bool done = false;
            ShowNotice(() => done).Forget();

            try
            {
                return await send();
            }
            finally
            {
                done = true;
            }
        }

        private static async UniTaskVoid ShowNotice(Func<bool> isDone)
        {
            float showAt = Time.unscaledTime + NoticeDelaySeconds;
            await UniTask.WaitUntil(() => isDone() || Time.unscaledTime >= showAt);

            if (isDone())
                return;

            RectTransform root = CreateOverlay("Saving Notice");
            Image pill = KidsUi.Rounded("Notice", root, Color.white, new Vector2(620f, 150f), Vector2.zero);
            KidsUi.Text(pill.transform, UiLanguage.Text("Guardando…", "Desant…"), 60f, KidsUi.Ink, new Vector2(540f, 110f), Vector2.zero);

            await UniTask.WaitUntil(isDone);

            if (root != null)
                UnityEngine.Object.Destroy(root.gameObject);
        }

        private static async UniTask<bool> AskToRetry()
        {
            bool? retry = null;

            RectTransform root = CreateOverlay("Not Saved Dialog");
            RectTransform card = KidsUi.Card(root, new Vector2(1120f, 620f), KidsUi.Teal);

            Image lluni = KidsUi.Picture("Lluni", card, Resources.Load<Sprite>("Images/CrossRiver/Lluni"), Color.white, new Vector2(280f, 340f), new Vector2(-370f, 80f));
            lluni.preserveAspect = true;

            KidsUi.Text(card, UiLanguage.Text("No hay conexión", "No hi ha connexió"), 66f, KidsUi.Ink, new Vector2(680f, 100f), new Vector2(150f, 170f));
            KidsUi.Text(
                card,
                UiLanguage.Text(
                    "Aún no hemos podido guardar este nivel. Si vuelves al mapa, tendrás que jugarlo otra vez.",
                    "Encara no hem pogut desar aquest nivell. Si tornes al mapa, l'hauràs de tornar a jugar."
                ),
                42f,
                KidsUi.DarkTeal,
                new Vector2(660f, 160f),
                new Vector2(150f, 35f)
            );

            KidsUi.Button(card, UiLanguage.Text("Reintentar", "Reintentar"), KidsUi.Teal, Color.white, new Vector2(560f, 140f), new Vector2(215f, -185f), () => retry = true);
            KidsUi.Button(
                card,
                UiLanguage.Text("Al mapa", "Al mapa"),
                new Color32(217, 240, 242, 255),
                KidsUi.DarkTeal,
                new Vector2(380f, 140f),
                new Vector2(-290f, -185f),
                () => retry = false
            );

            await UniTask.WaitUntil(() => retry.HasValue || root == null);

            if (root != null)
                UnityEngine.Object.Destroy(root.gameObject);

            return retry ?? false;
        }

        private static RectTransform CreateOverlay(string name)
        {
            if (EventSystem.current == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            RectTransform root = KidsUi.Overlay(name, () => { });
            root.GetComponent<Canvas>().sortingOrder = SortingOrder;
            return root;
        }
    }
}
