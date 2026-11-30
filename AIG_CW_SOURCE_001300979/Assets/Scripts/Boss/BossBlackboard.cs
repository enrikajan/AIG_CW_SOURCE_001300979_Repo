using UnityEngine;
using System.Collections.Generic;

public enum AttackPhase
{
    Windup,
    Active,
    Recovery
}

public class AttackScore
{ 
    public AttackData attack;
    public float score; //utility score
    public float probability; //softmax
    public bool bChosen;
    
}

public class BossBlackboard
{
    public float cooldownTimer;

    public AttackData currentAttack;   // null when the boss is not attacking
    public AttackData lastAttack;

    public AttackPhase phase;
    public float phaseTimer;
    public bool bHitLanded;

    public float trackTurnSpeed;
    public DodgeDirection favouredDodge;
    public float dodgeLead;

    public float cooldownScale = 1f;
    public float chaseSpeedScale = 1f;

    //DifficultyDirector 1 = normal
    public float ddaCooldownScale = 1f;
    public float ddaDamageScale = 1f;
    public float ddaWindupScale = 1f;
    public float adaptationBudget = 1f;

    public readonly List<AttackScore> scores = new List<AttackScore>(); //last decision
    public readonly Dictionary<AttackData, float> lastUsed = new Dictionary<AttackData, float>();

    public readonly Dictionary<AttackData, float> playerModelBonus = new Dictionary<AttackData, float>();
    public readonly Dictionary<AttackData, float> trackingFor = new Dictionary<AttackData, float>();

    public float GetBonus(AttackData a)
    {
        return playerModelBonus.TryGetValue(a, out float b) ? b : 1f;
    }

    public float GetTracking (AttackData a)
    {
        return trackingFor.TryGetValue(a, out float t) ? t : 0f;
    }

    public float windup, active, recovery;
    public float windupExtra;

    public readonly Dictionary<AttackData, float> windupExtraFor = new Dictionary<AttackData, float>();

    public float GetWindupExtra(AttackData a)
    {
        return windupExtraFor.TryGetValue(a, out float e) ? e : 0f;
    }

}
