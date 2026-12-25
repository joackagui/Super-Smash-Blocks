using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class NavMeshEnemyAI : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private float retargetInterval = 0.12f;
    [SerializeField] private float heartSearchInterval = 0.25f;

    [Header("Chase")]
    [SerializeField] private float attackRange = 2.2f;
    [SerializeField] private float jumpHeightThreshold = 0.85f;
    [SerializeField] private float jumpCooldown = 0.45f;

    [Header("Attacks")]
    [SerializeField] private float attackCooldown = 0.9f;
    [SerializeField] private float specialAttackChance = 0.35f;
    // Seconds the CPU waits after the player comes into reach before its first attack.
    [SerializeField] private float reactionTime = 0.25f;
    // Chance that the CPU lets an attack chance go by (makes easy mode less precise).
    [SerializeField] private float attackSkipChance = 0f;

    [Header("Ranged attack")]
    [Tooltip("Chance, at each check, to throw or shoot when the player is too far to hit.")]
    [SerializeField] private float rangedAttackChance = 0.35f;
    [Tooltip("Seconds between those checks.")]
    [SerializeField] private float rangedCheckInterval = 0.5f;
    [Tooltip("Farthest horizontal distance (meters) to throw or shoot from.")]
    [SerializeField] private float rangedMaxDistance = 9f;
    [Tooltip("Largest height difference (meters) to throw or shoot at.")]
    [SerializeField] private float rangedHeightRange = 1.2f;
    private float nextRangedCheckTime;
    // Most height difference (m) between the two bodies for the CPU to swing at the player.
    [SerializeField] private float attackHeightRange = 1.5f;
    // Within this distance (m, between body centers) the CPU stops walking to attack.
    [SerializeField] private float closeEnoughToStop = 1.3f;
    [Tooltip("The CPU runs (instead of walking) when its target is farther than this (m).")]
    [SerializeField] private float runDistance = 5f;

    [Header("Raycast")]
    [SerializeField] private float visionDistance = 5f;

    [Header("Return To Platform")]
    // Left empty, this falls back to the "Ground" layer. The AI is added with
    // AddComponent at runtime, so nothing ever sets this in the Inspector.
    [SerializeField] private LayerMask groundLayerMask;
    // How far inside the stage edge the CPU must be before it counts as back on stage.
    [SerializeField] private float recoveryEdgeInset = 1f;
    // Gap kept from the stage side while below the stage top, so the CPU rises past the edge instead of under it.
    [SerializeField] private float recoveryEdgeClearance = 0.3f;
    // The CPU jumps once its feet fall below the stage top plus this margin.
    [SerializeField] private float recoveryJumpMargin = 0.25f;
    // While on stage, the CPU stops walking this far from the edge instead of walking off.
    [SerializeField] private float ledgeStopInset = 0.6f;

    [Header("Chase Offset")]
    [SerializeField] private float targetSideOffset = 0.6f;

    [Header("Head Escape")]
    [SerializeField] private float headAlignThreshold = 0.15f;
    [SerializeField] private float headHeightThreshold = 0.5f;
    [SerializeField] private float headPushOffset = 1.2f;
    [SerializeField] private float headEscapeDuration = 0.4f;

    [Header("Random Retreat")]
    [SerializeField] private float retreatIntervalMin = 6f;
    [SerializeField] private float retreatIntervalMax = 12f;
    [SerializeField] private float retreatDuration = 0.7f;
    [SerializeField] private float retreatOffset = 1.3f;

    private NavMeshAgent agent;
    private Character character;
    private Rigidbody body;
    private Collider bodyCollider;
    private Transform target;
    private Transform heartTarget;

    private float nextRetargetTime;
    private float nextHeartSearchTime;
    private float nextAttackTime;
    private float nextJumpTime;

    private bool returningToPlatform;
    private bool hasMainPlatformCenter;
    private float platformMinX;
    private float platformMaxX;
    private float platformTopY;

    private float headEscapeUntil;
    private float headEscapeDir;

    private float retreatUntil;
    private float retreatDir;
    private float nextRetreatTime;

    [Header("Ledges and Floating Platforms")]
    [Tooltip("Seconds the CPU hangs on a ledge before acting (normal / easy).")]
    [SerializeField] private Vector2 ledgeWaitRange = new Vector2(0.25f, 0.8f);
    [Tooltip("Seconds the CPU hangs on a ledge before acting on Hard.")]
    [SerializeField] private Vector2 ledgeWaitRangeHard = new Vector2(0.15f, 0.4f);
    [Tooltip("Drop through a floating platform when the target is at least this far below.")]
    [SerializeField] private float platformDropHeight = 1f;
    [Tooltip("...and no further away sideways than this.")]
    [SerializeField] private float platformDropMaxDistance = 6f;

    private float ledgeDecisionTime = -1f;
    private int ledgeChoice;

    [Header("Joker's and Red Hood's side and down specials")]
    [Tooltip("Seconds between the CPU's looks at its side and down specials.")]
    [SerializeField] private float ownSpecialCheckInterval = 0.5f;
    [Tooltip("Chance, at each look, to use a special that fits.")]
    [SerializeField] private float ownSpecialChance = 0.35f;
    [Tooltip("Seconds before the CPU uses the same special again: x = Joker's rocket, y = Joker's gift bomb, z = Red Hood's gas grenade.")]
    [SerializeField] private Vector3 ownSpecialCooldowns = new Vector3(6f, 6f, 3.5f);
    [Tooltip("Horizontal distance (m) between the bodies for Joker's rocket: x = nearest, y = farthest.")]
    [SerializeField] private Vector2 rocketRange = new Vector2(4f, 14f);
    [Tooltip("Rocket steering is left alone while it points within this many degrees of the target.")]
    [SerializeField] private float rocketSteerDeadZone = 8f;
    [Tooltip("Joker plants the gift bomb on an opponent this close (m), so it sticks to them.")]
    [SerializeField] private float bombStickDistance = 1.1f;
    [Tooltip("...or as a trap on the floor when the opponent is this far (m): x = nearest, y = farthest.")]
    [SerializeField] private Vector2 bombTrapRange = new Vector2(2.5f, 6f);
    [Tooltip("Seconds the opponent stays in the gift bomb's blast before the CPU sets it off.")]
    [SerializeField] private float bombDetonateDelay = 0.2f;
    [Tooltip("Horizontal distance (m) between the bodies for Red Hood's gas grenade: x = nearest, y = farthest.")]
    [SerializeField] private Vector2 gasRange = new Vector2(2.3f, 5.5f);
    [Tooltip("Chance that Red Hood raises his guard when an attack or a shot comes at him.")]
    [SerializeField] private float guardChance = 0.3f;
    [Tooltip("An opponent's attack counts as coming at Red Hood within this distance (m).")]
    [SerializeField] private float guardReach = 2.6f;

    private enum CpuSpecial { None, Rocket, Bomb, Gas, Guard }

    private Joker joker;
    private RedHood redHood;
    // The special the CPU itself started and that is still going.
    private CpuSpecial cpuSpecial = CpuSpecial.None;
    private float nextOwnSpecialCheckTime;
    private float nextRocketTime;
    private float nextBombTime;
    private float nextGasTime;
    private float lastDownPressTime = -10f;
    private float lastJumpPressTime = -10f;
    private float bombTargetNearSince = -1f;
    private bool targetWasAttacking;
    private float guardThreatUntil = -1f;
    private float nextShotScanTime;
    private bool shotComing;
    private readonly HashSet<Projectile> judgedShots = new HashSet<Projectile>();

    private EnemyDifficulty currentDifficulty = EnemyDifficulty.Normal;
    private float targetInReachSince = -1f;
    private float nextMashTime;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        character = GetComponent<Character>();
        joker = character as Joker;
        redHood = character as RedHood;
        body = GetComponent<Rigidbody>();
        bodyCollider = FindBodyCollider();
        CacheMainPlatformCenter();

        ApplyDifficulty();
        nextRetreatTime = Time.time + Random.Range(retreatIntervalMin, retreatIntervalMax);
    }

    private void OnEnable()
    {
        if (agent != null)
        {
            agent.updatePosition = false;
            agent.updateRotation = false;
            agent.autoTraverseOffMeshLink = false;
        }
    }

    private void Start()
    {
        if (GameManager.Instance == null || !GameManager.Instance.IsSinglePlayer)
        {
            Destroy(this);
            return;
        }

        TrySnapToNavMesh();
        CacheMainPlatformCenter();
        nextRetreatTime = Time.time + Random.Range(retreatIntervalMin, retreatIntervalMax);
        if (character != null) character.IsCpuControlled = true;
    }

    public void SetDifficulty(EnemyDifficulty difficulty)
    {
        currentDifficulty = difficulty;
        ApplyDifficulty();
        nextRetreatTime = Time.time + Random.Range(retreatIntervalMin, retreatIntervalMax);
        nextHeartSearchTime = 0f;
    }

    private void ApplyDifficulty()
    {
        switch (currentDifficulty)
        {
            case EnemyDifficulty.Normal:
                // The first difficulty in the menu: still chases and attacks, just
                // slower to react, slower between attacks and it sometimes hesitates.
                retargetInterval = 0.16f;
                heartSearchInterval = 0.18f;
                attackRange = 1.6f;
                jumpHeightThreshold = 0.95f;
                jumpCooldown = 0.55f;
                attackCooldown = 1.1f;
                specialAttackChance = 0.25f;
                reactionTime = 0.35f;
                attackSkipChance = 0.25f;
                rangedAttackChance = 0.25f;
                rangedCheckInterval = 0.7f;
                visionDistance = 4.5f;
                targetSideOffset = 0.45f;
                headAlignThreshold = 0.12f;
                headHeightThreshold = 0.45f;
                headPushOffset = 0.95f;
                headEscapeDuration = 0.32f;
                retreatIntervalMin = 4.5f;
                retreatIntervalMax = 9f;
                retreatDuration = 0.85f;
                retreatOffset = 1.1f;
                ownSpecialCheckInterval = 0.7f;
                ownSpecialChance = 0.25f;
                ownSpecialCooldowns = new Vector3(9f, 8f, 5f);
                rocketSteerDeadZone = 15f;
                bombDetonateDelay = 0.4f;
                guardChance = 0.15f;

                if (agent != null)
                {
                    agent.speed = 3.7f;
                    agent.acceleration = 9f;
                    agent.stoppingDistance = 1.9f;
                }
                break;

            case EnemyDifficulty.Hard:
                retargetInterval = 0.06f;
                heartSearchInterval = 0.45f;
                attackRange = 1.8f;
                jumpHeightThreshold = 0.55f;
                jumpCooldown = 0.22f;
                attackCooldown = 0.45f;
                specialAttackChance = 0.65f;
                reactionTime = 0.08f;
                attackSkipChance = 0f;
                rangedAttackChance = 0.5f;
                rangedCheckInterval = 0.4f;
                visionDistance = 7.25f;
                targetSideOffset = 0.9f;
                headAlignThreshold = 0.2f;
                headHeightThreshold = 0.6f;
                headPushOffset = 1.45f;
                headEscapeDuration = 0.2f;
                retreatIntervalMin = 4.5f;
                retreatIntervalMax = 9f;
                retreatDuration = 0.85f;
                retreatOffset = 1.1f;
                ownSpecialCheckInterval = 0.4f;
                ownSpecialChance = 0.45f;
                ownSpecialCooldowns = new Vector3(5f, 5f, 3f);
                rocketSteerDeadZone = 5f;
                bombDetonateDelay = 0.1f;
                guardChance = 0.4f;

                if (agent != null)
                {
                    agent.speed = 5.75f;
                    agent.acceleration = 14f;
                    agent.stoppingDistance = 1.25f;
                }
                break;
        }
    }

    private void Update()
    {
        if (GameManager.Instance == null || !GameManager.Instance.IsSinglePlayer) return;
        if (agent == null || character == null) return;

        // Time stands still while paused, so every cooldown check would pass each
        // frame and the CPU would store jumps and attacks that fire on resume.
        if (PauseMenuManager.IsPausedOrJustResumed) return;

        // Run only where the chase below asks for it: the ledge, recovery and
        // grab branches return early and used to leave the CPU running.
        character.SetRunHeld(false);

        TrackCpuSpecial();

        // Grabbed or dazed after a shield break: mash buttons to get out,
        // faster on Hard, like a player would.
        if (character.IsGrabbed || character.IsDizzy)
        {
            if (Time.time >= nextMashTime)
            {
                character.MashInput();
                nextMashTime = Time.time + (currentDifficulty == EnemyDifficulty.Hard ? 0.08f : 0.18f);
            }
            return;
        }

        ResolveTarget();

        // Hanging on a ledge: wait a moment like a player would, then climb up,
        // jump up or attack from the ledge. Recovery logic stays out of it.
        if (character.IsHangingOnLedge)
        {
            HandleLedgeHang();
            return;
        }
        ledgeDecisionTime = -1f;

        // Steering Joker's rocket, holding Red Hood's guard, or waiting out a
        // special the CPU started: nothing else until the move is over.
        if (HandleCpuSpecialInProgress()) return;

        UpdateReturnState();

        if (returningToPlatform)
        {
            heartTarget = null;
            HandleRecovery();
            return;
        }
        else
        {
            FindHeart();

            if (currentDifficulty == EnemyDifficulty.Hard && heartTarget != null && target != null)
            {
                float distToPlayer = Vector3.Distance(transform.position, target.position);
                float distToHeart = Vector3.Distance(transform.position, heartTarget.position);

                if (distToPlayer < 6f || distToHeart > distToPlayer)
                    heartTarget = null;
            }
        }

        Transform currentTarget = heartTarget != null ? heartTarget : target;
        if (currentTarget == null) return;
        Vector3 currentTargetPosition = currentTarget.position;

        // On a floating platform there is no NavMesh under the CPU. Steering
        // only reads deltaX, so it keeps playing and simply skips the agent.
        if (!agent.isOnNavMesh)
            TrySnapToNavMesh();
        bool onNavMesh = agent.isOnNavMesh;

        if (onNavMesh)
            agent.nextPosition = transform.position;

        float deltaX = currentTargetPosition.x - transform.position.x;

        // Heights are compared feet to feet: the prefabs keep their pivots in
        // different places (Joker's is mid-body), so comparing pivots made the
        // CPU think Joker was always above it, and Joker think nobody ever was.
        float myFeetY = GetFeetY(transform);
        float targetFeetY = currentTarget == heartTarget ? currentTargetPosition.y : GetFeetY(currentTarget);

        bool targetAbove =
            Mathf.Abs(deltaX) < headAlignThreshold &&
            targetFeetY > myFeetY + headHeightThreshold;

        bool aiAbove =
            Mathf.Abs(deltaX) < headAlignThreshold &&
            myFeetY > targetFeetY + headHeightThreshold;

        bool isStacked = targetAbove || aiAbove;

        if (!returningToPlatform && Time.time >= nextRetreatTime && Time.time >= retreatUntil)
        {
            retreatUntil = Time.time + retreatDuration;

            float dir = Mathf.Sign(transform.position.x - currentTargetPosition.x);
            if (dir == 0f)
                dir = Random.value < 0.5f ? -1f : 1f;

            retreatDir = dir;
            nextRetreatTime = Time.time + Random.Range(retreatIntervalMin, retreatIntervalMax);
        }

        BackAwayFromOwnBomb();

        if (isStacked && Time.time >= headEscapeUntil)
        {
            headEscapeUntil = Time.time + headEscapeDuration;

            float dir = Mathf.Sign(transform.position.x - currentTargetPosition.x);
            if (dir == 0f)
                dir = Random.value < 0.5f ? -1f : 1f;

            headEscapeDir = dir;
        }

        bool retreating = Time.time < retreatUntil;
        bool escapingHead = Time.time < headEscapeUntil;

        if (Time.time >= nextRetargetTime)
        {
            Vector3 offsetTarget = currentTargetPosition;

            if (retreating)
            {
                offsetTarget.x += retreatDir * retreatOffset;
            }
            else if (escapingHead)
            {
                offsetTarget.x += headEscapeDir * headPushOffset;
            }
            else if (!returningToPlatform)
            {
                float dir = Mathf.Sign(transform.position.x - currentTargetPosition.x);
                offsetTarget.x += dir * targetSideOffset;
            }

            if (onNavMesh)
                agent.SetDestination(offsetTarget);
            nextRetargetTime = Time.time + retargetInterval;
        }

        float moveX;

        if (retreating)
        {
            moveX = retreatDir;
        }
        else if (escapingHead)
        {
            moveX = headEscapeDir;
        }
        else if (isStacked)
        {
            float dir = Mathf.Sign(transform.position.x - currentTargetPosition.x);
            if (dir == 0f)
                dir = Random.value < 0.5f ? -1f : 1f;
            moveX = dir;
        }
        else
        {
            moveX = Mathf.Abs(deltaX) > 0.1f ? Mathf.Sign(deltaX) : 0f;
        }

        moveX = StopAtLedge(moveX);

        // Standing on a floating platform with the target well below: drop
        // through it, like a player tapping Down twice.
        bool dropThrough =
            !retreating &&
            character.IsStandingOnFloatingPlatform &&
            targetFeetY < myFeetY - platformDropHeight &&
            Mathf.Abs(deltaX) < platformDropMaxDistance;

        // Decide whether to stop for an attack before moving, so Move is called
        // once per frame. Calling it twice (walk, then stop) looked like a fresh
        // direction every frame, which gave the CPU a hitlag nudge (SDI) on every
        // frame it was hit and restarted its run every frame.
        float reach = 0f;
        bool targetInReach = !retreating && !escapingHead && !returningToPlatform && target != null && IsInAttackReach(target, out reach);
        if (targetInReach && (reach <= closeEnoughToStop || heartTarget != null))
            moveX = 0f;

        // Joker's and Red Hood's side and down specials. The stick direction goes
        // in the frame's one Move call, so the special reads it.
        Vector2 stick = new Vector2(moveX, 0f);
        bool pressSpecial = !escapingHead && !returningToPlatform && target != null
            && TryPlanOwnSpecial(retreating, heartTarget != null, ref stick);

        character.SetRunHeld(!pressSpecial && !retreating && !escapingHead && Mathf.Abs(deltaX) > runDistance);
        character.Move(stick);

        if (pressSpecial)
        {
            character.Attack2();
            // A normal attack doesn't follow straight away (it would wait in the queue).
            nextAttackTime = Mathf.Max(nextAttackTime, Time.time + attackCooldown * 0.5f);
            return;
        }

        if (dropThrough) character.DropThroughPlatform();

        if (!retreating && !escapingHead && ShouldJumpTowardsTarget(currentTargetPosition, targetFeetY - myFeetY, returningToPlatform) && Time.time >= nextJumpTime)
        {
            character.Jump();
            nextJumpTime = Time.time + jumpCooldown;
            lastJumpPressTime = Time.time;
        }

        // Attack the player whenever they are within reach, even while going for a heart.
        if (targetInReach)
        {
            if (targetInReachSince < 0f) targetInReachSince = Time.time;

            // Keep closing in until touching, so short punches still connect
            // (the stop itself is decided above, before Move).
            character.FaceTowards(GetBodyCenter(target).x);

            if (Time.time >= targetInReachSince + reactionTime)
                TryAttack(reach);
        }
        else
        {
            targetInReachSince = -1f;

            // Too far to hit: sometimes throw or shoot instead.
            if (!retreating && !escapingHead && !returningToPlatform && target != null && heartTarget == null)
                TryRangedAttack(target);
        }
    }

    private void TryRangedAttack(Transform player)
    {
        if (Time.time < nextRangedCheckTime) return;
        nextRangedCheckTime = Time.time + rangedCheckInterval;

        if (!character.IsRangedReady || !character.CanAcceptActions) return;

        Vector3 me = GetBodyCenter(transform);
        Vector3 them = GetBodyCenter(player);
        float dx = them.x - me.x;
        if (Mathf.Abs(dx) <= attackRange || Mathf.Abs(dx) > rangedMaxDistance) return;
        if (Mathf.Abs(them.y - me.y) > rangedHeightRange) return;

        Character playerCharacter = player.GetComponent<Character>();
        if (playerCharacter != null && playerCharacter.IsDead) return;

        if (!HasClearThrowLine(player)) return;

        if (Random.value >= rangedAttackChance) return;

        // Like a player: stop, then Attack 2 standing still throws or shoots.
        character.Move(Vector2.zero);
        character.RangedAttack(dx >= 0f ? 1 : -1);
    }

    // Nothing solid between the CPU and the player for a throw or a shot
    // (floating platforms don't count: things fly through them).
    private bool HasClearThrowLine(Transform player)
    {
        Vector3 me = GetBodyCenter(transform);
        Vector3 toThem = GetBodyCenter(player) - me;
        if (toThem.sqrMagnitude < 0.0001f) return true;
        RaycastHit[] hits = Physics.RaycastAll(me, toThem.normalized, toThem.magnitude, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit hit in hits)
        {
            Transform t = hit.transform;
            if (t == transform || t.IsChildOf(transform)) continue;
            if (t == player || t.IsChildOf(player)) continue;
            if (hit.collider.CompareTag("Platform")) continue;
            return false;
        }
        return true;
    }

    // ---- Joker's and Red Hood's side and down specials ----

    // Forgets the special the CPU started once it is over (it ended, or a hit cut
    // it short) and holds Special only while Red Hood's guard should stay up.
    private void TrackCpuSpecial()
    {
        if (cpuSpecial != CpuSpecial.None && !character.IsDoingOwnSpecial)
            cpuSpecial = CpuSpecial.None;

        character.SetSpecialHeld(cpuSpecial == CpuSpecial.Guard && Time.time < guardThreatUntil);
    }

    // While a special the CPU started is going. Returns true when the frame is spent on it.
    private bool HandleCpuSpecialInProgress()
    {
        if (cpuSpecial == CpuSpecial.None) return false;

        float steer = 0f;
        if (cpuSpecial == CpuSpecial.Rocket && joker != null && target != null)
        {
            Projectile rocket = joker.SteeredRocket;
            if (rocket != null)
            {
                Vector3 aim = GetBodyCenter(target);
                steer = joker.RocketSteerToward(aim, rocketSteerDeadZone);

                // Special again blows the rocket up: when it flew off past the
                // opponent, or (Hard) when the opponent runs at Joker, who stands
                // still while he steers.
                Vector3 toAim = aim - rocket.transform.position;
                toAim.z = 0f;
                Vector3 heading = rocket.Velocity;
                heading.z = 0f;
                bool flewOff = toAim.magnitude > 5f && Vector3.Dot(heading, toAim) < 0f;
                bool rushedIn = currentDifficulty == EnemyDifficulty.Hard
                    && Mathf.Abs(GetBodyCenter(target).x - GetBodyCenter(transform).x) < 2f;
                if (flewOff || rushedIn) character.Attack2();
            }
        }
        else if (cpuSpecial == CpuSpecial.Guard)
        {
            // Keeps the guard up while the attack or shot is still coming (it drops by itself after 1 s).
            Character targetCharacter = target != null ? target.GetComponent<Character>() : null;
            bool freshShot;
            if (AttackComingAt(targetCharacter) || ScanForIncomingShot(out freshShot))
                guardThreatUntil = Mathf.Max(guardThreatUntil, Time.time + 0.15f);
            character.SetSpecialHeld(Time.time < guardThreatUntil);
        }

        // Down pressed again within a moment asks to drop through a floating platform.
        if (steer < -0.5f) lastDownPressTime = Time.time;
        character.Move(new Vector2(0f, steer));
        return true;
    }

    // Decides whether to press Special this frame for a side or down special, and
    // sets the stick for it. Only Joker and Red Hood have these on the CPU.
    private bool TryPlanOwnSpecial(bool retreating, bool goingForHeart, ref Vector2 stick)
    {
        if (joker == null && redHood == null) return false;

        Character targetCharacter = target.GetComponent<Character>();
        bool targetAttacking = targetCharacter != null && targetCharacter.IsAttackAnimationActive();
        bool attackStarted = targetAttacking && !targetWasAttacking;
        targetWasAttacking = targetAttacking;
        bool freshShot;
        ScanForIncomingShot(out freshShot);

        // Only when the special starts on this very frame: a press while busy waits
        // in the queue and fires later with whatever the stick says then. Never
        // right after a jump press either (Jump + Special is the up special).
        if (!character.IsFreeForSpecial || !character.CanAcceptActions || !character.IsGrounded) return false;
        if (Time.time < lastJumpPressTime + 0.2f) return false;
        if (targetCharacter != null && targetCharacter.IsDead) return false;
        // A second Down press soon after the last one would drop through a floating platform.
        bool downFree = Time.time >= lastDownPressTime + 0.5f;

        Vector3 me = GetBodyCenter(transform);
        Vector3 them = GetBodyCenter(target);
        float dx = them.x - me.x;
        float gap = Mathf.Abs(dx);
        float dy = them.y - me.y;
        int toward = dx >= 0f ? 1 : -1;

        // Red Hood's guard (or his raging counter) against an attack or a shot coming at him.
        if (redHood != null && downFree && ((attackStarted && AttackComingAt(targetCharacter)) || freshShot)
            && Random.value < guardChance)
        {
            character.FaceTowards(them.x);
            guardThreatUntil = Time.time + 0.35f;
            return PressSpecial(CpuSpecial.Guard, new Vector2(0f, -1f), ref stick);
        }

        // Joker sets off his gift bomb once the opponent is in its blast and he is not.
        if (joker != null && downFree && ShouldDetonateBomb(targetCharacter))
            return PressSpecial(CpuSpecial.Bomb, new Vector2(0f, -1f), ref stick);

        if (retreating || goingForHeart) return false;
        if (Time.time < nextOwnSpecialCheckTime) return false;
        nextOwnSpecialCheckTime = Time.time + ownSpecialCheckInterval;
        if (Random.value >= ownSpecialChance) return false;

        if (joker != null)
        {
            // The rocket steers, so the opponent may be higher, lower or off stage.
            // Not from a floating platform: steering down would read as Down taps.
            bool rocketFits = Time.time >= nextRocketTime && joker.CanStartRocket
                && gap >= rocketRange.x && gap <= rocketRange.y && !character.IsStandingOnFloatingPlatform;

            // The bomb sticks to an opponent right in front, or waits on the floor as a trap.
            bool bombFits = Time.time >= nextBombTime && downFree && joker.PlantedBomb == null
                && Mathf.Abs(dy) <= attackHeightRange
                && (gap <= bombStickDistance || (gap >= bombTrapRange.x && gap <= bombTrapRange.y));

            if (bombFits && (!rocketFits || Random.value < 0.4f))
            {
                nextBombTime = Time.time + ownSpecialCooldowns.y;
                character.FaceTowards(them.x);
                return PressSpecial(CpuSpecial.Bomb, new Vector2(0f, -1f), ref stick);
            }
            if (rocketFits)
            {
                nextRocketTime = Time.time + ownSpecialCooldowns.x;
                return PressSpecial(CpuSpecial.Rocket, new Vector2(toward, 0f), ref stick);
            }
        }

        if (redHood != null)
        {
            // The gas grenade flies in a low arc: mid range, about level, nothing in the way.
            if (Time.time >= nextGasTime && redHood.CanThrowGas
                && gap >= gasRange.x && gap <= gasRange.y && Mathf.Abs(dy) <= rangedHeightRange
                && HasClearThrowLine(target))
            {
                nextGasTime = Time.time + ownSpecialCooldowns.z;
                return PressSpecial(CpuSpecial.Gas, new Vector2(toward, 0f), ref stick);
            }
        }

        return false;
    }

    private bool PressSpecial(CpuSpecial kind, Vector2 direction, ref Vector2 stick)
    {
        stick = direction;
        cpuSpecial = kind;
        if (direction.y < -0.5f) lastDownPressTime = Time.time;
        return true;
    }

    // An opponent's attack that would reach the CPU: close, about level, and facing it.
    private bool AttackComingAt(Character from)
    {
        if (from == null || from.IsDead || !from.IsAttackAnimationActive()) return false;
        Vector3 me = GetBodyCenter(transform);
        Vector3 them = GetBodyCenter(from.transform);
        float dx = me.x - them.x;
        if (Mathf.Abs(dx) > guardReach || Mathf.Abs(me.y - them.y) > attackHeightRange) return false;
        return from.FacingDirection == (dx >= 0f ? 1 : -1) || Mathf.Abs(dx) < 0.6f;
    }

    // True while someone else's shot or thrown thing is about to reach the CPU.
    // fresh = one of them was seen for the first time on this look.
    private bool ScanForIncomingShot(out bool fresh)
    {
        fresh = false;
        if (Time.time < nextShotScanTime) return shotComing;
        nextShotScanTime = Time.time + 0.08f;
        shotComing = false;
        judgedShots.RemoveWhere(s => s == null || s.IsFinished);

        Vector3 me = GetBodyCenter(transform);
        Projectile[] shots = FindObjectsByType<Projectile>(FindObjectsInactive.Exclude);
        foreach (Projectile p in shots)
        {
            if (p == null || p.IsFinished || p.Owner == character) continue;
            Vector3 v = p.Velocity;
            v.z = 0f;
            Vector3 to = me - p.transform.position;
            to.z = 0f;
            float speed = v.magnitude;
            float dist = to.magnitude;
            if (speed < 1f || dist > 4f) continue;
            // Heading at the CPU and arriving soon.
            if (Vector3.Dot(v / speed, to / Mathf.Max(0.001f, dist)) < 0.8f) continue;
            if (dist / speed > 0.45f) continue;
            shotComing = true;
            if (judgedShots.Add(p)) fresh = true;
        }
        return shotComing;
    }

    // Joker's gift bomb: the opponent has been in the blast for a moment and Joker is clear of it.
    private bool ShouldDetonateBomb(Character targetCharacter)
    {
        StickyBomb bomb = joker.PlantedBomb;
        if (bomb == null || targetCharacter == null)
        {
            bombTargetNearSince = -1f;
            return false;
        }

        Vector3 point = bomb.transform.position;
        float r = joker.BombRadius;
        bool targetIn = targetCharacter.BodyBounds.SqrDistance(point) <= (r * 0.85f) * (r * 0.85f);
        bool meClear = character.BodyBounds.SqrDistance(point) > (r + 0.3f) * (r + 0.3f);
        if (!targetIn || !meClear)
        {
            bombTargetNearSince = -1f;
            return false;
        }

        if (bombTargetNearSince < 0f) bombTargetNearSince = Time.time;
        return Time.time >= bombTargetNearSince + bombDetonateDelay;
    }

    // With the gift bomb stuck to the opponent, Joker backs off out of its blast
    // instead of chasing them into it, so he can set it off.
    private void BackAwayFromOwnBomb()
    {
        if (joker == null || target == null || Time.time < retreatUntil) return;
        StickyBomb bomb = joker.PlantedBomb;
        if (bomb == null || bomb.StuckTo == null || bomb.StuckTo.transform != target) return;

        Vector3 point = bomb.transform.position;
        float r = joker.BombRadius + 0.6f;
        if (character.BodyBounds.SqrDistance(point) > r * r) return;

        float dir = Mathf.Sign(GetBodyCenter(transform).x - point.x);
        if (dir == 0f) dir = Random.value < 0.5f ? -1f : 1f;
        retreatDir = dir;
        retreatUntil = Time.time + 0.5f;
    }

    // Reach is measured between the two bodies' centers, because the character
    // prefabs keep their pivots in different places (Joker's mid-body, the others'
    // at the feet), which made the old distance check miss on some match-ups.
    private bool IsInAttackReach(Transform player, out float horizontalDistance)
    {
        Vector3 me = GetBodyCenter(transform);
        Vector3 them = GetBodyCenter(player);
        horizontalDistance = Mathf.Abs(them.x - me.x);

        if (horizontalDistance > attackRange) return false;
        if (Mathf.Abs(them.y - me.y) > attackHeightRange) return false;

        // Don't swing at a fighter who is dead and waiting to respawn.
        Character playerCharacter = player.GetComponent<Character>();
        if (playerCharacter != null && !playerCharacter.CanAcceptActions && !playerCharacter.IsInHitstun)
            return false;

        return HasLineOfSight(player);
    }

    // The bottom of a fighter's body, wherever its prefab keeps the pivot.
    private float GetFeetY(Transform t)
    {
        if (t == transform && bodyCollider != null && bodyCollider.enabled)
            return bodyCollider.bounds.min.y;

        Collider c = t.GetComponent<Collider>();
        if (c != null && !c.isTrigger && c.enabled)
            return c.bounds.min.y;

        return t.position.y;
    }

    private Vector3 GetBodyCenter(Transform t)
    {
        if (t == transform && bodyCollider != null && bodyCollider.enabled)
            return bodyCollider.bounds.center;

        Collider c = t.GetComponent<Collider>();
        if (c != null && !c.isTrigger && c.enabled)
            return c.bounds.center;

        return t.position;
    }

    private void ResolveTarget()
    {
        if (GameManager.Instance == null)
        {
            target = null;
            return;
        }

        Player p1 = GameManager.Instance.GetPlayer1();

        if (p1 == null)
        {
            target = null;
            return;
        }

        if (p1.character != null)
            target = p1.character.transform;
        else
            target = p1.transform;
    }

    private void FindHeart()
    {
        if (Time.time < nextHeartSearchTime) return;

        nextHeartSearchTime = Time.time + heartSearchInterval;
        heartTarget = null;

        if (currentDifficulty == EnemyDifficulty.Hard && target != null)
        {
            float distanceToPlayer = Vector3.Distance(transform.position, target.position);
            if (distanceToPlayer < 5.5f)
                return;
        }

        HeartPickup heart = FindAnyObjectByType<HeartPickup>();
        if (heart != null)
        {
            heartTarget = heart.transform;
        }
    }

    private void UpdateReturnState()
    {
        if (!hasMainPlatformCenter)
        {
            returningToPlatform = false;
            return;
        }

        Vector3 feet = GetFeetPosition();
        bool outsideStageX = feet.x < platformMinX || feet.x > platformMaxX;
        bool belowStageTop = feet.y < platformTopY - 0.5f;

        if (returningToPlatform)
        {
            bool safelyInside =
                feet.x >= platformMinX + recoveryEdgeInset &&
                feet.x <= platformMaxX - recoveryEdgeInset;
            bool onOrAboveTop = feet.y >= platformTopY - 0.1f;

            if (safelyInside && onOrAboveTop)
                returningToPlatform = false;
        }
        else if (outsideStageX || belowStageTop)
        {
            returningToPlatform = true;
        }
    }

    // Ledge options, picked once per grab: climb (most often), jump, or attack.
    private void HandleLedgeHang()
    {
        heartTarget = null;
        returningToPlatform = false;
        targetInReachSince = -1f;

        if (ledgeDecisionTime < 0f)
        {
            Vector2 range = currentDifficulty == EnemyDifficulty.Hard ? ledgeWaitRangeHard : ledgeWaitRange;
            ledgeDecisionTime = Time.time + Random.Range(range.x, range.y);
            float roll = Random.value;
            ledgeChoice = roll < 0.55f ? 0 : (roll < 0.85f ? 1 : 2);
        }

        if (Time.time < ledgeDecisionTime)
        {
            character.Move(Vector2.zero);
            return;
        }

        float towardStage = -character.HangingLedgeSide;
        switch (ledgeChoice)
        {
            case 1:
                character.Jump();
                break;
            case 2:
                character.Attack1();
                break;
            default:
                character.Move(new Vector2(towardStage, 0f));
                break;
        }
    }

    // Off stage: drift back toward the stage and spend the jump and double jump
    // only once the CPU is falling at or below the stage top, so they are not
    // wasted on the way up. Below the stage top it lines up just outside the
    // edge first, so it rises past the side of the stage instead of hitting its underside.
    private void HandleRecovery()
    {
        Vector3 feet = GetFeetPosition();
        float halfWidth = bodyCollider != null ? bodyCollider.bounds.extents.x : 0.3f;
        float stageMidX = (platformMinX + platformMaxX) * 0.5f;
        bool onRightSide = feet.x >= stageMidX;
        bool belowTop = feet.y < platformTopY;

        float targetX;
        if (belowTop)
        {
            float clearance = halfWidth + recoveryEdgeClearance;
            targetX = onRightSide ? platformMaxX + clearance : platformMinX - clearance;
        }
        else
        {
            // Aim a bit past the "back on stage" line so the CPU always crosses it.
            float landingInset = recoveryEdgeInset + 0.5f;
            targetX = onRightSide ? platformMaxX - landingInset : platformMinX + landingInset;
        }

        float deltaX = targetX - feet.x;
        float moveX = Mathf.Abs(deltaX) > 0.1f ? Mathf.Sign(deltaX) : 0f;

        // Only jump while beside the stage: over it there is nothing to recover
        // from, and under it a jump would hit the stage's underside.
        bool besideStage = feet.x < platformMinX - halfWidth || feet.x > platformMaxX + halfWidth;
        bool lowEnough = feet.y < platformTopY + recoveryJumpMargin;
        bool falling = body == null || body.linearVelocity.y <= 0.5f;
        bool canAct = character.CanAcceptActions && Time.time >= nextJumpTime;

        // Both jumps spent: hold up toward the stage and press Special for the up
        // special, like a player recovering. Up and the direction go in the same
        // Move call, so the special reads them.
        bool useUpSpecial = canAct && besideStage && lowEnough && falling
            && character.JumpsRemaining <= 0 && character.HasSmashUpSpecial && !character.IsHelpless;

        float towardStage = onRightSide ? -1f : 1f;
        character.Move(useUpSpecial ? new Vector2(towardStage, 1f) : new Vector2(moveX, 0f));

        if (!canAct) return;

        if (useUpSpecial)
        {
            character.Attack2();
            nextJumpTime = Time.time + jumpCooldown;
            return;
        }

        if (besideStage && lowEnough && falling)
        {
            character.Jump();
            nextJumpTime = Time.time + jumpCooldown;
        }
    }

    // Keeps the CPU from walking off the stage on its own while it chases or retreats.
    private float StopAtLedge(float moveX)
    {
        if (!hasMainPlatformCenter || moveX == 0f) return moveX;

        Vector3 feet = GetFeetPosition();
        if (moveX > 0f && feet.x >= platformMaxX - ledgeStopInset) return 0f;
        if (moveX < 0f && feet.x <= platformMinX + ledgeStopInset) return 0f;
        return moveX;
    }

    // The character prefabs put their pivot in different places (Joker's sits
    // mid-body, Batman's and Red Hood's at the feet), so read the feet from the
    // body collider instead of transform.position.
    private Vector3 GetFeetPosition()
    {
        if (bodyCollider != null && bodyCollider.enabled)
        {
            Bounds b = bodyCollider.bounds;
            return new Vector3(b.center.x, b.min.y, b.center.z);
        }

        return transform.position;
    }

    private Collider FindBodyCollider()
    {
        Collider own = GetComponent<Collider>();
        if (own != null && !own.isTrigger) return own;

        foreach (Collider c in GetComponentsInChildren<Collider>())
        {
            if (!c.isTrigger) return c;
        }

        return null;
    }

    // True unless a wall or platform is between the CPU and the target. The CPU's
    // own body, fists and feet, and other triggers never block the view.
    private bool HasLineOfSight(Transform currentTarget)
    {
        if (currentTarget == null) return false;

        Vector3 origin = GetBodyCenter(transform);
        Vector3 targetPoint = GetBodyCenter(currentTarget);
        Vector3 toTarget = targetPoint - origin;
        float distance = toTarget.magnitude;
        if (distance < 0.01f) return true;
        if (distance > visionDistance) return false;

        RaycastHit[] hits = Physics.RaycastAll(origin, toTarget / distance, distance, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit hit in hits)
        {
            Transform t = hit.transform;
            if (t == transform || t.IsChildOf(transform)) continue;
            if (t == currentTarget || t.IsChildOf(currentTarget)) continue;
            return false;
        }

        return true;
    }

    private bool ShouldJumpTowardsTarget(Vector3 currentTargetPosition, float verticalDelta, bool returnMode)
    {
        if (returnMode)
        {
            float horizontalDelta = Mathf.Abs(currentTargetPosition.x - transform.position.x);
            return horizontalDelta > 0.1f;
        }

        return verticalDelta > jumpHeightThreshold;
    }

    private void TryAttack(float distanceToTarget)
    {
        if (Time.time < nextAttackTime) return;

        nextAttackTime = Time.time + attackCooldown;

        // Easy mode sometimes hesitates and lets the chance go by.
        if (attackSkipChance > 0f && Random.value < attackSkipChance) return;

        if (Random.value < specialAttackChance)
            character.Kick();
        else
            character.Attack1();
    }

    private void TrySnapToNavMesh()
    {
        if (agent == null) return;

        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 2f, NavMesh.AllAreas))
        {
            agent.Warp(hit.position);
        }
    }

    private void CacheMainPlatformCenter()
    {
        Collider[] colliders = FindObjectsByType<Collider>(FindObjectsInactive.Exclude);

        bool found = false;
        float bestArea = -1f;
        Bounds bestBounds = default;

        int mask = groundLayerMask.value != 0 ? groundLayerMask.value : LayerMask.GetMask("Ground");

        for (int i = 0; i < colliders.Length; i++)
        {
            Collider col = colliders[i];
            if (col.isTrigger) continue;

            bool onGroundLayer = ((1 << col.gameObject.layer) & mask) != 0;
            if (!onGroundLayer && !col.CompareTag("Ground"))
                continue;

            Bounds bounds = col.bounds;
            float area = bounds.size.x * bounds.size.y;

            if (!found || area > bestArea)
            {
                found = true;
                bestArea = area;
                bestBounds = bounds;
            }
        }

        if (!found)
        {
            hasMainPlatformCenter = false;
            return;
        }

        hasMainPlatformCenter = true;
        platformMinX = bestBounds.min.x;
        platformMaxX = bestBounds.max.x;
        platformTopY = bestBounds.max.y;
    }

    private float HorizontalDistance(Vector3 a, Vector3 b)
    {
        return Vector2.Distance(new Vector2(a.x, a.y), new Vector2(b.x, b.y));
    }
}