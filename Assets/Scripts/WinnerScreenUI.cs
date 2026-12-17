using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

// After-match menu: Rematch, Stage Select, Character Select and Main Menu,
// drawn like the main menu's options (same font, size, spacing, blink and
// sounds).
//
// Multiplayer: both players choose at the same time. Each one moves a small
// icon of their fighter (Player 1 on the left of the option with the blue ring,
// Player 2 on the right with the green ring) and confirms it. Once both have
// confirmed, the option furthest down the list wins (Main Menu > Character
// Select > Stage Select > Rematch), the screen fades to black and the game goes
// there. A confirmed icon stops and locks; the player's back button unlocks it.
//
// Single player: only Player 1 chooses; Player 2's keys, clicks and
// controller do nothing.
//
// Buttons, the same as each player's attack buttons in the fight:
// - Player 1: W/S to move, C to confirm, V to go back.
// - Player 2: Up/Down arrows to move, left click to confirm, right click to
//   go back.
// - Controllers: D-pad or left stick, bottom button confirms, right button
//   goes back.
// - Enter and Escape are shared keys: they confirm and go back for whichever
//   player used the menu last (Player 1 until Player 2 does anything).
//
// The mouse only works as Player 2's two buttons: its canvas has no raycaster,
// so pointing at or clicking an option does nothing, and the cursor stays
// hidden.
public class WinnerScreenUI : MonoBehaviour
{
    private const int PlayerCount = 2;
    private const int Player1 = 0;
    private const int Player2 = 1;

    private enum Choice
    {
        Rematch = 0,
        StageSelect = 1,
        CharacterSelect = 2,
        MainMenu = 3
    }

    private static readonly string[] OptionLabels =
    {
        "Rematch",
        "Stage Select",
        "Character Select",
        "Main Menu"
    };

    [Header("Old prompt (hidden; the menu replaces it)")]
    [SerializeField] private TextMeshProUGUI promptText;

    [Header("Look (same values as the main menu options)")]
    [SerializeField] private TMP_FontAsset optionFont;
    [SerializeField] private float fontSize = 100f;
    [SerializeField] private float optionSpacing = 300f;
    [SerializeField] private float selectedScale = 1.15f;
    [SerializeField] private float unselectedScale = 1f;
    [SerializeField] private float blinkSpeed = 4f;

    [Header("Player icons")]
    [SerializeField] private Texture batmanIcon;
    [SerializeField] private Texture jokerIcon;
    [SerializeField] private Texture redHoodIcon;
    [SerializeField] private Texture player1Ring;
    [SerializeField] private Texture player2Ring;
    [SerializeField] private float iconSize = 120f;
    [SerializeField] private float iconGap = 30f;
    [Tooltip("Single player: show Player 1's icon next to the option. Off = only the blinking text.")]
    [SerializeField] private bool showIconInSinglePlayer = true;

    [Header("Timing")]
    [Tooltip("Inputs are ignored for this long after the menu appears, so a button still being mashed from the fight doesn't pick something.")]
    [SerializeField] private float inputDelay = 0.5f;
    [SerializeField] private float fadeDuration = 0.6f;

    [Header("Keyboard (controllers: D-pad or left stick, bottom button confirms, right button goes back)")]
    [SerializeField] private Key player1UpKey = Key.W;
    [SerializeField] private Key player1DownKey = Key.S;
    [SerializeField] private Key player1ConfirmKey = Key.C;
    [SerializeField] private Key player1BackKey = Key.V;
    [SerializeField] private Key player2UpKey = Key.UpArrow;
    [SerializeField] private Key player2DownKey = Key.DownArrow;
    [Tooltip("Player 2 confirms with the left mouse button and goes back with the right one.")]
    [SerializeField] private bool player2UsesMouseButtons = true;
    [Tooltip("Shared key: confirms for the player who used the menu last.")]
    [SerializeField] private Key sharedConfirmKey = Key.Enter;
    [SerializeField] private Key sharedConfirmKeyAlt = Key.NumpadEnter;
    [Tooltip("Shared key: goes back for the player who used the menu last.")]
    [SerializeField] private Key sharedBackKey = Key.Escape;

    private class PlayerCursor
    {
        public bool active;
        public int index;
        public bool locked;
        public RectTransform iconRoot;
        public float lockPopTime = -10f;
    }

    private readonly PlayerCursor[] cursors = { new PlayerCursor(), new PlayerCursor() };

    private Canvas menuCanvas;
    private TextMeshProUGUI[] optionTexts;
    private Image fadeImage;

    private bool isShowing;
    private bool isLoading;
    private float inputUnlockTime;

    // Who Enter and Escape count for: the last player to use their own buttons.
    private int lastActivePlayer = Player1;

    private bool IsSinglePlayer => GameManager.Instance != null && GameManager.Instance.IsSinglePlayer;

    private void Awake()
    {
        if (promptText != null)
        {
            promptText.gameObject.SetActive(false);
        }
    }

    // Called by GameManager once the winner's victory animation has played.
    public void ShowPrompt()
    {
        if (isShowing || isLoading)
        {
            return;
        }

        if (promptText != null)
        {
            promptText.gameObject.SetActive(false);
        }

        Cursor.visible = false;

        BuildMenu();

        bool singlePlayer = IsSinglePlayer;
        cursors[Player1].active = true;
        cursors[Player2].active = !singlePlayer;
        lastActivePlayer = Player1;

        for (int p = 0; p < PlayerCount; p++)
        {
            cursors[p].index = (int)Choice.Rematch;
            cursors[p].locked = false;
            cursors[p].lockPopTime = -10f;
        }

        CreateIcon(Player1, singlePlayer && !showIconInSinglePlayer);
        CreateIcon(Player2, singlePlayer);

        inputUnlockTime = Time.unscaledTime + inputDelay;
        isShowing = true;
        RefreshVisuals();
    }

    private void Update()
    {
        if (!isShowing)
        {
            return;
        }

        if (Cursor.visible)
        {
            Cursor.visible = false;
        }

        if (!isLoading && Time.unscaledTime >= inputUnlockTime)
        {
            HandleInput(Player1);

            if (!isLoading && cursors[Player2].active)
            {
                HandleInput(Player2);
            }
        }

        RefreshVisuals();
    }

    // ---------- Input ----------

    private void HandleInput(int player)
    {
        PlayerCursor cursor = cursors[player];
        if (!cursor.active)
        {
            return;
        }

        Keyboard keyboard = Keyboard.current;
        Gamepad gamepad = GetGamepad(player);

        bool up = false, down = false, confirm = false, back = false;

        // A player with their own controller uses only that controller, so
        // their keyboard keys and mouse buttons don't count.
        if (gamepad == null && player == Player1)
        {
            up = KeyPressed(keyboard, player1UpKey);
            down = KeyPressed(keyboard, player1DownKey);
            confirm = KeyPressed(keyboard, player1ConfirmKey);
            back = KeyPressed(keyboard, player1BackKey);
        }
        else if (gamepad == null)
        {
            up = KeyPressed(keyboard, player2UpKey);
            down = KeyPressed(keyboard, player2DownKey);

            Mouse mouse = Mouse.current;
            if (player2UsesMouseButtons && mouse != null)
            {
                confirm = mouse.leftButton.wasPressedThisFrame;
                back = mouse.rightButton.wasPressedThisFrame;
            }
        }

        if (gamepad != null)
        {
            up |= gamepad.dpad.up.wasPressedThisFrame || gamepad.leftStick.up.wasPressedThisFrame;
            down |= gamepad.dpad.down.wasPressedThisFrame || gamepad.leftStick.down.wasPressedThisFrame;
            confirm |= gamepad.buttonSouth.wasPressedThisFrame;
            back |= gamepad.buttonEast.wasPressedThisFrame;
        }

        if (up || down || confirm || back)
        {
            lastActivePlayer = player;
        }
        else if (player == lastActivePlayer)
        {
            // Enter and Escape are on the shared keyboard.
            confirm = KeyPressed(keyboard, sharedConfirmKey) || KeyPressed(keyboard, sharedConfirmKeyAlt);
            back = KeyPressed(keyboard, sharedBackKey);
        }

        if (back)
        {
            if (cursor.locked)
            {
                cursor.locked = false;
                MusicManager.Instance?.PlayMenuBack();
            }

            return;
        }

        if (cursor.locked)
        {
            return;
        }

        if (confirm)
        {
            cursor.locked = true;
            cursor.lockPopTime = Time.unscaledTime;
            MusicManager.Instance?.PlayMenuSelect();
            TryResolve();
            return;
        }

        if (up != down)
        {
            int count = OptionLabels.Length;
            cursor.index = (cursor.index + (up ? -1 : 1) + count) % count;
            MusicManager.Instance?.PlayMenuMove();
        }
    }

    // The same controller each player uses in the fight
    // (PlayerInputDeviceRouter): one controller belongs to Player 1, a second
    // to Player 2, and a player without one uses the keyboard.
    private static Gamepad GetGamepad(int player)
    {
        return PlayerInputDeviceRouter.GetGamepadForPlayer(player == Player1 ? Player.PlayerSlot.Player1 : Player.PlayerSlot.Player2);
    }

    private static bool KeyPressed(Keyboard keyboard, Key key)
    {
        if (keyboard == null || key == Key.None)
        {
            return false;
        }

        return keyboard[key].wasPressedThisFrame;
    }

    // ---------- Choosing ----------

    private void TryResolve()
    {
        int chosen = -1;

        for (int p = 0; p < PlayerCount; p++)
        {
            if (!cursors[p].active)
            {
                continue;
            }

            if (!cursors[p].locked)
            {
                return;
            }

            // The option further down the list wins; a tie is the same option.
            chosen = Mathf.Max(chosen, cursors[p].index);
        }

        if (chosen < 0)
        {
            return;
        }

        isLoading = true;
        StartCoroutine(FadeAndGo((Choice)chosen));
    }

    private IEnumerator FadeAndGo(Choice choice)
    {
        float duration = Mathf.Max(0.01f, fadeDuration);
        float t = 0f;

        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            SetFadeAlpha(Mathf.Clamp01(t / duration));
            yield return null;
        }

        SetFadeAlpha(1f);

        GameManager gameManager = GameManager.Instance;
        if (gameManager == null)
        {
            SceneManager.LoadScene(0);
            yield break;
        }

        switch (choice)
        {
            case Choice.Rematch:
                gameManager.Rematch();
                break;
            case Choice.StageSelect:
                gameManager.GoToStageSelection();
                break;
            case Choice.CharacterSelect:
                gameManager.GoToCharacterSelection();
                break;
            default:
                gameManager.GoToMainMenu();
                break;
        }
    }

    // ---------- Visuals ----------

    private void RefreshVisuals()
    {
        if (optionTexts == null)
        {
            return;
        }

        // Same blink as the main and pause menus (shared helper).
        float blinkAlpha = MenuOptionStyle.BlinkAlpha(blinkSpeed);

        for (int i = 0; i < optionTexts.Length; i++)
        {
            TextMeshProUGUI txt = optionTexts[i];
            if (txt == null)
            {
                continue;
            }

            bool anyoneHere = false;
            bool someoneStillChoosingHere = false;

            for (int p = 0; p < PlayerCount; p++)
            {
                if (!cursors[p].active || cursors[p].index != i)
                {
                    continue;
                }

                anyoneHere = true;
                if (!cursors[p].locked)
                {
                    someoneStillChoosingHere = true;
                }
            }

            // One blink per option, however many players are on it. It stops
            // once everyone on the option has confirmed it, and during the fade.
            bool blink = someoneStillChoosingHere && !isLoading;
            Color c = Color.black;
            c.a = blink ? blinkAlpha : 1f;
            txt.color = c;
            txt.rectTransform.localScale = Vector3.one * (anyoneHere ? selectedScale : unselectedScale);
        }

        for (int p = 0; p < PlayerCount; p++)
        {
            PositionIcon(p);
        }
    }

    private void PositionIcon(int player)
    {
        PlayerCursor cursor = cursors[player];
        if (cursor.iconRoot == null)
        {
            return;
        }

        TextMeshProUGUI txt = optionTexts[Mathf.Clamp(cursor.index, 0, optionTexts.Length - 1)];
        float textHalfWidth = txt.textBounds.size.x * 0.5f * txt.rectTransform.localScale.x;
        float side = player == Player1 ? -1f : 1f;
        float x = side * (textHalfWidth + iconGap + iconSize * 0.5f);

        cursor.iconRoot.anchoredPosition = new Vector2(x, txt.rectTransform.anchoredPosition.y);

        // Choosing: the icon breathes a little. Confirmed: it holds still, a bit
        // bigger, after a short pop.
        float scale;
        if (cursor.locked)
        {
            float pop = Mathf.Clamp01((Time.unscaledTime - cursor.lockPopTime) / 0.15f);
            scale = Mathf.Lerp(1.3f, 1.1f, pop);
        }
        else
        {
            scale = 1f + 0.05f * Mathf.Sin(Time.unscaledTime * 3f);
        }

        cursor.iconRoot.localScale = Vector3.one * scale;
    }

    private void SetFadeAlpha(float alpha)
    {
        if (fadeImage == null)
        {
            return;
        }

        Color c = fadeImage.color;
        c.a = alpha;
        fadeImage.color = c;
    }

    // ---------- Building the UI ----------

    private void BuildMenu()
    {
        if (menuCanvas != null)
        {
            return;
        }

        GameObject canvasObject = new GameObject("PostMatchMenu", typeof(RectTransform));
        canvasObject.transform.SetParent(transform, false);
        int uiLayer = LayerMask.NameToLayer("UI");
        if (uiLayer >= 0)
        {
            canvasObject.layer = uiLayer;
        }

        menuCanvas = canvasObject.AddComponent<Canvas>();
        menuCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        menuCanvas.overrideSorting = true;
        menuCanvas.sortingOrder = 100;

        // Same scaling as the main menu canvas (constant pixel size, scale 1).
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = 1f;
        // No GraphicRaycaster on purpose: the mouse can't hover or click anything.

        int count = OptionLabels.Length;
        // The main menu spaces its options 300 px apart. Four options keep that
        // spacing when the screen is tall enough, and close up a bit otherwise.
        float fitSpacing = (Screen.height - 2f * fontSize - 50f) / (count - 1);
        float spacing = Mathf.Min(optionSpacing, Mathf.Max(150f, fitSpacing));
        float top = spacing * (count - 1) * 0.5f;

        optionTexts = new TextMeshProUGUI[count];
        for (int i = 0; i < count; i++)
        {
            optionTexts[i] = CreateOptionText(canvasObject.transform, OptionLabels[i], top - i * spacing);
        }

        GameObject fadeObject = new GameObject("Fade", typeof(RectTransform));
        fadeObject.transform.SetParent(canvasObject.transform, false);
        RectTransform fadeRect = (RectTransform)fadeObject.transform;
        fadeRect.anchorMin = Vector2.zero;
        fadeRect.anchorMax = Vector2.one;
        fadeRect.offsetMin = Vector2.zero;
        fadeRect.offsetMax = Vector2.zero;
        fadeImage = fadeObject.AddComponent<Image>();
        fadeImage.color = new Color(0f, 0f, 0f, 0f);
        fadeImage.raycastTarget = false;
    }

    private TextMeshProUGUI CreateOptionText(Transform parent, string label, float y)
    {
        GameObject textObject = new GameObject(label, typeof(RectTransform));
        textObject.transform.SetParent(parent, false);

        RectTransform rect = (RectTransform)textObject.transform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(1200f, fontSize);
        rect.anchoredPosition = new Vector2(0f, y);

        TextMeshProUGUI txt = textObject.AddComponent<TextMeshProUGUI>();
        if (optionFont != null)
        {
            // The font's own material gives the yellow outline, and the black
            // text color makes the letters black inside, as on the main menu.
            txt.font = optionFont;
            txt.fontSharedMaterial = optionFont.material;
        }

        txt.text = label;
        txt.fontSize = fontSize;
        txt.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
        txt.alignment = TextAlignmentOptions.Center;
        txt.textWrappingMode = TextWrappingModes.NoWrap;
        txt.color = Color.black;
        txt.raycastTarget = false;
        txt.ForceMeshUpdate();

        return txt;
    }

    private void CreateIcon(int player, bool hidden)
    {
        PlayerCursor cursor = cursors[player];

        if (cursor.iconRoot != null)
        {
            Destroy(cursor.iconRoot.gameObject);
            cursor.iconRoot = null;
        }

        if (hidden || menuCanvas == null)
        {
            return;
        }

        string selection = "None";
        if (GameManager.Instance != null)
        {
            selection = player == Player1
                ? GameManager.Instance.GetPlayer1Selection()
                : GameManager.Instance.GetPlayer2Selection();
        }

        GameObject root = new GameObject(player == Player1 ? "Player1Icon" : "Player2Icon", typeof(RectTransform));
        root.transform.SetParent(menuCanvas.transform, false);
        // Keep the icons under the fade.
        if (fadeImage != null)
        {
            root.transform.SetSiblingIndex(fadeImage.transform.GetSiblingIndex());
        }

        RectTransform rootRect = (RectTransform)root.transform;
        rootRect.anchorMin = new Vector2(0.5f, 0.5f);
        rootRect.anchorMax = new Vector2(0.5f, 0.5f);
        rootRect.pivot = new Vector2(0.5f, 0.5f);
        rootRect.sizeDelta = new Vector2(iconSize, iconSize);

        Texture face = GetCharacterIcon(selection);
        if (face != null)
        {
            CreateRawImage(root.transform, "Character", face);
        }

        Texture ring = player == Player1 ? player1Ring : player2Ring;
        if (ring != null)
        {
            CreateRawImage(root.transform, "Ring", ring);
        }

        cursor.iconRoot = rootRect;
    }

    private static void CreateRawImage(Transform parent, string name, Texture texture)
    {
        GameObject imageObject = new GameObject(name, typeof(RectTransform));
        imageObject.transform.SetParent(parent, false);

        RectTransform rect = (RectTransform)imageObject.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        RawImage image = imageObject.AddComponent<RawImage>();
        image.texture = texture;
        image.raycastTarget = false;
    }

    private Texture GetCharacterIcon(string selection)
    {
        switch (selection)
        {
            case "Batman":
                return batmanIcon;
            case "Joker":
                return jokerIcon;
            case "RedHood":
                return redHoodIcon;
            default:
                return null;
        }
    }
}
