using PrimeTween;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Picofon.Core.MapPath
{
    public class VideoManager : MonoBehaviour
    {
        [SerializeField]
        private RawImage _videoImage;

        [SerializeField]
        private VideoPlayer _videoPlayer;

        [SerializeField]
        private Image _videoFrame;

        [SerializeField]
        private Image _fade;

        // Controles creados en código: botón de cerrar (X) en la esquina y
        // pausa/continuar al tocar el vídeo, con un icono de pausa visible.
        private GameObject _closeButton;
        private GameObject _pauseIcon;
        private bool _paused;

        public void PlayVideo()
        {
            if (gameObject.activeInHierarchy == false)
            {
                gameObject.SetActive(true);
            }

            _videoImage.gameObject.SetActive(true);

            _videoFrame.gameObject.SetActive(true);

            _videoImage.transform.localScale = Vector3.one * 0.3f;
            _videoFrame.transform.localScale = Vector3.one * 0.3f;

            Tween.Scale(_videoImage.transform, Vector3.one, 0.5f, ease: Ease.OutBack);
            Tween.Scale(_videoFrame.transform, Vector3.one, 0.5f, ease: Ease.OutBack);

            _fade.gameObject.SetActive(true);

            _fade.color = new Color(0, 0, 0, 0);

            Tween.Alpha(_fade, 0.7f, 0.5f);

            CreateControls();
            _paused = false;
            _pauseIcon.SetActive(false);
            _closeButton.SetActive(true);

            _videoPlayer.gameObject.SetActive(true);
            _videoPlayer.Play();
        }

        public void StopVideo()
        {
            _paused = false;
            _videoPlayer.Stop();

            if (_closeButton != null)
            {
                _closeButton.SetActive(false);
                _pauseIcon.SetActive(false);
            }

            Tween
                .Alpha(_fade, 0f, 0.5f)
                .OnComplete(() =>
                {
                    _fade.gameObject.SetActive(false);
                });

            Tween
                .Scale(_videoImage.transform, Vector3.one * 0.3f, 0.5f, ease: Ease.InBack)
                .OnComplete(() =>
                {
                    _videoImage.gameObject.SetActive(false);
                });

            Tween
                .Scale(_videoFrame.transform, Vector3.one * 0.3f, 0.5f, ease: Ease.InBack)
                .OnComplete(() =>
                {
                    _videoFrame.gameObject.SetActive(false);
                });
        }

        public bool IsVideoPlaying()
        {
            return _videoPlayer.isPlaying || _paused;
        }

        /// <summary>Cierra el vídeo aunque no haya terminado.</summary>
        public void CloseVideo()
        {
            _paused = false;
            _videoPlayer.Stop();
        }

        private void TogglePause()
        {
            if (_paused)
            {
                _paused = false;
                _videoPlayer.Play();
            }
            else if (_videoPlayer.isPlaying)
            {
                _paused = true;
                _videoPlayer.Pause();
            }

            _pauseIcon.SetActive(_paused);
        }

        private void CreateControls()
        {
            if (_closeButton != null)
                return;

            RectTransform frame = (RectTransform)_videoFrame.transform;

            // El marco queda por encima del vídeo: que no se coma los toques.
            _videoFrame.raycastTarget = false;

            // Tocar el vídeo pausa o continúa.
            _videoImage.raycastTarget = true;
            Button videoTap = _videoImage.gameObject.GetComponent<Button>();
            if (videoTap == null)
                videoTap = _videoImage.gameObject.AddComponent<Button>();
            videoTap.transition = Selectable.Transition.None;
            videoTap.onClick.AddListener(TogglePause);

            // Tocar fuera del vídeo (el fondo oscuro) lo cierra.
            _fade.raycastTarget = true;
            Button fadeTap = _fade.gameObject.GetComponent<Button>();
            if (fadeTap == null)
                fadeTap = _fade.gameObject.AddComponent<Button>();
            fadeTap.transition = Selectable.Transition.None;
            fadeTap.onClick.AddListener(CloseVideo);

            // Botón X en la esquina superior derecha del marco.
            float size = Mathf.Clamp(frame.rect.height * 0.32f, 120f, 400f);
            _closeButton = NewBox("Cerrar video", frame, new Color32(58, 143, 150, 255), size);
            RectTransform close = (RectTransform)_closeButton.transform;
            close.anchorMin = close.anchorMax = new Vector2(1f, 1f);
            close.pivot = new Vector2(0.5f, 0.5f);
            close.anchoredPosition = new Vector2(-size * 0.25f, -size * 0.25f);
            Image border = NewBox("Borde", close, Color.white, size * 0.86f).GetComponent<Image>();
            border.raycastTarget = false;
            Image inner = NewBox("Fondo", close, new Color32(58, 143, 150, 255), size * 0.74f).GetComponent<Image>();
            inner.raycastTarget = false;
            foreach (float angle in new[] { 45f, -45f })
            {
                RectTransform bar = (RectTransform)NewBox("X", close, Color.white, 0f).transform;
                bar.sizeDelta = new Vector2(size * 0.62f, size * 0.14f);
                bar.localRotation = Quaternion.Euler(0, 0, angle);
                bar.GetComponent<Image>().raycastTarget = false;
            }
            Button closeTap = _closeButton.AddComponent<Button>();
            closeTap.onClick.AddListener(CloseVideo);

            // Icono de pausa (dos barras) en el centro mientras está en pausa.
            float pause = size * 0.6f;
            _pauseIcon = NewBox("Pausa", (RectTransform)_videoImage.transform, new Color(0, 0, 0, 0.35f), pause * 1.6f);
            _pauseIcon.GetComponent<Image>().raycastTarget = false;
            foreach (float x in new[] { -0.22f, 0.22f })
            {
                RectTransform bar = (RectTransform)NewBox("Barra", (RectTransform)_pauseIcon.transform, Color.white, 0f).transform;
                bar.sizeDelta = new Vector2(pause * 0.3f, pause * 0.95f);
                bar.anchoredPosition = new Vector2(pause * 1.6f * x, 0f);
                bar.GetComponent<Image>().raycastTarget = false;
            }
            _pauseIcon.SetActive(false);
        }

        private static GameObject NewBox(string name, RectTransform parent, Color color, float size)
        {
            GameObject go = new(name, typeof(RectTransform), typeof(Image));
            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(size, size);
            go.GetComponent<Image>().color = color;
            return go;
        }
    }
}
