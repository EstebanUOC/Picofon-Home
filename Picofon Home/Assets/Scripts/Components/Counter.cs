using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Picofon.Components
{
    public class Counter : MonoBehaviour
    {
        [SerializeField]
        private TMP_Text _counterText;

        [SerializeField]
        private bool _prueba = false;

        // Punto 43: en el mapa el contador queda fijo arriba a la derecha, reducido
        // para caber en la franja libre (200 de 1440) que hay encima de los niveles.
        private const float FixedScale = 0.55f;
        private const float FixedGap = 20f;

        private Vector2 _fixedPosition = new(-50f, -30f);

        private bool _isFixed;

        private int _score;

        public int Score => _score;

        private readonly char[] scoreChars = new char[3];

        public void Start()
        {
            if (_prueba)
            {
                RectTransform rectTransform = transform as RectTransform;

                Vector3 position = rectTransform.anchoredPosition;
                position.x = 700;

                rectTransform.anchoredPosition = position;
            }
        }

        /// <summary>
        /// Punto 43: entra en el mapa y se queda siempre visible. Si ya está puesto
        /// (botón de la estrella del menú), solo da un pequeño salto para señalarlo.
        /// </summary>
        public void ShowFixed()
        {
            RectTransform rectTransform = (RectTransform)transform;

            if (_isFixed)
            {
                Tween.StopAll(onTarget: rectTransform);
                PlaceFixed(rectTransform);
                _ = Tween.PunchScale(rectTransform, Vector3.one * 0.15f, duration: 0.5f);
                return;
            }

            _isFixed = true;

            Vector2 start = _fixedPosition;
            start.x = 700f;

            rectTransform.localScale = Vector3.one * FixedScale;
            rectTransform.anchoredPosition = start;

            _ = Tween.UIAnchoredPositionX(
                rectTransform,
                endValue: _fixedPosition.x,
                duration: 0.5f,
                ease: Ease.OutCubic
            );
        }

        private void PlaceFixed(RectTransform rectTransform)
        {
            rectTransform.localScale = Vector3.one * FixedScale;
            rectTransform.anchoredPosition = _fixedPosition;
        }

        /// <summary>
        /// Punto 43: otro contador con el mismo aspecto y distinto icono, a la
        /// izquierda de este. Queda fuera de pantalla hasta llamar a ShowFixed.
        /// </summary>
        public Counter CreateFixedNeighbour(string counterName, Sprite icon)
        {
            Counter neighbour = Instantiate(this, transform.parent);
            neighbour.name = counterName;
            neighbour.transform.SetSiblingIndex(transform.GetSiblingIndex());

            RectTransform rectTransform = (RectTransform)neighbour.transform;

            neighbour._fixedPosition = _fixedPosition;
            neighbour._fixedPosition.x -= rectTransform.sizeDelta.x * FixedScale + FixedGap;

            Vector2 hidden = neighbour._fixedPosition;
            hidden.x = 700f;
            rectTransform.anchoredPosition = hidden;

            Transform iconTransform = neighbour.transform.Find("Icon");

            if (icon != null && iconTransform != null)
            {
                Image image = iconTransform.GetComponent<Image>();
                image.sprite = icon;
                image.preserveAspect = true;
            }

            return neighbour;
        }

        public void AddScore(bool correct)
        {
            if (!correct)
                return;

            _score++;
            UpdateScore(_score);
        }

        public void SetScore(int score)
        {
            if (score < 0)
                return;

            UpdateScore(score);
        }

        private void UpdateScore(int score)
        {
            int length = ConvertIntToCharArray(score, scoreChars, 0);
            _counterText.SetCharArray(scoreChars, 0, length);

            _score = score;
        }

        private int ConvertIntToCharArray(int value, char[] buffer, int startIndex)
        {
            if (value == 0)
            {
                buffer[startIndex] = '0';
                return 1;
            }

            int tempValue = value;

            int digitCount = 0;
            while (tempValue > 0)
            {
                tempValue /= 10;
                digitCount++;
            }

            for (int i = digitCount - 1; i >= 0; i--)
            {
                buffer[startIndex + i] = (char)('0' + (value % 10));
                value /= 10;
            }

            return digitCount;
        }
    }
}
