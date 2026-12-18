using System;
using UnityEngine;
using TMPro;
using ChernobylVR.Core;

namespace ChernobylVR.UI
{
    /// <summary>
    /// Wyświetla czas przetrwania / odliczanie nad centralnym oknem sterowni.
    /// </summary>
    public class SurvivalTimerUI : MonoBehaviour
    {
        [Header("Komponenty Tekstowe")]
        [SerializeField] private TMP_Text _timerText;
        [SerializeField] private TMP_Text _statusText;

        [Header("Opcje Odliczania")]
        [SerializeField] private bool _countDown = true;
        [SerializeField] private string _timePrefix = "CZAS TESTU: ";

        [Header("Kolorystyka")]
        [SerializeField] private Color _normalColor = new Color(0.2f, 1f, 0.4f, 1f);
        [SerializeField] private Color _warningColor = new Color(1f, 0.7f, 0.1f, 1f);
        [SerializeField] private Color _unlockedColor = new Color(1f, 0.2f, 0.2f, 1f);
        [SerializeField] private Color _victoryColor = new Color(0.3f, 0.85f, 1f, 1f);

        [Header("Sygnał dźwiękowy (opcjonalny)")]
        [SerializeField] private AudioSource _unlockedSound;

        [Header("Orientacja w przestrzeni VR")]
        [SerializeField] private bool _facePlayer = false;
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
                    lookDir.y = 0f;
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
                    _timerText.text = "ZMIANA ZAKOŃCZONA SUKCESEM!";
                    if (_statusText != null)
                    {
                        _statusText.color = _victoryColor;
                        _statusText.text = "ORDER PRZODOWNIKA PRACY PRZYZNANY!";
                    }
                    break;

                case GameFlowManager.GameState.GameOver:
                    _timerText.color = Color.red;
                    _timerText.text = "!!! MELTDOWN / EKSPLOZJA !!!";
                    if (_statusText != null)
                    {
                        _statusText.color = Color.red;
                        _statusText.text = "AWARIA KATASTROFALNA — GAME OVER";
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
                return;
            }

            if (!flow.IsCountdownStarted)
            {
                _timerText.color = _warningColor;
                _timerText.text = "SAMOUCZEK: POZNAJ PULPIT";
                if (_statusText != null)
                {
                    _statusText.color = _warningColor;
                    _statusText.text = "WYKONUJ POLECENIA NA LEWYM MONITORZE";
                }
                return;
            }

            float displaySeconds = _countDown ? flow.RemainingTime : flow.ElapsedTime;
            TimeSpan timeSpan = TimeSpan.FromSeconds(Mathf.Max(0f, displaySeconds));
            string timeFormatted = string.Format("{0:D2}:{1:D2}", timeSpan.Minutes, timeSpan.Seconds);

            if (flow.IsAZ5Unlocked)
            {
                bool flashOn = Mathf.PingPong(Time.time * 3f, 1f) > 0.35f;
                _timerText.color = flashOn ? _unlockedColor : new Color(_unlockedColor.r, _unlockedColor.g, _unlockedColor.b, 0.25f);
                _timerText.text = "AZ-5 ODBLOKOWANY! WCIŚNIJ CZERWONY PRZYCISK!";

                if (_statusText != null)
                {
                    _statusText.color = _unlockedColor;
                    _statusText.text = "ZAKOŃCZ TEST PRZYCISKIEM AZ-5";
                }

                if (!_soundPlayed && _unlockedSound != null)
                {
                    _soundPlayed = true;
                    _unlockedSound.Play();
                }
            }
            else
            {
                _timerText.color = (_countDown && flow.RemainingTime <= 30f) ? _warningColor : _normalColor;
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
