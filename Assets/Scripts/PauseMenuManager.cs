using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

// Pause menu, keyboard and controller only.
// - Escape (or a controller's Start) opens and closes it.
// - Each player chooses and goes back with their own buttons: Player 1 C / V,
//   Player 2 left / right click (only the mouse buttons, never the pointer),
//   or their controller. Escape works for whoever holds the menu. Enter doesn't,
//   because it's Player 2's grab key in the fight.
// - The options look and sound like the main menu (MenuOptionStyle).
// - One player drives it at a time (MenuPlayerLock): the first player to press
//   one of their menu keys takes it; the other player can take over after the
//   owner has been idle for lockInactivitySeconds, or once an option is chosen.
// - In single player, Player 2's keys and controller do nothing here.
public class PauseMenuManager : MonoBehaviour
{
    public static bool IsPaused { get; private set; }
    public static bool IsPauseDisabled { get; private set; }

    // Frame the menu closed on. The controller button that closes the menu is
    // also an attack button, so players ignore input on that frame.
    public static int ResumedFrame { get; private set; } = -1;
    public static bool IsPausedOrJustResumed => IsPaused || ResumedFrame == Time.frameCount;

    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject hudObject;

    // Options from top to bottom. Each button's On Click runs when its option is
    // chosen. The buttons themselves are switched off so the mouse can't use them.
    [SerializeField] private Button[] buttons;
    [SerializeField] private TextMeshProUGUI[] buttonTexts;

    [SerializeField] private int mainMenuSceneIndex = 0;

    [Header("Look (same as the main menu)")]
    [SerializeField] private MenuOptionStyle optionStyle = new MenuOptionStyle();

    [Header("Player control")]
    [Tooltip("Seconds the player holding the menu can stay idle before the other player can take it.")]
    [SerializeField] private float lockInactivitySeconds = 3f;
    [Tooltip("Short wait after the menu opens before it reads keys, like the main menu.")]
    [SerializeField] private float optionInputCooldown = 0.2f;

    [Header("Hint")]
    [Tooltip("The HUD text that says Press \"esc\" to pause. A copy is shown while paused.")]
    [SerializeField] private TextMeshProUGUI pauseHintSource;
    [SerializeField] private string pausedHintMessage = "Press \"esc\" to return";

    private int currentIndex;
    private float inputUnlockTime;
    private MenuPlayerLock playerLock;
    private TextMeshProUGUI pausedHint;

    private void Awake()
    {
        playerLock = new MenuPlayerLock(lockInactivitySeconds);
        ApplyMainMenuLook();
        optionStyle.Setup(buttonTexts);
        DisableMouseOnMenu();
        CreatePausedHint();
    }

    private void Start()
    {
        ResumeGame();

        if (pausePanel != null)
            pausePanel.SetActive(false);

        if (hudObject != null)
            hudObject.SetActive(true);
    }

    private void Update()
    {
        if (IsPauseDisabled)
            return;

        if (SceneManager.GetActiveScene().name != "FightScene")
            return;

        if (!IsPaused)
        {
            HandleOpenInput();
            return;
        }

        playerLock.InactivitySeconds = lockInactivitySeconds;
        optionStyle.Tick();
        HandleMenuInput();
    }

    // Escape is on the keyboard: it counts only when the keyboard belongs to a
    // player who may use the menu. In single player with Player 1 on a
    // controller, the keyboard is the human Player 2's, who may not.
    private static bool KeyboardMayUseEscape =>
        MenuInput.UsesKeyboard(Player.PlayerSlot.Player1)
        || (!MenuPlayerLock.IsSinglePlayer && MenuInput.UsesKeyboard(Player.PlayerSlot.Player2));

    private void HandleOpenInput()
    {
        if (MenuInput.EscapePressed() && KeyboardMayUseEscape)
        {
            PauseGame();
            return;
        }

        if (MenuInput.StartPressed(Player.PlayerSlot.Player1))
        {
            OpenFor(Player.PlayerSlot.Player1);
            return;
        }

        if (MenuPlayerLock.IsPlayerAllowed(Player.PlayerSlot.Player2) && MenuInput.StartPressed(Player.PlayerSlot.Player2))
            OpenFor(Player.PlayerSlot.Player2);
    }

    // A player who opens the menu with their own controller holds it first.
    private void OpenFor(Player.PlayerSlot slot)
    {
        PauseGame();
        playerLock.TryUse(slot);
    }

    private void HandleMenuInput()
    {
        // Escape is on the shared keyboard: it closes the menu for the keyboard
        // player who holds it, or for anyone when nobody holds it.
        if (MenuInput.EscapePressed() && KeyboardMayUseEscape)
        {
            Player.PlayerSlot? keyboardSlot = MenuInput.SharedKeyboardSlot(playerLock);
            if (keyboardSlot.HasValue || !playerLock.HasOwner)
            {
                CloseWithBackSound();
                return;
            }

            MusicManager.Instance?.PlayMenuError();
        }

        if (Time.unscaledTime < inputUnlockTime)
            return;

        if (HandlePlayer(Player.PlayerSlot.Player1))
            return;

        if (HandlePlayer(Player.PlayerSlot.Player2))
            return;

        // Enter doesn't choose here: in the fight it's Player 2's grab key, so a
        // grab pressed as the menu opened (or by Player 2 in single player) used
        // to pick an option. Each player chooses with their own button.
    }

    // Returns true when the menu closed or an option was chosen.
    private bool HandlePlayer(Player.PlayerSlot slot)
    {
        if (!MenuPlayerLock.IsPlayerAllowed(slot))
            return false;

        bool start = MenuInput.StartPressed(slot);
        bool back = MenuInput.BackPressed(slot);
        bool confirm = MenuInput.ConfirmPressed(slot);
        bool up = MenuInput.UpPressed(slot);
        bool down = MenuInput.DownPressed(slot);

        if (!start && !back && !confirm && !up && !down)
            return false;

        if (!playerLock.TryUse(slot))
        {
            // The other player holds the menu for now.
            MusicManager.Instance?.PlayMenuError();
            return false;
        }

        if (start || back)
        {
            CloseWithBackSound();
            return true;
        }

        if (confirm)
        {
            ConfirmSelection();
            return true;
        }

        if (up)
            MoveSelection(-1);
        else if (down)
            MoveSelection(1);

        return false;
    }

    private void MoveSelection(int direction)
    {
        if (buttonTexts == null || buttonTexts.Length == 0)
            return;

        currentIndex += direction;

        if (currentIndex < 0)
            currentIndex = buttonTexts.Length - 1;
        else if (currentIndex >= buttonTexts.Length)
            currentIndex = 0;

        MusicManager.Instance?.PlayMenuMove();
        optionStyle.Select(currentIndex);
    }

    private void ConfirmSelection()
    {
        if (buttons == null || currentIndex < 0 || currentIndex >= buttons.Length || buttons[currentIndex] == null)
            return;

        MusicManager.Instance?.PlayMenuSelect();
        playerLock.Release();
        buttons[currentIndex].onClick.Invoke();
    }

    private void CloseWithBackSound()
    {
        MusicManager.Instance?.PlayMenuBack();
        ResumeGame();
    }

    public void PauseGame()
    {
        if (IsPauseDisabled)
            return;

        if (pausePanel != null)
            pausePanel.SetActive(true);

        if (hudObject != null)
            hudObject.SetActive(false);

        Time.timeScale = 0f;
        IsPaused = true;

        MusicManager.Instance?.PlayMenuSelect();

        playerLock?.Release();
        inputUnlockTime = Time.unscaledTime + optionInputCooldown;

        // The top option (Return) is highlighted first.
        currentIndex = 0;
        optionStyle.Select(currentIndex);

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        MouseBlocker.Apply();
    }

    public void ResumeGame()
    {
        if (pausePanel != null)
            pausePanel.SetActive(false);

        if (hudObject != null)
            hudObject.SetActive(true);

        if (IsPaused)
            ResumedFrame = Time.frameCount;

        Time.timeScale = 1f;
        IsPaused = false;

        playerLock?.Release();
        optionStyle.Restore();
    }

    public static void SetPauseDisabled(bool disabled)
    {
        IsPauseDisabled = disabled;

        if (disabled)
        {
            PauseMenuManager manager = FindAnyObjectByType<PauseMenuManager>();
            if (manager != null)
            {
                manager.ResumeGame();
            }

            IsPaused = false;
            Time.timeScale = 1f;
        }
    }

    public void OnReturnButton()
    {
        ResumeGame();
    }

    public void OnBackToMenuButton()
    {
        ResumeGame();
        SceneManager.LoadScene(mainMenuSceneIndex);
    }

    // Same look as the main menu's options: the font's own material (yellow
    // outline) with black letters inside.
    private void ApplyMainMenuLook()
    {
        if (buttonTexts == null)
            return;

        foreach (TextMeshProUGUI text in buttonTexts)
        {
            if (text == null)
                continue;

            if (text.font != null)
                text.fontSharedMaterial = text.font.material;

            text.color = new Color(0f, 0f, 0f, text.color.a);
        }
    }

    // The options are plain text: no clicks, no hover tint, and nothing in the
    // menu catches the mouse. Each button's On Click still runs when its option
    // is chosen with the keyboard or a controller.
    private void DisableMouseOnMenu()
    {
        if (pausePanel == null)
            return;

        foreach (Selectable selectable in pausePanel.GetComponentsInChildren<Selectable>(true))
            selectable.enabled = false;

        foreach (Graphic graphic in pausePanel.GetComponentsInChildren<Graphic>(true))
            graphic.raycastTarget = false;
    }

    // While paused the HUD is hidden, so a copy of its hint is shown on the
    // pause screen, in the same place and style, with the new message.
    private void CreatePausedHint()
    {
        if (pausePanel == null)
            return;

        if (pauseHintSource == null && hudObject != null)
        {
            foreach (TextMeshProUGUI text in hudObject.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (text.text != null && text.text.ToLowerInvariant().Contains("to pause"))
                {
                    pauseHintSource = text;
                    break;
                }
            }
        }

        if (pauseHintSource == null)
            return;

        GameObject copy = Instantiate(pauseHintSource.gameObject, pausePanel.transform, false);
        copy.name = "Esc to return";
        copy.transform.SetAsLastSibling();

        pausedHint = copy.GetComponent<TextMeshProUGUI>();
        if (pausedHint != null)
        {
            pausedHint.text = pausedHintMessage;
            pausedHint.raycastTarget = false;
        }
    }

    private void OnDisable()
    {
        Time.timeScale = 1f;
        IsPaused = false;
        IsPauseDisabled = false;
    }
}
