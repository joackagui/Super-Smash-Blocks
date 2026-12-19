using UnityEngine;

// How hits feel, like Smash: a spark where the hit lands, the hit fighter shaking
// while frozen (and able to nudge out of it, Smash DI), screen shake on strong hits,
// smoke behind a launched fighter, and the blast when a fighter is KO'd.
public partial class Character
{
    [Header("Hit effects")]
    [Tooltip("Sparks, shakes, launch smoke and the KO blast. Off = plain hits.")]
    [SerializeField] private bool smashHitEffects = true;
    [Tooltip("How far the hit fighter shakes while frozen (m).")]
    [SerializeField] private float hitlagShakeAmount = 0.08f;
    [Tooltip("How far each press of a direction moves a frozen fighter (Smash DI, m).")]
    [SerializeField] private float sdiDistance = 0.3f;

    private float lastHitKnockback = 0f;
    private Transform visualRoot;
    private bool visualRootSearched = false;
    private Vector3 visualRootBasePosition;
    private bool visualShaking = false;
    private Vector2 lastSdiInput;
    private Vector2 pendingSdi;
    private float nextLaunchPuffTime = 0f;

    // ---- On a hit ----

    private void PlayHitEffects(HitData hit, float damage, float knockback)
    {
        if (!smashHitEffects) return;

        Vector3 point;
        if (hit.hasHitPoint) point = hit.hitPoint;
        else if (hit.attacker != null && hit.attacker != this) point = Vector3.Lerp(GetBodyCenter(), hit.attacker.GetBodyCenter(), 0.35f);
        else point = GetBodyCenter();

        Color color = hit.attacker != null ? hit.attacker.GetShieldColor() : Color.white;
        SmashFx.HitSpark(point, damage, knockback, new Color(color.r, color.g, color.b, 1f));

        if (knockback > 60f)
        {
            float amplitude = Mathf.Clamp((knockback - 60f) / 500f, 0.04f, 0.35f);
            CameraController.ShakeAll(amplitude, Mathf.Lerp(0.12f, 0.35f, amplitude / 0.35f));
        }
    }

    // ---- While frozen in hitlag ----

    private Transform FindVisualRoot()
    {
        if (visualRootSearched) return visualRoot;
        visualRootSearched = true;
        foreach (Transform child in transform)
        {
            if (child.GetComponentInChildren<SkinnedMeshRenderer>(true) != null || child.GetComponentInChildren<MeshRenderer>(true) != null)
            {
                visualRoot = child;
                visualRootBasePosition = child.localPosition;
                break;
            }
        }
        return visualRoot;
    }

    // Called from LateUpdate: the hit fighter shakes while frozen (only the model moves).
    private void UpdateHitlagShake()
    {
        bool shake = smashHitEffects && isInHitlag && hasPendingLaunch && !isDead;
        Transform root = FindVisualRoot();
        if (root == null) return;

        if (shake)
        {
            if (!visualShaking) visualRootBasePosition = root.localPosition;
            visualShaking = true;
            Vector3 offset = Random.insideUnitSphere * hitlagShakeAmount;
            offset.z = 0f;
            Vector3 scale = root.parent != null ? root.parent.lossyScale : Vector3.one;
            root.localPosition = visualRootBasePosition + new Vector3(offset.x / Mathf.Max(0.001f, scale.x), offset.y / Mathf.Max(0.001f, scale.y), 0f);
        }
        else if (visualShaking)
        {
            visualShaking = false;
            root.localPosition = visualRootBasePosition;
        }
    }

    // A fresh direction pressed while frozen by a hit nudges the fighter (Smash DI).
    private void TrackSdiInput(Vector2 direction)
    {
        Vector2 now = new Vector2(Mathf.Abs(direction.x) > 0.5f ? Mathf.Sign(direction.x) : 0f,
                                  Mathf.Abs(direction.y) > 0.5f ? Mathf.Sign(direction.y) : 0f);
        if (smashPhysics && isInHitlag && hasPendingLaunch && now != Vector2.zero && now != lastSdiInput)
        {
            pendingSdi += now.normalized * sdiDistance;
        }
        lastSdiInput = now;
    }

    private void ApplySdiNudge()
    {
        if (pendingSdi == Vector2.zero || rb == null) return;
        float y = pendingSdi.y;
        if (isGrounded && y < 0f) y = 0f; // can't nudge into the floor
        Vector3 to = rb.position + new Vector3(pendingSdi.x, y, 0f);
        pendingSdi = Vector2.zero;
        rb.position = to;
    }

    // ---- While flying ----

    private void EmitLaunchTrail()
    {
        if (!smashHitEffects || !isKnockbackTrajectoryActive || isGrounded) return;
        float speed = launchVelocity.magnitude;
        if (speed < 12f || Time.time < nextLaunchPuffTime) return;
        nextLaunchPuffTime = Time.time + 0.035f;
        bool strong = speed > 40f || launchDecayScale > 1.5f;
        Color color = lastAttacker != null ? lastAttacker.GetShieldColor() : new Color(1f, 0.6f, 0.2f);
        SmashFx.LaunchPuff(GetBodyCenter(), strong, color);
    }

    // ---- KO ----

    private void PlayKOBlast()
    {
        if (!smashHitEffects || rb == null) return;

        Vector3 p = GetBodyCenter();
        Vector3 center = new Vector3(0f, 3f, p.z);
        if (TryGetBlastZone(out Rect zone))
        {
            // Bring the blast back to the edge of the screen so it's seen.
            p.x = Mathf.Clamp(p.x, zone.xMin + 8f, zone.xMax - 8f);
            p.y = Mathf.Clamp(p.y, zone.yMin + 6f, zone.yMax - 6f);
            center = new Vector3(zone.center.x, 3f, p.z);
        }

        Color color = GetShieldColor();
        SmashFx.KOBlast(p, center - p, new Color(color.r, color.g, color.b, 1f));
        CameraController.ShakeAll(0.5f, 0.55f);
    }
}
