using PrimeTween;
using TMPro;
using UnityEngine;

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
        private static readonly Vector2 FixedPosition = new(-50f, -30f);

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

            Vector2 start = FixedPosition;
            start.x = 700f;

            rectTransform.localScale = Vector3.one * FixedScale;
            rectTransform.anchoredPosition = start;

            _ = Tween.UIAnchoredPositionX(
                rectTransform,
                endValue: FixedPosition.x,
                duration: 0.5f,
                ease: Ease.OutCubic
            );
        }

        private static void PlaceFixed(RectTransform rectTransform)
        {
            rectTransform.localScale = Vector3.one * FixedScale;
            rectTransform.anchoredPosition = FixedPosition;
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
