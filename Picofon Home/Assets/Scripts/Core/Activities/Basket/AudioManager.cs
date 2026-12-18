namespace Picofon.Activities.Basket
{
    using Cysharp.Threading.Tasks;
    using Picofon.Utils;
    using UnityEngine;

    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance;

        [Space]
        [SerializeField]
        private AudioSource _sfxSource;

        [SerializeField]
        private AudioSource _uiSource;

        [SerializeField]
        private AudioSource _voiceSource;

        private AudioLoader _audioLoader;

        // Al salir de una actividad quedan audios pendientes (instrucción,
        // feedback) que no deben sonar durante la transición ni en el mapa.
        private bool _silenced;

        public void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            transform.SetParent(null);

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public async UniTask LoadAudios(string[] audioPaths, ActivityLabels labels)
        {
            _silenced = false;

            _audioLoader ??= new AudioLoader();

            await _audioLoader.LoadAudios(audioPaths, labels);
        }

        /// <summary>Combinar sílabas: carga solo los audios de las palabras.</summary>
        public async UniTask LoadWordAudios(string[] words, LanguageID language)
        {
            _silenced = false;

            _audioLoader ??= new AudioLoader();

            await _audioLoader.LoadWordAudios(words, language);
        }

        /// <summary>
        /// Corta todo el audio y no deja sonar nada más hasta que otra actividad
        /// cargue los suyos. Se llama al salir al mapa.
        /// </summary>
        public void Silence()
        {
            _silenced = true;

            _voiceSource.Stop();
            _uiSource.Stop();
            _sfxSource.Stop();
        }

        public void UnloadAudios()
        {
            if (_voiceSource.isPlaying)
                _voiceSource.Stop();

            if (_uiSource.isPlaying)
                _uiSource.Stop();

            if (_sfxSource.isPlaying)
                _sfxSource.Stop();

            if (_audioLoader == null)
                return;

            _audioLoader.UnloadAudios();
        }

        public void GetAudios(int index, int quantity, AudioClip[] clips)
        {
            _audioLoader.GetAudios(index, quantity, clips);
        }

        public AudioClip GetAudio(int index)
        {
            return _audioLoader.GetAudio(index);
        }

        public AudioClip GetIntroClip()
        {
            return _audioLoader.GetIntroClip();
        }

        public void GetIntroAudios(AudioClip[] clips, MechanicID mechanic = MechanicID.Basket)
        {
            _audioLoader.GetFeedbackAudios(clips, mechanic);
        }

        public AudioClip GetSegmentationClips(SegmentationAudioID audioID, int syllablesCount)
        {
            return _audioLoader.GetSegmentationClips(audioID, syllablesCount);
        }

        public void PlayVoice(AudioClip clip, float volume = 1f)
        {
            _voiceSource.Stop();

            if (_silenced || clip == null)
                return;

            _voiceSource.PlayOneShot(clip, volume);
        }

        public UniTask WaitVoiceToEnd()
        {
            return UniTask.WaitWhile(() => _voiceSource.isPlaying);
        }

        public UniTask WaitUIToEnd()
        {
            return UniTask.WaitWhile(() => _uiSource.isPlaying);
        }

        public void StopVoice()
        {
            _voiceSource.Stop();
        }

        public void StopUI()
        {
            _uiSource.Stop();
        }

        public void PlayUI(AudioClip clip, float volume = 1f)
        {
            if (_silenced || clip == null)
                return;

            _uiSource.PlayOneShot(clip, volume);
        }

        public void PlaySFX(AudioClip clip, float volume = 1f)
        {
            if (_silenced || clip == null)
                return;

            _sfxSource.PlayOneShot(clip, volume);
        }
    }
}
