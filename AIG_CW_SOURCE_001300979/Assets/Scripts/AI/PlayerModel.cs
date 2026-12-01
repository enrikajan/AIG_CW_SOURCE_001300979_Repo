using UnityEngine;

// measured habits.
// the model follows changes in how the player plays,

public class PlayerModel : MonoBehaviour
{
    public EncounterLogger logger;
    [Range(0.5f, 0.99f)] public float memory = 0.95f;   // weight kept by old samples each new encounter
    public float samplesForHalfConfidence = 4f;          // samples needed for a confidence of 0.5
    public float maxTimingSpread = 0.3f;                 // timing spread (s) that counts as "not consistent at all"
    public bool showDebug = true;

    // faded sample counts and sums
    float encounterW, dodgeW;                  // dodge rate
    float timingW, timingSum, timingSumSq;     // dodge timing
    readonly float[] dirW = new float[5];      // dodge direction

    [Header("Range")]
    public Transform bossTransform;
    public Transform playerTransform;
    public float nearMax = 3f;           // within the boss's melee reach
    public float midMax = 4.5f;          // beyond this counts as far
    public float rangeHalfLife = 20f;    // seconds for old range time to count half

    public enum RangeBand { Near, Mid, Far }
    readonly float[] rangeW = new float[3];

    // share of boss attacks the player dodged
    public float DodgeRate => encounterW > 0f ? dodgeW / encounterW : 0f;
    // average dodge time relative to the normal hit frame (negative = early)
    public float TimingMean => timingW > 0f ? timingSum / timingW : 0f;

    // 1 = always dodges at the same moment (an exploitable rhythm), 0 = varied timing
    public float TimingConsistency
    {
        get
        {
            if (timingW <= 0f) return 0f;
            float variance = Mathf.Max(0f, timingSumSq / timingW - TimingMean * TimingMean);
            return 1f - Mathf.Clamp01(Mathf.Sqrt(variance) / maxTimingSpread);
        }
    }

    // the side the player dodges to most
    public DodgeDirection FavouredDirection
    {
        get
        {
            DodgeDirection best = DodgeDirection.None;
            float bestW = 0f;
            for (int i = 0; i < dirW.Length; i++)
                if (dirW[i] > bestW) { bestW = dirW[i]; best = (DodgeDirection)i; }
            return best;
        }
    }

    // 0 = dodges evenly to all sides, 1 = always the same side
    public float DirectionBias
    {
        get
        {
            float total = 0f;
            foreach (float w in dirW) total += w;
            if (total <= 0f) return 0f;
            float top = dirW[(int)FavouredDirection] / total;
            return Mathf.Clamp01((top - 0.25f) / 0.75f);
        }
    }

    public float Confidence => encounterW / (encounterW + samplesForHalfConfidence);        // all attacks
    public float TimingConfidence => timingW / (timingW + samplesForHalfConfidence);        // timed dodges only
    // dodges with a direction only
    public float DirectionConfidence
    {
        get
        {
            float total = 0f;
            foreach (float w in dirW) total += w;
            return total / (total + samplesForHalfConfidence);
        }
    }

    void OnEnable()
    {
        if (logger == null) logger = GetComponent<EncounterLogger>();
        if (logger != null) logger.EncounterRecorded += OnEncounter;
    }
    void OnDisable() { if (logger != null) logger.EncounterRecorded -= OnEncounter; }

    void OnEncounter(EncounterRecord r)
    {
        // fade the old samples, then add the new one
        encounterW = encounterW * memory + 1f;
        dodgeW = dodgeW * memory + (r.dodged ? 1f : 0f);
        if (!r.dodged) return;

        if (!float.IsNaN(r.dodgeOffset))
        {
            float offset = r.dodgeOffset + r.windupExtra;
            timingW = timingW * memory + 1f;
            timingSum = timingSum * memory + offset;
            timingSumSq = timingSumSq * memory + offset * offset;
        }

        for (int i = 0; i < dirW.Length; i++) dirW[i] *= memory;
        if (r.dodgeDirection != DodgeDirection.None) dirW[(int)r.dodgeDirection] += 1f;
    }

    // share of recent time spent in a range band (near / mid / far)
    public float RangeShare(RangeBand b)
    {
        float total = rangeW[0] + rangeW[1] + rangeW[2];
        return total > 0f ? rangeW[(int)b] / total : 0f;
    }

    public RangeBand FavouredRange
    {
        get
        {
            int best = 0;
            for (int i = 1; i < 3; i++) if (rangeW[i] > rangeW[best]) best = i;
            return (RangeBand)best;
        }
    }

    public float RangeConfidence
    {
        get
        {
            float total = rangeW[0] + rangeW[1] + rangeW[2];
            return total / (total + 10f);   // about 10 faded seconds for half trust
        }
    }

    // Range habit measured continuously 
    void Update()
    {
        if (bossTransform == null || playerTransform == null) return;

        // fade old time, then add this frame
        float fade = Mathf.Pow(0.5f, Time.deltaTime / rangeHalfLife);
        for (int i = 0; i < 3; i++) rangeW[i] *= fade;

        Vector3 d = bossTransform.position - playerTransform.position;
        d.y = 0f;
        float dist = d.magnitude;
        RangeBand band = dist < nearMax ? RangeBand.Near : dist < midMax ? RangeBand.Mid : RangeBand.Far;
        rangeW[(int)band] += Time.deltaTime;
    }

    void OnGUI()
    {
        GUI.contentColor = Color.black;
        if (!showDebug) return;
        GUI.Label(new Rect(10, 60, 600, 20),
            $"Model: dodge rate {DodgeRate:P0} | timing {TimingMean:0.00}s, consistency {TimingConsistency:0.00} (conf {TimingConfidence:0.00}) | " +
            $"favours {FavouredDirection}, bias {DirectionBias:0.00} | confidence {Confidence:0.00}");

        GUI.Label(new Rect(10, 80, 600, 20),
    $"Range: near {RangeShare(RangeBand.Near):P0}  mid {RangeShare(RangeBand.Mid):P0}  " +
    $"far {RangeShare(RangeBand.Far):P0}  favours {FavouredRange}  conf {RangeConfidence:0.00}");
    }
}
