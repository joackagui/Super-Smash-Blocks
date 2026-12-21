using UnityEngine;
using UnityEngine.UI;
using TMPro;

// The match-ending "GAME!" call, styled after Smash Ultimate: a white flash, a dark band
// across the screen, and big white-to-gold letters in the game's LEGO font that slam in
// from large, shake the camera when they land, and leave a fading echo behind.
// Runs on unscaled time, so the slow-motion finish zoom doesn't slow it down.
public class GameSplash : MonoBehaviour
{
    private const float FlashTime = 0.25f;
    private const float SlamTime = 0.14f;
    private const float SettleTime = 0.24f;
    private const float EchoTime = 0.4f;
    private const float FadeTime = 0.3f;

    private Image flash;
    private RectTransform band;
    private Image bandImage;
    private TextMeshProUGUI word;
    private TextMeshProUGUI echo;
    private float startTime;
    private float duration;
    private bool landed;

    public static GameSplash Show(string message, float duration)
    {
        GameObject root = new GameObject("GameSplash");
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameSplash splash = root.AddComponent<GameSplash>();
        splash.Build(message, duration);
        return splash;
    }

    private void Build(string message, float length)
    {
        duration = Mathf.Max(1f, length);
        startTime = Time.unscaledTime;
        TMP_FontAsset font = FindLegoFont();

        flash = MakeImage("Flash", new Color(1f, 1f, 1f, 0.85f));
        Stretch(flash.rectTransform);

        bandImage = MakeImage("Band", new Color(0f, 0f, 0f, 0.6f));
        band = bandImage.rectTransform;
        band.anchorMin = new Vector2(0f, 0.5f);
        band.anchorMax = new Vector2(1f, 0.5f);
        band.sizeDelta = new Vector2(0f, 0f);
        band.anchoredPosition = Vector2.zero;

        echo = MakeWord("Echo", message, font);
        word = MakeWord("Word", message, font);
        echo.gameObject.SetActive(false);

        Apply(0f);
    }

    private void Update()
    {
        float t = Time.unscaledTime - startTime;
        if (t >= duration)
        {
            Destroy(gameObject);
            return;
        }
        Apply(t);
    }

    private void Apply(float t)
    {
        float end = Mathf.Clamp01((t - (duration - FadeTime)) / FadeTime);
        float alive = 1f - end;

        // White flash on the call.
        flash.color = new Color(1f, 1f, 1f, 0.85f * (1f - Mathf.Clamp01(t / FlashTime)));

        // Dark band opens behind the word.
        float bandOpen = EaseOut(Mathf.Clamp01(t / 0.12f));
        float screenH = ((RectTransform)transform).rect.height;
        band.sizeDelta = new Vector2(0f, screenH * 0.34f * bandOpen);
        bandImage.color = new Color(0f, 0f, 0f, 0.6f * alive);

        // The word slams in from big, overshoots a little, then settles; it grows a touch as it fades.
        float scale;
        if (t < SlamTime) scale = Mathf.Lerp(2.6f, 0.92f, EaseIn(t / SlamTime));
        else if (t < SettleTime) scale = Mathf.Lerp(0.92f, 1f, EaseOut((t - SlamTime) / (SettleTime - SlamTime)));
        else scale = 1f + 0.06f * end;
        word.rectTransform.localScale = Vector3.one * scale;
        word.alpha = Mathf.Clamp01(t / 0.08f) * alive;

        if (!landed && t >= SlamTime)
        {
            landed = true;
            echo.gameObject.SetActive(true);
            CameraController.ShakeAll(0.35f, 0.25f);
        }

        if (landed)
        {
            float e = Mathf.Clamp01((t - SlamTime) / EchoTime);
            echo.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 1.7f, EaseOut(e));
            echo.alpha = 0.55f * (1f - e);
        }
    }

    private Image MakeImage(string name, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        Image image = go.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private TextMeshProUGUI MakeWord(string name, string message, TMP_FontAsset font)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.text = message;
        text.fontSize = 230f;
        text.fontStyle = FontStyles.Italic;
        text.alignment = TextAlignmentOptions.Center;
        text.characterSpacing = 4f;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;

        // White at the top, gold at the bottom, with a thick dark-red edge.
        text.color = Color.white;
        text.enableVertexGradient = true;
        Color top = Color.white;
        Color bottom = new Color(1f, 0.74f, 0.12f, 1f);
        text.colorGradient = new VertexGradient(top, top, bottom, bottom);
        text.outlineWidth = 0.28f;
        text.outlineColor = new Color32(110, 24, 8, 255);

        Stretch(text.rectTransform);
        return text;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    // The LEGO font the menus and HUD use (loaded with the fight scene).
    private static TMP_FontAsset FindLegoFont()
    {
        foreach (TMP_FontAsset font in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
        {
            if (font != null && font.name.Contains("Legothick")) return font;
        }
        return null;
    }

    private static float EaseOut(float x) { x = Mathf.Clamp01(x); return 1f - (1f - x) * (1f - x); }
    private static float EaseIn(float x) { x = Mathf.Clamp01(x); return x * x; }
}
