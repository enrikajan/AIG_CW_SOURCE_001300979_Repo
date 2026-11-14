using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    [Header("Camera")]
    public Transform cameraTransform;

    [Header("Input")]
    public InputActionAsset inputAction;

    [Header("Animation")]
    public Animator animator;
    static readonly int SpeedHash = Animator.StringToHash("Speed");
    static readonly int GroundedHash = Animator.StringToHash("Grounded");
    static readonly int JumpHash = Animator.StringToHash("Jump");

    //input
    InputAction moveAction;
    InputAction dodgeAction;
    InputAction jumpAction;

    //movement
    public float moveSpeed = 6f;
    public float turnSpeed = 720f;
    public float gravity = -25f;
    public float jumpHeight = 1.5f;

    //dodge
    public float dodgeSpeed = 14f;
    public float dodgeDuration = 0.35f;
    public float invincibleDuration = 0.2f;
    public float dodgeCooldown = 0.4f;
    Vector3 dodgeDirection;
    float dodgeTimer;
    float cooldownTimer;
    float verticalVelocity;


    public bool bIsDodging { get; private set; }
    public bool bIsInvincible => bIsDodging && dodgeTimer <= invincibleDuration;

    public event Action<Vector3> Dodged;

    CharacterController controller;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        if (animator == null) animator = GetComponentInChildren<Animator>();

        var player = inputAction.FindActionMap("Player");
        moveAction = player.FindAction("Move");
        dodgeAction = player.FindAction("Dodge");
        jumpAction = player.FindAction("Jump");
    }

    void OnEnable() => inputAction.FindActionMap("Player").Enable();
    void OnDisable() => inputAction.FindActionMap("Player").Disable();

    void Update()
    {
        float dt = Time.deltaTime;
        cooldownTimer -= dt;

        Vector2 input = moveAction.ReadValue<Vector2>();
        Vector3 moveDir = CameraRelative(input);

        if (!bIsDodging && cooldownTimer <= 0f && dodgeAction.WasPressedThisFrame())
            StartDodge(moveDir);

        Vector3 horizontal;
        if (bIsDodging)
        {
            dodgeTimer += dt;
            horizontal = dodgeDirection * dodgeSpeed;
            if (dodgeTimer >= dodgeDuration)
            {
                bIsDodging = false;
                cooldownTimer = dodgeCooldown;
            }
        }
        else
        {
            horizontal = moveDir * moveSpeed;
            if (moveDir.sqrMagnitude > 0.001f)
            {
                Quaternion target = Quaternion.LookRotation(moveDir, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * dt);
            }
        }

        //jump
        if (controller.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;

        if (!bIsDodging && controller.isGrounded && jumpAction.WasPressedThisFrame())
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
        if (animator != null) animator.SetTrigger(JumpHash);

        verticalVelocity += gravity * dt;

        Vector3 velocity = horizontal + Vector3.up * verticalVelocity;
        controller.Move(velocity * dt);

        if (animator != null)
        {
            animator.SetFloat(SpeedHash, horizontal.magnitude, 0.1f, dt);
            animator.SetBool(GroundedHash, controller.isGrounded);
        }
    }

    void StartDodge(Vector3 moveDir)
    {
        //dodge backwards relative to where we are facing
        dodgeDirection = moveDir.sqrMagnitude > 0.001f ? moveDir : -transform.forward;
        dodgeDirection.y = 0f;
        dodgeDirection.Normalize();

        if (moveDir.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(dodgeDirection, Vector3.up);

        bIsDodging = true;
        dodgeTimer = 0f;
        Dodged?.Invoke(dodgeDirection);
    }

    Vector3 CameraRelative(Vector2 input)
    {
        if (cameraTransform == null)
            return new Vector3(input.x, 0f, input.y);

        Vector3 fwd = cameraTransform.forward;
        Vector3 right = cameraTransform.right;
        fwd.y = 0f;
        right.y = 0f;
        fwd.Normalize();
        right.Normalize();

        Vector3 dir = right * input.x + fwd * input.y;
        return Vector3.ClampMagnitude(dir, 1f);
    }
}
