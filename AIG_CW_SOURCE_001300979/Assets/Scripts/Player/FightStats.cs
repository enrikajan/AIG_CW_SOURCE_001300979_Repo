using UnityEngine;

// Measures how well the fight is going for the player
// All counts fade over time (halfLife), so the values follow how the player is doing now
public class FightStats : MonoBehaviour
{
    [Header("References")]
    public EncounterLogger logger;
    public PlayerAttack playerAttack;
    public Health playerHealth;
    public Health bossHealth;

    [Header("Vars")]
    public float halfLife = 30f;    //old events count half after this many seconds
    public float struggleDmgPerMin = 60f;   //damage taken per min (frustration)
    public float fastPacePerMin = 60f;  //damage dealt per min (fast fight)
    public int streakForMaxFrustration = 3; //boss hits in a row
    public int deathsForMaxFrustration = 3;
    public bool showDebug = true;

    static int deaths;
    public static int Deaths => deaths;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() { deaths = 0; }

    float swings, hits; //player attacks started / landed
    float faced, avoided; //boss attacks faces / taken no damage
    float dmgTaken, dmgDealt;
    float fadedTime;
    int hitStreak; //boss attacks in a row that hit the player

    public float HitRate => swings > 0f ? hits / swings : 0f;
    public float AvoidRate => faced > 0f ? avoided / faced : 0f;
    public float DamageTakenPerMin => fadedTime > 1f ? dmgTaken / fadedTime * 60f : 0f;
    public float PacePerMin => fadedTime > 1f ? dmgDealt / fadedTime * 60f : 0f;

    public float Skill { get; private set; } = 0.5f;
    public float Frustration { get; private set; }

    void OnEnable()
    {
        if (playerAttack != null) playerAttack.AttackStarted += OnPlayerSwing;
        if (bossHealth != null) bossHealth.Damaged += OnBossDamaged;
        if (playerHealth != null) { playerHealth.Damaged += OnPlayerDamaged; playerHealth.Died += OnPlayerDied; }
        if (logger != null) logger.EncounterRecorded += OnEncounter;
    }

    void OnDisable()
    {
        if (playerAttack != null) playerAttack.AttackStarted -= OnPlayerSwing;
        if (bossHealth != null) bossHealth.Damaged -= OnBossDamaged;
        if (playerHealth != null) { playerHealth.Damaged -= OnPlayerDamaged; playerHealth.Died -= OnPlayerDied; }
        if (logger != null) logger.EncounterRecorded -= OnEncounter;
    }

    void OnPlayerSwing() => swings += 1f;
    void OnBossDamaged(float amount, float remaining) { hits += 1f; dmgDealt += amount; }
    void OnPlayerDamaged(float amount, float remaining) => dmgTaken += amount;
    void OnPlayerDied() => deaths++;

    void OnEncounter(EncounterRecord r)
    {
        faced += 1f;
        if (r.damageToPlayer <= 0f) avoided += 1f;
        hitStreak = r.response == PlayerResponse.Hit ? hitStreak + 1 : 0;
    }

    void Update()
    {
        float dt = Time.deltaTime;

        float f = Mathf.Pow(0.5f, dt / halfLife);
        swings *= f; hits *= f; faced *= f; avoided *= f;
        dmgTaken *= f; dmgDealt *= f;
        fadedTime = fadedTime * f + dt;

        UpdateSkill();
        UpdateFrustration();
    }

    void UpdateSkill()
    {
        float notHurt = 1f - Mathf.Clamp01(DamageTakenPerMin / struggleDmgPerMin);
        float pace = Mathf.Clamp01(PacePerMin / fastPacePerMin);
        float raw = (HitRate + AvoidRate + notHurt + pace) / 4f;

        float confidence = faced / (faced + 4f);
        Skill = Mathf.Lerp(0.5f, raw, confidence);
    }

    // weighted mix: hit streak 40%, low health 40%, deaths 20%
    void UpdateFrustration()
    {
        float streak = Mathf.Clamp01((float)hitStreak / streakForMaxFrustration);
        float health = playerHealth != null ? playerHealth.currentHealth / playerHealth.maxHealth : 1f;
        float lowHealth = Mathf.Clamp01((0.5f - health) / 0.5f);
        float deathPart = Mathf.Clamp01((float)deaths / deathsForMaxFrustration);

        Frustration = Mathf.Clamp01(0.4f * streak + 0.4f * lowHealth + 0.2f * deathPart);
    }

    void OnGUI()
    {
        GUI.contentColor = Color.black;
        if (!showDebug) return;
        GUI.Label(new Rect(10, 120, 900, 20),
            $"Stats: hit rate {HitRate:P0} | avoid {AvoidRate:P0} | dmg taken {DamageTakenPerMin:0}/min | " +
            $"pace {PacePerMin:0}/min | SKILL {Skill:0.00} | streak {hitStreak} deaths {deaths} | FRUSTRATION {Frustration:0.00}");
    }
}
