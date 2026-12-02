namespace Picofon.Core.Auth
{
    using UnityEngine;
    using UnityEngine.UI;

    /// <summary>
    /// Adapta la escena de login a pantallas poco alargadas (iPad, tablets).
    ///
    /// El diseño tiene 1080 de ancho y los paneles más largos llegan a 1930 de
    /// alto. El canvas escalaba solo por el ancho, así que en un iPad (3:4)
    /// quedaban 1440 de alto y se cortaban los botones de abajo. Aquí se
    /// garantiza un alto mínimo y los paneles se centran con su ancho de
    /// diseño. En móviles alargados no cambia nada.
    /// </summary>
    public class AuthCanvasFit : MonoBehaviour
    {
        public const float DesignWidth = 1080f;
        public const float MinHeight = 1960f;

        private CanvasScaler _scaler;
        private RectTransform _background;
        private RectTransform[] _panels;
        private Vector2Int _lastScreen;

        public static bool NeedsFit(float width, float height)
        {
            // En horizontal (transición al mapa) se deja el canvas original.
            return width > 0 && height > width && DesignWidth * height / width < MinHeight;
        }

        /// <summary>Tamaño del canvas en unidades de diseño.</summary>
        public static Vector2 CanvasSize(float width, float height)
        {
            return NeedsFit(width, height)
                ? new Vector2(MinHeight * width / height, MinHeight)
                : new Vector2(DesignWidth, DesignWidth * height / width);
        }

        public static void FitPanel(RectTransform panel, float canvasWidth)
        {
            // Los paneles están anclados a todo el ancho: se quita el sobrante.
            panel.sizeDelta = new Vector2(DesignWidth - canvasWidth, panel.sizeDelta.y);
        }

        public static void FitBackground(RectTransform background, float canvasWidth)
        {
            // El fondo mide 1200 de ancho: se amplía para cubrir los lados.
            float scale = Mathf.Max(1f, canvasWidth / background.rect.width);
            background.localScale = new Vector3(scale, scale, 1f);
        }

        public void Init(CanvasScaler scaler, RectTransform background, RectTransform[] panels)
        {
            _scaler = scaler;
            _background = background;
            _panels = panels;
            Apply();
        }

        // El giro a vertical llega unos frames después de pedirlo, y en tablets
        // la app puede arrancar en horizontal: se recalcula al cambiar el tamaño.
        public void Update()
        {
            if (_scaler != null && (Screen.width != _lastScreen.x || Screen.height != _lastScreen.y))
            {
                Apply();
            }
        }

        private void Apply()
        {
            _lastScreen = new Vector2Int(Screen.width, Screen.height);

            Vector2 size = CanvasSize(Screen.width, Screen.height);

            _scaler.referenceResolution = size;
            _scaler.matchWidthOrHeight = 0f;

            FitBackground(_background, size.x);

            foreach (RectTransform panel in _panels)
            {
                FitPanel(panel, size.x);
            }
        }
    }
}
