using UnityEngine;
using ChernobylVR.Core;

namespace ChernobylVR.Audio
{
    /// <summary>
    /// Zarządza komunikatami radiowymi partii.
    /// Odtwarza kwestie reagując na stan reaktora i eventy gry.
    /// </summary>
    public class RadioManager : MonoBehaviour
    {
        [Header("Audio")]
        [SerializeField] private AudioSource _radioSource;

        [Header("Muzyka tła")]
        [SerializeField] private AudioSource _musicSource;
        [SerializeField] private AudioClip[] _propagandaMusic;

        [Header("Komunikaty — stan normalny")]
        [SerializeField] private AudioClip[] _normalMessages;

        [Header("Komunikaty — ostrzeżenie temperatura")]
        [SerializeField] private AudioClip[] _tempWarningMessages;

        [Header("Komunikaty — ostrzeżenie moc")]
        [SerializeField] private AudioClip[] _powerWarningMessages;

        [Header("Komunikat — AZ5 odblokowany")]
        [SerializeField] private AudioClip _az5UnlockMessage;

        [Header("Timing")]
        [SerializeField] private float _messageCooldown = 45f;

        private float _lastMessageTime = -999f;
        private bool _tempWarning = false;
        private bool _powerWarning = false;

        // =====================================================================

        void Start()
        {
            PlayRandomMusic();
        }

        void OnEnable()
        {
            ReactorCore.OnCoreTempWarning  += OnTempWarning;
            ReactorCore.OnPowerWarning     += OnPowerWarning;
        }

        void OnDisable()
        {
            ReactorCore.OnCoreTempWarning  -= OnTempWarning;
            ReactorCore.OnPowerWarning     -= OnPowerWarning;
        }

        void Update()
        {
            if (Time.time - _lastMessageTime < _messageCooldown) return;
            if (_radioSource != null && _radioSource.isPlaying) return;

            if (_tempWarning)        PlayRandom(_tempWarningMessages);
            else if (_powerWarning)  PlayRandom(_powerWarningMessages);
            else                     PlayRandom(_normalMessages);
        }

        // =====================================================================

        private void OnTempWarning(bool isWarning)  => _tempWarning = isWarning;
        private void OnPowerWarning(bool isWarning) => _powerWarning = isWarning;

        public void PlayAZ5UnlockMessage()
        {
            if (_az5UnlockMessage != null)
                PlayClip(_az5UnlockMessage);
        }

        private void PlayRandom(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0) return;
            var clip = clips[Random.Range(0, clips.Length)];
            PlayClip(clip);
        }

        private void PlayClip(AudioClip clip)
        {
            if (clip == null || _radioSource == null) return;
            _radioSource.clip = clip;
            _radioSource.Play();
            _lastMessageTime = Time.time;
        }

        private void PlayRandomMusic()
        {
            if (_musicSource == null || _propagandaMusic == null || _propagandaMusic.Length == 0) return;
            _musicSource.clip = _propagandaMusic[Random.Range(0, _propagandaMusic.Length)];
            _musicSource.loop = true;
            _musicSource.Play();
        }
    }
}
