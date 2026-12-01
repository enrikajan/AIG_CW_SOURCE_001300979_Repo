using UnityEngine;

//(DDA
// Reads skill and frustration from FightStats and works out one difficulty value
// scales the boss's cooldown, damage and windup
// HabitInterpreter decides HOW to counter; this decides HOW HARD.
public class DifficultyDirector : MonoBehaviour
{
    [Header("References")]
    public FightStats stats;
    public BossBrain boss;

    [Header("DDA")]
    public bool ddaEnabled = true;            // off = no difficulty changes (used for the evaluation)
    public float maxCooldownChange = 0.3f;    // +% time between attacks
    public float maxDamageChange = 0.25f;     // +% damage
    public float maxWindupChange = 0.15f;     // +% windup (reaction time)
    public float changePerSecond = 0.1f;      // how fast difficulty drifts

    [Header("Adaptation budget")]
    [Range(0f, 1f)] public float minBudget = 0.3f;   // at full frustration, only 30% of the habit counters remain
    public bool showDebug = true;

    public float Difficulty { get; private set; }   // current value, drifts slowly towards Target
    public float Target { get; private set; }       // where difficulty is heading right now

    void Update()
    {
        if (stats == null || boss == null || boss.Blackboard == null) return;
        BossBlackboard bb = boss.Blackboard;

        if (!ddaEnabled)
        {
            Difficulty = 0f;
            bb.ddaCooldownScale = bb.ddaDamageScale = bb.ddaWindupScale = 1f;
            bb.adaptationBudget = 1f;
            return;
        }

        // skilled pushes harder, frustrated pulls back
        Target = Mathf.Clamp((stats.Skill - 0.5f) * 2f - stats.Frustration, -1f, 1f);
        Difficulty = Mathf.MoveTowards(Difficulty, Target, changePerSecond * Time.deltaTime);

        bb.ddaCooldownScale = 1f - maxCooldownChange * Difficulty;   // harder = shorter gaps
        bb.ddaDamageScale = 1f + maxDamageChange * Difficulty;   // harder = more damage
        bb.ddaWindupScale = 1f - maxWindupChange * Difficulty;   // harder = less time to react

        // reacts straight away (no drift), so a frustrated player gets relief at once
        bb.adaptationBudget = 1f - (1f - minBudget) * stats.Frustration;
    }

    void OnGUI()
    {
        GUI.contentColor = Color.black;
        if (!showDebug || boss == null || boss.Blackboard == null) return;
        BossBlackboard bb = boss.Blackboard;
        GUI.Label(new Rect(10, 140, 900, 20),
            $"DDA: difficulty {Difficulty:+0.00;-0.00} (target {Target:+0.00;-0.00}) | cd x{bb.ddaCooldownScale:0.00} " +
            $"dmg x{bb.ddaDamageScale:0.00} windup x{bb.ddaWindupScale:0.00} | budget {bb.adaptationBudget:0.00} | " +
            $"{(ddaEnabled ? "ON" : "OFF")}");
    }
}
