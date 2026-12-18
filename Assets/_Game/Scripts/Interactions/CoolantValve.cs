using UnityEngine;
using HurricaneVR.Framework.Components;
using HurricaneVR.Framework.Core;
using ChernobylVR.Core;

namespace ChernobylVR.Interactions
{
    /// <summary>
    /// Podpina tracker kąta/obrotu (HVRRotationTracker) pokrętła/zaworu do sterowania przepływem chłodziwa.
    /// 0 = zawór zamknięty (brak chłodziwa), 1 = zawór otwarty (pełny przepływ).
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
            CoolantFlow,
            SteamRelief
        }

        private HVRRotationTracker _tracker;
        public float CurrentValue01 { get; private set; }

        public static event System.Action<float> OnSteamValveChanged;

        void Awake()
        {
            _tracker = GetComponent<HVRRotationTracker>();
            _tracker.AngleChanged.AddListener(OnAngleChanged);
            SetupVRValveGrabbable();
        }

        void Start()
        {
            // Zsynchronizuj początkową pozycję zaworu (0%) z ReactorCore
            ApplyTrackerValue(playSound: false, delta: 0f);
        }

        private void SetupVRValveGrabbable()
        {
            var grabbable = GetComponent<HVRGrabbable>();
            if (grabbable == null) return;

            grabbable.Stationary = true;
            grabbable.RequireLineOfSight = false;
            grabbable.ForceGrabbable = false;

            var handleColliders = GetComponentsInChildren<Collider>(true);
            foreach (var col in handleColliders)
            {
                if (col == null || col.gameObject == gameObject) continue;

                var child = col.GetComponent<HVRGrabbableChild>();
                if (child == null)
                {
                    child = col.gameObject.AddComponent<HVRGrabbableChild>();
                }
                child.ParentGrabbable = grabbable;
            }

            if (transform.parent != null)
            {
                var allParentColliders = transform.parent.GetComponentsInChildren<Collider>(true);
                foreach (var handleCol in handleColliders)
                {
                    if (handleCol == null) continue;
                    foreach (var otherCol in allParentColliders)
                    {
                        if (otherCol == null || otherCol.transform.IsChildOf(transform)) continue;
                        Physics.IgnoreCollision(handleCol, otherCol, true);
                    }
                }
            }
        }

        private void OnAngleChanged(float clampedAngle, float delta)
        {
            ApplyTrackerValue(playSound: true, delta: delta);
        }

        private void ApplyTrackerValue(bool playSound, float delta)
        {
            if (_tracker == null) return;

            float maxAngle = _tracker.MaximumAngle > 0f ? _tracker.MaximumAngle : 360f;
            float normalized = Mathf.Clamp01(Mathf.Abs(_tracker.Angle) / maxAngle);
            float value = _invertDirection ? 1f - normalized : normalized;
            CurrentValue01 = value;

            switch (_valveType)
            {
                case ValveType.CoolantFlow:
                    ReactorCore.Instance?.SetCoolantFlow(value);
                    break;

                case ValveType.SteamRelief:
                    OnSteamValveChanged?.Invoke(value);
                    break;
            }

            if (playSound && _turnSound != null && !_turnSound.isPlaying && Mathf.Abs(delta) > 0.5f)
            {
                _turnSound.Play();
            }
        }

        void OnDestroy()
        {
            if (_tracker != null)
                _tracker.AngleChanged.RemoveListener(OnAngleChanged);
        }
    }
}
