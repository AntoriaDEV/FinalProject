using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class FirstPersonHandler : MonoBehaviour
{
    [Header("References")]
    public Camera playerCamera;

    [Header("Input Actions")]
    public InputActionReference moveAction;
    public InputActionReference lookAction;
    public InputActionReference sprintAction;
    public InputActionReference jumpAction;
    public InputActionReference interactAction;

    [Header("Movement")]
    public float walkSpeed = 4f;
    public float sprintSpeed = 7f;
    public float jumpHeight = 1.2f;
    public float gravity = -20f;

    [Header("Mouse Look")]
    public float mouseSensitivity = 0.1f;
    public float camAngleLimit = 85f;

    [Header("Interaction")]
    public float interactionDistance = 3f;

    [Header("Interaction Mask (Include walls and objects, exclude player)")]
    public LayerMask interactionMask = ~0;

    private CharacterController controller;
    private PlayerMazeAbilities abilities;

    private float verticalVelocity;
    private float pitch;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        abilities = GetComponent<PlayerMazeAbilities>();
    }

    private void OnEnable()
    {
        moveAction.action.Enable();
        lookAction.action.Enable();
        sprintAction.action.Enable();
        jumpAction.action.Enable();
        interactAction.action.Enable();

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void OnDisable()
    {
        moveAction.action.Disable();
        lookAction.action.Disable();
        sprintAction.action.Disable();
        jumpAction.action.Disable();
        interactAction.action.Disable();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void Update()
    {
        if (Time.timeScale == 0f || (abilities != null && abilities.ControlsLocked))
        {
            return;
        }

        HandleLook();
        HandleMovement();

        if (interactAction.action.WasPressedThisFrame())
        {
            TryInteract();
        }
    }

    private void HandleLook()
    {
        if (Cursor.lockState != CursorLockMode.Locked)
        {
            return;
        }

        Vector2 mouseDelta = lookAction.action.ReadValue<Vector2>();

        // Mouse delta does not need Time.deltaTime.
        float yaw = mouseDelta.x * mouseSensitivity;

        pitch -= mouseDelta.y * mouseSensitivity;
        pitch = Mathf.Clamp(pitch, -camAngleLimit, camAngleLimit);

        transform.Rotate(Vector3.up, yaw);
        playerCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    private void HandleMovement()
    {
        Vector2 input = moveAction.action.ReadValue<Vector2>();

        // Prevent faster diagonal movement.
        input = Vector2.ClampMagnitude(input, 1f);

        Vector3 moveDirection = transform.right * input.x + transform.forward * input.y;
        float speed = sprintAction.action.IsPressed() ? sprintSpeed : walkSpeed;

        if (abilities != null)
        {
            speed *= abilities.SpeedMultiplier;
        }

        if (controller.isGrounded && verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
        }

        if (controller.isGrounded && jumpAction.action.WasPressedThisFrame())
        {
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }

        verticalVelocity += gravity * Time.deltaTime;

        Vector3 velocity = moveDirection * speed;
        velocity.y = verticalVelocity;

        CollisionFlags collisions = controller.Move(velocity * Time.deltaTime);

        // Stop rising when hitting a ceiling.
        if ((collisions & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
        {
            verticalVelocity = 0f;
        }

        if ((collisions & CollisionFlags.Below) != 0 && verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
        }
    }

    public void ResetVerticalVelocity()
    {
        verticalVelocity = 0f;
    }

    private void TryInteract()
    {
        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);

        if (!Physics.Raycast(ray, out RaycastHit hit, interactionDistance,
            interactionMask, QueryTriggerInteraction.Ignore))
        {
            return;
        }

        IInteractable interactable = hit.collider.GetComponentInParent<IInteractable>();

        if (interactable != null)
        {
            interactable.Interact(gameObject);
        }
    }
}