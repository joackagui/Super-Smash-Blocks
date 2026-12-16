using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class Character : MonoBehaviour
{
    private enum QueuedAttackType
    {
        None,
        Attack1,
        Attack2
    }

    [Header("Movement")]
    [SerializeField] private float speed = 10f;
    [SerializeField] private float jumpForce = 20f;
    [SerializeField] private float faceRightYRotation = 90f;
    [SerializeField] private float faceLeftYRotation = -90f;

    private float damageReceived = 0;
    private bool isWalking = false;
    private bool isGrounded = true;
    private int jumpsRemaining = 2;
    private bool isAttacking = false;
    private bool isDodging = false;
    private bool isHurt = false;
    private bool isLanding = false;
    private bool isInvulnerable = false;
    private bool isKnockbackTrajectoryActive = false;
    private bool isKnockbackControlLocked = false;
    [SerializeField] private float dodgeInvulnerabilityFallbackDuration = 0.5f;
    [SerializeField] private float respawnInvulnerabilityDuration = 1.5f;
    [Tooltip("The fighter blinks while respawn invincibility lasts.")]
    [SerializeField] private bool blinkWhileRespawnInvulnerable = true;
    [Tooltip("Seconds between each blink (shown, hidden, shown...).")]
    [SerializeField] private float respawnBlinkInterval = 0.1f;
    [Header("Hurt Animation")]
    [SerializeField] private float minHurtDuration = 0.05f;
    [SerializeField] private float maxHurtDuration = 1f;
    private float previousAnimatorSpeed = 1f;
    private bool isAnimatorSpeedOverridden = false;

    [Header("Knockback (Smash style)")]
    [Tooltip("Launch speed (m/s) every hit gives, even at 0%.")]
    [SerializeField] private float baseKnockback = 4f;
    [Tooltip("Extra launch speed (m/s) per 1% of damage the fighter has after the hit.")]
    [SerializeField] private float knockbackGrowth = 0.12f;
    [Tooltip("Launch angle in degrees above horizontal, away from the attacker.")]
    [SerializeField] private float defaultLaunchAngle = 35f;
    [Tooltip("Upper limit for launch speed (m/s).")]
    [SerializeField] private float maxKnockbackSpeed = 30f;
    [Tooltip("How fast horizontal launch speed fades in the air (m/s per second).")]
    [SerializeField] private float knockbackAirDecay = 6f;
    [Tooltip("How fast horizontal launch speed fades while sliding on the ground (m/s per second).")]
    [SerializeField] private float knockbackGroundFriction = 25f;
    [Tooltip("Weight on fighters: knockback is divided by this. 1 = normal, 1.2 = heavier.")]
    [SerializeField] private float knockbackWeight = 1f;

    [Header("Hitstun")]
    [Tooltip("Seconds a hit fighter can't act, before speed is added.")]
    [SerializeField] private float hitstunBase = 0.1f;
    [Tooltip("Extra seconds of hitstun per 1 m/s of launch speed.")]
    [SerializeField] private float hitstunPerLaunchSpeed = 0.03f;
    [SerializeField] private float maxHitstun = 1.2f;
    [Tooltip("The same attacker can't hit this fighter again for this many seconds.")]
    [SerializeField] private float sameAttackerRehitDelay = 0.25f;
    [Tooltip("How fast a fighter can steer in the air once hitstun ends (m/s per second).")]
    [SerializeField] private float knockbackAirControl = 20f;

    [Header("Fighters passing each other")]
    [Tooltip("Fighters don't block each other's bodies, like in Smash. Hits still land.")]
    [SerializeField] private bool passThroughOtherFighters = true;
    [Tooltip("Gentle push apart when two fighters stand in the same spot (m/s). 0 = off.")]
    [SerializeField] private float softPushSpeed = 2.5f;
    [SerializeField] private float softPushRange = 0.6f;
    [Tooltip("Step into depth (z) when passing another fighter, so the models don't clip.")]
    [SerializeField] private bool useDepthLanes = true;
    [Tooltip("How far (z) each fighter steps aside when fully overlapping another.")]
    [SerializeField] private float depthLaneOffset = 0.7f;
    [Tooltip("Horizontal distance (x) at which fighters start stepping aside.")]
    [SerializeField] private float depthLaneRange = 0.9f;
    [Tooltip("How fast fighters step in and out of depth (m/s).")]
    [SerializeField] private float depthLaneSpeed = 6f;

    private static readonly List<Character> activeCharacters = new List<Character>();
    private float hitstunEndTime = 0f;
    private Character lastAttacker;
    private float lastHitTime = -999f;
    private float currentDepthOffset = 0f;

    public AudioClip hurtClip;
    public AudioClip attack1Clip;
    public AudioClip attack2Clip;
    public AudioClip jumpClip;
    public AudioClip deathClip;
    public AudioClip introClip;
    public AudioClip exitClip;

    private AudioSource sfxSource;
    private Rigidbody rb;
    private Vector2 moveInput;
    private int facingDirection = 1;
    private bool isDead = false;
    private Player owner;
    private Animator animator;
    private float fixedZPosition;
    private RigidbodyConstraints defaultConstraints;
    private int attackComboIndex = 0;
    private int specialComboIndex = 0;
    private float comboResetTime = 1.2f;
    private float lastAttackTime = 0f;
    private Quaternion desiredRotation = Quaternion.identity;
    private QueuedAttackType queuedAttack = QueuedAttackType.None;
    private static readonly int PARAM_IS_GROUNDED     = Animator.StringToHash("isGrounded");
    private static readonly int PARAM_IS_WALKING      = Animator.StringToHash("isWalking");
    private static readonly int PARAM_ATTACK_COMBO    = Animator.StringToHash("attackComboIndex");
    private static readonly int PARAM_SPECIAL_COMBO   = Animator.StringToHash("specialComboIndex");
    private static readonly int PARAM_JUMP1           = Animator.StringToHash("Jump1");
    private static readonly int PARAM_JUMP2           = Animator.StringToHash("Jump2");
    private static readonly int PARAM_NEEDS_LANDING   = Animator.StringToHash("needsLanding");
    private static readonly int PARAM_ATTACK1_GROUND  = Animator.StringToHash("Attack1Ground");
    private static readonly int PARAM_ATTACK1_AIR     = Animator.StringToHash("Attack1Air");
    private static readonly int PARAM_ATTACK2_GROUND  = Animator.StringToHash("Attack2Ground");
    private static readonly int PARAM_ATTACK2_AIR     = Animator.StringToHash("Attack2Air");
    private static readonly int PARAM_INTRO           = Animator.StringToHash("Intro");
    private static readonly int PARAM_DODGE           = Animator.StringToHash("Dodge");
    private static readonly int PARAM_HURT            = Animator.StringToHash("Hurt");
    private static readonly int PARAM_DEATH           = Animator.StringToHash("Death");
    private static readonly int PARAM_EXIT            = Animator.StringToHash("Exit");
    private static readonly int STATE_BASE_ATTACK_GROUND_1 = Animator.StringToHash("Base Layer.BaseAttackGround1");
    private static readonly int STATE_BASE_ATTACK_GROUND_2 = Animator.StringToHash("Base Layer.BaseAttackGround2");
    private static readonly int STATE_BASE_ATTACK_AIR      = Animator.StringToHash("Base Layer.BaseAttackAir");
    private static readonly int STATE_SPECIAL_ATTACK_GROUND_1 = Animator.StringToHash("Base Layer.SpecialAttackGround1");
    private static readonly int STATE_SPECIAL_ATTACK_GROUND_2 = Animator.StringToHash("Base Layer.SpecialAttackGround2");
    private static readonly int STATE_SPECIAL_ATTACK_AIR      = Animator.StringToHash("Base Layer.SpecialAttackAir");
    private static readonly int STATE_LANDING              = Animator.StringToHash("Base Layer.Landing");
    private static readonly int STATE_DEATH                = Animator.StringToHash("Base Layer.Death");
    private static readonly int STATE_GROUND_DODGE         = Animator.StringToHash("Base Layer.GroundDodge");
    private static readonly int STATE_AIR_DODGE            = Animator.StringToHash("Base Layer.AirDodge");
    private static readonly int STATE_HURT                 = Animator.StringToHash("Base Layer.Hurt");
    private const string GROUND_DODGE_CLIP_NAME = "GroundDodge";
    private const string AIR_DODGE_CLIP_NAME = "AirDodge";
    private Hitbox[] hitboxes;
    private MeshRenderer[] meshRenderers;
    private Color[] originalColors;

    [SerializeField] private float hitFlashDuration = 0.5f;
    [SerializeField] private Color hitFlashColor = Color.red;

    private Coroutine hitFlashRoutine;
    private Coroutine timedInvulnerabilityRoutine;
    private Coroutine hurtRecoveryRoutine;
    private Coroutine dodgeRoutine;
    private Coroutine passThroughRoutine;
    private Coroutine respawnBlinkRoutine;
    private Renderer[] blinkRenderers;

    private struct ColliderPair
    {
        public Collider a;
        public Collider b;
        public ColliderPair(Collider a, Collider b) { this.a = a; this.b = b; }
    }

    private List<ColliderPair> ignoredCollisionPairs = new List<ColliderPair>();

    public void SetOwner(Player player) { owner = player; }

    public bool CanAcceptActions => !isDead && !isKnockbackControlLocked;

    public int FacingDirection => facingDirection >= 0 ? 1 : -1;

    public bool IsInHitstun => isKnockbackControlLocked;

    public bool IsAttackAnimationActive()
    {
        if (animator == null)
        {
            return false;
        }

        AnimatorStateInfo currentState = animator.GetCurrentAnimatorStateInfo(0);
        if (IsAttackState(currentState))
        {
            return true;
        }

        if (!animator.IsInTransition(0))
        {
            return false;
        }

        AnimatorStateInfo nextState = animator.GetNextAnimatorStateInfo(0);
        return IsAttackState(nextState);
    }

    public void SetInitialFacing(int direction)
    {
        int clamped = direction >= 0 ? 1 : -1;
        facingDirection = 0;
        FaceDirection(clamped);
    }

    public virtual void Move(Vector2 direction)
    {
        moveInput = direction;

        if (isDead || isKnockbackControlLocked)
        {
            return;
        }

        isWalking = Mathf.Abs(direction.x) > 0.01f;

        if (direction.x > 0.01f)       FaceDirection(1);
        else if (direction.x < -0.01f) FaceDirection(-1);
    }

    public virtual void Jump()
    {
        if (isDead || isKnockbackControlLocked || isAttacking || isDodging || isHurt || isLanding) return;

        if (isGrounded || jumpsRemaining > 0)
        {
            ReproduceJumpClip();
            isGrounded = false;

            ClearAllTriggers();

            if (jumpsRemaining == 2)
            {
                animator.SetTrigger(PARAM_JUMP1);
            }
            else if (jumpsRemaining == 1)
            {
                animator.SetTrigger(PARAM_JUMP2);
                animator.SetBool(PARAM_NEEDS_LANDING, true);
            }

            jumpsRemaining--;

            Vector3 vel = rb.linearVelocity;
            rb.linearVelocity = new Vector3(vel.x, 0f, vel.z);
            rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
        }
    }

    public virtual void Attack1()
    {
        if (isDead || animator == null || isKnockbackControlLocked) return;

        if (isAttacking || isDodging || isHurt || isLanding)
        {
            queuedAttack = QueuedAttackType.Attack1;
            return;
        }

        ExecuteAttack1();
    }

    public virtual void Attack2()
    {
        if (isDead || animator == null || isKnockbackControlLocked) return;

        if (isAttacking || isDodging || isHurt || isLanding)
        {
            queuedAttack = QueuedAttackType.Attack2;
            return;
        }

        PerformAttack2();
    }

    // The special attack and the ranged throw that goes with it (Batman's
    // batarang) always happen together, whether pressed now or queued.
    private void PerformAttack2()
    {
        if (ExecuteAttack2())
        {
            LongDistanceAttack();
        }
    }

    protected virtual void LongDistanceAttack()
    {
        
    }

    // Kept for older callers: the launch direction comes from where the attacker stands.
    public void TakeDamage(float dmg, Vector3 attackerPosition)
    {
        float directionX = transform.position.x - attackerPosition.x;
        int dir = Mathf.Abs(directionX) > 0.01f ? (directionX > 0f ? 1 : -1) : -FacingDirection;
        TakeHit(dmg, null, dir, -1f, 1f);
    }

    /// <summary>
    /// Applies a Smash-style hit. Returns true if the hit landed.
    /// knockbackDirectionX: +1 sends the fighter right, -1 left.
    /// launchAngleDegrees: below 0 uses this fighter's default launch angle.
    /// </summary>
    public bool TakeHit(float dmg, Character attacker, int knockbackDirectionX, float launchAngleDegrees, float knockbackMultiplier)
    {
        if (isInvulnerable || isDead) return false;

        // The same attacker can't land several hits in the same instant (stops the
        // "both spam and fly up forever" loop and double hits from hand + foot hitboxes).
        if (attacker != null && attacker == lastAttacker && Time.time - lastHitTime < sameAttackerRehitDelay)
        {
            return false;
        }

        lastAttacker = attacker;
        lastHitTime = Time.time;

        queuedAttack = QueuedAttackType.None;
        isAttacking = false;
        isDodging = false;
        isHurt = true;
        isKnockbackTrajectoryActive = true;
        isKnockbackControlLocked = true;
        DeactivateAllHitboxes();
        ReproduceHurtClip();
        FlashRed();
        damageReceived += dmg;
        if (animator != null)
        {
            ClearAllTriggers();
            animator.SetTrigger(PARAM_HURT);
        }

        float launchSpeed = ApplyKnockback(dmg, knockbackDirectionX, launchAngleDegrees, knockbackMultiplier);

        float hitstun = Mathf.Min(hitstunBase + launchSpeed * hitstunPerLaunchSpeed, maxHitstun);
        hitstunEndTime = Time.time + hitstun;

        float hurtDuration = Mathf.Clamp(hitstun, minHurtDuration, maxHurtDuration);
        if (animator != null)
        {
            float clipLen = GetAnimationClipLength("Hurt");
            if (clipLen > 0f && hurtDuration > 0f)
            {
                if (!isAnimatorSpeedOverridden)
                {
                    previousAnimatorSpeed = animator.speed;
                    isAnimatorSpeedOverridden = true;
                }
                animator.speed = clipLen / hurtDuration;
            }
        }
        if (hurtRecoveryRoutine != null) StopCoroutine(hurtRecoveryRoutine);
        hurtRecoveryRoutine = StartCoroutine(EndHurtAfter(hurtDuration));
        return true;
    }

    private IEnumerator EndHurtAfter(float duration)
    {
        yield return new WaitForSeconds(duration);
        isHurt = false;
        RestoreAnimatorSpeed();
        hurtRecoveryRoutine = null;
    }

    private void RestoreAnimatorSpeed()
    {
        if (!isAnimatorSpeedOverridden) return;
        isAnimatorSpeedOverridden = false;
        if (animator != null)
        {
            animator.speed = previousAnimatorSpeed;
        }
    }

    public float GetDamageReceived()
    {
        return damageReceived;
    }

    // Takes damage off the fighter (the healing heart). Never below 0%.
    public void Heal(float amount)
    {
        if (isDead || amount <= 0f) return;
        damageReceived = Mathf.Max(0f, damageReceived - amount);
    }

    // Smash-style launch: speed grows with the damage the fighter has taken and with
    // how strong the hit is, and it always points away from the attacker.
    // The velocity is replaced (not added to), so hits never stack upward.
    private float ApplyKnockback(float hitDamage, int directionX, float launchAngleDegrees, float knockbackMultiplier)
    {
        if (rb == null) return 0f;

        isGrounded = false;

        float dir = directionX >= 0 ? 1f : -1f;
        float angleDeg = launchAngleDegrees >= 0f ? launchAngleDegrees : defaultLaunchAngle;
        float angle = angleDeg * Mathf.Deg2Rad;

        // Stronger hits launch further: a 10 damage hit = 1x, a 7 damage hit = 0.85x.
        float hitStrength = 0.5f + 0.05f * hitDamage;
        float weight = Mathf.Max(0.1f, knockbackWeight);
        float speed = (baseKnockback + damageReceived * knockbackGrowth) * hitStrength * knockbackMultiplier / weight;
        speed = Mathf.Clamp(speed, 0f, maxKnockbackSpeed);

        Vector3 launch = new Vector3(Mathf.Cos(angle) * dir, Mathf.Sin(angle), 0f) * speed;
        rb.linearVelocity = launch;
        return speed;
    }


    public virtual void Dodge()
    {
        if (isDead || animator == null || isAttacking || isDodging || isHurt || isLanding) return;

        queuedAttack = QueuedAttackType.None;
        isAttacking = false;
        isDodging = true;
        DeactivateAllHitboxes();
        ClearAllTriggers();
        animator.SetTrigger(PARAM_DODGE);
        float d = GetDodgeInvulnerabilityDuration();
        StartTimedInvulnerability(d);
        StartTemporaryCharacterPassThrough(d);
        if (dodgeRoutine != null) StopCoroutine(dodgeRoutine);
        dodgeRoutine = StartCoroutine(EndDodgeAfter(d));
    }

    private IEnumerator EndDodgeAfter(float duration)
    {
        yield return new WaitForSeconds(duration);
        isDodging = false;
        dodgeRoutine = null;
    }

    private void StartTemporaryCharacterPassThrough(float duration)
    {
        if (passThroughRoutine != null) StopCoroutine(passThroughRoutine);
        RestoreIgnoredCollisions();

        ignoredCollisionPairs.Clear();

        Collider[] myColliders = GetComponentsInChildren<Collider>(includeInactive: true);
        Character[] others = FindObjectsByType<Character>();

        foreach (var other in others)
        {
            if (other == this) continue;
            Collider[] theirColliders = other.GetComponentsInChildren<Collider>(includeInactive: true);
            foreach (var ca in myColliders)
            {
                if (ca == null) continue;
                foreach (var cb in theirColliders)
                {
                    if (cb == null) continue;
                    Physics.IgnoreCollision(ca, cb, true);
                    ignoredCollisionPairs.Add(new ColliderPair(ca, cb));
                }
            }
        }

        passThroughRoutine = StartCoroutine(EndTemporaryCharacterPassThroughAfter(duration));
    }

    private IEnumerator EndTemporaryCharacterPassThroughAfter(float duration)
    {
        yield return new WaitForSeconds(duration);
        RestoreIgnoredCollisions();
        passThroughRoutine = null;
    }

    private void RestoreIgnoredCollisions()
    {
        foreach (var p in ignoredCollisionPairs)
        {
            if (p.a != null && p.b != null)
            {
                Physics.IgnoreCollision(p.a, p.b, false);
            }
        }
        ignoredCollisionPairs.Clear();

        // The dodge turned every pair back on, so keep bodies passing through each other.
        IgnoreBodyCollisionsWithOtherFighters();
    }

    // Smash-style: fighters' solid bodies never block or stand on each other.
    // Only solid (non-trigger) colliders are ignored, so hitboxes still detect hits.
    private void IgnoreBodyCollisionsWithOtherFighters()
    {
        if (!passThroughOtherFighters) return;

        Collider[] myColliders = GetComponentsInChildren<Collider>(includeInactive: true);
        foreach (var other in activeCharacters)
        {
            if (other == null || other == this) continue;
            Collider[] theirColliders = other.GetComponentsInChildren<Collider>(includeInactive: true);
            foreach (var ca in myColliders)
            {
                if (ca == null || ca.isTrigger) continue;
                foreach (var cb in theirColliders)
                {
                    if (cb == null || cb.isTrigger) continue;
                    Physics.IgnoreCollision(ca, cb, true);
                }
            }
        }
    }

    void OnEnable()
    {
        if (!activeCharacters.Contains(this)) activeCharacters.Add(this);
    }

    void OnDisable()
    {
        activeCharacters.Remove(this);

        // Disabling stops the coroutine that ends the hurt animation, so put the
        // animator back to its normal speed here or it stays sped up.
        RestoreAnimatorSpeed();
        StopRespawnBlink();
    }

    void Start()
    {
        IgnoreBodyCollisionsWithOtherFighters();
    }

    private void ClearAllTriggers()
    {
        animator.ResetTrigger(PARAM_JUMP1);
        animator.ResetTrigger(PARAM_JUMP2);
        animator.ResetTrigger(PARAM_ATTACK1_GROUND);
        animator.ResetTrigger(PARAM_ATTACK1_AIR);
        animator.ResetTrigger(PARAM_ATTACK2_GROUND);
        animator.ResetTrigger(PARAM_ATTACK2_AIR);
        animator.ResetTrigger(PARAM_DODGE);
        animator.ResetTrigger(PARAM_HURT);
        animator.ResetTrigger(PARAM_DEATH);
    }

    void Awake()
    {
        meshRenderers = GetComponentsInChildren<MeshRenderer>();
        originalColors = new Color[meshRenderers.Length];

        for (int i = 0; i < meshRenderers.Length; i++)
        {
            originalColors[i] = meshRenderers[i].material.color;
        }
        rb = GetComponent<Rigidbody>();
        animator = GetComponent<Animator>();

        if (rb == null) rb = gameObject.AddComponent<Rigidbody>();

        rb.isKinematic = false;
        rb.useGravity = true;

        defaultConstraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ | RigidbodyConstraints.FreezePositionZ;
        rb.constraints = defaultConstraints;

        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

        if (animator != null)
        {
            animator.enabled = true;
            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.Normal;
        }

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.loop = false;
        sfxSource.playOnAwake = false;

        desiredRotation = transform.rotation;
        hitboxes = GetComponentsInChildren<Hitbox>(includeInactive: true);
        foreach (var hb in hitboxes)
        {
            hb.SetOwner(this);
            hb.Deactivate();
        }
        fixedZPosition = transform.position.z;
    }

    private void FlashRed()
{
    if (hitFlashRoutine != null)
    {
        StopCoroutine(hitFlashRoutine);
    }

    hitFlashRoutine = StartCoroutine(HitFlashCoroutine());
}

private IEnumerator HitFlashCoroutine()
{
    for (int i = 0; i < meshRenderers.Length; i++)
    {
        meshRenderers[i].material.color = hitFlashColor;
    }

    yield return new WaitForSeconds(hitFlashDuration);

    for (int i = 0; i < meshRenderers.Length; i++)
    {
        meshRenderers[i].material.color = originalColors[i];
    }

    hitFlashRoutine = null;
}

    void Update()
    {
        UpdateKnockbackState();
        UpdateAttackState();
        UpdateDodgeState();
        UpdateHurtState();
        UpdateLandingState();

        if (Time.time - lastAttackTime > comboResetTime)
        {
            attackComboIndex = 0;
            specialComboIndex = 0;
        }
    }

    void FixedUpdate()
    {
        if (isDead) return;

        ApplyHorizontalMovement();
        ApplySoftPush();

        if (rb != null)
            rb.MoveRotation(desiredRotation);

        if (animator != null)
        {
            animator.SetBool(PARAM_IS_GROUNDED, isGrounded);
            animator.SetBool(PARAM_IS_WALKING, isWalking);
        }

        UpdateDepthLane();

        Vector3 pos = rb.position;
        pos.z = fixedZPosition + currentDepthOffset;
        rb.MovePosition(pos);
    }

    // Fighters that stand in the same spot are pushed apart gently, slower than
    // walking speed, so you can still walk through someone but not stand inside them.
    private void ApplySoftPush()
    {
        if (rb == null || softPushSpeed <= 0f || !isGrounded) return;

        Vector3 vel = rb.linearVelocity;
        foreach (var other in activeCharacters)
        {
            if (other == null || other == this || other.isDead) continue;

            Vector3 otherPos = other.transform.position;
            float dx = transform.position.x - otherPos.x;
            if (Mathf.Abs(dx) >= softPushRange) continue;
            if (Mathf.Abs(transform.position.y - otherPos.y) > 1.5f) continue;

            float sign = Mathf.Abs(dx) > 0.001f ? Mathf.Sign(dx) : (GetInstanceID() < other.GetInstanceID() ? -1f : 1f);
            float strength = 1f - Mathf.Abs(dx) / softPushRange;
            vel.x += sign * softPushSpeed * strength;
        }
        rb.linearVelocity = vel;
    }

    // When two fighters overlap in x, each steps a little into depth (one toward
    // the camera, one away) so they visibly pass each other instead of clipping.
    private void UpdateDepthLane()
    {
        float target = 0f;

        if (useDepthLanes && depthLaneRange > 0f)
        {
            float sum = 0f;
            foreach (var other in activeCharacters)
            {
                if (other == null || other == this || other.isDead) continue;

                Vector3 otherPos = other.transform.position;
                float dx = Mathf.Abs(transform.position.x - otherPos.x);
                if (dx >= depthLaneRange) continue;
                if (Mathf.Abs(transform.position.y - otherPos.y) > 2f) continue;

                float weight = 1f - dx / depthLaneRange;
                float side = GetInstanceID() < other.GetInstanceID() ? 1f : -1f;
                sum += side * weight;
            }
            target = Mathf.Clamp(sum, -1f, 1f) * depthLaneOffset;
        }

        currentDepthOffset = Mathf.MoveTowards(currentDepthOffset, target, depthLaneSpeed * Time.fixedDeltaTime);
    }
    public void ActivateHitboxByName(string hitboxName)
    {
        foreach (var hb in hitboxes)
        {
            if (hb.gameObject.name == hitboxName)
                hb.Activate();
        }
    }

    public void DeactivateAllHitboxes()
    {
        foreach (var hb in hitboxes)
            hb.Deactivate();
    }

    void OnAnimatorMove()
    {
        if (rb == null || animator == null || !animator.enabled) return;
        transform.position = rb.position;
        transform.rotation = desiredRotation;
    }

    void OnCollisionEnter(Collision collision)
    {
        if (isDead) return;

        if (collision.gameObject.CompareTag("Ground"))
        { Land(); return; }

        if (collision.gameObject.CompareTag("Platform"))
        {
            foreach (ContactPoint c in collision.contacts)
                if (Vector3.Dot(c.normal, Vector3.up) > 0.5f) { Land(); break; }
        }
    }

    void OnCollisionStay(Collision collision)
    {
        if (isDead) return;

        if (collision.gameObject.CompareTag("Platform"))
        {
            foreach (ContactPoint c in collision.contacts)
                if (Vector3.Dot(c.normal, Vector3.up) > 0.5f) { isGrounded = true; return; }
        }

        // A fighter knocked along the ground never "re-enters" it, so land here too,
        // but only while not moving up (so a jump can't be cancelled by this).
        if (collision.gameObject.CompareTag("Ground") && !isGrounded && rb != null && rb.linearVelocity.y <= 0.1f)
        {
            foreach (ContactPoint c in collision.contacts)
                if (Vector3.Dot(c.normal, Vector3.up) > 0.5f) { Land(); return; }
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (isDead) return;

        if (other.gameObject.CompareTag("Barrier"))
        {
            Die();
        }
    }

    public void Die()
    {
        if (isDead) return;
        isDead = true;
        CancelTimedInvulnerability();
        StopRespawnBlink();
        queuedAttack = QueuedAttackType.None;
        isAttacking = false;
        isDodging = false;
        isHurt = false;
        isLanding = false;
        isInvulnerable = true;
        moveInput = Vector2.zero;
        RestoreAnimatorSpeed();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.useGravity = false;
            rb.constraints = RigidbodyConstraints.FreezeAll;
        }
        DeactivateAllHitboxes();
        float deathAnimationDuration = TriggerDeathAnimationIfAvailable() - 0.4f;
        ReproduceDeathClip();
        if (MusicManager.Instance != null)
        {
            MusicManager.Instance.PlayCharacterDeath();
        }
        StartCoroutine(DeathSequence(deathAnimationDuration));
    }

    private IEnumerator DeathSequence(float deathAnimationDuration)
    {
        if (deathAnimationDuration > 0f)
        {
            yield return new WaitForSeconds(deathAnimationDuration);
        }

        foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;

        if (owner != null)
        {
            owner.HandleCharacterDeath(onRespawnReady: () => StartCoroutine(RespawnSequence()));
        }
    }

    private IEnumerator RespawnSequence()
    {
        yield return new WaitForSeconds(0.5f);
        Respawn();
    }

    private void Respawn()
    {
        isDead = false;
        isGrounded = true;
        jumpsRemaining = 2;
        isAttacking = false;
        isDodging = false;
        isHurt = false;
        isLanding = false;
        queuedAttack = QueuedAttackType.None;
        isInvulnerable = true;
        damageReceived = 0;
        DeactivateAllHitboxes();
        moveInput = Vector2.zero;
        isKnockbackTrajectoryActive = false;
        isKnockbackControlLocked = false;
        hitstunEndTime = 0f;
        lastAttacker = null;
        currentDepthOffset = 0f;
        RestoreAnimatorSpeed();
        IgnoreBodyCollisionsWithOtherFighters();

        animator.SetBool(PARAM_NEEDS_LANDING, false);

        if (rb != null)
        {
            rb.useGravity = true;
            rb.constraints = defaultConstraints;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = true;
        if (owner != null) owner.SpawnCharacter(this, false);
        if (MusicManager.Instance != null) MusicManager.Instance.PlayCharacterRespawn();
        StartTimedInvulnerability(respawnInvulnerabilityDuration);
        StartRespawnBlink(respawnInvulnerabilityDuration);
    }

    // Blinks the fighter while it can't be hit after respawning. It uses
    // forceRenderingOff rather than disabling renderers, because the camera
    // treats a fighter with every renderer disabled as dead.
    private void StartRespawnBlink(float duration)
    {
        StopRespawnBlink();
        if (!blinkWhileRespawnInvulnerable || duration <= 0f) return;
        respawnBlinkRoutine = StartCoroutine(RespawnBlinkCoroutine(duration));
    }

    private IEnumerator RespawnBlinkCoroutine(float duration)
    {
        blinkRenderers = GetComponentsInChildren<Renderer>(includeInactive: true);
        float interval = Mathf.Max(0.02f, respawnBlinkInterval);
        float endTime = Time.time + duration;
        bool hidden = false;

        while (Time.time < endTime)
        {
            hidden = !hidden;
            SetRenderingHidden(hidden);
            yield return new WaitForSeconds(interval);
        }

        SetRenderingHidden(false);
        respawnBlinkRoutine = null;
    }

    private void StopRespawnBlink()
    {
        if (respawnBlinkRoutine != null)
        {
            StopCoroutine(respawnBlinkRoutine);
            respawnBlinkRoutine = null;
        }

        SetRenderingHidden(false);
    }

    private void SetRenderingHidden(bool hidden)
    {
        if (blinkRenderers == null) return;

        foreach (Renderer r in blinkRenderers)
        {
            if (r != null) r.forceRenderingOff = hidden;
        }
    }

    private void ApplyHorizontalMovement()
    {
        if (rb == null) return;

        Vector3 vel = rb.linearVelocity;
        float targetX = moveInput.x * speed;

        if (isKnockbackControlLocked)
        {
            // Hitstun: no steering, the launch speed just fades out.
            float decay = (isGrounded ? knockbackGroundFriction : knockbackAirDecay) * Time.fixedDeltaTime;
            vel.x = Mathf.MoveTowards(vel.x, 0f, decay);
        }
        else if (isKnockbackTrajectoryActive && !isGrounded)
        {
            // Hitstun is over but the fighter is still flying: they can steer,
            // but the launch momentum isn't wiped out in one frame.
            vel.x = Mathf.MoveTowards(vel.x, targetX, knockbackAirControl * Time.fixedDeltaTime);
        }
        else
        {
            vel.x = targetX;
        }

        vel.z = 0f;
        rb.linearVelocity = vel;
    }

    private void UpdateKnockbackState()
    {
        if (isKnockbackControlLocked && Time.time >= hitstunEndTime)
        {
            // Hitstun ends on a timer, not when the fighter starts falling.
            isKnockbackControlLocked = false;
        }

        if (!isKnockbackTrajectoryActive) return;

        if (!isKnockbackControlLocked && (isGrounded || rb == null))
        {
            isKnockbackTrajectoryActive = false;
        }
    }

    private float TriggerDeathAnimationIfAvailable()
    {
        if (animator == null || !HasAnimatorTrigger(PARAM_DEATH))
        {
            return 0f;
        }

        ClearAllTriggers();
        animator.SetTrigger(PARAM_DEATH);

        float deathDuration = GetAnimationClipLength("Death");
        return deathDuration;
    }

    private bool ExecuteAttack1()
    {
        if (isKnockbackControlLocked) return false;

        lastAttackTime = Time.time;
        isAttacking = true;
        ReproduceAttack1Clip();
        queuedAttack = QueuedAttackType.None;
        DeactivateAllHitboxes();
        ClearAllTriggers();

        if (isGrounded)
        {
            animator.SetInteger(PARAM_ATTACK_COMBO, attackComboIndex);
            animator.SetTrigger(PARAM_ATTACK1_GROUND);
            attackComboIndex = attackComboIndex == 0 ? 1 : 0;
        }
        else
        {
            animator.SetTrigger(PARAM_ATTACK1_AIR);
        }

        return true;
    }

    private bool ExecuteAttack2()
    {
        if (isKnockbackControlLocked) return false;

        lastAttackTime = Time.time;
        isAttacking = true;
        ReproduceAttack2Clip();
        queuedAttack = QueuedAttackType.None;
        DeactivateAllHitboxes();
        ClearAllTriggers();

        if (isGrounded)
        {
            animator.SetInteger(PARAM_SPECIAL_COMBO, specialComboIndex);
            animator.SetTrigger(PARAM_ATTACK2_GROUND);
            specialComboIndex = specialComboIndex == 0 ? 1 : 0;
        }
        else
        {
            animator.SetTrigger(PARAM_ATTACK2_AIR);
        }

        return true;
    }

    private void UpdateAttackState()
    {
        if (animator == null) return;

        AnimatorStateInfo currentState = animator.GetCurrentAnimatorStateInfo(0);
        bool attackStateActive = IsAttackState(currentState);

        if (!attackStateActive && animator.IsInTransition(0))
        {
            AnimatorStateInfo nextState = animator.GetNextAnimatorStateInfo(0);
            attackStateActive = IsAttackState(nextState);
        }

        if (attackStateActive)
        {
            isAttacking = true;
            return;
        }

        if (!isAttacking) return;

        isAttacking = false;

        if (queuedAttack == QueuedAttackType.Attack1)
        {
            ExecuteAttack1();
        }
        else if (queuedAttack == QueuedAttackType.Attack2)
        {
            PerformAttack2();
        }
    }

    private void UpdateDodgeState()
    {
        if (animator == null || !isDodging) return;

        AnimatorStateInfo currentState = animator.GetCurrentAnimatorStateInfo(0);
        bool isDodgeAnimActive = currentState.fullPathHash == STATE_GROUND_DODGE
            || currentState.fullPathHash == STATE_AIR_DODGE;

        if (!isDodgeAnimActive && animator.IsInTransition(0))
        {
            AnimatorStateInfo nextState = animator.GetNextAnimatorStateInfo(0);
            isDodgeAnimActive = nextState.fullPathHash == STATE_GROUND_DODGE
                || nextState.fullPathHash == STATE_AIR_DODGE;
        }

        if (!isDodgeAnimActive)
        {
            isDodging = false;
        }
    }

    private void UpdateHurtState()
    {
        if (animator == null || !isHurt) return;

        AnimatorStateInfo currentState = animator.GetCurrentAnimatorStateInfo(0);
        bool isHurtAnimActive = currentState.fullPathHash == STATE_HURT;

        if (!isHurtAnimActive && animator.IsInTransition(0))
        {
            AnimatorStateInfo nextState = animator.GetNextAnimatorStateInfo(0);
            isHurtAnimActive = nextState.fullPathHash == STATE_HURT;
        }

        if (!isHurtAnimActive)
        {
            isHurt = false;
        }
    }

    private static bool IsAttackState(AnimatorStateInfo stateInfo)
    {
        int stateHash = stateInfo.fullPathHash;
        return stateHash == STATE_BASE_ATTACK_GROUND_1
            || stateHash == STATE_BASE_ATTACK_GROUND_2
            || stateHash == STATE_BASE_ATTACK_AIR
            || stateHash == STATE_SPECIAL_ATTACK_GROUND_1
            || stateHash == STATE_SPECIAL_ATTACK_GROUND_2
            || stateHash == STATE_SPECIAL_ATTACK_AIR;
    }

    private void UpdateLandingState()
    {
        if (animator == null) return;

        bool needsLanding = animator.GetBool(PARAM_NEEDS_LANDING);
        AnimatorStateInfo currentState = animator.GetCurrentAnimatorStateInfo(0);
        bool isLandingAnimActive = currentState.fullPathHash == STATE_LANDING;
        isLanding = needsLanding || isLandingAnimActive;

        if (isLandingAnimActive)
        {
            if (animator.GetBool(PARAM_NEEDS_LANDING))
            {
                animator.SetBool(PARAM_NEEDS_LANDING, false);
            }
            isLanding = false;
            return;
        }

        if (!animator.IsInTransition(0))
        {
            if (!needsLanding && !isLandingAnimActive)
            {
                isLanding = false;
            }
            return;
        }

        AnimatorStateInfo nextState = animator.GetNextAnimatorStateInfo(0);
        if (nextState.fullPathHash == STATE_LANDING)
        {
            if (animator.GetBool(PARAM_NEEDS_LANDING))
            {
                animator.SetBool(PARAM_NEEDS_LANDING, false);
            }
            isLanding = false;
        }
        else if (!needsLanding && !isLandingAnimActive)
        {
            isLanding = false;
        }
    }

    private bool HasAnimatorTrigger(int parameterHash)
    {
        if (animator == null) return false;

        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.nameHash == parameterHash && parameter.type == AnimatorControllerParameterType.Trigger)
            {
                return true;
            }
        }

        return false;
    }

    private float GetAnimationClipLength(string clipName)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return 0f;

        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
        {
            if (clip != null && clip.name == clipName)
            {
                return clip.length;
            }
        }

        return 0f;
    }

    private float GetDodgeInvulnerabilityDuration()
    {
        float clipLength = GetAnimationClipLength(isGrounded ? GROUND_DODGE_CLIP_NAME : AIR_DODGE_CLIP_NAME);
        return clipLength > 0f ? clipLength : dodgeInvulnerabilityFallbackDuration;
    }

    private void StartTimedInvulnerability(float duration)
    {
        CancelTimedInvulnerability();
        isInvulnerable = true;
        timedInvulnerabilityRoutine = StartCoroutine(EndInvulnerabilityAfter(duration));
    }

    private void CancelTimedInvulnerability()
    {
        if (timedInvulnerabilityRoutine != null)
        {
            StopCoroutine(timedInvulnerabilityRoutine);
            timedInvulnerabilityRoutine = null;
        }
    }

    private IEnumerator EndInvulnerabilityAfter(float duration)
    {
        yield return new WaitForSeconds(duration);
        isInvulnerable = false;
        timedInvulnerabilityRoutine = null;
    }

    private void FaceDirection(int direction)
    {
        if (facingDirection == direction) return;
        facingDirection = direction;
        float yRot = direction > 0 ? faceRightYRotation : faceLeftYRotation;
        desiredRotation = Quaternion.Euler(0f, yRot, 0f);
        if (rb != null) rb.MoveRotation(desiredRotation);
        else transform.rotation = desiredRotation;
    }

    void Land()
    {
        isGrounded = true;
        jumpsRemaining = 2;
        isLanding = false;

        // Landing ends the flight, but hitstun still runs out on its own timer,
        // so a fighter hit along the ground can't act instantly.
        if (!isKnockbackControlLocked)
        {
            isKnockbackTrajectoryActive = false;
        }
    }

    public void ReproduceJumpClip()    { if (jumpClip    != null) sfxSource.PlayOneShot(jumpClip); }
    public void ReproduceAttack1Clip() { if (attack1Clip != null) sfxSource.PlayOneShot(attack1Clip); }
    public void ReproduceAttack2Clip() { if (attack2Clip != null) sfxSource.PlayOneShot(attack2Clip); }
    public void ReproduceHurtClip()    { if (hurtClip    != null) sfxSource.PlayOneShot(hurtClip); }
    public void ReproduceDeathClip()   { if (deathClip   != null) sfxSource.PlayOneShot(deathClip); }
    public void ReproduceIntroClip()   { if (introClip   != null) sfxSource.PlayOneShot(introClip); }
    public void ReproduceExitClip()    { if (exitClip    != null) sfxSource.PlayOneShot(exitClip); }

    public void PlayIntroAnimation()
    {
        if (animator == null || !HasAnimatorTrigger(PARAM_INTRO))
        {
            return;
        }

        ClearAllTriggers();
        animator.SetTrigger(PARAM_INTRO);
        ReproduceIntroClip();
    }

    public void EnableCombatConstraints()
    {
        if (rb == null)
        {
            return;
        }

        rb.useGravity = true;
        rb.constraints = defaultConstraints;
    }

    public void DisableConstraintsForExit()
    {
        if (rb == null)
        {
            return;
        }

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.useGravity = false;
        rb.constraints = RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezePositionZ;
    }

    public void SetForcedRotation(Quaternion rotation)
    {
        desiredRotation = rotation;

        if (rb != null)
        {
            rb.MoveRotation(desiredRotation);
        }
        else
        {
            transform.rotation = desiredRotation;
        }
    }

    public void PlayExitAnimation()
    {
        if (animator == null || !HasAnimatorTrigger(PARAM_EXIT))
        {
            return;
        }

        ClearAllTriggers();
        animator.SetTrigger(PARAM_EXIT);
        ReproduceExitClip();
    }
}
