using Picofon.Activities.Feedback;
using Picofon.Core.MapPath.Services;
using Picofon.Core.Session.Models;
using Picofon.Core.Session.Services;
using Picofon.Utils;

namespace Picofon.Activities.Basket
{
    using System;
    using Cysharp.Threading.Tasks;
    using UnityEngine;

    public readonly struct TaskInfo
    {
        public readonly bool IsCorrect { get; init; }

        public readonly int TaskIndex { get; init; }

        public readonly PresentedWordDTO[] PresentedWords { get; init; }

        public readonly int? SelectedButton { get; init; }
    }

    public class SessionManager : MonoBehaviour
    {
        private GeneralSessionDTO _sessionInfo;
        private TherapySessionDTO[] _sessionResults;

        private DateTime _activityStartTime;
        private bool _taskCompleted = false;

        public void InitializeSession(
            GeneralSessionDTO sessionInfo,
            TherapySessionDTO[] sessionResults,
            bool completed
        )
        {
            _sessionInfo = sessionInfo;
            _sessionResults = sessionResults;
            _taskCompleted = completed;
        }

        public void StartTime()
        {
            if (_taskCompleted)
                return;

            _activityStartTime = DateTime.UtcNow;
        }

        // Al repetir un nivel superado los juegos no inicializan la sesión.
        private bool IsReplay => _taskCompleted || _sessionResults == null;

        public void RecordActivityResult(in TaskInfo taskInfo)
        {
            if (IsReplay)
                return;

            DateTime now = DateTime.UtcNow;
            TimeSpan activityDuration = now - _activityStartTime;

            _sessionResults[taskInfo.TaskIndex] = new TherapySessionDTO
            {
                IsCorrect = taskInfo.IsCorrect,
                StartedAt = _activityStartTime,
                DurationSeconds = (float)activityDuration.TotalSeconds,
                CompletedAt = now,
                PresentedWords = taskInfo.PresentedWords ?? Array.Empty<PresentedWordDTO>(),
                SelectedButton = taskInfo.SelectedButton,
            };
        }

        /// <returns>false si el resultado no se pudo guardar y el nivel sigue pendiente.</returns>
        public async UniTask<bool> EndSession()
        {
            // TODO: descoment this
            // if (Application.isEditor)
            //     return;

            if (IsReplay)
                return true;

            SessionService sessionService = new();

            // bulk-v2 guarda los resultados y marca el nivel COMPLETED en la misma
            // transacción. No se hace PATCH antes: el backend rechazaba los
            // resultados de un nivel que ya no estaba ACTIVE (409).
            bool saved = await ResultSaver.Save(
                () => sessionService.CreateTherapySession(_sessionInfo, _sessionResults)
            );

            if (!saved)
                return false;

            LearningRateService learningRateService = new(0);

            await learningRateService.CalculateLearningRate(
                childId: _sessionInfo.ChildId,
                therapyPlan: _sessionInfo.TherapyPlanId
            );

            return true;
        }
    }
}
