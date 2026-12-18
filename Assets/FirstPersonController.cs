using UnityEngine;
using UnityEngine.InputSystem;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.XR;
#endif

/// <summary>
/// =========================================================================================
/// FIRST PERSON CONTROLLER (HYBRID VR + KEYBOARD & MOUSE)
/// =========================================================================================
/// Kontroler gracza obsługujący jednocześnie:
/// 1. STEROWANIE VR (XR Controller):
///    - Lewy kontroler (Primary2DAxis): płynne poruszanie się (chodzenie)
///    - Prawy kontroler (Primary2DAxis): obracanie skokowe (Snap Turn)
/// 
/// 2. STEROWANIE KLAWIATURĄ I MYSZKĄ (PC / Debug / Play Mode):
///    - Klawisze W, S, A, D oraz Strzałki: poruszanie się
///    - Lewy Shift: bieg (sprint)
///    - Spacja: skok
///    - Myszka: swobodne rozglądanie się (Pitch góra/dół + Yaw lewo/prawo)
///    - LPM / PPM: zablokowanie kursora i aktywacja rozglądania
///    - Escape: odblokowanie kursora myszy
/// 
/// Obie metody sterowania działają równolegle — gracz może w dowolnej chwili użyć
/// gogli i kontrolerów VR lub po prostu chwycić za klawiaturę i myszkę.
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Camera))]
public sealed class FirstPersonController : MonoBehaviour
{
    [Header("--- RUCH (LOCOMOTION) ---")]
    [Tooltip("Bazowa prędkość poruszania się (m/s).")]
    [SerializeField] private float moveSpeed = 3f;

    [Tooltip("Mnożnik prędkości podczas sprintu (Left Shift).")]
    [SerializeField] private float sprintMultiplier = 1.8f;

    [Tooltip("Siła skoku (Space).")]
    [SerializeField] private float jumpForce = 5.5f;

    [Tooltip("Grawitacja działająca na postać.")]
    [SerializeField] private float gravity = -20f;

    [Tooltip("Wysokość oczu gracza względem podłoża (używane przy automatycznym tworzeniu ciała).")]
    [SerializeField] private float eyeHeight = 1.6f;

    [Header("--- STEROWANIE MYSZKĄ (PC LOOK) ---")]
    [Tooltip("Czułość rozglądania się myszką.")]
    [SerializeField] private float mouseSensitivity = 0.15f;

    [Tooltip("Czy odwrócić pionową oś myszy (Pitch).")]
    [SerializeField] private bool invertMouseY = false;

    [Tooltip("Maksymalny kąt patrzenia w górę/dół (stopnie).")]
    [SerializeField] private float verticalLookLimit = 85f;

    [Tooltip("Czy blokować kursor myszy na starcie gry.")]
    [SerializeField] private bool autoLockCursorOnStart = true;

    [Header("--- STEROWANIE VR (XR CONTROLLER) ---")]
    [Tooltip("Kąt obrotu skokowego w VR (stopnie).")]
    [SerializeField] private float snapTurnAngle = 30f;

    [Tooltip("Próg wychylenia gałki kontrolera VR do wywołania obrotu skokowego.")]
    [SerializeField] private float snapTurnThreshold = 0.7f;

    // Referencje do komponentów
    private CharacterController characterController;
    private Transform playerTransform;

    // Akcje XR Input System
    private InputAction moveAction;
    private InputAction turnAction;

    // Zmienne stanu
    private float verticalVelocity;
    private float yaw;
    private float pitch;
    private bool canSnapTurn = true;
    private bool isCursorLocked = false;

    private void Awake()
    {
        // Sprawdź, czy kamera jest już dzieckiem obiektu z CharacterController (np. istniejący rig)
        CharacterController parentCC = GetComponentInParent<CharacterController>();
        if (parentCC != null && parentCC.gameObject != gameObject)
        {
            characterController = parentCC;
            playerTransform = parentCC.transform;
        }
        else
        {
            // Tradycyjny setup: stwórz obiekt nadrzędny "Player" i przypnij kamerę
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
        }

        // Inicjalizacja kątów orientacji kamery
        yaw = playerTransform.eulerAngles.y;
        pitch = Mathf.DeltaAngle(0f, transform.localEulerAngles.x);

        // Konfiguracja akcji VR (XR Controllers)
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

    private void Start()
    {
        if (autoLockCursorOnStart)
        {
            SetCursorLock(true);
        }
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
        if (ChernobylVR.Core.GameFlowManager.Instance != null && ChernobylVR.Core.GameFlowManager.Instance.IsGameEnded)
        {
            if (isCursorLocked) SetCursorLock(false);
            return;
        }

        HandleCursorLockInput();
        UpdateMouseLook();
        UpdateSnapTurnVR();
        HandleCombinedMovement();
    }

    // =========================================================================================
    // OBSŁUGA KURSORA MYSZY
    // =========================================================================================
    private void HandleCursorLockInput()
    {
        // Escape odblokowuje kursor
        bool escapePressed = false;
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            escapePressed = true;
#endif
        try
        {
            if (Input.GetKeyDown(KeyCode.Escape)) escapePressed = true;
        }
        catch { }

        if (escapePressed)
        {
            SetCursorLock(false);
            return;
        }

        // Kliknięcie lewym lub prawym przyciskiem myszy blokuje kursor
        if (!isCursorLocked)
        {
            bool clickPressed = false;
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.wasPressedThisFrame))
                clickPressed = true;
#endif
            try
            {
                if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1)) clickPressed = true;
            }
            catch { }

            if (clickPressed)
            {
                SetCursorLock(true);
            }
        }
    }

    private void SetCursorLock(bool locked)
    {
        isCursorLocked = locked;
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    // =========================================================================================
    // ROZGLĄDANIE SIĘ MYSZKĄ (PC)
    // =========================================================================================
    private void UpdateMouseLook()
    {
        // Sprawdź czy kursor jest zablokowany LUB trzymany jest prawy przycisk myszy
        bool rightMouseHeld = false;
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null && Mouse.current.rightButton.isPressed)
            rightMouseHeld = true;
#endif
        try
        {
            if (Input.GetMouseButton(1)) rightMouseHeld = true;
        }
        catch { }

        if (!isCursorLocked && !rightMouseHeld)
        {
            return;
        }

        Vector2 mouseDelta = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null)
        {
            mouseDelta = Mouse.current.delta.ReadValue();
        }
#endif
        if (mouseDelta.sqrMagnitude < 0.0001f)
        {
            try
            {
                mouseDelta = new Vector2(Input.GetAxis("Mouse X") * 10f, Input.GetAxis("Mouse Y") * 10f);
            }
            catch { }
        }

        if (mouseDelta.sqrMagnitude > 0.0001f)
        {
            yaw += mouseDelta.x * mouseSensitivity;
            float yMultiplier = invertMouseY ? 1f : -1f;
            pitch = Mathf.Clamp(pitch + mouseDelta.y * mouseSensitivity * yMultiplier, -verticalLookLimit, verticalLookLimit);

            playerTransform.rotation = Quaternion.Euler(0f, yaw, 0f);
            transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }
    }

    // =========================================================================================
    // OBROT SKOKOWY VR (SNAP TURN)
    // =========================================================================================
    private void UpdateSnapTurnVR()
    {
        if (turnAction == null) return;

        float turnInput = turnAction.ReadValue<Vector2>().x;

        if (Mathf.Abs(turnInput) < snapTurnThreshold)
        {
            canSnapTurn = true;
            return;
        }

        if (!canSnapTurn) return;

        float turnDirection = Mathf.Sign(turnInput);
        float snapDelta = turnDirection * snapTurnAngle;

        playerTransform.Rotate(Vector3.up, snapDelta, Space.World);

        // Zsynchronizuj yaw myszki z obrotem VR, żeby myszka nie przeskakiwała
        yaw += snapDelta;

        canSnapTurn = false;
    }

    // =========================================================================================
    // HYBRYDOWY RUCH (VR + KLAWIATURA)
    // =========================================================================================
    private void HandleCombinedMovement()
    {
        // 1. Odczyt wejścia VR (gałka lewego kontrolera)
        Vector2 vrInput = Vector2.zero;
        if (moveAction != null)
        {
            vrInput = moveAction.ReadValue<Vector2>();
        }

        // 2. Odczyt wejścia z klawiatury (WASD + Strzałki)
        Vector2 keyboardInput = ReadKeyboardMovement();

        // 3. Połączenie wejść VR i klawiatury (działają równolegle)
        Vector2 combinedInput = vrInput + keyboardInput;
        combinedInput = Vector2.ClampMagnitude(combinedInput, 1f);

        // Wyznaczenie kierunków względem kamery
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.001f)
        {
            forward = playerTransform.forward;
        }

        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Vector3 direction = forward * combinedInput.y + right * combinedInput.x;

        // 4. Sprint (Klawiatura LeftShift lub VR)
        bool isSprinting = IsSprintActive();
        float currentSpeed = moveSpeed * (isSprinting ? sprintMultiplier : 1f);

        // 5. Grawitacja i skok
        if (characterController.isGrounded)
        {
            if (verticalVelocity < 0f)
            {
                verticalVelocity = -2f; // Lekki docisk do podłoża dla stabilności
            }

            if (IsJumpTriggered())
            {
                verticalVelocity = jumpForce;
            }
        }

        verticalVelocity += gravity * Time.deltaTime;

        // 6. Aplikacja ruchu do CharacterControllera
        Vector3 velocity = direction * currentSpeed + Vector3.up * verticalVelocity;
        characterController.Move(velocity * Time.deltaTime);
    }

    private Vector2 ReadKeyboardMovement()
    {
        float x = 0f;
        float y = 0f;

#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
        {
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) y += 1f;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) y -= 1f;
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) x -= 1f;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) x += 1f;
        }
#endif
        try
        {
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) y += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) y -= 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) x -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x += 1f;
        }
        catch { }

        return new Vector2(x, y);
    }

    private bool IsSprintActive()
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

        return false;
    }

    private bool IsJumpTriggered()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
            return true;
#endif
        try
        {
            if (Input.GetKeyDown(KeyCode.Space)) return true;
        }
        catch { }

        return false;
    }
}
