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

    private EnemyDifficulty currentDifficulty = EnemyDifficulty.Normal;
    private float targetInReachSince = -1f;
    private float nextMashTime;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        character = GetComponent<Character>();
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

        character.SetRunHeld(!retreating && !escapingHead && Mathf.Abs(deltaX) > runDistance);
        character.Move(new Vector2(moveX, 0f));
        if (dropThrough) character.DropThroughPlatform();

        if (!retreating && !escapingHead && ShouldJumpTowardsTarget(currentTargetPosition, targetFeetY - myFeetY, returningToPlatform) && Time.time >= nextJumpTime)
        {
            character.Jump();
            nextJumpTime = Time.time + jumpCooldown;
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

        // Nothing solid in the way.
        Vector3 toThem = them - me;
        RaycastHit[] hits = Physics.RaycastAll(me, toThem.normalized, toThem.magnitude, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit hit in hits)
        {
            Transform t = hit.transform;
            if (t == transform || t.IsChildOf(transform)) continue;
            if (t == player || t.IsChildOf(player)) continue;
            if (hit.collider.CompareTag("Platform")) continue;
            return;
        }

        if (Random.value >= rangedAttackChance) return;

        // Like a player: stop, then Attack 2 standing still throws or shoots.
        character.Move(Vector2.zero);
        character.RangedAttack(dx >= 0f ? 1 : -1);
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