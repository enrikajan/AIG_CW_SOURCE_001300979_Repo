using UnityEngine;

// One attack's settings, stored as an asset (Create > Boss > Attack Data). The boss and the player
// both use these. New attacks are new assets, so no attack is hard-coded in the scripts.
[CreateAssetMenu(menuName = "Boss/Attack Data", fileName = "NewAttack")]
public class AttackData : ScriptableObject
{
    public string attackName = "attack name";

    [Header("Timings")]
    public float windup = 0.6f; //time for player to react
    public float active = 0.2f; //damage landing through window
    public float recovery = 0.8f; //boss open to attacking

    [Header("Range")]
    public float minRange = 0f;          // too close: the boss won't pick this attack
    public float triggerRange = 2.5f;    // the furthest distance this attack can be picked from

    [Header("Utility Scoring")]
    public float baseWeight = 1f;        // how much the boss likes this attack in general
    public float preferredRange = 1.5f;  // the distance where this attack scores highest

    [Header("Counters")]   // how good this attack is against each habit (0 = no use, 1 = best answer)
    [Range(0f, 1f)] public float vsRollSpam = 0f;
    [Range(0f, 1f)] public float vsSideBias = 0f;
    [Range(0f, 1f)] public float vsKiter = 0f; //player keeps away from boss

    [Header("Hitbox")]
    public float damage = 15f;
    public float hitRadius = 1.5f;
    public float hitForwardOffset = 1.5f;

    [Header("Movement")]
    public float lungeDistance = 0f;     // metres moved forward during the active phase
    public float cooldown = 0f;          // seconds before this attack can be picked again
    public float baseTracking = 0f;      // turn speed of its own, used only when the boss delays it

    [Header("Debug Colours")]
    public Color Colour = Color.grey;
}
