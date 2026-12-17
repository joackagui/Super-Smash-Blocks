using UnityEngine;
using System.Collections.Generic;

public class Hitbox : MonoBehaviour
{
    public enum HitboxType { Hand, Foot }

    [SerializeField] private HitboxType hitboxType = HitboxType.Hand;

    private const float HAND_DAMAGE = 7f;
    private const float FOOT_DAMAGE = 10f;

    [Header("Knockback")]
    [Tooltip("Multiplies how far this hitbox launches. 1 = normal.")]
    [SerializeField] private float knockbackMultiplier = 1f;
    [Tooltip("Launch angle in degrees for this hitbox. Below 0 uses the angle of the attack being done (set on the fighter).")]
    [SerializeField] private float launchAngleOverride = -1f;
    [Tooltip("Extra reach in depth (z), so hits still land while fighters step aside to pass each other.")]
    [SerializeField] private float depthReach = 1f;

    private Character ownerCharacter;
    private Collider hitboxCollider;
    private bool isActive = false;

    private HashSet<Character> hitTargets = new HashSet<Character>();

    private void Awake()
    {
        hitboxCollider = GetComponent<Collider>();
    }

    public void SetOwner(Character owner)
    {
        ownerCharacter = owner;

        string n = gameObject.name.ToLower();
        if (n.Contains("hand"))
            hitboxType = HitboxType.Hand;
        else if (n.Contains("foot"))
            hitboxType = HitboxType.Foot;
    }

    public void Activate()
    {
        isActive = true;
        hitTargets.Clear();
        DetectOverlappingTargets();
    }

    public void Deactivate()
    {
        isActive = false;
        hitTargets.Clear();
    }

    private void OnTriggerEnter(Collider other)
    {
        TryHit(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TryHit(other);
    }

    private void FixedUpdate()
    {
        // While active, also look a little deeper in z than the hitbox itself,
        // because fighters step into depth when they pass each other.
        if (isActive && depthReach > 0f)
        {
            DetectOverlappingTargets();
        }
    }

    private void TryHit(Collider other)
    {
        if (!isActive) return;
        if (ownerCharacter == null) return;

        Character target = other.GetComponentInParent<Character>();

        if (target == null) return;
        if (target == ownerCharacter) return;
        if (!ownerCharacter.IsAttackAnimationActive()) return;
        if (!CanHitTarget(target)) return;

        if (hitTargets.Contains(target)) return;

        float damage = hitboxType == HitboxType.Hand ? HAND_DAMAGE : FOOT_DAMAGE;

        // Like in Smash, the hit sends the target the way the attacker is facing,
        // so it works even when the two fighters overlap or have passed each other.
        AttackKnockback attackKnockback = ownerCharacter.GetCurrentAttackKnockback();
        if (launchAngleOverride >= 0f && attackKnockback != null)
        {
            attackKnockback = new AttackKnockback(
                launchAngleOverride,
                attackKnockback.baseKnockback,
                attackKnockback.knockbackGrowth,
                attackKnockback.damageMultiplier);
        }

        HitData hit = new HitData
        {
            damage = damage,
            attacker = ownerCharacter,
            directionX = ownerCharacter.FacingDirection,
            knockback = attackKnockback,
            knockbackMultiplier = knockbackMultiplier,
            attackerFreezes = true
        };

        if (target.TakeHit(hit))
        {
            hitTargets.Add(target);
        }
    }

    private bool CanHitTarget(Character target)
    {
        if (target == null || ownerCharacter == null)
        {
            return false;
        }

        Collider targetCollider = target.GetComponent<Collider>();
        if (targetCollider == null)
        {
            targetCollider = target.GetComponentInChildren<Collider>();
        }

        if (targetCollider == null)
        {
            return false;
        }

        Vector3 origin = ownerCharacter.transform.position + Vector3.up * 0.75f;
        Vector3 targetPoint = targetCollider.bounds.center;
        Vector3 toTarget = targetPoint - origin;

        float distance = toTarget.magnitude;
        if (distance <= 0.001f)
        {
            return false;
        }

        Vector3 direction = toTarget / distance;

        // The game plays on the x/y plane, so ignore depth when checking that the
        // target is in front (fighters may be stepped aside in z).
        Vector3 flatDirection = new Vector3(toTarget.x, toTarget.y, 0f);
        Vector3 flatForward = new Vector3(ownerCharacter.FacingDirection, 0f, 0f);
        if (flatDirection.sqrMagnitude > 0.0001f &&
            Vector3.Dot(flatForward, flatDirection.normalized) <= 0.35f)
        {
            return false;
        }

        RaycastHit[] hits = Physics.RaycastAll(
            origin,
            direction,
            distance,
            Physics.AllLayers,
            QueryTriggerInteraction.Collide
        );

        float closestDistance = float.MaxValue;
        Character closestCharacter = null;
        bool anythingInTheWay = false;

        foreach (RaycastHit hit in hits)
        {
            Character hitCharacter = hit.collider.GetComponentInParent<Character>();

            // The attacker's own body and hitboxes never block their hit,
            // and neither do pickups or other non-solid triggers.
            if (hitCharacter == ownerCharacter) continue;
            if (hitCharacter == null && hit.collider.isTrigger) continue;

            if (hit.distance < closestDistance)
            {
                closestDistance = hit.distance;
                closestCharacter = hitCharacter;
                anythingInTheWay = true;
            }
        }

        // When nothing was hit (the ray can start inside the target's body when the
        // fighters overlap), the hitbox overlap alone decides.
        return !anythingInTheWay || closestCharacter == target;
    }

    private void DetectOverlappingTargets()
    {
        if (hitboxCollider == null) return;

        Bounds bounds = hitboxCollider.bounds;
        Vector3 extents = bounds.extents + new Vector3(0f, 0f, Mathf.Max(0f, depthReach));
        Collider[] overlaps = Physics.OverlapBox(
            bounds.center,
            extents,
            Quaternion.identity,
            Physics.AllLayers,
            QueryTriggerInteraction.Collide
        );

        foreach (Collider overlap in overlaps)
        {
            if (overlap == hitboxCollider) continue;
            TryHit(overlap);
        }
    }
}
