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
    [Header("Size")]
    [Tooltip("Fit the hit sphere to the fist or foot model, so a hit only counts when it visibly touches.")]
    [SerializeField] private bool fitToLimb = true;
    [Tooltip("Largest radius of a hand hit sphere, in meters.")]
    [SerializeField] private float maxHandRadius = 0.4f;
    [Tooltip("Largest radius of a foot hit sphere, in meters.")]
    [SerializeField] private float maxFootRadius = 0.5f;
    [Tooltip("How far past the edge of the fist or foot model a hit still counts, in meters.")]
    [SerializeField] private float extraReach = 0.1f;

    private Character ownerCharacter;
    private Collider hitboxCollider;
    private SphereCollider hitSphere;
    private bool isActive = false;

    private HashSet<Character> hitTargets = new HashSet<Character>();

    private void Awake()
    {
        hitboxCollider = GetComponent<Collider>();
        hitSphere = hitboxCollider as SphereCollider;
        UpdateHitboxType();
        if (fitToLimb) FitSphereToLimb();
    }

    private void UpdateHitboxType()
    {
        string n = gameObject.name.ToLower();
        if (n.Contains("hand"))
            hitboxType = HitboxType.Hand;
        else if (n.Contains("foot"))
            hitboxType = HitboxType.Foot;
    }

    // The hit spheres in the prefabs are much bigger than the fists and feet (over a
    // meter across), so punches landed from far away. Center the sphere on the limb's
    // model and keep it about the size of the fist or foot.
    private void FitSphereToLimb()
    {
        if (hitSphere == null) return;

        float scale = GetWorldScale();
        if (scale <= 0.000001f) return;

        float limit = hitboxType == HitboxType.Hand ? maxHandRadius : maxFootRadius;
        float worldRadius = Mathf.Min(hitSphere.radius * scale, limit);

        MeshFilter meshFilter = GetComponent<MeshFilter>();
        if (meshFilter != null && meshFilter.sharedMesh != null)
        {
            Bounds meshBounds = meshFilter.sharedMesh.bounds;
            hitSphere.center = meshBounds.center;
            float meshRadius = Mathf.Max(meshBounds.extents.x, Mathf.Max(meshBounds.extents.y, meshBounds.extents.z)) * scale;
            worldRadius = Mathf.Min(meshRadius + extraReach, limit);
        }

        hitSphere.radius = worldRadius / scale;
    }

    private float GetWorldScale()
    {
        Vector3 s = transform.lossyScale;
        return Mathf.Max(Mathf.Abs(s.x), Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z)));
    }

    public void SetOwner(Character owner)
    {
        ownerCharacter = owner;
        UpdateHitboxType();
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
        // Trigger events can be missed while the hitbox moves fast, so check every step.
        if (isActive)
        {
            DetectOverlappingTargets();
        }
    }

    private void TryHit(Collider other)
    {
        if (!isActive) return;
        if (ownerCharacter == null) return;

        // Only the opponent's body counts, not their own fists or feet touching ours.
        if (other.isTrigger) return;

        Character target = other.GetComponentInParent<Character>();

        if (target == null) return;
        if (target == ownerCharacter) return;
        if (!ownerCharacter.IsAttackAnimationActive()) return;
        if (!CanHitTarget(target)) return;

        if (hitTargets.Contains(target)) return;
        if (ownerCharacter.WasHitThisActivation(target)) return;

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
            attackerFreezes = true,
            isMultiHit = ownerCharacter.IsMultiHitMoveActive,
            moveId = ownerCharacter.CurrentMoveId,
            moveInstance = ownerCharacter.CurrentMoveInstance,
            hasHitPoint = true,
            hitPoint = other.ClosestPoint(transform.position)
        };

        if (target.TakeHit(hit))
        {
            hitTargets.Add(target);
            ownerCharacter.MarkHitThisActivation(target);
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
        // Moves that hit above or behind (up tilt, back air, down air...) skip this.
        if (!ownerCharacter.HitsInAnyDirection &&
            flatDirection.sqrMagnitude > 0.0001f &&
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
            // Soft platforms can be jumped and attacked through: an up air from
            // below or a down air onto someone under one used to whiff.
            if (hitCharacter == null && hit.collider.CompareTag("Platform")) continue;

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
        if (hitboxCollider == null || !hitboxCollider.enabled) return;

        Collider[] overlaps;
        if (hitSphere != null)
        {
            // Use the real sphere, not its bounding box, whose corners reach further.
            Vector3 center = transform.TransformPoint(hitSphere.center);
            float radius = hitSphere.radius * GetWorldScale();
            overlaps = Physics.OverlapSphere(center, radius, Physics.AllLayers, QueryTriggerInteraction.Collide);
        }
        else
        {
            Bounds bounds = hitboxCollider.bounds;
            overlaps = Physics.OverlapBox(bounds.center, bounds.extents, Quaternion.identity,
                Physics.AllLayers, QueryTriggerInteraction.Collide);
        }

        foreach (Collider overlap in overlaps)
        {
            if (overlap == hitboxCollider) continue;
            TryHit(overlap);
        }
    }
}
