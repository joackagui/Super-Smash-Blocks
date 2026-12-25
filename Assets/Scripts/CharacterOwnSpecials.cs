using System.Collections.Generic;
using UnityEngine;

// Special moves a fighter writes for itself instead of Batman's (batarang, cape,
// uppercut, sonic blaster). Joker uses Snake's specials and Red Hood uses
// Persona 5 Joker's; see Joker.cs and RedHood.cs.
//
// A fighter overrides DoOwnSpecial and returns true for each special it does
// itself. While one of its moves is going (BeginOwnSpecial ... EndOwnSpecial):
//   - the fighter counts as attacking, so walking, jumping and other attacks wait;
//   - UpdateOwnSpecial runs every frame and OwnSpecialPressedAgain on each Special press;
//   - SetOwnMotion can hold the fighter still, slow its fall or carry it up;
//   - a hit, a KO, a respawn, a ledge grab or the end of the match cuts the move
//     short and calls OnOwnSpecialCancelled.
// InterceptOwnHit and InterceptOwnProjectile let a guard or counter take hits,
// and OnDamageTaken lets a fighter fill a gauge.
public partial class Character
{
    protected enum SpecialSlot { Neutral, Side, Up, Down }

    // Which animation an own special shows (the fighters share Batman's skeleton):
    //   Throw = the fighter's own throw/shot clip (RangedAttack),
    //   Hold  = Batman's charge pose, hands forward (held still until the move ends),
    //   Rise  = the in-air pose.
    protected enum SpecialPose { Throw, Hold, Rise }

    private bool ownSpecialActive = false;
    private bool ownSpecialCatchesLedge = false;
    private float ownMotionUntil = -1f;
    private bool ownMotionSetsVertical = false;
    private float ownMotionVerticalSpeed = 0f;
    private bool ownMotionSetsHorizontal = false;
    private float ownMotionHorizontalSpeed = 0f;
    private float ownMotionDrift = 1f;

    // ---- What a fighter can override ----

    // Return true when this fighter does its own move for the special (Batman's is skipped).
    protected virtual bool DoOwnSpecial(SpecialSlot slot) { return false; }

    // Every frame while an own special is going.
    protected virtual void UpdateOwnSpecial() { }

    // Special pressed again while an own special is going (another shot, cancel...).
    protected virtual void OwnSpecialPressedAgain() { }

    // The move was cut short (hit, KO, respawn, ledge grab, match end).
    protected virtual void OnOwnSpecialCancelled() { }

    // A hit is about to land. Return true to stop it (a guard or counter took it).
    protected virtual bool InterceptOwnHit(HitData hit) { return false; }

    // A projectile touches the fighter. Return true when the fighter dealt with it
    // (absorbed or sent back); call Projectile.Absorb() to remove it.
    protected virtual bool InterceptOwnProjectile(Projectile projectile) { return false; }

    // After the fighter took damage from a hit (not shielded).
    protected virtual void OnDamageTaken(float damage) { }

    // Every frame, whether or not an own special is going (gauges, timers, resets on landing).
    protected virtual void UpdateOwnFighter() { }

    // ---- Helpers for the fighters ----

    protected bool OwnSpecialActive => ownSpecialActive;
    protected bool IsOnGround => isGrounded;
    protected bool IsSpecialHeld => specialHeld;
    protected bool IsAttackHeld => attackHeld;
    protected Vector2 StickInput => moveInput;
    protected Rigidbody Body => rb;
    protected static IReadOnlyList<Character> Fighters => activeCharacters;
    public static IReadOnlyList<Character> AllFighters => activeCharacters;
    // Attack was pressed during the own special (it waits for the move to end).
    protected bool AttackQueued => queuedAttack == QueuedAttackType.Attack1;
    protected bool IsHurtNow => isHurt || isKnockbackControlLocked || isInHitlag;

    // ---- Read by the CPU's AI ----

    // One of the fighter's own specials is going (Joker's rocket, Red Hood's guard...).
    public bool IsDoingOwnSpecial => ownSpecialActive;

    public bool IsGrounded => isGrounded;

    // Nothing is going on that would make a Special press wait in the queue: the CPU
    // only presses Special when the move starts on that very frame.
    public bool IsFreeForSpecial =>
        !isDead && !matchEndLocked && !isKnockbackControlLocked && !isAttacking && !isDodging
        && !isHurt && !isLanding && !isHelpless && !ownSpecialActive && !groundAttackPending
        && chargingMove == SmashMove.None && !isHangingOnLedge && !isClimbingLedge;

    public Bounds BodyBounds
    {
        get
        {
            if (bodyCollider != null && bodyCollider.enabled) return bodyCollider.bounds;
            return new Bounds(transform.position + Vector3.up, new Vector3(0.8f, 2f, 0.8f));
        }
    }

    // Starts an own special: the fighter is busy until EndOwnSpecial.
    protected void BeginOwnSpecial(SpecialPose pose, bool catchesLedge = false)
    {
        ownSpecialActive = true;
        ownSpecialCatchesLedge = catchesLedge;
        isAttacking = true;
        lastAttackTime = Time.time;
        queuedAttack = QueuedAttackType.None;
        moveStartGraceUntil = Time.time + MOVE_START_GRACE;
        DeactivateAllHitboxes();
        ClearAllTriggers();
        ShowOwnSpecialPose(pose);
    }

    // Switches the pose in the middle of an own special (hold the grenade, then throw it).
    protected void ShowOwnSpecialPose(SpecialPose pose)
    {
        if (animator == null) return;
        animator.SetBool(PARAM_IS_GROUNDED, isGrounded);
        switch (pose)
        {
            case SpecialPose.Throw:
                // Played from the start each time, so a second shot shows a second throw.
                int throwState = isGrounded ? STATE_RANGED_ATTACK_GROUND : STATE_RANGED_ATTACK_AIR;
                if (animator.HasState(0, throwState)) animator.CrossFadeInFixedTime(throwState, 0.04f, 0, 0f);
                break;
            case SpecialPose.Hold:
                if (animator.HasState(0, STATE_DSPECIAL_CHARGE)) animator.CrossFadeInFixedTime(STATE_DSPECIAL_CHARGE, 0.06f, 0, 0f);
                break;
            case SpecialPose.Rise:
                if (animator.HasState(0, STATE_MID_AIR)) animator.CrossFadeInFixedTime(STATE_MID_AIR, 0.08f, 0, 0f);
                break;
        }
    }

    // Ends the own special normally. Helpless = falls without jumps or attacks until it lands.
    protected void EndOwnSpecial(bool helpless = false)
    {
        if (!ownSpecialActive) return;
        ownSpecialActive = false;
        ownSpecialCatchesLedge = false;
        ClearOwnMotion();
        isAttacking = false;
        moveStartGraceUntil = -1f;

        if (helpless && !isGrounded)
        {
            FallHelpless();
        }
        else if (animator != null)
        {
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            // The throw clip goes back to idle by itself; the held pose doesn't.
            if (state.fullPathHash == STATE_DSPECIAL_CHARGE || state.fullPathHash == STATE_MID_AIR)
            {
                int next = isGrounded ? STATE_IDLE : STATE_MID_AIR;
                if (animator.HasState(0, next)) animator.CrossFadeInFixedTime(next, 0.1f, 0, 0f);
            }
        }
        ProcessQueuedAttack();
    }

    // Falls helpless, like after Batman's up special.
    protected void FallHelpless()
    {
        if (isGrounded) return;
        isHelpless = true;
        jumpsRemaining = 0;
        if (animator != null && animator.HasState(0, STATE_HELPLESS_FALL))
        {
            animator.CrossFadeInFixedTime(STATE_HELPLESS_FALL, 0.1f, 0, 0f);
        }
    }

    // Helpless without changing the animation (an air attack out of Joker's balloons plays on).
    protected void MarkHelpless()
    {
        if (isGrounded) return;
        isHelpless = true;
        jumpsRemaining = 0;
    }

    // Starts an air attack now (the one the stick points to), as if Attack was pressed.
    protected void DoAerialNow()
    {
        if (isGrounded || !smashMovesetReady) return;
        StartAerial();
    }

    // Sets how the fighter moves during the own special, for the given seconds:
    //   verticalSpeed = null keeps normal gravity, a value holds that speed (m/s, up > 0);
    //   drift = how much of the stick's left/right steering is kept (0 = stands still).
    protected void SetOwnMotion(float? verticalSpeed, float drift, float seconds)
    {
        ownMotionUntil = Time.time + Mathf.Max(0f, seconds);
        ownMotionSetsVertical = verticalSpeed.HasValue;
        ownMotionVerticalSpeed = verticalSpeed ?? 0f;
        ownMotionSetsHorizontal = false;
        ownMotionDrift = Mathf.Clamp01(drift);

        if (ownMotionSetsVertical && ownMotionVerticalSpeed > 0f)
        {
            // Leaves the ground (like Batman's up special).
            fastFalling = false;
            isGrounded = false;
            noGroundSince = -1f;
            if (animator != null) animator.SetBool(PARAM_NEEDS_LANDING, false);
            if (rb != null)
            {
                Vector3 v = rb.linearVelocity;
                v.y = ownMotionVerticalSpeed;
                rb.linearVelocity = v;
            }
        }
    }

    protected void ClearOwnMotion()
    {
        ownMotionUntil = -1f;
        ownMotionSetsVertical = false;
        ownMotionSetsHorizontal = false;
    }

    // Moves the fighter at this exact speed for the given seconds (the grapnel reeling Red Hood in).
    protected void SetOwnVelocity(Vector3 velocity, float seconds)
    {
        SetOwnMotion(velocity.y, 0f, seconds);
        ownMotionSetsHorizontal = true;
        ownMotionHorizontalSpeed = velocity.x;
        if (rb != null)
        {
            Vector3 v = rb.linearVelocity;
            v.x = velocity.x;
            v.y = velocity.y;
            rb.linearVelocity = v;
        }
    }

    // Sets the fighter's speed straight away (the grapnel reeling Red Hood in).
    protected void SetBodyVelocity(Vector3 velocity)
    {
        if (rb == null) return;
        velocity.z = 0f;
        rb.linearVelocity = velocity;
        if (velocity.y > 0f)
        {
            isGrounded = false;
            noGroundSince = -1f;
            fastFalling = false;
        }
    }

    protected void SpendAirJumps()
    {
        jumpsRemaining = 0;
    }

    protected void TurnTo(int direction)
    {
        FaceDirection(direction >= 0 ? 1 : -1);
    }

    protected void MakeInvincibleFor(float seconds)
    {
        StartTimedInvulnerability(seconds);
    }

    protected void PlaySpecialSound()
    {
        ReproduceAttack2Clip();
    }

    // Hits another fighter from one of this fighter's own specials.
    protected bool HitOther(Character target, float damage, AttackKnockback knockback, int directionX,
                            bool projectile, bool attackerFreezes = false, int moveInstance = 0)
    {
        if (target == null || target == this || target.isDead) return false;
        Bounds b = target.BodyBounds;
        return target.TakeHit(new HitData
        {
            damage = damage,
            attacker = this,
            directionX = directionX >= 0 ? 1 : -1,
            knockback = knockback,
            knockbackMultiplier = 1f,
            attackerFreezes = attackerFreezes,
            isProjectile = projectile,
            moveId = StaleMoveIds.Projectile,
            moveInstance = moveInstance != 0 ? moveInstance : Time.frameCount,
            hasHitPoint = true,
            hitPoint = b.center
        });
    }

    // Hits this fighter with its own move (a grenade held too long, its own C4).
    public bool TakeSelfHit(float damage, AttackKnockback knockback, int directionX)
    {
        return TakeHit(new HitData
        {
            damage = damage,
            attacker = null,
            directionX = directionX >= 0 ? 1 : -1,
            knockback = knockback,
            knockbackMultiplier = 1f,
            attackerFreezes = false,
            isProjectile = true,
            moveInstance = Time.frameCount,
            hasHitPoint = true,
            hitPoint = BodyBounds.center
        });
    }

    // Damage without a launch or a flinch: Red Hood's gas, and hits his guard soaked up.
    public void TakeQuietDamage(float damage)
    {
        // A dodge's invincible frames dodge the gas too.
        if (isDead || matchEndLocked || isInvulnerable || onRevivalPlatform || damage <= 0f || IsDodgeIntangible()) return;
        damageReceived += damage;
        FlashRed();
        OnDamageTaken(damage);
    }

    // The nearest stage edge in reach (for Red Hood's grapnel): the edge's top corner
    // and which side of the stage it is on (+1 right). Only edges above the feet count.
    protected bool TryFindLedgeInReach(float reach, out Vector2 point, out int side)
    {
        point = Vector2.zero;
        side = 0;
        RefreshStageLedges();
        Bounds b = BodyBounds;
        float best = reach;
        bool found = false;
        for (int i = 0; i < stageLedges.Count; i++)
        {
            Ledge ledge = stageLedges[i];
            if (ledge.owner == null) continue;
            if (ledge.point.y < b.min.y - 0.2f) continue;
            // Outside the stage or just under the edge, not standing over the stage.
            float outward = (b.center.x - ledge.point.x) * ledge.side;
            if (outward < -b.extents.x) continue;
            float d = Vector2.Distance(new Vector2(b.center.x, b.max.y), ledge.point);
            if (d > best) continue;
            best = d;
            point = ledge.point;
            side = ledge.side;
            found = true;
        }
        return found;
    }

    // ---- Hooks called by the rest of Character ----

    // Called by CancelSmashMoves: anything that stops a move stops an own special too.
    private void CancelOwnSpecial()
    {
        if (!ownSpecialActive) return;
        ownSpecialActive = false;
        ownSpecialCatchesLedge = false;
        ClearOwnMotion();
        OnOwnSpecialCancelled();
    }

    private bool IsOwnMotionActive => ownSpecialActive && Time.time < ownMotionUntil;

    // Called first thing in ApplyFallGravity. Returns true when the own special set the fall.
    private bool ApplyOwnVerticalMotion()
    {
        if (!IsOwnMotionActive || rb == null || isKnockbackControlLocked) return false;
        if (!ownMotionSetsVertical)
        {
            return false;
        }
        if (isGrounded && ownMotionVerticalSpeed <= 0f) return false;
        Vector3 v = rb.linearVelocity;
        // The physics step still adds Unity's own gravity afterwards: added back here
        // so the speed really is the one asked for.
        v.y = ownMotionVerticalSpeed + (rb.useGravity ? -Physics.gravity.y * Time.fixedDeltaTime : 0f);
        rb.linearVelocity = v;
        return true;
    }

    // Called first in ApplySmashMovesetHorizontal. Returns true when the own special set the speed.
    private bool ApplyOwnHorizontalMotion(ref Vector3 vel, float targetX)
    {
        if (!IsOwnMotionActive) return false;
        if (ownMotionSetsHorizontal)
        {
            vel.x = ownMotionHorizontalSpeed;
        }
        else if (ownMotionDrift <= 0f)
        {
            vel.x = Mathf.MoveTowards(vel.x, 0f, 60f * Time.fixedDeltaTime);
        }
        else
        {
            vel.x = targetX * ownMotionDrift;
        }
        return true;
    }
}
