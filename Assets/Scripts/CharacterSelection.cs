using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class CharacterSelection : MonoBehaviour
{
    [System.Serializable]
    private class PlayerInputBindings
    {
        public InputActionReference up;
        public InputActionReference down;
        public InputActionReference left;
        public InputActionReference right;
        public InputActionReference select;
        public InputActionReference deselect;
    }

    [System.Serializable]
    private class CharacterSlot
    {
        public string characterName;
        public Texture icon;
        public RawImage characterImage;
        public RawImage player1Marker;
        public RawImage player2Marker;
    }

    [Header("Input")]
    [SerializeField] private PlayerInputBindings player1Input;
    [SerializeField] private PlayerInputBindings player2Input;
    [SerializeField] private InputActionReference backAction;

    [Header("Slots")]
    [SerializeField] private CharacterSlot[] characterSlots = new CharacterSlot[4];

    [Header("UI Text")]
    [SerializeField] private TextMeshProUGUI player1SelectText;
    [SerializeField] private TextMeshProUGUI player1DeselectText;
    [SerializeField] private TextMeshProUGUI player2SelectText;
    [SerializeField] private TextMeshProUGUI player2DeselectText;

    [Header("Player 1 Preview")]
    [SerializeField] private RawImage player1Icon;
    [SerializeField] private TextMeshProUGUI player1Name;

    [Header("Player 2 Preview")]
    [SerializeField] private RawImage player2Icon;
    [SerializeField] private TextMeshProUGUI player2Name;

    [Header("Difficulty UI")]
    [SerializeField] private GameObject difficultyCanvas;
    [SerializeField] private TextMeshProUGUI normalDifficultyText;
    [SerializeField] private TextMeshProUGUI hardDifficultyText;
    [SerializeField] private float selectedScale = 1.15f;
    [SerializeField] private float unselectedScale = 1f;
    [SerializeField] private float blinkSpeed = 4f;

    private Vector2Int player1Position = new Vector2Int(0, 0);
    private Vector2Int player2Position = new Vector2Int(1, 1);
    private bool player1Selected;
    private bool player2Selected;
    private bool isTransitioning;
    private bool isDifficultySelectionActive;
    private int difficultyIndex;

    // Single player: after Player 1 picks a fighter, Player 1 moves the CPU's
    // cursor and picks the CPU's fighter, then the difficulty.
    private bool isChoosingCpuFighter;

    // The back key and a player's deselect button can be the same button on a
    // controller (B / Circle). Back is handled after the frame's input, so a
    // deselect in the same frame wins and the back press is ignored.
    private bool backRequested;
    private int lastDeselectFrame = -1;
    private int lastSelectFrame = -1;

    private TextMeshProUGUI[] difficultyTexts;
    private Vector3[] difficultyBaseScales;
    private Color[] difficultyBaseColors;
    private Coroutine difficultyBlinkCoroutine;

    private bool IsSinglePlayer => GameManager.Instance != null && GameManager.Instance.IsSinglePlayer;

    private void Awake()
    {
        ValidateGameManager();
        player1Selected = false;
        player2Selected = false;
        isDifficultySelectionActive = false;
        difficultyIndex = 0;

        if (difficultyCanvas != null)
            difficultyCanvas.SetActive(false);

        if (normalDifficultyText != null)
            normalDifficultyText.gameObject.SetActive(false);

        if (hardDifficultyText != null)
            hardDifficultyText.gameObject.SetActive(false);

        CacheDifficultyData();
    }

    private void OnEnable()
    {
        ApplyInputRouting();
        InputSystem.onDeviceChange += OnDeviceChange;

        BindAction(player1Input.up, OnPlayer1UpPerformed);
        BindAction(player1Input.down, OnPlayer1DownPerformed);
        BindAction(player1Input.left, OnPlayer1LeftPerformed);
        BindAction(player1Input.right, OnPlayer1RightPerformed);
        BindAction(player1Input.select, OnPlayer1SelectPerformed);
        BindAction(player1Input.deselect, OnPlayer1DeselectPerformed);

        BindAction(player2Input.up, OnPlayer2UpPerformed);
        BindAction(player2Input.down, OnPlayer2DownPerformed);
        BindAction(player2Input.left, OnPlayer2LeftPerformed);
        BindAction(player2Input.right, OnPlayer2RightPerformed);
        BindAction(player2Input.select, OnPlayer2SelectPerformed);
        BindAction(player2Input.deselect, OnPlayer2DeselectPerformed);

        BindAction(backAction, OnBackPerformed);

        RefreshMarkers();
        UpdateUIText();
        UpdatePlayerPreview();
        RefreshDifficultyUI();
    }

    private void OnDisable()
    {
        InputSystem.onDeviceChange -= OnDeviceChange;

        UnbindAction(player1Input.up, OnPlayer1UpPerformed);
        UnbindAction(player1Input.down, OnPlayer1DownPerformed);
        UnbindAction(player1Input.left, OnPlayer1LeftPerformed);
        UnbindAction(player1Input.right, OnPlayer1RightPerformed);
        UnbindAction(player1Input.select, OnPlayer1SelectPerformed);
        UnbindAction(player1Input.deselect, OnPlayer1DeselectPerformed);

        UnbindAction(player2Input.up, OnPlayer2UpPerformed);
        UnbindAction(player2Input.down, OnPlayer2DownPerformed);
        UnbindAction(player2Input.left, OnPlayer2LeftPerformed);
        UnbindAction(player2Input.right, OnPlayer2RightPerformed);
        UnbindAction(player2Input.select, OnPlayer2SelectPerformed);
        UnbindAction(player2Input.deselect, OnPlayer2DeselectPerformed);

        UnbindAction(backAction, OnBackPerformed);

        StopDifficultyBlink();
    }

    private static void BindAction(InputActionReference actionReference, System.Action<InputAction.CallbackContext> onPerformed)
    {
        if (actionReference == null || actionReference.action == null) return;
        actionReference.action.performed += onPerformed;
        actionReference.action.Enable();
    }

    private static void UnbindAction(InputActionReference actionReference, System.Action<InputAction.CallbackContext> onPerformed)
    {
        if (actionReference == null || actionReference.action == null) return;
        actionReference.action.performed -= onPerformed;
    }

    private void ApplyInputRouting()
    {
        ApplyBindingsForPlayer(player1Input, Player.PlayerSlot.Player1);
        ApplyBindingsForPlayer(player2Input, Player.PlayerSlot.Player2, false);
        // Back (Escape / Player 1's controller) was only routed on other screens,
        // so plugging a controller in or out here left it on the old devices.
        PlayerInputDeviceRouter.AssignSharedKeyDevices(backAction, Player.PlayerSlot.Player1);
    }

    private static void ApplyBindingsForPlayer(PlayerInputBindings bindings, Player.PlayerSlot slot, bool includeKeyboardAndMouseForPlayerOne = true)
    {
        if (bindings == null)
        {
            return;
        }

        PlayerInputDeviceRouter.AssignDevices(bindings.up, slot, includeKeyboardAndMouseForPlayerOne);
        PlayerInputDeviceRouter.AssignDevices(bindings.down, slot, includeKeyboardAndMouseForPlayerOne);
        PlayerInputDeviceRouter.AssignDevices(bindings.left, slot, includeKeyboardAndMouseForPlayerOne);
        PlayerInputDeviceRouter.AssignDevices(bindings.right, slot, includeKeyboardAndMouseForPlayerOne);
        PlayerInputDeviceRouter.AssignDevices(bindings.select, slot, includeKeyboardAndMouseForPlayerOne);
        PlayerInputDeviceRouter.AssignDevices(bindings.deselect, slot, includeKeyboardAndMouseForPlayerOne);
    }

    private void OnDeviceChange(InputDevice device, InputDeviceChange change)
    {
        if (device is not Gamepad && device is not Keyboard && device is not Mouse)
        {
            return;
        }

        switch (change)
        {
            case InputDeviceChange.Added:
            case InputDeviceChange.Removed:
            case InputDeviceChange.Disconnected:
            case InputDeviceChange.Reconnected:
            case InputDeviceChange.Enabled:
            case InputDeviceChange.Disabled:
            case InputDeviceChange.ConfigurationChanged:
                ApplyInputRouting();
                break;
        }
    }

    private void OnPlayer1UpPerformed(InputAction.CallbackContext context)
    {
        if (isDifficultySelectionActive)
        {
            SetDifficulty(0);
            return;
        }

        if (isChoosingCpuFighter)
        {
            MovePlayer(ref player2Position, player1Position, false, new Vector2Int(0, -1));
            return;
        }

        MovePlayer(ref player1Position, player2Position, player1Selected, new Vector2Int(0, -1));
    }

    private void OnPlayer1DownPerformed(InputAction.CallbackContext context)
    {
        if (isDifficultySelectionActive)
        {
            SetDifficulty(1);
            return;
        }

        if (isChoosingCpuFighter)
        {
            MovePlayer(ref player2Position, player1Position, false, new Vector2Int(0, 1));
            return;
        }

        MovePlayer(ref player1Position, player2Position, player1Selected, new Vector2Int(0, 1));
    }

    private void OnPlayer1LeftPerformed(InputAction.CallbackContext context)
    {
        if (isDifficultySelectionActive)
        {
            SetDifficulty(0);
            return;
        }

        if (isChoosingCpuFighter)
        {
            MovePlayer(ref player2Position, player1Position, false, Vector2Int.left);
            return;
        }

        MovePlayer(ref player1Position, player2Position, player1Selected, Vector2Int.left);
    }

    private void OnPlayer1RightPerformed(InputAction.CallbackContext context)
    {
        if (isDifficultySelectionActive)
        {
            SetDifficulty(1);
            return;
        }

        if (isChoosingCpuFighter)
        {
            MovePlayer(ref player2Position, player1Position, false, Vector2Int.right);
            return;
        }

        MovePlayer(ref player1Position, player2Position, player1Selected, Vector2Int.right);
    }

    private void OnPlayer2UpPerformed(InputAction.CallbackContext context)
    {
        if (IsSinglePlayer) return;
        if (isDifficultySelectionActive) return;
        MovePlayer(ref player2Position, player1Position, player2Selected, new Vector2Int(0, -1));
    }

    private void OnPlayer2DownPerformed(InputAction.CallbackContext context)
    {
        if (IsSinglePlayer) return;
        if (isDifficultySelectionActive) return;
        MovePlayer(ref player2Position, player1Position, player2Selected, new Vector2Int(0, 1));
    }

    private void OnPlayer2LeftPerformed(InputAction.CallbackContext context)
    {
        if (IsSinglePlayer) return;
        if (isDifficultySelectionActive) return;
        MovePlayer(ref player2Position, player1Position, player2Selected, Vector2Int.left);
    }

    private void OnPlayer2RightPerformed(InputAction.CallbackContext context)
    {
        if (IsSinglePlayer) return;
        if (isDifficultySelectionActive) return;
        MovePlayer(ref player2Position, player1Position, player2Selected, Vector2Int.right);
    }

    private void OnPlayer1SelectPerformed(InputAction.CallbackContext context)
    {
        if (isTransitioning) return;

        // On a controller the choose button is also the back button: a press
        // that chooses must not also take the choice back (see Update).
        if (isDifficultySelectionActive)
        {
            lastSelectFrame = Time.frameCount;
            ConfirmDifficulty();
            return;
        }

        if (isChoosingCpuFighter)
        {
            if (IsBlockedSelection(player2Position)) return;

            lastSelectFrame = Time.frameCount;
            isChoosingCpuFighter = false;
            player2Selected = true;
            MusicManager.Instance?.PlayMenuSelect();

            RegisterSelection();
            RefreshMarkers();
            UpdateUIText();
            UpdatePlayerPreview();
            TryLoadNextScene();
            return;
        }

        if (player1Selected) return;
        if (IsBlockedSelection(player1Position)) return;

        lastSelectFrame = Time.frameCount;
        player1Selected = true;
        MusicManager.Instance?.PlayMenuSelect();

        if (IsSinglePlayer)
        {
            StartChoosingCpuFighter();
            RegisterSelection();
            UpdateUIText();
            UpdatePlayerPreview();
            return;
        }

        RegisterSelection();
        UpdateUIText();
        UpdatePlayerPreview();
        TryLoadNextScene();
    }

    private void OnPlayer2SelectPerformed(InputAction.CallbackContext context)
    {
        if (IsSinglePlayer) return;
        if (isTransitioning) return;
        if (isDifficultySelectionActive) return;
        if (player2Selected) return;
        if (IsBlockedSelection(player2Position)) return;

        lastSelectFrame = Time.frameCount;
        player2Selected = true;
        MusicManager.Instance?.PlayMenuSelect();

        RegisterSelection();
        UpdateUIText();
        UpdatePlayerPreview();
        TryLoadNextScene();
    }

    private void OnPlayer1DeselectPerformed(InputAction.CallbackContext context)
    {
        if (isTransitioning) return;
        if (StepBackInSinglePlayer())
        {
            lastDeselectFrame = Time.frameCount;
            return;
        }

        if (isDifficultySelectionActive) return;
        if (!player1Selected) return;

        lastDeselectFrame = Time.frameCount;
        player1Selected = false;
        MusicManager.Instance?.PlayMenuBack();

        RegisterSelection();
        UpdateUIText();
    }

    // Single player steps back one screen at a time: difficulty -> CPU's
    // fighter -> Player 1's fighter. Returns false when there's nothing to undo.
    private bool StepBackInSinglePlayer()
    {
        if (!IsSinglePlayer) return false;

        if (isDifficultySelectionActive)
        {
            HideDifficultySelection();
            player2Selected = false;
            isChoosingCpuFighter = true;
        }
        else if (isChoosingCpuFighter)
        {
            isChoosingCpuFighter = false;
            player1Selected = false;
            player2Selected = false;
        }
        else
        {
            return false;
        }

        MusicManager.Instance?.PlayMenuBack();
        RegisterSelection();
        RefreshMarkers();
        UpdateUIText();
        UpdatePlayerPreview();
        return true;
    }

    private void StartChoosingCpuFighter()
    {
        isChoosingCpuFighter = true;
        player2Selected = false;

        // Start the CPU's cursor on a free fighter next to Player 1's.
        if (player2Position == player1Position || IsBlockedName(GetCharacterName(player2Position)))
        {
            AssignRandomPlayer2();
        }

        RefreshMarkers();
    }

    private static bool IsBlockedName(string characterName)
    {
        return string.Equals(characterName, "Blocked", System.StringComparison.OrdinalIgnoreCase);
    }

    private void OnPlayer2DeselectPerformed(InputAction.CallbackContext context)
    {
        if (IsSinglePlayer) return;
        if (isDifficultySelectionActive) return;
        if (!player2Selected) return;

        lastDeselectFrame = Time.frameCount;
        player2Selected = false;
        MusicManager.Instance?.PlayMenuBack();

        RegisterSelection();
        UpdateUIText();
    }

    private void OnBackPerformed(InputAction.CallbackContext context)
    {
        if (isTransitioning) return;
        backRequested = true;
    }

    // Back is handled here, after all of the frame's input callbacks ran.
    private void Update()
    {
        if (!backRequested) return;
        backRequested = false;

        if (isTransitioning) return;

        // The same controller button just took back a fighter: that's all it does.
        if (lastDeselectFrame == Time.frameCount) return;
        // ...or it just chose one (the choose button is the back button on a controller).
        if (lastSelectFrame == Time.frameCount) return;

        if (StepBackInSinglePlayer()) return;

        // With a fighter chosen, back first takes the choices back,
        // and only leaves the screen when nothing is chosen.
        if (player1Selected || player2Selected)
        {
            player1Selected = false;
            player2Selected = false;
            MusicManager.Instance?.PlayMenuBack();
            RegisterSelection();
            UpdateUIText();
            return;
        }

        LeaveToPreviousScene();
    }

    private void LeaveToPreviousScene()
    {
        MusicManager.Instance?.PlayMenuBack();

        if (GameManager.Instance != null)
            GameManager.Instance.ClearSelections();

        isTransitioning = true;

        int previousSceneIndex = SceneManager.GetActiveScene().buildIndex - 1;

        if (previousSceneIndex >= 0)
            SceneManager.LoadScene(previousSceneIndex);
        else
            isTransitioning = false;
    }

    private void MovePlayer(ref Vector2Int currentPosition, Vector2Int otherPlayerPosition, bool isSelected, Vector2Int delta)
    {
        if (isSelected) return;

        Vector2Int nextPosition = currentPosition + delta;

        if (nextPosition.x < 0 || nextPosition.x > 1 || nextPosition.y < 0 || nextPosition.y > 1)
            return;

        if ((!IsSinglePlayer || isChoosingCpuFighter) && nextPosition == otherPlayerPosition)
            return;

        currentPosition = nextPosition;

        MusicManager.Instance?.PlayMenuMove();

        RefreshMarkers();
        UpdatePlayerPreview();
    }

    private void AssignRandomPlayer2()
    {
        List<int> availableSlots = new List<int>();

        int player1Index = player1Position.y * 2 + player1Position.x;

        for (int i = 0; i < characterSlots.Length; i++)
        {
            CharacterSlot slot = characterSlots[i];
            if (slot == null) continue;

            if (IsBlockedName(slot.characterName))
                continue;

            if (i == player1Index)
                continue;

            availableSlots.Add(i);
        }

        if (availableSlots.Count == 0) return;

        int randomIndex = availableSlots[Random.Range(0, availableSlots.Count)];
        player2Position = new Vector2Int(randomIndex % 2, randomIndex / 2);
    }

    private void RegisterSelection()
    {
        if (GameManager.Instance == null) return;

        GameManager.Instance.SetPlayer1Selection(player1Selected ? GetCharacterName(player1Position) : "None");

        GameManager.Instance.SetPlayer2Selection(player2Selected ? GetCharacterName(player2Position) : "None");
    }

    private string GetCharacterName(Vector2Int position)
    {
        int index = position.y * 2 + position.x;

        if (index < 0 || index >= characterSlots.Length)
            return "None";

        CharacterSlot slot = characterSlots[index];

        if (slot == null)
            return "None";

        return slot.characterName;
    }

    private bool IsBlockedSelection(Vector2Int position)
    {
        if (GetCharacterName(position) != "Blocked")
            return false;

        MusicManager.Instance?.PlayMenuError();
        return true;
    }

    private void TryLoadNextScene()
    {
        if (isTransitioning) return;

        if (IsSinglePlayer)
        {
            if (!player1Selected || !player2Selected) return;
            ShowDifficultySelection();
            return;
        }

        if (!player1Selected || !player2Selected)
            return;

        LoadNextScene();
    }

    private void ShowDifficultySelection()
    {
        isDifficultySelectionActive = true;
        difficultyIndex = 0;

        if (difficultyCanvas != null)
            difficultyCanvas.SetActive(true);

        if (normalDifficultyText != null)
            normalDifficultyText.gameObject.SetActive(true);

        if (hardDifficultyText != null)
            hardDifficultyText.gameObject.SetActive(true);

        RefreshDifficultyUI();
    }

    private void HideDifficultySelection()
    {
        isDifficultySelectionActive = false;
        StopDifficultyBlink();

        if (difficultyCanvas != null)
            difficultyCanvas.SetActive(false);

        if (normalDifficultyText != null)
            normalDifficultyText.gameObject.SetActive(false);

        if (hardDifficultyText != null)
            hardDifficultyText.gameObject.SetActive(false);
    }

    private void SetDifficulty(int index)
    {
        if (index < 0 || index > 1)
            return;

        if (difficultyIndex == index)
            return;

        difficultyIndex = index;
        MusicManager.Instance?.PlayMenuMove();
        RefreshDifficultyUI();
    }

    private void ConfirmDifficulty()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetEnemyDifficulty(difficultyIndex == 0 ? EnemyDifficulty.Normal : EnemyDifficulty.Hard);
        }

        MusicManager.Instance?.PlayMenuSelect();

        isDifficultySelectionActive = false;
        StopDifficultyBlink();

        LoadNextScene();
    }

    private void LoadNextScene()
    {
        if (isTransitioning) return;

        isTransitioning = true;

        int nextSceneIndex = SceneManager.GetActiveScene().buildIndex + 1;

        if (nextSceneIndex < SceneManager.sceneCountInBuildSettings)
            SceneManager.LoadScene(nextSceneIndex);
        else
            isTransitioning = false;
    }

    private void RefreshDifficultyUI()
    {
        if (difficultyTexts == null || difficultyTexts.Length == 0)
            return;

        for (int i = 0; i < difficultyTexts.Length; i++)
        {
            TextMeshProUGUI txt = difficultyTexts[i];
            if (txt == null) continue;

            if (i == difficultyIndex)
            {
                txt.transform.localScale = difficultyBaseScales[i] * selectedScale;
            }
            else
            {
                txt.transform.localScale = difficultyBaseScales[i] * unselectedScale;
                txt.color = difficultyBaseColors[i];
            }
        }

        StartDifficultyBlink();
    }

    private void StartDifficultyBlink()
    {
        StopDifficultyBlink();
        difficultyBlinkCoroutine = StartCoroutine(BlinkSelectedDifficulty(difficultyIndex));
    }

    private void StopDifficultyBlink()
    {
        if (difficultyBlinkCoroutine != null)
        {
            StopCoroutine(difficultyBlinkCoroutine);
            difficultyBlinkCoroutine = null;
        }

        if (difficultyTexts == null) return;

        for (int i = 0; i < difficultyTexts.Length; i++)
        {
            if (difficultyTexts[i] != null)
                difficultyTexts[i].color = difficultyBaseColors[i];
        }
    }

    private System.Collections.IEnumerator BlinkSelectedDifficulty(int index)
    {
        if (difficultyTexts == null || index < 0 || index >= difficultyTexts.Length)
            yield break;

        TextMeshProUGUI txt = difficultyTexts[index];
        if (txt == null)
            yield break;

        Color baseColor = difficultyBaseColors[index];

        while (isDifficultySelectionActive && difficultyIndex == index)
        {
            float alpha = Mathf.Abs(Mathf.Sin(Time.time * blinkSpeed));
            Color c = baseColor;
            c.a = alpha;
            txt.color = c;
            yield return null;
        }

        txt.color = baseColor;
    }

    private void CacheDifficultyData()
    {
        difficultyTexts = new TextMeshProUGUI[2];
        difficultyTexts[0] = normalDifficultyText;
        difficultyTexts[1] = hardDifficultyText;

        difficultyBaseScales = new Vector3[difficultyTexts.Length];
        difficultyBaseColors = new Color[difficultyTexts.Length];

        for (int i = 0; i < difficultyTexts.Length; i++)
        {
            if (difficultyTexts[i] != null)
            {
                difficultyBaseScales[i] = difficultyTexts[i].transform.localScale;
                difficultyBaseColors[i] = difficultyTexts[i].color;
            }
            else
            {
                difficultyBaseScales[i] = Vector3.one;
                difficultyBaseColors[i] = Color.white;
            }
        }
    }

    private void RefreshMarkers()
    {
        for (int i = 0; i < characterSlots.Length; i++)
        {
            CharacterSlot slot = characterSlots[i];
            if (slot == null) continue;

            Vector2Int slotPosition = new Vector2Int(i % 2, i / 2);

            if (slot.player1Marker != null)
                slot.player1Marker.enabled = slotPosition == player1Position;

            if (slot.player2Marker != null)
                slot.player2Marker.enabled = (!IsSinglePlayer || isChoosingCpuFighter || player2Selected) && slotPosition == player2Position;
        }
    }

    private void UpdateUIText()
    {
        if (player1SelectText != null)
            player1SelectText.gameObject.SetActive(!player1Selected);

        if (player1DeselectText != null)
            player1DeselectText.gameObject.SetActive(player1Selected);

        if (IsSinglePlayer)
        {
            if (player2SelectText != null) player2SelectText.gameObject.SetActive(false);
            if (player2DeselectText != null) player2DeselectText.gameObject.SetActive(false);
        }
        else
        {
            if (player2SelectText != null) player2SelectText.gameObject.SetActive(!player2Selected);
            if (player2DeselectText != null) player2DeselectText.gameObject.SetActive(player2Selected);
        }
    }

    private void UpdatePlayerPreview()
    {
        UpdateSinglePreview(player1Position, player1Icon, player1Name);
        UpdateSinglePreview(player2Position, player2Icon, player2Name);
    }

    private void UpdateSinglePreview(Vector2Int pos, RawImage icon, TextMeshProUGUI text)
    {
        if (icon == null || text == null) return;

        int index = pos.y * 2 + pos.x;

        if (index < 0 || index >= characterSlots.Length)
        {
            text.text = "None";
            icon.texture = null;
            return;
        }

        CharacterSlot slot = characterSlots[index];

        if (slot == null)
        {
            text.text = "None";
            icon.texture = null;
            return;
        }

        text.text = slot.characterName;
        icon.texture = slot.icon;
    }

    private void ValidateGameManager()
    {
        if (GameManager.Instance == null)
            SceneManager.LoadScene(0);
    }
}
