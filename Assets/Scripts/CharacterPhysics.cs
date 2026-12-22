using UnityEngine;

// Super Smash Bros. Ultimate physics, using Mario's numbers converted to this game's units.
// One game unit is about 5.33 Smash units (Battlefield's ledges are at x ±80, this stage's
// at ±15) and Smash runs at 60 frames a second, so:
//   speed (units per frame) x 11.25 = game units per second
//   acceleration (units per frame²) x 675 = game units per second²
// Gravity, fall speeds and jump heights use those numbers as they are. Walking, running and
// air drift felt far too fast at that size, so they keep Mario's proportions (walk : dash :
// run : air = 1.155 : 1.936 : 1.76 : 1.208) at about half the speed.
// Left/Right walks; tapping a direction twice runs (like a Smash dash).
// Turn "Smash Physics" off on the Character component to get the old movement back.
public partial class Character
{
    [Header("Smash physics (Mario's numbers, converted)")]
    [Tooltip("Smash movement: dash and run, traction, air drift, Smash gravity, fall speed and jump heights. Off = the old movement.")]
    [SerializeField] private bool smashPhysics = true;
    [Tooltip("Walking speed (m/s) with Left or Right held. Mario's walk (1.155 per frame) at the game's scale.")]
    [SerializeField] private float walkSpeed = 6.5f;
    [Tooltip("A control stick tilted less than this walks more slowly. Running always needs a double tap.")]
    [SerializeField] private float walkStickThreshold = 0.7f;
    [Tooltip("Tap Left or Right twice within this time (s) to run. Keep the second tap held to keep running.")]
    [SerializeField] private float runDoubleTapWindow = 0.25f;
    [Tooltip("Speed (m/s) of the quick dash that starts every run. Mario's dash is 1.68 times his walk.")]
    [SerializeField] private float initialDashSpeed = 11f;
    [Tooltip("How long the initial dash lasts (s). Turning back during it dashes the other way at once (dash dancing).")]
    [SerializeField] private float initialDashTime = 0.18f;
    [Tooltip("Running speed (m/s). Mario's run is 1.52 times his walk.")]
    [SerializeField] private float runSpeed = 10f;
    [Tooltip("How quickly the run reaches its speed (m/s²).")]
    [SerializeField] private float runAcceleration = 60f;
    [Tooltip("How quickly a fighter on the ground slows down (m/s²).")]
    [SerializeField] private float groundTraction = 45f;
    [Tooltip("Top air speed (m/s). Mario's air speed is about his walk speed.")]
    [SerializeField] private float airSpeed = 6.8f;
    [Tooltip("How quickly the fighter drifts toward the held direction in the air (m/s²).")]
    [SerializeField] private float airAcceleration = 27f;
    [Tooltip("How quickly air speed fades with nothing held (m/s²).")]
    [SerializeField] private float airFriction = 5f;
    [Tooltip("Gravity on the fighter (m/s²). Mario: 0.087 per frame² = 58.7. Projectiles keep Unity's gravity.")]
    [SerializeField] private float smashGravity = 58.7f;
    [Tooltip("Top falling speed (m/s). Mario: 1.5 per frame = 16.9.")]
    [SerializeField] private float maxFallSpeed = 16.9f;
    [Tooltip("Fast fall speed (m/s), from a tap of Down at or after the top of a jump. Mario: 2.4 per frame = 27.")]
    [SerializeField] private float smashFastFallSpeed = 27f;
    [Tooltip("How long a tap of Down just before the top of a jump still starts a fast fall (s).")]
    [SerializeField] private float fastFallTapBuffer = 0.12f;
    [Tooltip("Falling speed while launched almost straight up (70° to 110°), the same for every fighter, like Smash (1.8 per frame = 20.25).")]
    [SerializeField] private float verticalLaunchFallSpeed = 20.25f;
    [Tooltip("Full hop height (m): jump held through the jump squat. Mario: 36.33 = 6.8.")]
    [SerializeField] private float fullHopHeight = 6.8f;
    [Tooltip("Short hop height (m): jump let go during the jump squat. Mario: 17.54 = 3.3.")]
    [SerializeField] private float shortHopHeight = 3.3f;
    [Tooltip("Double jump height (m), from where it starts. Mario: 36.33 = 6.8.")]
    [SerializeField] private float doubleJumpHeight = 6.8f;
    [Tooltip("Jump squat (s): the moment on the ground before the jump leaves. Smash: 3 frames.")]
    [SerializeField] private float smashJumpSquat = 0.05f;
    [Tooltip("Landing lag after a plain jump (s). Mario: 4 frames.")]
    [SerializeField] private float emptyLandingLag = 0.067f;
    [Tooltip("Aerials thrown out of a short hop do this much damage (Smash: 0.85).")]
    [SerializeField] private float shortHopAerialDamage = 0.85f;
    [Tooltip("The horizontal speed a jump keeps from running is limited to this (m/s).")]
    [SerializeField] private float jumpMaxCarrySpeed = 10f;

    [Header("Smash launches")]
    [Tooltip("Strong hits fly faster and stop sharply (Smash Ultimate's launch speed-up above 32 frames of hitstun).")]
    [SerializeField] private bool balloonKnockback = true;
    [Tooltip("A launched fighter can air dodge out of hitstun after this many frames (Smash: 40), once the launch has slowed down.")]
    [SerializeField] private int hitstunAirDodgeCancelFrame = 40;
    [Tooltip("A launched fighter can attack out of hitstun after this many frames (Smash: 45), once the launch has slowed down.")]
    [SerializeField] private int hitstunAerialCancelFrame = 45;
    [Tooltip("Hitstun can only be cancelled once the launch is slower than this (m/s).")]
    [SerializeField] private float hitstunCancelMaxSpeed = 25f;
    [Tooltip("Rage: knockback grows up to this much (1.1 = +10%) as the attacker's damage goes from 35% to 150%.")]
    [SerializeField] private float maxRage = 1.1f;

    private float dashStartTime = -1f;
    private int dashDirection = 0;
    private bool isRunning = false;
    private bool runRequested = false;
    private bool cpuRunHeld = false;
    private int runTapDirection = 0;
    private float runTapTime = -999f;
    private int runTapLastSign = 0;
    private bool fastFalling = false;
    private float downTapTime = -999f;
    private bool downHeldLastMove = false;
    private bool jumpHeldInput = false;
    private bool jumpHeldTracked = false;
    private bool lastJumpFromButton = false;
    private float genericJumpSquatEnd = -1f;
    private bool shortHopAerials = false;
    private bool shortHopMacro = false;
    private float launchDecayScale = 1f;
    private float pendingLaunchSpeedUp = 1f;
    private bool pendingVerticalLaunch = false;
    private bool verticalLaunch = false;
    private float launchStartTime = -1f;
    private float lastGroundedTime = 0f;

    // ---- Read by other scripts ----

    public bool UsesSmashPhysics => smashPhysics;

    // Player sends whether Jump (or Up, for tap jump) is held every frame: letting go
    // during the jump squat gives a short hop. The CPU never sends it and always full hops.
    public void SetJumpHeld(bool held)
    {
        jumpHeldInput = held;
        jumpHeldTracked = true;
    }

    // The Jump button (not tap jump with Up). Jump button + Attack together is Smash's
    // short-hop aerial shortcut; Up + Attack stays the up tilt.
    public void JumpButton()
    {
        lastJumpFromButton = true;
        Jump();
        lastJumpFromButton = false;
    }

    private float JumpVelocity(float height)
    {
        return Mathf.Sqrt(2f * Mathf.Max(0.1f, smashGravity) * Mathf.Max(0.05f, height));
    }

    private bool WantsShortHop()
    {
        return shortHopMacro || (jumpHeldTracked && !jumpHeldInput);
    }

    // Grounded jump for fighters without the Smash moveset: the same 3-frame squat.
    private bool HandleGenericJumpSquat()
    {
        if (!smashPhysics || smashMovesetReady) return false;
        if (genericJumpSquatEnd > 0f) return true;
        if (!isGrounded || smashJumpSquat <= 0f || isAttacking || isDodging || isHurt || isLanding) return false;
        genericJumpSquatEnd = Time.time + smashJumpSquat;
        return true;
    }

    // Sets the jump's speed: full hop, short hop or double jump, from Smash heights.
    private void ApplySmashJumpVelocity(bool groundJump)
    {
        Vector3 vel = rb.linearVelocity;
        bool shortHop = groundJump && WantsShortHop();
        float height = groundJump ? (shortHop ? shortHopHeight : fullHopHeight) : doubleJumpHeight;
        shortHopAerials = shortHop;
        shortHopMacro = false;

        if (groundJump)
        {
            vel.x = Mathf.Clamp(vel.x, -jumpMaxCarrySpeed, jumpMaxCarrySpeed);
        }
        else
        {
            // A double jump can change direction at once, like Smash.
            float x = moveInput.x;
            vel.x = Mathf.Abs(x) > 0.3f ? x * airSpeed : vel.x * 0.5f;
        }

        vel.y = JumpVelocity(height);
        rb.linearVelocity = vel;
        fastFalling = false;
        jumpRiseActive = false;
    }

    // ---- Every frame ----

    private void UpdateSmashPhysicsTimers()
    {
        if (genericJumpSquatEnd > 0f && Time.time >= genericJumpSquatEnd)
        {
            genericJumpSquatEnd = -1f;
            if (isGrounded) DoJump();
        }

        if (isGrounded) lastGroundedTime = Time.time;
    }

    // Down pressed this frame (from Move): a tap starts a fast fall.
    private void TrackFastFallTap(Vector2 direction)
    {
        bool down = direction.y < -0.5f;
        if (down && !downHeldLastMove) downTapTime = Time.time;
        downHeldLastMove = down;
    }

    // ---- Every physics step ----

    // Smash gravity on the fighter's own vertical speed (the launch is kept apart and
    // fades on its own), the fall speed cap and the fast fall. Unity's own gravity still
    // runs in the physics step, so only the difference is added here.
    private void ApplySmashGravity()
    {
        if (rb == null || isGrounded || !rb.useGravity) return;

        float dt = Time.fixedDeltaTime;
        float unityGravity = -Physics.gravity.y;
        Vector3 vel = rb.linearVelocity;
        float own = vel.y - launchVelocity.y;

        bool upSpecialRise = smashMovesetReady && currentMove == SmashMove.UpSpecial && isAttacking && own > 0f;
        bool airDodgeBurst = IsAirDodgeBurstActive();

        if (airDodgeBurst)
        {
            // The directional air dodge sets the speed itself for its first frames.
            return;
        }

        if (!upSpecialRise)
        {
            own -= (smashGravity - unityGravity) * dt;
        }

        if (!fastFalling && !isKnockbackControlLocked && !isHelpless && own <= 0.5f
            && Time.time - downTapTime <= fastFallTapBuffer && moveInput.y < -0.5f)
        {
            fastFalling = true;
        }

        float cap = maxFallSpeed;
        if (fastFalling) cap = smashFastFallSpeed;
        else if (isKnockbackControlLocked && verticalLaunch) cap = verticalLaunchFallSpeed;

        if (fastFalling) own = Mathf.Min(own, -cap + unityGravity * dt);
        own = Mathf.Max(own, -cap + unityGravity * dt);

        vel.y = launchVelocity.y + own;
        rb.linearVelocity = vel;
    }

    // Ground and air movement with Smash's dash, run, traction and air drift.
    private float SmashHorizontalSpeed(float vx)
    {
        float dt = Time.fixedDeltaTime;
        float x = moveInput.x;

        if (IsHeldInPlaceByDefense())
        {
            isRunning = false;
            dashStartTime = -1f;
            return DefenseHorizontalSpeed(vx);
        }

        if (isGrounded)
        {
            if (isAttacking || isLanding || IsInJumpSquat || isHurt)
            {
                isRunning = false;
                dashStartTime = -1f;
                return Mathf.MoveTowards(vx, 0f, groundTraction * dt);
            }

            float ax = Mathf.Abs(x);
            if (ax < 0.2f)
            {
                isRunning = false;
                dashStartTime = -1f;
                return Mathf.MoveTowards(vx, 0f, groundTraction * dt);
            }

            int dir = x > 0f ? 1 : -1;

            if (!runRequested && !cpuRunHeld)
            {
                // Walking. A full run let go of slows down with traction; a walk speeds up quickly.
                isRunning = false;
                dashStartTime = -1f;
                float walkTarget = dir * walkSpeed * (ax < walkStickThreshold ? Mathf.Clamp01(ax / walkStickThreshold) : 1f);
                bool slowingDown = Mathf.Abs(vx) > Mathf.Abs(walkTarget) || Mathf.Sign(vx) != dir;
                return Mathf.MoveTowards(vx, walkTarget, groundTraction * (slowingDown ? 1f : 2f) * dt);
            }

            bool inDash = dashStartTime >= 0f && Time.time - dashStartTime < initialDashTime;
            if (dashStartTime < 0f || dir != dashDirection)
            {
                if (isRunning && !inDash && dir != dashDirection && Mathf.Abs(vx) > 1f)
                {
                    // Turning around from a full run: skid to a stop first.
                    return Mathf.MoveTowards(vx, 0f, groundTraction * 2f * dt);
                }

                dashStartTime = Time.time;
                dashDirection = dir;
                isRunning = true;
                return dir * initialDashSpeed;
            }

            if (inDash) return dir * initialDashSpeed;
            return Mathf.MoveTowards(vx, dir * runSpeed, runAcceleration * dt);
        }

        isRunning = false;
        dashStartTime = -1f;

        if (Mathf.Abs(x) > 0.1f)
        {
            float target = x * airSpeed;
            if (Mathf.Abs(vx) > airSpeed && Mathf.Sign(vx) == Mathf.Sign(target))
            {
                // Faster than air speed (a running jump): only air friction slows it.
                return Mathf.MoveTowards(vx, target, airFriction * dt);
            }
            return Mathf.MoveTowards(vx, target, airAcceleration * dt);
        }

        return Mathf.MoveTowards(vx, 0f, airFriction * dt);
    }

    // Double tap Left or Right to run: press, let go, press the same way again within
    // runDoubleTapWindow. The run lasts while the direction stays held; pressing the other
    // way without letting go keeps running (the fighter skids round). Letting go walks again.
    private void TrackRunTap(Vector2 direction)
    {
        int xSign = direction.x > 0.5f ? 1 : (direction.x < -0.5f ? -1 : 0);

        if (xSign == 0)
        {
            runRequested = false;
        }
        else if (xSign != runTapLastSign)
        {
            if (runTapLastSign != 0 && runRequested)
            {
                // Straight from one direction to the other while running: keep running.
            }
            else if (runTapLastSign == 0 && xSign == runTapDirection && Time.time - runTapTime <= runDoubleTapWindow)
            {
                runRequested = true;
                runTapDirection = 0;
                runTapTime = -999f;
            }
            else
            {
                runRequested = false;
                runTapDirection = xSign;
                runTapTime = Time.time;
            }
        }

        runTapLastSign = xSign;
    }

    // The CPU has no double tap: it asks to run while it has a long way to go.
    public void SetRunHeld(bool run)
    {
        cpuRunHeld = run;
    }

    private bool IsSmashRunning => smashPhysics ? isRunning : true;

    private bool IsInJumpSquat => genericJumpSquatEnd > 0f || jumpSquatEndTime > 0f;

    // ---- Hits ----

    // Smash Ultimate hitstun: 0.4 x knockback - 1 frame. Above 32 frames the launch is
    // sped up (it covers the same distance sooner) and hitstun grows more slowly.
    private float ComputeSmashHitstun(float knockback, out float speedUp)
    {
        speedUp = 1f;
        if (!smashPhysics) return Mathf.Min(knockback * hitstunFramesPerKnockback / 60f, maxHitstun);

        float raw = Mathf.Max(0f, knockback * hitstunFramesPerKnockback - 1f);
        float frames = raw;
        if (balloonKnockback && raw > 32f)
        {
            frames = 32f + (raw - 32f) / 3f;
            speedUp = Mathf.Clamp(raw / frames, 1f, 6f);
        }
        return Mathf.Min(frames / 60f, maxHitstun);
    }

    // Rage: the attacker hits harder as its own damage climbs (1x at 35%, up to 1.1x at 150%).
    private float GetRageMultiplier(Character attacker)
    {
        if (!smashPhysics || attacker == null || maxRage <= 1f) return 1f;
        float t = Mathf.Clamp01((attacker.GetDamageReceived() - 35f) / 115f);
        return Mathf.Lerp(1f, maxRage, t);
    }

    // Called when the launch starts (end of hitlag).
    private void BeginSmashLaunch(ref Vector3 launch)
    {
        launchStartTime = Time.time;
        fastFalling = false;
        verticalLaunch = pendingVerticalLaunch;
        launchDecayScale = 1f;
        if (smashPhysics && pendingLaunchSpeedUp > 1f)
        {
            launch *= pendingLaunchSpeedUp;
            launchDecayScale = pendingLaunchSpeedUp * pendingLaunchSpeedUp;
        }
        pendingLaunchSpeedUp = 1f;
    }

    // A launched fighter may air dodge (or attack) out of hitstun once enough frames
    // have passed and the launch has slowed down.
    private bool IsHitstunCancelWindow(int frames)
    {
        if (!smashPhysics || !isKnockbackControlLocked || isGrounded || isInHitlag || hasPendingLaunch) return false;
        if (launchStartTime < 0f || (Time.time - launchStartTime) * 60f < frames) return false;
        return launchVelocity.magnitude < hitstunCancelMaxSpeed;
    }

    // Ends hitstun early for a hitstun cancel. Returns false when it isn't allowed yet.
    private bool TryHitstunCancel(int frames)
    {
        if (!isKnockbackControlLocked) return true;
        if (!IsHitstunCancelWindow(frames)) return false;

        isKnockbackControlLocked = false;
        hitstunEndTime = Time.time;
        isHurt = false;
        if (hurtRecoveryRoutine != null)
        {
            StopCoroutine(hurtRecoveryRoutine);
            hurtRecoveryRoutine = null;
        }
        RestoreAnimatorSpeed();
        return true;
    }

    private void OnSmashPhysicsLanded()
    {
        // Like Smash, a run doesn't carry through a jump: tap twice again after
        // landing (it used to land straight into a dash).
        runRequested = false;
        fastFalling = false;
        shortHopAerials = false;
        verticalLaunch = false;
        lastGroundedTime = Time.time;
    }

    private void ResetSmashPhysicsState()
    {
        dashStartTime = -1f;
        isRunning = false;
        runRequested = false;
        fastFalling = false;
        genericJumpSquatEnd = -1f;
        shortHopAerials = false;
        shortHopMacro = false;
        launchDecayScale = 1f;
        pendingLaunchSpeedUp = 1f;
        verticalLaunch = false;
        launchStartTime = -1f;
    }

    // An aerial from a short hop does 0.85x damage.
    private bool IsShortHopAerialActive()
    {
        if (!shortHopAerials || isGrounded || !isAttacking) return false;
        // A fighter's own Special-button moves (Joker's and Red Hood's air kick) count as before.
        if (smashMovesetReady && (smashSpecialsReady || currentMove != SmashMove.None)) return IsAerial(currentMove);
        return true;
    }
}
