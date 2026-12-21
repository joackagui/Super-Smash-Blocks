using UnityEngine;

// Smash Ultimate's defense: the shield bubble and its parry, rolls, spot dodge,
// neutral and directional air dodges, grabs, pummels and throws. Frame numbers are
// Mario's from Ultimate (60 frames = 1 second).
//
// Controls (Player): hold Shield on the ground; Shield + Left/Right = roll,
// Shield + Down = spot dodge, Shield in the air = air dodge (with a direction for a
// directional one). Grab button, or Attack while shielding = grab. While holding
// someone: Attack = pummel, Left/Right/Up/Down = throw.
public partial class Character
{
    private enum DodgeKind { None, Spot, RollForward, RollBack, AirNeutral, AirDirectional }
    private enum GrabPhase { None, Reaching, Holding, Throwing }
    private enum ThrowKind { Forward, Back, Up, Down }

    [Header("Shield (Smash Ultimate)")]
    [Tooltip("Shield health. Smash: 50.")]
    [SerializeField] private float shieldMaxHP = 50f;
    [Tooltip("Shield health lost per second while held. Smash: 0.15 per frame = 9.")]
    [SerializeField] private float shieldDepletePerSecond = 9f;
    [Tooltip("Shield health won back per second while not held. Smash: 0.08 per frame = 4.8.")]
    [SerializeField] private float shieldRegenPerSecond = 4.8f;
    [Tooltip("A hit takes its damage times this off the shield. Smash: 1.19.")]
    [SerializeField] private float shieldDamageMultiplier = 1.19f;
    [Tooltip("Time after letting go of the shield before acting (s). Smash: 11 frames.")]
    [SerializeField] private float shieldDropLag = 0.183f;
    [Tooltip("Letting go of the shield this soon before a hit is a parry (s). Smash: 5 frames.")]
    [SerializeField] private float parryWindow = 0.083f;
    [Tooltip("How long the attacker is frozen after being parried (s).")]
    [SerializeField] private float parryAttackerFreeze = 0.4f;
    [Tooltip("Shield health after a shield break. Smash: 37.5.")]
    [SerializeField] private float shieldBreakResetHP = 37.5f;
    [Tooltip("Dizzy time after a shield break at 0% and at 150% (s). Mashing any button shortens it.")]
    [SerializeField] private Vector2 dizzyTimeRange = new Vector2(4.5f, 2f);
    [Tooltip("Each button press while dizzy or grabbed takes this much off (s).")]
    [SerializeField] private float mashReduction = 0.07f;
    [Tooltip("Shield bubble color for Player 1 and Player 2.")]
    [SerializeField] private Color player1ShieldColor = new Color(0.25f, 0.55f, 1f, 0.45f);
    [SerializeField] private Color player2ShieldColor = new Color(0.3f, 0.9f, 0.4f, 0.45f);

    [Header("Rolls and dodges (Mario's frames)")]
    [Tooltip("How far a roll travels (m).")]
    [SerializeField] private float rollDistance = 3f;
    [Tooltip("Forward roll: total frames, then the first and last invincible frame.")]
    [SerializeField] private Vector3Int forwardRollFrames = new Vector3Int(29, 4, 15);
    [Tooltip("Back roll: total frames, first and last invincible frame.")]
    [SerializeField] private Vector3Int backRollFrames = new Vector3Int(34, 5, 16);
    [Tooltip("Spot dodge: total frames, first and last invincible frame.")]
    [SerializeField] private Vector3Int spotDodgeFrames = new Vector3Int(25, 3, 17);
    [Tooltip("Neutral air dodge: total frames, first and last invincible frame. It keeps the fighter's momentum.")]
    [SerializeField] private Vector3Int neutralAirDodgeFrames = new Vector3Int(52, 3, 29);
    [Tooltip("Directional air dodge: first and last invincible frame (x, y).")]
    [SerializeField] private Vector2Int directionalAirDodgeInvincible = new Vector2Int(3, 21);
    [Tooltip("Directional air dodge total frames going down, diagonally down, sideways, diagonally up and up (Mario).")]
    [SerializeField] private float[] directionalAirDodgeTotals = { 71f, 77f, 87f, 102f, 116f };
    [Tooltip("Speed of the directional air dodge's burst (m/s) and how long the burst lasts (s).")]
    [SerializeField] private Vector2 airDodgeBurst = new Vector2(20f, 0.3f);
    [Tooltip("Landing lag of the neutral air dodge (frames). Smash: 10.")]
    [SerializeField] private float neutralAirDodgeLandingFrames = 10f;
    [Tooltip("Landing lag of the directional air dodge (frames): landing early, landing late. Smash: 19 to 11.")]
    [SerializeField] private Vector2 directionalAirDodgeLandingFrames = new Vector2(19f, 11f);
    [Tooltip("Dodging again and again makes dodges worse, like Smash: up to this many frames less invincibility.")]
    [SerializeField] private int maxDodgeStaleness = 3;

    [Header("Grabs and throws (Mario's frames)")]
    [Tooltip("How far in front the grab reaches (m).")]
    [SerializeField] private float grabRange = 1.3f;
    [Tooltip("Standing grab: total frames, first and last frame it can catch.")]
    [SerializeField] private Vector3Int standingGrabFrames = new Vector3Int(34, 6, 7);
    [Tooltip("Dash grab: total frames, first and last frame it can catch.")]
    [SerializeField] private Vector3Int dashGrabFrames = new Vector3Int(42, 9, 10);
    [Tooltip("How long a grab holds at 0% (s), and how much longer per 1% the held fighter has.")]
    [SerializeField] private Vector2 grabHoldTime = new Vector2(1.5f, 0.017f);
    [Tooltip("Pummel damage (%) and frames between pummels. Mario: 1.3% every 19 frames.")]
    [SerializeField] private Vector2 pummel = new Vector2(1.3f, 19f);
    [Tooltip("Throw damage (%): forward, back, up, down. Mario: 8, 11, 7, 5.")]
    [SerializeField] private Vector4 throwDamage = new Vector4(8f, 11f, 7f, 5f);
    [Tooltip("Frame each throw lets go: forward, back, up, down.")]
    [SerializeField] private Vector4 throwReleaseFrames = new Vector4(13f, 44f, 18f, 18f);
    [SerializeField] private AttackKnockback forwardThrowKnockback = new AttackKnockback(45f, 60f, 55f, 1f);
    [SerializeField] private AttackKnockback backThrowKnockback = new AttackKnockback(45f, 60f, 70f, 1f);
    [SerializeField] private AttackKnockback upThrowKnockback = new AttackKnockback(88f, 70f, 55f, 1f);
    [SerializeField] private AttackKnockback downThrowKnockback = new AttackKnockback(70f, 60f, 40f, 1f);

    // Shield
    private bool shieldHeldInput = false;
    private bool isShielding = false;
    private float shieldHP = 50f;
    private float shieldReleaseTime = -999f;
    private float shieldStunEndTime = -1f;
    private float shieldDropEndTime = -1f;
    private float shieldPushSpeed = 0f;
    private GameObject shieldBubble;
    private Material shieldMaterial;
    private bool isDizzy = false;
    private float dizzyEndTime = -1f;
    private GameObject dizzyStars;
    private bool dizzyWaitingToLand = false;
    private float dizzyDuration = 0f;

    // Dodges
    private DodgeKind smashDodge = DodgeKind.None;
    private float smashDodgeStart = -1f;
    private float smashDodgeEnd = -1f;
    private float dodgeIntangibleFrom = -1f;
    private float dodgeIntangibleUntil = -1f;
    private int rollDirection = 1;
    private Vector2 airDodgeDirection;
    private float airDodgeBurstEnd = -1f;
    private float airDodgeBurstSpeed = 0f;
    private int dodgeStaleness = 0;
    private float lastDodgeTime = -999f;
    private bool prevLeftHeld, prevRightHeld, prevDownHeldDefense;

    // Grabs
    private GrabPhase grabPhase = GrabPhase.None;
    private float grabStartTime = -1f;
    private Vector3Int grabFrames;
    private Character grabbedOpponent;
    private Character grabbedBy;
    private float grabHoldEndTime = -1f;
    private float nextPummelTime = 0f;
    private float throwReleaseTime = -1f;
    private float throwEndTime = -1f;
    private ThrowKind pendingThrow;
    private float grabReleaseLockUntil = -1f;
    private bool suppressAnimationHitboxes = false;
    private int posedState = 0;
    private float posedFreezeAt = -1f;

    private const int STATE_POSE_NONE = 0;

    // ---- Read by other scripts ----

    public bool IsShielding => isShielding;
    public bool IsGrabbed => grabbedBy != null;
    public bool IsDizzy => isDizzy;
    public float ShieldHealth => shieldHP;

    // Player sends whether Shield is held every frame.
    public void SetShieldHeld(bool held)
    {
        shieldHeldInput = held;
    }

    // Any button pressed: shortens being grabbed or dizzy.
    public void MashInput()
    {
        if (grabbedBy != null)
        {
            grabbedBy.grabHoldEndTime -= mashReduction;
            OnHeldMash();
        }
        if (isDizzy) dizzyEndTime -= mashReduction;
    }

    // Fighters that can't act at all right now (held by a grab, or dizzy).
    private bool IsActionLockedByDefense => grabbedBy != null || isDizzy;

    private bool IsInShieldDropLag => Time.time < shieldDropEndTime;

    // ---- Every frame ----

    private void UpdateDefense()
    {
        if (!smashPhysics) return;

        UpdateShield();
        UpdateDizzy();
        UpdateGrab();
        UpdateSmashDodge();
    }

    // ---- Shield ----

    private bool CanRaiseShield()
    {
        return isGrounded && !isDead && !isKnockbackControlLocked && !isAttacking && !isDodging && !isLanding
            && grabPhase == GrabPhase.None && grabbedBy == null && !isDizzy && !isHangingOnLedge && !isClimbingLedge
            && !groundAttackPending && chargingMove == SmashMove.None && !IsInJumpSquat && !matchEndLocked
            && !IsOnRevivalPlatform && Time.time >= shieldDropEndTime && Time.time >= grabReleaseLockUntil;
    }

    private void UpdateShield()
    {
        float dt = Time.deltaTime;

        if (isShielding)
        {
            shieldHP -= shieldDepletePerSecond * dt;
            if (shieldHP <= 0f)
            {
                BreakShield();
                return;
            }

            bool forced = !isGrounded || isDead || isKnockbackControlLocked || grabbedBy != null;
            if (forced) DropShield(false, false);
            else if (!shieldHeldInput && Time.time >= shieldStunEndTime) DropShield(true, true);
        }
        else
        {
            shieldHP = Mathf.Min(shieldMaxHP, shieldHP + shieldRegenPerSecond * dt);
            if (shieldHeldInput && CanRaiseShield()) RaiseShield();
        }

        UpdateShieldBubble();
    }

    private void RaiseShield()
    {
        isShielding = true;
        isWalking = false;
        queuedAttack = QueuedAttackType.None;
        if (animator != null && animator.HasState(0, STATE_IDLE)) animator.CrossFadeInFixedTime(STATE_IDLE, 0.05f, 0, 0f);
    }

    // released = the player let go (starts drop lag and the parry window).
    private void DropShield(bool released, bool withLag)
    {
        if (!isShielding) return;
        isShielding = false;
        if (released) shieldReleaseTime = Time.time;
        if (withLag) shieldDropEndTime = Time.time + shieldDropLag;
    }

    private void BreakShield()
    {
        DropShield(false, false);
        shieldHP = shieldBreakResetHP;
        shieldStunEndTime = -1f;
        isDizzy = true;
        dizzyWaitingToLand = true;
        float t = Mathf.Clamp01(damageReceived / 150f);
        dizzyDuration = Mathf.Lerp(dizzyTimeRange.x, dizzyTimeRange.y, t);
        dizzyEndTime = Time.time + 10f;
        isGrounded = false;
        if (rb != null)
        {
            Vector3 v = rb.linearVelocity;
            v.x = 0f;
            v.y = JumpVelocity(fullHopHeight * 0.6f);
            rb.linearVelocity = v;
            // Broken by a hit, the fighter is frozen in hitlag, which puts back the
            // speed it had before the hit when it ends: give the pop-up to that too,
            // or the fighter never left the floor.
            if (isInHitlag) velocityBeforeHitlag = v;
        }
        SmashFx.ShieldBreak(GetBodyCenter(), GetShieldColor());
        CameraController.ShakeAll(0.25f, 0.3f);
        if (animator != null && animator.HasState(0, STATE_HURT)) animator.CrossFadeInFixedTime(STATE_HURT, 0.05f, 0, 0f);
    }

    private void UpdateDizzy()
    {
        if (!isDizzy) return;

        if (dizzyWaitingToLand && isGrounded)
        {
            dizzyWaitingToLand = false;
            dizzyEndTime = Time.time + dizzyDuration;
        }

        if (dizzyStars == null) dizzyStars = SmashFx.CreateDizzyStars(transform, GetBodyHeight() + 0.3f);

        if (isDead || Time.time >= dizzyEndTime) EndDizzy();
    }

    private void EndDizzy()
    {
        isDizzy = false;
        dizzyWaitingToLand = false;
        if (dizzyStars != null) Destroy(dizzyStars);
        dizzyStars = null;
    }

    private Color GetShieldColor()
    {
        return owner != null && owner.Slot == Player.PlayerSlot.Player2 ? player2ShieldColor : player1ShieldColor;
    }

    private void UpdateShieldBubble()
    {
        if (!isShielding || isDead)
        {
            if (shieldBubble != null && shieldBubble.activeSelf) shieldBubble.SetActive(false);
            return;
        }

        if (shieldBubble == null)
        {
            shieldBubble = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            shieldBubble.name = "Shield";
            Collider c = shieldBubble.GetComponent<Collider>();
            if (c != null) Destroy(c);
            shieldMaterial = SonicWave.MakeLineMaterial();
            Renderer r = shieldBubble.GetComponent<Renderer>();
            if (r != null)
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (shieldMaterial != null) r.sharedMaterial = shieldMaterial;
            }
        }

        if (!shieldBubble.activeSelf) shieldBubble.SetActive(true);

        // Smash: the bubble shrinks as the shield wears down ((HP / 50) x 0.85 + 0.15).
        float fill = Mathf.Clamp01(shieldHP / Mathf.Max(1f, shieldMaxHP));
        float size = GetBodyHeight() * 1.15f * (fill * 0.85f + 0.15f);
        shieldBubble.transform.position = GetBodyCenter();
        shieldBubble.transform.localScale = Vector3.one * size;

        if (shieldMaterial != null)
        {
            Color color = GetShieldColor();
            // Getting low: it turns redder.
            color = Color.Lerp(new Color(1f, 0.2f, 0.15f, color.a), color, fill);
            shieldMaterial.color = color;
        }
    }

    // A hit reached a shielding (or just-released) fighter. Returns true when the
    // shield or a parry took it.
    private bool TryBlockWithShield(HitData hit, float damage)
    {
        if (!smashPhysics) return false;

        bool parry = !isShielding && shieldReleaseTime > 0f && Time.time - shieldReleaseTime <= parryWindow
            && isGrounded && !isKnockbackControlLocked;
        if (parry)
        {
            shieldReleaseTime = -999f;
            shieldDropEndTime = -1f;
            if (hit.attacker != null && hit.attacker != this && hit.attackerFreezes)
            {
                hit.attacker.BeginHitlag(parryAttackerFreeze);
            }
            SmashFx.Parry(GetBodyCenter());
            ReproduceAttack2Clip();
            return true;
        }

        if (!isShielding) return false;

        shieldHP -= damage * shieldDamageMultiplier;

        // Shield stun: damage x 0.8 + 2 frames. Push back: (stun + 1) x 0.09 per frame, at most 1.3.
        int stunFrames = Mathf.FloorToInt(damage * 0.8f + 2f);
        float hitlag = CalculateHitlag(damage) * 0.67f;
        shieldStunEndTime = Time.time + hitlag + stunFrames / 60f;
        float push = Mathf.Min((stunFrames + 1) * 0.09f, 1.3f) * 11.25f;
        shieldPushSpeed = (hit.directionX >= 0 ? 1f : -1f) * push;

        BeginHitlag(hitlag);
        if (hit.attacker != null && hit.attackerFreezes && hit.attacker != this) hit.attacker.BeginHitlag(hitlag);

        SmashFx.ShieldHit(GetBodyCenter(), GetShieldColor(), damage);

        if (shieldHP <= 0f) BreakShield();
        return true;
    }

    // ---- Dodges ----

    private void SmashDodgePressed()
    {
        if (isDead || grabbedBy != null || isDizzy || grabPhase != GrabPhase.None) return;
        if (isKnockbackControlLocked && !TryHitstunCancel(hitstunAirDodgeCancelFrame)) return;

        if (!isGrounded)
        {
            if (isAttacking || isDodging || isHelpless || airDodgeUsed) return;
            StartAirDodge();
        }
        // On the ground the held Shield raises the shield (UpdateShield).
    }

    // Shield + direction on the ground: roll or spot dodge.
    private void TrackDefenseDirections(Vector2 direction)
    {
        bool left = direction.x < -0.5f;
        bool right = direction.x > 0.5f;
        bool down = direction.y < -0.5f;

        if (smashPhysics && isShielding && Time.time >= shieldStunEndTime)
        {
            if (right && !prevRightHeld) StartRoll(1);
            else if (left && !prevLeftHeld) StartRoll(-1);
            else if (down && !prevDownHeldDefense) StartSpotDodge();
        }

        prevLeftHeld = left;
        prevRightHeld = right;
        prevDownHeldDefense = down;
    }

    private float StaleFramesForNextDodge()
    {
        // One level of staleness wears off every 1.5 s without dodging.
        float idle = Time.time - lastDodgeTime;
        int recovered = Mathf.FloorToInt(idle / 1.5f);
        dodgeStaleness = Mathf.Max(0, dodgeStaleness - recovered);
        int stale = Mathf.Min(dodgeStaleness, maxDodgeStaleness);
        dodgeStaleness = Mathf.Min(maxDodgeStaleness, dodgeStaleness + 1);
        lastDodgeTime = Time.time;
        return stale;
    }

    private void BeginSmashDodge(DodgeKind kind, float totalFrames, float intangibleFirst, float intangibleLast)
    {
        float stale = StaleFramesForNextDodge();
        DropShield(false, false);
        smashDodge = kind;
        smashDodgeStart = Time.time;
        smashDodgeEnd = Time.time + totalFrames / 60f;
        dodgeIntangibleFrom = Time.time + (intangibleFirst - 1f + stale) / 60f;
        dodgeIntangibleUntil = Time.time + (intangibleLast - stale / 3f) / 60f;
        isDodging = true;
        isAttacking = false;
        queuedAttack = QueuedAttackType.None;
        DeactivateAllHitboxes();
        ClearAllTriggers();

        bool air = kind == DodgeKind.AirNeutral || kind == DodgeKind.AirDirectional;
        int state = air ? STATE_AIR_DODGE : STATE_GROUND_DODGE;
        if (animator != null && animator.HasState(0, state)) animator.CrossFadeInFixedTime(state, 0.04f, 0, 0f);
    }

    private void StartRoll(int worldDirection)
    {
        bool forward = worldDirection == FacingDirection;
        Vector3Int f = forward ? forwardRollFrames : backRollFrames;
        BeginSmashDodge(forward ? DodgeKind.RollForward : DodgeKind.RollBack, f.x, f.y, f.z);
        rollDirection = worldDirection;
        StartTemporaryCharacterPassThrough(f.x / 60f);
    }

    private void StartSpotDodge()
    {
        Vector3Int f = spotDodgeFrames;
        BeginSmashDodge(DodgeKind.Spot, f.x, f.y, f.z);
    }

    private void StartAirDodge()
    {
        airDodgeUsed = true;
        Vector2 input = new Vector2(moveInput.x, moveInput.y);
        if (input.magnitude < 0.3f)
        {
            Vector3Int f = neutralAirDodgeFrames;
            BeginSmashDodge(DodgeKind.AirNeutral, f.x, f.y, f.z);
            return;
        }

        // Eight directions, like a stick.
        float angle = Mathf.Round(Mathf.Atan2(input.y, input.x) / (Mathf.PI / 4f)) * (Mathf.PI / 4f);
        airDodgeDirection = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

        int index;
        float up = airDodgeDirection.y;
        if (up < -0.9f) index = 0;
        else if (up < -0.3f) index = 1;
        else if (up < 0.3f) index = 2;
        else if (up < 0.9f) index = 3;
        else index = 4;
        float total = directionalAirDodgeTotals != null && directionalAirDodgeTotals.Length > index ? directionalAirDodgeTotals[index] : 87f;

        float staleBefore = Mathf.Min(dodgeStaleness, maxDodgeStaleness);
        BeginSmashDodge(DodgeKind.AirDirectional, total, directionalAirDodgeInvincible.x, directionalAirDodgeInvincible.y);
        airDodgeBurstSpeed = airDodgeBurst.x * (1f - 0.1f * staleBefore);
        airDodgeBurstEnd = Time.time + airDodgeBurst.y;
        fastFalling = false;
        launchVelocity = Vector3.zero;
        StartTemporaryCharacterPassThrough(airDodgeBurst.y);
    }

    private bool IsAirDodgeBurstActive()
    {
        return smashDodge == DodgeKind.AirDirectional && Time.time < airDodgeBurstEnd && !isGrounded;
    }

    // The directional air dodge flies the fighter in its direction, slowing to a stop.
    private void ApplyAirDodgeBurst()
    {
        if (!IsAirDodgeBurstActive() || rb == null) return;
        float t = 1f - Mathf.Clamp01((airDodgeBurstEnd - Time.time) / Mathf.Max(0.01f, airDodgeBurst.y));
        Vector2 v = airDodgeDirection * airDodgeBurstSpeed * (1f - t);
        // Cancel Unity's gravity for this step: the burst decides the speed.
        float unityGravity = -Physics.gravity.y;
        rb.linearVelocity = new Vector3(v.x, v.y + unityGravity * Time.fixedDeltaTime, 0f);
    }

    private bool IsDodgeIntangible()
    {
        return smashDodge != DodgeKind.None && Time.time >= dodgeIntangibleFrom && Time.time < dodgeIntangibleUntil;
    }

    private void UpdateSmashDodge()
    {
        if (smashDodge == DodgeKind.None) return;
        if (Time.time >= smashDodgeEnd) EndSmashDodge();
    }

    private void EndSmashDodge()
    {
        DodgeKind kind = smashDodge;
        smashDodge = DodgeKind.None;
        isDodging = false;
        airDodgeBurstEnd = -1f;
        dodgeIntangibleFrom = dodgeIntangibleUntil = -1f;

        // Smash rolls end turned around.
        if (kind == DodgeKind.RollForward || kind == DodgeKind.RollBack) FaceDirection(-rollDirection);

        // Still holding Shield after a roll or spot dodge: the shield comes back up.
    }

    // Landing during an air dodge: it ends, with its landing lag (seconds).
    private float TakeAirDodgeLandingLag()
    {
        if (smashDodge == DodgeKind.AirNeutral)
        {
            EndSmashDodge();
            return neutralAirDodgeLandingFrames / 60f;
        }
        if (smashDodge == DodgeKind.AirDirectional)
        {
            float progress = Mathf.InverseLerp(smashDodgeStart, smashDodgeEnd, Time.time);
            EndSmashDodge();
            return Mathf.Lerp(directionalAirDodgeLandingFrames.x, directionalAirDodgeLandingFrames.y, progress) / 60f;
        }
        return -1f;
    }

    private bool CanGrabLedgeDuringAirDodge()
    {
        // Smash: ledges can be grabbed from frame 24 of an air dodge.
        bool air = smashDodge == DodgeKind.AirNeutral || smashDodge == DodgeKind.AirDirectional;
        return air && (Time.time - smashDodgeStart) * 60f >= 24f;
    }

    // ---- Movement while defending ----

    private bool IsHeldInPlaceByDefense()
    {
        if (!smashPhysics) return false;
        if (grabbedBy != null || grabPhase != GrabPhase.None || isDizzy) return true;
        if (isShielding || IsInShieldDropLag || Time.time < grabReleaseLockUntil) return isGrounded;
        if (smashDodge == DodgeKind.Spot || smashDodge == DodgeKind.RollForward || smashDodge == DodgeKind.RollBack) return isGrounded;
        return false;
    }

    private float DefenseHorizontalSpeed(float vx)
    {
        float dt = Time.fixedDeltaTime;

        if (smashDodge == DodgeKind.RollForward || smashDodge == DodgeKind.RollBack)
        {
            float duration = Mathf.Max(0.05f, smashDodgeEnd - smashDodgeStart);
            float moving = duration * 0.7f;
            float t = Time.time - smashDodgeStart;
            return t < moving ? rollDirection * rollDistance / moving : Mathf.MoveTowards(vx, 0f, groundTraction * dt);
        }

        if (Mathf.Abs(shieldPushSpeed) > 0.01f)
        {
            float v = shieldPushSpeed;
            shieldPushSpeed = Mathf.MoveTowards(shieldPushSpeed, 0f, groundTraction * dt);
            return v;
        }

        if (!isGrounded) return vx;
        return Mathf.MoveTowards(vx, 0f, groundTraction * dt);
    }

    private bool IsFacingLockedByDefense()
    {
        return smashPhysics && (isShielding || smashDodge != DodgeKind.None || grabPhase != GrabPhase.None
            || grabbedBy != null || isDizzy || IsInShieldDropLag);
    }

    // ---- Input from Character's own handlers ----

    // Jump pressed. Returns true when defense used or blocked it.
    private bool HandleDefenseJumpInput()
    {
        if (!smashPhysics) return false;
        if (grabbedBy != null || isDizzy || grabPhase != GrabPhase.None) return true;
        if (smashDodge != DodgeKind.None || IsInShieldDropLag || Time.time < grabReleaseLockUntil) return true;
        if (isShielding)
        {
            if (Time.time < shieldStunEndTime) return true;
            // Jump out of shield.
            DropShield(false, false);
        }
        return false;
    }

    // Attack pressed. Returns true when defense used or blocked it.
    private bool HandleDefenseAttackInput()
    {
        if (!smashPhysics) return false;
        if (grabbedBy != null || isDizzy) return true;
        if (grabPhase == GrabPhase.Holding)
        {
            TryPummel();
            return true;
        }
        if (grabPhase != GrabPhase.None) return true;
        if (smashDodge != DodgeKind.None || IsInShieldDropLag || Time.time < grabReleaseLockUntil) return true;
        if (isShielding)
        {
            // Attack while shielding is a grab, like Smash.
            if (Time.time >= shieldStunEndTime) Grab();
            return true;
        }
        return false;
    }

    // Special pressed. Only the up special comes out of shield.
    private bool HandleDefenseSpecialInput()
    {
        if (!smashPhysics) return false;
        if (grabbedBy != null || isDizzy || grabPhase != GrabPhase.None) return true;
        if (smashDodge != DodgeKind.None || IsInShieldDropLag || Time.time < grabReleaseLockUntil) return true;
        if (isShielding)
        {
            if (Time.time < shieldStunEndTime || moveInput.y <= 0.5f) return true;
            DropShield(false, false);
        }
        return false;
    }

    // ---- Grabs ----

    public void Grab()
    {
        if (!smashPhysics || animator == null) return;
        if (isDead || isKnockbackControlLocked || grabbedBy != null || isDizzy || matchEndLocked) return;
        if (grabPhase != GrabPhase.None || smashDodge != DodgeKind.None || IsInShieldDropLag) return;
        if (isHangingOnLedge || isClimbingLedge) { HandleLedgeActionInput(false); return; }
        if (LeaveRevivalPlatform()) { }
        // Grab only works on the ground. (It used to throw an aerial in the air, which is
        // why the grab key could look like an attack.)
        if (!isGrounded) return;
        if (isAttacking || isLanding || groundAttackPending || chargingMove != SmashMove.None) return;
        if (isShielding && Time.time < shieldStunEndTime) return;

        bool dash = isRunning && Mathf.Abs(rb != null ? rb.linearVelocity.x : 0f) > runSpeed * 0.5f;
        DropShield(false, false);
        CancelSmashMoves(false);
        grabPhase = GrabPhase.Reaching;
        grabFrames = dash ? dashGrabFrames : standingGrabFrames;
        grabStartTime = Time.time;
        isWalking = false;
        queuedAttack = QueuedAttackType.None;
        PlayPose(STATE_IDLE, STATE_IDLE, 0f, 0.06f);
        SetGrabPose(GrabPose.Reach, grabFrames.x / 60f);
    }

    private void UpdateGrab()
    {
        if (grabPhase == GrabPhase.None) return;

        if (isDead || isKnockbackControlLocked)
        {
            ReleaseGrab(false);
            return;
        }

        float frame = (Time.time - grabStartTime) * 60f;

        switch (grabPhase)
        {
            case GrabPhase.Reaching:
                if (frame >= grabFrames.y && frame <= grabFrames.z + 0.99f && TryCatch()) return;
                if (frame >= grabFrames.x) EndGrab();
                break;

            case GrabPhase.Holding:
                if (grabbedOpponent == null || grabbedOpponent.isDead || grabbedOpponent.grabbedBy != this)
                {
                    EndGrab();
                    return;
                }
                if (Time.time >= grabHoldEndTime)
                {
                    ReleaseGrab(true);
                    return;
                }
                if (Time.time - grabStartTime >= 0.12f) ReadThrowDirection();
                break;

            case GrabPhase.Throwing:
                if (throwReleaseTime > 0f && Time.time >= throwReleaseTime) ReleaseThrow();
                if (Time.time >= throwEndTime) EndGrab();
                break;
        }
    }

    private bool TryCatch()
    {
        if (bodyCollider == null) return false;
        Bounds me = bodyCollider.bounds;
        int facing = FacingDirection;
        float near = me.center.x + facing * me.extents.x * 0.3f;
        float far = me.center.x + facing * (me.extents.x + grabRange);
        float minX = Mathf.Min(near, far);
        float maxX = Mathf.Max(near, far);

        foreach (Character other in activeCharacters)
        {
            if (other == null || other == this || other.isDead || other.bodyCollider == null) continue;
            if (other.isInvulnerable || other.IsDodgeIntangible() || other.matchEndLocked) continue;
            if (other.isKnockbackControlLocked || other.isInHitlag || other.onRevivalPlatform) continue;
            if (other.grabbedBy != null || other.isHangingOnLedge || other.isClimbingLedge) continue;

            Bounds b = other.bodyCollider.bounds;
            if (b.max.x < minX || b.min.x > maxX) continue;
            if (Mathf.Abs(b.min.y - me.min.y) > 1.2f) continue;

            Catch(other);
            return true;
        }
        return false;
    }

    private void Catch(Character other)
    {
        grabbedOpponent = other;
        grabPhase = GrabPhase.Holding;
        grabStartTime = Time.time;
        grabHoldEndTime = Time.time + grabHoldTime.x + grabHoldTime.y * other.damageReceived;
        nextPummelTime = Time.time + 0.1f;
        other.BeGrabbed(this);
        SetGrabPose(GrabPose.Hold, 1f);
        ReproduceAttack1Clip();
    }

    private void BeGrabbed(Character grabber)
    {
        grabbedBy = grabber;
        if (grabPhase != GrabPhase.None) EndGrab();
        DropShield(false, false);
        if (smashDodge != DodgeKind.None) EndSmashDodge();
        CancelSmashMoves(true);
        CancelDashAttack();
        CancelRangedRelease();
        CancelLedge();
        genericJumpSquatEnd = -1f;
        isAttacking = false;
        isWalking = false;
        queuedAttack = QueuedAttackType.None;
        DeactivateAllHitboxes();
        launchVelocity = Vector3.zero;
        isKnockbackTrajectoryActive = false;
        if (rb != null)
        {
            rb.useGravity = false;
            rb.linearVelocity = Vector3.zero;
        }
        FaceDirection(-grabber.FacingDirection);
        // Standing pose underneath; CharacterGrabPose leans it back and makes it struggle.
        PlayPose(STATE_IDLE, STATE_HURT, 0f, 0.08f);
        SetGrabPose(GrabPose.Held, 1f);
    }

    // Holds a grabbed fighter in front of the grabber. Returns true while grabbed.
    private bool UpdateGrabbedPhysics()
    {
        if (grabbedBy == null) return false;
        Character g = grabbedBy;
        if (g == null || g.isDead || g.grabbedOpponent != this)
        {
            ReleaseFromGrab(0f);
            return false;
        }

        float halfWidths = (g.bodyCollider != null ? g.bodyCollider.bounds.extents.x : 0.5f)
            + (bodyCollider != null ? bodyCollider.bounds.extents.x : 0.5f);
        Vector3 target = g.rb != null ? g.rb.position : g.transform.position;
        float holdDistance = halfWidths + 0.1f;
        Vector2 throwOffset = g.grabPhase == GrabPhase.Throwing ? g.GetThrowHoldOffset(holdDistance) : Vector2.zero;
        // The held fighter is never lifted now (see below), so an offset toward the
        // thrower only pushed it into the thrower's body (up and forward throws).
        throwOffset.x = Mathf.Max(0f, throwOffset.x);
        target.x += g.FacingDirection * (holdDistance + throwOffset.x);
        // Feet level with the grabber's feet (the fighters' colliders sit at different
        // heights from their pivots): no sinking into the floor and popping back out.
        // The held fighter stays standing for the whole hold and throw, so no lift.
        if (g.bodyCollider != null && bodyCollider != null)
            target.y = rb.position.y + g.bodyCollider.bounds.min.y - bodyCollider.bounds.min.y + 0.01f;
        target.z = fixedZPosition;
        rb.useGravity = false;
        rb.linearVelocity = Vector3.zero;
        rb.MovePosition(Vector3.MoveTowards(rb.position, target, 60f * Time.fixedDeltaTime));
        return true;
    }

    private void TryPummel()
    {
        if (grabbedOpponent == null || Time.time < nextPummelTime) return;
        nextPummelTime = Time.time + pummel.y / 60f;
        grabbedOpponent.ReceivePummel(pummel.x, this);
        SetGrabPose(GrabPose.Pummel, 0.22f);
    }

    private void ReceivePummel(float amount, Character attacker)
    {
        float damage = amount * attacker.TakeStaleMultiplier(StaleMoveIds.Pummel, Time.time);
        damageReceived += damage;
        ReproduceHurtClip();
        FlashRed();
        SmashFx.HitSpark(GetBodyCenter(), damage, 10f, Color.white);
        float hitlag = CalculateHitlag(damage);
        BeginHitlag(hitlag);
        attacker.BeginHitlag(hitlag);
    }

    private void ReadThrowDirection()
    {
        if (grabbedOpponent == null) return;
        float x = moveInput.x * FacingDirection;
        if (moveInput.y > 0.5f) StartThrow(ThrowKind.Up);
        else if (moveInput.y < -0.5f) StartThrow(ThrowKind.Down);
        else if (x > 0.5f) StartThrow(ThrowKind.Forward);
        else if (x < -0.5f) StartThrow(ThrowKind.Back);
    }

    private void StartThrow(ThrowKind kind)
    {
        pendingThrow = kind;
        grabPhase = GrabPhase.Throwing;
        float release = kind == ThrowKind.Forward ? throwReleaseFrames.x
            : kind == ThrowKind.Back ? throwReleaseFrames.y
            : kind == ThrowKind.Up ? throwReleaseFrames.z : throwReleaseFrames.w;
        throwReleaseTime = Time.time + release / 60f;
        throwEndTime = throwReleaseTime + 14f / 60f;

        // Throws are posed in CharacterGrabPose on top of the held Idle pose.
        GrabPose pose = kind == ThrowKind.Forward ? GrabPose.ThrowForward
            : kind == ThrowKind.Back ? GrabPose.ThrowBack
            : kind == ThrowKind.Up ? GrabPose.ThrowUp : GrabPose.ThrowDown;
        SetGrabPose(pose, throwEndTime - Time.time, throwReleaseTime - Time.time);
        ReproduceAttack2Clip();
    }

    private void ReleaseThrow()
    {
        throwReleaseTime = -1f;
        Character victim = grabbedOpponent;
        grabbedOpponent = null;
        if (victim == null || victim.grabbedBy != this) return;

        int facing = FacingDirection;
        int dir = facing;
        AttackKnockback kb;
        float damage;
        switch (pendingThrow)
        {
            case ThrowKind.Back:
                dir = -facing;
                kb = backThrowKnockback;
                damage = throwDamage.y;
                // The back throw ends facing the way the fighter was thrown.
                FaceDirection(-facing);
                // MoveRotation only lands on the next physics step: turn the model
                // now too, or it shows the old facing for a frame at the release.
                transform.rotation = desiredRotation;
                break;
            case ThrowKind.Up:
                kb = upThrowKnockback;
                damage = throwDamage.z;
                break;
            case ThrowKind.Down:
                kb = downThrowKnockback;
                damage = throwDamage.w;
                break;
            default:
                kb = forwardThrowKnockback;
                damage = throwDamage.x;
                break;
        }

        // The victim goes behind for the back throw.
        if (pendingThrow == ThrowKind.Back && victim.rb != null && rb != null)
        {
            Vector3 p = victim.rb.position;
            // Far enough that the push boxes don't overlap.
            p.x = rb.position.x - facing * Mathf.Max(0.9f, pushBoxHalfWidth + victim.pushBoxHalfWidth + 0.05f);
            victim.rb.position = p;
            victim.pushBoxSides[this] = -facing; // it's behind now, so it isn't pushed back through
        }

        victim.ReleaseFromGrab(0f);
        victim.TakeHit(new HitData
        {
            damage = damage,
            attacker = this,
            directionX = dir,
            knockback = kb,
            knockbackMultiplier = 1f,
            attackerFreezes = false,
            isThrow = true,
            moveId = StaleMoveIds.Throw + (int)pendingThrow,
            moveInstance = Time.time,
            hasHitPoint = false
        });
    }

    // The grab ran out (or the grabber was hit): both are pushed apart.
    private void ReleaseGrab(bool pushApart)
    {
        Character victim = grabbedOpponent;
        grabbedOpponent = null;
        if (victim != null && victim.grabbedBy == this)
        {
            victim.ReleaseFromGrab(pushApart ? FacingDirection * 6f : 0f);
            if (pushApart) victim.grabReleaseLockUntil = Time.time + 0.3f;
        }
        if (pushApart && rb != null)
        {
            Vector3 v = rb.linearVelocity;
            v.x = -FacingDirection * 4f;
            rb.linearVelocity = v;
            grabReleaseLockUntil = Time.time + 0.3f;
        }
        EndGrab();
    }

    private void ReleaseFromGrab(float pushX)
    {
        grabbedBy = null;
        ClearGrabPose();
        if (rb != null && !isDead)
        {
            rb.useGravity = true;
            Vector3 v = rb.linearVelocity;
            v.x = pushX;
            rb.linearVelocity = v;
        }
        StopPose();
    }

    private void EndGrab()
    {
        Character victim = grabbedOpponent;
        grabbedOpponent = null;
        if (victim != null && victim.grabbedBy == this) victim.ReleaseFromGrab(0f);
        grabPhase = GrabPhase.None;
        throwReleaseTime = -1f;
        ClearGrabPose();
        StopPose();
    }

    // ---- Held animator pose under the grab poses (hitboxes off) ----

    // Plays the first state the animator has; freezeAt >= 0 holds the pose at that point of the clip.
    private void PlayPose(int state, int fallbackState, float freezeAt, float crossfade)
    {
        if (animator == null) return;
        int use = animator.HasState(0, state) ? state : (animator.HasState(0, fallbackState) ? fallbackState : 0);
        suppressAnimationHitboxes = true;
        DeactivateAllHitboxes();
        posedState = use;
        posedFreezeAt = freezeAt;
        if (use == 0) return;
        ClearAllTriggers();
        animator.CrossFadeInFixedTime(use, crossfade, 0, 0f);
    }

    private void StopPose()
    {
        bool was = posedState != STATE_POSE_NONE || suppressAnimationHitboxes;
        posedState = STATE_POSE_NONE;
        posedFreezeAt = -1f;
        suppressAnimationHitboxes = false;
        if (!was || animator == null || isDead) return;
        int idle = isGrounded ? STATE_IDLE : STATE_MID_AIR;
        if (animator.HasState(0, idle)) animator.CrossFadeInFixedTime(idle, 0.08f, 0, 0f);
    }

    // Animator speed for a held pose: frozen once it reaches its point (0), or null when not posing.
    private float? GetPoseAnimatorSpeed()
    {
        if (posedState == STATE_POSE_NONE || animator == null) return null;
        if (posedFreezeAt < 0f) return 1f;
        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
        if (info.fullPathHash != posedState) return 1f;
        return info.normalizedTime >= posedFreezeAt ? 0f : 1f;
    }

    // ---- Resets ----

    private void ResetDefenseState()
    {
        if (grabPhase != GrabPhase.None) ReleaseGrab(false);
        if (grabbedBy != null) ReleaseFromGrab(0f);
        ClearGrabPose();
        isShielding = false;
        shieldStunEndTime = -1f;
        shieldDropEndTime = -1f;
        shieldPushSpeed = 0f;
        shieldReleaseTime = -999f;
        if (isDizzy) EndDizzy();
        smashDodge = DodgeKind.None;
        dodgeIntangibleFrom = dodgeIntangibleUntil = -1f;
        airDodgeBurstEnd = -1f;
        grabReleaseLockUntil = -1f;
        UpdateShieldBubble();
    }

    // Being hit: shield, dodges and grabs end.
    private void OnDefenseHit()
    {
        if (grabPhase != GrabPhase.None) ReleaseGrab(false);
        if (grabbedBy != null)
        {
            Character g = grabbedBy;
            ReleaseFromGrab(0f);
            if (g != null && g.grabbedOpponent == this) g.EndGrab();
        }
        DropShield(false, false);
        if (smashDodge != DodgeKind.None) EndSmashDodge();
        if (isDizzy) EndDizzy();
    }

    private Vector3 GetBodyCenter()
    {
        if (bodyCollider != null) return bodyCollider.bounds.center;
        return transform.position + Vector3.up * 1.6f;
    }

    private float GetBodyHeight()
    {
        if (bodyCollider != null) return bodyCollider.bounds.size.y;
        return 3.2f;
    }
}
