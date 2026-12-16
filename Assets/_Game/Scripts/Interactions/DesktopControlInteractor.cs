using UnityEngine;
using UnityEngine.InputSystem;
using HurricaneVR.Framework.Components;
using HurricaneVR.Framework.Core.Utils;
using HurricaneVR.Framework.Shared;

namespace ChernobylVR.Interactions
{
    /// <summary>
    /// Pozwala na obsługę fizycznych elementów pulpitu (przycisków, przełączników, dźwigni i zaworów)
    /// z poziomu myszy i klawiatury (obok pełnej obsługi VR z HurricaneVR).
    /// - Przycisk (HVRPhysicsButton): LPM lub E wciska przycisk fizycznie.
    /// - Przełącznik (CoolantPumpSwitch): LPM lub E przełącza stan góra/dół.
    /// - Dźwignia / Zawór (HVRPhysicsDial / HVRPhysicsLever): przytrzymanie LPM + ruch myszy lub kółko myszy płynnie obraca/przesuwa element.
    /// </summary>
    public class DesktopControlInteractor : MonoBehaviour
    {
        [Header("Zasięg i warstwa interakcji")]
        [SerializeField] private float _interactDistance = 2.6f;
        [SerializeField] private LayerMask _interactMask = ~0;

        [Header("Parametry sterowania")]
        [SerializeField] private float _buttonPressForce = 35f;
        [SerializeField] private float _dragAngularSpeed = 160f;
        [SerializeField] private float _scrollAngularImpulse = 220f;
        [SerializeField] private float _switchToggleSpeed = 14f;

        private Camera _cam;
        private HVRPhysicsButton _hoveredButton;
        private HVRPhysicsDial _hoveredDial;
        private CoolantPumpSwitch _hoveredPumpSwitch;
        private ControlRodLever _hoveredRodLever;
        private CoolantValve _hoveredValve;
        private string _hoverPrompt = string.Empty;

        // Aktywny element podczas przeciągania lub przełączania
        private HVRPhysicsButton _heldButton;
        private HVRPhysicsDial _draggedDial;
        private HVRPhysicsDial _togglingSwitch;
        private float _toggleDirection;
        private float _toggleTimer;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            if (_cam == null) _cam = Camera.main;
        }

        private void Update()
        {
            if (_cam == null) _cam = Camera.main;
            if (_cam == null) return;

            UpdateSwitchToggle();
            UpdateHoverRaycast();
            HandleInput();
        }

        private void FixedUpdate()
        {
            // Fizyczne wciskanie przycisku dopóki przytrzymywany jest klawisz/LPM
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
                _hoverPrompt = "Przeciągnij myszą lub użyj Scrolla";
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
                _hoverPrompt = relief != null
                    ? "[LPM / E] Wciśnij: UPUST PARY"
                    : "[LPM / E] Wciśnij: PRZYCISK";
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
                    _hoverPrompt = "[LPM / E] Przełącz: POMPA CHŁODZENIA";
                }
                else if (_hoveredRodLever != null)
                {
                    _hoverPrompt = "[LPM + Mysz / Scroll] Przesuń: DŹWIGNIA MOCY";
                }
                else if (_hoveredValve != null)
                {
                    _hoverPrompt = "[LPM + Mysz / Scroll] Obróć: ZAWÓR CHŁODZIWA";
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

            // 1. Przyciski (wciskanie)
            if ((primaryDown || ePressed) && _hoveredButton != null)
            {
                _heldButton = _hoveredButton;
            }
            if (!primaryHeld && !eHeld)
            {
                _heldButton = null;
            }

            // 2. Przełączniki 2-stanowe (klik = zmiana stanu)
            if ((primaryDown || ePressed) && _hoveredPumpSwitch != null && _hoveredDial != null)
            {
                StartSwitchToggle(_hoveredDial, _hoveredPumpSwitch);
            }

            // 3. Dźwignie ciągłe i zawory (przytrzymanie LPM + ruch myszy lub kółko myszy)
            if (primaryDown && _hoveredDial != null && _hoveredPumpSwitch == null)
            {
                _draggedDial = _hoveredDial;
            }

            if (primaryUp || !primaryHeld)
            {
                if (_draggedDial != null)
                {
                    _draggedDial.TargetAngularVelocity = 0f;
                    if (_draggedDial.Rigidbody != null)
                        _draggedDial.Rigidbody.angularVelocity = Vector3.zero;
                    _draggedDial = null;
                }
            }

            if (_draggedDial != null)
            {
                Vector2 delta = GetMouseDelta();
                float input = _hoveredValve != null || _draggedDial.GetComponentInParent<CoolantValve>() != null
                    ? delta.x
                    : delta.y;
                _draggedDial.TargetAngularVelocity = input * _dragAngularSpeed * 0.05f;
            }

            // Obsługa kółka myszy bez konieczności przytrzymywania LPM
            float scroll = GetMouseScrollY();
            if (Mathf.Abs(scroll) > 0.01f && _hoveredDial != null && _hoveredPumpSwitch == null && _hoveredDial.Rigidbody != null)
            {
                Vector3 worldAxis = _hoveredDial.transform.TransformDirection(_hoveredDial.Axis.GetVector());
                _hoveredDial.Rigidbody.AddTorque(worldAxis * (Mathf.Sign(scroll) * _scrollAngularImpulse), ForceMode.Acceleration);
            }
        }

        private void StartSwitchToggle(HVRPhysicsDial dial, CoolantPumpSwitch pumpSwitch)
        {
            var tracker = dial.GetComponent<HVRRotationTracker>();
            float maxAngle = tracker != null && tracker.MaximumAngle > 0 ? tracker.MaximumAngle : 180f;
            bool currentlyUp = tracker != null && tracker.ClampedAngle > (maxAngle * 0.5f);

            _togglingSwitch = dial;
            _toggleDirection = currentlyUp ? 1f : -1f;
            _toggleTimer = 0.22f;
        }

        private void UpdateSwitchToggle()
        {
            if (_togglingSwitch == null) return;

            _toggleTimer -= Time.deltaTime;
            if (_toggleTimer <= 0f)
            {
                _togglingSwitch.TargetAngularVelocity = 0f;
                if (_togglingSwitch.Rigidbody != null)
                    _togglingSwitch.Rigidbody.angularVelocity = Vector3.zero;
                _togglingSwitch = null;
                return;
            }

            _togglingSwitch.TargetAngularVelocity = _toggleDirection * _switchToggleSpeed;
        }

        private void OnGUI()
        {
            if (Cursor.lockState != CursorLockMode.Locked && string.IsNullOrEmpty(_hoverPrompt))
                return;

            // Mały celownik na środku ekranu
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
                    fontSize = 16,
                    fontStyle = FontStyle.Bold
                };
                style.normal.textColor = new Color(0.92f, 0.98f, 0.92f, 1f);

                Rect rect = new Rect(Screen.width * 0.5f - 220f, Screen.height * 0.5f + 24f, 440f, 32f);
                GUI.color = new Color(0f, 0f, 0f, 0.6f);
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
            try { return Input.GetMouseButtonDown(0); } catch { return false; }
        }

        private static bool IsPrimaryHeld()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && Mouse.current.leftButton.isPressed) return true;
#endif
            try { return Input.GetMouseButton(0); } catch { return false; }
        }

        private static bool WasPrimaryReleased()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && Mouse.current.leftButton.wasReleasedThisFrame) return true;
#endif
            try { return Input.GetMouseButtonUp(0); } catch { return false; }
        }

        private static bool WasInteractKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) return true;
#endif
            try { return Input.GetKeyDown(KeyCode.E); } catch { return false; }
        }

        private static bool IsInteractKeyHeld()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.eKey.isPressed) return true;
#endif
            try { return Input.GetKey(KeyCode.E); } catch { return false; }
        }

        private static Vector2 GetMousePosition()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null) return Mouse.current.position.ReadValue();
#endif
            try { return Input.mousePosition; } catch { return Vector2.zero; }
        }

        private static Vector2 GetMouseDelta()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null) return Mouse.current.delta.ReadValue();
#endif
            try { return new Vector2(Input.GetAxis("Mouse X") * 10f, Input.GetAxis("Mouse Y") * 10f); } catch { return Vector2.zero; }
        }

        private static float GetMouseScrollY()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null) return Mouse.current.scroll.ReadValue().y;
#endif
            try { return Input.mouseScrollDelta.y; } catch { return 0f; }
        }
    }
}
