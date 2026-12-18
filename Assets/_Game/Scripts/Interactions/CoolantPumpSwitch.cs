using UnityEngine;
using HurricaneVR.Framework.Components;
using ChernobylVR.Core;

namespace ChernobylVR.Interactions
{
    /// <summary>
    /// Przełącznik hebelkowy sterujący pojedynczą pompą chłodzącą (Indeks 0 lub 1).
    /// Obsługuje zarówno fizyczne przesunięcie ręką w VR, jak i kliknięcie z DesktopControlInteractor.
    /// Gdy pompa ulegnie awarii (IsTripped), należy ją wyłączyć i włączyć ponownie.
    /// </summary>
    [RequireComponent(typeof(HVRRotationTracker))]
    public class CoolantPumpSwitch : MonoBehaviour
    {
        [Header("Konfiguracja pompy")]
        [SerializeField] private int _pumpIndex = 0;

        [Tooltip("Czy pompa jest włączona na starcie gry?")]
        [SerializeField] private bool _startsOn = true;

        [Tooltip("Czy górny/dodatni kąt = pompa włączona?")]
        [SerializeField] private bool _upIsOn = true;

        [SerializeField] private AudioSource _switchSound;
        [SerializeField] private Light _indicatorLight;

        private HVRRotationTracker _tracker;
        private HVRPhysicsDial _dial;
        private bool _isOn;
        private float _toggleTimer;
        private float _toggleAngularVel;

        public int PumpIndex => _pumpIndex;
        public bool IsOn => _isOn;
        public bool IsTripped => ReactorCore.Instance != null && ReactorCore.Instance.IsPumpTripped(_pumpIndex);

        void Awake()
        {
            _tracker = GetComponent<HVRRotationTracker>();
            _dial = GetComponent<HVRPhysicsDial>();
            _tracker.AngleChanged.AddListener(OnAngleChanged);
        }

        void Start()
        {
            _isOn = _startsOn;
            ReactorCore.Instance?.SetPumpState(_pumpIndex, _isOn);
            UpdateIndicatorLight();
        }

        void Update()
        {
            UpdateDesktopToggleMotion();
            UpdateIndicatorLight();
        }

        private void OnAngleChanged(float clampedAngle, float delta)
        {
            float signedAngle = clampedAngle > 180f ? clampedAngle - 360f : clampedAngle;

            // Histereza +-15 stopni wokół środka zapobiega przypadkowemu przeskoczeniu przy starcie
            if (signedAngle > 15f)
            {
                ApplySwitchState(_upIsOn);
            }
            else if (signedAngle < -15f)
            {
                ApplySwitchState(!_upIsOn);
            }
        }

        /// <summary>
        /// Przełącza stan pompy bezpośrednio (np. kliknięcie myszą / E na PC).
        /// </summary>
        public void ToggleFromDesktop()
        {
            bool targetOn = !_isOn;
            ApplySwitchState(targetOn);

            if (_dial != null)
            {
                bool movePositive = _upIsOn ? targetOn : !targetOn;
                _toggleAngularVel = movePositive ? 12f : -12f;
                _toggleTimer = 0.24f;
            }
        }

        private void UpdateDesktopToggleMotion()
        {
            if (_toggleTimer <= 0f || _dial == null) return;

            _toggleTimer -= Time.deltaTime;
            if (_toggleTimer <= 0f)
            {
                _dial.TargetAngularVelocity = 0f;
                if (_dial.Joint != null) _dial.Joint.targetAngularVelocity = Vector3.zero;
                if (_dial.Rigidbody != null) _dial.Rigidbody.angularVelocity = Vector3.zero;
            }
            else
            {
                _dial.TargetAngularVelocity = _toggleAngularVel;
            }
        }

        private void ApplySwitchState(bool newState)
        {
            if (newState == _isOn) return;

            _isOn = newState;
            ReactorCore.Instance?.SetPumpState(_pumpIndex, _isOn);

            if (_switchSound != null) _switchSound.Play();
            UpdateIndicatorLight();

            Debug.Log($"[PumpSwitch] Pompa {_pumpIndex + 1}: {(_isOn ? "WŁĄCZONA" : "WYŁĄCZONA")}");
        }

        private void UpdateIndicatorLight()
        {
            if (_indicatorLight == null) return;

            if (IsTripped)
            {
                bool blink = Mathf.PingPong(Time.time * 6f, 1f) > 0.4f;
                _indicatorLight.enabled = blink;
                _indicatorLight.color = new Color(1f, 0.25f, 0.08f);
                _indicatorLight.intensity = 2.0f;
            }
            else if (_isOn)
            {
                _indicatorLight.enabled = true;
                _indicatorLight.color = new Color(0.2f, 1f, 0.35f);
                _indicatorLight.intensity = 1.4f;
            }
            else
            {
                _indicatorLight.enabled = true;
                _indicatorLight.color = new Color(0.85f, 0.18f, 0.15f);
                _indicatorLight.intensity = 0.45f;
            }
        }

        void OnDestroy()
        {
            if (_tracker != null)
                _tracker.AngleChanged.RemoveListener(OnAngleChanged);
        }
    }
}
