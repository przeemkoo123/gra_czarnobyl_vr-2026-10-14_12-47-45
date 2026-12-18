using UnityEngine;
using HurricaneVR.Framework.Components;
using ChernobylVR.Core;

namespace ChernobylVR.Interactions
{
    /// <summary>
    /// Przycisk awaryjnego upustu pary na pulpicie sterowni.
    /// Obniża ciśnienie chłodziwa w ReactorCore z krótkim czasem odnowienia (cooldown).
    /// </summary>
    public class PressureReliefButton : MonoBehaviour
    {
        [Header("Parametry upustu pary")]
        [Tooltip("O ile MPa spada ciśnienie po jednym wciśnięciu")]
        [SerializeField] private float _pressureDrop = 4.5f;

        [Tooltip("Czas odnowienia przycisku (sekundy)")]
        [SerializeField] private float _cooldownSeconds = 6f;

        [Header("Feedback")]
        [Tooltip("Lampka sygnalizująca gotowość zaworu upustowego")]
        [SerializeField] private Light _readyLight;

        [SerializeField] private AudioSource _steamSound;
        [SerializeField] private ParticleSystem _steamVfx;

        private HVRPhysicsButton _button;
        private float _cooldownRemaining = 0f;

        public bool IsReady => _cooldownRemaining <= 0f;
        public float CooldownRemaining => _cooldownRemaining;

        private void Awake()
        {
            _button = GetComponentInChildren<HVRPhysicsButton>(true);
            if (_button != null)
            {
                _button.ButtonDown.AddListener(OnPhysicsButtonDown);
            }

            UpdateReadyLight();
        }

        private void Update()
        {
            if (_cooldownRemaining <= 0f) return;

            _cooldownRemaining = Mathf.Max(0f, _cooldownRemaining - Time.deltaTime);
            if (_cooldownRemaining <= 0f)
            {
                UpdateReadyLight();
            }
        }

        private void OnPhysicsButtonDown(HVRPhysicsButton _)
        {
            TriggerPressureRelief();
        }

        /// <summary>
        /// Wyzwala awaryjny upust pary jeśli przycisk nie jest na cooldownie.
        /// </summary>
        public void TriggerPressureRelief()
        {
            if (!IsReady)
            {
                Debug.Log($"[PressureReliefButton] Upust pary ładuje się jeszcze {_cooldownRemaining:F1} s.");
                return;
            }

            if (ReactorCore.Instance == null || !ReactorCore.Instance.IsRunning) return;

            ReactorCore.Instance.ReleasePressure(_pressureDrop);
            _cooldownRemaining = _cooldownSeconds;
            UpdateReadyLight();

            if (_steamSound != null) _steamSound.Play();
            if (_steamVfx != null) _steamVfx.Play();
        }

        private void UpdateReadyLight()
        {
            if (_readyLight != null)
            {
                _readyLight.enabled = IsReady;
            }
        }

        private void OnDestroy()
        {
            if (_button != null)
            {
                _button.ButtonDown.RemoveListener(OnPhysicsButtonDown);
            }
        }
    }
}
