namespace Picofon.Components
{
    using System;
    using System.Collections.Generic;
    using PrimeTween;
    using UnityEngine;

    public class Fade : MonoBehaviour
    {
        [SerializeField]
        private Material _material;

        [SerializeField]
        private GameObject _rocket;

        // Actions

        private Action _onComplete;

        // Variables

        private SpriteRenderer _rocketImage;

        private Sequence _currentSequence;

        public void Awake()
        {
            if (_rocket == null)
                return;

            _rocketImage = _rocket.GetComponent<SpriteRenderer>();
            _rocketImage.color = new Color(1, 1, 1, 0);

            BuildTrip();

            _onComplete = () =>
            {
                _currentSequence.Complete();

                gameObject.SetActive(false);
            };
        }

        #region Viaje del cohete

        private const float HalfWidth = 13f;

        private class Passing
        {
            public SpriteRenderer Renderer;
            public float Offset;
            public float Speed;
            public float Y;
        }

        private readonly List<Passing> _passing = new();
        private SpriteRenderer _flame;

        // Fuego en la cola y planetas y estrellas que quedan atrás.
        private void BuildTrip()
        {
            _rocketImage.sortingOrder += 2;

            _flame = NewSprite("Flame", _rocket.transform);

            for (int i = 0; i < 3; i++)
                AddPassing("Planet_" + (i + 1), i * 9f + 4f, 2.6f + i * 0.5f, i % 2 == 0 ? 3.1f : -3.2f, 0.55f - i * 0.08f);

            for (int i = 0; i < 9; i++)
                AddPassing("Star", i * 2.9f, 4.5f + i % 3, Mathf.Repeat(i * 2.7f, 9f) - 4.5f, 0.45f + i % 3 * 0.2f);

            MoveTrip();
        }

        private void AddPassing(string sprite, float offset, float speed, float y, float scale)
        {
            SpriteRenderer renderer = NewSprite(sprite, transform);
            renderer.transform.localScale = Vector3.one * scale;
            _passing.Add(new Passing { Renderer = renderer, Offset = offset, Speed = speed, Y = y });
        }

        private SpriteRenderer NewSprite(string sprite, Transform parent)
        {
            GameObject go = new(sprite);
            go.transform.SetParent(parent, false);

            SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = Resources.Load<Sprite>("Images/Galaxy/" + sprite);
            renderer.sortingLayerID = _rocketImage.sortingLayerID;
            renderer.sortingOrder = _rocketImage.sortingOrder - 1;
            return renderer;
        }

        public void Update()
        {
            if (_flame != null)
                MoveTrip();
        }

        private void MoveTrip()
        {
            float time = Time.unscaledTime;

            // Todo aparece y desaparece a la vez que el cohete.
            Color color = new(1f, 1f, 1f, _rocketImage.color.a);

            Vector3 position = _rocket.transform.localPosition;
            position.y = Mathf.Sin(time * 2.2f) * 0.35f;
            _rocket.transform.localPosition = position;
            _rocket.transform.localRotation = Quaternion.Euler(0f, 0f, -90f + Mathf.Cos(time * 2.2f) * 5f);

            // La boca del cohete está abajo en su imagen; la llama tiembla desde ahí.
            float length = 0.85f + 0.12f * Mathf.Sin(time * 31f) + 0.08f * Mathf.Sin(time * 47f);
            _flame.transform.localScale = new Vector3(0.9f, length, 1f);
            _flame.transform.localPosition = new Vector3(0f, -3.15f - 1.93f * length, 0f);
            _flame.color = color;

            foreach (Passing item in _passing)
            {
                float x = HalfWidth - Mathf.Repeat(item.Offset + time * item.Speed, HalfWidth * 2f);
                item.Renderer.transform.localPosition = new Vector3(x, item.Y, 0f);
                item.Renderer.color = color;
            }
        }

        #endregion

        public void OnDestroy()
        {
            _material.SetFloat("_Radius", 0);
        }

        public void Active()
        {
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }
        }

        public void FirstLoad()
        {
            Active();

            _material.SetFloat("_Radius", 0);

            Vector2 rocketPosition = _rocket.transform.localPosition;
            float initialRocketX = rocketPosition.x;

            _currentSequence = Sequence
                .Create()
                .Group(
                    Tween.Alpha(target: _rocketImage, startValue: 0, endValue: 1, duration: 0.45f)
                )
                .Group(
                    Tween.LocalPositionX(
                        target: _rocket.transform,
                        endValue: initialRocketX + 1,
                        duration: 1,
                        cycles: 100,
                        cycleMode: CycleMode.Yoyo,
                        ease: Ease.InOutSine
                    )
                );
        }

        public void Load()
        {
            Active();

            Vector2 rocketPosition = _rocket.transform.localPosition;
            float initialRocketX = rocketPosition.x;

            _currentSequence = Sequence
                .Create()
                .Group(
                    Tween.Custom(
                        target: _material,
                        startValue: 1.2f,
                        endValue: 0,
                        duration: 0.7f,
                        onValueChange: (target, value) => target.SetFloat("_Radius", value)
                    )
                )
                .Chain(
                    Tween.Alpha(target: _rocketImage, startValue: 0, endValue: 1, duration: 0.45f)
                )
                .Group(
                    Tween.LocalPositionX(
                        target: _rocket.transform,
                        endValue: initialRocketX + 1,
                        duration: 1,
                        cycles: 100,
                        cycleMode: CycleMode.Yoyo,
                        ease: Ease.InOutSine
                    )
                );
        }

        public Sequence Stop<T>(T target, Action<T> onComplete)
            where T : class
        {
            Active();

            return Sequence
                .Create()
                .Group(
                    Tween.Alpha(target: _rocketImage, startValue: 1, endValue: 0, duration: 0.5f)
                )
                .OnComplete(target: target, onComplete: onComplete);
        }

        public Sequence Stop(Action onComplete)
        {
            Active();

            return Sequence
                .Create()
                .Group(
                    Tween.Alpha(target: _rocketImage, startValue: 1, endValue: 0, duration: 0.5f)
                )
                .OnComplete(onComplete: onComplete);
        }

        public void StopAndZoom()
        {
            Active();

            Sequence
                .Create()
                .Group(
                    Tween.Alpha(target: _rocketImage, startValue: 1, endValue: 0, duration: 0.5f)
                )
                .Chain(
                    Tween.Custom(
                        target: _material,
                        startValue: 0,
                        endValue: 1.2f,
                        duration: 0.6f,
                        onValueChange: (target, value) => target.SetFloat("_Radius", value)
                    )
                )
                .OnComplete(_onComplete);
        }

        public Sequence ZoomIn()
        {
            Active();

            _material.SetFloat("_Radius", 0);

            if (_currentSequence.isAlive)
                _currentSequence.Stop();

            Sequence sequence = Sequence
                .Create()
                .OnComplete(target: this, onComplete: target => target.gameObject.SetActive(false))
                .Group(Tween.Alpha(target: _rocketImage, endValue: 0, duration: 0.25f))
                .Group(
                    Tween.Custom(
                        target: _material,
                        startValue: 0,
                        endValue: 1.2f,
                        duration: 0.6f,
                        onValueChange: (target, value) => target.SetFloat("_Radius", value)
                    )
                );

            return sequence;
        }
    }
}
