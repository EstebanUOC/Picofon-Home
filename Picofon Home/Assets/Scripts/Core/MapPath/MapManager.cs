using Picofon.Components;
using Picofon.Core.Auth;
using Picofon.Core.MapPath.Events;
using Picofon.Core.MapPath.Models;
using Picofon.Core.MapPath.Services;
using Picofon.Core.Network;
using Picofon.Utils;

namespace Picofon.Core.MapPath
{
    using System.Text.Json;
    using Cysharp.Threading.Tasks;
    using PrimeTween;
    using UnityEngine;
    using UnityEngine.SceneManagement;

    public enum ActivityType : byte
    {
        Judge = 1,
        Select = 2,
        Relate = 3,
    }

    public class MapManager : MonoBehaviour
    {
        #region References

        [SerializeField]
        private LevelSelectEventChannel _eventChannel;

        [Space]
        [SerializeField]
        private LevelItemManager _itemManager;

        [Space]
        [SerializeField]
        private Fade _transition;

        [SerializeField]
        private Counter _counter;

        [SerializeField]
        private ModalMap _modal;

        #endregion

        // Variables

        private string _conductedById;

        // Punto 43: amigos de Lluni liberados, junto al contador de oralnitas.
        private Counter _friendsCounter;

        public void Start()
        {
            GamePrefs.PreferredLanguageID = MapPathPayload.LanguageId;

            string childId = MapPathPayload.ChildId;
            _conductedById = MapPathPayload.ConductedById;

            // El cohete también viaja mientras se carga el mapa.
            _transition.FirstLoad();

#if DEBUG

            if (string.IsNullOrEmpty(childId))
            {
                childId = "QA261020";
                _conductedById = "noXJSkWJnCW5iSEu32n5Kvofq5a2";

                MapPathPayload.NextAction = NextAction.Reload;

                PerformanceLog.LogWarning("Using default parameters for testing in Editor");
            }

# endif

            LoadPlans(childId).Forget();
        }

        public void OnEnable()
        {
            _eventChannel.OnEventRaised += HandleLevelSelected;
        }

        public void OnDestroy()
        {
            _eventChannel.OnEventRaised -= HandleLevelSelected;
        }

        private async UniTaskVoid LoadPlans(string childId)
        {
            switch (MapPathPayload.NextAction)
            {
                case NextAction.Load:
                    await LoadOralnitas(childId);

                    await UniTask.WaitForEndOfFrame(this);

                    break;

                case NextAction.Reload:
                    await LevelDataStore.Instance.LoadPlans(childId);

                    // Punto 37: tras saltar un nivel que no cargaba puede no quedar
                    // ninguno activo; entonces se piden niveles nuevos al modelo
                    // adaptativo, como al terminar el último nivel.
                    if (LevelDataStore.Instance.HasNoPlans())
                    {
                        await LoadScene("AuthScene");
                        return;
                    }

                    if (!LevelDataStore.Instance.HasActivePlans() && MapPathPayload.IsAIEnabled)
                    {
                        await CalculateLearningRate(childId);

                        await LevelDataStore.Instance.LoadPlans(childId);
                    }

                    await LoadOralnitas(childId);

                    break;

                case NextAction.CalculateLR:
                    await CalculateLearningRate(childId);

                    await LevelDataStore.Instance.LoadPlans(childId);

                    await LoadOralnitas(childId);

                    break;

                default:
                    break;
            }

            Sequence sequence = _transition.ZoomIn();

            _itemManager.RenderLevels(store: LevelDataStore.Instance, sequence: in sequence);
            LevelDataStore.Instance.ClearLastLevel();

            _counter.ShowFixed();

            if (_friendsCounter != null)
            {
                _friendsCounter.ShowFixed();
            }

            await SkipLevelsThatFailedToRender(childId);
        }

        // Evita un bucle de recargas si el backend no puede saltar los niveles.
        private static int _renderSkipReloads;

        /// <summary>Punto 37: un nivel que no se pudo pintar se registra y se salta.</summary>
        private async UniTask SkipLevelsThatFailedToRender(string childId)
        {
            if (_itemManager.FailedPlans.Count == 0)
            {
                _renderSkipReloads = 0;
                return;
            }

            bool skipped = false;

            foreach ((int planId, string error) in _itemManager.FailedPlans)
            {
                skipped |= await LevelSkipper.Report(
                    childId,
                    planId,
                    LevelIssueStage.MapRender,
                    error
                );
            }

            if (skipped && _renderSkipReloads++ < 2)
            {
                MapPathPayload.NextAction = NextAction.Reload;
                SceneManager.LoadScene("MapPathScene");
            }
        }

        private async UniTask CalculateLearningRate(string childId)
        {
            LearningRateService service = new(0);

            int planId = LevelDataStore.Instance.GetLastPlan().TherapyPlanId;

            ApiResult<LearningRateData> result = await service.GetLearningRate(
                childId: childId,
                therapyPlan: planId
            );

            if (!result.Success)
            {
                // 409 ACTIVE_LEVELS_REMAIN / HOME_DISCOVERY_IN_PROGRESS /
                // POLICY_CURRICULUM_ALREADY_STARTED: el niño ya tiene niveles; LoadPlans
                // recarga y se juega el ACTIVE pendiente.
                if (result.Error is { MeansReloadPlans: true })
                {
                    PerformanceLog.LogWarning($"[Map] Recargando planes: {result.Error}");
                    return;
                }

                // TODO: Show modal with error message, and load the AuthScene after user clicks OK

                await _modal.Show(UiLanguage.Text("No se han podido cargar los siguientes niveles.", "No s'han pogut carregar els nivells següents."));

                await LoadScene("AuthScene");

                return;
            }

            // levels = [] cuando la ruta de la Policy está completa: no hay nada que crear.
            if (
                result.Data.Levels.ValueKind == JsonValueKind.Array
                && result.Data.Levels.GetArrayLength() == 0
            )
            {
                PerformanceLog.Log("[Map] Ruta completada: no hay niveles nuevos.");
                return;
            }

            TherapyPlanBulkData data = new()
            {
                ChildId = childId,
                AssignedById = MapPathPayload.ConductedById,
                Vowel = LevelDataStore.Instance.GetLastPlan().Vowel,
                Levels = result.Data.Levels,
            };

            ApiResult resultCreate = await service.CreateTherapyPlanBulk(data);

            if (!resultCreate.Success)
            {
                if (resultCreate.Error is { MeansReloadPlans: true })
                {
                    PerformanceLog.LogWarning($"[Map] Recargando planes: {resultCreate.Error}");
                    return;
                }

                if (resultCreate.Error is { StatusCode: 409 or 422 })
                {
                    // MIXED_POLICY_VERSIONS / POLICY_LANGUAGE_MISMATCH /
                    // PINNED_POLICY_VERSION_MISMATCH / HOME_DISCOVERY_*: error de datos.
                    // Ya está registrado; no se reintenta y se recargan los planes.
                    await _modal.Show(UiLanguage.Text("No se han podido cargar los siguientes niveles.", "No s'han pogut carregar els nivells següents."));
                    return;
                }

                await _modal.Show(UiLanguage.Text("No se han podido cargar los siguientes niveles.", "No s'han pogut carregar els nivells següents."));

                await LoadScene("AuthScene");

                return;
            }

            await _modal.Show(UiLanguage.Text("Niveles cargados correctamente, ¡a jugar!", "Nivells carregats correctament, a jugar!"));
        }

        private void HandleLevelSelected(LevelConfig config, int index)
        {
            TherapyPlan plan = LevelDataStore.Instance.GetPlanByIndex(index);

            LevelCard.Show(
                config.LevelIcon,
                index,
                completed: plan.Status == TherapyStatus.Completed,
                onPlay: () => StartLevel(config, index)
            );
        }

        private void StartLevel(LevelConfig config, int index)
        {
            GalaxyJourney.Play(index);

            TherapyPlan plan = LevelDataStore.Instance.GetPlanByIndex(index);

            TherapyTemplate template = plan.TherapyTemplate;

            if (plan.IsLudicScene)
            {
                // Escena lúdica (ludic_mission_dust): la escena pide los disparos y
                // guarda el resultado en /ludic-scene/plan/{id} (eso completa el plan).
                LevelPayload.Params = new ActivityRequestParams
                {
                    PlanId = plan.TherapyPlanId,
                    ChildId = plan.ChildId,
                    ConductedById = _conductedById,
                };

                LevelPayload.Language = (LanguageID)plan.LanguageId;
                LevelPayload.IsFinalLevel = IsFinalLevel(plan);
                LevelPayload.TaskCompleted = plan.Status == TherapyStatus.Completed;

                SceneManager.LoadScene("LudicScene");
                return;
            }

            if (template == null)
            {
                // Punto 37: se registra, se salta y el mapa sigue con el siguiente.
                PerformanceLog.LogWarning($"[Map] Plan {plan.TherapyPlanId} sin template; se salta.");
                SkipBrokenPlan(plan).Forget();
                return;
            }

            LevelPayload.Params = new ActivityRequestParams
            {
                PlanId = plan.TherapyPlanId,
                ChildId = plan.ChildId,
                ConductedById = _conductedById,
            };

            LevelPayload.Skill = (ActivitySkill)template.SkillId;
            LevelPayload.Language = (LanguageID)plan.LanguageId;

            LevelPayload.IsFinalLevel = IsFinalLevel(plan);

            LevelPayload.Vowel = plan.Vowel;

            ActivityType type = (ActivityType)template.TaskTypeId;

            LevelPayload.TaskCompleted = plan.Status == TherapyStatus.Completed;

            LevelPayload.IsAIEnabled = MapPathPayload.IsAIEnabled;

            string suffix = type switch
            {
                ActivityType.Judge => "J",
                ActivityType.Select => "S",
                ActivityType.Relate => "R",
                _ => "",
            };

            string scene = $"{config.SceneName}_{suffix}";

            if (template.IsSps)
            {
                scene = type == ActivityType.Relate ? "Segmentation_R" : "Segmentation";
            }

            if (template.IsCombineSyllables)
            {
                scene = "CombineSyllables";
            }

            SceneManager.LoadScene(scene);
        }

        // Repetir el último nivel no debe pedir niveles nuevos.
        private static bool IsFinalLevel(TherapyPlan plan)
        {
            return plan.Status != TherapyStatus.Completed
                && LevelDataStore.Instance.GetLastPlan().TherapyPlanId == plan.TherapyPlanId;
        }

        private async UniTaskVoid SkipBrokenPlan(TherapyPlan plan)
        {
            await LevelSkipper.Report(
                plan.ChildId,
                plan.TherapyPlanId,
                LevelIssueStage.NoTemplate,
                $"plan_type={plan.PlanType}"
            );

            MapPathPayload.NextAction = NextAction.Reload;
            SceneManager.LoadScene("MapPathScene");
        }

        private async UniTask LoadOralnitas(string childId)
        {
            OralnitasService service = new(0);

            ApiResult<OralnitasData> response = await service.GetOralnitas(childId);

            if (!response.Success)
            {
                PerformanceLog.Log($"Failed to load Oralnitas data: {response.Message}");
                return;
            }

            _counter.SetScore(response.Data.CorrectAnswers);

            if (response.Data.FriendsTotal is int friends)
            {
                if (_friendsCounter == null)
                {
                    _friendsCounter = _counter.CreateFixedNeighbour(
                        "Friends Counter",
                        Resources.Load<Sprite>("Images/CrossRiver/Lluni")
                    );
                }

                _friendsCounter.SetScore(friends);
            }
        }

        private async UniTask LoadScene(string sceneName)
        {
            AsyncOperation loadOperation = SceneManager.LoadSceneAsync(sceneName);
            loadOperation.allowSceneActivation = false;

            await UniTask.WaitUntil(() => loadOperation.progress >= 0.9f);
        }
    }
}
