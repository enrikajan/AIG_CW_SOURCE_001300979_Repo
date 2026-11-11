using UnityEngine;
using UnityEngine.InputSystem;  

public class FollowCamera : MonoBehaviour
{
    [Header("Target")]
    public Transform target;
    public float pivotHeight = 1.5f;

    [Header("Orbit")]
    public float distance = 6f;
    public float mouseSensitivity = 0.15f;
    public float minPitch = -10f;
    public float maxPitch = 60f;
    public bool lockCursor = true;

    [Header("Smoothing")]
    public float followSmoothTime = 0.05f;

    [Header("Collision")]
    public LayerMask collisionMask = ~0;
    public float collisionRadius = 0.25f;

    [Header("Input")]
    public InputActionAsset inputAction;

    InputAction lookAction;
    float yaw;
    float pitch = 20f;
    Vector3 pivotVelocity;
    Vector3 smoothedPivot;

    void Awake()
    {
        var player = inputAction.FindActionMap("Player");
        lookAction = player.FindAction("Look");
    }

    void OnEnable() => inputAction.FindActionMap("Player").Enable();
    void OnDisable() => inputAction.FindActionMap("Player").Disable();

    void Start()
    {
        if (target != null)
            smoothedPivot = target.position + Vector3.up * pivotHeight;

        yaw = transform.eulerAngles.y;

        if (lockCursor)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    void LateUpdate()
    {
        if (target == null) return;

        Vector2 look = lookAction.ReadValue<Vector2>();
        yaw += look.x * mouseSensitivity;
        pitch -= look.y * mouseSensitivity;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);

        Vector3 desiredPivot = target.position + Vector3.up * pivotHeight;
        smoothedPivot = Vector3.SmoothDamp(
            smoothedPivot, desiredPivot, ref pivotVelocity, followSmoothTime);

        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 backDir = rot * Vector3.back;

        //clipping
        float dist = distance;
        if (Physics.SphereCast(smoothedPivot, collisionRadius, backDir,
                               out RaycastHit hit, distance, collisionMask,
                               QueryTriggerInteraction.Ignore))
        {
            dist = Mathf.Max(0.5f, hit.distance);
        }

        transform.position = smoothedPivot + backDir * dist;
        transform.rotation = rot;
    }
}
