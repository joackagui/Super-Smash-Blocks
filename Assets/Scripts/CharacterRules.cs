using UnityEngine;
using System.Collections.Generic;

// Ids for moves that aren't an animator state, used by the stale-move queue.
public static class StaleMoveIds
{
    public const int Pummel = 900001;
    public const int Throw = 900010;      // + 0..3 for forward, back, up, down
    public const int Projectile = 900100;
    public const int DownSmashBack = 900200;
}

// Smash Ultimate's match rules and timing: the stale-move queue, Mario's frame data
// and landing lag for Batman's moves, the revival platform, and the check that a
// launch will KO (for the finish zoom).
public partial class Character
{
    [Header("Stale moves (Smash Ultimate)")]
    [Tooltip("Using the same move again and again weakens it. The last 9 moves that connected (hits on shields too) are remembered.")]
    [SerializeField] private bool staleMoves = true;
    [Tooltip("A move that isn't in the queue does this much (Smash: 1.05).")]
    [SerializeField] private float freshMoveBonus = 1.05f;

    [Header("Mario's frame data (Batman's moveset)")]
    [Tooltip("Times Batman's moves to Mario's frames: when the hit comes out, how long it lasts and when the move ends.")]
    [SerializeField] private bool marioFrameData = true;

    [Header("Revival platform")]
    [Tooltip("After a KO the fighter comes back on a floating platform, invincible, like Smash.")]
    [SerializeField] private bool revivalPlatform = true;
    [Tooltip("Longest the fighter can stay on the revival platform (s).")]
    [SerializeField] private float revivalMaxStay = 5f;
    [Tooltip("Invincibility after leaving the revival platform (s). Smash: 2.")]
    [SerializeField] private float revivalInvincibleAfter = 2f;

    // Smash Ultimate's stale-move reductions, newest slot first.
    private static readonly float[] StaleReductions = { 0.09f, 0.08545f, 0.07635f, 0.0679f, 0.05945f, 0.05035f, 0.04255f, 0.03345f, 0.025f };
    private readonly List<int> staleQueue = new List<int>(9);
    private int lastStaleMoveId = 0;
    private float lastStaleInstance = -1f;
    private float lastStaleMultiplier = 1f;

    private GameObject revivalPlatformObject;
    private bool onRevivalPlatform = false;
    private float revivalPlatformEnd = -1f;
    private Vector3 revivalPosition;
    // False until the player lets go of the direction they held when they respawned.
    private bool revivalInputReleased;

    // ---- Stale moves ----

    // The id of the move this fighter is doing now, for the stale-move queue.
    public int CurrentMoveId
    {
        get
        {
            if (smashMovesetReady && currentMove != SmashMove.None) return 1000 + (int)currentMove;
            if (animator == null) return 0;
            return animator.GetCurrentAnimatorStateInfo(0).fullPathHash;
        }
    }

    // Changes every time a move starts, so one move's several hits count once.
    public float CurrentMoveInstance => lastAttackTime;

    // Multiplier for a hit of this move (0.47 to 1.05), and puts the move in the queue
    // (once per use of the move).
    private float TakeStaleMultiplier(int moveId, float instance)
    {
        if (!staleMoves || !smashPhysics || moveId == 0) return 1f;

        if (moveId == lastStaleMoveId && Mathf.Approximately(instance, lastStaleInstance)) return lastStaleMultiplier;

        float reduction = 0f;
        for (int i = 0; i < staleQueue.Count; i++)
        {
            if (staleQueue[i] == moveId) reduction += StaleReductions[i];
        }
        float multiplier = reduction > 0f ? 1f - reduction : freshMoveBonus;

        staleQueue.Insert(0, moveId);
        if (staleQueue.Count > StaleReductions.Length) staleQueue.RemoveAt(staleQueue.Count - 1);
        lastStaleMoveId = moveId;
        lastStaleInstance = instance;
        lastStaleMultiplier = multiplier;
        return multiplier;
    }

    private void ClearStaleQueue()
    {
        staleQueue.Clear();
        lastStaleMoveId = 0;
        lastStaleInstance = -1f;
    }

    // ---- Mario's frame data ----

    private struct ClipTiming
    {
        public bool valid;
        public float length;
        public float hitOn;
        public float hitOff;
    }

    private readonly Dictionary<SmashMove, ClipTiming> clipTimings = new Dictionary<SmashMove, ClipTiming>();

    // Startup frame, last active frame and total frames, from Ultimate Frame Data (Mario).
    // Smash attacks are counted from the release of the charge.
    private static bool TryGetMarioFrames(SmashMove move, out Vector3 frames)
    {
        switch (move)
        {
            case SmashMove.Jab1: frames = new Vector3(2, 3, 19); return true;
            case SmashMove.Jab2: frames = new Vector3(2, 3, 21); return true;
            case SmashMove.Jab3: frames = new Vector3(3, 4, 33); return true;
            case SmashMove.ForwardTilt: frames = new Vector3(5, 7, 25); return true;
            case SmashMove.UpTilt: frames = new Vector3(5, 11, 29); return true;
            case SmashMove.DownTilt: frames = new Vector3(5, 7, 27); return true;
            case SmashMove.DashAttack: frames = new Vector3(6, 25, 37); return true;
            case SmashMove.ForwardSmash: frames = new Vector3(6, 8, 38); return true;
            case SmashMove.UpSmash: frames = new Vector3(4, 7, 34); return true;
            case SmashMove.DownSmash: frames = new Vector3(3, 4, 40); return true;
            case SmashMove.NeutralAir: frames = new Vector3(3, 27, 45); return true;
            case SmashMove.ForwardAir: frames = new Vector3(16, 21, 59); return true;
            case SmashMove.BackAir: frames = new Vector3(6, 10, 33); return true;
            case SmashMove.UpAir: frames = new Vector3(4, 7, 30); return true;
            case SmashMove.DownAir: frames = new Vector3(5, 23, 37); return true;
        }
        frames = Vector3.zero;
        return false;
    }

    private static string ClipNameFor(SmashMove move)
    {
        switch (move)
        {
            case SmashMove.Jab1: return "Jab1";
            case SmashMove.Jab2: return "Jab2";
            case SmashMove.Jab3: return "Jab3";
            case SmashMove.ForwardTilt: return "FTilt";
            case SmashMove.UpTilt: return "UTilt";
            case SmashMove.DownTilt: return "DTilt";
            case SmashMove.DownSmash: return "DSmash";
            case SmashMove.DashAttack: return "DashAttack";
            case SmashMove.ForwardSmash: return "FSmash";
            case SmashMove.UpSmash: return "USmash";
            case SmashMove.NeutralAir: return "NAir";
            case SmashMove.ForwardAir: return "FAir";
            case SmashMove.BackAir: return "BAir";
            case SmashMove.UpAir: return "UAir";
            case SmashMove.DownAir: return "DAir";
        }
        return null;
    }

    private int MoveStateFor(SmashMove move)
    {
        if (move == SmashMove.DashAttack) return STATE_DASH_ATTACK;
        return GetMoveState(move);
    }

    // When the clip's hitbox comes on and off (its animation events) and how long it is.
    private ClipTiming GetClipTiming(SmashMove move)
    {
        if (clipTimings.TryGetValue(move, out ClipTiming cached)) return cached;

        ClipTiming timing = new ClipTiming();
        string clipName = ClipNameFor(move);
        if (clipName != null && animator != null && animator.runtimeAnimatorController != null)
        {
            foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
            {
                if (clip == null || clip.name != clipName) continue;
                float on = -1f, off = -1f;
                foreach (AnimationEvent e in clip.events)
                {
                    if (on < 0f && e.functionName == "ActivateHitboxByName") on = e.time;
                    else if (on >= 0f && off < 0f && e.functionName == "DeactivateAllHitboxes") off = e.time;
                }
                if (on >= 0f && off > on && clip.length > off)
                {
                    timing.valid = true;
                    timing.length = clip.length;
                    timing.hitOn = on;
                    timing.hitOff = off;
                }
                break;
            }
        }

        clipTimings[move] = timing;
        return timing;
    }

    // Animator speed that makes the current move's hit come out on Mario's frame,
    // last as long as Mario's, and end when Mario's ends.
    private float GetFrameDataSpeed()
    {
        if (!marioFrameData || !smashMovesetReady || !isAttacking || animator == null) return 1f;
        if (currentMove == SmashMove.DownSmashCharge) return GetDownSmashChargeSpeed();
        if (!TryGetMarioFrames(currentMove, out Vector3 frames)) return 1f;

        ClipTiming timing = GetClipTiming(currentMove);
        if (!timing.valid) return 1f;

        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
        if (info.fullPathHash != MoveStateFor(currentMove)) return 1f;

        float t = info.normalizedTime * timing.length;
        float startup = Mathf.Max(1f, frames.x - 1f) / 60f;
        float active = Mathf.Max(1f, frames.y - frames.x + 1f) / 60f;
        float ending = Mathf.Max(1f, frames.z - frames.y) / 60f;

        float speed;
        if (t < timing.hitOn) speed = timing.hitOn / startup;
        else if (t < timing.hitOff) speed = (timing.hitOff - timing.hitOn) / active;
        else speed = (timing.length - timing.hitOff) / ending;
        return Mathf.Clamp(speed, 0.2f, 8f);
    }

    // Mario's aerial landing lag (frames) and the frames where landing has none (auto-cancel).
    private float GetAerialLandingLag(SmashMove move, float secondsIntoMove)
    {
        if (!marioFrameData) return aerialLandingLag;

        float frame = secondsIntoMove * 60f + 1f;
        float lag, earlyEnd, lateStart;
        switch (move)
        {
            case SmashMove.NeutralAir: lag = 6f; earlyEnd = 3f; lateStart = 39f; break;
            case SmashMove.ForwardAir: lag = 17f; earlyEnd = 3f; lateStart = 43f; break;
            case SmashMove.BackAir: lag = 6f; earlyEnd = 6f; lateStart = 19f; break;
            case SmashMove.UpAir: lag = 6f; earlyEnd = 1f; lateStart = 17f; break;
            case SmashMove.DownAir: lag = 15f; earlyEnd = 5f; lateStart = 33f; break;
            default: return aerialLandingLag;
        }

        if (frame < earlyEnd || frame >= lateStart) return smashPhysics ? emptyLandingLag : 0f;
        return lag / 60f;
    }

    // ---- Animator speed, every frame ----

    // One place sets the speed for grab poses, dodges and Mario's frame data. Hitlag and
    // the hurt animation keep their own speed (ApplyAnimatorSpeed).
    private void UpdateSmashAnimatorSpeed()
    {
        if (animator == null || isInHitlag || isAnimatorSpeedOverridden || isDead) return;

        float speed = 1f;
        float? pose = GetPoseAnimatorSpeed();
        if (pose.HasValue)
        {
            speed = pose.Value;
        }
        else if (smashDodge != DodgeKind.None)
        {
            bool air = smashDodge == DodgeKind.AirNeutral || smashDodge == DodgeKind.AirDirectional;
            float clip = GetAnimationClipLength(air ? AIR_DODGE_CLIP_NAME : GROUND_DODGE_CLIP_NAME);
            float duration = smashDodgeEnd - smashDodgeStart;
            if (clip > 0f && duration > 0f) speed = Mathf.Clamp(clip / duration, 0.2f, 4f);
        }
        else if (isAttacking)
        {
            speed = GetFrameDataSpeed();
        }
        else if (smashPhysics && isGrounded && isWalking && rb != null && walkSpeed > 0f)
        {
            // One walk cycle for both: it plays faster while running so the legs keep up.
            speed = Mathf.Clamp(Mathf.Abs(rb.linearVelocity.x) / walkSpeed, 0.6f, 1.7f);
        }

        animator.speed = previousAnimatorSpeed * speed;
    }

    // ---- Revival platform ----

    public bool IsOnRevivalPlatform => onRevivalPlatform;

    private void StartRevivalPlatform()
    {
        if (rb == null) return;
        onRevivalPlatform = true;
        revivalInputReleased = false;
        revivalPlatformEnd = Time.time + revivalMaxStay;
        revivalPosition = rb.position;
        isGrounded = true;
        jumpsRemaining = 2;
        rb.useGravity = false;
        rb.linearVelocity = Vector3.zero;

        CancelTimedInvulnerability();
        isInvulnerable = true;
        StartRespawnBlink(revivalMaxStay);

        if (revivalPlatformObject != null) Destroy(revivalPlatformObject);
        float feet = bodyCollider != null ? bodyCollider.bounds.min.y : rb.position.y;
        revivalPlatformObject = SmashFx.CreateRevivalPlatform(new Vector3(rb.position.x, feet, fixedZPosition), GetShieldColor());

        if (animator != null)
        {
            animator.SetBool(PARAM_IS_GROUNDED, true);
            if (animator.HasState(0, STATE_IDLE)) animator.CrossFadeInFixedTime(STATE_IDLE, 0.05f, 0, 0f);
        }
    }

    // Holds the fighter on the platform. Returns true while it's there.
    private bool UpdateRevivalPhysics()
    {
        if (!onRevivalPlatform) return false;
        if (Time.time >= revivalPlatformEnd)
        {
            LeaveRevivalPlatform();
            return false;
        }
        rb.linearVelocity = Vector3.zero;
        rb.MovePosition(revivalPosition);
        isGrounded = true;
        if (animator != null)
        {
            animator.SetBool(PARAM_IS_GROUNDED, true);
            animator.SetBool(PARAM_IS_WALKING, false);
        }
        return true;
    }

    // Leaves the platform (any action, or the time ran out). Returns true if it was on one.
    private bool LeaveRevivalPlatform(bool jumping = false)
    {
        if (!onRevivalPlatform) return false;
        onRevivalPlatform = false;
        if (rb != null && !isDead) rb.useGravity = true;
        if (!jumping)
        {
            isGrounded = false;
            jumpsRemaining = 1;
        }
        noGroundSince = -1f;

        StopRespawnBlink();
        StartRespawnInvulnerability(revivalInvincibleAfter);
        StartRespawnBlink(revivalInvincibleAfter);

        if (revivalPlatformObject != null)
        {
            SmashFx.DissolveRevivalPlatform(revivalPlatformObject);
            revivalPlatformObject = null;
        }
        return true;
    }

    private void ClearRevivalPlatform()
    {
        onRevivalPlatform = false;
        if (revivalPlatformObject != null) Destroy(revivalPlatformObject);
        revivalPlatformObject = null;
    }

    // ---- Will this launch KO? (for the finish zoom) ----

    private static Rect cachedBlastZone;
    private static float blastZoneCacheTime = -999f;

    // The inside edges of the blast zone (the Barrier objects).
    private static bool TryGetBlastZone(out Rect zone)
    {
        if (Time.time - blastZoneCacheTime < 2f && cachedBlastZone.width > 0f)
        {
            zone = cachedBlastZone;
            return true;
        }

        float left = float.NegativeInfinity, right = float.PositiveInfinity;
        float bottom = float.NegativeInfinity, top = float.PositiveInfinity;
        GameObject[] barriers;
        try { barriers = GameObject.FindGameObjectsWithTag("Barrier"); }
        catch (UnityException) { barriers = new GameObject[0]; }

        foreach (GameObject go in barriers)
        {
            Collider c = go.GetComponent<Collider>();
            if (c == null) continue;
            Bounds b = c.bounds;
            bool vertical = b.size.y > b.size.x;
            if (vertical)
            {
                if (b.center.x < 0f) left = Mathf.Max(left, b.max.x);
                else right = Mathf.Min(right, b.min.x);
            }
            else
            {
                if (b.center.y < 0f) bottom = Mathf.Max(bottom, b.max.y);
                else top = Mathf.Min(top, b.min.y);
            }
        }

        if (float.IsInfinity(left) || float.IsInfinity(right) || float.IsInfinity(top) || float.IsInfinity(bottom))
        {
            zone = default;
            return false;
        }

        cachedBlastZone = Rect.MinMaxRect(left, bottom, right, top);
        blastZoneCacheTime = Time.time;
        zone = cachedBlastZone;
        return true;
    }

    // A rough check that the launch carries the fighter past the blast zone.
    private bool PredictsKO(Vector3 launch)
    {
        if (!TryGetBlastZone(out Rect zone)) return false;
        float speed = launch.magnitude;
        if (speed < 1f) return false;

        float decay = Mathf.Max(1f, launchSpeedDecay * launchDecayScale);
        float distance = speed * speed / (2f * decay);
        Vector3 dir = launch / speed;
        Vector3 start = GetBodyCenter();
        float x = start.x + dir.x * distance;
        // Gravity pulls the fighter down while it flies.
        float flightTime = speed / decay;
        float y = start.y + dir.y * distance - maxFallSpeed * flightTime * 0.5f;

        return x < zone.xMin || x > zone.xMax || y > zone.yMax || y < zone.yMin;
    }
}
