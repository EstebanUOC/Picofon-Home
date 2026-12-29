using Cysharp.Threading.Tasks;
using Picofon.Components;
using Picofon.Core.MapPath;
using Picofon.Utils;
using UnityEngine;
using UnityEngine.UI;

namespace Picofon.Core
{
    public class MapMenu : MonoBehaviour
    {
        [SerializeField]
        private SimpleButton _toggleButton;

        [SerializeField]
        private GameObject _panel;

        [SerializeField]
        private MapUIManager _uiManager;

        [SerializeField]
        private Counter _counter;

        [SerializeField]
        private VideoManager _videoManager;

        [Space]
        [SerializeField]
        private SimpleButton _oralnitasButton;

        [SerializeField]
        private SimpleButton _playButton;

        [SerializeField]
        private SimpleButton _exitButton;

        private bool _isPanelActive = false;

        public void Start()
        {
            _toggleButton.OnClick += HandleButtonClick;

            _exitButton.OnClick += () =>
            {
                _uiManager.HandleExitButtonClicked();
            };

            _oralnitasButton.OnClick += () =>
            {
                _counter.Show().Forget();
            };

            _playButton.OnClick += () =>
            {
                HandlePlayButtonClick().Forget();
            };

            BuildButtons();

            // Vuelve a elegir quién juega.
            Navigation.BackButton.Create(
                transform,
                new Vector2(148f, 0f),
                confirm: false,
                onBack: _uiManager.HandleExitButtonClicked
            );
        }

        private Image _musicIcon;
        private Sprite _musicOn;
        private Sprite _musicOff;

        /// <summary>
        /// Coloca los botones del menú: Play (solo en catalán, el vídeo no existe
        /// en castellano), Oralnitas, Música (punto 52, creado en código a partir
        /// del de Oralnitas) y Salir.
        /// </summary>
        private void BuildButtons()
        {
            bool showVideo = GamePrefs.PreferredLanguage == "CA";
            _playButton.gameObject.SetActive(showVideo);

            RectTransform play = (RectTransform)_playButton.transform;
            RectTransform oralnitas = (RectTransform)_oralnitasButton.transform;
            RectTransform exit = (RectTransform)_exitButton.transform;
            RectTransform content = (RectTransform)play.parent;

            float step = play.localPosition.y - oralnitas.localPosition.y;
            float margin = content.rect.yMax - play.localPosition.y;

            GameObject musicGo = Instantiate(_oralnitasButton.gameObject, content);
            musicGo.name = "Music";
            SimpleButton music = musicGo.GetComponent<SimpleButton>();
            music.OnClick += ToggleMusic;

            Transform icon = musicGo.transform.Find("Image");
            _musicIcon = icon != null ? icon.GetComponent<Image>() : null;
            _musicOn = LoadSprite("UI/music_on");
            _musicOff = LoadSprite("UI/music_off");
            RefreshMusicIcon();

            var buttons = new System.Collections.Generic.List<RectTransform>();
            if (showVideo)
                buttons.Add(play);
            buttons.Add(oralnitas);
            buttons.Add((RectTransform)musicGo.transform);
            buttons.Add(exit);

            // El panel estaba pensado para 3 botones: se alarga si hay 4.
            float extra = (buttons.Count - 3) * step;
            if (extra > 0f)
            {
                RectTransform panel = (RectTransform)_panel.transform;
                panel.sizeDelta += new Vector2(0f, extra);
                panel.anchoredPosition -= new Vector2(0f, extra * (1f - panel.pivot.y));

                // Si el contenido no se estira con el panel, se alarga aparte.
                if (!Mathf.Approximately(content.anchorMin.y, content.anchorMax.y))
                {
                    // Estirado: ya sigue al panel.
                }
                else
                {
                    content.sizeDelta += new Vector2(0f, extra);
                    content.anchoredPosition -= new Vector2(0f, extra * (1f - content.pivot.y));
                }
            }

            for (int i = 0; i < buttons.Count; i++)
            {
                Vector3 position = buttons[i].localPosition;
                position.y = content.rect.yMax - margin - i * step;
                buttons[i].localPosition = position;
            }
        }

        private void ToggleMusic()
        {
            GameAudio.MusicMuted = !GameAudio.MusicMuted;
            RefreshMusicIcon();
        }

        private void RefreshMusicIcon()
        {
            if (_musicIcon == null)
                return;

            Sprite sprite = GameAudio.MusicMuted ? _musicOff : _musicOn;

            if (sprite != null)
            {
                _musicIcon.sprite = sprite;
                _musicIcon.preserveAspect = true;
            }
        }

        private static Sprite LoadSprite(string path)
        {
            Texture2D texture = Resources.Load<Texture2D>(path);

            return texture == null
                ? null
                : Sprite.Create(
                    texture,
                    new Rect(0, 0, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f)
                );
        }

        private void HandleButtonClick()
        {
            _isPanelActive = !_isPanelActive;
            _panel.SetActive(_isPanelActive);
        }

        private async UniTaskVoid HandlePlayButtonClick()
        {
            _videoManager.PlayVideo();

            await UniTask.WaitForSeconds(0.5f);

            await UniTask.WaitWhile(() => _videoManager.IsVideoPlaying());

            _videoManager.StopVideo();
        }
    }
}
