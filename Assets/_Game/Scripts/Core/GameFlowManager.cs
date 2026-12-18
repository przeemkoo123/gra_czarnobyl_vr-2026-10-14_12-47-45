using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using ChernobylVR.Audio;
using ChernobylVR.UI;

namespace ChernobylVR.Core
{
    /// <summary>
    /// Zarządza przepływem gry: start → procedura krokowa → odblokowanie AZ-5 → wygrana / eksplozja → plansza końcowa.
    /// </summary>
    public class GameFlowManager : MonoBehaviour
    {
        public static GameFlowManager Instance { get; private set; }

        [Header("Czas przetrwania wymagany do wygranej (sekundy)")]
        [SerializeField] private float _survivalTimeRequired = 150f; // 2.5 minuty

        [Header("Tryb testowy")]
        [Tooltip("Gdy włączone, zatrzymuje licznik czasu i wyłącza automatyczny koniec gry po przegranej")]
        [SerializeField] private bool _disableTimer = false;

        [Header("Opóźnienie intro przed startem reaktora (sekundy)")]
        [SerializeField] private float _introDelay = 0.5f;

        [Header("Zakończenie gry")]
        [SerializeField] private float _victoryBoardDelay = 0.8f;
        [SerializeField] private float _meltdownBoardDelay = 1.8f;

        [Header("Eventy Unity")]
        public UnityEvent OnGameStarted;
        public UnityEvent OnAZ5Unlocked;
        public UnityEvent OnVictory;
        public UnityEvent OnGameOver;

        private float _elapsedTime = 0f;
        private bool _countdownStarted = false;
        private bool _az5Unlocked = false;
        private bool _gameEnded = false;
        private GameState _state = GameState.Intro;

        public enum GameState { Intro, Running, Victory, GameOver }
        public GameState State => _state;
        public float ElapsedTime => _elapsedTime;
        public float SurvivalTimeRequired => _survivalTimeRequired;
        public float RemainingTime => Mathf.Max(0f, _survivalTimeRequired - _elapsedTime);
        public float SurvivalProgress => Mathf.Clamp01(_elapsedTime / Mathf.Max(1f, _survivalTimeRequired));
        public bool IsCountdownStarted => _countdownStarted;
        public bool IsAZ5Unlocked => _az5Unlocked;
        public bool IsGameEnded => _gameEnded;
        public bool IsTimerDisabled => _disableTimer;

        void Awake()
        {
            Instance = this;

            if (EndGameBoardUI.Instance == null && GetComponent<EndGameBoardUI>() == null)
            {
                gameObject.AddComponent<EndGameBoardUI>();
            }
        }

        void OnEnable()
        {
            ReactorCore.OnMeltdownWithCause += HandleMeltdownWithCause;
        }

        void OnDisable()
        {
            ReactorCore.OnMeltdownWithCause -= HandleMeltdownWithCause;
        }

        void Start()
        {
            if (_introDelay <= 0f)
            {
                StartGame();
            }
            else
            {
                _state = GameState.Intro;
                Invoke(nameof(StartGame), _introDelay);
            }
        }

        void Update()
        {
            // Szybki restart w trakcie testów tylko z Shift+R, albo samo R po końcu gry
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            {
                if (_gameEnded || Keyboard.current.leftShiftKey.isPressed)
                {
                    RestartGame();
                    return;
                }
            }

            if (_state != GameState.Running || _gameEnded || _disableTimer || !_countdownStarted) return;

            _elapsedTime += Time.deltaTime;

            if (!_az5Unlocked && _elapsedTime >= _survivalTimeRequired)
            {
                UnlockAZ5();
            }
        }

        private void StartGame()
        {
            _state = GameState.Running;
            ReactorCore.Instance?.StartReactor();

            // Jeśli brak menedżera procedury w scenie, odliczanie startuje od razu
            if (ReactorProcedureManager.Instance == null)
            {
                _countdownStarted = true;
            }

            OnGameStarted?.Invoke();
            Debug.Log("[GameFlow] Gra rozpoczęta — reaktor uruchomiony.");
        }

        /// <summary>
        /// Rozpoczyna odliczanie głównego zegara testu (po ukończeniu rozruchu chłodzenia w Kroku 1).
        /// </summary>
        public void StartCountdownTimer()
        {
            if (_countdownStarted) return;
            _countdownStarted = true;
            Debug.Log("[GameFlow] Rozpoczęto odliczanie czasu testu!");
        }

        private void UnlockAZ5()
        {
            _az5Unlocked = true;
            OnAZ5Unlocked?.Invoke();
            Debug.Log("[GameFlow] AZ-5 odblokowany! Gracz może zakończyć test.");
        }

        /// <summary>Wywołaj gdy gracz wciśnie fizyczny przycisk AZ-5.</summary>
        public void OnAZ5ButtonPressed()
        {
            if (_gameEnded) return;

            if (!_az5Unlocked)
            {
                ReactorProcedureManager.Instance?.NotifyEarlyAZ5Press();
                ReactorAudioFeedback.Instance?.PlayErrorBuzz();
                Debug.LogWarning("[GameFlow] Przycisk AZ-5 jest jeszcze zablokowany! Wykonaj procedurę do końca czasu.");
                return;
            }

            TriggerVictory(byAZ5: true);
        }

        /// <summary>Wywołaj przy automatycznym bezpiecznym wygaszeniu po końcu odliczania.</summary>
        public void TriggerAutoVictory()
        {
            if (_gameEnded) return;
            TriggerVictory(byAZ5: false);
        }

        private void TriggerVictory(bool byAZ5)
        {
            if (_gameEnded) return;

            Debug.Log("[GameFlow] ZWYCIĘSTWO! Test reaktora zakończony sukcesem.");
            _gameEnded = true;
            _state = GameState.Victory;
            ReactorCore.Instance?.StopReactor();
            OnVictory?.Invoke();

            ReactorAudioFeedback.Instance?.PlayVictoryFanfare();

            ChernobylVR.Narrative.NeedlePrinter.Instance?.PrintMessage(
                "PILNY TELEGRAM Z MOSKWY:\nZMIANA ZAKOŃCZONA SUKCESEM!\nPartia jest dumna z towarzysza. Promieniowanie: 3.6 R/h.");

            StartCoroutine(VictorySequence(byAZ5));
        }

        private IEnumerator VictorySequence(bool byAZ5)
        {
            yield return new WaitForSeconds(_victoryBoardDelay);
            EndGameBoardUI.Instance?.ShowVictory(byAZ5);
        }

        private void HandleMeltdownWithCause(string cause)
        {
            if (_gameEnded || _disableTimer) return;

            _gameEnded = true;
            _state = GameState.GameOver;
            OnGameOver?.Invoke();
            Debug.Log("[GameFlow] GAME OVER — eksplozja rdzenia: " + cause);

            ReactorAudioFeedback.Instance?.PlayExplosionSequence();
            StartCoroutine(MeltdownSequence(cause));
        }

        private IEnumerator MeltdownSequence(string cause)
        {
            yield return new WaitForSeconds(_meltdownBoardDelay);
            EndGameBoardUI.Instance?.ShowMeltdown(cause);
        }

        public void ForceUnlockAZ5ForTest()
        {
            _countdownStarted = true;
            _elapsedTime = _survivalTimeRequired;
            if (!_az5Unlocked) UnlockAZ5();
        }

        public void RestartGame()
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        }

        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
