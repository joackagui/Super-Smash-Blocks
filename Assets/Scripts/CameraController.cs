using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Smash-style fight camera.
/// Frames every living fighter inside a padded box, then moves the camera
/// closer or further away (a dolly) instead of changing the field of view,
/// so the image never gets the fisheye look of a very wide FOV.
/// Fighters that fly far outside the stage stop pulling the camera along;
/// the OffscreenFighterIndicator shows them in a bubble instead.
/// </summary>
[RequireComponent(typeof(Camera))]
public class CameraController : MonoBehaviour
{
    [Header("Targets")]
    [SerializeField] private string characterTag = "Character";
    [Tooltip("How often (seconds) the camera looks for new fighters in the scene.")]
    [SerializeField] private float refreshRate = 1f;
    [Tooltip("Approximate fighter height, so heads are framed and not only feet.")]
    [SerializeField] private float fighterHeight = 2f;

    [Header("Lens")]
    [Tooltip("Field of view during the fight. Lower = flatter, more 2D look.")]
    [SerializeField] private float gameplayFieldOfView = 35f;
    [Tooltip("Tilt the camera down a little (degrees), like Smash does.")]
    [SerializeField] private float pitch = 6f;

    [Header("Framing")]
    [Tooltip("Empty space kept around the fighters, in world units (x = left/right, y = top/bottom).")]
    [SerializeField] private Vector2 framingPadding = new Vector2(4f, 2.5f);
    [Tooltip("Raises or lowers the point the camera looks at.")]
    [SerializeField] private float verticalFocusOffset = 0.5f;
    [Tooltip("Z of the plane the fighters fight on.")]
    [SerializeField] private float stagePlaneZ = 0f;
    [Tooltip("Fighters are clamped to this area before framing, so a fighter flying toward the blast zone doesn't drag the camera with it. x = min X, y = max X.")]
    [SerializeField] private Vector2 framingAreaX = new Vector2(-30f, 30f);
    [Tooltip("x = min Y, y = max Y.")]
    [SerializeField] private Vector2 framingAreaY = new Vector2(-12f, 26f);

    [Header("Zoom (camera distance)")]
    [Tooltip("Closest the camera gets to the stage plane.")]
    [SerializeField] private float minDistance = 13f;
    [Tooltip("Furthest the camera gets from the stage plane.")]
    [SerializeField] private float maxDistance = 40f;
    [Tooltip("Seconds to settle when zooming out. Keep it short so fighters don't leave the screen.")]
    [SerializeField] private float zoomOutSmoothTime = 0.25f;
    [Tooltip("Seconds to settle when zooming in. Longer feels calmer.")]
    [SerializeField] private float zoomInSmoothTime = 0.6f;

    [Header("Follow")]
    [Tooltip("Seconds the camera takes to catch up with the fighters.")]
    [SerializeField] private float followSmoothTime = 0.2f;
    [Tooltip("Movement of the framing center smaller than this (world units) is ignored, so idle fighters don't make the camera drift.")]
    [SerializeField] private float followDeadZone = 0.15f;

    [Header("Camera Bounds")]
    [Tooltip("The camera never shows anything outside this rectangle (unless it's smaller than the view). x = min X, y = max X.")]
    [SerializeField] private Vector2 cameraBoundsX = new Vector2(-32f, 32f);
    [Tooltip("x = min Y, y = max Y.")]
    [SerializeField] private Vector2 cameraBoundsY = new Vector2(-15f, 30f);

    [Header("Cinematics")]
    [Tooltip("Field of view for the intro shots. 0 = use the value set on the Camera in the scene.")]
    [SerializeField] private float introFieldOfView = 0f;
    [Tooltip("Field of view for the victory shot (the old camera always ended the fight at 80).")]
    [SerializeField] private float victoryFieldOfView = 80f;

    [Header("Heart (like the Smash Ball)")]
    [Tooltip("Keep the healing heart in the shot while it's on the stage.")]
    [SerializeField] private bool frameHeart = true;
    [Tooltip("When a heart appears, zoom out to at least this distance for a moment so everyone sees it.")]
    [SerializeField] private float heartRevealDistance = 30f;
    [Tooltip("Seconds the wide shot lasts after a heart appears. 0 = no wide shot.")]
    [SerializeField] private float heartRevealDuration = 1.5f;
    [Tooltip("How often (seconds) the camera checks whether a heart has appeared.")]
    [SerializeField] private float heartScanInterval = 0.2f;

    [Header("Off-screen view")]
    [Tooltip("Adds the OffscreenFighterIndicator automatically if it isn't on this object.")]
    [SerializeField] private bool enableOffscreenIndicators = true;

    private Camera cam;
    private Character[] characters = new Character[0];
    private readonly Dictionary<Character, Renderer[]> rendererCache = new Dictionary<Character, Renderer[]>();

    private float refreshTimer;
    private bool isIntroActive;
    private bool hasFollowedFighters;

    private Vector3 focus;
    private Vector3 focusVelocity;
    private float distance;
    private float distanceVelocity;
    private bool hasFocus;

    private HeartPickup activeHeart;
    private float heartScanTimer;
    private float heartRevealUntil = -1f;

    public Camera Cam
    {
        get
        {
            EnsureCamera();
            return cam;
        }
    }

    public bool IsIntroActive => isIntroActive;

    public IReadOnlyList<Character> Characters => characters;

    // ---- Screen shake and finish zoom (Smash hit effects) ----

    private static readonly List<CameraController> instances = new List<CameraController>();
    private float shakeAmplitude;
    private float shakeDuration;
    private float shakeEndTime = -1f;
    private Vector3 zoomFocus;
    private float zoomStartTime = -1f;
    private float zoomEndTime = -1f;

    [Header("Hit effects")]
    [Tooltip("How close the finish zoom gets to the fighter (camera distance).")]
    [SerializeField] private float finishZoomDistance = 10f;
    [Tooltip("Turn screen shake off here if it's too much.")]
    [SerializeField] private bool screenShake = true;

    private void OnEnable()
    {
        if (!instances.Contains(this)) instances.Add(this);
    }

    private void OnDisable()
    {
        instances.Remove(this);
    }

    // Shakes every fight camera (strong hits, KOs, shield breaks).
    public static void ShakeAll(float amplitude, float duration)
    {
        foreach (CameraController c in instances)
        {
            if (c != null) c.Shake(amplitude, duration);
        }
    }

    // Moves every fight camera close to a point for a moment (the finish zoom).
    public static void ZoomAll(Vector3 point, float duration)
    {
        foreach (CameraController c in instances)
        {
            if (c != null) c.ZoomTo(point, duration);
        }
    }

    public void Shake(float amplitude, float duration)
    {
        if (!screenShake || amplitude <= 0f || duration <= 0f) return;
        float remaining = Time.unscaledTime < shakeEndTime ? shakeAmplitude * (shakeEndTime - Time.unscaledTime) / Mathf.Max(0.01f, shakeDuration) : 0f;
        if (amplitude < remaining) return;
        shakeAmplitude = amplitude;
        shakeDuration = duration;
        shakeEndTime = Time.unscaledTime + duration;
    }

    public void ZoomTo(Vector3 point, float duration)
    {
        zoomFocus = point;
        zoomStartTime = Time.unscaledTime;
        zoomEndTime = Time.unscaledTime + Mathf.Max(0.05f, duration);
    }

    private Vector3 ApplyZoomAndShake(Vector3 position, Quaternion rotation)
    {
        float now = Time.unscaledTime;

        // Paused: the zoom and the shake wait where they are (they run on real
        // time, so they used to keep playing behind the pause menu).
        bool paused = PauseMenuManager.IsPaused;
        if (paused)
        {
            float d = Time.unscaledDeltaTime;
            if (now < zoomEndTime) { zoomStartTime += d; zoomEndTime += d; }
            if (now < shakeEndTime) shakeEndTime += d;
        }
        if (now < zoomEndTime)
        {
            float t = Mathf.InverseLerp(zoomStartTime, zoomEndTime, now);
            // In fast, hold, and back out at the end.
            float weight = t < 0.25f ? t / 0.25f : (t > 0.8f ? (1f - t) / 0.2f : 1f);
            weight = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(weight));
            Vector3 close = new Vector3(zoomFocus.x, zoomFocus.y, stagePlaneZ) - rotation * Vector3.forward * finishZoomDistance;
            position = Vector3.Lerp(position, close, weight);
        }

        if (now < shakeEndTime && !paused)
        {
            float k = (shakeEndTime - now) / Mathf.Max(0.01f, shakeDuration);
            Vector2 r = Random.insideUnitCircle * shakeAmplitude * k;
            position += rotation * new Vector3(r.x, r.y, 0f);
        }

        return position;
    }

    private void Awake()
    {
        EnsureCamera();

        if (introFieldOfView <= 0f)
        {
            introFieldOfView = cam.fieldOfView;
        }

        if (enableOffscreenIndicators && GetComponent<OffscreenFighterIndicator>() == null)
        {
            gameObject.AddComponent<OffscreenFighterIndicator>();
        }
    }

    private void Start()
    {
        RefreshCharacters();
    }

    private void LateUpdate()
    {
        EnsureCamera();

        if (isIntroActive)
        {
            return;
        }

        refreshTimer += Time.unscaledDeltaTime;
        if (refreshTimer >= refreshRate)
        {
            RefreshCharacters();
            refreshTimer = 0f;
        }

        UpdateHeart();

        if (!TryGetFramingBounds(out Bounds bounds))
        {
            return;
        }

        cam.fieldOfView = gameplayFieldOfView;
        Quaternion rotation = Quaternion.Euler(pitch, 0f, 0f);

        float targetDistance = GetDistanceToFit(bounds.extents);

        if (Time.time < heartRevealUntil)
        {
            // A heart just appeared: pull back for a moment, like Smash does for the Smash Ball.
            targetDistance = Mathf.Max(targetDistance, Mathf.Min(heartRevealDistance, maxDistance));
        }
        Vector3 targetFocus = new Vector3(bounds.center.x, bounds.center.y + verticalFocusOffset, stagePlaneZ);
        targetFocus = ClampFocusToBounds(targetFocus, targetDistance);

        if (!hasFocus)
        {
            focus = targetFocus;
            distance = targetDistance;
            focusVelocity = Vector3.zero;
            distanceVelocity = 0f;
            hasFocus = true;
        }
        else
        {
            if ((targetFocus - focus).sqrMagnitude > followDeadZone * followDeadZone)
            {
                focus = Vector3.SmoothDamp(focus, targetFocus, ref focusVelocity, followSmoothTime);
            }
            else
            {
                // Inside the dead zone: let any leftover motion fade out instead of stopping dead.
                focusVelocity = Vector3.Lerp(focusVelocity, Vector3.zero, 10f * Time.deltaTime);
                focus += focusVelocity * Time.deltaTime;
            }

            float smooth = targetDistance > distance ? zoomOutSmoothTime : zoomInSmoothTime;
            distance = Mathf.SmoothDamp(distance, targetDistance, ref distanceVelocity, smooth);
        }

        // Keep the view inside the bounds even while the zoom is still catching up.
        focus = ClampFocusToBounds(focus, distance);

        transform.rotation = rotation;
        Vector3 cameraPosition = focus - rotation * Vector3.forward * distance;
        cameraPosition = ApplyZoomAndShake(cameraPosition, rotation);
        transform.position = cameraPosition;
        hasFollowedFighters = true;
    }

    public void SetIntroActive(bool active)
    {
        isIntroActive = active;

        if (active)
        {
            EnsureCamera();
            cam.fieldOfView = hasFollowedFighters ? victoryFieldOfView : introFieldOfView;
        }
        else
        {
            // Snap to the fighters on the first gameplay frame instead of sliding
            // all the way from the cinematic pose.
            hasFocus = false;
        }
    }

    public void SetIntroPose(Vector3 position, Quaternion rotation)
    {
        EnsureCamera();
        transform.position = position;
        transform.rotation = rotation;
        focusVelocity = Vector3.zero;
        distanceVelocity = 0f;
    }

    public void RefreshCharacters()
    {
        GameObject[] objs = GameObject.FindGameObjectsWithTag(characterTag);
        List<Character> found = new List<Character>(objs.Length);

        foreach (GameObject obj in objs)
        {
            Character c = obj.GetComponent<Character>();
            if (c != null)
            {
                found.Add(c);
            }
        }

        characters = found.ToArray();
    }

    /// <summary>
    /// A fighter counts as "in play" while it's active and visible.
    /// Character.Die() hides every renderer while waiting to respawn, so a hidden
    /// fighter is dead and must not pull the camera toward the blast zone.
    /// </summary>
    public bool IsFighterInPlay(Character c)
    {
        if (c == null || !c.isActiveAndEnabled)
        {
            return false;
        }

        if (!rendererCache.TryGetValue(c, out Renderer[] renderers) || renderers == null || renderers.Length == 0)
        {
            renderers = c.GetComponentsInChildren<Renderer>(true);
            rendererCache[c] = renderers;
        }

        foreach (Renderer r in renderers)
        {
            if (r != null && r.enabled && r.gameObject.activeInHierarchy)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Point roughly at the middle of a fighter's body.</summary>
    public Vector3 GetFighterCenter(Character c)
    {
        return c.transform.position + Vector3.up * (fighterHeight * 0.5f);
    }

    private bool TryGetFramingBounds(out Bounds bounds)
    {
        bounds = default;
        bool any = false;

        foreach (Character c in characters)
        {
            if (!IsFighterInPlay(c))
            {
                continue;
            }

            Vector3 feet = ClampToFramingArea(c.transform.position);
            Vector3 head = ClampToFramingArea(c.transform.position + Vector3.up * fighterHeight);

            if (!any)
            {
                bounds = new Bounds(feet, Vector3.zero);
                any = true;
            }
            else
            {
                bounds.Encapsulate(feet);
            }

            bounds.Encapsulate(head);
        }

        if (any && frameHeart && activeHeart != null)
        {
            Vector3 heart = activeHeart.transform.position;
            bounds.Encapsulate(ClampToFramingArea(heart + Vector3.up));
            bounds.Encapsulate(ClampToFramingArea(heart - Vector3.up * 0.5f));
        }

        return any;
    }

    /// <summary>
    /// Finds the healing heart when it appears and starts the short wide shot.
    /// HeartSpawner keeps at most one heart on the stage; once it's picked up it
    /// is destroyed, so activeHeart turns null and the camera goes back to normal.
    /// </summary>
    private void UpdateHeart()
    {
        if (!frameHeart && heartRevealDuration <= 0f)
        {
            activeHeart = null;
            return;
        }

        if (activeHeart != null)
        {
            return;
        }

        heartScanTimer += Time.unscaledDeltaTime;
        if (heartScanTimer < heartScanInterval)
        {
            return;
        }

        heartScanTimer = 0f;
        HeartPickup[] hearts = FindObjectsByType<HeartPickup>(FindObjectsInactive.Exclude);
        if (hearts.Length == 0)
        {
            return;
        }

        activeHeart = hearts[0];
        if (heartRevealDuration > 0f)
        {
            heartRevealUntil = Time.time + heartRevealDuration;
        }
    }

    private Vector3 ClampToFramingArea(Vector3 p)
    {
        p.x = Mathf.Clamp(p.x, framingAreaX.x, framingAreaX.y);
        p.y = Mathf.Clamp(p.y, framingAreaY.x, framingAreaY.y);
        p.z = stagePlaneZ;
        return p;
    }

    private float GetDistanceToFit(Vector3 extents)
    {
        float halfHeight = extents.y + framingPadding.y;
        float halfWidth = extents.x + framingPadding.x;

        float tanHalfV = Mathf.Tan(gameplayFieldOfView * 0.5f * Mathf.Deg2Rad);
        float tanHalfH = tanHalfV * Mathf.Max(0.01f, cam.aspect);

        float needed = Mathf.Max(halfHeight / tanHalfV, halfWidth / tanHalfH);
        return Mathf.Clamp(needed, minDistance, maxDistance);
    }

    private Vector3 ClampFocusToBounds(Vector3 target, float dist)
    {
        float tanHalfV = Mathf.Tan(gameplayFieldOfView * 0.5f * Mathf.Deg2Rad);
        float halfHeight = dist * tanHalfV;
        float halfWidth = halfHeight * Mathf.Max(0.01f, cam.aspect);

        target.x = ClampAxis(target.x, halfWidth, cameraBoundsX);
        target.y = ClampAxis(target.y, halfHeight, cameraBoundsY);
        return target;
    }

    private static float ClampAxis(float value, float halfView, Vector2 limits)
    {
        float min = limits.x + halfView;
        float max = limits.y - halfView;

        if (min > max)
        {
            return (limits.x + limits.y) * 0.5f;
        }

        return Mathf.Clamp(value, min, max);
    }

    private void EnsureCamera()
    {
        if (cam == null)
        {
            cam = GetComponent<Camera>();
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.8f);
        DrawRect(framingAreaX, framingAreaY);
        Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.8f);
        DrawRect(cameraBoundsX, cameraBoundsY);
    }

    private void DrawRect(Vector2 xRange, Vector2 yRange)
    {
        Vector3 center = new Vector3((xRange.x + xRange.y) * 0.5f, (yRange.x + yRange.y) * 0.5f, stagePlaneZ);
        Vector3 size = new Vector3(xRange.y - xRange.x, yRange.y - yRange.x, 0.1f);
        Gizmos.DrawWireCube(center, size);
    }
}
