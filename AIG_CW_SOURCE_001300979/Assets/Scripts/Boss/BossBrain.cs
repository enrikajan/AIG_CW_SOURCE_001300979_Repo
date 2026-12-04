using UnityEngine;
using System.Collections.Generic;

// FSM
public enum BossState { Normal, Enraged, Dead }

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
    public float attackCooldown = 0.3f;   // pause between attacks
    public float openingDelay = 2f;       // time before the first attack
    public float maxAttackAngle = 20f;    // only start an attack when roughly facing the player

    [Header("Utility Scoring")]
    public float temperature = 0.3f;      // softmax: low = always pick the best score, high = more random
    public float varietyWindow = 6f;      // seconds until a used attack is attractive again
    [Range(0f, 1f)] public float minVariety = 0.2f;
    public bool bShowDebug = true;

    [Header("Hit detection")]
    public LayerMask hitMask = ~0;

    [Header("FSM")]
    [Range(0f, 1f)] public float enrageAtHealth = 0.4f;   // enrage below 40% health
    public float enrageCooldownScale = 0.6f;              // 40% shorter gaps between attacks
    public float enrageWindupScale = 0.85f;               // 15% less time to react
    public float enrageMoveScale = 1.3f;                  // 30% faster chase
    public Color enragedIdleColour = new Color(1f, 0.5f, 0.5f);
    public Color deadColour = Color.black;

    public BossState State { get; private set; } = BossState.Normal;

    bool Enraged => State == BossState.Enraged;
    Color IdleColour => Enraged ? enragedIdleColour : idleColour;

    [Header("Debug")]
    public Color idleColour = Color.white;
    public Color activeColour = Color.red;
    public Color recoveryColour = Color.gray;
    public EncounterLogger logger;

    BossBlackboard bb;

    public BossBlackboard Blackboard => bb;
    Node root;
    Renderer[] rend;
    Health ownHealth;


    void Awake()
    {
        rend = GetComponentsInChildren<Renderer>();
        ownHealth = GetComponent<Health>();

        Debug.Log($"[Boss] colouring {rend.Length} parts: {(rend.Length > 1 ? rend[1].sharedMaterial.shader.name : "-")}");
    }

    void Start()
    {
        bb = new BossBlackboard();
        bb.cooldownTimer = openingDelay;
        root = BuildTree();
        SetColour(idleColour);
    }

    void OnEnable()
    {
        if (ownHealth == null) ownHealth = GetComponent<Health>();
        if (ownHealth != null) { ownHealth.Damaged += OnDamaged; ownHealth.Died += OnDied; }
    }

    void OnDisable()
    {
        if (ownHealth != null) { ownHealth.Damaged -= OnDamaged; ownHealth.Died -= OnDied; }
    }

    void Update()
    {
        if (State == BossState.Dead) return;

        if (player == null || attacks == null || attacks.Length == 0) return;

        bb.cooldownTimer -= Time.deltaTime;

        // turn to face the player when free
        if (bb.currentAttack == null) FaceDirection(ToPlayerFlat(), turnSpeed);
        else if (bb.trackTurnSpeed > 0f && bb.phase != AttackPhase.Recovery) TrackDuringAttack();

        root.Tick();
    }

    // Behaviour tree.
    //   1. Continue attack: an attack is in progress
    //   2. Start attack: cooldown is ready and the boss faces the player, so choose and attack
    //   3. Chase player
    Node BuildTree()
    {
        return new Selector("Root",
            new Sequence("Continue attack",
                new ConditionNode("Is attacking?", () => bb.currentAttack != null),
                new ActionNode("Run attack", RunAttack)),

            new Sequence("Start attack",
                new ConditionNode("Cooldown ready?", () => bb.cooldownTimer <= 0f),
                new ConditionNode("FacingPlayer?", IsFacingPlayer),
                new ActionNode("Choose attack", ChooseAttack),
                new ActionNode("Run attack", RunAttack)),

            new ActionNode("Chase player", ChasePlayer));
    }

    // ----------------attacks------------------

    // Scores every attack that is in range and off its own cooldown, turns the scores into
    // probabilities (softmax) and picks one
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

        bb.windupExtra = bb.GetWindupExtra(chosen);   // extra hold against a roll-spammer (0 if none)
        bb.windup = chosen.windup * bb.ddaWindupScale * (Enraged ? enrageWindupScale : 1f) + bb.windupExtra;
        bb.active = chosen.active;
        bb.recovery = chosen.recovery;

        // an attack only re-aims on its own when it has been delayed to catch a roll-spammer
        float ownTracking = bb.windupExtra > 0f ? chosen.baseTracking : 0f;
        bb.trackTurnSpeed = ownTracking + bb.GetTracking(chosen);

        EnterPhase(AttackPhase.Windup);
        return NodeState.Success;
    }

    // Utility score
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

    // Softmax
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

    // Runs the current attack through its three phases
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
                    SetColour(IdleColour);
                    bb.currentAttack = null;
                    bb.cooldownTimer = NextCooldown();
                    return NodeState.Success;
                }
                break;
        }

        return NodeState.Running;
    }

    // Gap between attacks
    float NextCooldown()
    {
        return attackCooldown * bb.cooldownScale * bb.ddaCooldownScale * (Enraged ? enrageCooldownScale : 1f);
    }

    // Walks towards the player; faster against a kiter (chaseSpeedScale) and when enraged.
    NodeState ChasePlayer()
    {
        Vector3 toPlayer = ToPlayerFlat();
        if (toPlayer.magnitude <= stopDistance) return NodeState.Success;

        float speed = moveSpeed * bb.chaseSpeedScale * (Enraged ? enrageMoveScale : 1f);
        transform.position += toPlayer.normalized * speed * Time.deltaTime;
        return NodeState.Running;
    }

    void FaceDirection(Vector3 dir, float speed)
    {
        if (dir.sqrMagnitude < 0.0001f) return;
        Quaternion target = Quaternion.LookRotation(dir, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, speed * Time.deltaTime);
    }

    // Tracking: turns the boss during an attack. During the windup it aims ahead, towards the
    // side the player usually dodges to
    void TrackDuringAttack()
    {
        Vector3 toPlayer = ToPlayerFlat();
        Vector3 lead = bb.phase == AttackPhase.Windup ? DodgeLeadOffset() : Vector3.zero;
        Vector3 aim = toPlayer + lead;
        FaceDirection(aim, bb.trackTurnSpeed);

        Vector3 eye = transform.position + Vector3.up;
        Debug.DrawRay(eye, transform.forward * 3f, Color.red);
        Debug.DrawLine(eye, eye + aim, Color.yellow);
        Debug.DrawLine(eye + toPlayer, eye + aim, Color.cyan);
    }

    // Offset towards the player's favoured dodge side.
    Vector3 DodgeLeadOffset()
    {
        if (bb.dodgeLead <= 0f) return Vector3.zero;

        Vector3 toBoss = -ToPlayerFlat();
        if (toBoss.sqrMagnitude < 0.0001f) return Vector3.zero;
        toBoss.Normalize();

        Vector3 dir;
        switch (bb.favouredDodge)
        {
            case DodgeDirection.Toward: dir = toBoss; break;
            case DodgeDirection.Away: dir = -toBoss; break;
            case DodgeDirection.Right: dir = Quaternion.Euler(0f, 90f, 0f) * toBoss; break;
            case DodgeDirection.Left: dir = Quaternion.Euler(0f, -90f, 0f) * toBoss; break;
            default: return Vector3.zero;
        }
        return dir * bb.dodgeLead;
    }

    // ------------FSM------------------
    // Normal -> Enraged when health drops below enrageAtHealth (one way, never goes back).
    // Any state -> Dead when health reaches 0.

    void OnDamaged(float amount, float remaining)
    {
        if (State == BossState.Normal && remaining <= ownHealth.maxHealth * enrageAtHealth)
            ChangeState(BossState.Enraged);
    }

    void OnDied() => ChangeState(BossState.Dead);

    void ChangeState(BossState next)
    {
        if (State == next) return;
        State = next;
        Debug.Log($"[{Time.time:0.00}] Boss | state -> {next}");

        switch (next)
        {
            case BossState.Enraged:
                // the enraged colour shows after the current attack, if one is running
                if (bb.currentAttack == null) SetColour(IdleColour);
                break;

            case BossState.Dead:
                if (bb.currentAttack != null)
                {
                    bb.currentAttack = null;
                    if (logger != null) logger.OnAttackFinished();
                }
                SetColour(deadColour);
                break;
        }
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

            if (h.TakeDamage(a.damage * bb.ddaDamageScale)) return true;
        }
        return false;
    }

    Vector3 ToPlayerFlat()
    {
        Vector3 d = player.position - transform.position;
        d.y = 0f;
        return d;
    }

    bool IsFacingPlayer()
    {
        return Vector3.Angle(transform.forward, ToPlayerFlat()) <= maxAttackAngle;
    }

    void SetColour(Color c)
    {
        if (rend == null) return;
        foreach (Renderer r in rend)
            if (r != null && r.enabled) r.material.color = c;
    }

    void OnGUI()
    {
        GUI.contentColor = Color.black;
        if (!bShowDebug || bb == null || bb.scores.Count == 0) return;

        float x = Screen.width - 340f;
        float y = 10f;
        GUI.Label(new Rect(x, y, 330f, 20f), $"Boss: {State}");
        foreach (AttackScore s in bb.scores)
        {
            y += 20f;
            string marker = s.bChosen ? ">" : " ";
            GUI.Label(new Rect(x, y, 330f, 20f),
                $"{marker} {s.attack.attackName}: score {s.score:0.00}  p {s.probability:P0}");
        }
    }

    void OnDrawGizmosSelected()
    {
        AttackData a = bb != null && bb.currentAttack != null ? bb.currentAttack
                     : (attacks != null && attacks.Length > 0 ? attacks[0] : null);
        if (a == null) return;

        Gizmos.color = bb != null && bb.currentAttack != null && bb.phase == AttackPhase.Active
            ? Color.red : Color.yellow;
        Gizmos.DrawWireSphere(transform.position + transform.forward * a.hitForwardOffset, a.hitRadius);
    }
}
