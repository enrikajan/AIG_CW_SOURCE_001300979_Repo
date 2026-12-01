using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Win/lose flow: on a death it stops the fight and shows the result; R restarts the scene.
public class GameFlow : MonoBehaviour
{
    [Header("References")]
    public Health playerHealth;
    public Health bossHealth;

    string message = "";
    bool ended;

    void Start()
    {
        if (playerHealth != null) playerHealth.Died += OnPlayerDied;
        if (bossHealth != null) bossHealth.Died += OnBossDied;
    }

    void OnDestroy()
    {
        if (playerHealth != null) playerHealth.Died -= OnPlayerDied;
        if (bossHealth != null) bossHealth.Died -= OnBossDied;
    }

    void OnPlayerDied()
    {
        End("YOU DIED");

        var move = playerHealth.GetComponent<PlayerController>();
        if (move != null) move.enabled = false;
        var attack = playerHealth.GetComponent<PlayerAttack>();
        if (attack != null) { attack.StopAllCoroutines(); attack.enabled = false; }

        StopBoss();
    }

    void OnBossDied()
    {
        End("BOSS DEFEATED");
        StopBoss();
    }

    void StopBoss()
    {
        if (bossHealth == null) return;
        var boss = bossHealth.GetComponent<BossBrain>();
        if (boss != null) boss.enabled = false;
    }

    void End(string text)
    {
        if (ended) return;
        ended = true;
        message = text;
    }

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    void OnGUI()
    {
        GUI.contentColor = Color.black;
        if (!ended) return;

        var style = new GUIStyle(GUI.skin.label)
        {
            fontSize = 48,
            alignment = TextAnchor.MiddleCenter
        };
        GUI.Label(new Rect(0, Screen.height * 0.35f, Screen.width, 80), message, style);

        style.fontSize = 22;
        GUI.Label(new Rect(0, Screen.height * 0.35f + 80, Screen.width, 40), "Press R to restart", style);
    }
}
