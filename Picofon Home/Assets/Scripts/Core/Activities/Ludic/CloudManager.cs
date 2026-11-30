using System;
using System.Collections.Generic;
using UnityEngine;

namespace Picofon.Activities
{
    public class CloudManager : MonoBehaviour
    {
        private const int _maxTouches = 3;
        private const float _friendOffset = 1.76f;
        private const float FriendScale = 1.9f;

        // -5.37 | -3.27

        [SerializeField]
        private Camera _camera;

        [SerializeField]
        private Transform _friendContainer;

        [SerializeField]
        private GameObject _friendPrefab;

        [SerializeField]
        private Vector2 _initialFriendPosition = new(-5.37f, -3.27f);

        private Dictionary<GameObject, int> _clouds = new(7);

        // Amigos de Lluni (Resources/Images/Ludic/Friends/friend_1..3); se turnan.
        private Sprite[] _friendSprites;

        private int _totalClouds;

        public int FriendsFreed { get; private set; }

        public int RemainingClouds => _totalClouds - FriendsFreed;

        public event Action<Transform> OnCloudTouched;

        public event Action OnFriendFreed;

        public void Awake()
        {
            _friendSprites = new[]
            {
                Resources.Load<Sprite>("Images/Ludic/Friends/friend_1"),
                Resources.Load<Sprite>("Images/Ludic/Friends/friend_2"),
                Resources.Load<Sprite>("Images/Ludic/Friends/friend_3"),
            };

            // Todas las nubes de la escena tienen collider (son las que se tocan).
            _totalClouds = 0;
            foreach (Collider2D cloud in FindObjectsOfType<Collider2D>())
            {
                if (cloud.gameObject.activeInHierarchy && cloud.gameObject.name.StartsWith("Cloud"))
                {
                    _totalClouds++;
                }
            }
        }

        public void Update()
        {
            if (!Input.GetMouseButtonDown(0))
            {
                return;
            }

            Vector3 mousePosition = _camera.ScreenToWorldPoint(Input.mousePosition);

            RaycastHit2D hit = Physics2D.Raycast(mousePosition, Vector2.zero);

            if (hit.collider == null)
            {
                return;
            }

            Transform cloudTransform = hit.collider.transform;

            OnCloudTouched.Invoke(cloudTransform);
        }

        public bool CloudTouched(Transform cloud)
        {
            if (!_clouds.ContainsKey(cloud.gameObject))
            {
                _clouds[cloud.gameObject] = 0;
            }

            _clouds[cloud.gameObject]++;

            if (_clouds[cloud.gameObject] == _maxTouches)
            {
                cloud.gameObject.SetActive(false);

                // Instantiate(_friendPrefab, _friendContainer).transform.position = new Vector3(
                //     _initialFriendPosition.x + (_clouds.Count - 1) * _friendOffset,
                //     _initialFriendPosition.y,
                //     0
                // );

                SpawnFriend(cloud.position);

                FriendsFreed++;

                OnFriendFreed?.Invoke();

                return false;
            }

            return true;
        }

        private void SpawnFriend(Vector3 position)
        {
            GameObject friend = Instantiate(_friendPrefab, _friendContainer);
            friend.transform.position = position;

            Sprite sprite = _friendSprites[FriendsFreed % _friendSprites.Length];

            if (sprite == null)
            {
                return;
            }

            // El prefab trae un círculo con cara: se sustituye por el amigo de Lluni.
            if (friend.TryGetComponent(out SpriteRenderer renderer))
            {
                renderer.sprite = sprite;
                // El prefab tiñe el círculo de rosa: el amigo va con sus colores.
                renderer.color = Color.white;
            }

            foreach (Transform child in friend.transform)
            {
                child.gameObject.SetActive(false);
            }

            // Pequeño salto al aparecer.
            // El amigo ocupa más o menos lo que ocupaba la nube.
            Vector3 scale = friend.transform.localScale * FriendScale;
            friend.transform.localScale = Vector3.zero;
            PrimeTween.Tween.Scale(friend.transform, scale, 0.35f, PrimeTween.Ease.OutBack);
        }
    }
}
