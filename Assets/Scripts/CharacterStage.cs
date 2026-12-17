using UnityEngine;
using System.Collections.Generic;
using UnityEngine.SceneManagement;

// How fighters move around the stage, like in Super Smash Bros:
//   - Ledges: a fighter that reaches a stage edge from below or from the side
//     hangs on it. Hanging gives back both jumps. From there:
//       toward the stage = climb up, Jump = ledge jump, down or away = let go,
//       Attack = climb up attacking, Dodge = climb up rolling onto the stage.
//     The first grab after touching the ground (or being hit) gives a short
//     invincibility; hanging too long makes the fighter let go.
//   - Floating platforms (OneWayPlatform): jump up through them from below,
//     land on them from above, hold Down on one to drop through it. Holding
//     Down in the air passes through them too.
//   - Landing lag only after an air attack or the up special. Plain jumps land
//     with no lag at all.
//   - In the air, tapping the other direction twice turns the fighter around.
public partial class Character
{
    [Header("Ledges (hang on stage edges like Smash)")]
    [Tooltip("Fighters grab and hang on the edges of the main stage.")]
    [SerializeField] private bool ledgeGrabEnabled = true;
    [Tooltip("How far (m) beside the body an edge can still be grabbed.")]
    [SerializeField] private float ledgeGrabReachX = 0.5f;
    [Tooltip("How far (m) above the top of the head an edge can still be grabbed.")]
    [SerializeField] private float ledgeGrabReachAbove = 0.6f;
    [Tooltip("How far (m) below the top of the head an edge can still be grabbed.")]
    [SerializeField] private float ledgeGrabReachBelow = 1.4f;
    [Tooltip("A fighter moving up faster than this (m/s) doesn't grab, so a jump can pass by the edge. The up special always grabs.")]
    [SerializeField] private float ledgeGrabMaxRiseSpeed = 1f;
    [Tooltip("While hanging, the top of the head is this far (m) below the stage top.")]
    [SerializeField] private float ledgeHangHeadBelowTop = 0.35f;
    [Tooltip("Gap (m) between the body and the side of the stage while hanging.")]
    [SerializeField] private float ledgeHangGap = 0.05f;
    [Tooltip("How fast (m/s) the fighter snaps into the hanging spot.")]
    [SerializeField] private float ledgeSnapSpeed = 25f;
    [Tooltip("Seconds after grabbing before a direction, Jump, Attack or Dodge does anything.")]
    [SerializeField] private float ledgeActionDelay = 0.15f;
    [Tooltip("Longest a fighter can hang (seconds) before letting go by itself.")]
    [SerializeField] private float ledgeMaxHangTime = 5f;
    [Tooltip("Invincibility (seconds) on the first grab after touching the ground or being hit. Grabbing again before that gives none, like Smash.")]
    [SerializeField] private float ledgeInvincibleTime = 0.6f;
    [Tooltip("Seconds after letting go before the same fighter can grab an edge again.")]
    [SerializeField] private float ledgeRegrabDelay = 0.6f;
    [Tooltip("Seconds to climb up onto the stage (invincible while climbing).")]
    [SerializeField] private float ledgeClimbTime = 0.3f;
    [Tooltip("Seconds to roll onto the stage (Dodge while hanging).")]
    [SerializeField] private float ledgeRollTime = 0.4f;
    [Tooltip("How far (m) onto the stage the roll goes.")]
    [SerializeField] private float ledgeRollDistance = 2.5f;
    [Tooltip("Ledge jump strength compared to a normal jump (1 = same).")]
    [SerializeField] private float ledgeJumpMultiplier = 1.05f;

    [Header("Floating platforms (jump through, hold Down to drop)")]
    [Tooltip("Hold Down this long (seconds) while standing on a floating platform to drop through it. Pressing Attack sooner does the down tilt instead.")]
    [SerializeField] private float platformDropHoldTime = 0.12f;
    [Tooltip("Seconds the fighter falls through floating platforms after dropping.")]
    [SerializeField] private float platformDropDuration = 0.3f;
    [Tooltip("Downward speed (m/s) at the start of a drop through a platform.")]
    [SerializeField] private float platformDropSpeed = 3f;
    [Tooltip("Holding Down in the air falls through floating platforms instead of landing on them.")]
    [SerializeField] private bool fallThroughPlatformsHoldingDown = true;
    [Tooltip("How far (m) below a platform's top the feet can be and still land on it.")]
    [SerializeField] private float platformLandTolerance = 0.15f;

    [Header("Landing lag (only after attacks in the air)")]
    [Tooltip("Seconds a fighter can't act after landing during an air attack. Plain jumps have none.")]
    [SerializeField] private float aerialLandingLag = 0.1f;
    [Tooltip("Seconds a fighter can't act after landing from the up special (falling helpless).")]
    [SerializeField] private float helplessLandingLag = 0.25f;
    [Tooltip("A Jump or attack pressed this many seconds before the landing lag ends still happens when it ends.")]
    [SerializeField] private float landingInputBuffer = 0.15f;

    [Header("Turning around")]
    [Tooltip("In the air, tapping the other direction twice within this many seconds turns the fighter around.")]
    [SerializeField] private float doubleTapTurnWindow = 0.3f;

    private struct Ledge
    {
        public Collider owner;
        public Vector2 point; // top corner of the stage edge
        public int side;      // +1 = right edge (outside is +x), -1 = left edge
    }

    private enum LedgeClimbMode { Normal, Attack, Roll }

    private static readonly List<Ledge> stageLedges = new List<Ledge>();
    private static int stageLedgeSceneHandle = -1;
    private static float stageLedgeCacheTime = -999f;

    private bool isHangingOnLedge = false;
    private bool isClimbingLedge = false;
    private Ledge hangLedge;
    private float hangStartTime = -1f;
    private Vector3 hangTarget;
    private bool ledgeTowardArmed = false;
    private bool ledgeInvincibilityUsed = false;
    private float nextLedgeGrabTime = 0f;
    private LedgeClimbMode climbMode = LedgeClimbMode.Normal;
    private float climbStartTime = -1f;
    private float climbDuration = 0.3f;
    private Vector3 climbStart;
    private Vector3 climbMiddle;
    private Vector3 climbEnd;

    private float landingLagEndTime = -1f;
    private float bufferedJumpTime = -999f;

    private float platformDropUntil = -1f;
    private float downHeldSince = -1f;
    private bool standingOnSoftPlatformOnly = false;
    private readonly Dictionary<Collider, bool> softPlatformIgnored = new Dictionary<Collider, bool>();

    private int lastMoveXSign = 0;
    private int lastTapDirection = 0;
    private float lastTapTime = -999f;

    private static PhysicsMaterial fighterBodyMaterial;

    private static readonly int STATE_JUMP1        = Animator.StringToHash("Base Layer.Jump1");
    private static readonly int STATE_JUMP2        = Animator.StringToHash("Base Layer.Jump2");
    private static readonly int STATE_IDLE         = Animator.StringToHash("Base Layer.Idle");
    private static readonly int STATE_MID_AIR      = Animator.StringToHash("Base Layer.MidAir");
    private static readonly int STATE_LEDGE_HANG   = Animator.StringToHash("Base Layer.LedgeHang");
    private static readonly int STATE_LEDGE_CLIMB  = Animator.StringToHash("Base Layer.LedgeClimb");

    // ---- Read by other scripts (the CPU) ----

    public bool IsHangingOnLedge => isHangingOnLedge;
    public bool IsClimbingLedge => isClimbingLedge;
    // +1 when hanging on the right edge of the stage, -1 on the left edge.
    public int HangingLedgeSide => isHangingOnLedge ? hangLedge.side : 0;
    public bool IsStandingOnFloatingPlatform => isGrounded && standingOnSoftPlatformOnly;

    // ---- Setup ----

    // Fighters slide along walls instead of sticking to them: with friction,
    // walking into the side of the stage held the fighter in place and ate its jumps.
    private void SetUpFighterBodyMaterial()
    {
        if (bodyCollider == null) return;

        if (fighterBodyMaterial == null)
        {
            fighterBodyMaterial = new PhysicsMaterial("FighterNoFriction")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
        }

        bodyCollider.sharedMaterial = fighterBodyMaterial;
    }

    // ---- Landing lag ----

    // Called when the fighter touches down (before isGrounded is set).
    private void StartLandingLag(bool wasAirborne)
    {
        if (!wasAirborne) return;

        float lag = 0f;
        if (isHelpless) lag = helplessLandingLag;
        else if (smashMovesetReady && isAttacking && IsAerial(currentMove)) lag = aerialLandingLag;

        landingLagEndTime = lag > 0f ? Time.time + lag : -1f;
        isLanding = lag > 0f;
    }

    // Jump pressed during landing lag: remember it for a moment.
    private bool BufferJumpDuringLandingLag()
    {
        if (!isLanding) return false;
        bufferedJumpTime = Time.time;
        return true;
    }

    private void UpdateLandingLagEnd(bool wasLanding)
    {
        if (!wasLanding || isLanding || isDead) return;

        if (Time.time - bufferedJumpTime <= landingInputBuffer)
        {
            bufferedJumpTime = -999f;
            Jump();
            return;
        }

        ProcessQueuedAttack();
    }

    // ---- Turning around ----

    private void TrackDoubleTapTurn(Vector2 direction)
    {
        int xSign = direction.x > 0.5f ? 1 : (direction.x < -0.5f ? -1 : 0);

        if (xSign != 0 && xSign != lastMoveXSign)
        {
            bool doubleTap = xSign == lastTapDirection && Time.time - lastTapTime <= doubleTapTurnWindow;
            if (doubleTap && xSign != FacingDirection && CanTurnWithDoubleTap())
            {
                FaceDirection(xSign);
                lastTapDirection = 0;
                lastTapTime = -999f;
            }
            else
            {
                lastTapDirection = xSign;
                lastTapTime = Time.time;
            }
        }

        lastMoveXSign = xSign;
    }

    private bool CanTurnWithDoubleTap()
    {
        if (isDead || isKnockbackControlLocked || isHangingOnLedge || isClimbingLedge) return false;
        if (isAttacking || isDodging || groundAttackPending || chargingMove != SmashMove.None) return false;
        return true;
    }

    // ---- Floating platforms ----

    private void TrackDownHeld(Vector2 direction)
    {
        if (direction.y < -0.5f)
        {
            if (downHeldSince < 0f) downHeldSince = Time.time;
        }
        else
        {
            downHeldSince = -1f;
        }
    }

    // Every physics step: each floating platform is solid for this fighter only
    // when its feet are on or above the platform's top and it isn't moving up,
    // dropping through or (in the air) holding Down.
    private void UpdateFloatingPlatforms()
    {
        if (bodyCollider == null || rb == null) return;

        // Hold Down on a floating platform: drop through it.
        if (isGrounded && standingOnSoftPlatformOnly && downHeldSince >= 0f
            && Time.time - downHeldSince >= platformDropHoldTime
            && !isAttacking && !isDodging && !groundAttackPending && chargingMove == SmashMove.None
            && !isKnockbackControlLocked && jumpSquatEndTime < 0f)
        {
            StartPlatformDrop();
        }

        List<OneWayPlatform> platforms = OneWayPlatform.All;
        if (platforms.Count == 0) return;

        float feet = bodyCollider.bounds.min.y;
        bool dropping = Time.time < platformDropUntil;
        bool holdingDownInAir = !isGrounded && fallThroughPlatformsHoldingDown && moveInput.y < -0.5f;
        bool rising = !isGrounded && rb.linearVelocity.y > 0.5f;
        bool passAll = dropping || holdingDownInAir || rising || isHangingOnLedge || isClimbingLedge;

        for (int i = 0; i < platforms.Count; i++)
        {
            OneWayPlatform p = platforms[i];
            if (p == null || p.PlatformCollider == null) continue;

            bool solid = !passAll && feet >= p.Top - platformLandTolerance;
            bool ignore = !solid;

            if (softPlatformIgnored.TryGetValue(p.PlatformCollider, out bool current) && current == ignore) continue;

            Physics.IgnoreCollision(bodyCollider, p.PlatformCollider, ignore);
            softPlatformIgnored[p.PlatformCollider] = ignore;
        }
    }

    private void StartPlatformDrop()
    {
        platformDropUntil = Time.time + platformDropDuration;
        downHeldSince = -1f;
        isGrounded = false;
        noGroundSince = -1f;
        standingOnSoftPlatformOnly = false;
        jumpsRemaining = Mathf.Min(jumpsRemaining, 1);

        Vector3 v = rb.linearVelocity;
        v.y = Mathf.Min(v.y, -platformDropSpeed);
        rb.linearVelocity = v;
    }

    private bool IsIgnoringPlatform(Collider c)
    {
        return softPlatformIgnored.TryGetValue(c, out bool ignored) && ignored;
    }

    // ---- Ledges: finding them ----

    private static void RefreshStageLedges()
    {
        int scene = SceneManager.GetActiveScene().handle;
        bool stale = scene != stageLedgeSceneHandle || Time.time - stageLedgeCacheTime > 2f;
        if (!stale)
        {
            for (int i = 0; i < stageLedges.Count; i++)
            {
                if (stageLedges[i].owner == null) { stale = true; break; }
            }
        }
        if (!stale) return;

        stageLedgeSceneHandle = scene;
        stageLedgeCacheTime = Time.time;
        stageLedges.Clear();

        GameObject[] grounds = GameObject.FindGameObjectsWithTag("Ground");
        List<Collider> solids = new List<Collider>();
        foreach (GameObject g in grounds)
        {
            if (g == null || !g.activeInHierarchy) continue;
            foreach (Collider c in g.GetComponents<Collider>())
            {
                if (c != null && c.enabled && !c.isTrigger) solids.Add(c);
            }
        }

        foreach (Collider c in solids)
        {
            Bounds b = c.bounds;
            TryAddLedge(c, new Vector2(b.min.x, b.max.y), -1, solids);
            TryAddLedge(c, new Vector2(b.max.x, b.max.y), 1, solids);
        }
    }

    // An edge only counts when nothing solid continues past it or sits on top of it.
    private static void TryAddLedge(Collider owner, Vector2 point, int side, List<Collider> solids)
    {
        Vector3 beyond = new Vector3(point.x + side * 0.2f, point.y - 0.1f, owner.bounds.center.z);
        Vector3 above = new Vector3(point.x - side * 0.1f, point.y + 0.2f, owner.bounds.center.z);

        foreach (Collider other in solids)
        {
            if (other == owner) continue;
            Bounds ob = other.bounds;
            if (ob.Contains(beyond) || ob.Contains(above)) return;
        }

        stageLedges.Add(new Ledge { owner = owner, point = point, side = side });
    }

    private bool IsLedgeTaken(Ledge ledge)
    {
        foreach (Character other in activeCharacters)
        {
            if (other == null || other == this) continue;
            if (!other.isHangingOnLedge) continue;
            if (other.hangLedge.owner == ledge.owner && other.hangLedge.side == ledge.side) return true;
        }
        return false;
    }

    // ---- Ledges: grabbing ----

    private bool CanGrabLedgeNow()
    {
        if (!ledgeGrabEnabled || isDead || matchEndLocked || isGrounded || bodyCollider == null) return false;
        if (isHangingOnLedge || isClimbingLedge || isInHitlag || isKnockbackControlLocked || isDodging) return false;
        if (Time.time < nextLedgeGrabTime) return false;
        if (moveInput.y < -0.5f) return false; // holding Down lets the fighter fall past

        bool upSpecial = smashMovesetReady && currentMove == SmashMove.UpSpecial && isAttacking;
        if (isAttacking && !upSpecial) return false;
        if (groundAttackPending || chargingMove != SmashMove.None) return false;

        if (!upSpecial && !isHelpless && rb.linearVelocity.y > ledgeGrabMaxRiseSpeed) return false;
        return true;
    }

    private void TryGrabLedge()
    {
        if (!CanGrabLedgeNow()) return;

        RefreshStageLedges();
        if (stageLedges.Count == 0) return;

        Bounds b = bodyCollider.bounds;
        float halfWidth = b.extents.x;

        for (int i = 0; i < stageLedges.Count; i++)
        {
            Ledge ledge = stageLedges[i];
            if (ledge.owner == null) continue;

            // Beside the edge (or just under it), on the outside.
            float outward = (b.center.x - ledge.point.x) * ledge.side;
            if (outward < -halfWidth * 0.5f) continue;
            if (outward > halfWidth + ledgeGrabReachX) continue;

            // Feet below the top, and the edge near the head.
            if (b.min.y > ledge.point.y - 0.1f) continue;
            float headToLedge = ledge.point.y - b.max.y; // > 0 = edge above the head
            if (headToLedge > ledgeGrabReachAbove || headToLedge < -ledgeGrabReachBelow) continue;

            if (IsLedgeTaken(ledge)) continue;

            GrabLedge(ledge);
            return;
        }
    }

    private void GrabLedge(Ledge ledge)
    {
        // Grabbing ends whatever was going on in the air (the up special, falling helpless).
        CancelSmashMoves(true);
        isAttacking = false;
        queuedAttack = QueuedAttackType.None;
        DeactivateAllHitboxes();
        CancelDashAttack();
        CancelRangedRelease();

        isHangingOnLedge = true;
        isClimbingLedge = false;
        hangLedge = ledge;
        hangStartTime = Time.time;
        isGrounded = false;
        isWalking = false;
        jumpsRemaining = 2;
        airDodgeUsed = false;
        landingLagEndTime = -1f;
        isLanding = false;
        launchVelocity = Vector3.zero;
        isKnockbackTrajectoryActive = false;
        ledgeTowardArmed = moveInput.x * -ledge.side < 0.5f;

        FaceDirection(-ledge.side);

        Bounds b = bodyCollider.bounds;
        float topOffset = b.max.y - rb.position.y;
        float x = ledge.point.x + ledge.side * (b.extents.x + ledgeHangGap);
        float y = ledge.point.y - ledgeHangHeadBelowTop - topOffset;
        hangTarget = new Vector3(x, y, fixedZPosition);

        rb.useGravity = false;
        rb.linearVelocity = Vector3.zero;

        if (!ledgeInvincibilityUsed)
        {
            ledgeInvincibilityUsed = true;
            if (!isInvulnerable) StartTimedInvulnerability(ledgeInvincibleTime);
        }

        PlayLedgeAnimation(true);
    }

    private void PlayLedgeAnimation(bool hanging)
    {
        if (animator == null) return;
        ClearAllTriggers();
        animator.SetBool(PARAM_IS_GROUNDED, false);
        animator.SetBool(PARAM_IS_WALKING, false);

        int state;
        if (hanging)
        {
            state = animator.HasState(0, STATE_LEDGE_HANG) ? STATE_LEDGE_HANG
                : animator.HasState(0, STATE_HELPLESS_FALL) ? STATE_HELPLESS_FALL
                : STATE_MID_AIR;
        }
        else
        {
            state = animator.HasState(0, STATE_LEDGE_CLIMB) ? STATE_LEDGE_CLIMB : STATE_JUMP1;
        }

        if (animator.HasState(0, state)) animator.CrossFadeInFixedTime(state, 0.08f, 0, 0f);
    }

    // ---- Ledges: every physics step ----

    // Returns true while hanging or climbing: the ledge moves the fighter, not physics.
    private bool UpdateLedgePhysics()
    {
        if (isClimbingLedge)
        {
            UpdateLedgeClimb();
            return true;
        }

        if (!isHangingOnLedge)
        {
            TryGrabLedge();
            if (!isHangingOnLedge) return false;
        }

        if (hangLedge.owner == null || !hangLedge.owner.enabled)
        {
            LetGoOfLedge(false);
            return false;
        }

        rb.linearVelocity = Vector3.zero;
        Vector3 pos = Vector3.MoveTowards(rb.position, hangTarget, ledgeSnapSpeed * Time.fixedDeltaTime);
        rb.MovePosition(pos);
        if (animator != null) animator.SetBool(PARAM_IS_GROUNDED, false);

        float hung = Time.time - hangStartTime;
        if (hung >= ledgeMaxHangTime)
        {
            LetGoOfLedge(true);
            return false;
        }

        float toward = moveInput.x * -hangLedge.side; // > 0 = toward the stage
        if (toward < 0.3f) ledgeTowardArmed = true;

        if (hung < ledgeActionDelay || isInHitlag) return true;

        if (moveInput.y < -0.5f || toward < -0.5f)
        {
            LetGoOfLedge(true);
            return false;
        }

        if (toward > 0.5f && ledgeTowardArmed)
        {
            StartLedgeClimb(LedgeClimbMode.Normal);
        }

        return true;
    }

    // Lets go of the edge (down, away, or hanging too long).
    private void LetGoOfLedge(bool keepDoubleJump)
    {
        if (!isHangingOnLedge) return;
        isHangingOnLedge = false;
        nextLedgeGrabTime = Time.time + ledgeRegrabDelay;
        if (keepDoubleJump) jumpsRemaining = 1;
        if (rb != null && !isDead)
        {
            rb.useGravity = true;
            Vector3 v = rb.linearVelocity;
            v.x = hangLedge.side * 1f; // a small push away from the wall
            v.y = Mathf.Min(v.y, 0f);
            rb.linearVelocity = v;
        }
        if (animator != null && !isDead && animator.HasState(0, STATE_MID_AIR))
            animator.CrossFadeInFixedTime(STATE_MID_AIR, 0.1f, 0, 0f);
    }

    // Hit, death, respawn or match end: stop hanging or climbing at once.
    private void CancelLedge()
    {
        bool was = isHangingOnLedge || isClimbingLedge;
        isHangingOnLedge = false;
        isClimbingLedge = false;
        if (!was) return;
        nextLedgeGrabTime = Time.time + ledgeRegrabDelay;
        if (rb != null) rb.useGravity = true;
    }

    // ---- Ledges: actions while hanging ----

    // Jump while hanging: the ledge jump. Returns true when the press was used by the ledge.
    private bool HandleLedgeJumpInput()
    {
        if (isClimbingLedge) return true;
        if (!isHangingOnLedge) return false;
        if (isDead || isKnockbackControlLocked) return true;
        if (Time.time - hangStartTime < ledgeActionDelay) return true;

        isHangingOnLedge = false;
        nextLedgeGrabTime = Time.time + 0.3f;
        rb.useGravity = true;
        isGrounded = false;
        jumpsRemaining = 1; // the double jump is still there after a ledge jump

        ReproduceJumpClip();
        ClearAllTriggers();
        if (animator != null && animator.HasState(0, STATE_JUMP1))
            animator.CrossFadeInFixedTime(STATE_JUMP1, 0.05f, 0, 0f);

        float mass = rb.mass > 0f ? rb.mass : 1f;
        float up = jumpForce / mass * ledgeJumpMultiplier;
        rb.linearVelocity = new Vector3(-hangLedge.side * 1.5f, up, 0f);
        return true;
    }

    // Attack, Special or Dodge while hanging. Returns true when the press was used by the ledge.
    private bool HandleLedgeActionInput(bool roll)
    {
        if (isClimbingLedge) return true;
        if (!isHangingOnLedge) return false;
        if (isDead || isKnockbackControlLocked) return true;
        if (Time.time - hangStartTime < ledgeActionDelay) return true;

        StartLedgeClimb(roll ? LedgeClimbMode.Roll : LedgeClimbMode.Attack);
        return true;
    }

    private void StartLedgeClimb(LedgeClimbMode mode)
    {
        Bounds b = bodyCollider.bounds;
        float feetOffset = rb.position.y - b.min.y;
        float halfWidth = b.extents.x;
        float topY = hangLedge.point.y + feetOffset + 0.02f;
        float inward = mode == LedgeClimbMode.Roll ? ledgeRollDistance : halfWidth + 0.35f;

        isHangingOnLedge = false;
        isClimbingLedge = true;
        climbMode = mode;
        climbStartTime = Time.time;
        climbDuration = Mathf.Max(0.05f, mode == LedgeClimbMode.Roll ? ledgeRollTime : ledgeClimbTime);
        climbStart = rb.position;
        climbMiddle = new Vector3(rb.position.x, topY, fixedZPosition);
        climbEnd = new Vector3(hangLedge.point.x - hangLedge.side * inward, topY, fixedZPosition);

        // Climbing up is safe, like Smash's getup.
        StartTimedInvulnerability(climbDuration);
        PlayLedgeAnimation(false);
    }

    private void UpdateLedgeClimb()
    {
        rb.linearVelocity = Vector3.zero;
        float t = (Time.time - climbStartTime) / climbDuration;

        // First up beside the edge, then over it onto the stage.
        const float upPart = 0.45f;
        Vector3 pos;
        if (t < upPart)
        {
            pos = Vector3.Lerp(climbStart, climbMiddle, Mathf.SmoothStep(0f, 1f, t / upPart));
        }
        else
        {
            if (climbMode == LedgeClimbMode.Roll && animator != null
                && animator.GetCurrentAnimatorStateInfo(0).fullPathHash != STATE_GROUND_DODGE
                && animator.HasState(0, STATE_GROUND_DODGE))
            {
                animator.CrossFadeInFixedTime(STATE_GROUND_DODGE, 0.05f, 0, 0f);
            }
            pos = Vector3.Lerp(climbMiddle, climbEnd, Mathf.SmoothStep(0f, 1f, (t - upPart) / (1f - upPart)));
        }
        rb.MovePosition(pos);

        if (t < 1f) return;

        isClimbingLedge = false;
        rb.useGravity = true;
        rb.position = climbEnd;
        Land();
        if (animator != null)
        {
            animator.SetBool(PARAM_IS_GROUNDED, true);
            if (animator.HasState(0, STATE_IDLE)) animator.CrossFadeInFixedTime(STATE_IDLE, 0.08f, 0, 0f);
        }

        if (climbMode == LedgeClimbMode.Attack)
        {
            if (smashMovesetReady) PlayMove(SmashMove.ForwardTilt);
            else ExecuteAttack1();
        }
    }
}
