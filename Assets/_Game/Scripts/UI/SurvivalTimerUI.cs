using System;
using UnityEngine;
using TMPro;
using ChernobylVR.Core;

namespace ChernobylVR.UI
{
    /// <summary>
    /// Wyświetla czas przetrwania / odliczanie do odblokowania procedury awaryjnej AZ-5.
    /// Działa zarówno z 3D TextMeshPro w przestrzeni świata (World Space),
    /// jak i z Canvas UI (TextMeshProUGUI).
    /// </summary>
    public class SurvivalTimerUI : MonoBehaviour
    {
        [Header("Komponenty Tekstowe")]
        [Tooltip("Główny tekst licznika (np. 03:45). Jeśli puste, pobierze TMP_Text z tego obiektu")]
        [SerializeField] private TMP_Text _timerText;

        [Tooltip("Opcjonalny dodatkowy tekst statusu pod licznikiem (np. 'TEST W TOKU')")]
        [SerializeField] private TMP_Text _statusText;

        [Header("Opcje Odliczania")]
        [Tooltip("Czy odliczać czas w dół do 00:00 (true) czy od 00:00 w górę (false)?")]
        [SerializeField] private bool _countDown = true;

        [Tooltip("Prefiks przed czasem (np. 'CZAS TESTU: ')")]
        [SerializeField] private string _timePrefix = "CZAS DO AZ-5: ";

        [Header("Kolorystyka w stylu radzieckich wyświetlaczy VFD / LED")]
        [SerializeField] private Color _normalColor = new Color(0.2f, 1f, 0.4f, 1f);     // Radziecki zielony fosfor
        [SerializeField] private Color _warningColor = new Color(1f, 0.7f, 0.1f, 1f);    // Bursztynowy / pomarańczowy
        [SerializeField] private Color _unlockedColor = new Color(1f, 0.2f, 0.2f, 1f);   // Pulsujący czerwony alarm
        [SerializeField] private Color _victoryColor = new Color(0.3f, 0.8f, 1f, 1f);    // Błękitny sukces

        [Header("Sygnał dźwiękowy (opcjonalny)")]
        [Tooltip("Dźwięk odtworzony w momencie odblokowania przycisku AZ-5")]
        [SerializeField] private AudioSource _unlockedSound;

        [Header("Orientacja w przestrzeni VR")]
        [Tooltip("Gdy włączone: napis zawsze płynnie obraca się w stronę oczu gracza (tylko w osi Y, bez kołysania na boki)")]
        [SerializeField] private bool _facePlayer = false;

        [Tooltip("Odwróć o 180° jeśli napis jest tyłem")]
        [SerializeField] private bool _flip180 = false;

        private bool _soundPlayed = false;
        private Camera _cachedCam;

        void Awake()
        {
            if (_timerText == null)
            {
                _timerText = GetComponent<TMP_Text>();
            }

            _cachedCam = Camera.main;
        }

        void LateUpdate()
        {
            if (_facePlayer)
            {
                if (_cachedCam == null) _cachedCam = Camera.main;
                if (_cachedCam != null)
                {
                    Vector3 lookDir = transform.position - _cachedCam.transform.position;
                    lookDir.y = 0f; // Blokujemy oś Y, aby napis nie przechylał się przy ruchach głową góra/dół ani przy tilt/roll
                    if (lookDir.sqrMagnitude > 0.001f)
                    {
                        if (_flip180) lookDir = -lookDir;
                        transform.rotation = Quaternion.LookRotation(lookDir);
                    }
                }
            }
        }

        void Update()
        {
            if (GameFlowManager.Instance == null || _timerText == null) return;

            var flow = GameFlowManager.Instance;

            switch (flow.State)
            {
                case GameFlowManager.GameState.Intro:
                    _timerText.color = _warningColor;
                    _timerText.text = "PRZYGOTOWANIE DO TESTU...";
                    if (_statusText != null) _statusText.text = "OCZEKIWANIE NA ROZKAZ";
                    break;

                case GameFlowManager.GameState.Running:
                    UpdateRunningTimer(flow);
                    break;

                case GameFlowManager.GameState.Victory:
                    _timerText.color = _victoryColor;
                    _timerText.text = "ZMIANA ZAKOŃCZONA!\nMOSKWA JEST DUMNA";
                    if (_statusText != null)
                    {
                        _statusText.color = _victoryColor;
                        _statusText.text = "DEPUTAT NA MLEKO PRZYZNANY. DO JUTRA O 6:00!";
                    }
                    break;

                case GameFlowManager.GameState.GameOver:
                    _timerText.color = Color.red;
                    _timerText.text = "!!! MELTDOWN !!!";
                    if (_statusText != null)
                    {
                        _statusText.color = Color.red;
                        _statusText.text = "EKSPLOZJA RDZENIA — GAME OVER";
                    }
                    break;
            }
        }

        private void UpdateRunningTimer(GameFlowManager flow)
        {
            if (flow.IsTimerDisabled)
            {
                _timerText.color = _normalColor;
                _timerText.text = "TRYB TESTOWY";

                if (_statusText != null)
                {
                    _statusText.color = _normalColor;
                    _statusText.text = "LICZNIK WYŁĄCZONY";
                }
                return;
            }

            float displaySeconds = _countDown ? flow.RemainingTime : flow.ElapsedTime;
            TimeSpan timeSpan = TimeSpan.FromSeconds(Mathf.Max(0f, displaySeconds));
            string timeFormatted = string.Format("{0:D2}:{1:D2}", timeSpan.Minutes, timeSpan.Seconds);

            if (flow.IsAZ5Unlocked)
            {
                // Efekt pulsowania / migania tekstu po odblokowaniu AZ-5
                bool flashOn = Mathf.PingPong(Time.time * 3f, 1f) > 0.4f;
                _timerText.color = flashOn ? _unlockedColor : new Color(_unlockedColor.r, _unlockedColor.g, _unlockedColor.b, 0.2f);
                _timerText.text = "AZ-5 ODBLOKOWANY!";

                if (_statusText != null)
                {
                    _statusText.color = _unlockedColor;
                    _statusText.text = "WCIŚNIJ CZERWONY PRZYCISK AZ-5!";
                }

                if (!_soundPlayed && _unlockedSound != null)
                {
                    _soundPlayed = true;
                    _unlockedSound.Play();
                }
            }
            else
            {
                // Normalne odliczanie
                // Jeśli zostało poniżej 30 sekund — zmień kolor na bursztynowy ostrzegawczy
                if (_countDown && flow.RemainingTime <= 30f)
                {
                    _timerText.color = _warningColor;
                }
                else
                {
                    _timerText.color = _normalColor;
                }

                _timerText.text = $"{_timePrefix}{timeFormatted}";

                if (_statusText != null)
                {
                    _statusText.color = _timerText.color;
                    int percent = Mathf.RoundToInt(flow.SurvivalProgress * 100f);
                    _statusText.text = $"POSTĘP TESTU: {percent}%";
                }
            }
        }
    }
}
