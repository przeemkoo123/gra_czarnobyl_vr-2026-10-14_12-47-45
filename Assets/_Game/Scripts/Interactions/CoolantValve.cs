using UnityEngine;
using HurricaneVR.Framework.Components;
using ChernobylVR.Core;

namespace ChernobylVR.Interactions
{
    /// <summary>
    /// Podpina tracker kąta/obrotu (HVRRotationTracker) pokrętła/zaworu do sterowania przepływem chłodziwa.
    /// W HurricaneVR zawór/pokrętło (HVRPhysicsDial) używa HVRRotationTracker do odczytu obrotu.
    /// 
    /// 0 = zawór zamknięty (brak chłodziwa)
    /// 1 = zawór otwarty (pełny przepływ)
    /// </summary>
    [RequireComponent(typeof(HVRRotationTracker))]
    public class CoolantValve : MonoBehaviour
    {
        [Header("Typ zaworu")]
        [SerializeField] private ValveType _valveType = ValveType.CoolantFlow;

        [Header("Opcje")]
        [SerializeField] private bool _invertDirection = false;
        [SerializeField] private AudioSource _turnSound;

        public enum ValveType
        {
            CoolantFlow,    // steruje przepływem chłodziwa
            SteamRelief     // upust pary (zdarzenie losowe)
        }

        private HVRRotationTracker _tracker;

        void Awake()
        {
            _tracker = GetComponent<HVRRotationTracker>();
            _tracker.AngleChanged.AddListener(OnAngleChanged);
        }

        private void OnAngleChanged(float angle, float delta)
        {
            float maxAngle = _tracker.MaximumAngle > 0 ? _tracker.MaximumAngle : 360f;
            float normalized = Mathf.Clamp01(angle / maxAngle);
            float value = _invertDirection ? 1f - normalized : normalized;

            switch (_valveType)
            {
                case ValveType.CoolantFlow:
                    ReactorCore.Instance?.SetCoolantFlow(value);
                    break;

                case ValveType.SteamRelief:
                    OnSteamValveChanged?.Invoke(value);
                    break;
            }

            if (_turnSound != null && !_turnSound.isPlaying && Mathf.Abs(delta) > 0.5f)
                _turnSound.Play();
        }

        // Event dla zewnętrznych systemów (np. SteamValveEvent)
        public static event System.Action<float> OnSteamValveChanged;

        void OnDestroy()
        {
            if (_tracker != null)
                _tracker.AngleChanged.RemoveListener(OnAngleChanged);
        }
    }
}
