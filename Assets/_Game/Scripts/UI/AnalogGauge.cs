using UnityEngine;
using ChernobylVR.Core;

namespace ChernobylVR.UI
{
    /// <summary>
    /// Steruje igłą analogowego wskaźnika na pulpicie oraz dedykowaną lampką alarmową.
    /// Każdy zegar reaguje wyłącznie na swój typ parametru.
    /// </summary>
    public class AnalogGauge : MonoBehaviour
    {
        public enum GaugeAxis
        {
            Z_OśWskazówkiPionowej = 0,
            Y_OśWskazówkiPoziomej = 1,
            X_OśBoczna = 2
        }

        [Header("Wskazówka")]
        [Tooltip("Transform wskazówki (obiekt, który fizycznie się obraca)")]
        [SerializeField] private Transform _needle;

        [Header("Oś obrotu tarczy zegara")]
        [Tooltip("Wybierz oś prostopadłą do tarczy zegara")]
        [SerializeField] private GaugeAxis _axis = GaugeAxis.Z_OśWskazówkiPionowej;

        [Header("Kąty igły")]
        [Tooltip("Kąt wskazówki przy wartości 0%")]
        [SerializeField] private float _minAngle = -120f;

        [Tooltip("Kąt wskazówki przy wartości 100%")]
        [SerializeField] private float _maxAngle = 120f;

        [Header("Typ wskaźnika")]
        [SerializeField] private GaugeType _type = GaugeType.CoreTemp;

        [Header("Lampka alarmowa (opcjonalna)")]
        [SerializeField] private Light _warningLight;

        [Header("Płynność")]
        [SerializeField] private float _smoothTime = 0.15f;

        [Header("Opcje")]
        [Tooltip("Odwróć kierunek obrotu igły jeśli kręci się w przeciwną stronę")]
        [SerializeField] private bool _invertAngle = false;

        [Header("Debug w Inspectorze (odczyt na żywo)")]
        [SerializeField] private float _currentValuePercent = 0f;
        [SerializeField] private float _currentAngleDebug = 0f;

        public enum GaugeType
        {
            CoreTemp,
            Power,
            CoolantPressure
        }

        private float _currentAngle;
        private float _targetAngle;
        private float _angleVelocity;
        private Quaternion _initialLocalRotation;
        private bool _isWarningActive;
        private float _baseWarningIntensity = 2.0f;

        void Awake()
        {
            if (_needle == null)
            {
                Transform child = transform.Find("Wskazowka");
                _needle = child != null ? child : transform;
            }

            _initialLocalRotation = _needle.localRotation;
            _currentAngle = _minAngle;
            _targetAngle = _minAngle;

            if (_warningLight != null)
            {
                _baseWarningIntensity = _warningLight.intensity > 0.1f ? _warningLight.intensity : 2.0f;
                _warningLight.enabled = false;
            }
        }

        void Start()
        {
            if (ReactorCore.Instance != null && ReactorCore.Instance.Parameters != null)
            {
                var p = ReactorCore.Instance.Parameters;
                switch (_type)
                {
                    case GaugeType.CoreTemp:
                        UpdateGauge(p.coreTemp / Mathf.Max(1f, p.coreTempMax));
                        break;
                    case GaugeType.Power:
                        UpdateGauge(p.power / Mathf.Max(1f, p.powerMax));
                        break;
                    case GaugeType.CoolantPressure:
                        UpdateGauge(p.coolantPressure / Mathf.Max(1f, p.coolantPressureMax));
                        break;
                }
                _currentAngle = _targetAngle;
            }
        }

        void OnEnable()
        {
            ReactorCore.OnCoreTempChanged += OnTempReceived;
            ReactorCore.OnPowerChanged += OnPowerReceived;
            ReactorCore.OnCoolantPressureChanged += OnPressureReceived;
            ReactorCore.OnCoreTempWarning += OnTempWarning;
            ReactorCore.OnPowerWarning += OnPowerWarning;
            ReactorCore.OnPressureWarning += OnPressureWarning;
        }

        void OnDisable()
        {
            ReactorCore.OnCoreTempChanged -= OnTempReceived;
            ReactorCore.OnPowerChanged -= OnPowerReceived;
            ReactorCore.OnCoolantPressureChanged -= OnPressureReceived;
            ReactorCore.OnCoreTempWarning -= OnTempWarning;
            ReactorCore.OnPowerWarning -= OnPowerWarning;
            ReactorCore.OnPressureWarning -= OnPressureWarning;
        }

        private void OnTempReceived(float val)
        {
            if (_type == GaugeType.CoreTemp) UpdateGauge(val);
        }

        private void OnPowerReceived(float val)
        {
            if (_type == GaugeType.Power) UpdateGauge(val);
        }

        private void OnPressureReceived(float val)
        {
            if (_type == GaugeType.CoolantPressure) UpdateGauge(val);
        }

        private void OnTempWarning(bool isWarning)
        {
            if (_type == GaugeType.CoreTemp) SetWarningState(isWarning);
        }

        private void OnPowerWarning(bool isWarning)
        {
            if (_type == GaugeType.Power) SetWarningState(isWarning);
        }

        private void OnPressureWarning(bool isWarning)
        {
            if (_type == GaugeType.CoolantPressure) SetWarningState(isWarning);
        }

        private void SetWarningState(bool isWarning)
        {
            _isWarningActive = isWarning;
            if (_warningLight != null && !isWarning)
            {
                _warningLight.enabled = false;
            }
        }

        void Update()
        {
            if (_warningLight != null && _isWarningActive)
            {
                bool pulseOn = Mathf.PingPong(Time.time * 5f, 1f) > 0.35f;
                _warningLight.enabled = pulseOn;
                _warningLight.intensity = _baseWarningIntensity;
            }

            if (_needle == null) return;

            _currentAngle = Mathf.SmoothDamp(
                _currentAngle, _targetAngle, ref _angleVelocity, _smoothTime);

            _currentAngleDebug = _currentAngle;

            Vector3 axisVec = Vector3.forward;
            switch (_axis)
            {
                case GaugeAxis.Z_OśWskazówkiPionowej: axisVec = Vector3.forward; break;
                case GaugeAxis.Y_OśWskazówkiPoziomej: axisVec = Vector3.up; break;
                case GaugeAxis.X_OśBoczna: axisVec = Vector3.right; break;
            }

            float angleToApply = _invertAngle ? -_currentAngle : _currentAngle;
            _needle.localRotation = _initialLocalRotation * Quaternion.AngleAxis(angleToApply, axisVec);
        }

        private void UpdateGauge(float normalizedValue)
        {
            _currentValuePercent = Mathf.Clamp01(normalizedValue) * 100f;
            _targetAngle = Mathf.Lerp(_minAngle, _maxAngle, Mathf.Clamp01(normalizedValue));
        }
    }
}
