using UnityEngine;
using UnityEngine.InputSystem;
using HurricaneVR.Framework.Components;
using HurricaneVR.Framework.Core.Utils;
using ChernobylVR.Core;

namespace ChernobylVR.Interactions
{
    /// <summary>
    /// Pozwala na obsługę fizycznych elementów pulpitu (przycisków, przełączników, dźwigni i zaworów)
    /// z poziomu myszy i klawiatury (obok pełnej obsługi VR z HurricaneVR).
    /// </summary>
    public class DesktopControlInteractor : MonoBehaviour
    {
        [Header("Zasięg i warstwa interakcji")]
        [SerializeField] private float _interactDistance = 2.8f;
        [SerializeField] private LayerMask _interactMask = ~0;

        [Header("Parametry sterowania")]
        [SerializeField] private float _buttonPressForce = 38f;
        [SerializeField] private float _dragAngularSpeed = 160f;
        [SerializeField] private float _scrollAngularImpulse = 220f;

        private Camera _cam;
        private HVRPhysicsButton _hoveredButton;
        private HVRPhysicsDial _hoveredDial;
        private CoolantPumpSwitch _hoveredPumpSwitch;
        private ControlRodLever _hoveredRodLever;
        private CoolantValve _hoveredValve;
        private string _hoverPrompt = string.Empty;

        private HVRPhysicsButton _heldButton;
        private HVRPhysicsDial _draggedDial;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            if (_cam == null) _cam = Camera.main;
        }

        private void Update()
        {
            if (GameFlowManager.Instance != null && GameFlowManager.Instance.IsGameEnded)
            {
                _hoverPrompt = string.Empty;
                _heldButton = null;
                ReleaseDraggedDial();
                return;
            }

            if (_cam == null) _cam = Camera.main;
            if (_cam == null) return;

            UpdateHoverRaycast();
            HandleInput();
        }

        private void FixedUpdate()
        {
            if (_heldButton != null && _heldButton.Rigidbody != null)
            {
                Vector3 pressDir = _heldButton.transform.TransformDirection(
                    (_heldButton.EndPosition - _heldButton.StartPosition).normalized);
                if (pressDir.sqrMagnitude < 0.001f)
                    pressDir = -_heldButton.transform.up;

                _heldButton.Rigidbody.AddForce(pressDir * _buttonPressForce, ForceMode.Acceleration);
            }
        }

        private void UpdateHoverRaycast()
        {
            _hoveredButton = null;
            _hoveredDial = null;
            _hoveredPumpSwitch = null;
            _hoveredRodLever = null;
            _hoveredValve = null;
            _hoverPrompt = string.Empty;

            if (_draggedDial != null)
            {
                if (_draggedDial.GetComponentInParent<CoolantValve>() != null)
                {
                    var valve = _draggedDial.GetComponentInParent<CoolantValve>();
                    _hoverPrompt = $"ZAWÓR CHŁODZIWA: {(valve.CurrentValue01 * 100f):F0}%  [Przeciągnij myszą / Scroll]";
                }
                else
                {
                    float power = ReactorCore.Instance != null ? ReactorCore.Instance.Power : 0f;
                    _hoverPrompt = $"DŹWIGNIA MOCY: {power:F0} MW  [Przeciągnij myszą / Scroll]";
                }
                return;
            }

            Ray ray = Cursor.lockState == CursorLockMode.Locked
                ? _cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f))
                : _cam.ScreenPointToRay(GetMousePosition());

            if (!Physics.Raycast(ray, out RaycastHit hit, _interactDistance, _interactMask, QueryTriggerInteraction.Ignore))
                return;

            var btn = hit.collider.GetComponentInParent<HVRPhysicsButton>();
            if (btn != null)
            {
                _hoveredButton = btn;
                var relief = btn.GetComponentInParent<PressureReliefButton>();
                var az5 = btn.GetComponentInParent<AZ5ButtonController>();

                if (relief != null)
                {
                    _hoverPrompt = relief.IsReady
                        ? "[LPM / E] Wciśnij: UPUST PARY (GOTOWY)"
                        : $"UPUST PARY — ładuje się ({relief.CooldownRemaining:F1} s)";
                }
                else if (az5 != null)
                {
                    bool unlocked = GameFlowManager.Instance != null && GameFlowManager.Instance.IsAZ5Unlocked;
                    _hoverPrompt = unlocked
                        ? "[LPM / E] WCIŚNIJ: AZ-5 (ZAKOŃCZ TEST!)"
                        : "[LPM / E] AZ-5 (ZABLOKOWANY DO KOŃCA TESTU)";
                }
                else
                {
                    _hoverPrompt = "[LPM / E] Wciśnij: PRZYCISK";
                }
                return;
            }

            var dial = hit.collider.GetComponentInParent<HVRPhysicsDial>();
            if (dial != null)
            {
                _hoveredDial = dial;
                _hoveredPumpSwitch = dial.GetComponentInParent<CoolantPumpSwitch>();
                _hoveredRodLever = dial.GetComponentInParent<ControlRodLever>();
                _hoveredValve = dial.GetComponentInParent<CoolantValve>();

                if (_hoveredPumpSwitch != null)
                {
                    string state = _hoveredPumpSwitch.IsTripped
                        ? "AWARIA! (wyłącz i włącz)"
                        : (_hoveredPumpSwitch.IsOn ? "WŁĄCZONA" : "WYŁĄCZONA");
                    _hoverPrompt = $"[LPM / E] POMPA {_hoveredPumpSwitch.PumpIndex + 1}: {state}";
                }
                else if (_hoveredRodLever != null)
                {
                    float power = ReactorCore.Instance != null ? ReactorCore.Instance.Power : 0f;
                    _hoverPrompt = $"[LPM + Mysz / Scroll] DŹWIGNIA MOCY ({power:F0} MW)";
                }
                else if (_hoveredValve != null)
                {
                    _hoverPrompt = $"[LPM + Mysz / Scroll] ZAWÓR CHŁODZIWA ({(_hoveredValve.CurrentValue01 * 100f):F0}%)";
                }
                else
                {
                    _hoverPrompt = "[LPM + Mysz / Scroll] Zmień położenie";
                }
            }
        }

        private void HandleInput()
        {
            bool primaryDown = WasPrimaryPressed();
            bool primaryHeld = IsPrimaryHeld();
            bool primaryUp = WasPrimaryReleased();
            bool ePressed = WasInteractKeyPressed();
            bool eHeld = IsInteractKeyHeld();

            // 1. Przyciski
            if ((primaryDown || ePressed) && _hoveredButton != null)
            {
                _heldButton = _hoveredButton;
            }
            if (!primaryHeld && !eHeld)
            {
                _heldButton = null;
            }

            // 2. Przełączniki pomp (klik = przełączenie)
            if ((primaryDown || ePressed) && _hoveredPumpSwitch != null)
            {
                _hoveredPumpSwitch.ToggleFromDesktop();
            }

            // 3. Dźwignia mocy i zawór chłodziwa
            if (primaryDown && _hoveredDial != null && _hoveredPumpSwitch == null)
            {
                _draggedDial = _hoveredDial;
            }

            if (primaryUp || !primaryHeld)
            {
                ReleaseDraggedDial();
            }

            if (_draggedDial != null)
            {
                Vector2 delta = GetMouseDelta();
                float input = _draggedDial.GetComponentInParent<CoolantValve>() != null
                    ? delta.x
                    : delta.y;
                _draggedDial.TargetAngularVelocity = input * _dragAngularSpeed * 0.05f;
                if (Mathf.Approximately(input, 0f) && _draggedDial.Joint != null)
                {
                    _draggedDial.Joint.targetAngularVelocity = Vector3.zero;
                }
            }

            float scroll = GetMouseScrollY();
            if (Mathf.Abs(scroll) > 0.01f && _hoveredDial != null && _hoveredPumpSwitch == null && _hoveredDial.Rigidbody != null)
            {
                Vector3 worldAxis = _hoveredDial.transform.TransformDirection(_hoveredDial.Axis.GetVector());
                _hoveredDial.Rigidbody.AddTorque(worldAxis * (Mathf.Sign(scroll) * _scrollAngularImpulse), ForceMode.Acceleration);
            }
        }

        private void ReleaseDraggedDial()
        {
            if (_draggedDial == null) return;

            _draggedDial.TargetAngularVelocity = 0f;
            if (_draggedDial.Joint != null)
                _draggedDial.Joint.targetAngularVelocity = Vector3.zero;
            if (_draggedDial.Rigidbody != null)
                _draggedDial.Rigidbody.angularVelocity = Vector3.zero;
            _draggedDial = null;
        }

        private void OnGUI()
        {
            if (GameFlowManager.Instance != null && GameFlowManager.Instance.IsGameEnded)
                return;

            if (Cursor.lockState != CursorLockMode.Locked && string.IsNullOrEmpty(_hoverPrompt))
                return;

            if (Cursor.lockState == CursorLockMode.Locked)
            {
                float cx = Screen.width * 0.5f;
                float cy = Screen.height * 0.5f;
                Color prev = GUI.color;
                GUI.color = string.IsNullOrEmpty(_hoverPrompt)
                    ? new Color(1f, 1f, 1f, 0.45f)
                    : new Color(0.3f, 1f, 0.45f, 0.95f);
                GUI.DrawTexture(new Rect(cx - 2f, cy - 2f, 4f, 4f), Texture2D.whiteTexture);
                GUI.color = prev;
            }

            if (!string.IsNullOrEmpty(_hoverPrompt))
            {
                GUIStyle style = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 15,
                    fontStyle = FontStyle.Bold
                };
                style.normal.textColor = new Color(0.92f, 0.98f, 0.92f, 1f);

                Rect rect = new Rect(Screen.width * 0.5f - 270f, Screen.height * 0.5f + 24f, 540f, 34f);
                GUI.color = new Color(0f, 0f, 0f, 0.68f);
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(rect, _hoverPrompt, style);
            }
        }

        private static bool WasPrimaryPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
#endif
            return false;
        }

        private static bool IsPrimaryHeld()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && Mouse.current.leftButton.isPressed) return true;
#endif
            return false;
        }

        private static bool WasPrimaryReleased()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && Mouse.current.leftButton.wasReleasedThisFrame) return true;
#endif
            return false;
        }

        private static bool WasInteractKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) return true;
#endif
            return false;
        }

        private static bool IsInteractKeyHeld()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.eKey.isPressed) return true;
#endif
            return false;
        }

        private static Vector2 GetMousePosition()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null) return Mouse.current.position.ReadValue();
#endif
            return Vector2.zero;
        }

        private static Vector2 GetMouseDelta()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null) return Mouse.current.delta.ReadValue();
#endif
            return Vector2.zero;
        }

        private static float GetMouseScrollY()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null) return Mouse.current.scroll.ReadValue().y;
#endif
            return 0f;
        }
    }
}
