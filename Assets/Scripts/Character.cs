using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public partial class Character : MonoBehaviour
{
    private enum QueuedAttackType
    {
        None,
        Attack1,
        Attack2,
        Ranged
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
    [Tooltip("Seconds after a dodge ends before the fighter can dodge again.")]
    [SerializeField] private float dodgeCooldown = 0.35f;
    [Tooltip("Seconds with nothing under the feet before a fighter counts as falling (walking off an edge).")]
    [SerializeField] private float leaveGroundDelay = 0.08f;
    private float nextDodgeTime = 0f;
    private bool airDodgeUsed = false;
    private float noGroundSince = -1f;
    private static readonly Collider[] groundProbeHits = new Collider[8];
    [SerializeField] private float respawnInvulnerabilityDuration = 1.5f;
    [Tooltip("The fighter blinks while respawn invincibility lasts.")]
    [SerializeField] private bool blinkWhileRespawnInvulnerable = true;
    [Tooltip("Seconds between each blink (shown, hidden, shown...).")]
    [SerializeField] private float respawnBlinkInterval = 0.1f;
    [Header("Hurt Animation")]
    [SerializeField] private float minHurtDuration = 0.05f;
    [SerializeField] private float maxHurtDuration = 1f;
    private float previousAnimatorSpeed = 1f;
    private float hurtAnimatorSpeed = 1f;
    private bool isAnimatorSpeedOverridden = false;

    [Header("Knockback (Super Smash Bros formula)")]
    [Tooltip("Smash weight. Heavier fighters fly less far. Most Smash fighters are 80 to 120; 100 is average.")]
    [SerializeField] private float weight = 100f;
    [Tooltip("Turns Smash knockback units into launch speed (m/s). Raise it to make every hit send further and stocks end sooner. 0.22 puts KOs from a strong hit near the edge at about 120 to 150%.")]
    [SerializeField] private float knockbackToSpeed = 0.3375f;
    [Tooltip("How fast the launch slows down in the air (m/s per second), like Smash's knockback decay.")]
    [SerializeField] private float launchSpeedDecay = 34.4f;
    [Tooltip("How fast a launch along the ground slows down (m/s per second).")]
    [SerializeField] private float launchGroundFriction = 60f;
    [Tooltip("Upper limit for launch speed (m/s).")]
    [SerializeField] private float maxLaunchSpeed = 90f;

    [Header("Knockback per attack")]
    // Damage = hand 7% or foot 10%, times each attack's Damage Multiplier.
    // Specials hit about twice as hard as the jab, like Smash's smash attacks.
    [Tooltip("First hit of the ground combo (Attack 1 on the ground). Weak, sets up the next hit.")]
    [SerializeField] private AttackKnockback groundAttack1 = new AttackKnockback(35f, 15f, 50f);
    [Tooltip("Second hit of the ground combo. Finisher, sends further.")]
    [SerializeField] private AttackKnockback groundAttack2 = new AttackKnockback(40f, 30f, 85f);
    [Tooltip("Attack 1 in the air.")]
    [SerializeField] private AttackKnockback airAttack = new AttackKnockback(45f, 25f, 80f, 1.2f);
    [Tooltip("First special on the ground (Attack 2). Strong, like a smash attack: the main kill move.")]
    [SerializeField] private AttackKnockback specialGround1 = new AttackKnockback(38f, 40f, 105f, 1.8f);
    [Tooltip("Second special on the ground. Launches more upward.")]
    [SerializeField] private AttackKnockback specialGround2 = new AttackKnockback(65f, 40f, 100f, 2f);
    [Tooltip("Special in the air (Attack 2 in the air).")]
    [SerializeField] private AttackKnockback specialAir = new AttackKnockback(40f, 35f, 95f, 1.6f);
    [Tooltip("Projectiles this fighter throws (Batman's batarang).")]
    [SerializeField] private AttackKnockback projectileKnockback = new AttackKnockback(35f, 20f, 50f);
    [Tooltip("Dash attack (Attack 1 while running on the ground).")]
    [SerializeField] private AttackKnockback dashAttack = new AttackKnockback(45f, 30f, 75f, 1.4f);

    [Header("Dash attack (Attack 1 while running)")]
    [Tooltip("Attack 1 on the ground with left or right held at least this far is the dash attack. Less is the standing jab combo.")]
    [SerializeField] private float dashAttackInputThreshold = 0.5f;
    [Tooltip("Speed of the lunge forward at the start of the dash attack (m/s). It slows down to a stop over the lunge time.")]
    [SerializeField] private float dashAttackSpeed = 13f;
    [Tooltip("Seconds the dash attack slides forward.")]
    [SerializeField] private float dashAttackDuration = 0.3f;
    private float dashAttackStartTime = -1f;
    private float dashAttackEndTime = -1f;
    private int dashAttackDirection = 1;

    [Header("Ranged attack (Attack 2 standing still)")]
    [Tooltip("Attack 2 throws or shoots while left or right is held less than this. Held further, Attack 2 kicks.")]
    [SerializeField] private float rangedInputThreshold = 0.5f;
    [Tooltip("Seconds before the ranged attack can be used again. Pressing it sooner does a kick.")]
    [SerializeField] private float rangedCooldown = 1f;
    [Tooltip("Seconds from the start of the throw animation to the moment the object leaves the hand.")]
    [SerializeField] private float rangedReleaseTime = 0.1f;
    [Tooltip("Sound when the ranged attack starts. Empty = the Attack 2 sound.")]
    public AudioClip rangedClip;
    private float nextRangedTime = 0f;
    private int queuedRangedDirection = 1;
    private Coroutine rangedReleaseRoutine;

    [Header("Hitlag (both fighters freeze on hit)")]
    [Tooltip("1 = Smash's hitlag (about 0.2 s on a strong hit). 0 turns it off.")]
    [SerializeField] private float hitlagScale = 1f;
    [SerializeField] private float maxHitlag = 0.5f;

    [Header("Hitstun")]
    [Tooltip("Smash gives 0.4 frames of hitstun per knockback unit. Higher = longer combos.")]
    [SerializeField] private float hitstunFramesPerKnockback = 0.4f;
    [SerializeField] private float maxHitstun = 2f;
    [Tooltip("The same attacker can't hit this fighter again for this many seconds (stops double hits).")]
    [SerializeField] private float sameAttackerRehitDelay = 0.25f;

    [Header("Surviving a launch")]
    [Tooltip("Directional influence: holding a direction when hit bends the launch by up to this many degrees.")]
    [SerializeField] private float maxDirectionalInfluence = 10f;
    [Tooltip("How fast a launched fighter can steer once hitstun ends (m/s per second).")]
    [SerializeField] private float launchAirControl = 25f;
    [Tooltip("Being hit gives back the double jump, like in Smash, so you can try to get back.")]
    [SerializeField] private bool hitRestoresDoubleJump = true;

    [Header("Falling")]
    [Tooltip("Extra gravity while falling, so jumps feel snappy instead of floaty. 1 = normal gravity.")]
    [SerializeField] private float fallGravityMultiplier = 1.5f;
    [Tooltip("Hold Down in the air after the top of a jump to fall at this speed (m/s). 0 turns fast fall off.")]
    [SerializeField] private float fastFallSpeed = 12f;
    [Tooltip("Fast fall starts only once the fighter rises slower than this (m/s), so near the top of the jump, like Smash.")]
    [SerializeField] private float fastFallStartSpeed = 1f;

    [Header("Fighters can't pass through each other")]
    [Tooltip("Fighters push each other apart instead of walking through, like in Smash. Rolling (dodge) and jumping over still pass.")]
    [SerializeField] private bool blockOtherFighters = true;
    [Tooltip("Half the width of the space a fighter takes up (m). Two fighters stay twice this far apart.")]
    [SerializeField] private float pushBoxHalfWidth = 0.55f;
    [Tooltip("How much the two bodies must overlap in height to push each other (0 to 1). Lower = harder to jump over.")]
    [SerializeField] private float pushBoxHeightOverlap = 0.3f;
    [Tooltip("How fast a fighter can shove an opponent who is standing still (m/s). 0 = nobody can be pushed. If both walk into each other, neither moves.")]
    [SerializeField] private float pushWalkSpeed = 1.5f;
    [Tooltip("How fast two overlapping fighters are moved apart (m/s at most).")]
    [SerializeField] private float pushSeparationSpeed = 8f;

    private static readonly List<Character> activeCharacters = new List<Character>();
    // Which side of each other fighter this one is on (+1 right, -1 left). It only
    // changes while the two are not blocking each other (apart, jumping over, rolling),
    // so a fighter can never be pushed out the other side.
    private readonly Dictionary<Character, float> pushBoxSides = new Dictionary<Character, float>();
    private float hitstunEndTime = 0f;
    private Character lastAttacker;
    private bool lastHitWasProjectile;
    private float lastHitMoveInstance;
    private float lastHitTime = -999f;

    private float hitlagEndTime = -1f;
    private bool isInHitlag = false;
    private bool hasPendingLaunch = false;
    private Vector3 pendingLaunchVelocity;
    private Vector3 velocityBeforeHitlag;
    private Vector3 launchVelocity;
    private float launchAirSteer = 0f;
    private Vector3 lastPhysicsPosition;
    private bool hasLastPhysicsPosition = false;
    private Collider bodyCollider;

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
    private static readonly int PARAM_RANGED          = Animator.StringToHash("Ranged");
    private static readonly int PARAM_DASH_ATTACK     = Animator.StringToHash("DashAttack");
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
    private static readonly int STATE_RANGED_ATTACK_GROUND    = Animator.StringToHash("Base Layer.RangedAttackGround");
    private static readonly int STATE_RANGED_ATTACK_AIR       = Animator.StringToHash("Base Layer.RangedAttackAir");
    private static readonly int STATE_DASH_ATTACK             = Animator.StringToHash("Base Layer.DashAttack");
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

    // Set once the match is decided and this fighter won: it can't be hit or
    // die any more, and waits for the victory pose.
    private bool matchEndLocked = false;
    // Damage (%) the fighter comes back with on its next respawn (sudden death).
    private float pendingRespawnDamage = 0f;
    private Renderer[] blinkRenderers;

    private struct ColliderPair
    {
        public Collider a;
        public Collider b;
        public ColliderPair(Collider a, Collider b) { this.a = a; this.b = b; }
    }

    private List<ColliderPair> ignoredCollisionPairs = new List<ColliderPair>();

    public void SetOwner(Player player) { owner = player; }

    public bool CanAcceptActions => !isDead && !IsActionLockedByDefense
        && (!isKnockbackControlLocked || IsHitstunCancelWindow(hitstunAirDodgeCancelFrame));
    public bool IsDead => isDead;

    public int FacingDirection => facingDirection >= 0 ? 1 : -1;

    public bool IsInHitstun => isKnockbackControlLocked;

    public bool IsRangedReady => Time.time >= nextRangedTime && CanFireRanged;

    // False while a fighter has nothing to throw (Joker's dynamite already out),
    // so the throw doesn't play with nothing leaving the hand.
    protected virtual bool CanFireRanged => true;

    // The match has ended for this fighter (GAME! called).
    protected bool IsMatchLocked => matchEndLocked;

    // Jumps left before landing (the CPU uses it to know when to up special).
    public int JumpsRemaining => jumpsRemaining;

    // Set by the CPU's AI: this fighter isn't driven by a person.
    public bool IsCpuControlled { get; set; }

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
        TrackDownHeld(direction);
        TrackFastFallTap(direction);
        TrackSdiInput(direction);
        TrackRunTap(direction);

        // Only a fresh press leaves the respawn platform: a direction still held
        // from before the KO used to drop the fighter off it on the first frame.
        bool leavesRevival = Mathf.Abs(direction.x) > 0.3f || direction.y < -0.5f;
        if (onRevivalPlatform && !isDead)
        {
            // The CPU never sends a neutral frame while it walks: no release needed.
            if (!leavesRevival) revivalInputReleased = true;
            else if (revivalInputReleased || IsCpuControlled) LeaveRevivalPlatform();
        }

        if (isDead || isKnockbackControlLocked)
        {
            lastMoveXSign = 0;
            return;
        }

        if (isHangingOnLedge || isClimbingLedge)
        {
            // The ledge reads the direction in FixedUpdate (climb, let go).
            isWalking = false;
            return;
        }

        TrackDefenseDirections(direction);

        if (IsFacingLockedByDefense())
        {
            isWalking = false;
            return;
        }

        TrackDoubleTapTurn(direction);

        isWalking = Mathf.Abs(direction.x) > 0.01f;
        if (smashMovesetReady) TrackRunning(direction);

        if (IsFacingLockedBySmashMoveset()) return;

        if (direction.x > 0.01f)       FaceDirection(1);
        else if (direction.x < -0.01f) FaceDirection(-1);
    }

    // Turns to face a point without walking (the CPU uses it before attacking).
    public void FaceTowards(float worldX)
    {
        if (isDead || isKnockbackControlLocked || isAttacking) return;
        float dx = worldX - transform.position.x;
        if (dx > 0.01f) FaceDirection(1);
        else if (dx < -0.01f) FaceDirection(-1);
    }

    public virtual void Jump()
    {
        if (HandleLedgeJumpInput()) return;
        LeaveRevivalPlatform(true);
        if (HandleDefenseJumpInput()) return;
        if (BufferJumpDuringLandingLag()) return;
        if (isDead || isKnockbackControlLocked || isAttacking || isDodging || isHurt || isLanding) return;

        // Smash moveset: a short jump squat on the ground, so Jump + Attack pressed
        // together can be the up tilt (and Jump + Special the up special).
        if (HandleSmashJump()) return;
        // The same 3-frame jump squat for fighters without the Smash moveset.
        if (HandleGenericJumpSquat()) return;

        DoJump();
    }

    private void DoJump()
    {
        if (isDead || isKnockbackControlLocked || isAttacking || isDodging || isHurt || isLanding || isHelpless) return;

        if (isGrounded || jumpsRemaining > 0)
        {
            bool groundJump = isGrounded;
            ReproduceJumpClip();
            isGrounded = false;

            ClearAllTriggers();

            // The jump animations are played straight from code: a trigger left
            // over from an earlier press could fire later, and the double jump no
            // longer waits for a landing animation (that locked every action until
            // the fighter landed, or for good if it landed while hurt).
            bool firstJump = jumpsRemaining >= 2;
            int jumpState = firstJump ? STATE_JUMP1 : STATE_JUMP2;
            if (animator.HasState(0, jumpState))
            {
                animator.CrossFadeInFixedTime(jumpState, 0.05f, 0, 0f);
            }
            else
            {
                animator.SetTrigger(firstJump ? PARAM_JUMP1 : PARAM_JUMP2);
            }

            jumpsRemaining--;

            if (smashPhysics)
            {
                ApplySmashJumpVelocity(groundJump);
            }
            else
            {
                Vector3 vel = rb.linearVelocity;
                rb.linearVelocity = new Vector3(vel.x, 0f, vel.z);
                rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
                jumpRiseActive = true;
            }
        }
    }

    // Attack 1 standing still is the jab combo. Running on the ground
    // (left or right held) it is the dash attack: one lunging hit of its own.
    public virtual void Attack1()
    {
        if (HandleLedgeActionInput(false)) return;
        LeaveRevivalPlatform();
        if (isKnockbackControlLocked && !TryHitstunCancel(hitstunAerialCancelFrame)) return;
        if (HandleDefenseAttackInput()) return;
        if (isDead || animator == null || isKnockbackControlLocked) return;
        if (smashMovesetReady) { SmashAttackInput(); return; }

        if (isAttacking || isDodging || isHurt || isLanding)
        {
            queuedAttack = QueuedAttackType.Attack1;
            return;
        }

        if (isGrounded && IsSmashRunning && Mathf.Abs(moveInput.x) >= dashAttackInputThreshold && ExecuteDashAttack()) return;

        ExecuteAttack1();
    }

    // Attack 2 standing still (no left or right held) is the fighter's ranged
    // attack, on the ground or in the air, thrown the way the fighter faces.
    // With left or right held, or while the ranged attack is cooling down, it
    // is the kick.
    public virtual void Attack2()
    {
        if (HandleLedgeActionInput(false)) return;
        LeaveRevivalPlatform();
        if (isKnockbackControlLocked && !TryHitstunCancel(hitstunAerialCancelFrame)) return;
        if (HandleDefenseSpecialInput()) return;
        if (isDead || animator == null || isKnockbackControlLocked) return;
        if (smashSpecialsReady) { SmashSpecialInput(); return; }

        if (Mathf.Abs(moveInput.x) < rangedInputThreshold && IsRangedReady)
        {
            RangedAttack(FacingDirection);
            return;
        }

        // Fighters with the Smash Attack moves but their own Special button
        // (Joker, Red Hood) keep their own kick here, not the forward tilt.
        if (smashMovesetReady) { OwnKick(); return; }

        Kick();
    }

    // The fighter's own Attack 2 kick, even when its Attack button uses the Smash moveset.
    private void OwnKick()
    {
        if (isHelpless || groundAttackPending || chargingMove != SmashMove.None) return;

        if (isAttacking || isDodging || isHurt || isLanding)
        {
            queuedAttack = QueuedAttackType.Attack2;
            return;
        }

        ExecuteAttack2();
    }

    // Attack 2 without the ranged check (the CPU kicks even while walking).
    public void Kick()
    {
        if (HandleLedgeActionInput(false)) return;
        LeaveRevivalPlatform();
        if (HandleDefenseAttackInput()) return;
        if (isDead || animator == null || isKnockbackControlLocked) return;
        if (smashMovesetReady) { SmashKick(); return; }

        if (isAttacking || isDodging || isHurt || isLanding)
        {
            queuedAttack = QueuedAttackType.Attack2;
            return;
        }

        ExecuteAttack2();
    }

    // Turns to the given side (+1 right, -1 left) and throws or shoots.
    // The CPU calls this directly.
    public void RangedAttack(int direction)
    {
        if (HandleLedgeActionInput(false)) return;
        LeaveRevivalPlatform();
        if (HandleDefenseSpecialInput()) return;
        if (isDead || animator == null || isKnockbackControlLocked) return;
        if (!IsRangedReady || isHelpless) return;
        if (groundAttackPending || chargingMove != SmashMove.None) return;

        if (isAttacking || isDodging || isHurt || isLanding)
        {
            queuedAttack = QueuedAttackType.Ranged;
            queuedRangedDirection = direction >= 0 ? 1 : -1;
            return;
        }

        ExecuteRangedAttack(direction);
    }

    // Spawns what the fighter throws or shoots. Called when the object leaves
    // the hand (Range Release Time after the throw starts).
    protected virtual void LongDistanceAttack()
    {
        
    }

    private void ExecuteRangedAttack(int direction)
    {
        if (isKnockbackControlLocked || !IsRangedReady) return;

        FaceDirection(direction >= 0 ? 1 : -1);
        lastAttackTime = Time.time;
        nextRangedTime = Time.time + rangedCooldown;
        isAttacking = true;
        if (rangedClip != null) sfxSource.PlayOneShot(rangedClip);
        else ReproduceAttack2Clip();
        queuedAttack = QueuedAttackType.None;
        DeactivateAllHitboxes();
        ClearAllTriggers();
        animator.SetTrigger(PARAM_RANGED);

        CancelRangedRelease();
        rangedReleaseRoutine = StartCoroutine(ReleaseRangedAfter(rangedReleaseTime));
    }

    private IEnumerator ReleaseRangedAfter(float delay)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        rangedReleaseRoutine = null;
        if (isDead || isKnockbackControlLocked) yield break;
        LongDistanceAttack();
    }

    private void CancelRangedRelease()
    {
        if (rangedReleaseRoutine != null)
        {
            StopCoroutine(rangedReleaseRoutine);
            rangedReleaseRoutine = null;
        }
    }

    // ---- Helpers for the fighters' ranged attacks ----

    // Free to keep a move going (Red Hood's second shot): not KO'd, flinching,
    // held by a grab, dazed or stopped by the end of the match.
    protected bool IsActingFree => !isDead && !isKnockbackControlLocked && grabbedBy == null && !isDizzy && !matchEndLocked;

    protected void PlaySound(AudioClip clip)
    {
        if (clip != null && sfxSource != null) sfxSource.PlayOneShot(clip);
    }

    // Finds a child at any depth by name (hands, held guns, knives...).
    protected Transform FindDeepChild(string childName)
    {
        return FindDeepChild(transform, childName);
    }

    protected static Transform FindDeepChild(Transform parent, string childName)
    {
        foreach (Transform child in parent)
        {
            if (child.name == childName) return child;
            Transform found = FindDeepChild(child, childName);
            if (found != null) return found;
        }
        return null;
    }

    // Where a projectile starts: in front of the fighter at the given point's
    // height (a hand or a gun), kept inside the body's height and on the fight line.
    protected Vector3 GetProjectileSpawnPoint(Transform from, float forwardOffset)
    {
        Vector3 basePos = from != null ? from.position : transform.position;
        float y = basePos.y;
        if (bodyCollider != null && bodyCollider.enabled)
        {
            Bounds b = bodyCollider.bounds;
            y = Mathf.Clamp(y, b.center.y - b.extents.y * 0.3f, b.max.y - 0.1f);
        }
        float x = (from != null ? from.position.x : transform.position.x) + FacingDirection * forwardOffset;
        return new Vector3(x, y, transform.position.z);
    }

    // Kept for older callers: the launch direction comes from where the attacker stands.
    public void TakeDamage(float dmg, Vector3 attackerPosition)
    {
        float directionX = transform.position.x - attackerPosition.x;
        int dir = Mathf.Abs(directionX) > 0.01f ? (directionX > 0f ? 1 : -1) : -FacingDirection;
        TakeHit(new HitData
        {
            damage = dmg,
            attacker = null,
            directionX = dir,
            knockback = groundAttack2,
            knockbackMultiplier = 1f,
            attackerFreezes = false
        });
    }

    // The knockback settings of the attack this fighter is doing right now.
    public AttackKnockback GetCurrentAttackKnockback()
    {
        if (animator != null)
        {
            if (smashMovesetReady)
            {
                AttackKnockback move = GetMovesetKnockback(animator.GetCurrentAnimatorStateInfo(0));
                if (move == null && animator.IsInTransition(0)) move = GetMovesetKnockback(animator.GetNextAnimatorStateInfo(0));
                if (move != null) return move;
            }

            AttackKnockback current = GetAttackKnockbackForState(animator.GetCurrentAnimatorStateInfo(0).fullPathHash);
            if (current != null) return current;

            if (animator.IsInTransition(0))
            {
                AttackKnockback next = GetAttackKnockbackForState(animator.GetNextAnimatorStateInfo(0).fullPathHash);
                if (next != null) return next;
            }
        }

        return isGrounded ? groundAttack1 : airAttack;
    }

    public AttackKnockback GetProjectileKnockback()
    {
        return projectileKnockback;
    }

    private AttackKnockback GetAttackKnockbackForState(int stateHash)
    {
        if (stateHash == STATE_BASE_ATTACK_GROUND_1) return groundAttack1;
        if (stateHash == STATE_BASE_ATTACK_GROUND_2) return groundAttack2;
        if (stateHash == STATE_BASE_ATTACK_AIR) return airAttack;
        if (stateHash == STATE_SPECIAL_ATTACK_GROUND_1) return specialGround1;
        if (stateHash == STATE_SPECIAL_ATTACK_GROUND_2) return specialGround2;
        if (stateHash == STATE_SPECIAL_ATTACK_AIR) return specialAir;
        if (stateHash == STATE_DASH_ATTACK) return dashAttack;
        return null;
    }

    /// <summary>
    /// Applies a Smash-style hit: damage, a short freeze for both fighters (hitlag),
    /// then a launch whose strength follows the Super Smash Bros knockback formula.
    /// Returns true if the hit landed.
    /// </summary>
    public bool TakeHit(HitData hit)
    {
        if (isInvulnerable || isDead || matchEndLocked || onRevivalPlatform) return false;

        // Smash dodges: invincible only on their invincible frames.
        if (!hit.isThrow && IsDodgeIntangible()) return false;

        // The same attacker can't land several hits in the same instant (stops
        // double hits from hand + foot hitboxes of one attack). Projectiles only
        // count against the same projectile: a punch, or the previous shot, used
        // to make the next shot fly straight through the fighter or the shield.
        // Only the same use of the same move counts: jab 2 could be refused when
        // jab 1 landed late.
        bool sameHitSource = hit.attacker != null && hit.attacker == lastAttacker
            && hit.isProjectile == lastHitWasProjectile
            && hit.moveInstance == lastHitMoveInstance;
        if (sameHitSource && Time.time - lastHitTime < GetRehitDelay(hit))
        {
            return false;
        }

        // Batman's cape (side special): the hit is blocked and the attacker is hurt.
        if (TryCapeCounter(hit)) return false;

        AttackKnockback kb = hit.knockback ?? groundAttack2;
        float damage = hit.damage * Mathf.Max(0f, kb.damageMultiplier);

        if (hit.attacker != null && hit.attacker != this)
        {
            // Smash's stale moves (the same move over and over gets weaker) and
            // the weaker aerials out of a short hop.
            if (!hit.isCounter) damage *= hit.attacker.TakeStaleMultiplier(hit.moveId, hit.moveInstance);
            if (hit.attacker.IsShortHopAerialActive()) damage *= hit.attacker.shortHopAerialDamage;
        }

        lastAttacker = hit.attacker;
        lastHitTime = Time.time;
        lastHitWasProjectile = hit.isProjectile;
        lastHitMoveInstance = hit.moveInstance;

        // A fighter's own guard or counter (Red Hood's) takes the hit. It comes after
        // the lines above so the same attack can't hit the guard again every frame.
        // It counts as taken (like the shield), so the same hitbox doesn't hit the
        // guard again every quarter second, soaking damage and adding rage each time.
        if (InterceptOwnHit(hit)) return true;

        // The shield (or a parry) takes the hit.
        if (!hit.isThrow && TryBlockWithShield(hit, damage)) return true;

        queuedAttack = QueuedAttackType.None;
        CancelRangedRelease();
        CancelDashAttack();
        CancelSmashMoves(true);
        CancelLedge();
        OnDefenseHit();
        genericJumpSquatEnd = -1f;
        fastFalling = false;
        ledgeGrabsSinceLanding = 0;
        ledgeInvincibilityUsed = false;
        landingLagEndTime = -1f;
        isLanding = false;
        jumpRiseActive = false;
        isAttacking = false;
        isDodging = false;
        isHurt = true;
        isKnockbackTrajectoryActive = true;
        isKnockbackControlLocked = true;
        DeactivateAllHitboxes();
        ReproduceHurtClip();
        FlashRed();
        damageReceived += damage;
        OnDamageTaken(damage);
        if (animator != null)
        {
            ClearAllTriggers();
            animator.SetTrigger(PARAM_HURT);
        }

        float knockback = CalculateKnockback(damageReceived, damage, kb, hit.knockbackMultiplier) * GetRageMultiplier(hit.attacker);
        float launchAngle = AdjustLaunchAngleForGround(kb.launchAngle);
        pendingLaunchVelocity = CalculateLaunchVelocity(knockback, launchAngle, hit.directionX);
        pendingVerticalLaunch = launchAngle >= 70f && launchAngle <= 110f;
        hasPendingLaunch = true;
        launchVelocity = Vector3.zero;
        launchAirSteer = 0f;

        // Hitlag: both fighters freeze for a moment so the hit feels heavy.
        // The first two jabs barely freeze, so the combo flows into its last hit.
        float hitlag = CalculateHitlag(damage) * (hit.attacker != null && hit.attacker.IsInJabChain ? 0.3f : 1f);
        BeginHitlag(hitlag);
        if (hit.attacker != null && hit.attackerFreezes && hit.attacker != this)
        {
            hit.attacker.BeginHitlag(hitlag);
        }

        float hitstun = ComputeSmashHitstun(knockback, out pendingLaunchSpeedUp);
        hitstunEndTime = Time.time + hitlag + hitstun;
        lastHitKnockback = knockback;

        PlayHitEffects(hit, damage, knockback);

        if (hitRestoresDoubleJump)
        {
            jumpsRemaining = Mathf.Max(jumpsRemaining, 1);
        }

        float hurtDuration = Mathf.Clamp(hitstun, minHurtDuration, maxHurtDuration);
        if (animator != null)
        {
            float clipLen = GetAnimationClipLength("Hurt");
            if (clipLen > 0f && hurtDuration > 0f)
            {
                isAnimatorSpeedOverridden = true;
                hurtAnimatorSpeed = clipLen / hurtDuration;
            }
        }
        ApplyAnimatorSpeed();
        if (hurtRecoveryRoutine != null) StopCoroutine(hurtRecoveryRoutine);
        hurtRecoveryRoutine = StartCoroutine(EndHurtAfter(hitlag + hurtDuration));
        return true;
    }

    // Super Smash Bros knockback formula (percent p after the hit, damage d, weight w):
    // ((p/10 + p*d/20) * 200/(w+100) * 1.4 + 18) * growth/100 + base
    private float CalculateKnockback(float percent, float damage, AttackKnockback kb, float multiplier)
    {
        float w = Mathf.Max(1f, weight);
        float scaled = (percent / 10f + percent * damage / 20f) * (200f / (w + 100f)) * 1.4f + 18f;
        float knockback = scaled * (kb.knockbackGrowth / 100f) + kb.baseKnockback;
        return Mathf.Max(0f, knockback * Mathf.Max(0f, multiplier));
    }

    private Vector3 CalculateLaunchVelocity(float knockback, float angleDegrees, int directionX)
    {
        float dir = directionX >= 0 ? 1f : -1f;
        float speed = Mathf.Min(knockback * knockbackToSpeed, maxLaunchSpeed);
        float angle = angleDegrees * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(angle) * dir, Mathf.Sin(angle), 0f) * speed;
    }

    // Smash: hitlag frames = damage * 0.65 + 6.
    private float CalculateHitlag(float damage)
    {
        if (hitlagScale <= 0f) return 0f;
        return Mathf.Min((damage * 0.65f + 6f) / 60f * hitlagScale, maxHitlag);
    }

    public void BeginHitlag(float duration)
    {
        if (duration <= 0f || isDead)
        {
            if (!isInHitlag && hasPendingLaunch) Launch();
            return;
        }

        if (!isInHitlag)
        {
            velocityBeforeHitlag = rb != null ? rb.linearVelocity : Vector3.zero;
            isInHitlag = true;
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.useGravity = false;
            }
        }

        float newEnd = Mathf.Max(hitlagEndTime, Time.time + duration);
        // The frozen time doesn't count against the window for the next jab.
        if (jabChainUntil >= Time.time) jabChainUntil += newEnd - Mathf.Max(hitlagEndTime, Time.time);
        hitlagEndTime = newEnd;
        ApplyAnimatorSpeed();
    }

    private void EndHitlag()
    {
        isInHitlag = false;
        hitlagEndTime = -1f;
        if (rb != null && !isDead)
        {
            rb.useGravity = true;
            rb.linearVelocity = velocityBeforeHitlag;
        }
        ApplyAnimatorSpeed();

        if (hasPendingLaunch)
        {
            Launch();
        }
    }

    // Forgets any freeze or launch in progress (death, respawn).
    private void ClearHitAndLaunchState()
    {
        isInHitlag = false;
        hitlagEndTime = -1f;
        hasPendingLaunch = false;
        pendingLaunchVelocity = Vector3.zero;
        velocityBeforeHitlag = Vector3.zero;
        launchVelocity = Vector3.zero;
        launchAirSteer = 0f;
        hasLastPhysicsPosition = false;
        ApplyAnimatorSpeed();
    }

    // Sends the fighter flying. The velocity is replaced (never added to), so
    // hits can't stack upward. Holding a direction bends it a little (DI).
    private void Launch()
    {
        hasPendingLaunch = false;
        if (rb == null || isDead) return;

        Vector3 launch = pendingLaunchVelocity;
        float speed = launch.magnitude;
        if (speed > 0.01f && maxDirectionalInfluence > 0f)
        {
            Vector3 dir = launch / speed;
            Vector2 input = Vector2.ClampMagnitude(moveInput, 1f);
            // Holding perpendicular to the launch bends it the most (like Smash DI).
            float perpendicular = dir.x * input.y - dir.y * input.x;
            float bend = Mathf.Clamp(perpendicular, -1f, 1f) * maxDirectionalInfluence * Mathf.Deg2Rad;
            float cos = Mathf.Cos(bend);
            float sin = Mathf.Sin(bend);
            launch = new Vector3(dir.x * cos - dir.y * sin, dir.x * sin + dir.y * cos, 0f) * speed;
        }

        BeginSmashLaunch(ref launch);
        if (smashPhysics && lastHitKnockback >= 60f && PredictsKO(launch))
        {
            bool finalStock = owner != null && owner.lives <= 1;
            SmashFx.FinishZoom(GetBodyCenter(), finalStock);
        }

        isGrounded = launch.y <= 0.01f && isGrounded;
        airDodgeUsed = false;
        launchVelocity = launch;
        launchAirSteer = 0f;
        rb.linearVelocity = launch;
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
        ApplyAnimatorSpeed();
    }

    // One place decides the animator speed: frozen in hitlag, sped up or slowed
    // down while hurt, otherwise normal.
    private void ApplyAnimatorSpeed()
    {
        if (animator == null) return;

        if (isInHitlag)
        {
            animator.speed = 0f;
        }
        else if (isAnimatorSpeedOverridden)
        {
            animator.speed = hurtAnimatorSpeed;
        }
        else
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

    public virtual void Dodge()
    {
        if (HandleLedgeActionInput(true)) return;
        LeaveRevivalPlatform();
        if (smashPhysics)
        {
            SmashDodgePressed();
            return;
        }
        if (isDead || animator == null || isAttacking || isDodging || isHurt || isLanding) return;
        if (isHelpless || groundAttackPending || chargingMove != SmashMove.None) return;

        // Like Smash: a short wait between dodges, and one air dodge until the
        // fighter lands or gets hit, so dodges can't be chained forever.
        if (Time.time < nextDodgeTime) return;
        if (!isGrounded)
        {
            if (airDodgeUsed) return;
            airDodgeUsed = true;
        }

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
        nextDodgeTime = Time.time + dodgeCooldown;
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

    // The physics bodies of two fighters never touch: that made fighters stand on
    // each other's heads and launch each other up. The push box in FixedUpdate keeps
    // them apart instead, like Smash. Only solid (non-trigger) colliders are ignored,
    // so hitboxes still detect hits.
    private void IgnoreBodyCollisionsWithOtherFighters()
    {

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
        // animator back to its normal speed here or it stays sped up (or frozen
        // by hitlag).
        if (isInHitlag && rb != null && !isDead) rb.useGravity = true;
        ClearHitAndLaunchState();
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
        animator.ResetTrigger(PARAM_RANGED);
        animator.ResetTrigger(PARAM_DASH_ATTACK);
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
        foreach (Collider c in GetComponents<Collider>())
        {
            if (c != null && !c.isTrigger) { bodyCollider = c; break; }
        }
        SetUpFighterBodyMaterial();

        if (rb == null) rb = gameObject.AddComponent<Rigidbody>();

        rb.isKinematic = false;
        rb.useGravity = true;

        defaultConstraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ | RigidbodyConstraints.FreezePositionZ;
        rb.constraints = defaultConstraints;

        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

        if (animator != null)
        {
            previousAnimatorSpeed = animator.speed > 0f ? animator.speed : 1f;
            animator.enabled = true;
            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.Normal;
            animator.SetBool(PARAM_NEEDS_LANDING, false);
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
        InitSmashMoveset();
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
        UpdateSmashMoveset();
        UpdateSmashPhysicsTimers();
        UpdateDefense();
        UpdateDodgeState();
        UpdateHurtState();
        UpdateLandingState();

        if (Time.time - lastAttackTime > comboResetTime)
        {
            attackComboIndex = 0;
            specialComboIndex = 0;
        }

        UpdateSmashAnimatorSpeed();
    }

    void FixedUpdate()
    {
        if (isDead) return;

        if (isInHitlag)
        {
            // Frozen: no movement, no gravity, until the hitlag ends.
            if (Time.time >= hitlagEndTime)
            {
                EndHitlag();
            }
            else
            {
                rb.linearVelocity = Vector3.zero;
                ApplySdiNudge();
                KeepOnFightPlane(0f);
                return;
            }
        }

        if (UpdateRevivalPhysics())
        {
            KeepOnFightPlane(0f);
            return;
        }

        if (UpdateGrabbedPhysics())
        {
            if (animator != null) animator.SetBool(PARAM_IS_WALKING, false);
            return;
        }

        if (UpdateLedgePhysics())
        {
            UpdateFloatingPlatforms();
            return;
        }

        UpdateGroundedFromProbe();
        UpdateFloatingPlatforms();
        ApplyLaunchDecay();
        ApplyHorizontalMovement();
        ApplyFallGravity();
        ApplyAirDodgeBurst();
        EmitLaunchTrail();

        if (rb != null)
            rb.MoveRotation(desiredRotation);

        if (animator != null)
        {
            animator.SetBool(PARAM_IS_GROUNDED, isGrounded);
            animator.SetBool(PARAM_IS_WALKING, isWalking);
        }

        ApplyPushBox();
        KeepOnFightPlane(0f);

        if (CheckBlastZoneCrossed()) return;
    }

    // isGrounded is set by landing, but nothing used to clear it when the fighter
    // walked off an edge or a platform. This looks just under the feet each
    // physics step; with no ground or platform there for a moment, the fighter
    // is falling: air animation, air attacks, fall gravity and fast fall.
    // Walking off keeps only the double jump, like Smash.
    private void UpdateGroundedFromProbe()
    {
        if (!isGrounded || bodyCollider == null || !bodyCollider.enabled)
        {
            noGroundSince = -1f;
            return;
        }

        if (HasGroundUnderFeet())
        {
            noGroundSince = -1f;
            return;
        }

        if (noGroundSince < 0f)
        {
            noGroundSince = Time.time;
            return;
        }

        if (Time.time - noGroundSince < leaveGroundDelay) return;

        noGroundSince = -1f;
        isGrounded = false;
        jumpsRemaining = Mathf.Min(jumpsRemaining, 1);
    }

    // Only a surface the feet stand on counts: touching the side of the stage
    // used to count as standing on it, which kept the fighter stuck to the wall.
    private bool HasGroundUnderFeet()
    {
        Bounds b = bodyCollider.bounds;
        Vector3 center = new Vector3(b.center.x, b.min.y - 0.05f, b.center.z);
        Vector3 halfExtents = new Vector3(Mathf.Max(0.05f, b.extents.x * 0.9f), 0.12f, Mathf.Max(0.05f, b.extents.z * 0.9f));
        int count = Physics.OverlapBoxNonAlloc(center, halfExtents, groundProbeHits, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);

        bool solidGround = false;
        bool floatingPlatform = false;
        for (int i = 0; i < count; i++)
        {
            Collider c = groundProbeHits[i];
            if (c == null || c == bodyCollider) continue;
            GameObject go = c.gameObject;
            if (!IsGroundObject(go) && !(c.attachedRigidbody != null && IsGroundObject(c.attachedRigidbody.gameObject))) continue;
            if (c.bounds.max.y > b.min.y + 0.25f) continue; // a wall beside the fighter, not a floor
            if (IsIgnoringPlatform(c)) continue;           // dropping or jumping through it

            if (c.GetComponent<OneWayPlatform>() != null) floatingPlatform = true;
            else solidGround = true;
        }

        standingOnSoftPlatformOnly = floatingPlatform && !solidGround;
        return solidGround || floatingPlatform;
    }

    private static bool IsGroundObject(GameObject go)
    {
        return go.CompareTag("Ground") || go.CompareTag("Platform");
    }

    // Keeps the fighter on its own z (no stepping into depth) and applies the push box.
    private void KeepOnFightPlane(float pushX)
    {
        Vector3 pos = rb.position;
        pos.x += pushX;
        pos.z = fixedZPosition;
        rb.MovePosition(pos);
    }

    // The launch slows down over time (Smash's knockback decay). Only the launch part
    // of the speed fades; gravity keeps working normally.
    private void ApplyLaunchDecay()
    {
        if (rb == null || launchVelocity.sqrMagnitude <= 0.0001f)
        {
            launchVelocity = Vector3.zero;
            return;
        }

        bool slidingOnGround = isGrounded && launchVelocity.y <= 0.01f;
        float decay = (slidingOnGround ? launchGroundFriction : launchSpeedDecay * launchDecayScale) * Time.fixedDeltaTime;
        Vector3 newLaunch = Vector3.MoveTowards(launchVelocity, Vector3.zero, decay);

        Vector3 vel = rb.linearVelocity;
        vel.y += newLaunch.y - launchVelocity.y;
        rb.linearVelocity = vel;
        launchVelocity = newLaunch;
    }

    // Snappier jumps: extra gravity on the way down, and fast fall when holding Down.
    private void ApplyFallGravity()
    {
        // Joker's balloons, Red Hood's grapnel... set the fall themselves.
        if (ApplyOwnVerticalMotion()) return;

        if (smashPhysics)
        {
            ApplySmashGravity();
            return;
        }
        if (rb == null || isGrounded || isKnockbackControlLocked) return;

        Vector3 vel = rb.linearVelocity;
        ApplyJumpRiseGravity(ref vel);
        if (vel.y < 0f && fallGravityMultiplier > 1f)
        {
            vel.y += Physics.gravity.y * (fallGravityMultiplier - 1f) * Time.fixedDeltaTime;
        }

        if (fastFallSpeed > 0f && moveInput.y < -0.5f && vel.y < fastFallStartSpeed)
        {
            vel.y = Mathf.Min(vel.y, -fastFallSpeed);
        }

        rb.linearVelocity = vel;
    }

    // Smash push box: two fighters can't stand inside each other.
    // - Walking into someone who stands still shoves them slowly (pushWalkSpeed).
    // - If both walk into each other, neither moves.
    // - Any overlap is pushed apart through the velocity, so the physics step can't undo it.
    // - Each fighter remembers which side of the other it is on, so it can never be
    //   squeezed through to the other side.
    // Rolling (dodge) and jumping over still pass.
    private void ApplyPushBox()
    {
        if (rb == null) return;

        Vector3 vel = rb.linearVelocity;
        Vector3 myPos = rb.position;
        GetBodyHeightRange(out float myBottom, out float myTop);
        float dt = Mathf.Max(0.0001f, Time.fixedDeltaTime);
        bool iCanBlock = blockOtherFighters && !isDodging && pushBoxHalfWidth > 0f;

        foreach (var other in activeCharacters)
        {
            if (other == null || other == this) continue;

            Vector3 otherPos = other.rb != null ? other.rb.position : other.transform.position;
            float dx = myPos.x - otherPos.x;
            float minDistance = pushBoxHalfWidth + other.pushBoxHalfWidth;

            other.GetBodyHeightRange(out float otherBottom, out float otherTop);
            float heightOverlap = Mathf.Min(myTop, otherTop) - Mathf.Max(myBottom, otherBottom);
            float smallerHeight = Mathf.Max(0.01f, Mathf.Min(myTop - myBottom, otherTop - otherBottom));
            bool sameHeight = heightOverlap >= smallerHeight * pushBoxHeightOverlap;

            if (other.grabbedBy == this || grabbedBy == other || grabPhase == GrabPhase.Throwing)
            {
                // A grab holds them together and throws move one round the other: no pushing
                // (the thrower stays put until the throw ends), and the side is whatever
                // it is when they let go.
                pushBoxSides[other] = Mathf.Abs(dx) > 0.001f ? Mathf.Sign(dx) : 1f;
                continue;
            }

            bool blocking = iCanBlock && sameHeight && !other.isDead && !other.isDodging
                && other.blockOtherFighters
                && Mathf.Abs(dx) < minDistance + 0.05f;

            if (!blocking || !pushBoxSides.TryGetValue(other, out float side))
            {
                // Not touching (or allowed to pass): just keep track of the side.
                side = Mathf.Abs(dx) > 0.001f ? Mathf.Sign(dx) : (GetEntityId().GetHashCode() < other.GetEntityId().GetHashCode() ? -1f : 1f);
                pushBoxSides[other] = side;
                if (!blocking) continue;
            }

            // Speed toward the other fighter (positive = walking into them).
            // A fighter flying from a hit keeps its launch; only walking is held back.
            float towardSpeed = -side * vel.x;
            if (towardSpeed > 0f && !isKnockbackControlLocked)
            {
                bool otherPushesBack = other.moveInput.x * side > 0.1f;
                float allowed = otherPushesBack ? 0f : pushWalkSpeed;
                if (towardSpeed > allowed)
                {
                    vel.x += side * (towardSpeed - allowed);
                }
            }

            // Push out of any overlap, measured on the remembered side.
            float gap = side * dx; // distance on the correct side; negative = crossed over
            float overlap = minDistance - gap;
            if (overlap > 0f)
            {
                // Each fighter moves itself half way; if the other can't move (frozen
                // in hitlag), this one takes the whole correction.
                float share = other.isInHitlag ? 1f : 0.5f;
                float separation = Mathf.Min(overlap * share / dt, pushSeparationSpeed);
                vel.x += side * separation;
            }
        }

        if (grabPhase == GrabPhase.Throwing) vel.x = 0f;
        rb.linearVelocity = vel;
    }

    private void GetBodyHeightRange(out float bottom, out float top)
    {
        if (bodyCollider != null && bodyCollider.enabled)
        {
            Bounds b = bodyCollider.bounds;
            bottom = b.min.y;
            top = b.max.y;
            return;
        }

        float y = rb != null ? rb.position.y : transform.position.y;
        bottom = y;
        top = y + 3f;
    }

    // A fighter launched very fast could skip over a thin blast-zone trigger in one
    // physics step, so check the path between steps too.
    private bool CheckBlastZoneCrossed()
    {
        Vector3 current = rb.position;
        bool check = hasLastPhysicsPosition && isKnockbackTrajectoryActive;
        Vector3 previous = lastPhysicsPosition;
        lastPhysicsPosition = current;
        hasLastPhysicsPosition = true;

        if (!check) return false;

        Vector3 path = current - previous;
        float distance = path.magnitude;
        if (distance < 0.3f) return false;

        RaycastHit[] hits = Physics.RaycastAll(previous, path / distance, distance, Physics.AllLayers, QueryTriggerInteraction.Collide);
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider != null && hit.collider.CompareTag("Barrier"))
            {
                Die();
                return true;
            }
        }

        return false;
    }

    // Fighters already hit by this activation of the attack's hitboxes, shared by
    // all its limbs. Each limb used to keep its own list, so a move with four
    // limb hitboxes (down air) could land four times per window.
    private readonly HashSet<Character> hitThisActivation = new HashSet<Character>();
    private int hitActivationFrame = -1;

    public bool WasHitThisActivation(Character target) => hitThisActivation.Contains(target);
    public void MarkHitThisActivation(Character target) => hitThisActivation.Add(target);

    public void ActivateHitboxByName(string hitboxName)
    {
        // Grab and throw poses borrow attack clips: their hitboxes stay off.
        if (suppressAnimationHitboxes) return;
        // The interrupted clip can still send its events while the fighter
        // flinches, is held or is dazed: no punch should come out then.
        if (isDead || isKnockbackControlLocked || isHurt || grabbedBy != null || isDizzy) return;

        // Hitboxes turned on in the same frame belong to the same activation.
        if (hitActivationFrame != Time.frameCount)
        {
            hitActivationFrame = Time.frameCount;
            hitThisActivation.Clear();
        }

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

        StopLaunchAgainstSolid(collision);

        if (isHangingOnLedge || isClimbingLedge) return;

        // Only landing on top counts: bumping into the side or the underside of
        // the stage is not standing on it.
        if (collision.gameObject.CompareTag("Ground") || collision.gameObject.CompareTag("Platform"))
        {
            // Not while still rising: brushing the stage's top corner on the way
            // up used to count as a landing and gave the double jump back.
            if (rb != null && rb.linearVelocity.y > 0.1f) return;

            foreach (ContactPoint c in collision.contacts)
                if (Vector3.Dot(c.normal, Vector3.up) > 0.5f) { Land(); break; }
        }
    }

    void OnCollisionStay(Collision collision)
    {
        if (isDead || isHangingOnLedge || isClimbingLedge) return;

        StopLaunchAgainstSolid(collision);

        if (collision.gameObject.CompareTag("Platform"))
        {
            foreach (ContactPoint c in collision.contacts)
                if (Vector3.Dot(c.normal, Vector3.up) > 0.5f && (isGrounded || rb == null || rb.linearVelocity.y <= 0.1f)) { if (!isGrounded) Land(); return; }
        }

        // A fighter knocked along the ground never "re-enters" it, so land here too,
        // but only while not moving up (so a jump can't be cancelled by this).
        if (collision.gameObject.CompareTag("Ground") && !isGrounded && rb != null && rb.linearVelocity.y <= 0.1f)
        {
            foreach (ContactPoint c in collision.contacts)
                if (Vector3.Dot(c.normal, Vector3.up) > 0.5f) { Land(); return; }
        }
    }

    // A launched fighter that hits a wall or the stage's underside stops there.
    // The launch speed used to be put back every physics step, so the fighter
    // stayed pressed against the wall until the launch faded.
    private void StopLaunchAgainstSolid(Collision collision)
    {
        if (launchVelocity.sqrMagnitude <= 0.0001f) return;
        if (!collision.gameObject.CompareTag("Ground") && !collision.gameObject.CompareTag("Platform")) return;

        foreach (ContactPoint c in collision.contacts)
        {
            // Side of a wall, pushing into it.
            if (Mathf.Abs(c.normal.x) > 0.5f && launchVelocity.x * c.normal.x < 0f)
                launchVelocity.x = 0f;

            // Underside of the stage, while launched upward.
            if (c.normal.y < -0.5f && launchVelocity.y > 0f)
                launchVelocity.y = 0f;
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
        if (isDead || matchEndLocked) return;
        isDead = true;

        PlayKOBlast();
        ResetDefenseState();
        ResetSmashPhysicsState();
        ClearRevivalPlatform();

        // Tell the match right away (not after the death animation), so it can
        // tell a knockout on the last life from two at the same moment.
        if (owner != null) owner.OnCharacterKnockedOut();

        CancelRangedRelease();
        CancelDashAttack();
        CancelSmashMoves(true);
        CancelLedge();
        CancelTimedInvulnerability();
        respawnInvulnerableUntil = -1f;
        StopRespawnBlink();
        queuedAttack = QueuedAttackType.None;
        isAttacking = false;
        isDodging = false;
        isHurt = false;
        isLanding = false;
        isInvulnerable = true;
        moveInput = Vector2.zero;
        ClearHitAndLaunchState();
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

        HideRenderersForDeath();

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
        // The respawn point is above the stage, so the fighter starts falling
        // and lands normally (air animation, air attacks, fast fall).
        isGrounded = false;
        jumpsRemaining = 2;
        airDodgeUsed = false;
        nextDodgeTime = 0f;
        nextRangedTime = 0f;
        noGroundSince = -1f;
        isAttacking = false;
        isDodging = false;
        isHurt = false;
        isLanding = false;
        landingLagEndTime = -1f;
        queuedAttack = QueuedAttackType.None;
        CancelSmashMoves(true);
        CancelLedge();
        ledgeInvincibilityUsed = false;
        platformDropUntil = -1f;
        jumpRiseActive = false;
        sideSpecialAirUsed = false;
        isInvulnerable = true;
        damageReceived = pendingRespawnDamage;
        pendingRespawnDamage = 0f;
        DeactivateAllHitboxes();
        moveInput = Vector2.zero;
        isKnockbackTrajectoryActive = false;
        isKnockbackControlLocked = false;
        hitstunEndTime = 0f;
        lastAttacker = null;
        ClearHitAndLaunchState();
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

        ResetDefenseState();
        ResetSmashPhysicsState();
        shieldHP = shieldMaxHP;
        ledgeGrabsSinceLanding = 0;

        if (owner != null) owner.SpawnCharacter(this, false);
        // Shown again only once moved to the respawn point (no flash where it was KO'd).
        RestoreRenderersAfterDeath();
        if (MusicManager.Instance != null) MusicManager.Instance.PlayCharacterRespawn();
        if (revivalPlatform && smashPhysics)
        {
            StartRevivalPlatform();
        }
        else
        {
            StartRespawnInvulnerability(respawnInvulnerabilityDuration);
            StartRespawnBlink(respawnInvulnerabilityDuration);
        }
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

    // Renderers that were showing when the fighter was KO'd. Some start hidden
    // on purpose (Batman's hand batarangs, intro props), so turning every
    // renderer back on made them appear after a respawn.
    private readonly List<Renderer> renderersShownBeforeDeath = new List<Renderer>();
    private bool renderersHiddenForDeath;

    private void HideRenderersForDeath()
    {
        renderersShownBeforeDeath.Clear();
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled) continue;
            renderersShownBeforeDeath.Add(r);
            r.enabled = false;
        }
        renderersHiddenForDeath = true;
    }

    private void RestoreRenderersAfterDeath()
    {
        if (!renderersHiddenForDeath) return;
        foreach (Renderer r in renderersShownBeforeDeath)
        {
            if (r != null) r.enabled = true;
        }
        renderersShownBeforeDeath.Clear();
        renderersHiddenForDeath = false;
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
        float targetX = moveInput.x * (smashPhysics ? airSpeed : speed);

        if (isKnockbackControlLocked)
        {
            // Hitstun: no steering, the fighter just follows the launch.
            launchAirSteer = 0f;
            vel.x = launchVelocity.x;
        }
        else if (isKnockbackTrajectoryActive && !isGrounded)
        {
            // Hitstun is over but the fighter is still flying: they can steer on
            // top of the launch, which keeps fading on its own.
            launchAirSteer = Mathf.MoveTowards(launchAirSteer, targetX, launchAirControl * Time.fixedDeltaTime);
            vel.x = launchVelocity.x + launchAirSteer;
        }
        else if (IsDashLunging)
        {
            // Dash attack: slide forward and slow to a stop, whatever is held.
            float t = Mathf.InverseLerp(dashAttackStartTime, dashAttackEndTime, Time.time);
            vel.x = dashAttackDirection * dashAttackSpeed * (1f - t);
        }
        else if (IsHeldInPlaceByDefense())
        {
            vel.x = SmashHorizontalSpeed(vel.x);
        }
        else if (ApplySmashMovesetHorizontal(ref vel, targetX))
        {
            // Smash moveset: standing still during ground moves, less steering when helpless.
        }
        else if (smashPhysics)
        {
            vel.x = SmashHorizontalSpeed(vel.x);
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
            launchVelocity = Vector3.zero;
            launchAirSteer = 0f;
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

    private bool ExecuteDashAttack()
    {
        if (isKnockbackControlLocked || !HasAnimatorTrigger(PARAM_DASH_ATTACK)) return false;

        dashAttackDirection = moveInput.x >= 0f ? 1 : -1;
        FaceDirection(dashAttackDirection);
        lastAttackTime = Time.time;
        isAttacking = true;
        ReproduceAttack1Clip();
        queuedAttack = QueuedAttackType.None;
        DeactivateAllHitboxes();
        ClearAllTriggers();
        attackComboIndex = 0;
        animator.SetTrigger(PARAM_DASH_ATTACK);

        dashAttackStartTime = Time.time;
        dashAttackEndTime = Time.time + Mathf.Max(0f, dashAttackDuration);
        return true;
    }

    private bool IsDashLunging => isGrounded && Time.time < dashAttackEndTime;

    private void CancelDashAttack()
    {
        dashAttackEndTime = -1f;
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

        // A fighter's own special keeps it busy until it ends the move itself.
        if (ownSpecialActive)
        {
            isAttacking = true;
            return;
        }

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

        // A move played from code shows in the animator only after its next update.
        if (Time.time < moveStartGraceUntil) return;

        if (!isAttacking) return;

        isAttacking = false;
        OnSmashMoveEnded();
        ProcessQueuedAttack();
    }

    // Does the attack pressed while the fighter was busy (attacking, landing).
    private void ProcessQueuedAttack()
    {
        if (isAttacking || isDodging || isHurt || isLanding || isDead) return;

        if (smashMovesetReady && queuedAttack == QueuedAttackType.Attack1)
        {
            queuedAttack = QueuedAttackType.None;
            SmashAttackInput();
        }
        else if (smashSpecialsReady && queuedAttack == QueuedAttackType.Attack2)
        {
            queuedAttack = QueuedAttackType.None;
            SmashSpecialInput();
        }
        else if (queuedAttack == QueuedAttackType.Attack1)
        {
            ExecuteAttack1();
        }
        else if (queuedAttack == QueuedAttackType.Attack2)
        {
            ExecuteAttack2();
        }
        else if (queuedAttack == QueuedAttackType.Ranged)
        {
            if (IsRangedReady) ExecuteRangedAttack(queuedRangedDirection);
            else ExecuteAttack2();
        }
    }

    private void UpdateDodgeState()
    {
        if (animator == null || !isDodging) return;
        if (smashDodge != DodgeKind.None) return; // Smash dodges end on their own timer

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
            || stateHash == STATE_SPECIAL_ATTACK_AIR
            || stateHash == STATE_RANGED_ATTACK_GROUND
            || stateHash == STATE_RANGED_ATTACK_AIR
            || stateHash == STATE_DASH_ATTACK
            || IsMovesetState(stateHash);
    }

    // Landing lag is a short timer, started only when landing during an air
    // attack or after the up special. Plain jumps land with no lag. (It used to
    // follow the Landing animation and a "needsLanding" flag set by the double
    // jump, which blocked Jump, attacks and dodges for the whole double jump, and
    // for good when the fighter landed while hurt.)
    private void UpdateLandingState()
    {
        bool wasLanding = isLanding;
        isLanding = !isDead && isGrounded && Time.time < landingLagEndTime;
        UpdateLandingLagEnd(wasLanding);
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

    // Respawn invincibility runs until this time, whatever else starts or ends
    // a shorter invincibility meanwhile (a ledge grab or climb used to cut it
    // short while the fighter was still blinking).
    private float respawnInvulnerableUntil = -1f;

    private void StartTimedInvulnerability(float duration)
    {
        CancelTimedInvulnerability();
        isInvulnerable = true;
        duration = Mathf.Max(duration, respawnInvulnerableUntil - Time.time);
        timedInvulnerabilityRoutine = StartCoroutine(EndInvulnerabilityAfter(duration));
    }

    // Ends a timed invincibility now, but keeps whatever is left of the respawn one.
    private void EndTimedInvulnerabilityNow()
    {
        CancelTimedInvulnerability();
        if (Time.time < respawnInvulnerableUntil) StartTimedInvulnerability(0f);
        else isInvulnerable = false;
    }

    private void StartRespawnInvulnerability(float duration)
    {
        respawnInvulnerableUntil = Time.time + duration;
        StartTimedInvulnerability(duration);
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
        StartLandingLag(!isGrounded);
        OnSmashLanded();
        OnSmashPhysicsLanded();
        ledgeGrabsSinceLanding = 0;
        isGrounded = true;
        jumpsRemaining = 2;
        airDodgeUsed = false;
        ledgeInvincibilityUsed = false;
        noGroundSince = -1f;

        // Landing ends the flight, but hitstun still runs out on its own timer,
        // so a fighter hit along the ground can't act instantly.
        if (!isKnockbackControlLocked)
        {
            isKnockbackTrajectoryActive = false;
            launchVelocity = Vector3.zero;
            launchAirSteer = 0f;
        }
        else
        {
            // Still in hitstun: keep sliding along the ground, but no more upward push.
            launchVelocity.y = 0f;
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

    // Sudden death: the next respawn starts at this damage instead of 0%.
    public void SetRespawnDamage(float damage)
    {
        pendingRespawnDamage = Mathf.Max(0f, damage);
    }

    // The other fighter lost their last life: this one won. It stops where it
    // is, can't be hit or fall out any more, and if it was in the middle of
    // dying (or waiting to respawn) it comes back so the victory pose can play.
    public void LockForMatchEnd()
    {
        if (matchEndLocked) return;
        matchEndLocked = true;

        bool wasDead = isDead;

        ResetDefenseState();
        ResetSmashPhysicsState();
        ClearRevivalPlatform();
        StopRespawnBlink();
        CancelRangedRelease();
        CancelDashAttack();
        CancelSmashMoves(true);
        CancelLedge();
        StopAllCoroutines();
        hitFlashRoutine = null;
        timedInvulnerabilityRoutine = null;
        hurtRecoveryRoutine = null;
        dodgeRoutine = null;
        passThroughRoutine = null;
        respawnBlinkRoutine = null;

        if (meshRenderers != null && originalColors != null)
        {
            for (int i = 0; i < meshRenderers.Length && i < originalColors.Length; i++)
            {
                if (meshRenderers[i] != null) meshRenderers[i].material.color = originalColors[i];
            }
        }

        isDead = false;
        isAttacking = false;
        isDodging = false;
        isHurt = false;
        isLanding = false;
        isInvulnerable = true;
        isKnockbackTrajectoryActive = false;
        isKnockbackControlLocked = false;
        queuedAttack = QueuedAttackType.None;
        moveInput = Vector2.zero;
        ClearHitAndLaunchState();
        RestoreAnimatorSpeed();
        DeactivateAllHitboxes();

        // Only what was showing before the KO comes back (Batman's hand
        // batarangs and intro props stay hidden), and only if it was hidden.
        if (wasDead) RestoreRenderersAfterDeath();
        SetRenderingHidden(false);

        // A jump pressed during landing lag must not fire after the match ends.
        landingLagEndTime = -1f;
        bufferedJumpTime = -999f;

        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.useGravity = false;
            rb.constraints = RigidbodyConstraints.FreezeAll;
        }

        if (wasDead && animator != null)
        {
            // Leave the death animation and stand normally until the victory pose.
            animator.Rebind();
            animator.Update(0f);
        }

        OnLockedForMatchEnd();
    }

    // For fighters that hide a prop for a while (Joker's knife): the coroutine
    // that shows it again was just stopped, so show it now.
    protected virtual void OnLockedForMatchEnd()
    {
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
