using UnityEngine;
using HurricaneVR.Framework.Components;
using HurricaneVR.Framework.Core.Grabbers;

namespace ChernobylVR.Interactions
{
    /// <summary>
    /// Uzupełnia fizyczny przycisk HurricaneVR (HVRPhysicsButton) o niezawodną obsługę
    /// kontrolerów VR / SteamVR (OpenXR: Valve Index, HTC Vive, Quest, WMR):
    /// - pozwala wcisnąć przycisk zarówno fizycznym pchnięciem dłonią VR,
    ///   jak i naciśnięciem Triggera/Gripu, gdy dłoń znajduje się przy przycisku;
    /// - wysyła impuls haptyczny do kontrolera w chwili zadziałania przycisku.
    /// </summary>
    public class VRButtonInteractable : MonoBehaviour
    {
        [SerializeField] private float _touchRadius = 0.12f;
        [SerializeField] private float _pressForce = 45f;

        private HVRPhysicsButton _button;
        private HVRHandGrabber[] _handGrabbers;
        private HVRHandGrabber _activeHand;
        private bool _pressingWithTrigger;

        private void Awake()
        {
            _button = GetComponentInChildren<HVRPhysicsButton>(true);
            if (_button != null)
            {
                _button.ButtonDown.AddListener(OnButtonPressed);
            }
        }

        private void Start()
        {
            _handGrabbers = FindObjectsByType<HVRHandGrabber>();
        }

        private void Update()
        {
            if (_button == null) return;

            if (_handGrabbers == null || _handGrabbers.Length == 0)
            {
                _handGrabbers = FindObjectsByType<HVRHandGrabber>();
            }

            _activeHand = FindClosestHand();
            _pressingWithTrigger = false;

            if (_activeHand != null && _activeHand.Controller != null)
            {
                var ctrl = _activeHand.Controller;
                if (ctrl.TriggerButtonState.Active || ctrl.GripButtonState.Active)
                {
                    _pressingWithTrigger = true;
                }
            }
        }

        private void FixedUpdate()
        {
            if (!_pressingWithTrigger || _button == null || _button.Rigidbody == null) return;

            Vector3 pressDir = _button.transform.TransformDirection(
                (_button.EndPosition - _button.StartPosition).normalized);
            if (pressDir.sqrMagnitude < 0.001f)
            {
                pressDir = -_button.transform.up;
            }

            _button.Rigidbody.AddForce(pressDir * _pressForce, ForceMode.Acceleration);
        }

        private HVRHandGrabber FindClosestHand()
        {
            if (_handGrabbers == null || _button == null) return null;

            HVRHandGrabber best = null;
            float bestDistSq = _touchRadius * _touchRadius;
            Vector3 btnPos = _button.transform.position;

            for (int i = 0; i < _handGrabbers.Length; i++)
            {
                var hand = _handGrabbers[i];
                if (hand == null || !hand.isActiveAndEnabled) continue;

                float dSq = (hand.transform.position - btnPos).sqrMagnitude;
                if (dSq <= bestDistSq)
                {
                    bestDistSq = dSq;
                    best = hand;
                }
            }

            return best;
        }

        private void OnButtonPressed(HVRPhysicsButton _)
        {
            if (_activeHand == null)
            {
                _activeHand = FindClosestHand();
            }

            if (_activeHand != null && _activeHand.Controller != null)
            {
                _activeHand.Controller.Vibrate(0.55f, 0.08f, 120f);
            }
        }

        private void OnDestroy()
        {
            if (_button != null)
            {
                _button.ButtonDown.RemoveListener(OnButtonPressed);
            }
        }
    }
}
