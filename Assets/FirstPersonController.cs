using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Camera))]
public sealed class FirstPersonController : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 3f;
    [SerializeField] private float mouseSensitivity = 0.1f;
    [SerializeField] private float gravity = -20f;
    [SerializeField] private float jumpForce = 5.5f;
    [SerializeField] private float eyeHeight = 1.6f;

    private CharacterController characterController;
    private Transform playerTransform;
    private float verticalVelocity;
    private float yaw;
    private float pitch;

    private void Awake()
    {
        Vector3 cameraPosition = transform.position;
        Quaternion cameraRotation = transform.rotation;

        GameObject player = new GameObject("Player");
        playerTransform = player.transform;
        playerTransform.SetPositionAndRotation(
            cameraPosition - Vector3.up * eyeHeight,
            Quaternion.Euler(0f, cameraRotation.eulerAngles.y, 0f));

        yaw = cameraRotation.eulerAngles.y;
        pitch = Mathf.DeltaAngle(0f, cameraRotation.eulerAngles.x);
        transform.SetParent(playerTransform, false);
        transform.localPosition = Vector3.up * eyeHeight;
        transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);

        characterController = player.AddComponent<CharacterController>();
        characterController.height = 1.8f;
        characterController.radius = 0.3f;
        characterController.center = Vector3.up * (characterController.height * 0.5f);
        characterController.stepOffset = 0.3f;

        LockCursor();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        if (Cursor.lockState != CursorLockMode.Locked)
        {
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                LockCursor();
            }

            return;
        }

        UpdateLook();
        Move(keyboard);
    }

    private void UpdateLook()
    {
        if (Mouse.current == null)
        {
            return;
        }

        Vector2 mouseDelta = Mouse.current.delta.ReadValue();
        yaw += mouseDelta.x * mouseSensitivity;
        pitch = Mathf.Clamp(pitch - mouseDelta.y * mouseSensitivity, -85f, 85f);

        playerTransform.rotation = Quaternion.Euler(0f, yaw, 0f);
        transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    private void Move(Keyboard keyboard)
    {
        Vector2 input = ReadMovement(keyboard);
        Vector3 direction = playerTransform.forward * input.y + playerTransform.right * input.x;
        if (direction.sqrMagnitude > 1f)
        {
            direction.Normalize();
        }

        if (characterController.isGrounded)
        {
            if (verticalVelocity < 0f)
            {
                verticalVelocity = -2f;
            }

            if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
            {
                verticalVelocity = jumpForce;
            }
        }

        verticalVelocity += gravity * Time.deltaTime;
        Vector3 velocity = direction * moveSpeed + Vector3.up * verticalVelocity;
        characterController.Move(velocity * Time.deltaTime);
    }

    private static Vector2 ReadMovement(Keyboard keyboard)
    {
        if (keyboard == null)
        {
            return Vector2.zero;
        }

        float horizontal = 0f;
        float vertical = 0f;

        if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) horizontal -= 1f;
        if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) horizontal += 1f;
        if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) vertical -= 1f;
        if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) vertical += 1f;

        return new Vector2(horizontal, vertical);
    }

    private static void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
}