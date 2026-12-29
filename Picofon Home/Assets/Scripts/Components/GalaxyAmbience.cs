namespace Picofon.Components
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.UI;

    /// <summary>
    /// Da vida a los fondos galácticos: estrellas que brillan, planetas que
    /// flotan, nebulosas y estrellas fugaces. En la actividad del río mueve el agua.
    ///
    /// Se coloca sola según la escena que se carga, igual en Android y en iOS.
    /// </summary>
    public class GalaxyAmbience : MonoBehaviour
    {
        private const string Folder = "Images/Galaxy/";

        private const int StarCount = 34;
        private const float RiverSpeed = 0.8f;

        // Alto de River.png en unidades (1024 px a 100 px por unidad).
        private const float RiverTile = 10.24f;

        private static readonly Color32[] StarColors =
        {
            new(255, 255, 255, 255),
            new(255, 201, 38, 255),
            new(125, 214, 245, 255),
            new(158, 226, 230, 255),
        };

        private class Item
        {
            public Transform Transform;
            public SpriteRenderer Renderer;
            public Image Image;
            public Vector2 Position;
            public Color Color;
            public float Size;
            public float NativeSize;
            public float Phase;
            public float Speed;
            public float Depth;

            // Solo en el viaje del mapa: nivel junto al que está.
            public float Level;

            // Parte que gira dentro de una galaxia inclinada.
            public Transform Spin;
        }

        private readonly List<Item> _stars = new();
        private readonly List<Item> _planets = new();
        private readonly List<Item> _clouds = new();

        private Item _comet;
        private float _cometTime = -3f;
        private Vector2 _cometFrom;
        private Vector2 _cometTo;

        private Camera _camera;
        private RectTransform _rect;
        private SpriteRenderer _reference;
        private Transform _river;

        // En el mapa, galaxias y planetas se mueven al deslizar los niveles.
        private bool _isMap;
        private int _journeyLevels;
        private readonly List<Item> _galaxies = new();
        private readonly List<Item> _journey = new();
        private Item _earth;

        // Parte baja de la pantalla que ocupa el suelo: ahí no hay estrellas.
        private float _floor;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            HandleSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            string name = scene.name;

            if (name == "AuthScene")
            {
                GameObject background = GameObject.Find("Canvas/Background");

                if (background != null)
                    AddToPanel((RectTransform)background.transform, 0.18f);
            }
            else if (name.StartsWith("CrossRiver"))
            {
                AddRiver();
            }
            else if (name == "MapPathScene")
            {
                // Hay más objetos llamados "Background" dentro de la interfaz.
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    if (root.name == "Background")
                        AddToScene(root, 0f, isMap: true);
                }
            }
            else
            {
                GameObject environment = GameObject.Find("Environment");

                if (environment != null)
                {
                    Transform background = environment.transform.Find("Background");
                    AddToScene(background != null ? background.gameObject : null, 0.32f);
                }
            }
        }

        /// <summary>Añade el cielo en movimiento a un fondo de interfaz.</summary>
        public static void AddToPanel(RectTransform panel, float floor)
        {
            if (panel.Find("Galaxy") != null)
                return;

            GameObject go = new("Galaxy", typeof(RectTransform), typeof(Canvas));
            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(panel, false);
            rect.SetAsFirstSibling();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;

            GalaxyAmbience ambience = go.AddComponent<GalaxyAmbience>();
            ambience._rect = rect;
            ambience._floor = floor;
            ambience.Build(planets: true);
        }

        private static void AddToScene(GameObject background, float floor, bool isMap = false)
        {
            if (background == null || !background.TryGetComponent(out SpriteRenderer reference))
                return;

            Create(reference, floor, planets: true, isMap);
        }

        private static GalaxyAmbience Create(SpriteRenderer reference, float floor, bool planets, bool isMap = false)
        {
            Camera camera = Camera.main;

            if (camera == null || !camera.orthographic)
                return null;

            GameObject go = new("Galaxy");
            go.transform.SetParent(camera.transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, reference.transform.position.z - camera.transform.position.z);

            GalaxyAmbience ambience = go.AddComponent<GalaxyAmbience>();
            ambience._camera = camera;
            ambience._reference = reference;
            ambience._floor = floor;
            ambience._isMap = isMap;
            ambience.Build(planets);
            return ambience;
        }

        private static void AddRiver()
        {
            GameObject environment = GameObject.Find("Environment");
            Sprite sprite = Resources.Load<Sprite>("Images/CrossRiver/River");

            if (environment == null || sprite == null)
                return;

            SpriteRenderer shore = null;
            SpriteRenderer water = null;

            foreach (SpriteRenderer renderer in environment.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (renderer.name == "Background")
                    shore = renderer;
                else if (renderer.name == "Background 2")
                    water = renderer;
            }

            if (shore == null || water == null)
                return;

            GameObject go = new("River");
            go.transform.SetParent(water.transform.parent, false);
            go.transform.localPosition = new Vector3(water.transform.localPosition.x, 0f, shore.transform.localPosition.z);

            SpriteRenderer river = go.AddComponent<SpriteRenderer>();
            river.sprite = sprite;
            river.drawMode = SpriteDrawMode.Tiled;
            river.size = new Vector2(RiverTile * 6f, RiverTile * 4f);
            river.sortingLayerID = shore.sortingLayerID;
            river.sortingOrder = shore.sortingOrder - 1;

            // El río sustituye al bloque de color liso que había entre orillas.
            water.enabled = false;

            GalaxyAmbience ambience = Create(shore, 0f, planets: false);

            if (ambience != null)
                ambience._river = go.transform;
        }

        private void Build(bool planets)
        {
            Sprite star = Resources.Load<Sprite>(Folder + "Star");

            if (planets)
            {
                Sprite nebula = Resources.Load<Sprite>(Folder + "Nebula");
                Add(_clouds, nebula, new Vector2(0.25f, 0.70f), 1.1f, new Color32(61, 181, 230, 110), 0.13f);
                Add(_clouds, nebula, new Vector2(0.78f, 0.62f), 1.2f, new Color32(255, 122, 138, 80), 0.10f);

                bool portrait = _rect != null && Area().y > Area().x;

                if (portrait)
                {
                    AddPlanet(1, new Vector2(0.11f, 0.80f), 0.20f);
                    AddPlanet(2, new Vector2(0.90f, 0.66f), 0.15f);
                }
                else if (!_isMap)
                {
                    // El cielo del juego es el de la galaxia en la que está el nivel.
                    int level = GalaxyJourney.Level;
                    bool mirror = level % 2 == 1;
                    float X(float x) => mirror ? 1f - x : x;

                    if (GalaxyJourney.IsLastLevel)
                    {
                        AddEarth(new Vector2(X(0.80f), 0.74f), 0.46f);
                    }
                    else
                    {
                        AddGalaxy(GalaxyJourney.GalaxyOf(level), new Vector2(X(0.76f), 0.74f), 0.58f);
                        AddPlanet((level + 1) % 3 + 1, new Vector2(X(0.93f), 0.52f), 0.13f);
                    }

                    AddPlanet(level % 3 + 1, new Vector2(X(0.10f), 0.62f), 0.18f);
                }
            }

            int count = planets ? StarCount : StarCount / 2;

            for (int i = 0; i < count; i++)
            {
                Vector2 position = new(Random.value, Mathf.Lerp(_floor, 1f, Random.value));
                Item item = Add(_stars, star, position, Random.Range(0.018f, 0.05f), StarColors[i % StarColors.Length], Random.Range(1f, 2.6f));

                // Las estrellas pequeñas van más despacio: da sensación de profundidad.
                item.Phase = Random.value * Mathf.PI * 2f;
                item.Depth = -0.01f;
            }

            if (planets)
            {
                List<Item> single = new();
                _comet = Add(single, Resources.Load<Sprite>(Folder + "Comet"), Vector2.zero, 0.05f, Color.white, 0f);
                SetAlpha(_comet, 0f);
            }

            Update();
        }

        private void AddGalaxy(int number, Vector2 position, float size)
        {
            Item item = Add(_galaxies, Resources.Load<Sprite>(Folder + "Galaxy_" + (number + 1)), position, size, Color.white, 4f);

            // La base inclina la galaxia y la imagen gira dentro.
            Transform pivot = new GameObject("Galaxy", typeof(RectTransform)).transform;
            pivot.SetParent(transform, false);
            item.Transform.SetParent(pivot, false);
            item.Spin = item.Transform;
            item.Transform = pivot;
            item.Phase = number * 40f;
        }

        private void AddEarth(Vector2 position, float size)
        {
            _earth = Add(new List<Item>(), Resources.Load<Sprite>(Folder + "Earth"), position, size, Color.white, 0.4f);
            _earth.Depth = -0.02f;
        }

        // Coloca las galaxias a lo largo de los niveles y la Tierra en el último.
        private void BuildJourney()
        {
            foreach (Item item in _galaxies)
                Destroy(item.Transform.gameObject);

            foreach (Item item in _journey)
                Destroy(item.Transform.gameObject);

            if (_earth != null)
                Destroy(_earth.Transform.gameObject);

            _galaxies.Clear();
            _journey.Clear();

            _journeyLevels = GalaxyJourney.LevelCount;
            int last = _journeyLevels - 1;

            for (int zone = 0; zone == 0 || Center(zone) <= last - 2f; zone++)
            {
                AddGalaxy(zone % GalaxyJourney.GalaxyCount, new Vector2(0.5f, zone % 2 == 0 ? 0.52f : 0.46f), 1f);
                _galaxies[^1].Level = Mathf.Min(Center(zone), last - 2f);
            }

            for (int i = 0; i * 2 + 0.5f < last - 1f; i++)
            {
                Item planet = Add(
                    _journey,
                    Resources.Load<Sprite>(Folder + "Planet_" + (i % 3 + 1)),
                    new Vector2(0.5f, i % 2 == 0 ? 0.80f : 0.15f),
                    i % 3 == 0 ? 0.24f : 0.16f,
                    Color.white,
                    0.6f
                );
                planet.Level = i * 2 + 0.5f;
                planet.Phase = i * 2f;
                planet.Depth = -0.03f;
            }

            AddEarth(new Vector2(0.5f, 0.5f), 1.05f);
            _earth.Level = last + 0.35f;
        }

        private static float Center(int zone)
        {
            return (zone + 0.5f) * GalaxyJourney.LevelsPerGalaxy - 0.5f;
        }

        private static float JourneyX(Item item, float parallax)
        {
            return 0.5f + (item.Level - GalaxyJourney.Position) * GalaxyJourney.LevelWidth * parallax;
        }

        private void MoveGalaxies(Vector2 area, float unit, float time)
        {
            if (_isMap && _journeyLevels != GalaxyJourney.LevelCount)
                BuildJourney();

            foreach (Item galaxy in _galaxies)
            {
                Vector2 position = galaxy.Position;
                float size = galaxy.Size;
                float alpha = 0.9f;

                if (_isMap)
                {
                    // Al acercarse crece, como si se entrara en ella.
                    position.x = JourneyX(galaxy, 0.8f);
                    float near = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(position.x - 0.5f));
                    size *= Mathf.Lerp(0.6f, 1.35f, near);
                    alpha = Mathf.Lerp(0.5f, 0.85f, near);
                }

                Place(galaxy, position, area, unit * size);
                Vector3 scale = galaxy.Transform.localScale;
                galaxy.Transform.localScale = new Vector3(scale.x, scale.y * 0.72f, 1f);
                galaxy.Transform.localRotation = Quaternion.Euler(0f, 0f, -15f);
                galaxy.Spin.localRotation = Quaternion.Euler(0f, 0f, galaxy.Phase + time * galaxy.Speed);
                SetAlpha(galaxy, alpha);
            }

            foreach (Item planet in _journey)
            {
                float wave = Mathf.Sin(time * planet.Speed + planet.Phase);
                Place(planet, new Vector2(JourneyX(planet, 1.1f), planet.Position.y + wave * 0.018f), area, unit * planet.Size);
            }

            if (_earth != null)
            {
                Vector2 position = _earth.Position + new Vector2(0f, Mathf.Sin(time * _earth.Speed) * 0.008f);

                if (_isMap)
                    position.x = JourneyX(_earth, 1f);

                Place(_earth, position, area, unit * _earth.Size);
            }
        }

        private void AddPlanet(int number, Vector2 position, float size)
        {
            Item item = Add(_planets, Resources.Load<Sprite>(Folder + "Planet_" + number), position, size, Color.white, 0.5f + number * 0.12f);
            item.Phase = number * 2f;
            item.Depth = -0.03f;
        }

        private Item Add(List<Item> list, Sprite sprite, Vector2 position, float size, Color color, float speed)
        {
            GameObject go = new(sprite != null ? sprite.name : "Item");
            Item item = new()
            {
                Position = position,
                Color = color,
                Size = size,
                Speed = speed,
                NativeSize = 1f,
            };

            if (_rect != null)
            {
                item.Image = go.AddComponent<Image>();
                item.Image.sprite = sprite;
                item.Image.raycastTarget = false;
                item.Image.color = color;

                if (sprite != null)
                {
                    item.Image.rectTransform.sizeDelta = sprite.rect.size;
                    item.NativeSize = sprite.rect.height;
                }
            }
            else
            {
                item.Renderer = go.AddComponent<SpriteRenderer>();
                item.Renderer.sprite = sprite;
                item.Renderer.color = color;
                item.Renderer.sortingLayerID = _reference.sortingLayerID;
                item.Renderer.sortingOrder = _reference.sortingOrder + 1;

                if (sprite != null)
                    item.NativeSize = sprite.bounds.size.y;
            }

            item.Transform = go.transform;
            item.Transform.SetParent(transform, false);
            list.Add(item);
            return item;
        }

        private Vector2 Area()
        {
            if (_rect != null)
                return _rect.rect.size;

            float height = _camera.orthographicSize * 2f;
            return new Vector2(height * _camera.aspect, height);
        }

        public void Update()
        {
            Vector2 area = Area();
            float unit = Mathf.Min(area.x, area.y);
            float time = Time.unscaledTime;

            // Las estrellas también se desplazan, muy poco, al avanzar por el mapa.
            float drift = _isMap ? GalaxyJourney.Position : 0f;

            foreach (Item star in _stars)
            {
                float glow = 0.5f + 0.5f * Mathf.Sin(time * star.Speed + star.Phase);
                float x = Mathf.Repeat(star.Position.x - time * star.Size * 0.12f - drift * star.Size, 1f);

                Place(star, new Vector2(x, star.Position.y), area, unit * star.Size * (0.6f + 0.5f * glow));
                SetAlpha(star, 0.15f + 0.85f * glow);
            }

            foreach (Item planet in _planets)
            {
                float wave = Mathf.Sin(time * planet.Speed + planet.Phase);

                Place(planet, planet.Position + new Vector2(0f, wave * 0.018f), area, unit * planet.Size);
                planet.Transform.localRotation = Quaternion.Euler(0f, 0f, wave * 5f);
            }

            MoveGalaxies(area, unit, time);

            foreach (Item cloud in _clouds)
            {
                float wave = Mathf.Sin(time * cloud.Speed);
                Place(cloud, cloud.Position + new Vector2(wave * 0.12f, 0f), area, unit * cloud.Size);
            }

            MoveComet(area, unit);

            if (_river != null)
            {
                Vector3 position = _river.localPosition;
                position.y = -Mathf.Repeat(time * RiverSpeed, RiverTile);
                _river.localPosition = position;
            }
        }

        private void MoveComet(Vector2 area, float unit)
        {
            if (_comet == null)
                return;

            const float duration = 1.5f;

            _cometTime += Time.unscaledDeltaTime;

            if (_cometTime < 0f)
                return;

            if (_cometTime >= duration)
            {
                _cometTime = -Random.Range(4f, 8f);
                SetAlpha(_comet, 0f);
                return;
            }

            float t = _cometTime / duration;

            if (_comet.Phase <= 0f || _cometTime - Time.unscaledDeltaTime < 0f)
            {
                _comet.Phase = 1f;
                float y = Random.Range(0.75f, 1f);
                _cometFrom = new Vector2(Random.Range(-0.1f, 0.4f), y);
                _cometTo = _cometFrom + new Vector2(0.6f, -0.28f);
            }

            Vector2 direction = Vector2.Scale(_cometTo - _cometFrom, area);

            Place(_comet, Vector2.Lerp(_cometFrom, _cometTo, t), area, unit * _comet.Size);
            _comet.Transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            SetAlpha(_comet, Mathf.Sin(t * Mathf.PI));
        }

        private static void Place(Item item, Vector2 normalized, Vector2 area, float size)
        {
            item.Transform.localPosition = new Vector3((normalized.x - 0.5f) * area.x, (normalized.y - 0.5f) * area.y, item.Depth);

            float scale = size / item.NativeSize;
            item.Transform.localScale = new Vector3(scale, scale, 1f);
        }

        private static void SetAlpha(Item item, float alpha)
        {
            Color color = item.Color;
            color.a *= alpha;

            if (item.Image != null)
                item.Image.color = color;
            else
                item.Renderer.color = color;
        }
    }
}
