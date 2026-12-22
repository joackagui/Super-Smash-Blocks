using UnityEngine;

// The Super Smash Bros moveset. It comes in two halves a fighter opts into:
//   UsesSmashMoveset  = the Attack button moves (jab combo, tilts, smash attacks,
//                       dash attack, aerials). Batman, Joker and Red Hood all use it,
//                       with the same animations (shared skeleton) and frame data.
//   UsesSmashSpecials = the Special button uses the Smash directions (neutral, side,
//                       up, down). Batman's are the moves below (batarang, cape,
//                       uppercut, sonic blaster). Joker and Red Hood say true too but
//                       do their own moves (Snake's and Persona 5 Joker's) through
//                       DoOwnSpecial (see CharacterOwnSpecials.cs). A fighter that
//                       says false keeps the old Special button: standing still = its
//                       ranged attack (LongDistanceAttack), with left/right = its kick.
//
// Attack (C / left click) and Special (V / right click) do different moves
// depending on the direction held, like in Smash:
//   Ground: tap Attack = jab combo (3 taps), forward = forward tilt, up = up tilt,
//           down = down tilt, running = dash attack. Hold Attack with forward, up
//           or down to charge a smash attack (up to 1 s); the down smash is a
//           breakdance spin that hits in front, then behind.
//   Air:    neutral, forward, back, up and down air (forward and back are measured
//           from where the fighter faces; fighters can't turn around in the air).
//   Each attack leaves a short streak behind the fist or foot (Swoosh events).
//   Special: neutral = batarang, side = cape kept on, pulled around in front of
//           him by its edge (sends projectiles back and hurts
//           whoever hits Batman while it is out), up = rising uppercut that
//           leaves him falling helpless until he lands, down = sonic blaster:
//           hold Special to charge it (a ring in front of him grows, up to 1.2 s),
//           let go to fire a sound wave ")))" that flies forward and blows away
//           anyone it touches (Batman's take on Mario's F.L.U.D.D.). It works on
//           the ground and in the air.
// The moves are animator states played straight from code (CrossFade), so the
// shared Fighter controller needs no new triggers.
public partial class Character
{
    private enum SmashMove
    {
        None,
        Jab1, Jab2, Jab3,
        ForwardTilt, UpTilt, DownTilt,
        ForwardSmashCharge, ForwardSmash, UpSmashCharge, UpSmash,
        DashAttack,
        DownSmashCharge, DownSmash,
        NeutralAir, ForwardAir, BackAir, UpAir, DownAir,
        SideSpecial, UpSpecial,
        DownSpecialCharge, DownSpecial
    }

    private enum HeldDirection { None, Neutral, Up, Down, Forward }

    [Header("Smash moveset: controls")]
    [Tooltip("Seconds Attack must stay held with forward or up to charge a smash attack. Let go sooner and it is a tilt.")]
    [SerializeField] private float smashHoldTime = 0.15f;
    [Tooltip("Longest a smash attack can charge, in seconds. It is released by itself after this.")]
    [SerializeField] private float smashMaxCharge = 1f;
    [Tooltip("How much harder a fully charged smash attack hits (0.4 = 40% more damage and launch).")]
    [SerializeField] private float smashChargeBonus = 0.4f;
    [Tooltip("Seconds after Attack is pressed in which a direction pressed late still counts (pressing both nearly together).")]
    [SerializeField] private float attackDirectionBuffer = 0.05f;
    [Tooltip("Seconds between pressing Jump on the ground and leaving it (Smash's jump squat: 3 frames). Let go of Jump in this time for a short hop. Up + Attack or Special pressed in this time does the up move instead of jumping; the Jump key + Attack does a short-hop aerial.")]
    [SerializeField] private float jumpSquatTime = 0.05f;
    [Tooltip("Left or right must be held this long before Attack becomes the dash attack. Sooner, it is the forward tilt or smash.")]
    [SerializeField] private float runTimeForDashAttack = 0.15f;
    [Tooltip("Seconds after a jab ends in which Attack goes on to the next jab of the combo.")]
    [SerializeField] private float jabChainWindow = 0.3f;

    [Header("Smash moveset: specials")]
    [Tooltip("Up special: upward speed at the start (m/s).")]
    [SerializeField] private float upSpecialRiseSpeed = 17f;
    [Tooltip("Up special: how much left/right steering is kept while rising (0 to 1).")]
    [SerializeField] private float upSpecialDrift = 0.5f;
    [Tooltip("Falling helpless after the up special: how much left/right steering is kept (0 to 1).")]
    [SerializeField] private float helplessDrift = 0.6f;
    [Tooltip("Side special in the air gives this small hop (m/s), once per trip in the air.")]
    [SerializeField] private float sideSpecialAirHop = 12f;
    [Tooltip("Seconds into the side special when the cape starts sending projectiles back.")]
    [SerializeField] private float reflectStartTime = 0.05f;
    [Tooltip("Seconds into the side special when the cape stops sending projectiles back.")]
    [SerializeField] private float reflectEndTime = 0.42f;
    [Tooltip("A sent-back projectile flies this much faster.")]
    [SerializeField] private float reflectSpeedMultiplier = 1.5f;
    [Tooltip("A sent-back projectile does this much more damage.")]
    [SerializeField] private float reflectDamageMultiplier = 1.5f;
    [Tooltip("Damage (%) an opponent takes for punching or kicking Batman while the cape is out.")]
    [SerializeField] private float capeCounterDamage = 4f;
    [Tooltip("How the cape counter launches the opponent.")]
    [SerializeField] private AttackKnockback capeCounter = new AttackKnockback(45f, 20f, 40f);
    [Header("Smash moveset: attack effects")]
    [Tooltip("Color of the streak that follows Batman's fists and feet when he attacks.")]
    [SerializeField] private Color swooshColor = new Color(1f, 0.95f, 0.6f, 0.9f);
    [Tooltip("Seconds the streak keeps drawing after the attack starts.")]
    [SerializeField] private float swooshTime = 0.2f;
    [Tooltip("Seconds after the attack starts when the small pop shows at the fist or foot.")]
    [SerializeField] private float swooshPopDelay = 0.06f;
    [Tooltip("Down special: longest the sonic blaster can charge, in seconds. It fires by itself after this.")]
    [SerializeField] private float sonicMaxCharge = 1.2f;
    [Tooltip("Down special: damage (%) of the sound wave.")]
    [SerializeField] private float sonicDamage = 3f;
    [Tooltip("Down special: launch angle of the push, in degrees above horizontal.")]
    [SerializeField] private float sonicLaunchAngle = 20f;
    [Tooltip("Down special: how hard an uncharged wave pushes (Smash base knockback).")]
    [SerializeField] private float sonicMinPush = 35f;
    [Tooltip("Down special: how hard a fully charged wave pushes (Smash base knockback).")]
    [SerializeField] private float sonicMaxPush = 75f;
    [Tooltip("Down special: how far the wave flies, uncharged and fully charged (m).")]
    [SerializeField] private Vector2 sonicRange = new Vector2(3f, 7f);
    [Tooltip("Down special: how fast the wave flies (m/s).")]
    [SerializeField] private float sonicSpeed = 14f;
    [Tooltip("Down special: size of the wave when it leaves and when it ends (m).")]
    [SerializeField] private Vector2 sonicSize = new Vector2(0.7f, 1.6f);
    [Tooltip("Down special: color of the sound wave and the charging ring.")]
    [SerializeField] private Color sonicColor = new Color(0.55f, 0.9f, 1f, 0.9f);
    [Tooltip("Minimum seconds between two hits of a multi-hit move (down air, up special) on the same fighter.")]
    [SerializeField] private float multiHitRehitDelay = 0.05f;

    [Header("Smash moveset: knockback (damage = hand 7% or foot 10% times Damage Multiplier)")]
    [SerializeField] private AttackKnockback jab1Knockback = new AttackKnockback(20f, 10f, 25f, 0.35f);
    [SerializeField] private AttackKnockback jab2Knockback = new AttackKnockback(25f, 10f, 25f, 0.3f);
    [SerializeField] private AttackKnockback jab3Knockback = new AttackKnockback(40f, 28f, 70f, 0.45f);
    [SerializeField] private AttackKnockback dashAttackKnockback = new AttackKnockback(70f, 32f, 70f, 0.8f);
    [SerializeField] private AttackKnockback forwardTiltKnockback = new AttackKnockback(38f, 20f, 95f, 0.8f);
    [SerializeField] private AttackKnockback upTiltKnockback = new AttackKnockback(96f, 28f, 110f, 0.8f);
    [SerializeField] private AttackKnockback downTiltKnockback = new AttackKnockback(80f, 18f, 80f, 0.7f);
    [Tooltip("Uncharged. Charging adds up to Smash Charge Bonus.")]
    [SerializeField] private AttackKnockback forwardSmashKnockback = new AttackKnockback(38f, 28f, 100f, 2.4f);
    [Tooltip("Uncharged headbutt. Charging adds up to Smash Charge Bonus.")]
    [SerializeField] private AttackKnockback upSmashKnockback = new AttackKnockback(88f, 30f, 95f, 2f);
    [Tooltip("Down smash, front hit (the foot, 10%). Uncharged; charging adds up to Smash Charge Bonus. Low angle like Mario's.")]
    [SerializeField] private AttackKnockback downSmashFrontKnockback = new AttackKnockback(30f, 25f, 100f, 1f);
    [Tooltip("Down smash, back hit: damage (%) and knockback. It comes out behind Batman 9 frames after the front one.")]
    [SerializeField] private float downSmashBackDamage = 12f;
    [SerializeField] private AttackKnockback downSmashBackKnockback = new AttackKnockback(25f, 30f, 105f, 1f);
    [SerializeField] private AttackKnockback neutralAirKnockback = new AttackKnockback(40f, 12f, 95f, 0.8f);
    [Tooltip("Below 0 degrees sends down: a spike off the stage. On the ground the target bounces up instead.")]
    [SerializeField] private AttackKnockback forwardAirKnockback = new AttackKnockback(-75f, 25f, 80f, 2f);
    [Tooltip("Above 90 degrees sends behind Batman, where the kick lands.")]
    [SerializeField] private AttackKnockback backAirKnockback = new AttackKnockback(140f, 12f, 100f, 1.05f);
    [SerializeField] private AttackKnockback upAirKnockback = new AttackKnockback(75f, 28f, 110f, 0.7f);
    [Tooltip("Each spinning hit of the down air.")]
    [SerializeField] private AttackKnockback downAirHitKnockback = new AttackKnockback(75f, 10f, 0f, 0.15f);
    [Tooltip("Last hit of the down air.")]
    [SerializeField] private AttackKnockback downAirFinalKnockback = new AttackKnockback(45f, 40f, 110f, 0.55f);
    [Tooltip("Cape swirl (side special) when it touches an opponent: weak, turns them around.")]
    [SerializeField] private AttackKnockback sideSpecialKnockback = new AttackKnockback(110f, 20f, 30f, 0.6f);
    [Tooltip("Each rising hit of the up special.")]
    [SerializeField] private AttackKnockback upSpecialHitKnockback = new AttackKnockback(80f, 10f, 0f, 0.2f);
    [Tooltip("Last hit of the up special.")]
    [SerializeField] private AttackKnockback upSpecialFinalKnockback = new AttackKnockback(80f, 35f, 110f, 0.5f);

    // Where in each multi-hit move (0 to 1 of the animation) the last, strong hit is.
    private const float DOWN_AIR_FINAL_HIT = 0.64f;
    private const float UP_SPECIAL_FINAL_HIT = 0.56f;
    private const float MOVE_START_GRACE = 0.12f;
    private const float MOVE_CROSSFADE = 0.04f;

    private static readonly int STATE_JAB1           = Animator.StringToHash("Base Layer.Jab1");
    private static readonly int STATE_JAB2           = Animator.StringToHash("Base Layer.Jab2");
    private static readonly int STATE_JAB3           = Animator.StringToHash("Base Layer.Jab3");
    private static readonly int STATE_FTILT          = Animator.StringToHash("Base Layer.FTilt");
    private static readonly int STATE_UTILT          = Animator.StringToHash("Base Layer.UTilt");
    private static readonly int STATE_DTILT          = Animator.StringToHash("Base Layer.DTilt");
    private static readonly int STATE_FSMASH_CHARGE  = Animator.StringToHash("Base Layer.FSmashCharge");
    private static readonly int STATE_FSMASH         = Animator.StringToHash("Base Layer.FSmash");
    private static readonly int STATE_USMASH_CHARGE  = Animator.StringToHash("Base Layer.USmashCharge");
    private static readonly int STATE_USMASH         = Animator.StringToHash("Base Layer.USmash");
    private static readonly int STATE_NAIR           = Animator.StringToHash("Base Layer.NAir");
    private static readonly int STATE_FAIR           = Animator.StringToHash("Base Layer.FAir");
    private static readonly int STATE_BAIR           = Animator.StringToHash("Base Layer.BAir");
    private static readonly int STATE_UAIR           = Animator.StringToHash("Base Layer.UAir");
    private static readonly int STATE_DAIR           = Animator.StringToHash("Base Layer.DAir");
    private static readonly int STATE_SIDE_SPECIAL   = Animator.StringToHash("Base Layer.SideSpecial");
    private static readonly int STATE_UP_SPECIAL     = Animator.StringToHash("Base Layer.UpSpecial");
    private static readonly int STATE_HELPLESS_FALL  = Animator.StringToHash("Base Layer.HelplessFall");
    private static readonly int STATE_DSMASH_CHARGE  = Animator.StringToHash("Base Layer.DSmashCharge");
    private static readonly int STATE_DSMASH         = Animator.StringToHash("Base Layer.DSmash");
    private static readonly int STATE_DSPECIAL_CHARGE = Animator.StringToHash("Base Layer.DownSpecialCharge");
    private static readonly int STATE_DOWN_SPECIAL   = Animator.StringToHash("Base Layer.DownSpecial");

    // Overridden by fighters that use the moveset's Attack button moves (all three fighters).
    protected virtual bool UsesSmashMoveset => false;

    // Overridden by fighters whose Special button uses the moveset's specials too.
    // By default it follows UsesSmashMoveset; Joker and Red Hood turn it off.
    protected virtual bool UsesSmashSpecials => UsesSmashMoveset;

    private bool smashMovesetReady = false;
    private bool smashSpecialsReady = false;
    private bool attackHeld = false;
    private bool specialHeld = false;
    private float sonicCharge = 0f;
    private SonicChargeRing sonicChargeRing;
    private bool groundAttackPending = false;
    private bool pendingForceUp = false;
    private float groundAttackPressTime = -1f;
    private HeldDirection pendingDirection = HeldDirection.None;
    private SmashMove chargingMove = SmashMove.None;
    private float chargeStartTime = -1f;
    private AttackKnockback chargedSmashKnockback;
    private float jumpSquatEndTime = -1f;
    private bool jumpSquatFromButton = false;
    private bool aerialAfterJump = false;
    private AttackKnockback chargedDownSmashBack;
    private float downSmashBackScale = 1f;
    private bool downSmashBackDone = false;
    private bool isHelpless = false;
    private bool sideSpecialAirUsed = false;
    private int jabStep = 0;
    private float jabChainUntil = -1f;
    private float runningSince = -1f;
    private int runningDirection = 0;
    private SmashMove currentMove = SmashMove.None;
    private float currentMoveStartTime = -1f;
    private float moveStartGraceUntil = -1f;

    // ---- Read by other scripts ----

    // Player sends whether Attack is held every frame (to charge smash attacks).
    public void SetAttackHeld(bool held)
    {
        attackHeld = held;
    }

    // Player sends whether Special is held every frame (to charge the down special).
    public void SetSpecialHeld(bool held)
    {
        specialHeld = held;
    }

    public bool IsHelpless => isHelpless;

    // True for fighters whose Special + Up is a recovery move (the Smash specials).
    public bool HasSmashUpSpecial => smashSpecialsReady;

    // Hitboxes of these moves can hit above or behind the fighter.
    public bool HitsInAnyDirection => smashMovesetReady && IsMovesetStateActive();

    // The current move hits several times in a row (down air, up special).
    public bool IsMultiHitMoveActive
    {
        get
        {
            if (!smashMovesetReady || animator == null) return false;
            int hash = animator.GetCurrentAnimatorStateInfo(0).fullPathHash;
            return hash == STATE_DAIR || hash == STATE_UP_SPECIAL;
        }
    }

    // The cape is out (side special): projectiles bounce back and attackers get hurt.
    public bool IsReflecting
    {
        get
        {
            if (!smashMovesetReady || currentMove != SmashMove.SideSpecial || !isAttacking) return false;
            float t = Time.time - currentMoveStartTime;
            return t >= reflectStartTime && t <= reflectEndTime;
        }
    }

    // Called by a projectile that touches this fighter. Returns true if the cape sent it back.
    public bool TryReflectProjectile(Projectile projectile)
    {
        if (projectile == null || isDead) return false;
        if (InterceptOwnProjectile(projectile)) return true;
        if (!IsReflecting) return false;
        projectile.Reflect(this, reflectSpeedMultiplier, reflectDamageMultiplier);
        ReproduceAttack2Clip();
        return true;
    }

    // ---- Setup and per-frame update ----

    private void InitSmashMoveset()
    {
        smashMovesetReady = UsesSmashMoveset && animator != null && animator.HasState(0, STATE_JAB1);
        smashSpecialsReady = smashMovesetReady && UsesSmashSpecials;
        if (UsesSmashMoveset && !smashMovesetReady)
        {
            Debug.LogWarning(name + ": the Smash moveset needs the Jab1, FTilt... states in the animator controller. Using the old attacks.");
        }
    }

    private void UpdateSmashMoveset()
    {
        if (!smashMovesetReady) return;

        UpdateOwnFighter();

        UpdateSonicChargeRing();

        if (isDead || isKnockbackControlLocked)
        {
            CancelSmashMoves(false);
            return;
        }

        if (ownSpecialActive) UpdateOwnSpecial();

        if (jumpSquatEndTime > 0f && Time.time >= jumpSquatEndTime)
        {
            jumpSquatEndTime = -1f;
            DoJump();
            if (aerialAfterJump)
            {
                // Smash's short-hop aerial shortcut (Jump key + Attack together).
                aerialAfterJump = false;
                if (!isGrounded) StartAerial();
            }
        }

        UpdateDownSmashBackHit();

        if (groundAttackPending) ResolveGroundAttack();

        if (chargingMove != SmashMove.None)
        {
            float held = Time.time - chargeStartTime;
            if (chargingMove == SmashMove.DownSpecialCharge)
            {
                if (!specialHeld || held >= sonicMaxCharge) ReleaseSonicBlaster(held);
            }
            else if (!attackHeld || held >= smashMaxCharge || !isGrounded) ReleaseSmashAttack(held);
        }
    }

    // Keeps track of how long the fighter has been running (for the dash attack).
    private void TrackRunning(Vector2 direction)
    {
        if (Mathf.Abs(direction.x) >= dashAttackInputThreshold && isGrounded)
        {
            int dir = direction.x > 0f ? 1 : -1;
            if (runningSince < 0f || dir != runningDirection)
            {
                runningSince = Time.time;
                runningDirection = dir;
            }
        }
        else
        {
            runningSince = -1f;
        }
    }

    // In the air, and while a ground move is going, the fighter keeps facing the same way (like Smash).
    private bool IsFacingLockedBySmashMoveset()
    {
        if (!smashMovesetReady) return false;
        return !isGrounded || isAttacking || groundAttackPending || chargingMove != SmashMove.None;
    }

    // Returns true when the jump was handled here (started the jump squat or blocked).
    private bool HandleSmashJump()
    {
        if (!smashMovesetReady) return false;
        if (isHelpless || groundAttackPending || chargingMove != SmashMove.None) return true;
        if (jumpSquatEndTime > 0f) return true;

        if (isGrounded && jumpSquatTime > 0f && !isAttacking && !isDodging && !isHurt && !isLanding)
        {
            jumpSquatEndTime = Time.time + (smashPhysics ? smashJumpSquat : jumpSquatTime);
            jumpSquatFromButton = lastJumpFromButton;
            aerialAfterJump = false;
            return true;
        }

        return false;
    }

    // ---- Attack button ----

    private void SmashAttackInput()
    {
        if (isDead || animator == null || isKnockbackControlLocked) return;
        if (isHelpless) { queuedAttack = QueuedAttackType.None; return; }

        if (jumpSquatEndTime > 0f)
        {
            if (jumpSquatFromButton && smashPhysics)
            {
                // Jump key + Attack: short hop with an aerial, like Smash.
                shortHopMacro = true;
                aerialAfterJump = true;
                return;
            }

            // Up (tap jump) and Attack pressed together on the ground: up tilt / up smash.
            jumpSquatEndTime = -1f;
            StartGroundAttackDecision(true);
            return;
        }

        if (groundAttackPending || chargingMove != SmashMove.None) return;

        if (isAttacking || isDodging || isHurt || isLanding)
        {
            queuedAttack = QueuedAttackType.Attack1;
            return;
        }

        if (!isGrounded)
        {
            StartAerial();
            return;
        }

        bool neutral = Mathf.Abs(moveInput.x) < 0.5f && Mathf.Abs(moveInput.y) < 0.5f;
        if (neutral && jabStep > 0 && jabStep < 3 && Time.time <= jabChainUntil)
        {
            // Next hit of the jab combo, straight away.
            StartJab();
            return;
        }

        bool running = IsSmashRunning
            && Mathf.Abs(moveInput.x) >= dashAttackInputThreshold
            && Mathf.Abs(moveInput.y) < 0.5f
            && runningSince >= 0f
            && Time.time - runningSince >= runTimeForDashAttack;
        if (running && ExecuteDashAttack())
        {
            jabStep = 0;
            BeginMove(SmashMove.DashAttack);
            return;
        }

        StartGroundAttackDecision(false);
    }

    // Waits a moment to read the direction (and whether Attack stays held) before
    // picking the ground move.
    private void StartGroundAttackDecision(bool forceUp)
    {
        groundAttackPending = true;
        pendingForceUp = forceUp;
        pendingDirection = HeldDirection.None;
        groundAttackPressTime = Time.time;
        queuedAttack = QueuedAttackType.None;
        ResolveGroundAttack();
    }

    private void ResolveGroundAttack()
    {
        if (!isGrounded)
        {
            groundAttackPending = false;
            StartAerial();
            return;
        }

        float since = Time.time - groundAttackPressTime;

        if (pendingDirection == HeldDirection.None)
        {
            if (!pendingForceUp && since < attackDirectionBuffer) return;
            pendingDirection = pendingForceUp ? HeldDirection.Up : ReadHeldDirection();
            if (pendingDirection == HeldDirection.Forward && Mathf.Abs(moveInput.x) >= 0.5f)
            {
                FaceDirection(moveInput.x > 0f ? 1 : -1);
            }
        }

        switch (pendingDirection)
        {
            case HeldDirection.Neutral:
                groundAttackPending = false;
                StartJab();
                return;

            case HeldDirection.Down:
                if (!attackHeld)
                {
                    groundAttackPending = false;
                    PlayMove(SmashMove.DownTilt);
                }
                else if (since >= smashHoldTime)
                {
                    groundAttackPending = false;
                    chargingMove = SmashMove.DownSmashCharge;
                    chargeStartTime = Time.time;
                    PlayMove(chargingMove, false);
                }
                return;

            case HeldDirection.Up:
            case HeldDirection.Forward:
                bool up = pendingDirection == HeldDirection.Up;
                if (!attackHeld)
                {
                    groundAttackPending = false;
                    PlayMove(up ? SmashMove.UpTilt : SmashMove.ForwardTilt);
                }
                else if (since >= smashHoldTime)
                {
                    groundAttackPending = false;
                    chargingMove = up ? SmashMove.UpSmashCharge : SmashMove.ForwardSmashCharge;
                    chargeStartTime = Time.time;
                    PlayMove(chargingMove, false);
                }
                return;
        }
    }

    private HeldDirection ReadHeldDirection()
    {
        // Up and down win over left and right, like a Smash control stick read on a keyboard.
        if (moveInput.y > 0.5f) return HeldDirection.Up;
        if (moveInput.y < -0.5f) return HeldDirection.Down;
        if (Mathf.Abs(moveInput.x) >= 0.5f) return HeldDirection.Forward;
        return HeldDirection.Neutral;
    }

    // In the first or second jab (the third ends the combo).
    public bool IsInJabChain => smashMovesetReady && isAttacking
        && (currentMove == SmashMove.Jab1 || currentMove == SmashMove.Jab2);

    private void StartJab()
    {
        int step = (jabStep > 0 && jabStep < 3 && Time.time <= jabChainUntil) ? jabStep + 1 : 1;
        jabStep = step;
        SmashMove move = step == 1 ? SmashMove.Jab1 : step == 2 ? SmashMove.Jab2 : SmashMove.Jab3;
        PlayMove(move);
        float length = step == 3 ? 0.4f : 0.25f;
        jabChainUntil = step == 3 ? -1f : Time.time + length + jabChainWindow;
        if (step == 3) jabStep = 0;
    }

    private void ReleaseSmashAttack(float heldTime)
    {
        float charge = smashMaxCharge > 0f ? Mathf.Clamp01(heldTime / smashMaxCharge) : 0f;
        float multiplier = 1f + Mathf.Max(0f, smashChargeBonus) * charge;
        bool up = chargingMove == SmashMove.UpSmashCharge;
        bool down = chargingMove == SmashMove.DownSmashCharge;
        AttackKnockback b = down ? downSmashFrontKnockback : up ? upSmashKnockback : forwardSmashKnockback;
        chargedSmashKnockback = new AttackKnockback(b.launchAngle, b.baseKnockback * multiplier,
            b.knockbackGrowth, b.damageMultiplier * multiplier);
        if (down)
        {
            AttackKnockback back = downSmashBackKnockback;
            chargedDownSmashBack = new AttackKnockback(back.launchAngle, back.baseKnockback * multiplier, back.knockbackGrowth, 1f);
            downSmashBackScale = multiplier;
            downSmashBackDone = false;
        }
        chargingMove = SmashMove.None;
        PlayMove(down ? SmashMove.DownSmash : up ? SmashMove.UpSmash : SmashMove.ForwardSmash);
    }

    private void StartAerial()
    {
        int facing = FacingDirection;
        SmashMove move;
        if (moveInput.y > 0.5f) move = SmashMove.UpAir;
        else if (moveInput.y < -0.5f) move = SmashMove.DownAir;
        else if (moveInput.x * facing >= 0.5f) move = SmashMove.ForwardAir;
        else if (moveInput.x * facing <= -0.5f) move = SmashMove.BackAir;
        else move = SmashMove.NeutralAir;
        PlayMove(move);
    }

    // The CPU's kick: forward tilt on the ground, forward air in the air.
    private void SmashKick()
    {
        if (isDead || animator == null || isKnockbackControlLocked || isHelpless) return;
        if (isAttacking || isDodging || isHurt || isLanding || groundAttackPending || chargingMove != SmashMove.None) return;
        PlayMove(isGrounded ? SmashMove.ForwardTilt : SmashMove.ForwardAir);
    }

    // ---- Special button ----

    private void SmashSpecialInput()
    {
        if (isDead || animator == null || isKnockbackControlLocked) return;
        if (isHelpless) { queuedAttack = QueuedAttackType.None; return; }

        bool up = moveInput.y > 0.5f;
        if (jumpSquatEndTime > 0f)
        {
            // Jump and Special together on the ground: up special.
            jumpSquatEndTime = -1f;
            up = true;
        }

        if (groundAttackPending || chargingMove != SmashMove.None) return;

        // A fighter's own special is going (Joker steering his rocket, Red Hood's gun):
        // the press belongs to it.
        if (ownSpecialActive)
        {
            OwnSpecialPressedAgain();
            return;
        }

        if (isAttacking || isDodging || isHurt || isLanding)
        {
            queuedAttack = QueuedAttackType.Attack2;
            return;
        }

        if (up)
        {
            if (DoOwnSpecial(SpecialSlot.Up)) return;
            StartUpSpecial();
            return;
        }

        if (Mathf.Abs(moveInput.x) >= 0.5f)
        {
            FaceDirection(moveInput.x > 0f ? 1 : -1);
            if (DoOwnSpecial(SpecialSlot.Side)) return;
            StartSideSpecial();
            return;
        }

        if (moveInput.y < -0.5f)
        {
            if (DoOwnSpecial(SpecialSlot.Down)) return;
            StartDownSpecial();
            return;
        }

        // Neutral: the batarang (or the fighter's own neutral special).
        if (DoOwnSpecial(SpecialSlot.Neutral)) return;
        if (IsRangedReady) ExecuteRangedAttack(FacingDirection);
    }

    private void StartSideSpecial()
    {
        PlayMove(SmashMove.SideSpecial);

        if (!isGrounded && !sideSpecialAirUsed && rb != null)
        {
            sideSpecialAirUsed = true;
            // A fast fall would pin the fall speed and cancel the little hop.
            fastFalling = false;
            Vector3 v = rb.linearVelocity;
            v.y = Mathf.Max(v.y, sideSpecialAirHop);
            rb.linearVelocity = v;
        }
    }

    private void StartUpSpecial()
    {
        // A fast fall would keep forcing the fighter down at full speed and turn
        // the rise into a dive (the only reset was landing or a jump).
        fastFalling = false;
        isHelpless = true;
        isGrounded = false;
        noGroundSince = -1f;
        jumpsRemaining = 0;
        animator.SetBool(PARAM_NEEDS_LANDING, false);
        PlayMove(SmashMove.UpSpecial);

        if (rb != null)
        {
            Vector3 v = rb.linearVelocity;
            v.y = upSpecialRiseSpeed;
            rb.linearVelocity = v;
        }
    }

    // Down special: starts charging the sonic blaster while Special stays held.
    private void StartDownSpecial()
    {
        chargingMove = SmashMove.DownSpecialCharge;
        chargeStartTime = Time.time;
        PlayMove(SmashMove.DownSpecialCharge, false);
    }

    private void ReleaseSonicBlaster(float heldTime)
    {
        sonicCharge = sonicMaxCharge > 0f ? Mathf.Clamp01(heldTime / sonicMaxCharge) : 0f;
        chargingMove = SmashMove.None;
        PlayMove(SmashMove.DownSpecial);
    }

    // Animation event of the DownSpecial clip: the sound wave leaves from Batman's hands.
    public void FireSonicPush()
    {
        // Only from the down special itself: an interrupted clip's event could
        // still fire the wave while Batman was flinching or held.
        if (isDead || isKnockbackControlLocked || isHurt || grabbedBy != null || isDizzy) return;
        if (currentMove != SmashMove.DownSpecial) return;

        int facing = FacingDirection;
        Vector3 origin = transform.position + Vector3.up * 1.6f + Vector3.right * facing * 0.9f;
        AttackKnockback push = new AttackKnockback(sonicLaunchAngle, Mathf.Lerp(sonicMinPush, sonicMaxPush, sonicCharge), 0f, 1f);
        float range = Mathf.Lerp(sonicRange.x, sonicRange.y, sonicCharge);
        float endSize = Mathf.Lerp(sonicSize.x, sonicSize.y, 0.5f + 0.5f * sonicCharge);
        SonicWave.Spawn(this, origin, facing, sonicSpeed, range, sonicSize.x, endSize, sonicDamage, push, sonicColor);
    }

    // Shows the growing ring while the down special charges, and removes it otherwise.
    private void UpdateSonicChargeRing()
    {
        bool charging = chargingMove == SmashMove.DownSpecialCharge && !isDead;
        if (!charging)
        {
            if (sonicChargeRing != null)
            {
                Destroy(sonicChargeRing.gameObject);
                sonicChargeRing = null;
            }
            return;
        }

        if (sonicChargeRing == null) sonicChargeRing = SonicChargeRing.Create(this, sonicColor, sonicSize.x);
        float held = Time.time - chargeStartTime;
        sonicChargeRing.SetCharge(sonicMaxCharge > 0f ? held / sonicMaxCharge : 1f);
    }

    // Animation event of Batman's attack clips: a short streak follows the fist or foot
    // (hitbox name in the event's string) and a small pop shows where the hit lands.
    public void Swoosh(string limbName)
    {
        if (suppressAnimationHitboxes || hitboxes == null) return;
        foreach (Hitbox hb in hitboxes)
        {
            if (hb == null || hb.gameObject.name != limbName) continue;
            LimbTrail.For(hb, swooshColor).Show(swooshTime, swooshPopDelay);
        }
    }

    // ---- Playing a move ----

    private void PlayMove(SmashMove move, bool playSound = true)
    {
        int state = GetMoveState(move);
        if (state == 0) return;

        isAttacking = true;
        lastAttackTime = Time.time;
        queuedAttack = QueuedAttackType.None;
        DeactivateAllHitboxes();
        ClearAllTriggers();
        if (move != SmashMove.ForwardSmash && move != SmashMove.UpSmash && move != SmashMove.DownSmash) chargedSmashKnockback = null;

        BeginMove(move);
        animator.SetBool(PARAM_IS_GROUNDED, isGrounded);
        animator.CrossFadeInFixedTime(state, MOVE_CROSSFADE, 0, 0f);

        if (playSound)
        {
            if (move == SmashMove.SideSpecial || move == SmashMove.UpSpecial || move == SmashMove.DownSpecial) ReproduceAttack2Clip();
            else ReproduceAttack1Clip();
        }
    }

    private void BeginMove(SmashMove move)
    {
        currentMove = move;
        currentMoveStartTime = Time.time;
        moveStartGraceUntil = Time.time + MOVE_START_GRACE;
    }

    private static int GetMoveState(SmashMove move)
    {
        switch (move)
        {
            case SmashMove.Jab1: return STATE_JAB1;
            case SmashMove.Jab2: return STATE_JAB2;
            case SmashMove.Jab3: return STATE_JAB3;
            case SmashMove.ForwardTilt: return STATE_FTILT;
            case SmashMove.UpTilt: return STATE_UTILT;
            case SmashMove.DownTilt: return STATE_DTILT;
            case SmashMove.ForwardSmashCharge: return STATE_FSMASH_CHARGE;
            case SmashMove.ForwardSmash: return STATE_FSMASH;
            case SmashMove.UpSmashCharge: return STATE_USMASH_CHARGE;
            case SmashMove.UpSmash: return STATE_USMASH;
            case SmashMove.DashAttack: return STATE_DASH_ATTACK;
            case SmashMove.NeutralAir: return STATE_NAIR;
            case SmashMove.ForwardAir: return STATE_FAIR;
            case SmashMove.BackAir: return STATE_BAIR;
            case SmashMove.UpAir: return STATE_UAIR;
            case SmashMove.DownAir: return STATE_DAIR;
            case SmashMove.SideSpecial: return STATE_SIDE_SPECIAL;
            case SmashMove.UpSpecial: return STATE_UP_SPECIAL;
            case SmashMove.DownSpecialCharge: return STATE_DSPECIAL_CHARGE;
            case SmashMove.DownSpecial: return STATE_DOWN_SPECIAL;
            case SmashMove.DownSmashCharge: return STATE_DSMASH_CHARGE;
            case SmashMove.DownSmash: return STATE_DSMASH;
        }
        return 0;
    }

    private static bool IsMovesetState(int hash)
    {
        return hash == STATE_JAB1 || hash == STATE_JAB2 || hash == STATE_JAB3
            || hash == STATE_FTILT || hash == STATE_UTILT || hash == STATE_DTILT
            || hash == STATE_DSMASH_CHARGE || hash == STATE_DSMASH
            || hash == STATE_FSMASH_CHARGE || hash == STATE_FSMASH
            || hash == STATE_USMASH_CHARGE || hash == STATE_USMASH
            || hash == STATE_NAIR || hash == STATE_FAIR || hash == STATE_BAIR
            || hash == STATE_UAIR || hash == STATE_DAIR
            || hash == STATE_SIDE_SPECIAL || hash == STATE_UP_SPECIAL
            || hash == STATE_DSPECIAL_CHARGE || hash == STATE_DOWN_SPECIAL;
    }

    private bool IsMovesetStateActive()
    {
        if (animator == null) return false;
        if (IsMovesetState(animator.GetCurrentAnimatorStateInfo(0).fullPathHash)) return true;
        return animator.IsInTransition(0) && IsMovesetState(animator.GetNextAnimatorStateInfo(0).fullPathHash);
    }

    // Knockback of a moveset state, or null if the state is not one of them.
    private AttackKnockback GetMovesetKnockback(AnimatorStateInfo info)
    {
        if (!smashMovesetReady) return null;

        int hash = info.fullPathHash;
        if (hash == STATE_JAB1) return jab1Knockback;
        if (hash == STATE_JAB2) return jab2Knockback;
        if (hash == STATE_JAB3) return jab3Knockback;
        if (hash == STATE_DASH_ATTACK) return dashAttackKnockback;
        if (hash == STATE_FTILT) return forwardTiltKnockback;
        if (hash == STATE_UTILT) return upTiltKnockback;
        if (hash == STATE_DTILT) return downTiltKnockback;
        if (hash == STATE_DSMASH) return chargedSmashKnockback ?? downSmashFrontKnockback;
        if (hash == STATE_FSMASH) return chargedSmashKnockback ?? forwardSmashKnockback;
        if (hash == STATE_USMASH) return chargedSmashKnockback ?? upSmashKnockback;
        if (hash == STATE_NAIR) return neutralAirKnockback;
        if (hash == STATE_FAIR) return forwardAirKnockback;
        if (hash == STATE_BAIR) return backAirKnockback;
        if (hash == STATE_UAIR) return upAirKnockback;
        if (hash == STATE_DAIR) return info.normalizedTime >= DOWN_AIR_FINAL_HIT ? downAirFinalKnockback : downAirHitKnockback;
        if (hash == STATE_SIDE_SPECIAL) return sideSpecialKnockback;
        if (hash == STATE_UP_SPECIAL) return info.normalizedTime >= UP_SPECIAL_FINAL_HIT ? upSpecialFinalKnockback : upSpecialHitKnockback;
        return null;
    }

    // ---- Movement while doing moves ----

    // Returns true when the moveset decided the horizontal speed.
    private bool ApplySmashMovesetHorizontal(ref Vector3 vel, float targetX)
    {
        if (!smashMovesetReady) return false;

        if (ApplyOwnHorizontalMotion(ref vel, targetX)) return true;

        if (currentMove == SmashMove.UpSpecial && isAttacking)
        {
            vel.x = targetX * upSpecialDrift;
            return true;
        }

        if (isHelpless && !isGrounded)
        {
            vel.x = targetX * helplessDrift;
            return true;
        }

        // Ground moves are done standing: the fighter stops quickly and doesn't walk.
        if (isGrounded && (isAttacking || groundAttackPending || chargingMove != SmashMove.None))
        {
            vel.x = Mathf.MoveTowards(vel.x, 0f, 60f * Time.fixedDeltaTime);
            return true;
        }

        return false;
    }

    // A spike (forward air) on a fighter standing on the ground bounces it up instead
    // of pushing it into the floor.
    private float AdjustLaunchAngleForGround(float angle)
    {
        if (angle < 0f && isGrounded) return -angle;
        return angle;
    }

    // ---- Being hit while the cape is out ----

    // Returns true if the cape blocked the hit and hurt the attacker instead.
    private bool TryCapeCounter(HitData hit)
    {
        if (!IsReflecting || hit.isProjectile || hit.isCounter) return false;
        if (hit.attacker == null || hit.attacker == this) return false;

        float dx = hit.attacker.transform.position.x - transform.position.x;
        int dir = Mathf.Abs(dx) > 0.01f ? (dx > 0f ? 1 : -1) : FacingDirection;
        hit.attacker.TakeHit(new HitData
        {
            damage = capeCounterDamage,
            attacker = this,
            directionX = dir,
            knockback = capeCounter,
            knockbackMultiplier = 1f,
            attackerFreezes = false,
            isCounter = true
        });
        return true;
    }

    private float GetRehitDelay(HitData hit)
    {
        return hit.isMultiHit ? multiHitRehitDelay : sameAttackerRehitDelay;
    }

    // ---- Resets ----

    private void OnSmashMoveEnded()
    {
        currentMove = SmashMove.None;
    }

    private void OnSmashLanded()
    {
        isHelpless = false;
        sideSpecialAirUsed = false;
        if (smashMovesetReady && IsAerial(currentMove)) DeactivateAllHitboxes();
    }

    private static bool IsAerial(SmashMove move)
    {
        return move == SmashMove.NeutralAir || move == SmashMove.ForwardAir || move == SmashMove.BackAir
            || move == SmashMove.UpAir || move == SmashMove.DownAir;
    }

    // Forgets every move in progress (hit, death, respawn, match end).
    private void CancelSmashMoves(bool clearHelpless)
    {
        CancelOwnSpecial();
        groundAttackPending = false;
        pendingDirection = HeldDirection.None;
        chargingMove = SmashMove.None;
        jumpSquatEndTime = -1f;
        aerialAfterJump = false;
        if (clearHelpless)
        {
            isHelpless = false;
            currentMove = SmashMove.None;
            chargedSmashKnockback = null;
            jabStep = 0;
        }
    }

    // ---- Down smash ----

    // The down smash has its own charge clip (a trembling crouch), so it plays at normal speed.
    private float GetDownSmashChargeSpeed()
    {
        return 1f;
    }

    // The down smash's second hit, behind Batman (Mario's comes 9 frames after the front one).
    private void UpdateDownSmashBackHit()
    {
        if (currentMove != SmashMove.DownSmash || !isAttacking || downSmashBackDone) return;
        if ((Time.time - currentMoveStartTime) * 60f < 12f) return;
        downSmashBackDone = true;
        if (bodyCollider == null) return;

        int back = -FacingDirection;
        Bounds me = bodyCollider.bounds;
        float near = me.center.x;
        float far = me.center.x + back * (me.extents.x + 1.4f);
        float minX = Mathf.Min(near, far), maxX = Mathf.Max(near, far);
        Vector3 sweep = new Vector3(me.center.x + back * (me.extents.x + 0.6f), me.min.y + 0.4f, me.center.z);
        SmashFx.HitSpark(sweep, 3f, 0f, new Color(0.25f, 0.25f, 0.3f));

        foreach (Character other in activeCharacters)
        {
            if (other == null || other == this || other.isDead || other.bodyCollider == null) continue;
            Bounds b = other.bodyCollider.bounds;
            if (b.max.x < minX || b.min.x > maxX) continue;
            if (b.min.y > me.min.y + 1.2f || b.max.y < me.min.y) continue;
            other.TakeHit(new HitData
            {
                damage = downSmashBackDamage * downSmashBackScale,
                attacker = this,
                directionX = back,
                knockback = chargedDownSmashBack ?? downSmashBackKnockback,
                knockbackMultiplier = 1f,
                attackerFreezes = true,
                moveId = StaleMoveIds.DownSmashBack,
                moveInstance = CurrentMoveInstance,
                hasHitPoint = true,
                hitPoint = new Vector3((b.center.x + sweep.x) * 0.5f, sweep.y, b.center.z)
            });
        }
    }
}
