using System.Collections;
using UnityEngine;

public class BossController : MonoBehaviour
{
    [Header("References")]
    public Transform player;
    public AttackData attack;

    [Header("Movement")]
    public float moveSpeed = 3.5f;
    public float turnSpeed = 360f;

    [Header("Hit Detection")]
    public LayerMask hitMask = ~0;

    [Header("DebugColours")]
    public Color idleColour = Color.white;
    public Color windupColour = Color.yellow;
    public Color activeColour = Color.red;
    public Color recoveryColour = Color.blue;

    Renderer rend;
    Health ownHealth;
    bool bBusy;

    void Awake()
    {
        rend = GetComponentInChildren<Renderer>();
        ownHealth = GetComponent<Health>();
    }

    void Start() => SetColour(idleColour);

    private void Update()
    {
        //while attacking, the boss cannot turn or move
        if (bBusy || player == null || attack == null) return;

        Vector3 toPlayer = player.position - transform.position;
        toPlayer.y = 0f;

        FaceDirection(toPlayer);

        if (toPlayer.magnitude > attack.triggerRange)
        {
            transform.position += toPlayer.normalized * moveSpeed * Time.deltaTime;
        }
        else
        {
            StartCoroutine(PerformAttack());
        }

    }

    IEnumerator PerformAttack()
    {
        bBusy = true;

        SetColour(windupColour);
        yield return new WaitForSeconds(attack.windup);

        SetColour(activeColour);
        bool bLanded = false;
        float t = 0f;
        
        while (t < attack.active)
        {
            if (!bLanded) bLanded = TryHit();
            {
                t += Time.deltaTime;
            }
            yield return null;
        }

        SetColour(recoveryColour);
        yield return new WaitForSeconds(attack.recovery);

        SetColour(idleColour);
        bBusy = false;

    }

    bool TryHit()
    {
        Vector3 centre = transform.position + transform.forward * attack.hitForwardOffset;
        Collider[] hits = Physics.OverlapSphere(centre, attack.hitRadius, hitMask, QueryTriggerInteraction.Ignore);

        foreach (Collider c in hits)
        {
            Health h = c.GetComponentInParent<Health>();

            if (h == null || h == ownHealth) continue;
            if (h.TakeDamage(attack.damage)) return true;
        }

        return false;
    }

    void FaceDirection(Vector3 dir)
    {
        if (dir.sqrMagnitude < 0.0001f) return;
        Quaternion target = Quaternion.LookRotation(dir, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation, target, turnSpeed * Time.deltaTime);
    }

    void SetColour(Color c)
    {
        if (rend != null) rend.material.color = c;
    }

    void OnDrawGizmosSelected()
    {
        if (attack == null) return;
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position + transform.forward * attack.hitForwardOffset, attack.hitRadius);
    }
}
