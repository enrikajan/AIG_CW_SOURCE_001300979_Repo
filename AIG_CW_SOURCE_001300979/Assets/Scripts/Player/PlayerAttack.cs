using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
// The player's attack: windup, active (hit check), recovery, using an AttackData asset.
// Raises events so the EncounterLogger and FightStats can record attacks.
public class PlayerAttack : MonoBehaviour
{
    [Header("Input")]
    public InputActionAsset inputAction;

    [Header("Attack")]
    public AttackData attack;
    public LayerMask hitMask = ~0;

    //bot input (set by PlayerBot)
    [HideInInspector] public bool botControlled;
    [HideInInspector] public Transform botFaceTarget;
    bool botAttackRequested;

    public void BotAttack() => botAttackRequested = true;

    public bool bIsAttacking { get; private set; }
    public event Action AttackStarted;
    public event Action<AttackPhase, AttackData> PhaseEntered;
    public event Action AttackEnded;

    InputAction attackAction;
    PlayerController controller;
    Health ownHealth;

    void Awake()
    {
        attackAction = inputAction.FindActionMap("Player").FindAction("Attack");
        controller = GetComponent<PlayerController>();
        ownHealth = GetComponent<Health>();
    }

    void Update()
    {
        bool pressed = botControlled ? botAttackRequested : attackAction.WasPressedThisFrame();
        botAttackRequested = false;

        if (attack == null) return;
        if (bIsAttacking || controller.bIsDodging) return;
        if (pressed) StartCoroutine(PerformAttack());
    }

    IEnumerator PerformAttack()
    {
        bIsAttacking = true;
        // a person attacks where the camera looks; the bot attacks towards the boss
        if (botControlled && botFaceTarget != null) FaceTarget(); else FaceCamera();
        AttackStarted?.Invoke();

        PhaseEntered?.Invoke(AttackPhase.Windup, attack);
        yield return new WaitForSeconds(attack.windup);

        PhaseEntered?.Invoke(AttackPhase.Active, attack);
        bool landed = false;
        float t = 0f;
        while (t < attack.active)
        {
            if (!landed) landed = TryHit();
            t += Time.deltaTime;
            yield return null;
        }

        PhaseEntered?.Invoke(AttackPhase.Recovery, attack);
        yield return new WaitForSeconds(attack.recovery);

        AttackEnded?.Invoke();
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

    void FaceTarget()
    {
        Vector3 f = botFaceTarget.position - transform.position;
        f.y = 0f;
        if (f.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(f.normalized, Vector3.up);
    }

    void FaceCamera()
    {
        if (controller.cameraTransform == null) return;
        Vector3 f = controller.cameraTransform.forward;
        f.y = 0f;
        if (f.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(f.normalized, Vector3.up);
    }

    void OnDrawGizmosSelected()
    {
        if (attack == null) return;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position + transform.forward * attack.hitForwardOffset, attack.hitRadius);
    }
}
