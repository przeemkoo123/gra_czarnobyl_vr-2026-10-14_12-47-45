using UnityEngine;
using HurricaneVR.Framework.Components;
using ChernobylVR.Core;

namespace ChernobylVR.Interactions
{
    /// <summary>
    /// Podpina tracker kąta/obrotu (HVRRotationTracker) dźwigni do sterowania prętami kontrolnymi.
    /// W HurricaneVR dźwignia fizyczna (HVRPhysicsLever) używa HVRRotationTracker do śledzenia kąta.
    /// 
    /// Domyślnie:
    /// Wajcha pchnięta w przód (+kąt) = wyciąganie prętów = wzrost mocy reaktora
    /// Wajcha pociągnięta w tył (-kąt) = wbijanie prętów = gaszenie reaktora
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
            // Zsynchronizuj pozycję startową wajchy z rdzeniem reaktora
            UpdateLeverPosition(_tracker.ClampedAngle);
        }

        private void OnAngleChanged(float clampedAngle, float delta)
        {
            UpdateLeverPosition(clampedAngle);
        }

        private void UpdateLeverPosition(float clampedAngle)
        {
            // W HurricaneVR kąt < 0 jest mapowany na 360+ (np. -10° -> 350°).
            // Konwertujemy z powrotem na ciągły kąt ze znakiem (-180..+180):
            float signedAngle = clampedAngle > 180f ? clampedAngle - 360f : clampedAngle;

            // Interpolacja od minAngle (-90) do maxAngle (+90) -> 0..1
            float normalized = Mathf.InverseLerp(_minAngle, _maxAngle, signedAngle);

            // Domyślnie: normalized = 1 (wajcha w przód) oznacza maksymalną moc (pręty wyciągnięte = insertion 0)
            // normalized = 0 (wajcha w tył) oznacza minimalną moc (pręty wbite = insertion 1)
            float insertion = _invertDirection ? normalized : (1f - normalized);
            insertion = Mathf.Clamp01(insertion);

            ReactorCore.Instance?.SetControlRodInsertion(insertion);

            // Kliknięcie przy przejściu przez 50%
            if (_clickSound != null && _lastValue >= 0f &&
                ((_lastValue < 0.5f && insertion >= 0.5f) || (_lastValue > 0.5f && insertion <= 0.5f)))
            {
                _clickSound.Play();
            }

            int percent = Mathf.RoundToInt(insertion * 100f);
            if (percent != _lastLoggedPercent)
            {
                _lastLoggedPercent = percent;
                float powerMW = ReactorCore.Instance != null && ReactorCore.Instance.Parameters != null
                    ? Mathf.Lerp(ReactorCore.Instance.Parameters.powerMax, 0f, insertion)
                    : (1f - insertion) * 3200f;
                Debug.Log($"[ControlRodLever] Wajcha: {signedAngle:F0}° -> Włożenie prętów: {percent}% (Moc cel: {powerMW:F0} MW)");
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
