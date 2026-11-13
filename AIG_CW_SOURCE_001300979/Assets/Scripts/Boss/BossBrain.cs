using UnityEngine;
using System.Collections.Generic;

public class BossBrain : MonoBehaviour
{
    [Header("References")]
    public Transform player;
    public AttackData[] attacks;

    [Header("Movement")]
    public float moveSpeed = 3.5f;
    public float turnSpeed = 360f;
    public float stopDistance = 1.5f;

    [Header("Behaviour")]
    public float attackCooldown = 0.3f;

    [Header("Hit detection")]
    public LayerMask hitMask = ~0;

    [Header("Debug colours")]
    public Color idleColour = Color.white;
    public Color activeColour = Color.red;
    public Color recoveryColour = Color.gray;

    BossBlackboard bb;
    Node root;
    Renderer rend;
    Health ownHealth;
    readonly List<AttackData> candidates = new List<AttackData>();

    void Awake()
    {
        rend = GetComponentInChildren<Renderer>();
        ownHealth = GetComponent<Health>();
    }

    void Start()
    {
        bb = new BossBlackboard();
        root = BuildTree();
        SetColour(idleColour);
    }

    void Update()
    {
        if (player == null || attacks == null || attacks.Length == 0) return;

        bb.cooldownTimer -= Time.deltaTime;

        //boss stops turning once commits to an attack
        if (bb.currentAttack == null) FaceDirection(ToPlayerFlat());

        root.Tick();
    }

    Node BuildTree()
    {
        return new Selector("Root",
            new Sequence("Continue attack",
                new ConditionNode("Is attacking?", () => bb.currentAttack != null),
                new ActionNode("Run attack", RunAttack)),

            new Sequence("Start attack",
                new ConditionNode("Cooldown ready?", () => bb.cooldownTimer <= 0f),
                new ActionNode("Choose attack", ChooseAttack),
                new ActionNode("Run attack", RunAttack)),

            new ActionNode("Chase player", ChasePlayer));
    }

    // ----------------attacks------------------

    NodeState ChooseAttack()
    {
        float dist = ToPlayerFlat().magnitude;

        candidates.Clear();
        foreach(AttackData a in attacks)
        {
            if (a != null && dist >= a.minRange && dist <= a.triggerRange)
            {
                candidates.Add(a);
            }
        }

        if (candidates.Count == 0) return NodeState.Failure;

        //avoids same attack twice in a row if possible
        if (candidates.Count > 1) candidates.Remove(bb.lastAttack);

        AttackData chosen = candidates[Random.Range(0, candidates.Count)];
        bb.currentAttack = chosen;
        bb.lastAttack = chosen;
        bb.hitLanded = false;
        EnterPhase(AttackPhase.Windup);
        return NodeState.Success;
    }

    NodeState RunAttack()
    {
        AttackData a = bb.currentAttack;
        bb.phaseTimer += Time.deltaTime;

        switch (bb.phase)
        {
            case AttackPhase.Windup:
                if (bb.phaseTimer >= a.windup) EnterPhase(AttackPhase.Active);
                break;

            case AttackPhase.Active:
                if (a.active > 0f && a.lungeDistance > 0f && ToPlayerFlat().magnitude > stopDistance)
                {
                    float lungeSpeed = a.lungeDistance / a.active;
                    transform.position += transform.forward * lungeSpeed * Time.deltaTime;
                }

                if (!bb.hitLanded) bb.hitLanded = TryHit(a);

                if (bb.phaseTimer >= a.active) EnterPhase(AttackPhase.Recovery);
                break;

            case AttackPhase.Recovery:
                if (bb.phaseTimer >= a.recovery)
                {
                    LogPhase("IDLE");
                    SetColour(idleColour);
                    bb.currentAttack = null;
                    bb.cooldownTimer = attackCooldown;
                    return NodeState.Success;
                }
                break;
        }

        return NodeState.Running;
    }

    NodeState ChasePlayer()
    {
        Vector3 toPlayer = ToPlayerFlat();
        if (toPlayer.magnitude <= stopDistance) return NodeState.Success;

        transform.position += toPlayer.normalized * moveSpeed * Time.deltaTime;
        return NodeState.Running;
    }

    // -----------------helpers-------------------------------------

    void EnterPhase(AttackPhase phase)
    {
        bb.phase = phase;
        bb.phaseTimer = 0f;
        LogPhase(phase.ToString().ToUpper(), bb.currentAttack);

        switch (phase)
        {
            case AttackPhase.Windup: SetColour(bb.currentAttack.Colour); break;
            case AttackPhase.Active: SetColour(activeColour); break;
            case AttackPhase.Recovery: SetColour(recoveryColour); break;
        }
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

    Vector3 ToPlayerFlat()
    {
        Vector3 d = player.position - transform.position;
        d.y = 0f;
        return d;
    }

    void FaceDirection(Vector3 dir)
    {
        if (dir.sqrMagnitude < 0.0001f) return;
        Quaternion target = Quaternion.LookRotation(dir, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * Time.deltaTime);
    }

    void SetColour(Color c)
    {
        if (rend != null) rend.material.color = c;
    }

    void LogPhase(string phase, AttackData a = null)
    {
        string attackName = a != null ? a.attackName : "-";
        Debug.Log($"[{Time.time:0.00}] Boss | {attackName} | {phase}");
    }

}
