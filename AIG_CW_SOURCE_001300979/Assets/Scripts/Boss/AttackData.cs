using UnityEngine;

[CreateAssetMenu(menuName = "Boss/Attack Data", fileName = "NewAttack")]
public class AttackData : ScriptableObject
{
    public string attackName = "Swing";

    [Header("Timings")]
    public float windup = 0.6f; //time for player to react
    public float active = 0.2f; //damage landing through window
    public float recovery = 0.8f; //boss open to attacking

    [Header("Range")]
    public float triggerRange = 2.5f;

    [Header("Hitbox")]
    public float damage = 15f;
    public float hitRadius = 1.5f;
    public float hitForwardOffset = 1.5f;
}
