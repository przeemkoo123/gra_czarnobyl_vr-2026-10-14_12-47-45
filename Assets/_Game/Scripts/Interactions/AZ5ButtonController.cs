using UnityEngine;
using HurricaneVR.Framework.Components;
using ChernobylVR.Core;

namespace ChernobylVR.Interactions
{
    /// <summary>
    /// Kontroler czerwonego przycisku awaryjnego wygaszenia reaktora AZ-5.
    /// Obsługuje lampkę stanu (zablokowany = przygaszony bursztyn, odblokowany = pulsująca czerwień)
    /// oraz wywołuje procedurę zakończenia zmiany w GameFlowManager.
    /// </summary>
    public class AZ5ButtonController : MonoBehaviour
    {
        [SerializeField] private Light _statusLight;
        [SerializeField] private AudioSource _pressedAudio;

        private HVRPhysicsButton _button;
        private float _lastPressTime = -10f;

        private void Awake()
        {
            _button = GetComponentInChildren<HVRPhysicsButton>(true);
            if (_button != null)
            {
                _button.ButtonDown.AddListener(OnPhysicsButtonDown);
            }
        }

        private void Update()
        {
            if (_statusLight == null || GameFlowManager.Instance == null) return;

            var flow = GameFlowManager.Instance;
            if (flow.IsGameEnded)
            {
                _statusLight.enabled = false;
                return;
            }

            if (flow.IsAZ5Unlocked)
            {
                bool flash = Mathf.PingPong(Time.time * 4.5f, 1f) > 0.35f;
                _statusLight.enabled = flash;
                _statusLight.color = new Color(1f, 0.15f, 0.1f);
                _statusLight.intensity = 2.4f;
            }
            else
            {
                _statusLight.enabled = true;
                _statusLight.color = new Color(1f, 0.55f, 0.15f);
                _statusLight.intensity = 0.35f;
            }
        }

        private void OnPhysicsButtonDown(HVRPhysicsButton _)
        {
            // Krótki debounce na odbicie fizyczne sprężyny przycisku
            if (Time.time - _lastPressTime < 0.45f) return;
            _lastPressTime = Time.time;

            if (_pressedAudio != null) _pressedAudio.Play();
            GameFlowManager.Instance?.OnAZ5ButtonPressed();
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
