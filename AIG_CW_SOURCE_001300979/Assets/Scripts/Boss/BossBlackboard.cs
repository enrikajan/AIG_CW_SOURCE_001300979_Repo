using UnityEngine;
using System.Collections.Generic;

// The three phases of every attack, for the boss and the player alike.
public enum AttackPhase
{
    Windup,
    Active,
    Recovery
}

// One attack's result from the boss's last decision (shown in the debug readout).
public class AttackScore
{
    public AttackData attack;
    public float score; //utility score
    public float probability; //softmax
    public bool bChosen;
    
}

public class BossBlackboard
{
    public float cooldownTimer; //used in BossBrain

    public AttackData currentAttack;

    public AttackPhase phase;
    public float phaseTimer;
    public bool bHitLanded;

    // --- habit counters ---
    public float trackTurnSpeed;
    public DodgeDirection favouredDodge;   // the side the player usually dodges to
    public float dodgeLead;

    public float cooldownScale = 1f;       // tempo: below 1 = less time between attacks
    public float chaseSpeedScale = 1f;     // above 1 = chases faster (against a kiter)

    // --- DDA ---
    public float ddaCooldownScale = 1f;
    public float ddaDamageScale = 1f;
    public float ddaWindupScale = 1f;
    public float adaptationBudget = 1f;

    public readonly List<AttackScore> scores = new List<AttackScore>(); //last decision

    public readonly Dictionary<AttackData, float> lastUsed = new Dictionary<AttackData, float>();

    public readonly Dictionary<AttackData, float> playerModelBonus = new Dictionary<AttackData, float>();   // utility multiplier
    public readonly Dictionary<AttackData, float> trackingFor = new Dictionary<AttackData, float>();        // turn speed

    public float GetBonus(AttackData a)
    {
        return playerModelBonus.TryGetValue(a, out float b) ? b : 1f;
    }

    public float GetTracking (AttackData a)
    {
        return trackingFor.TryGetValue(a, out float t) ? t : 0f;
    }

    public float windup, active, recovery;
    public float windupExtra;   // seconds added to this attack's windup against a roll-spammer

    public readonly Dictionary<AttackData, float> windupExtraFor = new Dictionary<AttackData, float>();

    public float GetWindupExtra(AttackData a)
    {
        return windupExtraFor.TryGetValue(a, out float e) ? e : 0f;
    }

}
