using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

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
    [SerializeField] private Button[] buttons;
    [SerializeField] private TextMeshProUGUI[] buttonTexts;

    [SerializeField] private int mainMenuSceneIndex = 0;

    private int currentIndex;
    private float blinkSpeed = 5f;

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

        Keyboard keyboard = Keyboard.current;

        // Escape or any controller's Start (Options/Menu) button opens and closes the menu.
        bool togglePressed = (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) || AnyGamepadPressed(g => g.startButton);
        if (togglePressed)
        {
            if (IsPaused) ResumeGame();
            else PauseGame();
            return;
        }

        if (!IsPaused)
            return;

        bool upPressed = (keyboard != null && keyboard.wKey.wasPressedThisFrame)
            || AnyGamepadPressed(g => g.dpad.up)
            || AnyGamepadPressed(g => g.leftStick.up);

        bool downPressed = (keyboard != null && keyboard.sKey.wasPressedThisFrame)
            || AnyGamepadPressed(g => g.dpad.down)
            || AnyGamepadPressed(g => g.leftStick.down);

        bool confirmPressed = (keyboard != null && keyboard.enterKey.wasPressedThisFrame)
            || AnyGamepadPressed(g => g.buttonSouth);

        // The controller's right button closes the menu, like Escape.
        bool backPressed = AnyGamepadPressed(g => g.buttonEast);

        if (upPressed && buttons.Length > 0)
        {
            currentIndex--;
            if (currentIndex < 0) currentIndex = buttons.Length - 1;

            MusicManager.Instance?.PlayMenuMove();
            UpdateSelection();
        }

        if (downPressed && buttons.Length > 0)
        {
            currentIndex++;
            if (currentIndex >= buttons.Length) currentIndex = 0;

            MusicManager.Instance?.PlayMenuMove();
            UpdateSelection();
        }

        if (confirmPressed && buttons.Length > 0)
        {
            MusicManager.Instance?.PlayMenuSelect();
            buttons[currentIndex].onClick.Invoke();
            return;
        }

        if (backPressed)
        {
            ResumeGame();
            return;
        }

        HandleBlink();
    }

    private static bool AnyGamepadPressed(System.Func<Gamepad, UnityEngine.InputSystem.Controls.ButtonControl> getButton)
    {
        foreach (Gamepad gamepad in Gamepad.all)
        {
            if (gamepad == null) continue;

            var button = getButton(gamepad);
            if (button != null && button.wasPressedThisFrame)
                return true;
        }

        return false;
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

        currentIndex = 1;
        UpdateSelection();
    }

    private void UpdateSelection()
    {
        for (int i = 0; i < buttons.Length; i++)
        {
            if (i == currentIndex)
                buttons[i].Select();

            if (buttonTexts[i] != null)
                buttonTexts[i].alpha = 1f;
        }
    }

    private void HandleBlink()
    {
        for (int i = 0; i < buttonTexts.Length; i++)
        {
            if (buttonTexts[i] == null) continue;

            if (i == currentIndex)
            {
                float alpha = (Mathf.Sin(Time.unscaledTime * blinkSpeed) + 1f) / 2f;
                buttonTexts[i].alpha = alpha;
            }
            else
            {
                buttonTexts[i].alpha = 1f;
            }
        }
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

    private void OnDisable()
    {
        Time.timeScale = 1f;
        IsPaused = false;
        IsPauseDisabled = false;
    }
}