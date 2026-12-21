using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]

public class HeartPickup : MonoBehaviour
{
    [SerializeField] private float fleeDistance = 6f;
    [SerializeField] private float repathRate = 0.2f;
    [SerializeField] private float pickupRadius = 2f;
    [Tooltip("Damage (%) taken off the fighter who grabs the heart.")]
    [SerializeField] private float healDamagePercent = 40f;
    [SerializeField] private float minimumHoverHeight = 1f;
    [SerializeField] private float navMeshSampleRadius = 12f;
    [SerializeField] private float rotationSpeed = 90f;

    [SerializeField] private GameObject pickupEffect;
    [Tooltip("Plays when the heart appears and when it is picked up. Filled in automatically with the HeartSound clip in the editor.")]
    [SerializeField] private AudioClip heartSound;
    [Tooltip("Optional different sound for the pickup. Empty = use Heart Sound.")]
    [SerializeField] private AudioClip pickupSound;
    [SerializeField, Range(0f, 1f)] private float soundVolume = 1f;

    [Header("Behavior")]
    [SerializeField] private float panicDistance = 3f;
    [SerializeField] private float panicSpeedMultiplier = 2f;

    [Header("Visual")]
    [SerializeField] private float hoverAmplitude = 0.25f;
    [SerializeField] private float hoverFrequency = 2f;

    [Tooltip("Seconds a heart can stay stuck off the NavMesh (unable to move) before it disappears, so it can't block new hearts forever.")]
    [SerializeField] private float stuckLifetime = 5f;
    private float offNavMeshSince = -1f;

    private NavMeshAgent agent;
    private float nextRepathTime;
    private bool collected = false;

    private Player currentTarget;
    private float targetLockTime = 1.5f;
    private float nextTargetSwitch;
    private float hoverHeight;

    // The heart stays on the line the fighters fight on (no moving in depth).
    private float fightPlaneZ;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        agent.speed = 3f;
        agent.angularSpeed = 120f;
        agent.acceleration = 8f;
        agent.updateRotation = false;
        agent.updateUpAxis = false;
    }

    private void Start()
    {
        fightPlaneZ = transform.position.z;
        SnapToNavMeshAtSpawnHeight();
        PlaySound(heartSound);
    }

    // Plays the clip at full volume wherever the camera is (2D sound), since the
    // stage camera is far away and a 3D sound at the heart would be too quiet.
    private void PlaySound(AudioClip clip)
    {
        if (clip == null) return;

        GameObject soundObject = new GameObject("HeartSound");
        AudioSource source = soundObject.AddComponent<AudioSource>();
        source.spatialBlend = 0f;
        source.playOnAwake = false;
        source.PlayOneShot(clip, soundVolume);
        Destroy(soundObject, clip.length + 0.1f);
    }

    private void Update()
    {
        transform.Rotate(Vector3.up * rotationSpeed * Time.deltaTime, Space.World);
        if (collected) return;

        // Off the NavMesh it can't run away, but it can still be picked up
        // (it used to freeze for good, and no new heart ever came).
        if (!agent.isOnNavMesh)
        {
            if (offNavMeshSince < 0f) offNavMeshSince = Time.time;
            if (!TryPickupAny() && Time.time - offNavMeshSince > stuckLifetime)
                Destroy(gameObject);
            return;
        }
        offNavMeshSince = -1f;

        if (Time.time > nextTargetSwitch || currentTarget == null)
        {
            currentTarget = GetNearestPlayer();
            nextTargetSwitch = Time.time + targetLockTime;
        }

        if (currentTarget == null) return;

        Vector3 playerPos = currentTarget.character != null 
            ? currentTarget.character.transform.position 
            : currentTarget.transform.position;

        float distanceToPlayer = Vector3.Distance(transform.position, playerPos);

        if (distanceToPlayer < panicDistance)
        {
            agent.speed = 3f * panicSpeedMultiplier;
        }
        else
        {
            agent.speed = 3f;
        }

        if (Time.time >= nextRepathTime)
        {
            nextRepathTime = Time.time + repathRate;

            Vector3 awayDirection = GetPlanarDirectionAwayFrom(playerPos);
            Vector3 randomOffset = Random.insideUnitSphere * 0.5f;
            randomOffset.z = 0f;
            awayDirection = (awayDirection + randomOffset).normalized;
            // A little side-to-side wobble along the stage instead of into depth.
            Vector3 wobble = Vector3.right * Random.Range(-1f, 1f);
            Vector3 targetPos = agent.nextPosition + awayDirection * fleeDistance + wobble;
            targetPos.z = fightPlaneZ;

            if (NavMesh.SamplePosition(targetPos, out NavMeshHit hit, navMeshSampleRadius, NavMesh.AllAreas))
            {
                Vector3 destination = hit.position;
                destination.z = fightPlaneZ;
                agent.SetDestination(destination);
            }
        }

        // Either fighter can grab it, not only the one it is running from.
        if (!TryPickupAny())
            HandleHover();
    }

    private void HandleHover()
    {
        float hover = Mathf.Sin(Time.time * hoverFrequency) * hoverAmplitude;
        agent.baseOffset = hoverHeight + hover;
    }

    private bool TryPickupAny()
    {
        if (GameManager.Instance == null) return false;

        Player p1 = GameManager.Instance.GetPlayer1();
        Player p2 = GameManager.Instance.GetPlayer2();
        bool p1Close = IsCloseEnough(p1, out float d1);
        bool p2Close = IsCloseEnough(p2, out float d2);

        if (p1Close && (!p2Close || d1 <= d2)) return TryPickup(p1);
        if (p2Close) return TryPickup(p2);
        return false;
    }

    // Measured from the middle of the fighter's body, because the prefabs keep
    // their pivots in different places (Joker's is mid-body, the others' at the feet).
    private bool IsCloseEnough(Player player, out float distance)
    {
        distance = float.MaxValue;
        if (player == null || player.character == null || player.character.IsDead) return false;

        Vector3 bodyPos = player.character.transform.position;
        Collider body = player.character.GetComponent<Collider>();
        if (body != null && body.enabled && !body.isTrigger)
            bodyPos = body.bounds.center;

        float planarDistance = GetPlanarDistance(transform.position, bodyPos);
        float verticalDistance = Mathf.Abs(transform.position.y - bodyPos.y);
        distance = planarDistance;
        return planarDistance < pickupRadius && verticalDistance < 2f;
    }

    private bool TryPickup(Player player)
    {
        if (player == null) return false;

        if (player.character != null)
        {
            player.character.Heal(healDamagePercent);
        }

        collected = true;
        if (pickupEffect != null)
        {
            Instantiate(pickupEffect, transform.position, Quaternion.identity);
        }

        PlaySound(pickupSound != null ? pickupSound : heartSound);
        Destroy(gameObject);
        return true;
    }

    private Player GetNearestPlayer()
    {
        if (GameManager.Instance == null) return null;

        Player p1 = GameManager.Instance.GetPlayer1();
        Player p2 = GameManager.Instance.GetPlayer2();

        if (p1 == null) return p2;
        if (p2 == null) return p1;

        Vector3 p1Pos = p1.character != null ? p1.character.transform.position : p1.transform.position;
        Vector3 p2Pos = p2.character != null ? p2.character.transform.position : p2.transform.position;

        float d1 = GetPlanarDistance(transform.position, p1Pos);
        float d2 = GetPlanarDistance(transform.position, p2Pos);

        return d1 <= d2 ? p1 : p2;
    }

    private void SnapToNavMeshAtSpawnHeight()
    {
        Vector3 spawnPosition = transform.position;

        if (!NavMesh.SamplePosition(spawnPosition, out NavMeshHit hit, navMeshSampleRadius, NavMesh.AllAreas))
        {
            hoverHeight = Mathf.Max(minimumHoverHeight, agent.baseOffset);
            agent.baseOffset = hoverHeight;
            return;
        }

        hoverHeight = Mathf.Max(minimumHoverHeight, spawnPosition.y - hit.position.y);
        agent.baseOffset = hoverHeight;
        agent.Warp(hit.position);
    }

    private Vector3 GetPlanarDirectionAwayFrom(Vector3 targetPosition)
    {
        Vector3 awayDirection = transform.position - targetPosition;
        awayDirection.z = 0f;

        if (awayDirection.sqrMagnitude < 0.0001f)
        {
            Vector3 randomDirection = Random.insideUnitSphere;
            randomDirection.y = 0f;
            return randomDirection.sqrMagnitude < 0.0001f ? Vector3.right : randomDirection.normalized;
        }

        return awayDirection.normalized;
    }

    private float GetPlanarDistance(Vector3 a, Vector3 b)
    {
        a.z = 0f;
        b.z = 0f;
        return Vector3.Distance(a, b);
    }
}
