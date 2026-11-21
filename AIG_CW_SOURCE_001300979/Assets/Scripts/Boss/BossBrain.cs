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
    public float openingDelay = 2f;

    [Header("Utility Scoring")]
    public float temperature = 0.3f;
    public float varietyWindow = 6f;
    [Range(0f, 1f)] public float minVariety = 0.2f;
    public bool bShowDebug = true;

    [Header("Hit detection")]
    public LayerMask hitMask = ~0;

    [Header("Debug")]
    public Color idleColour = Color.white;
    public Color activeColour = Color.red;
    public Color recoveryColour = Color.gray;
    public EncounterLogger logger;

    BossBlackboard bb;
    public BossBlackboard Blackboard => bb;
    Node root;
    Renderer rend;
    Health ownHealth;

    void Awake()
    {
        rend = GetComponentInChildren<Renderer>();
        ownHealth = GetComponent<Health>();
    }

    void Start()
    {
        bb = new BossBlackboard();
        bb.cooldownTimer = openingDelay;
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

        bb.scores.Clear();
        foreach(AttackData a in attacks)
        {
            if (a == null || dist < a.minRange || dist > a.triggerRange) continue;
            if (bb.lastUsed.TryGetValue(a, out float usedAt) && Time.time - usedAt < a.cooldown) continue;

            bb.scores.Add(new AttackScore { attack = a, score = ScoreAttack(a, dist) });

        }

        if (bb.scores.Count == 0) return NodeState.Failure;

        //scores turn into probabilities to pick one
        AssignProbabilities(bb.scores);
        AttackScore picked = PickWeighted(bb.scores);
        picked.bChosen = true;

        AttackData chosen = picked.attack;
        bb.currentAttack = chosen;
        bb.lastUsed[chosen] = Time.time;
        bb.bHitLanded = false;
        bb.windupExtra = bb.GetWindupExtra(chosen);
        bb.windup = chosen.windup + bb.windupExtra;
        bb.active = chosen.active;
        bb.recovery = chosen.recovery;

        EnterPhase(AttackPhase.Windup);
        return NodeState.Success;
    }

    float ScoreAttack (AttackData a , float dist)
    {
        //how close is the player
        float span = Mathf.Max(0.01f, a.triggerRange - a.minRange);
        float fit = 1f - Mathf.Clamp01(Mathf.Abs(dist - a.preferredRange) / span);
        fit = Mathf.Max(0.1f, fit);

        //recently used attacks not as attractive = less likely to be chosen
        float variety = 1f;
        if (bb.lastUsed.TryGetValue(a, out float usedAt))
        {
            variety = Mathf.Lerp(minVariety, 1f, Mathf.Clamp01((Time.time - usedAt) / varietyWindow));
        }
        return a.baseWeight * fit * variety * bb.GetBonus(a);

    }

    void AssignProbabilities(List<AttackScore> list)
    {
        float max = float.MinValue;
        foreach (AttackScore s in list) max = Mathf.Max(max, s.score);

        float t = Mathf.Max(0.01f, temperature);
        float sum = 0f;
        foreach (AttackScore s in list)
        {
            s.probability = Mathf.Exp((s.score - max) / t);   // minus max keeps numbers stable
            sum += s.probability;
        }
        foreach (AttackScore s in list) s.probability /= sum;
    }

    AttackScore PickWeighted(List<AttackScore> list)
    {
        float roll = Random.value;
        float cumulative = 0f;
        foreach (AttackScore s in list)
        {
            cumulative += s.probability;
            if (roll <= cumulative) return s;
        }
        return list[list.Count - 1];   // guards against rounding error
    }

    NodeState RunAttack()
    {
        AttackData a = bb.currentAttack;
        bb.phaseTimer += Time.deltaTime;

        switch (bb.phase)
        {
            case AttackPhase.Windup:
                if (bb.phaseTimer >= bb.windup) EnterPhase(AttackPhase.Active);
                break;

            case AttackPhase.Active:
                if (a.active > 0f && a.lungeDistance > 0f && ToPlayerFlat().magnitude > stopDistance)
                {
                    float lungeSpeed = a.lungeDistance / bb.active;
                    transform.position += transform.forward * lungeSpeed * Time.deltaTime;
                }

                if (!bb.bHitLanded) bb.bHitLanded = TryHit(a);

                if (bb.phaseTimer >= bb.active) EnterPhase(AttackPhase.Recovery);
                break;

            case AttackPhase.Recovery:
                if (bb.phaseTimer >= bb.recovery)
                {
                    if (logger != null) logger.OnAttackFinished();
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
        if (logger != null) logger.OnPhaseEntered(phase, bb.currentAttack, bb.windupExtra);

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

    void OnGUI()
    {
        if (!bShowDebug || bb == null || bb.scores.Count == 0) return;

        float x = Screen.width - 340f;
        float y = 10f;
        GUI.Label(new Rect(x, y, 330f, 20f), "Boss attack scores (last decision)");
        foreach (AttackScore s in bb.scores)
        {
            y += 20f;
            string marker = s.bChosen ? ">" : " ";
            GUI.Label(new Rect(x, y, 330f, 20f),
                $"{marker} {s.attack.attackName}: score {s.score:0.00}  p {s.probability:P0}");
        }
    }
}
