namespace Picofon.Components
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.UI;

    /// <summary>
    /// Adapta las actividades a pantallas poco alargadas (iPad, 4:3).
    ///
    /// La cámara tiene un alto fijo, así que cuanto más cuadrada es la pantalla
    /// menos ancho se ve y se cortan aros, imágenes y manos. Cada escena tiene
    /// aquí el ancho mínimo que necesita; si la pantalla no llega, la cámara y
    /// la interfaz se alejan en la misma proporción. En el resto no cambia nada.
    /// </summary>
    public class ActivityCameraFit : MonoBehaviour
    {
        private const float CanvasHeight = 1080f;

        // En móviles la barra de progreso de Basket va en vertical a la izquierda
        // y en 16:9 tapaba el primer aro. En tablets va arriba y no hace falta.
        private const float BasketPhoneMinAspect = 2.02f;

        private Camera _camera;
        private float _minAspect;
        private bool _keepBottom;

        private float _baseSize;
        private Vector3 _basePosition;

        private readonly List<(CanvasScaler scaler, Vector2 resolution)> _scalers = new();
        private readonly List<(RectTransform rect, Vector2 position)> _gameItems = new();
        private readonly List<(SpriteRenderer sprite, Vector3 position, Vector3 scale, Bounds bounds)> _backgrounds =
            new();

        private Vector2Int _lastScreen;

        /// <summary>
        /// Proporción mínima de cada escena y si el alto que sobra va todo arriba
        /// (escenas con suelo) o se reparte.
        /// </summary>
        public static bool TryGetLayout(string scene, out float minAspect, out bool keepBottom)
        {
            (minAspect, keepBottom) = scene switch
            {
                "BasketScene_J" or "BasketScene_R" or "BasketScene_S" => (1.6f, false),
                "CrossRiverScene_J" => (16f / 9f, false),
                "Segmentation" or "Segmentation_R" => (16f / 9f, true),
                // Combinar sílabas: con 16:9 en el iPad se alejaba demasiado.
                "CombineSyllables" => (1.5f, true),
                "LudicScene" => (2.05f, true),
                _ => (0f, false),
            };

            return minAspect > 0f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        // Se ejecuta después de los Awake (disposición de tablet) y antes de los
        // Start (que ya guardan posiciones para las animaciones).
        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!TryGetLayout(scene.name, out float minAspect, out bool keepBottom))
                return;

            if (scene.name.StartsWith("BasketScene") && !SceneOrientationHelper.IsTablet())
                minAspect = BasketPhoneMinAspect;

            Camera camera = Camera.main;

            if (camera == null)
                return;

            ActivityCameraFit fit = camera.gameObject.AddComponent<ActivityCameraFit>();
            fit.Init(camera, minAspect, keepBottom);
            fit.Refresh();
        }

        public void Init(Camera camera, float minAspect, bool keepBottom)
        {
            _camera = camera;
            _minAspect = minAspect;
            _keepBottom = keepBottom;
            _baseSize = camera.orthographicSize;
            _basePosition = camera.transform.position;

            foreach (CanvasScaler scaler in FindObjectsOfType<CanvasScaler>(true))
            {
                Canvas canvas = scaler.GetComponent<Canvas>();

                if (
                    canvas.renderMode == RenderMode.WorldSpace
                    || scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize
                )
                    continue;

                _scalers.Add((scaler, scaler.referenceResolution));

                // El canvas de cámara lleva los elementos que van a juego con los
                // aros: deben moverse con ellos y no con el borde de la pantalla.
                if (canvas.renderMode != RenderMode.ScreenSpaceCamera)
                    continue;

                foreach (Transform child in canvas.transform)
                {
                    RectTransform rect = (RectTransform)child;
                    _gameItems.Add((rect, rect.anchoredPosition));
                }
            }

            GameObject environment = GameObject.Find("Environment");

            if (environment == null)
                return;

            foreach (SpriteRenderer sprite in environment.GetComponentsInChildren<SpriteRenderer>())
            {
                if (!sprite.name.StartsWith("Background"))
                    continue;

                Transform t = sprite.transform;
                _backgrounds.Add((sprite, t.localPosition, t.localScale, sprite.bounds));
            }
        }

        public void Update()
        {
            if (Screen.width != _lastScreen.x || Screen.height != _lastScreen.y)
                Refresh();
        }

        public void Apply(float aspect)
        {
            float zoom = Mathf.Max(1f, _minAspect / aspect);
            float size = _baseSize * zoom;

            Vector3 position = _basePosition;

            if (_keepBottom)
                position.y += size - _baseSize;

            _camera.orthographicSize = size;
            _camera.transform.position = position;

            foreach ((CanvasScaler scaler, Vector2 resolution) in _scalers)
                scaler.referenceResolution = resolution * zoom;

            float margin = CanvasHeight * (zoom - 1f) * 0.5f;

            foreach ((RectTransform rect, Vector2 basePosition) in _gameItems)
            {
                // Anclado arriba (1) baja, anclado abajo (0) sube, centrado se queda.
                float anchor = (rect.anchorMin.y + rect.anchorMax.y) * 0.5f;
                rect.anchoredPosition = basePosition + new Vector2(0f, margin * (1f - 2f * anchor));
            }

            FitBackgrounds(position.y - size, position.y + size, zoom);
        }

        private void Refresh()
        {
            _lastScreen = new Vector2Int(Screen.width, Screen.height);

            // Las actividades son apaisadas aunque el giro aún no haya terminado.
            float width = Mathf.Max(Screen.width, Screen.height);
            float height = Mathf.Min(Screen.width, Screen.height);

            if (height > 0f)
                Apply(width / height);
        }

        private void FitBackgrounds(float bottom, float top, float zoom)
        {
            // Con varios fondos seguidos solo se estira el alto, para que no se solapen.
            bool single = _backgrounds.Count == 1;

            foreach (var (sprite, basePosition, baseScale, bounds) in _backgrounds)
            {
                Transform t = sprite.transform;

                t.localPosition = basePosition;
                t.localScale = baseScale;

                if (zoom <= 1f)
                    continue;

                float scale;
                float pivot;

                if (bounds.min.y <= bottom)
                {
                    // El suelo ya llega: se crece hacia arriba.
                    pivot = bounds.min.y;
                    scale = (top - pivot) / bounds.size.y;
                }
                else
                {
                    pivot = bounds.center.y;
                    scale = Mathf.Max(top - pivot, pivot - bottom) / bounds.extents.y;
                }

                if (scale <= 1f)
                    continue;

                // Un poco más para que no asome el borde.
                scale *= 1.01f;

                t.localScale = Vector3.Scale(baseScale, new Vector3(single ? scale : 1f, scale, 1f));

                Vector3 world = t.position;
                world.y = pivot + (world.y - pivot) * scale;
                t.position = world;
            }
        }
    }
}
