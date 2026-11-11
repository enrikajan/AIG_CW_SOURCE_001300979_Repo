using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
public class PlayerAttack : MonoBehaviour
{
    [Header("Input")]
    public InputActionAsset inputAction;

    [Header("Attack")]
    public AttackData attack;
    public LayerMask hitMask = ~0;

    public bool bIsAttacking { get; private set; }
    public event Action AttackStarted;

    InputAction attackAction;
    PlayerController controller;
    Health ownHealth;
    Renderer rend;

    void Awake()
    {
        attackAction = inputAction.FindActionMap("Player").FindAction("Attack");
        controller = GetComponent<PlayerController>();
        ownHealth = GetComponent<Health>();
        rend = GetComponentInChildren<Renderer>();
    }

    void Update()
    {
        if (attack == null) return;
        if (bIsAttacking || controller.bIsDodging) return;

        if (attackAction.WasPressedThisFrame())
        {
            StartCoroutine(PerformAttack());
        }
    }

    IEnumerator PerformAttack()
    {
        bIsAttacking = true;
        FaceCamera();
        AttackStarted?.Invoke();

        LogPhase("WINDUP");
        yield return new WaitForSeconds(attack.windup);

        LogPhase("ACTIVE");
        bool landed = false;
        float t = 0f;
        while (t < attack.active)
        {
            if (!landed) landed = TryHit();
            t += Time.deltaTime;
            yield return null;
        }

        LogPhase("RECOVERY");
        yield return new WaitForSeconds(attack.recovery);

        LogPhase("IDLE");
        bIsAttacking = false;
    }

    bool TryHit()
    {
        Vector3 centre = transform.position + transform.forward * attack.hitForwardOffset;
        Collider[] hits = Physics.OverlapSphere(centre, attack.hitRadius, hitMask, QueryTriggerInteraction.Ignore);

        foreach (Collider c in hits)
        {
            Health h = c.GetComponentInParent<Health>();
            if (h == null || h == ownHealth) continue;
            if (h.TakeDamage(attack.damage)) return true;
        }
        return false;
    }

    void FaceCamera()
    {
        if (controller.cameraTransform == null) return;
        Vector3 f = controller.cameraTransform.forward;
        f.y = 0f;
        if (f.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(f.normalized, Vector3.up);
    }

    void SetColour(Color c)
    {
        if (rend != null) rend.material.color = c;
    }

    void OnDrawGizmosSelected()
    {
        if (attack == null) return;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position + transform.forward * attack.hitForwardOffset, attack.hitRadius);
    }

    void LogPhase(string phase)
    {
        Debug.Log($"[{Time.time:0.00}] Player | {attack.attackName} | {phase}");
    }
}
