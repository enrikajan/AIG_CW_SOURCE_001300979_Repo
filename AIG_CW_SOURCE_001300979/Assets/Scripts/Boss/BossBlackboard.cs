using UnityEngine;

public enum AttackPhase
{
    Windup,
    Active,
    Recovery
}

public class BossBlackboard
{
    public float cooldownTimer;

    public AttackData currentAttack;   // null when the boss is not attacking
    public AttackData lastAttack;

    public AttackPhase phase;
    public float phaseTimer;
    public bool hitLanded;
}
