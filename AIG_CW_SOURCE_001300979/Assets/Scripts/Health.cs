using System;
using UnityEngine;

public class Health : MonoBehaviour
{
    public float maxHealth = 100f;

    public float currentHealth { get; private set; }
    public bool bIsDead => currentHealth <= 0f;

    public event Action<float, float> Damaged;
    public event Action Died;

    PlayerController player;

    private void Awake()
    {
        currentHealth = maxHealth;
        player = GetComponent<PlayerController>();
    }

    public bool TakeDamage(float damageAmount)
    {
        if (bIsDead) return false;
        if (player != null && player.bIsInvincible) return false;

        currentHealth = Mathf.Max(0f, currentHealth - damageAmount);
        Damaged?.Invoke(damageAmount, currentHealth);

        if (bIsDead) Died?.Invoke();
        return true;
    }

    void OnGUI()
    {
        GUI.contentColor = Color.black;
        GUI.Label(new Rect(10, name == "Player" ? 10 : 30, 300, 20),
                  $"{name}: {currentHealth:0} / {maxHealth:0}");
    }
}
