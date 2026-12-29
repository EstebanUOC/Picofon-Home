using Picofon.Core.Auth;
using Picofon.Core.MapPath.Services;
using Picofon.Core.Network;
using Picofon.Utils;

namespace Picofon.Core.MapPath
{
    using System.Text.Json;
    using Cysharp.Threading.Tasks;
    using UnityEngine;
    using UnityEngine.SceneManagement;

    /// <summary>Etapas de LEVEL_ISSUE.stage en el backend.</summary>
    public static class LevelIssueStage
    {
        public const string MapRender = "MAP_RENDER";
        public const string NoTemplate = "NO_TEMPLATE";
        public const string LoadActivities = "LOAD_ACTIVITIES";
        public const string NoActivities = "NO_ACTIVITIES";
        public const string Exception = "EXCEPTION";
    }

    public readonly struct LevelIssueRequest
    {
        public readonly string ChildId { get; init; }

        public readonly int? TherapyPlanId { get; init; }

        public readonly string Stage { get; init; }

        public readonly string Detail { get; init; }

        public readonly string AppVersion { get; init; }

        public readonly string Platform { get; init; }

        public readonly bool SkipLevel { get; init; }
    }

    public readonly struct LevelIssueData
    {
        public readonly bool PlanSkipped { get; init; }

        public readonly int ActivePlansRemaining { get; init; }
    }

    /// <summary>
    /// Punto 37: si un nivel no se puede pintar o cargar, se registra en el
    /// backend (POST /level-issues), el nivel se salta y el niño vuelve al mapa
    /// con el siguiente. Si no le quedan niveles, el mapa pide niveles nuevos
    /// al modelo adaptativo (MapManager, NextAction.Reload).
    /// </summary>
    public static class LevelSkipper
    {
        private static bool _busy;

        /// <summary>Registra y salta el nivel. Devuelve true si el backend lo saltó.</summary>
        public static async UniTask<bool> Report(
            string childId,
            int? planId,
            string stage,
            string detail,
            bool skip = true
        )
        {
            LevelIssueRequest request = new()
            {
                ChildId = childId,
                TherapyPlanId = planId,
                Stage = stage,
                Detail = detail is { Length: > 3900 } ? detail[..3900] : detail,
                AppVersion = Application.version,
                Platform = Application.platform.ToString(),
                SkipLevel = skip,
            };

            PerformanceLog.LogWarning($"[LevelIssue] {stage} plan={planId}: {detail}");

            try
            {
                byte[] raw = await HttpClientUnity.PostAsyncBytes(
                    url: ApiConfig.BaseUrl + "level-issues",
                    data: JsonHelper.ToBytes(in request),
                    timeoutSeconds: 10
                );

                using JsonDocument doc = JsonDocument.Parse(raw);
                ApiResponseView<LevelIssueData> view = new(doc.RootElement);

                return view.Success && view.Data.PlanSkipped;
            }
            catch (System.Exception e)
            {
                // Sin red o backend anterior (sin /level-issues): no se salta nada.
                PerformanceLog.LogError($"[LevelIssue] No se pudo registrar: {e.Message}");
                return false;
            }
        }

        /// <summary>
        /// Registra el fallo del nivel en juego, lo salta y vuelve al mapa,
        /// que recarga los niveles (y genera nuevos si no queda ninguno).
        /// </summary>
        /// <param name="cancelIfNotSkipped">
        /// Si el backend no lo pudo saltar (sin /level-issues), se cancela el plan
        /// como antes (PATCH de status), para que el niño no se quede atascado.
        /// </param>
        public static async UniTask SkipAndReturnToMap(
            string stage,
            string detail,
            bool cancelIfNotSkipped = false
        )
        {
            if (_busy)
            {
                return;
            }

            // Un nivel ya superado que no carga al repetirlo no se salta ni se
            // cancela: se vuelve al mapa con el progreso intacto.
            if (LevelPayload.TaskCompleted)
            {
                PerformanceLog.LogWarning($"[LevelIssue] {stage} al repetir un nivel: {detail}");
                SceneManager.LoadScene("MapPathScene");
                return;
            }

            _busy = true;

            try
            {
                ActivityRequestParams @params = LevelPayload.Params;

                bool skipped = await Report(@params.ChildId, @params.PlanId, stage, detail);

                if (!skipped && cancelIfNotSkipped)
                {
                    await new TherapyPlanService(0).ChangePlanStatus(
                        id: @params.PlanId,
                        status: TherapyStatus.Cancelled
                    );
                }

                MapPathPayload.NextAction = NextAction.Reload;
            }
            finally
            {
                _busy = false;
            }

            SceneManager.LoadScene("MapPathScene");
        }
    }
}
