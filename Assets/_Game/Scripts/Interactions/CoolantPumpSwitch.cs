using UnityEngine;
using HurricaneVR.Framework.Components;
using ChernobylVR.Core;

namespace ChernobylVR.Interactions
{
    /// <summary>
    /// Przełącznik hebelkowy sterujący pojedynczą pompą chłodzącą.
    /// W HurricaneVR kąt lub krok przełącznika jest śledzony przez HVRRotationTracker.
    /// </summary>
    [RequireComponent(typeof(HVRRotationTracker))]
    public class CoolantPumpSwitch : MonoBehaviour
    {
        [Header("Numer pompy (0-7)")]
        [SerializeField] private int _pumpIndex = 0;

        [Tooltip("Czy stan górny/kolejny = pompa włączona?")]
        [SerializeField] private bool _upIsOn = true;

        [SerializeField] private AudioSource _switchSound;
        [SerializeField] private Light _indicatorLight; // zielona lampka na panelu

        private HVRRotationTracker _tracker;
        private bool _isOn = true;

        void Awake()
        {
            _tracker = GetComponent<HVRRotationTracker>();
            _tracker.AngleChanged.AddListener(OnAngleChanged);
        }

        private void OnAngleChanged(float angle, float delta)
        {
            float maxAngle = _tracker.MaximumAngle > 0 ? _tracker.MaximumAngle : 60f;
            bool isUp = angle > (maxAngle * 0.5f);
            bool newState = _upIsOn ? isUp : !isUp;

            if (newState == _isOn) return;

            _isOn = newState;
            ReactorCore.Instance?.TogglePump(_isOn);

            if (_switchSound != null) _switchSound.Play();
            if (_indicatorLight != null) _indicatorLight.enabled = _isOn;

            Debug.Log($"[PumpSwitch] Pompa {_pumpIndex}: {(_isOn ? "WŁĄCZONA" : "WYŁĄCZONA")}");
        }

        void OnDestroy()
        {
            if (_tracker != null)
                _tracker.AngleChanged.RemoveListener(OnAngleChanged);
        }
    }
}
