using Picofon.Activities.Feedback;
using Picofon.Core.Auth;
using Picofon.Core.MapPath;
using Picofon.Core.Network;
using Picofon.Utils;

namespace Picofon.Activities
{
    using System;
    using Cysharp.Threading.Tasks;
    using PrimeTween;
    using TMPro;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.UI;

    /// <summary>
    /// Escena lúdica ludic_mission_dust (Misión Polvo del Silencio).
    /// Cada oralnita ganada desde la escena anterior es un disparo; cada nube
    /// necesita 3 impactos y al romperse libera a un amigo de Lluni. Termina al
    /// acabarse los disparos o las nubes, guarda el resultado y vuelve al mapa.
    /// </summary>
    public class LudicController : MonoBehaviour
    {
        // Sin backend (editor): disparos de prueba.
        private const int EditorShots = 12;
        private const float EndDelaySeconds = 2f;

        [SerializeField]
        private CloudManager _cloudManager;

        [SerializeField]
        private Cannon _cannon;

        private int _planId;
        private int _shots;
        private int _shotsUsed;
        private int _friendsTotalBefore;
        private bool _ready;
        private bool _ending;
        private float _startTime;

        private Canvas _hudCanvas;
        private AudioClip _winClip;
        private TMP_Text _shotsText;
        private TMP_Text _friendsText;

        private AudioSource _music;
        private AudioSource _sfx;
        private AudioClip _shotClip;
        private AudioClip _hitClip;
        private AudioClip _poofClip;

        public void Start()
        {
            _cloudManager.OnCloudTouched += CloudTouched;
            _cannon.OnImpact += HandleImpact;
            _cloudManager.OnFriendFreed += RefreshHud;
            _cloudManager.OnFriendFreed += PlayPoof;

            BuildHud();
            SetUpAudio();
            LoadAsync().Forget();
        }

        public void OnDestroy()
        {
            _cloudManager.OnCloudTouched -= CloudTouched;
            _cannon.OnImpact -= HandleImpact;
            _cloudManager.OnFriendFreed -= RefreshHud;
            _cloudManager.OnFriendFreed -= PlayPoof;
        }

        /// <summary>Música de fondo en bucle y efectos (Resources/Audio/Ludic).</summary>
        private void SetUpAudio()
        {
            _shotClip = Resources.Load<AudioClip>("Audio/Ludic/ludic_shot");
            _hitClip = Resources.Load<AudioClip>("Audio/Ludic/ludic_hit");
            _poofClip = Resources.Load<AudioClip>("Audio/Ludic/ludic_poof");
            _winClip = Resources.Load<AudioClip>("Audio/Ludic/ludic_win");

            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;

            AudioClip music = Resources.Load<AudioClip>("Audio/Ludic/ludic_music");

            if (music != null)
            {
                _music = gameObject.AddComponent<AudioSource>();
                _music.clip = music;
                _music.loop = true;
                _music.volume = 0.25f;
                _music.Play();
            }

            PlayIntroAsync().Forget();
        }

        /// <summary>
        /// Punto 46: instrucción hablada al empezar (Resources/Audio/Ludic/ludic_intro_es|ca).
        /// La música baja mientras suena. Si falta el audio del idioma, no suena nada.
        /// </summary>
        private async UniTaskVoid PlayIntroAsync()
        {
            AudioClip intro = Resources.Load<AudioClip>(
                UiLanguage.Text("Audio/Ludic/ludic_intro_es", "Audio/Ludic/ludic_intro_ca")
            );

            if (intro == null)
            {
                return;
            }

            AudioSource voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.clip = intro;

            await UniTask.WaitForSeconds(0.6f);

            if (this == null || _ending)
            {
                return;
            }

            float musicVolume = _music != null ? _music.volume : 0f;

            if (_music != null)
            {
                _music.volume = musicVolume * 0.3f;
            }

            voice.Play();
            await UniTask.WaitUntil(() => this == null || !voice.isPlaying);

            if (this != null && _music != null && !_ending)
            {
                _music.volume = musicVolume;
            }
        }

        private void PlaySfx(AudioClip clip, float volume)
        {
            if (clip != null && _sfx != null)
            {
                _sfx.PlayOneShot(clip, volume);
            }
        }

        private void PlayPoof()
        {
            PlaySfx(_poofClip, 0.9f);
        }

        private async UniTaskVoid LoadAsync()
        {
            _planId = LevelPayload.Params.PlanId;

            if (_planId == 0)
            {
                PerformanceLog.LogWarning("[Ludic] Sin plan: disparos de prueba (editor).");
                _shots = EditorShots;
            }
            else
            {
                LudicSceneService service = new(0);
                ApiResult<LudicSceneStartData> result = await service.GetStart(_planId);

                if (result.Success)
                {
                    _shots = result.Data.Shots;
                    _friendsTotalBefore = result.Data.FriendsTotal;
                }
                else
                {
                    // Sin conexión no se deja al niño sin jugar.
                    PerformanceLog.LogError($"[Ludic] No se pudieron cargar los disparos: {result.Message}");
                    _shots = 3;
                }
            }

            _startTime = Time.time;
            _ready = true;
            RefreshHud();
        }

        public void CloudTouched(Transform cloud)
        {
            // Con el aviso de salir abierto no se dispara.
            if (Picofon.Core.Navigation.BackButton.CloseOverlay != null)
            {
                return;
            }

            if (!_ready || _ending || _shots - _shotsUsed <= 0 || !_cannon.CanShoot())
            {
                return;
            }

            _shotsUsed++;
            RefreshHud();
            PlaySfx(_shotClip, 0.7f);
            _cannon.Shoot(cloud);
        }

        private void HandleImpact()
        {
            PlaySfx(_hitClip, 0.6f);

            if (_shots - _shotsUsed <= 0 || _cloudManager.RemainingClouds <= 0)
            {
                EndAsync().Forget();
            }
        }

        private async UniTaskVoid EndAsync()
        {
            if (_ending)
            {
                return;
            }

            _ending = true;
            Picofon.Core.Navigation.BackButton.Blocked = true;
            Picofon.Core.Navigation.BackButton.CloseOverlay?.Invoke();

            // Deja ver al último amigo antes del cierre.
            await UniTask.WaitForSeconds(EndDelaySeconds);

            if (_music != null)
            {
                _music.Stop();
            }

            // El resultado se guarda mientras se ve el cierre.
            UniTask save = SaveResultAsync();

            // Punto 46: cierre visual sin texto (los niños aún no leen):
            // amigos liberados con su número, confeti y un "tirin".
            await ShowEndPanelAsync(_cloudManager.FriendsFreed);

            await save;

            SceneManager.LoadScene("MapPathScene");
        }

        private async UniTask SaveResultAsync()
        {
            // Al repetir un nivel superado no se guarda otra vez.
            if (_planId == 0 || LevelPayload.TaskCompleted)
            {
                return;
            }

            LudicSceneService service = new(0);

            LudicSceneResultRequest request = new()
            {
                ShotsUsed = _shotsUsed,
                FriendsFreed = _cloudManager.FriendsFreed,
                DurationSeconds = Time.time - _startTime,
            };

            bool saved = await ResultSaver.Save(async () =>
            {
                ApiResult<LudicSceneResultData> result = await service.PostResult(_planId, request);
                return new ApiResult(result.Success, result.Message, result.Error);
            });

            if (!saved)
            {
                // El plan sigue ACTIVE: el niño podrá volver a jugarla.
                return;
            }

            LevelDataStore.Instance?.LevelCompleted();

            MapPathPayload.NextAction = LevelPayload.IsFinalLevel
                ? NextAction.CalculateLR
                : NextAction.Reload;
        }

        private const float EndPanelAutoCloseSeconds = 8f;

        private async UniTask ShowEndPanelAsync(int friendsFreed)
        {
            if (_hudCanvas == null)
            {
                return;
            }

            Transform root = _hudCanvas.transform;

            Picofon.Activities.Feedback.LevelCelebration.AddBackdrop(root);
            Picofon.Activities.Feedback.LevelCelebration.AddSpeech(root, new Vector2(0, 425), new Vector2(980, 200));

            // Tarjeta central.
            Image card = NewRounded("End Card", root, new Color32(47, 127, 134, 255));
            card.rectTransform.sizeDelta = new Vector2(1100, 640);
            card.rectTransform.anchoredPosition = new Vector2(0, -80);
            Image border = NewRounded("Border", card.transform, Color.white);
            border.rectTransform.sizeDelta = new Vector2(1060, 600);
            Image inner = NewRounded("Inner", card.transform, new Color32(78, 168, 175, 255));
            inner.rectTransform.sizeDelta = new Vector2(1040, 580);
            card.transform.localScale = Vector3.zero;
            Tween.Scale(card.transform, Vector3.one, 0.5f, Ease.OutBack);

            // Amigos liberados (hasta 5 dibujados) saltando.
            Sprite[] friends =
            {
                Resources.Load<Sprite>("Images/Ludic/Friends/friend_1"),
                Resources.Load<Sprite>("Images/Ludic/Friends/friend_2"),
                Resources.Load<Sprite>("Images/Ludic/Friends/friend_3"),
            };

            int drawn = Mathf.Clamp(friendsFreed, 1, 5);
            float spacing = 190f;

            for (int i = 0; i < drawn; i++)
            {
                Sprite sprite = friendsFreed == 0
                    ? Resources.Load<Sprite>("Images/CrossRiver/Lluni")
                    : friends[i % friends.Length];

                Image friend = NewImage("Friend", card.transform, sprite, Color.white);
                friend.preserveAspect = true;
                friend.rectTransform.sizeDelta = new Vector2(170, 200);
                friend.rectTransform.anchoredPosition = new Vector2((i - (drawn - 1) / 2f) * spacing, 90);

                Tween.LocalPositionY(
                    friend.transform,
                    endValue: 130,
                    duration: 0.45f,
                    ease: Ease.OutQuad,
                    cycles: -1,
                    cycleMode: CycleMode.Yoyo,
                    startDelay: 0.5f + i * 0.12f
                );
            }

            // Lluni pequeño + número grande de amigos liberados.
            Sprite lluni = Resources.Load<Sprite>("Images/CrossRiver/Lluni");
            Image lluniIcon = NewImage("Lluni", card.transform, lluni, Color.white);
            lluniIcon.preserveAspect = true;
            lluniIcon.rectTransform.sizeDelta = new Vector2(130, 150);
            lluniIcon.rectTransform.anchoredPosition = new Vector2(-90, -170);

            TMP_Text count = CreateText(card.transform, Vector2.zero, 150, TextAlignmentOptions.Center);
            RectTransform countRect = count.rectTransform;
            countRect.anchorMin = countRect.anchorMax = countRect.pivot = new Vector2(0.5f, 0.5f);
            countRect.anchoredPosition = new Vector2(70, -170);
            countRect.sizeDelta = new Vector2(260, 180);
            count.SetText(friendsFreed.ToString());

            // Botón grande de continuar (tick verde, sin texto).
            Image button = NewRounded("Continue", root, Color.white);
            button.rectTransform.sizeDelta = new Vector2(190, 190);
            button.rectTransform.anchoredPosition = new Vector2(700, -380);
            Image buttonFill = NewRounded("Fill", button.transform, new Color32(76, 186, 80, 255));
            buttonFill.rectTransform.sizeDelta = new Vector2(166, 166);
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
            button.raycastTarget = true;

            if (UnityEngine.EventSystems.EventSystem.current == null)
            {
                new GameObject(
                    "EventSystem",
                    typeof(UnityEngine.EventSystems.EventSystem),
                    typeof(UnityEngine.EventSystems.StandaloneInputModule)
                );
            }

            Button uiButton = button.gameObject.AddComponent<Button>();
            uiButton.onClick.AddListener(() => pressed = true);

            PlaySfx(_winClip, 1f);
            SpawnConfetti(root);

            float until = Time.time + EndPanelAutoCloseSeconds;
            await UniTask.WaitUntil(() => pressed || Time.time >= until);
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
                piece.rectTransform.sizeDelta = new Vector2(UnityEngine.Random.Range(14, 26), UnityEngine.Random.Range(24, 40));
                float x = UnityEngine.Random.Range(-980f, 980f);
                piece.rectTransform.anchoredPosition = new Vector2(x, 620 + UnityEngine.Random.Range(0f, 300f));
                piece.rectTransform.localRotation = Quaternion.Euler(0, 0, UnityEngine.Random.Range(0f, 360f));

                float duration = UnityEngine.Random.Range(2.2f, 3.6f);
                float delay = UnityEngine.Random.Range(0f, 0.8f);

                Tween.UIAnchoredPosition(
                    piece.rectTransform,
                    new Vector2(x + UnityEngine.Random.Range(-160f, 160f), -650),
                    duration,
                    Ease.InQuad,
                    startDelay: delay
                );
                Tween.LocalRotation(
                    piece.transform,
                    new Vector3(0, 0, UnityEngine.Random.Range(360f, 900f)),
                    duration,
                    startDelay: delay
                );
            }
        }

        // Tarjetas y botones con las esquinas redondeadas de la interfaz.
        private static Image NewRounded(string name, Transform parent, Color color)
        {
            Image image = NewImage(name, parent, Resources.Load<Sprite>("Images/Auth/Shadow"), color);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1.6f;
            return image;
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

        private void RefreshHud()
        {
            if (_shotsText != null)
            {
                _shotsText.SetText(Math.Max(0, _shots - _shotsUsed).ToString());
            }

            if (_friendsText != null)
            {
                int friends = _friendsTotalBefore + _cloudManager.FriendsFreed;
                _friendsText.SetText(friends.ToString());
            }
        }

        /// <summary>Contador de disparos (oralnitas) y de amigos liberados.</summary>
        private void BuildHud()
        {
            GameObject canvasObject = new("Ludic HUD", typeof(Canvas), typeof(CanvasScaler));
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            _hudCanvas = canvas;
            canvasObject.AddComponent<GraphicRaycaster>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;

            Sprite oralnita = Resources.Load<Sprite>("Images/BasketSprites/Oralnita");

            _shotsText = CreateText(canvasObject.transform, new Vector2(170, -70), 64, TextAlignmentOptions.Left);

            if (oralnita != null)
            {
                GameObject icon = new("Oralnita", typeof(Image));
                icon.transform.SetParent(canvasObject.transform, false);
                Image image = icon.GetComponent<Image>();
                image.sprite = oralnita;
                image.preserveAspect = true;
                RectTransform rect = icon.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
                rect.anchoredPosition = new Vector2(60, -30);
                rect.sizeDelta = new Vector2(90, 90);
            }

            // Contador de amigos liberados: Lluni pequeño + número.
            Sprite lluni = Resources.Load<Sprite>("Images/CrossRiver/Lluni");

            if (lluni != null)
            {
                GameObject icon = new("Lluni", typeof(Image));
                icon.transform.SetParent(canvasObject.transform, false);
                Image image = icon.GetComponent<Image>();
                image.sprite = lluni;
                image.preserveAspect = true;
                RectTransform rect = icon.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
                rect.anchoredPosition = new Vector2(60, -135);
                rect.sizeDelta = new Vector2(90, 110);
            }

            Picofon.Core.Navigation.BackButton.Create(
                canvasObject.transform,
                new Vector2(50f, -280f),
                confirm: true,
                onBack: () => SceneManager.LoadScene("MapPathScene")
            );

            _friendsText = CreateText(canvasObject.transform, new Vector2(170, -150), 64, TextAlignmentOptions.Left);
        }

        private static TMP_Text CreateText(Transform parent, Vector2 position, float size, TextAlignmentOptions alignment)
        {
            GameObject go = new("Text", typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);

            TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
            text.fontSize = size;
            text.alignment = alignment;
            text.color = Color.white;
            text.fontStyle = FontStyles.Bold;
            text.outlineWidth = 0.2f;
            text.outlineColor = new Color32(36, 24, 54, 255);

            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(700, 90);

            return text;
        }
    }
}
