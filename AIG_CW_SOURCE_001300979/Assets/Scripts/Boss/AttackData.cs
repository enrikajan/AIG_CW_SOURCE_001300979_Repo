using UnityEngine;

[CreateAssetMenu(menuName = "Boss/Attack Data", fileName = "NewAttack")]
public class AttackData : ScriptableObject
{
    public string attackName = "attack name";

    [Header("Timings")]
    public float windup = 0.6f; //time for player to react
    public float active = 0.2f; //damage landing through window
    public float recovery = 0.8f; //boss open to attacking

    [Header("Range")]
    public float minRange = 0f;
    public float triggerRange = 2.5f;

    [Header("Utility Scoring")]
    public float baseWeight = 1f;
    public float preferredRange = 1.5f;

    [Header("Counters")]
    [Range(0f, 1f)] public float vsRollSpam = 0f;
    [Range(0f, 1f)] public float vsSideBias = 0f;
    [Range(0f, 1f)] public float vsKiter = 0f; //player keeps away from boss

    [Header("Hitbox")]
    public float damage = 15f;
    public float hitRadius = 1.5f;
    public float hitForwardOffset = 1.5f;

    [Header("Movement")]
    public float lungeDistance = 0f;
    public float cooldown = 0f;
    public float baseTracking = 0f;

    [Header("Debug Colours")]
    public Color Colour = Color.grey;
}
