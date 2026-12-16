using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using ChernobylVR.UI;

namespace ChernobylVR.Core
{
    /// <summary>
    /// Zarządza przepływem gry: start → rozgrywka → odblokowanie AZ-5 → win/lose.
    /// Jeden egzemplarz na scenie.
    /// </summary>
    public class GameFlowManager : MonoBehaviour
    {
        public static GameFlowManager Instance { get; private set; }

        [Header("Czas przetrwania wymagany do wygranej (sekundy)")]
        [SerializeField] private float _survivalTimeRequired = 240f; // 4 minuty

        [Header("Tryb testowy")]
        [Tooltip("Gdy włączone, zatrzymuje licznik czasu i wyłącza automatyczny koniec gry po przegranej")]
        [SerializeField] private bool _disableTimer = true;

        [Header("Opóźnienie intro przed startem reaktora (sekundy)")]
        [Tooltip("Ustaw 0 na czas testów, żeby reaktor działał od razu")]
        [SerializeField] private float _introDelay = 0f;

        [Header("Zakończenie gry — Ściemnienie ekranu (Fade to Black)")]
        [Tooltip("Po ilu sekundach od wciśnięcia AZ-5 ekran zaczyna ciemnieć")]
        [SerializeField] private float _victoryFadeDelay = 6f;

        [Tooltip("Czas trwania ściemnienia ekranu (sekundy)")]
        [SerializeField] private float _fadeDuration = 3f;

        [Header("Eventy Unity (podpinasz w Inspectorze)")]
        public UnityEvent OnGameStarted;
        public UnityEvent OnAZ5Unlocked;
        public UnityEvent OnVictory;
        public UnityEvent OnGameOver;

        // Stan gry
        private float   _elapsedTime   = 0f;
        private bool    _az5Unlocked   = false;
        private bool    _gameEnded     = false;
        private GameState _state       = GameState.Intro;

        public enum GameState { Intro, Running, Victory, GameOver }
        public GameState State => _state;
        public float ElapsedTime => _elapsedTime;
        public float SurvivalTimeRequired => _survivalTimeRequired;
        public float RemainingTime => Mathf.Max(0f, _survivalTimeRequired - _elapsedTime);
        public float SurvivalProgress => Mathf.Clamp01(_elapsedTime / _survivalTimeRequired);
        public bool IsAZ5Unlocked => _az5Unlocked;
        public bool IsGameEnded => _gameEnded;
        public bool IsTimerDisabled => _disableTimer;

        void Awake()
        {
            Instance = this;

            if (VRScreenFader.Instance == null && GetComponent<VRScreenFader>() == null)
            {
                gameObject.AddComponent<VRScreenFader>();
            }
        }

        void OnEnable()  => ReactorCore.OnMeltdown += HandleMeltdown;
        void OnDisable() => ReactorCore.OnMeltdown -= HandleMeltdown;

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
            // Szybki restart klawiszem R podczas testów PCVR (nowy Input System)
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            {
                RestartGame();
            }

            // Możliwość restartu z kontrolera VR po zakończeniu gry
            if (_gameEnded && HurricaneVR.Framework.ControllerInput.HVRInputManager.Instance != null)
            {
                var input = HurricaneVR.Framework.ControllerInput.HVRInputManager.Instance;
                if ((input.RightController != null && (input.RightController.PrimaryButton || input.RightController.Trigger > 0.8f)) ||
                    (input.LeftController != null && (input.LeftController.PrimaryButton || input.LeftController.Trigger > 0.8f)))
                {
                    RestartGame();
                }
            }

            if (_state != GameState.Running || _gameEnded || _disableTimer) return;

            _elapsedTime += Time.deltaTime;

            if (!_az5Unlocked && _elapsedTime >= _survivalTimeRequired)
                UnlockAZ5();
        }

        private void StartGame()
        {
            _state = GameState.Running;
            ReactorCore.Instance?.StartReactor();
            OnGameStarted?.Invoke();
            Debug.Log("[GameFlow] Gra rozpoczęta — reaktor uruchomiony.");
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

            // Zabezpieczenie: przycisk reaguje dopiero po zakończeniu odliczania (odblokowaniu AZ-5)
            if (!_az5Unlocked)
            {
                Debug.LogWarning("[GameFlow] Przycisk AZ-5 jest jeszcze zablokowany! Przetrwaj do końca czasu testu.");
                return;
            }

            Debug.Log("[GameFlow] WCIŚNIĘTO PRZYCISK AZ-5 — TEST ZALICZONY! ZWYCIĘSTWO!");
            _gameEnded = true;
            _state = GameState.Victory;
            ReactorCore.Instance?.StopReactor();
            OnVictory?.Invoke();

            ChernobylVR.Narrative.NeedlePrinter.Instance?.PrintMessage(
                "PILNY TELEGRAM Z MOSKWY:\nZMIANA ZAKOŃCZONA SUKCESEM!\nPartia jest dumna z towarzysza. Promieniowanie w normie: 3.6 R/h (ani dobrze, ani źle).\nDeputat na mleko i Order Przodownika Pracy zatwierdzone.\nDo zobaczenia jutro o 6:00 rano!");

            StartCoroutine(VictorySequence());
        }

        private IEnumerator VictorySequence()
        {
            yield return new WaitForSeconds(_victoryFadeDelay);

            string endMessage = "*** KATASTROFA ODDALONA ***\n\n" +
                                "Reaktor nr 4 został bezpiecznie wygaszony.\n" +
                                "Moskwa dziękuje za wzorową służbę!\n\n" +
                                "Do zobaczenia jutro o 6:00 rano, Towarzyszu.\n\n" +
                                "[Wciśnij spust kontrolera VR lub klawisz 'R', aby zagrać ponownie]";

            VRScreenFader.Instance?.FadeToBlack(_fadeDuration, endMessage);
        }

        private void HandleMeltdown()
        {
            if (_gameEnded || _disableTimer) return;
            _gameEnded = true;
            _state = GameState.GameOver;
            OnGameOver?.Invoke();
            Debug.Log("[GameFlow] GAME OVER — stopienie rdzenia.");

            StartCoroutine(MeltdownSequence());
        }

        private IEnumerator MeltdownSequence()
        {
            yield return new WaitForSeconds(1.5f);

            string endMessage = "!!! AWARIA KATASTROFALNA !!!\n\n" +
                                "Rdzeń reaktora uległ stopieniu i eksplodował.\n" +
                                "Promieniowanie: 15 000 R/h.\n\n" +
                                "GAME OVER\n\n" +
                                "[Wciśnij spust kontrolera VR lub klawisz 'R', aby spróbować ponownie]";

            VRScreenFader.Instance?.FadeToBlack(2.0f, endMessage);
        }

        public void RestartGame()
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        }
    }
}
