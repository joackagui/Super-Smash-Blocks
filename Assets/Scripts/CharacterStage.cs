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
//     The fighter turns to the camera and hangs by both hands from a LEGO bar
//     that sticks out sideways from each edge.
//   - Floating platforms (OneWayPlatform): jump up through them from below,
//     land on them from above, tap Down twice on one to drop through it with
//     a flip. Holding Down in the air passes through them too.
//   - Jumps rise with extra gravity, so they go high but stay quick.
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
    [Tooltip("With the hand grip off: while hanging, the top of the head is this far (m) below the stage top.")]
    [SerializeField] private float ledgeHangHeadBelowTop = 0.35f;
    [Tooltip("Gap (m) between the body and the side of the stage while hanging.")]
    [SerializeField] private float ledgeHangGap = 0.05f;
    [Tooltip("How fast (m/s) the fighter snaps into the hanging spot.")]
    [SerializeField] private float ledgeSnapSpeed = 25f;
    [Tooltip("Seconds after grabbing before a direction, Jump, Attack or Dodge does anything.")]
    [SerializeField] private float ledgeActionDelay = 0.15f;
    [Tooltip("Longest a fighter can hang (seconds) before letting go by itself.")]
    [SerializeField] private float ledgeMaxHangTime = 6.5f;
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
    [Tooltip("Line the hands up with the bar while hanging (reads where the hands are in the hang animation).")]
    [SerializeField] private bool ledgeGripWithHands = true;
    [Tooltip("Seconds after grabbing before the hands are lined up with the bar (lets the hang pose blend in).")]
    [SerializeField] private float ledgeGripSettleTime = 0.1f;

    [Header("Ledge bars (the LEGO bar the hands hold)")]
    [Tooltip("Put a black LEGO bar on each stage edge for the hands to hold.")]
    [SerializeField] private bool ledgeBarsEnabled = true;
    [Tooltip("How far (m) the bar goes into the side of the stage, where it's plugged in.")]
    [SerializeField] private float ledgeBarInset = 0.12f;
    [Tooltip("How far (m) the bar sits below the stage top.")]
    [SerializeField] private float ledgeBarDrop = 0.15f;
    [Tooltip("Bar thickness (m).")]
    [SerializeField] private float ledgeBarDiameter = 0.26f;
    [Tooltip("How far (m) the bar sticks out from the side of the stage.")]
    [SerializeField] private float ledgeBarLength = 1.9f;
    [Tooltip("While hanging, the fighter turns to face the camera so both hands show on the bar.")]
    [SerializeField] private bool ledgeHangFacesCamera = true;
    [Tooltip("Turn (degrees around the vertical) that faces the camera.")]
    [SerializeField] private float ledgeHangYRotation = 180f;
    [SerializeField] private Color ledgeBarColor = new Color(0.07f, 0.07f, 0.08f, 1f);

    [Header("Jumps")]
    [Tooltip("Extra gravity while rising from a jump (1 = normal), so high jumps stay quick like Smash. Doesn't touch knockback or the up special.")]
    [SerializeField] private float jumpRiseGravityMultiplier = 2f;

    [Header("Floating platforms (jump through, tap Down twice to drop)")]
    [Tooltip("Drop through a floating platform by tapping Down twice. Off = hold Down instead.")]
    [SerializeField] private bool platformDropOnDoubleTap = true;
    [Tooltip("The two Down taps must come within this many seconds.")]
    [SerializeField] private float platformDropDoubleTapWindow = 0.3f;
    [Tooltip("With the double tap off: hold Down this long (seconds) to drop through.")]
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
    private static Scene stageLedgeScene;
    private struct LedgeBar { public Collider owner; public int side; public GameObject bar; }
    private static readonly List<LedgeBar> ledgeBars = new List<LedgeBar>();
    private static Material ledgeBarMaterial;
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
    private bool downWasHeld = false;
    private float lastDownTapTime = -999f;
    private float platformDropRequestTime = -999f;
    private bool jumpRiseActive = false;
    // Smash ledge rules: grabs since the last landing (or hit), and when the ledge's own
    // invincibility ends (letting go ends it at once).
    private int ledgeGrabsSinceLanding = 0;
    private float ledgeIntangibleUntil = -1f;

    // Where the hands are while hanging, measured from the hang animation:
    // height above the fighter's origin and distance in front of it.
    private Transform[] gripHands;
    private bool gripHandsSearched = false;
    private bool gripMeasured = false;
    private float gripHeight;
    private float gripDepth = -0.55f;  // hands in front of the body, toward the camera (z)
    private float hangHalfWidth = 0.4f; // half the body's width while facing the camera
    // Where the bars sit in depth: just in front of the hanging fighter's face.
    private static float ledgeBarDepth = -0.55f;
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
    private static readonly int STATE_LEDGE_GRAB   = Animator.StringToHash("Base Layer.LedgeGrab");
    private static readonly int STATE_PLATFORM_DROP = Animator.StringToHash("Base Layer.PlatformDrop");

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
        float airDodgeLag = TakeAirDodgeLandingLag();
        if (airDodgeLag >= 0f) lag = airDodgeLag;
        else if (isHelpless) lag = helplessLandingLag;
        else if (smashMovesetReady && isAttacking && IsAerial(currentMove)) lag = GetAerialLandingLag(currentMove, Time.time - currentMoveStartTime);
        else if (smashPhysics && !isKnockbackControlLocked && !isAttacking) lag = emptyLandingLag;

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

    // ---- Jumps ----

    // Extra gravity on the way up from a jump, so a high jump is still quick.
    // Only for jumps: knockback and the up special keep normal gravity.
    private void ApplyJumpRiseGravity(ref Vector3 vel)
    {
        if (smashPhysics) { jumpRiseActive = false; return; }
        if (!jumpRiseActive) return;
        bool upSpecial = smashMovesetReady && currentMove == SmashMove.UpSpecial && isAttacking;
        if (vel.y <= 0f || isGrounded || isHelpless || upSpecial)
        {
            jumpRiseActive = false;
            return;
        }
        if (jumpRiseGravityMultiplier > 1f)
            vel.y += Physics.gravity.y * (jumpRiseGravityMultiplier - 1f) * Time.fixedDeltaTime;
    }

    // ---- Floating platforms ----

    private void TrackDownHeld(Vector2 direction)
    {
        bool down = direction.y < -0.5f;
        if (down)
        {
            if (downHeldSince < 0f) downHeldSince = Time.time;
        }
        else
        {
            downHeldSince = -1f;
        }

        // A fresh press of Down: the second one in a short time asks to drop.
        if (down && !downWasHeld)
        {
            if (Time.time - lastDownTapTime <= platformDropDoubleTapWindow)
            {
                platformDropRequestTime = Time.time;
                lastDownTapTime = -999f;
            }
            else
            {
                lastDownTapTime = Time.time;
            }
        }
        downWasHeld = down;
    }

    // The CPU drops through a floating platform with this (players tap Down twice).
    public void DropThroughPlatform()
    {
        platformDropRequestTime = Time.time;
    }

    private bool WantsPlatformDrop()
    {
        if (platformDropOnDoubleTap)
            return Time.time - platformDropRequestTime <= 0.2f;
        return downHeldSince >= 0f && Time.time - downHeldSince >= platformDropHoldTime;
    }

    // Every physics step: each floating platform is solid for this fighter only
    // when its feet are on or above the platform's top and it isn't moving up,
    // dropping through or (in the air) holding Down.
    private void UpdateFloatingPlatforms()
    {
        if (bodyCollider == null || rb == null) return;

        // Tap Down twice on a floating platform: drop through it.
        if (isGrounded && standingOnSoftPlatformOnly && WantsPlatformDrop()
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

        if (!passAll) CatchFallOnPlatforms(platforms, feet);
    }

    // A fast fall can carry the feet past a thin platform in one physics step and
    // through it. When a platform is solid for this fighter and the feet would pass its
    // top during this step, set them on top instead. Only Down (or a drop) goes through.
    private void CatchFallOnPlatforms(List<OneWayPlatform> platforms, float feet)
    {
        if (isGrounded) return;
        float vy = rb.linearVelocity.y;
        if (vy > 0f) return;

        float dt = Time.fixedDeltaTime;
        float fall = -vy * dt + 60f * dt * dt; // this step's fall, with gravity and a margin
        Bounds b = bodyCollider.bounds;

        for (int i = 0; i < platforms.Count; i++)
        {
            OneWayPlatform p = platforms[i];
            if (p == null || p.PlatformCollider == null) continue;
            if (IsIgnoringPlatform(p.PlatformCollider)) continue;

            float top = p.Top;
            if (feet < top - platformLandTolerance) continue; // already below it
            if (feet - fall > top) continue;                   // won't reach it this step

            Bounds pb = p.PlatformCollider.bounds;
            if (b.max.x <= pb.min.x || b.min.x >= pb.max.x) continue;

            Vector3 pos = rb.position;
            pos.y += top - feet + 0.002f;
            rb.position = pos;
            Vector3 v = rb.linearVelocity;
            v.y = 0f;
            rb.linearVelocity = v;
            return;
        }
    }

    private void StartPlatformDrop()
    {
        platformDropUntil = Time.time + platformDropDuration;
        platformDropRequestTime = -999f;
        downHeldSince = -1f;
        jumpRiseActive = false;
        isGrounded = false;
        noGroundSince = -1f;
        standingOnSoftPlatformOnly = false;
        jumpsRemaining = Mathf.Min(jumpsRemaining, 1);

        Vector3 v = rb.linearVelocity;
        v.y = Mathf.Min(v.y, -platformDropSpeed);
        rb.linearVelocity = v;

        // A quick flip on the way down.
        if (animator != null && animator.HasState(0, STATE_PLATFORM_DROP))
        {
            ClearAllTriggers();
            animator.SetBool(PARAM_IS_GROUNDED, false);
            animator.SetBool(PARAM_IS_WALKING, false);
            animator.CrossFadeInFixedTime(STATE_PLATFORM_DROP, 0.04f, 0, 0f);
        }
    }

    private bool IsIgnoringPlatform(Collider c)
    {
        return softPlatformIgnored.TryGetValue(c, out bool ignored) && ignored;
    }

    // ---- Ledges: finding them ----

    private static void RefreshStageLedges()
    {
        Scene scene = SceneManager.GetActiveScene();
        bool stale = scene != stageLedgeScene || Time.time - stageLedgeCacheTime > 2f;
        if (!stale)
        {
            for (int i = 0; i < stageLedges.Count; i++)
            {
                if (stageLedges[i].owner == null) { stale = true; break; }
            }
        }
        if (!stale) return;

        stageLedgeScene = scene;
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
        if (isHangingOnLedge || isClimbingLedge || isInHitlag || isKnockbackControlLocked) return false;
        if (isDodging && !CanGrabLedgeDuringAirDodge()) return false;
        if (grabbedBy != null || onRevivalPlatform) return false;
        if (Time.time < nextLedgeGrabTime) return false;
        // Smash: six grabs without landing or being hit, then the ledge stops catching.
        if (smashPhysics && ledgeGrabsSinceLanding >= 6) return false;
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

            // Smash: a ledge behind the fighter is grabbed with 40% less reach.
            float reach = smashPhysics && FacingDirection == ledge.side ? 0.6f : 1f;

            // Beside the edge (or just under it), on the outside.
            float outward = (b.center.x - ledge.point.x) * ledge.side;
            if (outward < -halfWidth * 0.5f) continue;
            if (outward > halfWidth + ledgeGrabReachX * reach) continue;

            // Feet below the top, and the edge near the head.
            if (b.min.y > ledge.point.y - 0.1f) continue;
            float headToLedge = ledge.point.y - b.max.y; // > 0 = edge above the head
            if (headToLedge > ledgeGrabReachAbove * reach || headToLedge < -ledgeGrabReachBelow * reach) continue;

            if (IsLedgeTaken(ledge))
            {
                if (!smashPhysics) continue;
                // Smash's ledge trump: grabbing a held ledge knocks the one hanging there off.
                TrumpLedgeHolder(ledge);
            }

            GrabLedge(ledge);
            return;
        }
    }

    private void GrabLedge(Ledge ledge)
    {
        // Grabbing ends whatever was going on in the air (the up special, falling helpless, an air dodge).
        CancelSmashMoves(true);
        if (smashDodge != DodgeKind.None) EndSmashDodge();
        fastFalling = false;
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

        // Facing the stage the body's width runs along z; turned to the camera it runs along x.
        Bounds grabBounds = bodyCollider.bounds;
        hangHalfWidth = ledgeHangFacesCamera ? Mathf.Max(grabBounds.extents.x, grabBounds.extents.z) : grabBounds.extents.x;
        if (ledgeHangFacesCamera) SetHangRotation(Quaternion.Euler(0f, ledgeHangYRotation, 0f));

        hangTarget = ComputeHangTarget(ledge);

        rb.useGravity = false;
        rb.linearVelocity = Vector3.zero;

        ledgeGrabsSinceLanding++;

        if (!ledgeInvincibilityUsed)
        {
            ledgeInvincibilityUsed = true;
            float time = smashPhysics ? GetSmashLedgeIntangibility() : ledgeInvincibleTime;
            if (!isInvulnerable)
            {
                StartTimedInvulnerability(time);
                ledgeIntangibleUntil = Time.time + time;
            }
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
            state = animator.HasState(0, STATE_LEDGE_GRAB) ? STATE_LEDGE_GRAB
                : animator.HasState(0, STATE_LEDGE_HANG) ? STATE_LEDGE_HANG
                : animator.HasState(0, STATE_HELPLESS_FALL) ? STATE_HELPLESS_FALL
                : STATE_MID_AIR;
        }
        else
        {
            state = animator.HasState(0, STATE_LEDGE_CLIMB) ? STATE_LEDGE_CLIMB : STATE_JUMP1;
        }

        if (animator.HasState(0, state)) animator.CrossFadeInFixedTime(state, 0.08f, 0, 0f);
    }

    // Where the fighter's origin goes while hanging: beside the wall, under the bar,
    // with its hands on the bar once the hang animation has been seen (before that, a guess).
    private Vector3 ComputeHangTarget(Ledge ledge)
    {
        Bounds b = bodyCollider.bounds;
        float x = ledge.point.x + ledge.side * (hangHalfWidth + ledgeHangGap);
        float barY = LedgeBarY(ledge);

        if (ledgeGripWithHands && gripMeasured)
            return new Vector3(x, barY - gripHeight, fixedZPosition);

        float topOffset = b.max.y - rb.position.y;
        float y = ledge.point.y - ledgeHangHeadBelowTop - topOffset;
        if (ledgeGripWithHands)
        {
            // Hands up in front of the face reach about 82% of the body's height.
            float feetOffset = rb.position.y - b.min.y;
            y = barY - (b.size.y * 0.82f - feetOffset);
        }
        return new Vector3(x, y, fixedZPosition);
    }

    private float LedgeBarY(Ledge ledge)
    {
        return ledge.point.y - ledgeBarDrop;
    }

    // Turns the fighter (to face the camera while hanging) without touching which way it
    // faces in the game, so it turns back when it leaves the ledge.
    private void SetHangRotation(Quaternion rotation)
    {
        desiredRotation = rotation;
        if (rb != null) rb.rotation = rotation;
        transform.rotation = rotation;
    }

    private void RestoreFacingRotation()
    {
        if (!ledgeHangFacesCamera) return;
        float yRot = facingDirection > 0 ? faceRightYRotation : faceLeftYRotation;
        SetHangRotation(Quaternion.Euler(0f, yRot, 0f));
    }

    // After the animation has posed the fighter: measure where the hands are and
    // move the hanging spot so they sit on the bar.
    private void LateUpdate()
    {
        if (ledgeBarsEnabled) EnsureLedgeBars();
        UpdateLedgeGrip();
        UpdateHitlagShake();
    }

    private void UpdateLedgeGrip()
    {
        if (!isHangingOnLedge || !ledgeGripWithHands || animator == null || isDead) return;
        if (Time.time - hangStartTime < ledgeGripSettleTime) return;
        if (!animator.HasState(0, STATE_LEDGE_HANG)) return;
        if (animator.IsInTransition(0)) return;
        int state = animator.GetCurrentAnimatorStateInfo(0).fullPathHash;
        if (state != STATE_LEDGE_HANG && state != STATE_LEDGE_GRAB) return;
        if (!TryGetGripPoint(out Vector3 grip)) return;

        Vector3 origin = transform.position;
        float height = grip.y - origin.y;
        float forward = (grip.x - origin.x) * -hangLedge.side; // sideways, toward the stage

        // Ignore a reading that can't be hands over the head.
        Bounds b = bodyCollider.bounds;
        float feetOffset = origin.y - b.min.y;
        float aboveFeet = height + feetOffset;
        if (aboveFeet < b.size.y * 0.5f || aboveFeet > b.size.y * 1.6f) return;
        if (Mathf.Abs(forward) > b.size.y) return;

        gripHeight = height;
        gripDepth = grip.z - origin.z;
        gripMeasured = true;
        hangTarget = ComputeHangTarget(hangLedge);

        // The bar sits where the hands are in depth (in front of the face).
        if (Mathf.Abs(gripDepth - ledgeBarDepth) > 0.01f)
        {
            ledgeBarDepth = gripDepth;
            for (int i = 0; i < ledgeBars.Count; i++)
            {
                if (ledgeBars[i].bar == null) continue;
                Vector3 p = ledgeBars[i].bar.transform.position;
                p.z = fixedZPosition + ledgeBarDepth;
                ledgeBars[i].bar.transform.position = p;
            }
        }
    }

    private bool TryGetGripPoint(out Vector3 grip)
    {
        grip = Vector3.zero;
        if (!gripHandsSearched)
        {
            gripHandsSearched = true;
            List<Transform> found = new List<Transform>();
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "LeftHand" || t.name == "RightHand") found.Add(t);
            }
            gripHands = found.ToArray();
        }
        if (gripHands == null || gripHands.Length == 0) return false;

        int count = 0;
        Vector3 sum = Vector3.zero;
        foreach (Transform hand in gripHands)
        {
            if (hand == null) continue;
            sum += HandCenter(hand);
            count++;
        }
        if (count == 0) return false;
        grip = sum / count;
        return true;
    }

    // The middle of the fist: its mesh, else its hit sphere, else the joint.
    private static Vector3 HandCenter(Transform hand)
    {
        Renderer r = hand.GetComponent<Renderer>();
        if (r != null) return r.bounds.center;
        SphereCollider sphere = hand.GetComponent<SphereCollider>();
        if (sphere != null) return hand.TransformPoint(sphere.center);
        return hand.position;
    }

    // ---- Ledge bars ----

    // One black LEGO bar on each stage edge, for the hands to hold. Only a
    // picture: it has no collider.
    private void EnsureLedgeBars()
    {
        RefreshStageLedges();

        // Drop bars whose edge is gone (or whose bar was destroyed with its scene).
        for (int i = ledgeBars.Count - 1; i >= 0; i--)
        {
            LedgeBar lb = ledgeBars[i];
            bool keep = lb.bar != null && lb.owner != null && HasLedge(lb.owner, lb.side);
            if (keep) continue;
            if (lb.bar != null) Destroy(lb.bar);
            ledgeBars.RemoveAt(i);
        }

        for (int i = 0; i < stageLedges.Count; i++)
        {
            Ledge ledge = stageLedges[i];
            if (ledge.owner == null || HasLedgeBar(ledge.owner, ledge.side)) continue;
            ledgeBars.Add(new LedgeBar { owner = ledge.owner, side = ledge.side, bar = CreateLedgeBar(ledge) });
        }
    }

    private static bool HasLedge(Collider owner, int side)
    {
        for (int i = 0; i < stageLedges.Count; i++)
            if (stageLedges[i].owner == owner && stageLedges[i].side == side) return true;
        return false;
    }

    private static bool HasLedgeBar(Collider owner, int side)
    {
        for (int i = 0; i < ledgeBars.Count; i++)
            if (ledgeBars[i].owner == owner && ledgeBars[i].side == side) return true;
        return false;
    }

    private GameObject CreateLedgeBar(Ledge ledge)
    {
        GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        bar.name = ledge.side > 0 ? "LedgeBar Right" : "LedgeBar Left";
        bar.layer = 0;
        Collider c = bar.GetComponent<Collider>();
        if (c != null) { c.enabled = false; Destroy(c); }

        // A straight LEGO bar plugged into the side of the stage, sticking out sideways.
        float inner = ledge.point.x - ledge.side * ledgeBarInset;
        float outer = ledge.point.x + ledge.side * ledgeBarLength;
        float length = Mathf.Abs(outer - inner);
        bar.transform.position = new Vector3((inner + outer) * 0.5f, LedgeBarY(ledge), fixedZPosition + ledgeBarDepth);
        bar.transform.rotation = Quaternion.Euler(0f, 0f, 90f); // lying left to right on screen
        bar.transform.localScale = new Vector3(ledgeBarDiameter, length * 0.5f, ledgeBarDiameter);

        Renderer r = bar.GetComponent<Renderer>();
        Material m = GetLedgeBarMaterial(ledge.owner);
        if (r != null && m != null) r.sharedMaterial = m;
        return bar;
    }

    private Material GetLedgeBarMaterial(Collider owner)
    {
        if (ledgeBarMaterial != null) return ledgeBarMaterial;

        Material m = null;
        Renderer stageRenderer = owner != null ? owner.GetComponent<Renderer>() : null;
        if (stageRenderer != null && stageRenderer.sharedMaterial != null)
        {
            m = new Material(stageRenderer.sharedMaterial);
        }
        else
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader != null) m = new Material(shader);
        }
        if (m == null) return null;

        m.name = "LedgeBar";
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null);
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", null);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", ledgeBarColor);
        if (m.HasProperty("_Color")) m.SetColor("_Color", ledgeBarColor);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.6f);
        ledgeBarMaterial = m;
        return m;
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
        RestoreFacingRotation();
        nextLedgeGrabTime = Time.time + ledgeRegrabDelay;
        if (keepDoubleJump) jumpsRemaining = 1;
        EndLedgeIntangibility();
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
        if (isHangingOnLedge) RestoreFacingRotation();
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
        RestoreFacingRotation();
        nextLedgeGrabTime = Time.time + 0.3f;
        rb.useGravity = true;
        isGrounded = false;
        jumpsRemaining = 1; // the double jump is still there after a ledge jump

        ReproduceJumpClip();
        ClearAllTriggers();
        if (animator != null && animator.HasState(0, STATE_JUMP1))
            animator.CrossFadeInFixedTime(STATE_JUMP1, 0.05f, 0, 0f);

        float mass = rb.mass > 0f ? rb.mass : 1f;
        float up = smashPhysics ? JumpVelocity(fullHopHeight) * ledgeJumpMultiplier : jumpForce / mass * ledgeJumpMultiplier;
        fastFalling = false;
        EndLedgeIntangibility();
        rb.linearVelocity = new Vector3(-hangLedge.side * 1.5f, up, 0f);
        jumpRiseActive = true;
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
        RestoreFacingRotation();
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

        // Climbing up is safe, like Smash's getup, but less so after regrabbing
        // without landing: 0.8x on the 2nd grab, 0.5x on the 3rd, none after.
        float getupSafe = 1f;
        if (smashPhysics)
        {
            if (ledgeGrabsSinceLanding == 2) getupSafe = 0.8f;
            else if (ledgeGrabsSinceLanding == 3) getupSafe = 0.5f;
            else if (ledgeGrabsSinceLanding > 3) getupSafe = 0f;
        }
        ledgeIntangibleUntil = -1f;
        if (getupSafe > 0f) StartTimedInvulnerability(climbDuration * getupSafe);
        else { CancelTimedInvulnerability(); isInvulnerable = false; }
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

    // ---- Smash ledge rules ----

    // Smash Ultimate: 60 x (airtime / 300) + 44 - (percent / 120 x 44) frames, plus the
    // 19-frame grab, between 23 and 123 frames. Long recoveries earn more, high damage less.
    private float GetSmashLedgeIntangibility()
    {
        float airFrames = Mathf.Min(300f, Mathf.Max(0f, Time.time - lastGroundedTime) * 60f);
        float percent = Mathf.Min(120f, damageReceived);
        float frames = 60f * (airFrames / 300f) + 44f - percent / 120f * 44f + 19f;
        return Mathf.Clamp(frames, 23f, 123f) / 60f;
    }

    private void EndLedgeIntangibility()
    {
        if (ledgeIntangibleUntil > 0f && Time.time < ledgeIntangibleUntil)
        {
            CancelTimedInvulnerability();
            isInvulnerable = false;
        }
        ledgeIntangibleUntil = -1f;
    }

    private void TrumpLedgeHolder(Ledge ledge)
    {
        foreach (Character other in activeCharacters)
        {
            if (other == null || other == this || !other.isHangingOnLedge) continue;
            if (other.hangLedge.owner != ledge.owner || other.hangLedge.side != ledge.side) continue;
            other.GetLedgeTrumped();
        }
    }

    // Knocked off the ledge by someone grabbing it: pushed out and falling, with the double jump.
    private void GetLedgeTrumped()
    {
        if (!isHangingOnLedge) return;
        isHangingOnLedge = false;
        RestoreFacingRotation();
        nextLedgeGrabTime = Time.time + 0.6f;
        jumpsRemaining = 1;
        EndLedgeIntangibility();
        if (rb != null && !isDead)
        {
            rb.useGravity = true;
            rb.linearVelocity = new Vector3(hangLedge.side * 5f, 4f, 0f);
        }
        if (animator != null && !isDead && animator.HasState(0, STATE_MID_AIR))
            animator.CrossFadeInFixedTime(STATE_MID_AIR, 0.08f, 0, 0f);
    }
}
