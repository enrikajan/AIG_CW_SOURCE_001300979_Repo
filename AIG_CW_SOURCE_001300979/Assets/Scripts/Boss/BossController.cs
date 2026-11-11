using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BossController : MonoBehaviour
{
    [Header("References")]
    public Transform player;
    public AttackData[] attacks;

    [Header("Movement")]
    public float moveSpeed = 3.5f;
    public float turnSpeed = 360f;
    public float stopDistance = 1.5f;
    public float attackCooldown = 0.3f;

    [Header("Hit Detection")]
    public LayerMask hitMask = ~0;

    [Header("Debug Colours")]
    public Color idleColor = Color.white;
    public Color activeColor = Color.red;
    public Color recoveryColor = Color.gray;

    Renderer rend;
    Health ownHealth;
    bool bBusy;
    float cooldownTimer;
    AttackData lastAttack;
    AttackData currentAttack;
    readonly List<AttackData> candidates = new List<AttackData>();

    void Awake()
    {
        rend = GetComponentInChildren<Renderer>();
        ownHealth = GetComponent<Health>();
    }

    private void Update()
    {
        //while attacking, the boss cannot turn or move
        if (bBusy || player == null || attacks == null) return;

        cooldownTimer -= Time.deltaTime;

        Vector3 toPlayer = player.position - transform.position;
        toPlayer.y = 0f;
        float dist = toPlayer.magnitude;

        FaceDirection(toPlayer);

        AttackData chosen = cooldownTimer <= 0f ? ChooseAttack(dist) : null;
        if (chosen != null)
        {
            StartCoroutine(PerformAttack(chosen));
        }
        else if (dist > stopDistance)
        {
            transform.position += toPlayer.normalized * moveSpeed * Time.deltaTime;
        }

    }

    AttackData ChooseAttack(float dist)
    {
        candidates.Clear();
        foreach (AttackData a in attacks)
        {
            if (a != null && dist >= a.minRange && dist <= a.triggerRange)
                candidates.Add(a);
        }

        if (candidates.Count == 0) return null;

        if (candidates.Count > 1) candidates.Remove(lastAttack);

        return candidates[Random.Range(0, candidates.Count)];
    }

    IEnumerator PerformAttack(AttackData a)
    {
        bBusy = true;
        currentAttack = a;
        lastAttack = a;

        LogPhase("WINDUP", a);
        SetColour(a.Colour);
        yield return new WaitForSeconds(a.windup);

        LogPhase("ACTIVE", a);
        SetColour(activeColor);
        bool bLanded = false;
        float t = 0f;
        float lungeSpeed = a.active > 0f ? a.lungeDistance / a.active : 0f;
        
        while (t < a.active)
        {
            if (lungeSpeed > 0f && DistanceToPlayer() > stopDistance)
            {
                transform.position += transform.forward * lungeSpeed * Time.deltaTime;
            }

            if (!bLanded) bLanded = TryHit(a);

            t += Time.deltaTime;
            yield return null;
        }

        LogPhase("RECOVERY", a);
        SetColour(recoveryColor);
        yield return new WaitForSeconds(a.recovery);

        LogPhase("IDLE");
        SetColour(idleColor);
        cooldownTimer = attackCooldown;
        bBusy = false;
    }

    bool TryHit(AttackData a)
    {
        Vector3 centre = transform.position + transform.forward * a.hitForwardOffset;
        Collider[] hits = Physics.OverlapSphere(centre, a.hitRadius, hitMask, QueryTriggerInteraction.Ignore);

        foreach (Collider c in hits)
        {
            Health h = c.GetComponentInParent<Health>();

            if (h == null || h == ownHealth) continue;
            if (h.TakeDamage(a.damage)) return true;
        }

        return false;
    }

    float DistanceToPlayer()
    {
        Vector3 d = player.position - transform.position;
        d.y = 0f;
        return d.magnitude;
    }

    void FaceDirection(Vector3 dir)
    {
        if (dir.sqrMagnitude < 0.0001f) return;
        Quaternion target = Quaternion.LookRotation(dir, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation, target, turnSpeed * Time.deltaTime);
    }

    void SetColour(Color c)
    {
        if (rend != null) rend.material.color = c;
    }

    void OnDrawGizmosSelected()
    {
        AttackData a = currentAttack != null ? currentAttack : (attacks != null && attacks.Length > 0 ? attacks[0] : null);
        if (a == null) return;
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position + transform.forward * a.hitForwardOffset, a.hitRadius);
    }

    void LogPhase(string phase, AttackData a = null)
    {
        string attackName = a != null ? a.attackName : "-";
        Debug.Log($"[{Time.time:0.00}] Boss | {attackName} | {phase}");
    }
}
