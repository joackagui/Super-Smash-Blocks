using UnityEngine;

// Knockback settings for one attack, using the same numbers as Super Smash Bros:
// base knockback (how far it sends at 0%) and knockback growth (how much more it
// sends as the target's damage goes up). Edit them per fighter in the Inspector.
[System.Serializable]
public class AttackKnockback
{
    [Tooltip("Launch angle in degrees above horizontal, away from the attacker. 90 = straight up.")]
    public float launchAngle = 40f;
    [Tooltip("Smash 'base knockback': how far the hit sends even at 0%. Weak jabs ~15, strong attacks ~40.")]
    public float baseKnockback = 30f;
    [Tooltip("Smash 'knockback growth': how much more it sends as damage builds. Jabs ~50, smash attacks ~100.")]
    public float knockbackGrowth = 90f;
    [Tooltip("Multiplies the damage of the hitbox (hand 7%, foot 10%).")]
    public float damageMultiplier = 1f;

    public AttackKnockback() { }

    public AttackKnockback(float launchAngle, float baseKnockback, float knockbackGrowth, float damageMultiplier = 1f)
    {
        this.launchAngle = launchAngle;
        this.baseKnockback = baseKnockback;
        this.knockbackGrowth = knockbackGrowth;
        this.damageMultiplier = damageMultiplier;
    }
}

// Everything a single hit needs to launch its target.
public struct HitData
{
    public float damage;
    public Character attacker;
    public int directionX;            // +1 sends the target right, -1 left
    public AttackKnockback knockback; // angle, base knockback, growth
    public float knockbackMultiplier; // extra scale from the hitbox, 1 = normal
    public bool attackerFreezes;      // false for projectiles: only the target freezes
    public bool isMultiHit;           // one hit of a move that hits several times (shorter wait between hits)
    public bool isProjectile;         // thrown or shot, not a punch or kick
    public bool isCounter;            // Batman's cape hitting back; it can't be countered again
    public bool isThrow;              // a throw from a grab: it can't be shielded or dodged
    public int moveId;                // which move it was, for Smash's stale-move queue (0 = not counted)
    public float moveInstance;        // which use of the move (several hits of one use count once)
    public bool hasHitPoint;          // hitPoint is set: where the hit spark goes
    public Vector3 hitPoint;
}
