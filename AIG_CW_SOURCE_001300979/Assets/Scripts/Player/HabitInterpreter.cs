using UnityEngine;

public class HabitInterpreter : MonoBehaviour
{
    [Header("References")]
    public PlayerModel model;
    public BossBrain boss;
    public PlayerController player;

    [Header("Adaptation")]
    public bool adaptationEnabled = true;
    public float maxBonus = 1.5f;
    public float updateInterval = 0.25f;
    public bool showDebug = true;
    public float delayMargin = 0.1f;
    public float maxWindupExtra = 0.4f;

    [Header("Tracking")]
    public float maxTrackTurn = 180f;
    public float maxDodgeLead = 2f;

    public float maxCooldownCut = 0.5f; //roll-spam halves gap between attacks
    public float maxChaseBoost = 0.5f; //chases a kiter 50% faster

    public float RollSpam { get; private set; }
    public float SideBias { get; private set; }
    public float Kiter { get; private set; }
    public float Delay { get; private set; }

    float timer;

    void Update()
    {
        if (model == null || boss == null || boss.Blackboard == null) return;

        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = updateInterval;

        Interpret();
        Decide(boss.Blackboard);
    }

    void Interpret()
    {
        RollSpam = model.DodgeRate * model.Confidence
                 * model.TimingConsistency * model.TimingConfidence;

        SideBias = model.DirectionBias * model.DirectionConfidence;

        float far = model.RangeShare(PlayerModel.RangeBand.Far);
        Kiter = Mathf.Clamp01((far - 1f / 3f) / (2f / 3f)) * model.RangeConfidence;
    }

    void Decide(BossBlackboard bb)
    {
        bb.playerModelBonus.Clear();
        bb.windupExtraFor.Clear();
        bb.trackingFor.Clear();
        bb.dodgeLead = 0f;
        bb.cooldownScale = 1f;
        bb.chaseSpeedScale = 1f;
        Delay = 0f;
        if (!adaptationEnabled) return;

        float b = bb.adaptationBudget;
        float rs = RollSpam * b;
        float sb = SideBias * b;
        float k = Kiter * b;

        foreach (AttackData a in boss.attacks)
        {
            if (a == null) continue;
            float counter = rs * a.vsRollSpam + sb * a.vsSideBias + k * a.vsKiter;
            bb.playerModelBonus[a] = 1f + maxBonus * Mathf.Clamp01(counter);
        }

        bb.cooldownScale = 1f - maxCooldownCut * rs;
        bb.chaseSpeedScale = 1f + maxChaseBoost * k;

        bb.favouredDodge = model.FavouredDirection;
        bb.dodgeLead = maxDodgeLead * sb;

        foreach (AttackData a in boss.attacks)
        {
            if (a == null) continue;
            bb.trackingFor[a] = maxTrackTurn * (sb * a.vsSideBias + k * a.vsKiter);
        }

        if (player == null) return;

        float needed = model.TimingMean + player.invincibleDuration + delayMargin;
        Delay = Mathf.Clamp(needed, 0f, maxWindupExtra);

        float gate = Mathf.InverseLerp(0.15f, .3f, rs);

        foreach (AttackData a in boss.attacks)
        {
            if (a == null) continue;
            bb.windupExtraFor[a] = Delay * gate * a.vsRollSpam;
        }

    }

    void OnGUI()
    {
        GUI.contentColor = Color.black;
        if (!showDebug) return;
        GUI.Label(new Rect(10, 100, 800, 20),
            $"Habits: roll-spam {RollSpam:0.00} | side bias {SideBias:0.00} ({model.FavouredDirection}) | " +
            $"kiter {Kiter:0.00} | adaptation {(adaptationEnabled ? "ON" : "OFF")}");
    }
}