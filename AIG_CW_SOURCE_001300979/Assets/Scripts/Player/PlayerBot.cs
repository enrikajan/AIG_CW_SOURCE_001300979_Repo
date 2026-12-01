using UnityEngine;

public enum BotStyle { RollSpammer, Kiter, ButtonMasher }

[DefaultExecutionOrder(-50)]   // decide before PlayerController and PlayerAttack read the input
public class PlayerBot : MonoBehaviour
{
    [Header("References")]
    public BossBrain boss;
    public PlayerController controller;
    public PlayerAttack attack;

    [Header("Bot")]
    public bool botEnabled = false;
    public BotStyle style = BotStyle.RollSpammer;
    public float attackReach = 2.5f;

    [Header("Roll spammer")]
    public float rollSpamRange = 2f;
    public float dodgeLead = 0.1f;
    public float dodgeJitter = 0.03f;  // a little human like variation
    public bool randomSide = false;
    public DodgeDirection rollSide = DodgeDirection.Left;

    [Header("Kiter")]
    public float kiteDistance = 7f;
    public float pokeRange = 3.5f;

    [Header("Button masher")]
    public float mashRange = 1.5f;

    bool wasAttacking, dodgedThisAttack;
    float plannedDodgeTime;

    void Update()
    {
        controller.botControlled = botEnabled;
        attack.botControlled = botEnabled;
        attack.botFaceTarget = boss.transform;
        if (!botEnabled || boss.Blackboard == null) return;

        BossBlackboard bb = boss.Blackboard;
        Vector3 toBoss = boss.transform.position - transform.position;
        toBoss.y = 0f;
        float dist = toBoss.magnitude;
        Vector3 dir = dist > 0.01f ? toBoss / dist : Vector3.forward;

        TrackBossAttack(bb);

        switch (style)
        {
            case BotStyle.RollSpammer: RollSpammer(bb, dir, dist); break;
            case BotStyle.Kiter: Kiter(bb, dir, dist); break;
            case BotStyle.ButtonMasher: ButtonMasher(dir, dist); break;
        }
    }

    // ----------------styles------------------

    // stands close, dodges on the normal beat of every attack, always to the same side
    void RollSpammer(BossBlackboard bb, Vector3 dir, float dist)
    {
        Keep(dir, dist, rollSpamRange, 0.3f);
        if (DodgeDue(bb))
        {
            DodgeDirection side = randomSide
                ? (Random.value < 0.5f ? DodgeDirection.Left : DodgeDirection.Right)
                : rollSide;
            Dodge(SideOf(dir, side));
            return;
        }
        if (BossOpen(bb) && dist <= attackReach) attack.BotAttack();
    }

    // keeps far away, steps in for a hit only when the boss is recovering nearby
    void Kiter(BossBlackboard bb, Vector3 dir, float dist)
    {
        if (BossOpen(bb) && dist <= pokeRange)
        {
            controller.botMove = dist > attackReach ? dir : Vector3.zero;
            if (dist <= attackReach) attack.BotAttack();
            return;
        }
        if (DodgeDue(bb) && dist < pokeRange) { Dodge(-dir); return; }

        // curving sideways so walls dont trap it
        Vector3 side = Quaternion.Euler(0f, 90f, 0f) * dir;
        controller.botMove = dist < kiteDistance ? (-dir + side * 0.6f).normalized : Vector3.zero;
    }

    // stays close and attacks nonstop, never dodges
    void ButtonMasher(Vector3 dir, float dist)
    {
        controller.botMove = dist > mashRange ? dir : Vector3.zero;
        attack.BotAttack();
    }

    // ----------------helpers------------------

    void TrackBossAttack(BossBlackboard bb)
    {
        bool attacking = bb.currentAttack != null;
        if (attacking && !wasAttacking)
        {
            dodgedThisAttack = false;
            plannedDodgeTime = bb.currentAttack.windup - dodgeLead + Random.Range(-dodgeJitter, dodgeJitter);
        }
        wasAttacking = attacking;
    }

    bool BossOpen(BossBlackboard bb) => bb.currentAttack != null && bb.phase == AttackPhase.Recovery;

    bool DodgeDue(BossBlackboard bb) =>
        bb.currentAttack != null && bb.phase == AttackPhase.Windup && !dodgedThisAttack
        && bb.phaseTimer >= plannedDodgeTime && controller.CanDodge;

    void Dodge(Vector3 worldDir)
    {
        Debug.Log($"[Bot] dodge requested, CanDodge {controller.CanDodge}");
        controller.botMove = worldDir;   // the dodge goes in the move direction
        controller.BotDodge();
        dodgedThisAttack = true;
    }

    void Keep(Vector3 dir, float dist, float want, float tolerance)
    {
        if (dist > want + tolerance) controller.botMove = dir;
        else if (dist < want - tolerance) controller.botMove = -dir;
        else controller.botMove = Vector3.zero;
    }

    static Vector3 SideOf(Vector3 toBossDir, DodgeDirection side)
    {
        switch (side)
        {
            case DodgeDirection.Left: return Quaternion.Euler(0f, -90f, 0f) * toBossDir;
            case DodgeDirection.Right: return Quaternion.Euler(0f, 90f, 0f) * toBossDir;
            case DodgeDirection.Toward: return toBossDir;
            default: return -toBossDir;
        }
    }
}