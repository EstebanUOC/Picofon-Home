using Picofon.Core.Auth;
using Picofon.Core.MapPath;
using Picofon.Core.Network;
using Picofon.Utils;

namespace Picofon.Activities
{
    using System;
    using Cysharp.Threading.Tasks;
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

            // Deja ver al último amigo antes de salir.
            await UniTask.WaitForSeconds(EndDelaySeconds);

            if (_music != null)
            {
                _music.Stop();
            }

            if (_planId != 0)
            {
                LudicSceneService service = new(0);

                ApiResult<LudicSceneResultData> result = await service.PostResult(
                    _planId,
                    new LudicSceneResultRequest
                    {
                        ShotsUsed = _shotsUsed,
                        FriendsFreed = _cloudManager.FriendsFreed,
                        DurationSeconds = Time.time - _startTime,
                    }
                );

                if (!result.Success)
                {
                    // El plan sigue ACTIVE: el niño podrá volver a jugarla.
                    PerformanceLog.LogError($"[Ludic] No se pudo guardar el resultado: {result.Message}");
                }

                LevelDataStore.Instance?.LevelCompleted();

                MapPathPayload.NextAction = LevelPayload.IsFinalLevel
                    ? NextAction.CalculateLR
                    : NextAction.Reload;
            }

            SceneManager.LoadScene("MapPathScene");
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
            text.outlineColor = new Color32(40, 30, 90, 255);

            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(700, 90);

            return text;
        }
    }
}
