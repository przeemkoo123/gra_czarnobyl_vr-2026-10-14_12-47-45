using System;
using HurricaneVR.Framework.Shared;
using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace HurricaneVR.Framework.ControllerInput
{
    /// <summary>
    /// Used by the player controller, teleporter, and hand grabbing systems to drive their actions.
    /// Subclass and override the virtual methods if you wish to customize inputs per device.
    /// </summary>
    public class HVRPlayerInputs : MonoBehaviour
    {
        [Header("Grab Settings")]
        public bool CanDistanceGrab = true;

        public bool CanTriggerGrab;

        [Tooltip("For non flick style force grabber")]
        public HVRForceGrabActivation ForceGrabActivation = HVRForceGrabActivation.Grip;

        [Range(0f, 1f)]
        public float TriggerGrabThreshold = .7f;

        [Header("Inputs Debugging")]
        public Vector2 MovementAxis;

        public Vector2 TurnAxis;

        public bool IsTeleportActivated;
        public bool IsTeleportDeactivated;

        public bool IsSprintingActivated;
        public bool SprintRequiresDoubleClick;

        public bool IsCrouchActivated;
        public bool IsStandActivated;

        public HVRButtonState JumpState;
        public HVRButtonState CrouchState;
        public HVRButtonState StandState;

        public HVRButtonState LeftTriggerGrabState;
        public HVRButtonState RightTriggerGrabState;

        public bool IsLeftGrabActivated;
        public bool IsLeftHoldActive;
        public bool IsLeftGripHoldActive;
        public bool IsLeftTriggerHoldActive;

        public bool IsRightGrabActivated;
        public bool IsRightHoldActive;
        public bool IsRightGripHoldActive;
        public bool IsRightTriggerHoldActive;

        public bool IsLeftForceGrabActive;
        public bool IsRightForceGrabActive;

        public bool IsLeftForceGrabActivated;
        public bool IsRightForceGrabActivated;

        public bool IsJumpActivated;

        public HVRHandSide TeleportHandSide = HVRHandSide.Right;
        public bool SwapMovementAxis;


        [Header("Debugging")]
        public bool UseWASD = true;

        public bool IsMouseDown;
        public Vector2 MouseAxis;

        public bool UpdateInputs { get; set; } = true;

        public HVRController RightController => HVRInputManager.Instance != null ? HVRInputManager.Instance.RightController : null;
        public HVRController LeftController => HVRInputManager.Instance != null ? HVRInputManager.Instance.LeftController : null;

        public HVRControllerType RightControllerType => RightController != null ? RightController.ControllerType : HVRControllerType.None;
        public HVRControllerType LeftControllerType => LeftController != null ? LeftController.ControllerType : HVRControllerType.None;

        public HVRController TeleportController
        {
            get
            {
                if (HVRInputManager.Instance == null) return null;
                return TeleportHandSide == HVRHandSide.Left ? HVRInputManager.Instance.LeftController : HVRInputManager.Instance.RightController;
            }
        }

        protected virtual void Awake()
        {
            UseWASD = true;
        }

        public void Update()
        {
            UpdateInput();
            AfterInputUpdate();
        }

        protected virtual void OnEnable()
        {
        }

        protected virtual void OnDisable()
        {
        }


        protected virtual void UpdateInput()
        {
            if (!UpdateInputs)
                return;

            ResetState(ref LeftTriggerGrabState);
            ResetState(ref RightTriggerGrabState);
            if (LeftController != null)
                SetState(ref LeftTriggerGrabState, LeftController.Trigger > TriggerGrabThreshold);
            if (RightController != null)
                SetState(ref RightTriggerGrabState, RightController.Trigger > TriggerGrabThreshold);

            MovementAxis = GetMovementAxis();
            TurnAxis = GetTurnAxis();
            IsTeleportActivated = GetTeleportActivated();
            IsTeleportDeactivated = GetTeleportDeactivated();
            IsSprintingActivated = GetSprinting();

            IsCrouchActivated = GetCrouch();

            IsLeftGrabActivated = GetIsLeftGrabActivated();
            IsLeftHoldActive = GetIsLeftHoldActive();

            IsRightGrabActivated = GetIsRightGrabActivated();
            IsRightHoldActive = GetIsRightHoldActive();

            GetForceGrabActivated(out IsLeftForceGrabActivated, out IsRightForceGrabActivated);
            GetForceGrabActive(out IsLeftForceGrabActive, out IsRightForceGrabActive);

            IsJumpActivated = GetIsJumpActivated();
            IsStandActivated = GetStand();
            MouseAxis = GetMouse(out IsMouseDown);

            ResetState(ref CrouchState);
            ResetState(ref StandState);
            ResetState(ref JumpState);

            SetState(ref CrouchState, IsCrouchActivated);
            SetState(ref StandState, IsStandActivated);
            SetState(ref JumpState, IsJumpActivated);
        }

        protected virtual void AfterInputUpdate()
        {
        }


        protected void ResetState(ref HVRButtonState buttonState)
        {
            buttonState.JustDeactivated = false;
            buttonState.JustActivated = false;
            buttonState.Value = 0f;
        }

        protected void SetState(ref HVRButtonState buttonState, bool pressed)
        {
            if (pressed)
            {
                if (!buttonState.Active)
                {
                    buttonState.JustActivated = true;
                    buttonState.Active = true;
                }
            }
            else
            {
                if (buttonState.Active)
                {
                    buttonState.Active = false;
                    buttonState.JustDeactivated = true;
                }
            }
        }


        protected virtual bool GetStand()
        {
            return false;
        }

        protected virtual bool GetIsJumpActivated()
        {
            if (RightController != null && RightController.ControllerType == HVRControllerType.Vive)
            {
                return false; //todo
            }

            return false;
        }

        protected virtual void GetForceGrabActivated(out bool left, out bool right)
        {
            left = false;
            right = false;
            
            if (!CanDistanceGrab || LeftController == null || RightController == null)
            {
                return;
            }

            if (ForceGrabActivation == HVRForceGrabActivation.Grip)
            {
                left = LeftController.GripButtonState.JustActivated;
                right = RightController.GripButtonState.JustActivated;
            }
            else if (ForceGrabActivation == HVRForceGrabActivation.GripAndTrigger)
            {
                left = LeftController.GripButtonState.Active && LeftTriggerGrabState.JustActivated || LeftTriggerGrabState.Active && LeftController.GripButtonState.JustActivated;
                right = RightController.GripButtonState.Active && RightTriggerGrabState.JustActivated || RightTriggerGrabState.Active && RightController.GripButtonState.JustActivated;
            }
            else if (ForceGrabActivation == HVRForceGrabActivation.Trigger)
            {
                left = LeftTriggerGrabState.JustActivated;
                right = RightTriggerGrabState.JustActivated;
            }
            else if (ForceGrabActivation == HVRForceGrabActivation.GripOrTrigger)
            {
                left = LeftController.GripButtonState.JustActivated || LeftTriggerGrabState.JustActivated;
                right = RightController.GripButtonState.JustActivated || RightTriggerGrabState.JustActivated;
            }

           
        }

        protected virtual void GetForceGrabActive(out bool left, out bool right)
        {
            left = false;
            right = false;
            
            if (!CanDistanceGrab || LeftController == null || RightController == null)
            {
                return;
            }

            if (ForceGrabActivation == HVRForceGrabActivation.Grip)
            {
                left = LeftController.GripButtonState.Active;
                right = RightController.GripButtonState.Active;
            }
            else if (ForceGrabActivation == HVRForceGrabActivation.GripAndTrigger || ForceGrabActivation == HVRForceGrabActivation.GripOrTrigger)
            {
                left = LeftController.GripButtonState.Active || LeftTriggerGrabState.Active;
                right = RightController.GripButtonState.Active || RightTriggerGrabState.Active;
            }
            else if (ForceGrabActivation == HVRForceGrabActivation.Trigger)
            {
                left = LeftTriggerGrabState.Active;
                right = RightTriggerGrabState.Active;
            }

          
        }

        public bool GetForceGrabActivated(HVRHandSide side)
        {
            if (!CanDistanceGrab)
            {
                return false;
            }

            return side == HVRHandSide.Left ? IsLeftForceGrabActivated : IsRightForceGrabActivated;
        }

        public bool GetForceGrabActive(HVRHandSide side)
        {
            if (!CanDistanceGrab)
            {
                return false;
            }

            return side == HVRHandSide.Left ? IsLeftForceGrabActive : IsRightForceGrabActive;
        }

        public bool GetGrabActivated(HVRHandSide side)
        {
            return side == HVRHandSide.Left ? IsLeftGrabActivated : IsRightGrabActivated;
        }

        public bool GetGripHoldActive(HVRHandSide side)
        {
            return side == HVRHandSide.Left ? IsLeftGripHoldActive : IsRightGripHoldActive;
        }

        public HVRButtonState GetTriggerGrabState(HVRHandSide side)
        {
            return side == HVRHandSide.Left ? LeftTriggerGrabState : RightTriggerGrabState;
        }

        protected virtual bool GetIsLeftGrabActivated()
        {
            return LeftController != null && LeftController.GripButtonState.JustActivated;
        }


        protected virtual bool GetIsLeftHoldActive()
        {
            if (LeftController == null) return false;
            IsLeftTriggerHoldActive = LeftController.Trigger > TriggerGrabThreshold;
            IsLeftGripHoldActive = LeftController.GripButtonState.Active;
            if (CanTriggerGrab && IsLeftTriggerHoldActive)
            {
                return true;
            }

            return LeftController.GripButtonState.Active;
        }

        protected virtual bool GetIsRightGrabActivated()
        {
            return RightController != null && RightController.GripButtonState.JustActivated;
        }


        protected virtual bool GetIsRightHoldActive()
        {
            if (RightController == null) return false;
            IsRightTriggerHoldActive = RightController.Trigger > TriggerGrabThreshold;
            IsRightGripHoldActive = RightController.GripButtonState.Active;
            if (CanTriggerGrab && IsRightTriggerHoldActive)
            {
                return true;
            }

            return RightController.GripButtonState.Active;
        }

        protected virtual Vector2 GetMovementAxis()
        {
            Vector2 wasd = UseWASD ? CheckWASD() : Vector2.zero;
            Vector2 vrAxis = Vector2.zero;

            if (SwapMovementAxis)
            {
                if (RightController != null)
                {
                    if (RightController.ControllerType == HVRControllerType.Vive)
                    {
                        if (RightController.TrackpadButtonState.Active)
                            vrAxis = RightController.TrackpadAxis;
                    }
                    else
                    {
                        vrAxis = RightController.JoystickAxis;
                    }
                }
            }
            else
            {
                if (LeftController != null)
                {
                    if (LeftController.ControllerType == HVRControllerType.Vive)
                    {
                        if (LeftController.TrackpadButtonState.Active)
                            vrAxis = LeftController.TrackpadAxis;
                    }
                    else
                    {
                        vrAxis = LeftController.JoystickAxis;
                    }
                }
            }

            Vector2 total = wasd + vrAxis;
            return Vector2.ClampMagnitude(total, 1f);
        }

        private Vector2 CheckWASD()
        {
            var x = 0f;
            var y = 0f;

#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow))
                y += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))
                y -= 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow))
                x += -1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow))
                x += 1f;
#elif ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                if (Keyboard.current[Key.W].isPressed || Keyboard.current[Key.UpArrow].isPressed)
                    y += 1f;
                if (Keyboard.current[Key.S].isPressed || Keyboard.current[Key.DownArrow].isPressed)
                    y -= 1f;
                if (Keyboard.current[Key.A].isPressed || Keyboard.current[Key.LeftArrow].isPressed)
                    x += -1f;
                if (Keyboard.current[Key.D].isPressed || Keyboard.current[Key.RightArrow].isPressed)
                    x += 1f;
            }
#endif

            return new Vector2(x, y);
        }

        protected virtual Vector2 GetTurnAxis()
        {
            if (SwapMovementAxis)
            {
                if (LeftController == null) return Vector2.zero;
                if (LeftController.ControllerType == HVRControllerType.Vive)
                {
                    if (Mathf.Abs(LeftController.TrackpadAxis.y) > .6f)
                        return Vector2.zero;

                    if (LeftController.TrackpadButtonState.Active)
                    {
                        return LeftController.TrackpadAxis;
                    }

                    return Vector2.zero;
                }

                return LeftController.JoystickAxis;
            }

            if (RightController == null) return Vector2.zero;
            if (RightController.ControllerType == HVRControllerType.Vive)
            {
                if (Mathf.Abs(RightController.TrackpadAxis.y) > .6f)
                    return Vector2.zero;

                if (RightController.TrackpadButtonState.Active)
                {
                    return RightController.TrackpadAxis;
                }

                return Vector2.zero;
            }

            return RightController.JoystickAxis;
        }

        protected virtual bool GetTeleportDeactivated()
        {
            if (TeleportController == null) return false;
            if (HVRInputManager.Instance != null && HVRInputManager.Instance.RightController != null && HVRInputManager.Instance.RightController.ControllerType == HVRControllerType.Vive)
            {
                return HVRController.GetButtonState(HVRHandSide.Right, HVRButtons.Menu).JustDeactivated;
            }

            return TeleportController.JoystickAxis.y > -.25f;
        }

        protected virtual bool GetTeleportActivated()
        {
            if (TeleportController == null) return false;
            if (HVRInputManager.Instance != null && HVRInputManager.Instance.RightController != null && HVRInputManager.Instance.RightController.ControllerType == HVRControllerType.Vive)
            {
                return HVRController.GetButtonState(HVRHandSide.Right, HVRButtons.Menu).Active;
            }

            return TeleportController.JoystickAxis.y < -.5f && Mathf.Abs(TeleportController.JoystickAxis.x) < .30;
        }

        protected virtual bool GetSprinting()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed))
                return true;
#endif
            try
            {
                if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) return true;
            }
            catch { }

            if (LeftController == null) return false;

            if (LeftController.ControllerType == HVRControllerType.Vive)
            {
                SprintRequiresDoubleClick = true;
                return LeftController.TrackpadButtonState.JustActivated;
            }

            SprintRequiresDoubleClick = false;
            if (RightController != null && RightController.ControllerType == HVRControllerType.WMR)
            {
                return RightController.TrackPadRight.JustActivated;
            }

            //controls that allow you to depress the joystick (wmr opens up steamvr)
            return LeftController.JoystickButtonState.JustActivated;
        }

        protected virtual bool GetCrouch()
        {
            if (RightController == null) return false;

            if (RightController.ControllerType == HVRControllerType.Vive)
            {
                return RightController.TrackPadUp.JustActivated;
            }

            if (RightController.ControllerType == HVRControllerType.WMR)
            {
                return RightController.TrackPadDown.JustActivated;
            }

            return RightController.SecondaryButtonState.JustActivated;
        }

        protected virtual Vector2 GetMouse(out bool mouseDown)
        {
            mouseDown = false;

#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetMouseButton(1) || Cursor.lockState == CursorLockMode.Locked)
            {
                mouseDown = true;
                return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
            }
#elif ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && (Mouse.current.rightButton.isPressed || Cursor.lockState == CursorLockMode.Locked))
            {
                mouseDown = true;
                return Mouse.current.delta.ReadValue();
            }
#endif

            return Vector2.zero;
        }
    }

    public enum HVRForceGrabActivation
    {
        Grip,
        GripAndTrigger,
        Trigger,
        GripOrTrigger
    }
}