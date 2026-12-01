using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

public class EncounterLogger : MonoBehaviour
{
    [Header("References")]
    public Transform boss;
    public Transform player;
    public PlayerController playerController;
    public PlayerAttack playerAttack;
    public Health playerHealth;
    public Health bossHealth;

    [Header("Output")]
    public string sessionLabel = "test";   // file name
    public bool writeCsv = true;
    public bool logPhases = true;          // print every phase?

    public IReadOnlyList<EncounterRecord> Records => records;
    public event Action<EncounterRecord> EncounterRecorded;

    float startYaw;

    struct DodgeEvent
    {
        public float time;
        public DodgeDirection direction;
    }

    readonly List<EncounterRecord> records = new List<EncounterRecord>();
    readonly List<DodgeEvent> dodges = new List<DodgeEvent>();

    EncounterRecord current;
    AttackPhase phase;
    float activeStartTime = float.NaN;
    int nextIndex;

    void OnEnable()
    {
        if (playerController != null) playerController.Dodged += OnPlayerDodged;
        if (playerAttack != null)
        {
            playerAttack.AttackStarted += OnPlayerAttackStarted;
            playerAttack.PhaseEntered += OnPlayerPhase;
            playerAttack.AttackEnded += OnPlayerAttackEnded;
        }
        if (playerHealth != null) { playerHealth.Damaged += OnPlayerDamaged; playerHealth.Died += Finalise; }
        if (bossHealth != null) { bossHealth.Damaged += OnBossDamaged; bossHealth.Died += Finalise; }
    }

    void OnDisable()
    { 
        if (playerController != null) playerController.Dodged -= OnPlayerDodged;
        if (playerAttack != null)
        {
            playerAttack.AttackStarted -= OnPlayerAttackStarted;
            playerAttack.PhaseEntered -= OnPlayerPhase;
            playerAttack.AttackEnded -= OnPlayerAttackEnded;
        }
        if (playerHealth != null) { playerHealth.Damaged -= OnPlayerDamaged; playerHealth.Died -= Finalise; }
        if (bossHealth != null) { bossHealth.Damaged -= OnBossDamaged; bossHealth.Died -= Finalise; }
    }

    void OnDestroy()
    {
        Finalise();
        WriteCsv();
    }

    // ----------------called by BossBrain---------------------------------

    public void OnPhaseEntered(AttackPhase newPhase, AttackData attack, float windupExtra = 0f)
    {
        phase = newPhase;
        LogPhase("Boss", attack.attackName, newPhase.ToString().ToUpper());

        if (newPhase == AttackPhase.Windup)
            Begin(attack, windupExtra);
        else if (newPhase == AttackPhase.Active && current != null)
            activeStartTime = Time.time;
        else if (newPhase == AttackPhase.Recovery && current != null)
            current.turned = Mathf.DeltaAngle(startYaw, boss.eulerAngles.y);
    }

    public void OnAttackFinished()
    {
        LogPhase("Boss", "-", "IDLE");
        Finalise();
    }

    // -------------------recording------------------------------

    void Begin(AttackData attack, float windupExtra)
    {

        Finalise();   // closes the previous one if it never finished

        Vector3 toPlayer = player.position - boss.position;
        toPlayer.y = 0f;

        current = new EncounterRecord
        {
            index = nextIndex++,
            time = Time.time,
            attackName = attack.attackName,
            distance = toPlayer.magnitude,
            angle = Vector3.SignedAngle(boss.forward, toPlayer, Vector3.up),
            windupExtra = windupExtra,
            bossState = boss.GetComponent<BossBrain>().State.ToString(),
            bossHealthAtStart = bossHealth != null ? bossHealth.currentHealth : 0f,
        };

        dodges.Clear();
        activeStartTime = float.NaN;

        startYaw = boss.eulerAngles.y;
    }

    void OnPlayerDodged(Vector3 dodgeDirection)
    {
        // dodges only count before the recovery phase starts
        if (current == null || phase == AttackPhase.Recovery) return;

        dodges.Add(new DodgeEvent
        {
            time = Time.time,
            direction = Classify(dodgeDirection, boss.position - player.position)
        });
    }

    void OnPlayerAttackStarted()
    {
        if (current == null) return;

        if (phase == AttackPhase.Recovery) current.counterAttacked = true;
        else current.attackedBeforeHit = true;
    }

    void OnPlayerDamaged(float amount, float remaining)
    {
        if (current != null) current.damageToPlayer += amount;
    }

    void OnBossDamaged(float amount, float remaining)
    {
        if (current != null) current.damageToBoss += amount;
    }

    void Finalise()
    {
        if (current == null) return;

        EncounterRecord r = current;
        current = null;

        // Use the dodge closest to the hit frame.
        if (!float.IsNaN(activeStartTime) && dodges.Count > 0)
        {
            DodgeEvent best = dodges[0];
            foreach (DodgeEvent d in dodges)
            {
                if (Mathf.Abs(d.time - activeStartTime) < Mathf.Abs(best.time - activeStartTime))
                    best = d;
            }
            r.dodged = true;
            r.dodgeDirection = best.direction;
            r.dodgeOffset = best.time - activeStartTime;
        }

        if (r.damageToPlayer > 0f) r.response = PlayerResponse.Hit;
        else if (r.dodged) r.response = PlayerResponse.Dodged;
        else r.response = PlayerResponse.Ignored;

        records.Add(r);
        EncounterRecorded?.Invoke(r);

        Debug.Log($"[Encounter {r.index}] {r.attackName} | dist {r.distance:0.0} angle {r.angle:0} | " +
                  $"{r.response} | dodge {r.dodgeDirection} offset {FormatOffset(r.dodgeOffset)} | " +
                  $"dmg to player {r.damageToPlayer:0} boss {r.damageToBoss:0} | " +
                  $"counter {r.counterAttacked}");
    }

    // dodge direction relative to the boss
    static DodgeDirection Classify(Vector3 dodgeDir, Vector3 toBoss)
    {
        dodgeDir.y = 0f;
        toBoss.y = 0f;
        if (dodgeDir.sqrMagnitude < 0.0001f || toBoss.sqrMagnitude < 0.0001f)
            return DodgeDirection.None;

        float angle = Vector3.SignedAngle(toBoss, dodgeDir, Vector3.up);
        float abs = Mathf.Abs(angle);

        if (abs <= 45f) return DodgeDirection.Toward;
        if (abs >= 135f) return DodgeDirection.Away;
        return angle > 0f ? DodgeDirection.Right : DodgeDirection.Left;
    }

    // ----------------output---------------------------------

    // 1 CSV per play session
    void WriteCsv()
    {
        if (!writeCsv) return;

        string dir = Path.Combine(Application.dataPath, "..", "EncounterLogs");
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir,
            $"encounters_{sessionLabel}_{DateTime.Now:yyyyMMdd_HHmmss}.csv");

        var sb = new StringBuilder();
        sb.AppendLine("index,time,attack,distance,angle,response,damageToPlayer,damageToBoss," +
                      "dodged,dodgeDirection,dodgeOffset,attackedBeforeHit,counterAttacked,windupExtra," +
                      "turned,bossState,bossHealthAtStart");

        foreach (EncounterRecord r in records)
        {
            sb.AppendLine(string.Join(",",
                r.index,
                F(r.time),
                r.attackName,
                F(r.distance),
                F(r.angle),
                r.response,
                F(r.damageToPlayer),
                F(r.damageToBoss),
                r.dodged,
                r.dodgeDirection,
                float.IsNaN(r.dodgeOffset) ? "" : F(r.dodgeOffset),
                r.attackedBeforeHit,
                r.counterAttacked,
                F(r.windupExtra),
                F(r.turned),
                r.bossState,
                F(r.bossHealthAtStart)));
        }

        File.WriteAllText(file, sb.ToString());
        Debug.Log($"[Encounter] Wrote {records.Count} encounters to {Path.GetFullPath(file)}");
    }

    static string F(float v) => v.ToString("0.000", CultureInfo.InvariantCulture);

    static string FormatOffset(float v) => float.IsNaN(v) ? "-" : v.ToString("0.00") + "s";

    void LogPhase(string who, string attackName, string phaseName)
    {
        if (logPhases) Debug.Log($"[{Time.time:0.00}] {who} | {attackName} | {phaseName}");
    }

    void OnPlayerPhase(AttackPhase p, AttackData a) => LogPhase("Player", a.attackName, p.ToString().ToUpper());
    void OnPlayerAttackEnded() => LogPhase("Player", "-", "IDLE");
}

public enum PlayerResponse
{
    Hit,
    Dodged,
    Ignored    // no damage and no dodge
}

public enum DodgeDirection //relative to the boss
{
    None,
    Toward,    // dodged towards the boss
    Away,      // dodged away from the boss
    Left,
    Right
}

public class EncounterRecord //boss attack and player response
{
    public int index;
    public float time;               // when the windup began
    public string attackName;

    //context at the start of the attack
    public float distance;           // player distance when the attack started
    public float angle;              // player angle from the boss's facing degrees

    // response
    public PlayerResponse response;
    public bool dodged;
    public DodgeDirection dodgeDirection;
    public float dodgeOffset = float.NaN;   // dodge start minus hit-frame start, seconds. NaN = no dodge
    public bool attackedBeforeHit;   // player attacked during windup or active
    public bool counterAttacked;     // player attacked during the boss's recovery

    // outcome
    public float damageToPlayer;
    public float damageToBoss;       // damage the boss took until its recovery ended
    public float windupExtra;        // seconds the boss added to the windup (adaptive delay)
    public float turned;             // degrees the boss turned during windup + active (+ = to its right)

    public string bossState;         // Normal or Enraged when the attack started
    public float bossHealthAtStart;
    
}
