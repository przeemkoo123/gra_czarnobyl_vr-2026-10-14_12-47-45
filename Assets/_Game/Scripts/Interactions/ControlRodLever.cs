using UnityEngine;
using HurricaneVR.Framework.Components;
using ChernobylVR.Core;

namespace ChernobylVR.Interactions
{
    /// <summary>
    /// Podpina tracker kąta/obrotu (HVRRotationTracker) dźwigni do sterowania prętami kontrolnymi.
    /// Wajcha pchnięta w przód (+kąt) = wyciąganie prętów = wzrost mocy reaktora.
    /// Wajcha pociągnięta w tył (-kąt) = wbijanie prętów = spadek mocy reaktora.
    /// </summary>
    [RequireComponent(typeof(HVRRotationTracker))]
    public class ControlRodLever : MonoBehaviour
    {
        [Header("Opcje")]
        [Tooltip("Gdy zaznaczone: odwraca działanie wajchy (w przód = wbijanie prętów)")]
        [SerializeField] private bool _invertDirection = false;

        [Tooltip("Dźwięk przy przekroczeniu pozycji środkowej (50%)")]
        [SerializeField] private AudioSource _clickSound;

        [Header("Zakres kąta dźwigni (automatycznie pobierany z HVRPhysicsDial)")]
        [SerializeField] private float _minAngle = -90f;
        [SerializeField] private float _maxAngle = 90f;

        private HVRRotationTracker _tracker;
        private HVRPhysicsDial _dial;
        private float _lastValue = -1f;
        private int _lastLoggedPercent = -1;

        public float CurrentInsertion01 { get; private set; } = 0.5f;

        void Awake()
        {
            _tracker = GetComponent<HVRRotationTracker>();
            _dial = GetComponent<HVRPhysicsDial>();

            if (_dial != null && (_dial.MinAngle != 0 || _dial.MaxAngle != 0))
            {
                _minAngle = _dial.MinAngle;
                _maxAngle = _dial.MaxAngle;
            }

            _tracker.AngleChanged.AddListener(OnAngleChanged);
        }

        void Start()
        {
            UpdateLeverPosition(_tracker.ClampedAngle);
        }

        private void OnAngleChanged(float clampedAngle, float delta)
        {
            UpdateLeverPosition(clampedAngle);
        }

        private void UpdateLeverPosition(float clampedAngle)
        {
            float signedAngle = clampedAngle > 180f ? clampedAngle - 360f : clampedAngle;
            float normalized = Mathf.InverseLerp(_minAngle, _maxAngle, signedAngle);

            float insertion = _invertDirection ? normalized : (1f - normalized);
            insertion = Mathf.Clamp01(insertion);
            CurrentInsertion01 = insertion;

            ReactorCore.Instance?.SetControlRodInsertion(insertion);

            if (_clickSound != null && _lastValue >= 0f &&
                ((_lastValue < 0.5f && insertion >= 0.5f) || (_lastValue > 0.5f && insertion <= 0.5f)))
            {
                _clickSound.Play();
            }

            int percent = Mathf.RoundToInt(insertion * 100f);
            if (percent != _lastLoggedPercent)
            {
                _lastLoggedPercent = percent;
            }

            _lastValue = insertion;
        }

        void OnDestroy()
        {
            if (_tracker != null)
                _tracker.AngleChanged.RemoveListener(OnAngleChanged);
        }
    }
}
