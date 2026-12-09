namespace Picofon.Components
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.Video;

    /// <summary>
    /// Puntos 24 y 31: música de fondo del mapa y de las actividades, y efectos
    /// cortos de la interfaz (Resources/Audio/Game).
    ///
    /// Vive entre escenas y elige la música según la escena que se carga. Mientras
    /// suena otro audio de la escena (instrucciones, palabras, feedback), la
    /// música baja para no tapar las voces.
    /// </summary>
    public class GameAudio : MonoBehaviour
    {
        public const string LevelSelect = "level_select";
        public const string LevelLocked = "level_locked";
        public const string MarkerMove = "marker_move";

        private const string Folder = "Audio/Game/";
        private const float MapVolume = 0.35f;
        private const float ActivityVolume = 0.18f;
        private const float DuckFactor = 0.25f;
        private const float FadeSpeed = 1.5f;
        private const float ScanInterval = 0.15f;

        private static GameAudio _instance;
        private static int _activityCount;

        private readonly Dictionary<string, AudioClip> _clips = new();

        private AudioSource _music;
        private AudioSource _sfx;
        private float _musicVolume;
        private float _nextScan;
        private bool _ducked;

        private const string MutedKey = "MusicMuted";

        /// <summary>Punto 52: la familia puede quitar la música desde el menú del mapa.</summary>
        public static bool MusicMuted
        {
            get => PlayerPrefs.GetInt(MutedKey, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(MutedKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static void PlaySfx(string name, float volume = 0.8f)
        {
            GameAudio audio = Instance;
            AudioClip clip = audio.Load(name);

            if (clip != null)
            {
                audio._sfx.PlayOneShot(clip, volume);
            }
        }

        private static GameAudio Instance
        {
            get
            {
                if (_instance == null)
                {
                    GameObject go = new("Game Audio");
                    DontDestroyOnLoad(go);
                    _instance = go.AddComponent<GameAudio>();
                }

                return _instance;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            HandleSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single)
            {
                return;
            }

            string name = scene.name;

            if (name == "MapPathScene")
            {
                Instance.PlayMusic("map_music", MapVolume);
            }
            else if (
                name.StartsWith("Basket")
                || name.StartsWith("CrossRiver")
                || name.StartsWith("Segmentation")
            )
            {
                // Dos músicas de juego que se turnan de un nivel al siguiente.
                string track = _activityCount % 2 == 0 ? "activity_music_A" : "activity_music_B";
                _activityCount++;
                Instance.PlayMusic(track, ActivityVolume);
            }
            else if (_instance != null)
            {
                // Login y escena lúdica (tiene su propia música): sin música.
                _instance.StopMusic();
            }
        }

        public void Awake()
        {
            _music = gameObject.AddComponent<AudioSource>();
            _music.loop = true;
            _music.playOnAwake = false;
            _music.volume = 0f;

            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
        }

        public void Update()
        {
            if (_music.clip == null)
            {
                return;
            }

            if (Time.unscaledTime >= _nextScan)
            {
                _nextScan = Time.unscaledTime + ScanInterval;
                _ducked = OtherAudioPlaying();
            }

            float target = _ducked ? _musicVolume * DuckFactor : _musicVolume;

            if (MusicMuted)
            {
                target = 0f;
            }
            _music.volume = Mathf.MoveTowards(
                _music.volume,
                target,
                FadeSpeed * Time.unscaledDeltaTime
            );
        }

        private void PlayMusic(string name, float volume)
        {
            AudioClip clip = Load(name);

            if (clip == null)
            {
                StopMusic();
                return;
            }

            _musicVolume = volume;

            if (_music.clip == clip && _music.isPlaying)
            {
                return;
            }

            _music.clip = clip;
            _music.volume = 0f;
            _music.Play();
        }

        private void StopMusic()
        {
            _musicVolume = 0f;
            _music.Stop();
            _music.clip = null;
        }

        private bool OtherAudioPlaying()
        {
            foreach (AudioSource source in FindObjectsOfType<AudioSource>())
            {
                if (source != _music && source != _sfx && source.isPlaying && source.volume > 0f)
                {
                    return true;
                }
            }

            // Los vídeos del mapa suenan directamente, sin AudioSource.
            foreach (VideoPlayer video in FindObjectsOfType<VideoPlayer>())
            {
                if (video.isPlaying)
                {
                    return true;
                }
            }

            return false;
        }

        private AudioClip Load(string name)
        {
            if (!_clips.TryGetValue(name, out AudioClip clip))
            {
                clip = Resources.Load<AudioClip>(Folder + name);
                _clips[name] = clip;
            }

            return clip;
        }
    }
}
