using UnityEngine;
using UnityEngine.SceneManagement;

// TESTING TOOL, not part of the game: runs the whole evaluation automatically
// Runs for each bot style
// labels each CVS and also toggles adaptation on and off
[DefaultExecutionOrder(100)]
public class EvaluationRunner : MonoBehaviour
{
    [Header("References")]
    public PlayerBot bot;
    public HabitInterpreter interpreter;
    public DifficultyDirector dda;
    public EncounterLogger logger;
    public Health playerHealth;
    public Health bossHealth;

    [Header("Batch")]
    public bool runBatch = false;
    public BotStyle[] styles = { BotStyle.RollSpammer, BotStyle.Kiter, BotStyle.ButtonMasher };
    public int runsPerSetting = 3;
    public float timeLimit = 90f;
    public float gameSpeed = 2f;
    public bool ddaEnabled = false;

    static int runIndex;
    static bool finished;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() { runIndex = 0; finished = false; }

    int TotalRuns => styles.Length * 2 * runsPerSetting;
    float timer;
    bool ending;
    string label = "";

    void Start()
    {
        if (!runBatch) return;

        if (finished || runIndex >= TotalRuns)
        {
            finished = true;
            bot.botEnabled = false;
            Time.timeScale = 1f;
            Debug.Log("[Runner] all runs finished");
            return;
        }

        // each play style does its ON runs, then its OFF runs
        int perStyle = 2 * runsPerSetting;
        BotStyle style = styles[runIndex / perStyle];
        bool adaptOn = runIndex % perStyle < runsPerSetting;
        int repeat = runIndex % runsPerSetting + 1;

        bot.botEnabled = true;
        bot.style = style;
        interpreter.adaptationEnabled = adaptOn;
        dda.ddaEnabled = ddaEnabled;

        label = $"{style}_{(adaptOn ? "on" : "off")}_{repeat}";
        logger.sessionLabel = label;

        Time.timeScale = gameSpeed;
        playerHealth.Died += EndRun;
        bossHealth.Died += EndRun;
        Debug.Log($"[Runner] run {runIndex + 1}/{TotalRuns}: {label}");
    }

    void OnDestroy()
    {
        if (playerHealth != null) playerHealth.Died -= EndRun;
        if (bossHealth != null) bossHealth.Died -= EndRun;
    }

    void Update()
    {
        if (!runBatch || finished || ending) return;
        timer += Time.deltaTime;
        if (timer >= timeLimit) EndRun();
    }

    void EndRun()
    {
        if (ending) return;
        ending = true;
        runIndex++;
        Invoke(nameof(Reload), 1f);
    }

    // reloading destroys the logger, which writes this run's CSV
    void Reload() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

    void OnGUI()
    {
        GUI.contentColor = Color.black;
        if (!runBatch) return;
        string text = finished ? "Evaluation finished" : $"Run {runIndex + 1}/{TotalRuns}: {label}";
        GUI.Label(new Rect(10, 160, 500, 20), text);
    }
}
