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

    [Header("Debug colours")]
    public Color idleColor = Color.white;
    public Color windupColor = Color.yellow;
    public Color activeColor = Color.red;
    public Color recoveryColor = Color.blue;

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
        AttackStarted?.Invoke();

        SetColour(windupColor);
        yield return new WaitForSeconds(attack.windup);

        SetColour(activeColor);
        bool landed = false;
        float t = 0f;
        while (t < attack.active)
        {
            if (!landed) landed = TryHit();
            t += Time.deltaTime;
            yield return null;
        }

        SetColour(recoveryColor);
        yield return new WaitForSeconds(attack.recovery);

        SetColour(idleColor);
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
}
