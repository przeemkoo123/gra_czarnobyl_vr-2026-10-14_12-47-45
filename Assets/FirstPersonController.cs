using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Camera))]
public sealed class FirstPersonController : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 3f;
    [SerializeField] private float gravity = -20f;
    [SerializeField] private float eyeHeight = 1.6f;
    [SerializeField] private float snapTurnAngle = 30f;
    [SerializeField] private float snapTurnThreshold = 0.7f;

    private CharacterController characterController;
    private Transform playerTransform;
    private InputAction moveAction;
    private InputAction turnAction;
    private float verticalVelocity;
    private bool canSnapTurn = true;

    private void Awake()
    {
        Vector3 cameraPosition = transform.position;
        Quaternion cameraRotation = transform.rotation;

        GameObject player = new GameObject("Player");
        playerTransform = player.transform;
        playerTransform.SetPositionAndRotation(
            cameraPosition - Vector3.up * eyeHeight,
            Quaternion.Euler(0f, cameraRotation.eulerAngles.y, 0f));

        transform.SetParent(playerTransform, false);
        transform.localPosition = Vector3.up * eyeHeight;
        transform.localRotation = Quaternion.Euler(
            Mathf.DeltaAngle(0f, cameraRotation.eulerAngles.x),
            0f,
            0f);

        characterController = player.AddComponent<CharacterController>();
        characterController.height = 1.8f;
        characterController.radius = 0.3f;
        characterController.center = Vector3.up * (characterController.height * 0.5f);
        characterController.stepOffset = 0.3f;

        moveAction = new InputAction(
            "Move",
            InputActionType.Value,
            "<XRController>{LeftHand}/{Primary2DAxis}",
            expectedControlType: "Vector2");
        turnAction = new InputAction(
            "Turn",
            InputActionType.Value,
            "<XRController>{RightHand}/{Primary2DAxis}",
            expectedControlType: "Vector2");
    }

    private void OnEnable()
    {
        moveAction?.Enable();
        turnAction?.Enable();
    }

    private void OnDisable()
    {
        moveAction?.Disable();
        turnAction?.Disable();
    }

    private void OnDestroy()
    {
        moveAction?.Dispose();
        turnAction?.Dispose();
    }

    private void Update()
    {
        UpdateSnapTurn();
        Move();
    }

    private void UpdateSnapTurn()
    {
        float turnInput = turnAction.ReadValue<Vector2>().x;
        if (Mathf.Abs(turnInput) < snapTurnThreshold)
        {
            canSnapTurn = true;
            return;
        }

        if (!canSnapTurn)
        {
            return;
        }

        float turnDirection = Mathf.Sign(turnInput);
        playerTransform.Rotate(Vector3.up, turnDirection * snapTurnAngle, Space.World);
        canSnapTurn = false;
    }

    private void Move()
    {
        Vector2 input = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.001f)
        {
            forward = playerTransform.forward;
        }

        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Vector3 direction = forward * input.y + right * input.x;

        if (characterController.isGrounded && verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
        }

        verticalVelocity += gravity * Time.deltaTime;
        Vector3 velocity = direction * moveSpeed + Vector3.up * verticalVelocity;
        characterController.Move(velocity * Time.deltaTime);
    }
}
