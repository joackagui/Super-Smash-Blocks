using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Super Smash Bros-style off-screen bubbles.
/// When a living fighter leaves the camera view, a round bubble appears at the
/// nearest screen edge showing a live close-up of that fighter, with an arrow
/// pointing to where they are. The further away they are, the smaller the bubble.
///
/// Everything (canvas, bubbles, bubble cameras) is built at runtime, so no scene
/// setup is needed: CameraController adds this component by itself.
/// </summary>
[DefaultExecutionOrder(100)] // run after CameraController has moved the camera
[RequireComponent(typeof(CameraController))]
public class OffscreenFighterIndicator : MonoBehaviour
{
    [Header("When to show")]
    [Tooltip("How far outside the screen (0.05 = 5% of the screen) the fighter's center must be before the bubble appears.")]
    [SerializeField] private float showTolerance = 0.02f;

    [Header("Bubble look")]
    [Tooltip("Bubble diameter in pixels on a 1920x1080 screen.")]
    [SerializeField] private float bubbleSize = 150f;
    [Tooltip("Thickness of the colored ring around the bubble, in pixels.")]
    [SerializeField] private float ringThickness = 8f;
    [Tooltip("Size of the arrow that points to the fighter, in pixels.")]
    [SerializeField] private float arrowSize = 36f;
    [Tooltip("Gap between the bubble and the screen edge, in pixels.")]
    [SerializeField] private float edgeMargin = 20f;
    [Tooltip("Bubble scale when the fighter has only just left the screen.")]
    [SerializeField] private float maxScale = 1f;
    [Tooltip("Bubble scale when the fighter is far away (near the blast zone).")]
    [SerializeField] private float minScale = 0.55f;
    [Tooltip("World units outside the screen at which the bubble reaches its smallest size.")]
    [SerializeField] private float shrinkDistance = 12f;
    [SerializeField] private Color player1Color = new Color(0.9f, 0.2f, 0.2f);
    [SerializeField] private Color player2Color = new Color(0.2f, 0.45f, 0.95f);
    [SerializeField] private Color otherColor = Color.white;
    [Tooltip("Draw order of the bubble canvas. Raise it if another overlay covers the bubbles.")]
    [SerializeField] private int canvasSortingOrder = 50;

    [Header("Bubble camera")]
    [Tooltip("Resolution of each bubble's live picture.")]
    [SerializeField] private int renderTextureSize = 256;
    [Tooltip("How far in front of the fighter the bubble camera sits.")]
    [SerializeField] private float bubbleCameraDistance = 6f;
    [SerializeField] private float bubbleFieldOfView = 30f;
    [SerializeField] private float bubbleCameraFarClip = 2000f;
    [Tooltip("Layers the bubble camera draws. Leave on Everything to match the main camera.")]
    [SerializeField] private LayerMask bubbleCullingMask = ~0;

    private class Bubble
    {
        public Character fighter;
        public RectTransform root;
        public RectTransform arrowPivot;
        public Image ring;
        public Image arrow;
        public Camera cam;
        public RenderTexture texture;
        public bool visible;
    }

    private CameraController controller;
    private Camera mainCam;
    private RectTransform canvasRect;
    private Sprite circleSprite;
    private Sprite arrowSprite;
    private readonly Dictionary<Character, Bubble> bubbles = new Dictionary<Character, Bubble>();
    private readonly List<Character> staleKeys = new List<Character>();

    private void Awake()
    {
        controller = GetComponent<CameraController>();
        mainCam = controller.Cam;
        circleSprite = CreateCircleSprite(128);
        arrowSprite = CreateArrowSprite(64);
        BuildCanvas();
    }

    private void LateUpdate()
    {
        if (controller == null || mainCam == null || canvasRect == null)
        {
            return;
        }

        RemoveStaleBubbles();

        IReadOnlyList<Character> fighters = controller.Characters;
        // Hidden during the intro, and while paused (the bubbles used to draw on
        // top of the pause menu).
        bool hideAll = controller.IsIntroActive || PauseMenuManager.IsPaused;

        for (int i = 0; i < fighters.Count; i++)
        {
            Character fighter = fighters[i];
            if (fighter == null)
            {
                continue;
            }

            if (!bubbles.TryGetValue(fighter, out Bubble bubble))
            {
                bubble = CreateBubble(fighter);
                bubbles[fighter] = bubble;
            }

            if (hideAll || !controller.IsFighterInPlay(fighter))
            {
                SetVisible(bubble, false);
                continue;
            }

            UpdateBubble(bubble);
        }
    }

    private void UpdateBubble(Bubble bubble)
    {
        Vector3 center = controller.GetFighterCenter(bubble.fighter);
        Vector3 vp = mainCam.WorldToViewportPoint(center);

        if (vp.z < 0f)
        {
            // Behind the camera (shouldn't happen in a side view): mirror it.
            vp.x = 1f - vp.x;
            vp.y = 1f - vp.y;
        }

        bool offscreen = vp.x < -showTolerance || vp.x > 1f + showTolerance
                      || vp.y < -showTolerance || vp.y > 1f + showTolerance;

        SetVisible(bubble, offscreen);
        if (!offscreen)
        {
            return;
        }

        // How far outside the view the fighter is, in world units.
        float depth = Mathf.Max(0.01f, Mathf.Abs(vp.z));
        float halfHeight = depth * Mathf.Tan(mainCam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float halfWidth = halfHeight * mainCam.aspect;
        float dx = Mathf.Max(0f, Mathf.Abs(vp.x - 0.5f) - 0.5f) * 2f * halfWidth;
        float dy = Mathf.Max(0f, Mathf.Abs(vp.y - 0.5f) - 0.5f) * 2f * halfHeight;
        float outside = Mathf.Sqrt(dx * dx + dy * dy);
        float scale = Mathf.Lerp(maxScale, minScale, shrinkDistance > 0f ? outside / shrinkDistance : 1f);

        // Place the bubble on the screen edge closest to the fighter.
        Vector2 size = canvasRect.rect.size;
        Vector2 target = new Vector2((vp.x - 0.5f) * size.x, (vp.y - 0.5f) * size.y);
        // Leave room for the arrow too, so it never sticks out of the screen.
        float radius = (bubbleSize * 0.5f + arrowSize * 0.75f) * scale;
        float limitX = Mathf.Max(0f, size.x * 0.5f - radius - edgeMargin);
        float limitY = Mathf.Max(0f, size.y * 0.5f - radius - edgeMargin);
        Vector2 pos = new Vector2(Mathf.Clamp(target.x, -limitX, limitX), Mathf.Clamp(target.y, -limitY, limitY));

        bubble.root.anchoredPosition = pos;
        bubble.root.localScale = Vector3.one * scale;

        Vector2 dir = target - pos;
        if (dir.sqrMagnitude > 0.0001f)
        {
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            bubble.arrowPivot.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        // Live close-up of the fighter.
        bubble.cam.fieldOfView = bubbleFieldOfView;
        bubble.cam.transform.SetPositionAndRotation(center - Vector3.forward * bubbleCameraDistance, Quaternion.identity);

        Color color = GetPlayerColor(bubble.fighter);
        bubble.ring.color = color;
        bubble.arrow.color = color;
    }

    private void SetVisible(Bubble bubble, bool visible)
    {
        if (bubble.visible == visible)
        {
            return;
        }

        bubble.visible = visible;
        bubble.root.gameObject.SetActive(visible);
        bubble.cam.enabled = visible;
    }

    private Color GetPlayerColor(Character fighter)
    {
        GameManager gm = GameManager.Instance;
        if (gm != null)
        {
            if (gm.player1 != null && gm.player1.character == fighter) return player1Color;
            if (gm.player2 != null && gm.player2.character == fighter) return player2Color;
        }

        return otherColor;
    }

    private void RemoveStaleBubbles()
    {
        staleKeys.Clear();
        foreach (KeyValuePair<Character, Bubble> pair in bubbles)
        {
            if (pair.Key == null)
            {
                staleKeys.Add(pair.Key);
            }
        }

        foreach (Character key in staleKeys)
        {
            DestroyBubble(bubbles[key]);
            bubbles.Remove(key);
        }
    }

    private void BuildCanvas()
    {
        GameObject canvasGO = new GameObject("OffscreenIndicatorCanvas");
        Canvas canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = canvasSortingOrder;

        CanvasScaler scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasRect = canvasGO.GetComponent<RectTransform>();
    }

    private Bubble CreateBubble(Character fighter)
    {
        Bubble bubble = new Bubble { fighter = fighter };

        // Root, centered on the screen; anchoredPosition moves it.
        GameObject rootGO = new GameObject("Bubble_" + fighter.name, typeof(RectTransform));
        bubble.root = rootGO.GetComponent<RectTransform>();
        bubble.root.SetParent(canvasRect, false);
        bubble.root.anchorMin = bubble.root.anchorMax = new Vector2(0.5f, 0.5f);
        bubble.root.pivot = new Vector2(0.5f, 0.5f);
        bubble.root.sizeDelta = Vector2.one * bubbleSize;

        // Arrow, rotated around the bubble center so it points at the fighter.
        GameObject pivotGO = new GameObject("ArrowPivot", typeof(RectTransform));
        bubble.arrowPivot = pivotGO.GetComponent<RectTransform>();
        bubble.arrowPivot.SetParent(bubble.root, false);
        bubble.arrowPivot.sizeDelta = Vector2.zero;

        bubble.arrow = CreateImage("Arrow", bubble.arrowPivot, arrowSprite, Vector2.one * arrowSize);
        bubble.arrow.rectTransform.anchoredPosition = new Vector2(bubbleSize * 0.5f + arrowSize * 0.25f, 0f);

        // Colored ring.
        bubble.ring = CreateImage("Ring", bubble.root, circleSprite, Vector2.one * bubbleSize);

        // Round mask with the live picture inside.
        Image maskImage = CreateImage("Mask", bubble.root, circleSprite, Vector2.one * (bubbleSize - ringThickness * 2f));
        Mask mask = maskImage.gameObject.AddComponent<Mask>();
        mask.showMaskGraphic = false;

        bubble.texture = new RenderTexture(renderTextureSize, renderTextureSize, 24) { name = "BubbleRT_" + fighter.name, antiAliasing = 2 };
        bubble.texture.Create();

        GameObject viewGO = new GameObject("View", typeof(RectTransform));
        RectTransform viewRect = viewGO.GetComponent<RectTransform>();
        viewRect.SetParent(maskImage.rectTransform, false);
        viewRect.anchorMin = Vector2.zero;
        viewRect.anchorMax = Vector2.one;
        viewRect.offsetMin = Vector2.zero;
        viewRect.offsetMax = Vector2.zero;
        RawImage view = viewGO.AddComponent<RawImage>();
        view.texture = bubble.texture;
        view.raycastTarget = false;

        // Camera that films the fighter for the bubble. Not tagged MainCamera, so
        // Camera.main (used by Billboard) keeps pointing at the fight camera.
        GameObject camGO = new GameObject("BubbleCamera_" + fighter.name);
        bubble.cam = camGO.AddComponent<Camera>();
        bubble.cam.CopyFrom(mainCam);
        bubble.cam.targetTexture = bubble.texture;
        bubble.cam.cullingMask = bubbleCullingMask;
        bubble.cam.fieldOfView = bubbleFieldOfView;
        bubble.cam.farClipPlane = bubbleCameraFarClip;
        bubble.cam.depth = mainCam.depth - 1f;
        bubble.cam.enabled = false;

        rootGO.SetActive(false);
        bubble.visible = false;
        return bubble;
    }

    private static Image CreateImage(string name, Transform parent, Sprite sprite, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.sizeDelta = size;
        Image image = go.AddComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }

    private void DestroyBubble(Bubble bubble)
    {
        if (bubble.cam != null)
        {
            bubble.cam.targetTexture = null;
            Destroy(bubble.cam.gameObject);
        }

        if (bubble.texture != null)
        {
            bubble.texture.Release();
            Destroy(bubble.texture);
        }

        if (bubble.root != null)
        {
            Destroy(bubble.root.gameObject);
        }
    }

    private void OnDestroy()
    {
        foreach (Bubble bubble in bubbles.Values)
        {
            DestroyBubble(bubble);
        }

        bubbles.Clear();

        if (canvasRect != null)
        {
            Destroy(canvasRect.gameObject);
        }
    }

    // Small generated sprites, so the feature needs no image assets.

    private static Sprite CreateCircleSprite(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "BubbleCircle", wrapMode = TextureWrapMode.Clamp };
        float r = size * 0.5f;
        Color32[] pixels = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                byte a = (byte)(Mathf.Clamp01(r - d) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite CreateArrowSprite(int size)
    {
        // Triangle pointing right (+X), so a Z rotation of the parent aims it.
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "BubbleArrow", wrapMode = TextureWrapMode.Clamp };
        Color32[] pixels = new Color32[size * size];
        float half = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float px = x + 0.5f;
                float py = Mathf.Abs(y + 0.5f - half);
                // Width of the triangle shrinks linearly from the left edge to the tip.
                float allowed = half * (1f - px / size);
                byte a = (byte)(Mathf.Clamp01(allowed - py + 0.5f) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }
}
