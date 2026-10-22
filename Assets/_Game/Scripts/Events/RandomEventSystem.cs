using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ChernobylVR.Core;

namespace ChernobylVR.Events
{
    /// <summary>
    /// Baza systemu zdarzeń losowych.
    /// Co jakiś czas losuje jedno zdarzenie z listy i je aktywuje.
    /// Zdarzenie musi zostać rozwiązane przez gracza zanim pojawi się kolejne.
    /// </summary>
    public class RandomEventSystem : MonoBehaviour
    {
        [Header("Zdarzenia")]
        [Tooltip("Lista wszystkich możliwych zdarzeń losowych w scenie")]
        [SerializeField] private List<ReactorEvent> _possibleEvents = new();

        [Header("Timing")]
        [Tooltip("Minimalny czas między zdarzeniami (sekundy)")]
        [SerializeField] private float _minInterval = 30f;

        [Tooltip("Maksymalny czas między zdarzeniami (sekundy)")]
        [SerializeField] private float _maxInterval = 90f;

        [Tooltip("Opóźnienie pierwszego zdarzenia od startu gry")]
        [SerializeField] private float _firstEventDelay = 20f;

        private ReactorEvent _activeEvent;
        private bool _isRunning = false;

        // =====================================================================

        void OnEnable()  => GameFlowManager.Instance?.OnGameStarted.AddListener(StartSystem);
        void OnDisable() => GameFlowManager.Instance?.OnGameStarted.RemoveListener(StartSystem);

        private void StartSystem()
        {
            _isRunning = true;
            StartCoroutine(EventLoop());
        }

        private IEnumerator EventLoop()
        {
            yield return new WaitForSeconds(_firstEventDelay);

            while (_isRunning)
            {
                // Czekaj jeśli jest aktywne zdarzenie
                yield return new WaitUntil(() => _activeEvent == null);

                // Losowy czas do następnego zdarzenia
                float waitTime = UnityEngine.Random.Range(_minInterval, _maxInterval);
                yield return new WaitForSeconds(waitTime);

                TriggerRandomEvent();
            }
        }

        private void TriggerRandomEvent()
        {
            var available = _possibleEvents
                .Where(e => e != null && e.CanTrigger())
                .ToList();

            if (available.Count == 0)
            {
                Debug.Log("[RandomEvents] Brak dostępnych zdarzeń.");
                return;
            }

            _activeEvent = available[UnityEngine.Random.Range(0, available.Count)];
            _activeEvent.Activate(OnEventResolved);

            Debug.Log($"[RandomEvents] Zdarzenie aktywowane: {_activeEvent.name}");
        }

        private void OnEventResolved()
        {
            Debug.Log($"[RandomEvents] Zdarzenie rozwiązane: {_activeEvent?.name}");
            _activeEvent = null;
        }

        public void StopSystem() => _isRunning = false;
    }

    // =========================================================================

    /// <summary>
    /// Abstrakcyjna klasa bazowa dla każdego zdarzenia losowego.
    /// Dziedzicz po niej tworząc: WaterLeakEvent, SteamValveEvent itp.
    /// </summary>
    public abstract class ReactorEvent : MonoBehaviour
    {
        [Header("Bazowe ustawienia zdarzenia")]
        [Tooltip("Czy zdarzenie może się teraz aktywować?")]
        public bool isEnabled = true;

        [Tooltip("Efekty wizualne aktywne podczas zdarzenia")]
        [SerializeField] protected ParticleSystem _vfx;

        [Tooltip("Dźwięk zdarzenia")]
        [SerializeField] protected AudioSource _sfx;

        [Tooltip("Komunikat radiowy który się odtwarza przy zdarzeniu")]
        [SerializeField] protected AudioClip _radioMessage;

        protected Action _onResolved;

        /// <summary>Czy zdarzenie może teraz wystąpić?</summary>
        public virtual bool CanTrigger() => isEnabled && !gameObject.activeSelf;

        /// <summary>Aktywuj zdarzenie. Wywołaj onResolved() gdy gracz je rozwiąże.</summary>
        public virtual void Activate(Action onResolved)
        {
            _onResolved = onResolved;
            gameObject.SetActive(true);
            _vfx?.Play();
            _sfx?.Play();
        }

        /// <summary>Wywołaj gdy gracz rozwiąże zdarzenie.</summary>
        protected virtual void Resolve()
        {
            _vfx?.Stop();
            _sfx?.Stop();
            gameObject.SetActive(false);
            _onResolved?.Invoke();
        }
    }
}
