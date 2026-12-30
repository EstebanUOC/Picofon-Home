namespace Picofon.Activities.CombineSyllables
{
    using System;
    using Cysharp.Threading.Tasks;
    using Picofon.Activities.Basket;
    using Picofon.Activities.Basket.DTOs.Responses;
    using Picofon.Activities.Basket.Services;
    using Picofon.Activities.Feedback;
    using Picofon.Components;
    using Picofon.Core.Auth;
    using Picofon.Core.MapPath;
    using Picofon.Core.Network;
    using Picofon.Core.Session.Models;
    using Picofon.Utils;
    using PrimeTween;
    using TMPro;
    using UnityEngine;
    using UnityEngine.SceneManagement;

    /// <summary>
    /// Combinar sílabas · Juzgar (skill 5, CS judge, punto 56).
    ///
    /// Arriba, dos cartas con las partes (pi + rata); abajo, dos opciones
    /// (pirata y una palabra que comparte sílaba). El niño toca la opción que
    /// se forma al juntar las partes. Tocar una parte la vuelve a decir.
    ///
    /// La escena es una copia de Segmentation: reutiliza menú, contador, barra
    /// de progreso, fundido y feedback. Las cuatro cartas se crean al empezar
    /// clonando la carta (Papirus) de la escena; la posición y el tamaño se
    /// ajustan desde el Inspector.
    ///
    /// Instrucción y feedback hablados: Resources/Audio/CombineSyllables.
    ///
    /// Datos: GET /questions/{plan}/{niño} (backend 2.5.13). Resultado: POST
    /// /therapy-task-result/bulk con 2 MAIN + 1 CORRECT_OPTION + 1 DISTRACTOR
    /// y la opción tocada marcada como seleccionada.
    /// </summary>
    public class CombineSyllablesManager : MonoBehaviour
    {
        // Pausa entre los audios de la presentación de cada ronda.
        private const float AudioGapSeconds = 0.6f;

        // Si la carga (datos + audios) no termina en este tiempo, se registra
        // en LEVEL_ISSUE y se vuelve al mapa: la nave no se queda para siempre.
        private const int LoadTimeoutSeconds = 40;

        #region References

        [Header("Carta plantilla de la escena (Papirus)")]
        [SerializeField]
        private Transform _papirusTransform;

        [Header("Objetos de Segmentation que aquí no se usan")]
        [SerializeField]
        private Transform _buttonsTransform;

        [SerializeField]
        private Transform _handsTransform;

        [Space]
        [SerializeField]
        private GameMenu _gameMenu;

        [SerializeField]
        private Fade _fade;

        [SerializeField]
        private ProgressBar _progressBar;

        [SerializeField]
        private Counter _counter;

        [SerializeField]
        private FeedbackController _feedbackController;

        [Space]
        [SerializeField]
        private RectTransform _progressBarTransform;

        [SerializeField]
        private RectTransform _counterTransform;

        [SerializeField]
        private RectTransform _menuTransform;

        [Header("Disposición (unidades de mundo, cámara ortográfica de tamaño 5)")]
        [SerializeField]
        private Vector2 _partsCenter = new(0.6f, 2.0f);

        [SerializeField]
        private float _partsSpacing = 4.6f;

        [SerializeField]
        private float _partsScale = 0.42f;

        [SerializeField]
        private Vector2 _optionsCenter = new(0.6f, -2.3f);

        [SerializeField]
        private float _optionsSpacing = 5.4f;

        [SerializeField]
        private float _optionsScale = 0.5f;

        [SerializeField]
        private Color _correctTint = new(0.55f, 1f, 0.55f, 1f);

        [SerializeField]
        private Color _wrongTint = new(1f, 0.72f, 0.3f, 1f);

        [Header("Solo en el Editor: probar la escena con Play sin pasar por el mapa")]
        [SerializeField]
        private int _editorPlanId;

        [SerializeField]
        private string _editorChildId;

        [SerializeField]
        private LanguageID _editorLanguage = LanguageID.Spanish;

        #endregion

        private sealed class Card
        {
            public Transform Root;
            public SpriteRenderer Frame;
            public SpriteRenderer Image;
            public SimplePhysicalButton Button;
            public TMP_Text Label;
            public Transform LabelTransform;
            public Vector3 BaseScale;
        }

        private readonly Card[] _parts = new Card[2];
        private readonly Card[] _options = new Card[2];

        private SessionManager _sessionManager;

        private CombineSyllablesActivity[] _activities;
        private int _currentIndex;

        private bool _taskCompleted;
        private bool _interactable;
        private bool _clueVisible;

        // Sube con cada ronda y cada respuesta: un audio pendiente de una
        // ronda anterior no suena.
        private int _roundToken;

        // Locuciones de la escena (Resources/Audio/CombineSyllables, CA- o SP-):
        // I1 "Mira els dibuixos. Què són?", I2 "Si ajuntem les dues paraules,
        // quina paraula formem? Toca-la.", P "Molt bé! Sí, formem la paraula…",
        // N "Fixa't bé! Ajuntant-les formem la paraula…". Si falta alguna, la
        // escena sigue sin ella.
        private AudioClip _lookClip;
        private AudioClip _questionClip;
        private AudioClip _positiveClip;
        private AudioClip _negativeClip;

        private float _defaultCounterX;
        private float _defaultProgressBarValue;
        private float _defaultMenuX;

        // Paso de la carga en curso: va en el detalle de LEVEL_ISSUE si falla.
        private string _loadStep = "start";
        private bool _failed;

        private CombineSyllablesActivity Current => _activities[_currentIndex];

        public void Awake()
        {
            _sessionManager = GetComponent<SessionManager>();

            if (_sessionManager == null)
            {
                _sessionManager = gameObject.AddComponent<SessionManager>();
            }

            _gameMenu.OnMenuOptionSelected += HandleMenuOptionSelected;

            if (_buttonsTransform != null)
                _buttonsTransform.gameObject.SetActive(false);

            if (_handsTransform != null)
                _handsTransform.gameObject.SetActive(false);

            BuildCards();
        }

        public void OnDestroy()
        {
            AudioManager.Instance?.UnloadAudios();
        }

        /// <summary>
        /// Un async void se traga las excepciones: sin este try/catch, un fallo
        /// al cargar dejaba la pantalla de carga (la nave) para siempre y no
        /// quedaba rastro. Ahora se registra en LEVEL_ISSUE (stage EXCEPTION,
        /// con el paso y el error) y el niño vuelve al mapa.
        /// </summary>
        public async void Start()
        {
            try
            {
                await StartActivity();
            }
            catch (OperationCanceledException) when (this == null)
            {
                // Se salió de la escena mientras cargaba.
            }
            catch (Exception e)
            {
                await FailAndReturnToMap(e);
            }
        }

        private async UniTask StartActivity()
        {
            SceneOrientationHelper.LockToLandscape();

            LanguageID language = LevelPayload.Language;
            ActivityRequestParams @params = LevelPayload.Params;

            _taskCompleted = LevelPayload.TaskCompleted;

#if UNITY_EDITOR
            // Escena abierta directamente en el Editor: usa el plan del Inspector.
            if (@params.ChildId is null && _editorPlanId > 0 && !string.IsNullOrEmpty(_editorChildId))
            {
                @params = new ActivityRequestParams { PlanId = _editorPlanId, ChildId = _editorChildId };
                language = _editorLanguage;
                _taskCompleted = true; // no guarda resultados de prueba
                PerformanceLog.LogWarning(
                    $"[CombineSyllables] Editor: plan {_editorPlanId}, niño {_editorChildId}, {language}."
                );
            }
#endif

            // El feedback de esta escena es el de Segmentation (palabra entera):
            // no depende de la skill que traiga el mapa.
            _loadStep = "feedback";
            _feedbackController.Init(ActivitySkill.CombineSyllables);

            await LoadActivities(@params, language);
        }

        private async UniTask FailAndReturnToMap(Exception e)
        {
            if (_failed || this == null)
                return;

            _failed = true;

            // Debug.LogException también sale en logcat en una build de release.
            Debug.LogException(e);

            string detail = $"[CombineSyllables] {_loadStep}: {e.GetType().Name}: {e.Message}\n{e.StackTrace}";

            PerformanceLog.LogError(detail);

            try
            {
                AudioManager.Instance?.Silence();
            }
            catch (Exception)
            {
                // Sin audio no pasa nada: lo importante es volver al mapa.
            }

            await LevelSkipper.SkipAndReturnToMap(LevelIssueStage.Exception, detail);
        }

        #region Cartas

        private void BuildCards()
        {
            for (int i = 0; i < 2; i++)
            {
                _parts[i] = CloneCard($"Part {i + 1}");
                _options[i] = CloneCard($"Option {i + 1}");

                int index = i;
                _parts[i].Button.OnClick += () => HandlePartTapped(index);
                _options[i].Button.OnClick += () => HandleOptionTapped(index);
            }

            // La plantilla solo sirve para clonar.
            _papirusTransform.gameObject.SetActive(false);

            LayoutCards();
        }

        private Card CloneCard(string name)
        {
            Transform root = Instantiate(_papirusTransform, _papirusTransform.parent);
            root.name = name;

            SimplePhysicalButton button = root.GetComponentInChildren<SimplePhysicalButton>(true);
            SpriteRenderer frame = button.GetComponent<SpriteRenderer>();

            SpriteRenderer image = null;

            foreach (SpriteRenderer sr in button.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sr != frame)
                {
                    image = sr;
                    break;
                }
            }

            TMP_Text label = root.GetComponentInChildren<TMP_Text>(true);
            Transform labelTransform = root.Find("Label");

            if (labelTransform != null)
            {
                labelTransform.localScale = Vector3.zero;
            }

            return new Card
            {
                Root = root,
                Frame = frame,
                Image = image,
                Button = button,
                Label = label,
                LabelTransform = labelTransform,
            };
        }

#if UNITY_EDITOR
        // En Play, al cambiar la disposición en el Inspector se recolocan las
        // cartas al momento.
        public void OnValidate()
        {
            if (Application.isPlaying && _parts[0] != null)
            {
                LayoutCards();
            }
        }
#endif

        // Los valores son para 16:9. En pantallas más estrechas (iPad 4:3) la
        // cámara y la interfaz se alejan solas (ActivityCameraFit), como en
        // Segmentation.
        private void LayoutCards()
        {
            float half = _partsSpacing / 2f;
            PlaceCard(_parts[0], new Vector3(_partsCenter.x - half, _partsCenter.y, 0), _partsScale);
            PlaceCard(_parts[1], new Vector3(_partsCenter.x + half, _partsCenter.y, 0), _partsScale);

            half = _optionsSpacing / 2f;
            PlaceCard(_options[0], new Vector3(_optionsCenter.x - half, _optionsCenter.y, 0), _optionsScale);
            PlaceCard(_options[1], new Vector3(_optionsCenter.x + half, _optionsCenter.y, 0), _optionsScale);
        }

        /// <summary>
        /// En pantallas entre 3:2 y 16:9 sin zoom de ActivityCameraFit (Redmi
        /// Pad SE 8.7, 1340×800) la carta de arriba a la derecha tocaba el
        /// contador de oralnitas. Si se tocan, la fila de arriba se desplaza a
        /// la izquierda (sin chocar con la barra de progreso) y, si no basta,
        /// baja. En 16:9, en iPhone y en iPad no se tocan y nada cambia.
        /// </summary>
        private void AvoidCounterOverlap()
        {
            const float margin = 0.15f;

            Camera camera = Camera.main;

            if (camera == null || _counterTransform == null)
                return;

            // El CanvasScaler ya aplicó el ajuste de ActivityCameraFit (un frame).
            Canvas.ForceUpdateCanvases();

            Rect counter = WorldRect(_counterTransform, camera);
            Rect card = CardRect(_parts[1]);

            float overlapX = card.xMax + margin - counter.xMin;
            float overlapY = card.yMax + margin - counter.yMin;

            if (overlapX <= 0f || overlapY <= 0f)
                return;

            float shiftX = overlapX;

            if (_progressBarTransform != null)
            {
                Rect bar = WorldRect(_progressBarTransform, camera);
                float room = CardRect(_parts[0]).xMin - margin - bar.xMax;
                shiftX = Mathf.Clamp(shiftX, 0f, Mathf.Max(0f, room));
            }

            float shiftY = shiftX < overlapX ? overlapY : 0f;

            foreach (Card part in _parts)
            {
                part.Root.position += new Vector3(-shiftX, -shiftY, 0f);
            }
        }

        private static Rect CardRect(Card card)
        {
            Bounds local = card.Frame.sprite != null ? card.Frame.sprite.bounds : new Bounds();
            Vector3 min = card.Frame.transform.TransformPoint(local.min);
            Vector3 max = card.Frame.transform.TransformPoint(local.max);

            return Rect.MinMaxRect(
                Mathf.Min(min.x, max.x),
                Mathf.Min(min.y, max.y),
                Mathf.Max(min.x, max.x),
                Mathf.Max(min.y, max.y)
            );
        }

        /// <summary>Rectángulo de un elemento de la interfaz en unidades de mundo.</summary>
        private static Rect WorldRect(RectTransform rect, Camera camera)
        {
            Vector3[] corners = new Vector3[4];
            rect.GetWorldCorners(corners);

            Canvas canvas = rect.GetComponentInParent<Canvas>();

            if (canvas != null && canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                for (int i = 0; i < 4; i++)
                {
                    corners[i] = camera.ScreenToWorldPoint(corners[i]);
                }
            }

            // Con la barra girada las esquinas no van en orden: mínimo y máximo.
            Vector2 min = corners[0];
            Vector2 max = corners[0];

            for (int i = 1; i < 4; i++)
            {
                min = Vector2.Min(min, corners[i]);
                max = Vector2.Max(max, corners[i]);
            }

            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static void PlaceCard(Card card, Vector3 position, float scale)
        {
            card.Root.localPosition = position;
            card.BaseScale = Vector3.one * scale;
            card.Root.localScale = card.BaseScale;
        }

        private void FillCard(Card card, CombineSyllablesWord word)
        {
            card.Image.sprite = LoadSprite(word.Path);
            card.Frame.color = Color.white;

            if (card.Label != null)
            {
                card.Label.text = word.Word;
            }

            card.Root.gameObject.SetActive(true);
        }

        private void SetCardsInteractable(bool value)
        {
            foreach (Card card in _parts)
                card.Button.Interactable = value;

            foreach (Card card in _options)
                card.Button.Interactable = value;
        }

        private void ShowLabels(bool visible)
        {
            float target = visible ? 1f : 0f;

            foreach (Card card in _parts)
                ScaleLabel(card, target);

            foreach (Card card in _options)
                ScaleLabel(card, target);
        }

        private static void ScaleLabel(Card card, float target)
        {
            if (card.LabelTransform == null)
                return;

            Tween.Scale(
                target: card.LabelTransform,
                endValue: Vector3.one * target,
                duration: 0.4f,
                ease: Ease.OutCubic
            );
        }

        private static void Pulse(Card card)
        {
            Tween.PunchScale(
                target: card.Root,
                strength: Vector3.one * 0.08f,
                duration: 0.35f
            );
        }

        #endregion

        #region Carga

        private async UniTask LoadActivities(ActivityRequestParams @params, LanguageID language)
        {
            await UniTask.WaitForEndOfFrame(this);

            _loadStep = "fade";
            _fade.FirstLoad();

            // Antes de PositionUI, que saca el contador de la pantalla para
            // animarlo después.
            AvoidCounterOverlap();

            PositionUI();

            bool ready;

            try
            {
                ready = await PrepareActivities(@params, language)
                    .Timeout(TimeSpan.FromSeconds(LoadTimeoutSeconds));
            }
            catch (TimeoutException)
            {
                throw new TimeoutException(
                    $"La carga no terminó en {LoadTimeoutSeconds} s (paso: {_loadStep})."
                );
            }

            if (!ready || _failed || this == null)
                return;

            _loadStep = "start-round";

            _fade.StopAndZoom();
            AnimateUI().Forget();

            SetupRound();

            _loadStep = "playing";

            await PresentRound(_roundToken, withIntro: true);
        }

        /// <summary>
        /// Datos, audios y sesión. Devuelve false si ya se ha vuelto al mapa
        /// (respuesta con error o sin actividades jugables).
        /// </summary>
        private async UniTask<bool> PrepareActivities(ActivityRequestParams @params, LanguageID language)
        {
            _loadStep = "questions";

            ApiResult<CombineSyllablesData> result =
                await new BasketService().GetActivities<CombineSyllablesData>(@params);

            if (!result.Success)
            {
                PerformanceLog.LogError($"[CombineSyllables] Error loading activities: {result.Message}");

                await LevelSkipper.SkipAndReturnToMap(LevelIssueStage.LoadActivities, result.Message);
                return false;
            }

            _activities = result.Data?.Activities;

            if (!IsPlayable(_activities))
            {
                PerformanceLog.LogWarning("[CombineSyllables] No playable activities.");

                await LevelSkipper.SkipAndReturnToMap(
                    LevelIssueStage.NoActivities,
                    "no activities",
                    cancelIfNotSkipped: true
                );
                return false;
            }

            _currentIndex = 0;

            // 4 audios por actividad: parte 1, parte 2, opción 1, opción 2.
            _loadStep = "word-audios";
            await AudioManager.Instance.LoadWordAudios(BuildAudioWords(), language);

            _loadStep = "voices";

            string voicePrefix = language == LanguageID.Catalan ? "CA" : "SP";
            _lookClip = LoadVoice(voicePrefix, "I1");
            _questionClip = LoadVoice(voicePrefix, "I2");
            _positiveClip = LoadVoice(voicePrefix, "P");
            _negativeClip = LoadVoice(voicePrefix, "N");

            _loadStep = "session";

            // Siempre se inicializa: con completed = true (plan ya hecho o prueba
            // del Editor) el SessionManager no registra ni envía resultados.
            GeneralSessionDTO sessionInfo = new()
            {
                TherapyPlanId = @params.PlanId,
                ChildId = @params.ChildId,
                Console = "MO",
                ConductedById = @params.ConductedById,
            };

            _sessionManager.InitializeSession(
                sessionInfo: sessionInfo,
                sessionResults: new TherapySessionDTO[_activities.Length],
                completed: _taskCompleted
            );

            _progressBar.Initialize(_activities.Length, _taskCompleted);

            return true;
        }

        private static bool IsPlayable(CombineSyllablesActivity[] activities)
        {
            if (activities == null || activities.Length == 0)
                return false;

            foreach (CombineSyllablesActivity activity in activities)
            {
                if (activity?.Parts is not { Length: 2 } || activity.Options is not { Length: 2 })
                    return false;

                if (Array.IndexOf(activity.Parts, null) >= 0 || Array.IndexOf(activity.Options, null) >= 0)
                    return false;
            }

            return true;
        }

        private string[] BuildAudioWords()
        {
            string[] words = new string[_activities.Length * 4];

            for (int i = 0; i < _activities.Length; i++)
            {
                CombineSyllablesActivity activity = _activities[i];
                words[i * 4 + 0] = activity.Parts[0].Word;
                words[i * 4 + 1] = activity.Parts[1].Word;
                words[i * 4 + 2] = activity.Options[0].Word;
                words[i * 4 + 3] = activity.Options[1].Word;
            }

            return words;
        }

        private AudioClip PartClip(int part) => AudioManager.Instance.GetAudio(_currentIndex * 4 + part);

        private AudioClip OptionClip(int option) =>
            AudioManager.Instance.GetAudio(_currentIndex * 4 + 2 + option);

        #endregion

        #region Rondas

        private void SetupRound()
        {
            _roundToken++;

            // Las partes por order (el backend ya las manda ordenadas).
            Array.Sort(Current.Parts, (a, b) => a.Order.CompareTo(b.Order));

            FillCard(_parts[0], Current.Parts[0]);
            FillCard(_parts[1], Current.Parts[1]);
            FillCard(_options[0], Current.Options[0]);
            FillCard(_options[1], Current.Options[1]);

            ShowLabels(_clueVisible);
        }

        /// <summary>
        /// Presentación de la ronda: (I1 "Mira els dibuixos. Què són?", solo en
        /// la primera ronda y al repetir) → "pi" → "rata" → I2 "Si ajuntem les
        /// dues paraules, quina paraula formem? Toca-la.".
        /// Las cartas responden desde el principio: si el niño toca antes, se
        /// corta la presentación.
        /// </summary>
        private async UniTask PresentRound(int token, bool withIntro)
        {
            SetCardsInteractable(true);
            _interactable = true;
            _sessionManager.StartTime();

            if (withIntro && !await PlayVoiceStep(_lookClip, token))
                return;

            for (int part = 0; part < 2; part++)
            {
                if (token != _roundToken || this == null)
                    return;

                Pulse(_parts[part]);
                AudioManager.Instance.PlayUI(PartClip(part));
                await AudioManager.Instance.WaitUIToEnd();
                await UniTask.WaitForSeconds(AudioGapSeconds);
            }

            await PlayVoiceStep(_questionClip, token);
        }

        /// <summary>Dice una locución si existe; false si la ronda cambió.</summary>
        private async UniTask<bool> PlayVoiceStep(AudioClip clip, int token)
        {
            if (token != _roundToken || this == null)
                return false;

            if (clip == null)
                return true;

            AudioManager.Instance.PlayVoice(clip);
            await AudioManager.Instance.WaitVoiceToEnd();

            if (token != _roundToken || this == null)
                return false;

            await UniTask.WaitForSeconds(AudioGapSeconds);

            return token == _roundToken && this != null;
        }

        private static AudioClip LoadVoice(string prefix, string id) =>
            Resources.Load<AudioClip>($"Audio/CombineSyllables/{prefix}-MO-SY-CS-J-GE-T-{id}");

        private void HandlePartTapped(int part)
        {
            if (!_interactable)
                return;

            Pulse(_parts[part]);
            AudioManager.Instance.StopVoice();
            AudioManager.Instance.PlayUI(PartClip(part));
        }

        private void HandleOptionTapped(int option)
        {
            // Un doble toque no cuenta dos respuestas.
            if (!_interactable)
                return;

            _interactable = false;
            SetCardsInteractable(false);

            _roundToken++;

            AudioManager.Instance.StopVoice();
            AudioManager.Instance.StopUI();

            CombineSyllablesWord chosen = Current.Options[option];
            bool isCorrect = chosen.IsCorrect;

            RecordAnswer(option, isCorrect);

            _progressBar.SetProgress(_currentIndex + 1, isCorrect);
            _counter.AddScore(isCorrect);

            ShowRoundResult(option, isCorrect).Forget();
        }

        private async UniTaskVoid ShowRoundResult(int option, bool isCorrect)
        {
            Card chosen = _options[option];
            chosen.Frame.color = isCorrect ? _correctTint : _wrongTint;
            Pulse(chosen);

            int correctIndex = Current.Options[0].IsCorrect ? 0 : 1;

            if (!isCorrect)
            {
                _options[correctIndex].Frame.color = _correctTint;
            }

            // El panel muestra la palabra que eligió el niño (imagen y texto
            // entero, sin separar en sílabas: "mamà").
            SetFeedbackContent(Current.Options[option]);

            await UniTask.WaitForSeconds(0.6f);

            // El panel de feedback (positivo o neutral) sale ya, y mientras se
            // ve suena P "Molt bé! Sí, formem la paraula…" o N "Fixa't bé!
            // Ajuntant-les formem la paraula…" seguido de la palabra (pirata).
            // Continuar corta el audio.
            PlayFeedbackVoice(isCorrect, correctIndex, ++_roundToken).Forget();

            await _feedbackController.ShowSegmentation(
                isCorrect ? FeedbackType.Positive : FeedbackType.Neutral
            );

            // Continuar: no sigue sonando nada del feedback.
            _roundToken++;
            AudioManager.Instance.StopVoice();
            AudioManager.Instance.StopUI();

            if (_currentIndex < _activities.Length - 1)
            {
                _currentIndex++;
                SetupRound();
                PresentRound(_roundToken, withIntro: false).Forget();
            }
            else
            {
                PerformanceLog.Log("[CombineSyllables] All activities completed.");

                HideUI();

                EndActivity().Forget();
            }
        }

        // ViewContentDTO es un ref struct: no puede ir dentro de un método async.
        private void SetFeedbackContent(CombineSyllablesWord selected)
        {
            ViewContentDTO feedbackContent = new(
                new[] { LoadSprite(selected.Path) },
                new[] { selected.Word },
                Array.Empty<string>()
            );

            _feedbackController.SetItemsContent(in feedbackContent, length: 1);
        }

        private async UniTaskVoid PlayFeedbackVoice(bool isCorrect, int correctIndex, int token)
        {
            // Que el panel termine de aparecer.
            await UniTask.WaitForSeconds(0.3f);

            AudioClip voice = isCorrect ? _positiveClip : _negativeClip;

            if (voice != null)
            {
                if (token != _roundToken || this == null)
                    return;

                AudioManager.Instance.PlayVoice(voice);
                await AudioManager.Instance.WaitVoiceToEnd();
            }

            if (token != _roundToken || this == null)
                return;

            AudioManager.Instance.PlayUI(OptionClip(correctIndex));
        }

        private void RecordAnswer(int selectedOption, bool isCorrect)
        {
            CombineSyllablesActivity activity = Current;

            PresentedWordDTO[] presentedWords = new PresentedWordDTO[4];

            for (int i = 0; i < 2; i++)
            {
                presentedWords[i] = new PresentedWordDTO
                {
                    WordSegmentId = activity.Parts[i].Id,
                    WordRole = WordRole.Main,
                    DisplayOrder = i + 1,
                };
            }

            for (int i = 0; i < 2; i++)
            {
                CombineSyllablesWord option = activity.Options[i];

                presentedWords[2 + i] = new PresentedWordDTO
                {
                    WordSegmentId = option.Id,
                    WordRole = option.IsCorrect ? WordRole.CorrectOption : WordRole.Distractor,
                    DisplayOrder = 3 + i,
                    IsSelected = i == selectedOption,
                };
            }

            TaskInfo taskInfo = new()
            {
                IsCorrect = isCorrect,
                TaskIndex = _currentIndex,
                PresentedWords = presentedWords,
                SelectedButton = null,
            };

            _sessionManager.RecordActivityResult(in taskInfo);
        }

        private async UniTaskVoid EndActivity()
        {
            await LevelCelebration.Show(_counter.Score);

            _fade.Load();

            bool saved = await _sessionManager.EndSession();

            if (saved)
                LevelDataStore.Instance?.LevelCompleted();

            if (saved && LevelPayload.IsFinalLevel)
            {
                MapPathPayload.NextAction = NextAction.CalculateLR;
            }
            else
            {
                await UniTask.WaitForSeconds(1f);
            }

            await LoadScene("MapPathScene");
        }

        #endregion

        #region UI común (menú, contador, barra)

        private void HandleMenuOptionSelected(GameMenuEvent menuEvent)
        {
            switch (menuEvent)
            {
                case GameMenuEvent.Exit:
                    _roundToken++;
                    AudioManager.Instance.Silence();
                    LoadScene("MapPathScene").Forget();
                    break;

                case GameMenuEvent.Clue:
                    _clueVisible = !_clueVisible;
                    ShowLabels(_clueVisible);
                    break;

                case GameMenuEvent.Replay:
                    if (_interactable)
                    {
                        AudioManager.Instance.StopVoice();
                        AudioManager.Instance.StopUI();
                        _roundToken++;
                        PresentRound(_roundToken, withIntro: true).Forget();
                    }
                    break;
            }
        }

        private void PositionUI()
        {
            _defaultMenuX = _menuTransform.anchoredPosition.x;
            _defaultCounterX = _counterTransform.anchoredPosition.x;

            _counterTransform.anchoredPosition = new Vector2(400, _counterTransform.anchoredPosition.y);

            if (_progressBarTransform.rotation.z == 0)
            {
                _defaultProgressBarValue = _progressBarTransform.anchoredPosition.y;
                _progressBarTransform.anchoredPosition = new Vector2(
                    _progressBarTransform.anchoredPosition.x,
                    700
                );
            }
            else
            {
                _defaultProgressBarValue = _progressBarTransform.anchoredPosition.x;
                _progressBarTransform.anchoredPosition = new Vector2(
                    -100,
                    _progressBarTransform.anchoredPosition.y
                );
            }
        }

        private async UniTaskVoid AnimateUI()
        {
            await UniTask.WaitForSeconds(1f);

            _ = Tween.UIAnchoredPositionX(_menuTransform, _defaultMenuX, 0.5f, Ease.OutCubic);
            _ = Tween.UIAnchoredPositionX(_counterTransform, _defaultCounterX, 0.5f, Ease.OutCubic);

            if (_progressBarTransform.rotation.z == 0)
            {
                _ = Tween.UIAnchoredPositionY(
                    _progressBarTransform,
                    _defaultProgressBarValue,
                    0.5f,
                    Ease.OutCubic
                );
            }
            else
            {
                _ = Tween.UIAnchoredPositionX(
                    _progressBarTransform,
                    _defaultProgressBarValue,
                    0.5f,
                    Ease.OutCubic
                );
            }
        }

        private void HideUI()
        {
            _ = Tween.UIAnchoredPositionX(_menuTransform, -200, 0.5f, Ease.OutCubic);
            _ = Tween.UIAnchoredPositionX(_counterTransform, 400, 0.5f, Ease.OutCubic);

            if (_progressBarTransform.rotation.z == 0)
            {
                _ = Tween.UIAnchoredPositionY(_progressBarTransform, 700, 0.5f, Ease.OutCubic);
            }
            else
            {
                _ = Tween.UIAnchoredPositionX(_progressBarTransform, -100, 0.5f, Ease.OutCubic);
            }
        }

        private async UniTask LoadScene(string sceneName)
        {
            AsyncOperation loadOperation = SceneManager.LoadSceneAsync(sceneName);
            loadOperation.allowSceneActivation = false;

            await UniTask.WaitUntil(() => loadOperation.progress >= 0.9f);

            _ = _fade.Stop(
                target: loadOperation,
                onComplete: target => target.allowSceneActivation = true
            );
        }

        private static Sprite LoadSprite(string path)
        {
            if (string.IsNullOrEmpty(path))
                return null;

            string file = System.IO.Path.GetFileNameWithoutExtension(path);

            return Resources.Load<Sprite>($"Images/ImgButtons/{file}");
        }

        #endregion
    }
}
