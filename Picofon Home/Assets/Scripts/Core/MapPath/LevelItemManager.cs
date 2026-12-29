using Picofon.Components;

namespace Picofon.Core.MapPath
{
    using System;
    using Cysharp.Threading.Tasks;
    using Picofon.Core.MapPath.Models;
    using PrimeTween;
    using UnityEngine;

    public enum LevelScene
    {
        BasketScene,
        CrossRiverScene,
        BalloonPopSeaScene,
        BalloonPopParty,
    }

    public readonly ref struct LevelData
    {
        public readonly int Id { get; init; }

        public readonly LevelConfig Config { get; init; }

        public readonly LevelType Type { get; init; }

        public readonly LevelState State { get; init; }

        public readonly bool IsScreening { get; init; }
    }

    public sealed class LevelItemManager : MonoBehaviour
    {
        # region Constants

        private const int Rows = 2;

        # endregion

        # region References

        [SerializeField]
        private LevelConfig[] _configurations;

        [Header("References")]
        [SerializeField]
        private RectTransform _canvas;

        [SerializeField]
        private GameObject _levelPrefab;

        [SerializeField]
        private Marker _marker;

        [SerializeField]
        private LevelPath _path;

        [SerializeField]
        private RectTransform _contentRect;

        [Header("Grid placement")]
        [SerializeField]
        private int _startPos = 250;

        [SerializeField]
        private Vector2 _spacing = new(1000, 320);

        # endregion


        // Variables

        private float _containerMiddle;

        private RectTransform _container;

        /// <summary>Planes que no se pudieron pintar en el último RenderLevels.</summary>
        public System.Collections.Generic.List<(int planId, string error)> FailedPlans { get; } = new();

        public void Awake()
        {
            _container = GetComponent<RectTransform>();

            CalculateMiddle().Forget();
        }

        /// <summary>Al deslizar los niveles se viaja por las galaxias del fondo.</summary>
        public void Update()
        {
            if (_containerMiddle <= 0f)
                return;

            float center = -_contentRect.anchoredPosition.x + _containerMiddle;
            GalaxyJourney.Travel((center - _startPos) / _spacing.x, _spacing.x / (_containerMiddle * 2f));
        }

        private async UniTaskVoid CalculateMiddle()
        {
            await UniTask.WaitForEndOfFrame(this);

            _containerMiddle = _canvas.rect.width / 2;
        }

        public void RenderLevels(LevelDataStore store, in Sequence sequence)
        {
            FailedPlans.Clear();

            int count = store.GetPlansCount();
            int current = store.CurrentLevel;
            int last = store.LastLevel;

            // Solo vale el paso del nivel anterior al que toca, y de este mismo mapa.
            if (last != current - 1)
                last = -1;

            // Con todo superado la marca se queda en el último.
            int markerTarget = Mathf.Min(current, count - 1);

            float spacingMiddle = _spacing.y / 2;

            int childCount = _container.childCount;

            Span<Vector2> positions = stackalloc Vector2[count];

            for (int i = 0; i < count; i++)
            {
                int col = i;
                int row = i % Rows;
                float x = _startPos + (col * _spacing.x);
                float y = spacingMiddle * (row == 0 ? -1 : 1);
                Vector2 position = new(x, y);

                RectTransform child;

                if (i < childCount)
                {
                    child = _container.GetChild(i).GetComponent<RectTransform>();
                }
                else
                {
                    GameObject obj = Instantiate(_levelPrefab, _container);
                    child = obj.transform.GetComponent<RectTransform>();
                }

                child.anchoredPosition = position;
                positions[i] = child.position;

                LevelItemView comp = child.GetComponent<LevelItemView>();
                LevelButton button = child.GetComponent<LevelButton>();

                bool locked = i > current;

                TherapyPlan plan = store.GetPlanByIndex(i);

                LevelConfig config;

                try
                {
                    config = ConfigFor(plan, i);
                }
                catch (Exception e)
                {
                    // Punto 37: el nivel se pinta con el icono básico y MapManager
                    // lo registra y lo salta.
                    FailedPlans.Add((plan?.TherapyPlanId ?? 0, e.Message));
                    config = _configurations[0];
                }

                LevelType type = (i & 1) == 0 ? LevelType.Syllable : LevelType.Phoneme;

                LevelState state = LevelState.Unlocked;

                if (locked)
                    state = LevelState.Locked;

                if (i < current)
                    state = LevelState.Completed;

                // Los niveles superados se pueden repetir.
                bool playable = plan?.TherapyTemplate != null || plan is { IsLudicScene: true };
                bool enabled =
                    i == current
                    || (i < current && playable && plan.Status == Picofon.Utils.TherapyStatus.Completed);

                LevelData data = new()
                {
                    Id = i,
                    Config = config,
                    Type = type,
                    State = state,
                    IsScreening = plan.IsScreening,
                };

                button.Init(enabled: enabled, itemView: comp);
                comp.Init(data: in data);
            }

            if (count < childCount)
            {
                for (int i = count; i < childCount; i++)
                {
                    Transform child = _container.GetChild(i);
                    child.gameObject.SetActive(false);
                }
            }

            _path.ChangePath(positions);

            GalaxyJourney.SetMap(count);

            // Sitio a la derecha para la Tierra, donde acaba el viaje.
            const float offset = 1100;

            RectTransform bottomLevel = _container
                .GetChild(count - 1)
                .GetComponent<RectTransform>();

            _contentRect.sizeDelta = new Vector2(
                bottomLevel.anchoredPosition.x + offset,
                _contentRect.sizeDelta.y
            );

            int markerIndex = markerTarget;

            if (last >= 0)
            {
                markerIndex = last;
            }

            RectTransform markerLevel = _container
                .GetChild(markerIndex)
                .GetComponent<RectTransform>();

            _marker.PositionMarker(markerLevel.anchoredPosition);

            RectTransform targetLevel = markerLevel;

            if (last >= 0)
            {
                targetLevel = _container.GetChild(markerTarget).GetComponent<RectTransform>();
                MoveMarkerToLevel(markerTarget, in sequence);
            }

            float targetPositionX = targetLevel.anchoredPosition.x - _containerMiddle;

            if (targetPositionX > 0)
            {
                sequence.Group(
                    Tween.UIAnchoredPositionX(
                        _contentRect,
                        endValue: -targetPositionX,
                        duration: 1f,
                        ease: Ease.OutCubic
                    )
                );
            }
        }

        /// <summary>
        /// Mecánica del nivel. Desde el punto 12 la decide el backend
        /// (plan.Mechanic); si no la envía, se usa la regla por posición.
        /// </summary>
        private LevelConfig ConfigFor(TherapyPlan plan, int index)
        {
            TherapyTemplate template = plan.TherapyTemplate;

            ActivityType activityType =
                template != null ? (ActivityType)template.TaskTypeId : ActivityType.Judge;

            switch (plan.Mechanic)
            {
                case Mechanics.LudicScene when plan.IsLudicScene:
                    return _configurations[2];
                case Mechanics.Segmentation when template != null && template.IsSps:
                    return _configurations[4];
                // Cross River solo tiene judge de ISI, ISM e ISF.
                case Mechanics.CrossRiver
                    when activityType == ActivityType.Judge
                        && template != null
                        && template.SkillId >= 1
                        && template.SkillId <= 3:
                    return _configurations[1];
                case Mechanics.Basket when template != null && !template.IsSps:
                    return _configurations[0];
            }

            // Regla por posición (apps hasta la 9.2.2 y backend sin "mechanic").
            LevelConfig config = _configurations[index & 1];

            if (activityType != ActivityType.Judge)
            {
                config = _configurations[0];
            }

            // Una escena lúdica no tiene template: antes esto lanzaba una excepción
            // y el mapa no se dibujaba.
            if (template != null && template.IsSps)
            {
                config = _configurations[4];
            }

            // Escena lúdica: icono propio (MapManager abre LudicScene directamente).
            if (plan.IsLudicScene && _configurations.Length > 2)
            {
                config = _configurations[2];
            }

            return config;
        }

        public void OnValidate()
        {
            if (_container == null)
                return;

            int childCount = _container.childCount;

            float containerMiddle = _container.rect.width / 2;
            float spacingMiddle = _spacing.x / 2;

            for (int i = 0; i < childCount; i++)
            {
                int col = i % Rows;
                int row = i;
                float x = containerMiddle - spacingMiddle + (col * _spacing.x);
                float y = _startPos + (row * _spacing.y);

                Vector2 position = new(x, y);

                RectTransform child = _container.GetChild(i) as RectTransform;
                if (child != null)
                {
                    child.anchoredPosition = position;
                }
            }
        }

        private void MoveMarkerToLevel(int levelIndex, in Sequence sequence)
        {
            RectTransform targetLevel = _container.GetChild(levelIndex) as RectTransform;

            _marker.MoveMarker(targetLevel.anchoredPosition, in sequence);

            // El foco pasa al siguiente nivel.
            GameAudio.PlaySfx(GameAudio.MarkerMove, 0.6f);
        }
    }
}
