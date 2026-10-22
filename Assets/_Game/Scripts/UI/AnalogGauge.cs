using UnityEngine;
using ChernobylVR.Core;

namespace ChernobylVR.UI
{
    /// <summary>
    /// Steruje igłą analogowego wskaźnika na pulpicie.
    /// Obraca wskazówkę wokół wybranej osi lokalnej.
    /// </summary>
    public class AnalogGauge : MonoBehaviour
    {
        public enum GaugeAxis
        {
            Z_OśWskazówkiPionowej = 0,  // Standardowa tarcza na pionowej ścianie / tablicy
            Y_OśWskazówkiPoziomej = 1,  // Tarcza leżąca płasko na blacie biurka
            X_OśBoczna = 2              // Tarcza skierowana w bok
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
        }

        void Start()
        {
            if (ReactorCore.Instance != null && ReactorCore.Instance.Parameters != null)
            {
                var p = ReactorCore.Instance.Parameters;
                switch (_type)
                {
                    case GaugeType.CoreTemp:
                        UpdateGauge(p.coreTemp / p.coreTempMax);
                        break;
                    case GaugeType.Power:
                        UpdateGauge(p.power / p.powerMax);
                        break;
                    case GaugeType.CoolantPressure:
                        UpdateGauge(p.coolantPressure / p.coolantPressureMax);
                        break;
                }
                _currentAngle = _targetAngle;
            }
        }

        void OnEnable()
        {
            ReactorCore.OnCoreTempChanged        += OnTempReceived;
            ReactorCore.OnPowerChanged           += OnPowerReceived;
            ReactorCore.OnCoolantPressureChanged += OnPressureReceived;
            ReactorCore.OnCoreTempWarning        += UpdateWarningLight;
            ReactorCore.OnPowerWarning           += UpdateWarningLight;
            ReactorCore.OnPressureWarning        += UpdateWarningLight;
        }

        void OnDisable()
        {
            ReactorCore.OnCoreTempChanged        -= OnTempReceived;
            ReactorCore.OnPowerChanged           -= OnPowerReceived;
            ReactorCore.OnCoolantPressureChanged -= OnPressureReceived;
            ReactorCore.OnCoreTempWarning        -= UpdateWarningLight;
            ReactorCore.OnPowerWarning           -= UpdateWarningLight;
            ReactorCore.OnPressureWarning        -= UpdateWarningLight;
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

        void Update()
        {
            if (_needle == null) return;

            _currentAngle = Mathf.SmoothDamp(
                _currentAngle, _targetAngle, ref _angleVelocity, _smoothTime);

            _currentAngleDebug = _currentAngle;

            Vector3 axisVec = Vector3.forward;
            switch (_axis)
            {
                case GaugeAxis.Z_OśWskazówkiPionowej: axisVec = Vector3.forward; break; // Z
                case GaugeAxis.Y_OśWskazówkiPoziomej: axisVec = Vector3.up;      break; // Y
                case GaugeAxis.X_OśBoczna:            axisVec = Vector3.right;   break; // X
            }

            float angleToApply = _invertAngle ? -_currentAngle : _currentAngle;
            _needle.localRotation = _initialLocalRotation * Quaternion.AngleAxis(angleToApply, axisVec);
        }

        private void UpdateGauge(float normalizedValue)
        {
            _currentValuePercent = Mathf.Clamp01(normalizedValue) * 100f;
            _targetAngle = Mathf.Lerp(_minAngle, _maxAngle, Mathf.Clamp01(normalizedValue));
        }

        private void UpdateWarningLight(bool isWarning)
        {
            if (_warningLight != null)
                _warningLight.enabled = isWarning;
        }
    }
}
