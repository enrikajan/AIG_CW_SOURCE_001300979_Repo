using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    [Header("Camera")]
    public Transform cameraTransform;

    //movement
    public float moveSpeed = 6f;
    public float turnSpeed = 720f;
    public float gravity = -25f;

    //dodge
    public float dodgeSpeed = 14f;
    public float dodgeDuration = 0.35f;
    public float invincibleDuration = 0.2f;
    public float dodgeCooldown = 0.4f;
    Vector3 dodgeDirection;


    public bool IsDodging { get; private set; }
    public bool IsInvincible => IsDodging && dodgeTimer <= invincibleDuration;

    public event Action<Vector3> Dodged;

    CharacterController controller;
    InputAction moveAction;
    InputAction dodgeAction;



    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
