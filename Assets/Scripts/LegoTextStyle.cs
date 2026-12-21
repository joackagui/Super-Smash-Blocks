using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// One look for every text in the game, like the main menu: black letters with
// the LEGO font's own yellow outline (the Legothick SDF material).
//
// Texts placed in a scene are styled when the scene loads. Texts made in code
// call LegoTextStyle.Apply right after they are created.
public static class LegoTextStyle
{
    private static TMP_FontAsset legoFont;

    // The LEGO font the menus and the HUD use.
    public static TMP_FontAsset Font
    {
        get
        {
            if (legoFont != null) return legoFont;
            foreach (TMP_FontAsset font in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
            {
                if (font != null && font.name.Contains("Legothick"))
                {
                    legoFont = font;
                    break;
                }
            }
            return legoFont;
        }
    }

    // Black letters, yellow outline. The text's own transparency is kept, so
    // blinking and fading texts still blink and fade.
    public static void Apply(TMP_Text text)
    {
        if (text == null) return;

        TMP_FontAsset font = Font;
        if (font != null)
        {
            if (text.font != font) text.font = font;
            text.fontSharedMaterial = font.material;
        }

        text.enableVertexGradient = false;
        text.color = new Color(0f, 0f, 0f, text.color.a);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        ApplyToScene();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyToScene();
    }

    private static void ApplyToScene()
    {
        foreach (TMP_Text text in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include))
            Apply(text);
    }
}
