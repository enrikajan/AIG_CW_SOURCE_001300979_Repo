using UnityEngine;
using UnityEngine.InputSystem;

public class PauseMenu : MonoBehaviour
{
    [Header("UI")]
    public GameObject pauseMenu;

    [Header("Turned off while paused")]
    public Behaviour[] pauseThese;

    public static bool IsPaused { get; private set; }

    float savedTimeScale = 1f;
    bool[] wasEnabled;

    void Start()
    {
        IsPaused = false;
        Time.timeScale = 1f;
        if (pauseMenu != null) pauseMenu.SetActive(false);
    }

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (IsPaused) Resume(); else Pause();
        }
    }

    public void Pause()
    {
        IsPaused = true;
        savedTimeScale = Time.timeScale;
        Time.timeScale = 0f;

        // remember what was on, so a dead player's controls stay off after resuming
        wasEnabled = new bool[pauseThese.Length];
        for (int i = 0; i < pauseThese.Length; i++)
        {
            if (pauseThese[i] == null) continue;
            wasEnabled[i] = pauseThese[i].enabled;
            pauseThese[i].enabled = false;
        }

        if (pauseMenu != null) pauseMenu.SetActive(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void Resume()
    {
        IsPaused = false;
        Time.timeScale = savedTimeScale;

        for (int i = 0; i < pauseThese.Length; i++)
            if (pauseThese[i] != null) pauseThese[i].enabled = wasEnabled[i];

        if (pauseMenu != null) pauseMenu.SetActive(false);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
