using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;
using System.Collections.Generic;

public class Player : MonoBehaviour
{
    public enum PlayerSlot
    {
        Player1,
        Player2
    }

    [Header("Input")]
    [SerializeField] private InputActionAsset inputActions;
    [SerializeField] private string actionMapName = "New action map";
    [SerializeField] private PlayerSlot playerSlot;
    [Header("Spawn Points")]
    [SerializeField] private GameObject initialSpawnPoint;
    [SerializeField] private GameObject spawnPoint;
    [SerializeField] private TextMeshProUGUI damageText;

    private InputActionMap actionMap;
    private bool ownsInputActionsCopy;
    private InputAction moveAction;
    private InputAction leftAction;
    private InputAction rightAction;
    private InputAction upAction;
    private InputAction downAction;
    private InputAction jumpAction;      // the Jump key (Smash's jump button)
    private InputAction tapJumpAction;   // Up also jumps (Smash's tap jump)
    private InputAction grabAction;
    private InputAction attack1Action;
    private InputAction attack2Action;
    private InputAction dodgeAction;

    public Character character;
    public int lives = 3;

    public PlayerSlot Slot => playerSlot;

    private UIManager uiManager;
    private int shownDamage = -1;
    private float damageShakeUntil = -1f;
    private Vector2 damageTextBasePosition;
    private bool damageTextBaseKnown = false;

    public GameObject GetSpawnPoint()
    {
        return ResolveSpawnPoint(false);
    }

    public GameObject GetInitialSpawnPoint()
    {
        return ResolveSpawnPoint(true);
    }

    public void SetSpawnPoint(GameObject newSpawnPoint)
    {
        spawnPoint = newSpawnPoint;
    }

    public void SetInitialSpawnPoint(GameObject newInitialSpawnPoint)
    {
        initialSpawnPoint = newInitialSpawnPoint;
    }

    public void SetCharacter(Character character)
    {
        SetCharacter(character, false);
    }

    public void SetCharacter(Character character, bool useInitialSpawnPoint)
    {
        this.character = character;

        if (this.character == null)
        {
            return;
        }

        this.character.SetOwner(this);
        SpawnCharacter(this.character, useInitialSpawnPoint);
    }

    public void SetKeybinds(bool enabled)
    {
        EnableActions(enabled);
    }

    public void SpawnCharacter(Character newCharacter)
    {
        SpawnCharacter(newCharacter, false);
    }

    public void SpawnCharacter(Character newCharacter, bool useInitialSpawnPoint)
    {
        if (newCharacter == null)
        {
            return;
        }

        character = newCharacter;
        GameObject resolvedSpawnPoint = ResolveSpawnPoint(useInitialSpawnPoint);
        Vector3 spawnPosition = transform.position;
        Quaternion spawnRotation = transform.rotation;

        if (resolvedSpawnPoint != null)
        {
            spawnPosition = resolvedSpawnPoint.transform.position;

            if (!useInitialSpawnPoint)
            {
                spawnPosition += Vector3.up * GetSpawnHeightOffset(character);
            }

            spawnRotation = resolvedSpawnPoint.transform.rotation;

            if (playerSlot == PlayerSlot.Player2)
            {
                spawnRotation *= Quaternion.Euler(0f, 180f, 0f);
            }
        }

        Rigidbody characterBody = character.GetComponent<Rigidbody>();
        if (characterBody != null)
        {
            characterBody.linearVelocity = Vector3.zero;
            characterBody.angularVelocity = Vector3.zero;
            characterBody.position = spawnPosition;
            characterBody.rotation = spawnRotation;
        }
        else
        {
            character.transform.SetPositionAndRotation(spawnPosition, spawnRotation);
        }

        character.SetInitialFacing(playerSlot == PlayerSlot.Player1 ? 1 : -1);

        RefreshDamageText();
    }

    private GameObject ResolveSpawnPoint(bool useInitialSpawnPoint)
    {
        if (useInitialSpawnPoint && initialSpawnPoint != null)
        {
            return initialSpawnPoint;
        }

        if (spawnPoint != null)
        {
            return spawnPoint;
        }

        string preferredName = useInitialSpawnPoint
            ? (playerSlot == PlayerSlot.Player1 ? "Player1InitialSpawnPoint" : "Player2InitialSpawnPoint")
            : (playerSlot == PlayerSlot.Player1 ? "Player1SpawnPoint" : "Player2SpawnPoint");

        GameObject foundSpawnPoint = GameObject.Find(preferredName);
        if (foundSpawnPoint != null)
        {
            if (useInitialSpawnPoint)
            {
                initialSpawnPoint = foundSpawnPoint;
                return initialSpawnPoint;
            }

            spawnPoint = foundSpawnPoint;
            return spawnPoint;
        }

        if (useInitialSpawnPoint)
        {
            return spawnPoint;
        }

        return null;
    }

    private float GetSpawnHeightOffset(Character targetCharacter)
    {
        if (targetCharacter == null)
        {
            return 0f;
        }

        Collider characterCollider = targetCharacter.GetComponent<Collider>();
        if (characterCollider == null)
        {
            characterCollider = targetCharacter.GetComponentInChildren<Collider>();
        }

        if (characterCollider == null)
        {
            return 1f;
        }

        return characterCollider.bounds.extents.y + 0.1f;
    }

    // Called the moment the fighter is knocked out, before its death animation.
    public void OnCharacterKnockedOut()
    {
        if (lives <= 1 && GameManager.Instance != null)
            GameManager.Instance.OnFinalStockKO(this);
    }

    public void HandleCharacterDeath(System.Action onRespawnReady = null)
    {
        lives--;

        if (uiManager != null)
        {
            uiManager.SetHearts(playerSlot, lives);
        }

        if (lives <= 0)
        {
            // The match decides: this player lost, or both fell at the same
            // moment and it's sudden death.
            if (GameManager.Instance != null)
                GameManager.Instance.OnLastLifeLost(this, onRespawnReady);

            return;
        }

        onRespawnReady?.Invoke();
    }

    // Sudden death: one life, coming back at high damage.
    public void RestoreForSuddenDeath(float damage)
    {
        lives = 1;

        if (uiManager != null)
        {
            uiManager.SetHearts(playerSlot, lives);
        }

        if (character != null)
            character.SetRespawnDamage(damage);
    }

    private void Awake()
    {
        // The menus read the same input asset. Working on a copy keeps a fighter
        // switching its actions off (match end, leaving the scene) from switching
        // off the menu's keys too.
        if (inputActions != null)
        {
            inputActions = Instantiate(inputActions);
            ownsInputActionsCopy = true;
        }
        ConfigureActions();
    }

    private void OnDestroy()
    {
        if (ownsInputActionsCopy && inputActions != null) Destroy(inputActions);
    }

    private void Start()
    {
        uiManager = FindAnyObjectByType<UIManager>();

        if (uiManager != null)
        {
            uiManager.SetHearts(playerSlot, lives);
        }
    }

    private void OnEnable()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.RegisterPlayer(this);
        }

        ApplyDeviceRouting();
        InputSystem.onDeviceChange += OnDeviceChange;
        EnableActions(true);
    }

    private void OnDisable()
    {
        InputSystem.onDeviceChange -= OnDeviceChange;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.UnregisterPlayer(this);
        }

        EnableActions(false);
    }

    private void Update()
    {
        if (PauseMenuManager.IsPausedOrJustResumed)
        {
            return;
        }

        RefreshDamageText();

        if (character == null)
        {
            return;
        }

        if (GameManager.Instance != null &&
            GameManager.Instance.IsSinglePlayer &&
            playerSlot == PlayerSlot.Player2)
        {
            return;
        }

        Vector2 move = ReadMovement();
        character.Move(move);

        // Held buttons: Jump (let go during the jump squat for a short hop) and Shield.
        bool jumpHeld = (jumpAction != null && jumpAction.IsPressed()) || (tapJumpAction != null && tapJumpAction.IsPressed());
        character.SetJumpHeld(jumpHeld);
        character.SetShieldHeld(dodgeAction != null && dodgeAction.IsPressed());

        // Any button mashes out of a grab or a shield-break daze.
        if ((attack1Action != null && attack1Action.triggered) || (attack2Action != null && attack2Action.triggered)
            || (jumpAction != null && jumpAction.triggered) || (dodgeAction != null && dodgeAction.triggered)
            || (grabAction != null && grabAction.triggered) || (tapJumpAction != null && tapJumpAction.triggered))
        {
            character.MashInput();
        }
        // Held Attack charges a smash attack (fighters with the Smash moveset).
        character.SetAttackHeld(attack1Action != null && attack1Action.IsPressed());
        // Held Special charges Batman's down special (sonic blaster).
        character.SetSpecialHeld(attack2Action != null && attack2Action.IsPressed());

        if (!character.CanAcceptActions)
        {
            return;
        }

        if (jumpAction != null && jumpAction.triggered)
        {
            character.JumpButton();
        }
        else if (tapJumpAction != null && tapJumpAction.triggered)
        {
            character.Jump();
        }

        if (attack1Action != null && attack1Action.triggered)
        {
            character.Attack1();
        }

        if (attack2Action != null && attack2Action.triggered)
        {
            character.Attack2();
        }

        if (dodgeAction != null && dodgeAction.triggered)
        {
            character.Dodge();
        }

        if (grabAction != null && grabAction.triggered)
        {
            character.Grab();
        }
    }

    private void ConfigureActions()
    {
        if (inputActions == null)
        {
            return;
        }

        InputActionMap map = !string.IsNullOrWhiteSpace(actionMapName)
            ? inputActions.FindActionMap(actionMapName, false)
            : null;

        if (map == null && inputActions.actionMaps.Count > 0)
        {
            map = inputActions.actionMaps[0];
        }

        if (map == null)
        {
            return;
        }

        actionMap = map;
        moveAction = map.FindAction("Move", false) ?? map.FindAction("Movement", false);
        leftAction = map.FindAction("Left", false);
        rightAction = map.FindAction("Right", false);
        upAction = map.FindAction("Up", false);
        downAction = map.FindAction("Down", false);
        jumpAction = map.FindAction("Jump", false);
        tapJumpAction = upAction;
        grabAction = map.FindAction("Grab", false);
        attack1Action = map.FindAction("Action1", false);
        attack2Action = map.FindAction("Action2", false);
        dodgeAction = map.FindAction("Dodge", false);

        map.Enable();
    }

    private void ApplyDeviceRouting()
    {
        PlayerInputDeviceRouter.AssignDevices(actionMap, playerSlot);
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
                ApplyDeviceRouting();
                break;
        }
    }

    private void EnableActions(bool enable)
    {
        SetActionState(moveAction, enable);
        SetActionState(leftAction, enable);
        SetActionState(rightAction, enable);
        SetActionState(upAction, enable);
        SetActionState(downAction, enable);
        SetActionState(jumpAction, enable);
        SetActionState(grabAction, enable);
        SetActionState(attack1Action, enable);
        SetActionState(attack2Action, enable);
        SetActionState(dodgeAction, enable);
    }

    private static void SetActionState(InputAction action, bool enable)
    {
        if (action == null)
        {
            return;
        }

        if (enable)
        {
            action.Enable();
        }
        else
        {
            action.Disable();
        }
    }

    private Vector2 ReadMovement()
    {
        float axisX = 0f;

        if (leftAction != null || rightAction != null)
        {
            float left = leftAction != null && leftAction.IsPressed() ? 1f : 0f;
            float right = rightAction != null && rightAction.IsPressed() ? 1f : 0f;
            axisX = right - left;
        }
        else if (moveAction != null)
        {
            axisX = moveAction.ReadValue<float>();
            if (Mathf.Approximately(axisX, 0f))
            {
                Vector2 vectorMove = moveAction.ReadValue<Vector2>();
                axisX = vectorMove.x;
            }
        }

        // Up/Down are used for fast fall (Down in the air) and for bending a
        // launch when hit (directional influence). Up still jumps as before.
        float up = upAction != null && upAction.IsPressed() ? 1f : 0f;
        float down = downAction != null && downAction.IsPressed() ? 1f : 0f;

        return new Vector2(Mathf.Clamp(axisX, -1f, 1f), up - down);
    }

    private void RefreshDamageText()
    {
        if (damageText == null)
        {
            return;
        }

        // Only rebuild the text when the number changes, not every frame.
        int damage = character != null ? Mathf.RoundToInt(character.GetDamageReceived()) : 0;
        UpdateDamageShake();
        if (damage == shownDamage)
        {
            return;
        }

        // Like Smash: the number shakes when it goes up. It keeps the game's text
        // look (black letters, yellow outline); it used to turn white to red.
        if (damage > shownDamage && shownDamage >= 0) damageShakeUntil = Time.unscaledTime + 0.3f;
        shownDamage = damage;
        damageText.text = damage + "%";
        LegoTextStyle.Apply(damageText);
    }

    private void UpdateDamageShake()
    {
        RectTransform rect = damageText.rectTransform;
        if (!damageTextBaseKnown)
        {
            damageTextBasePosition = rect.anchoredPosition;
            damageTextBaseKnown = true;
        }

        if (Time.unscaledTime < damageShakeUntil)
        {
            float k = (damageShakeUntil - Time.unscaledTime) / 0.3f;
            rect.anchoredPosition = damageTextBasePosition + Random.insideUnitCircle * 8f * k;
        }
        else
        {
            rect.anchoredPosition = damageTextBasePosition;
        }
    }

    public void SetDamageTextVisible(bool visible)
    {
        if (damageText == null)
        {
            return;
        }

        damageText.gameObject.SetActive(visible);
    }
}

// Which devices each player uses:
// - A player with a controller of their own uses only that controller.
// - A player without one uses the keyboard (Player 2 also the mouse buttons).
// - No controllers: both on the keyboard. One controller: it goes to Player 1,
//   Player 2 stays on the keyboard and mouse. Two: Player 1 gets the first one
//   plugged in, Player 2 the second.
// A controller stays with its player while it is plugged in, so unplugging
// Player 1's controller sends Player 1 back to the keyboard without handing
// Player 2's controller over. A controller plugged in later goes to the first
// player without one.
public static class PlayerInputDeviceRouter
{
    private static Gamepad player1Gamepad;
    private static Gamepad player2Gamepad;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetAssignments()
    {
        player1Gamepad = null;
        player2Gamepad = null;
    }

    // includeKeyboardAndMouseForPlayerOne is kept so older calls still compile.
    // A player with a controller never gets the keyboard now.
    public static void AssignDevices(InputActionMap actionMap, Player.PlayerSlot playerSlot, bool includeKeyboardAndMouseForPlayerOne = true)
    {
        if (actionMap == null)
        {
            return;
        }

        actionMap.devices = GetDevicesForPlayer(playerSlot);
    }

    public static void AssignDevices(InputAction action, Player.PlayerSlot playerSlot, bool includeKeyboardAndMouseForPlayerOne = true)
    {
        if (action == null)
        {
            return;
        }

        AssignDevices(action.actionMap, playerSlot);
    }

    public static void AssignDevices(InputActionReference actionReference, Player.PlayerSlot playerSlot, bool includeKeyboardAndMouseForPlayerOne = true)
    {
        if (actionReference == null)
        {
            return;
        }

        AssignDevices(actionReference.action, playerSlot);
    }

    // For the shared menu keys (Enter, Escape): the player's devices plus the
    // keyboard, so Enter and Escape work in menus whoever has a controller.
    public static void AssignSharedKeyDevices(InputActionReference actionReference, Player.PlayerSlot playerSlot)
    {
        if (actionReference == null || actionReference.action == null || actionReference.action.actionMap == null)
        {
            return;
        }

        List<InputDevice> devices = new List<InputDevice>(GetDevicesForPlayer(playerSlot));
        if (Keyboard.current != null && !devices.Contains(Keyboard.current))
        {
            devices.Add(Keyboard.current);
        }

        actionReference.action.actionMap.devices = devices.ToArray();
    }

    public static Gamepad GetGamepadForPlayer(Player.PlayerSlot playerSlot)
    {
        RefreshAssignments();
        return playerSlot == Player.PlayerSlot.Player1 ? player1Gamepad : player2Gamepad;
    }

    public static InputDevice[] GetDevicesForPlayer(Player.PlayerSlot playerSlot, bool includeKeyboardAndMouseForPlayerOne = true)
    {
        Gamepad gamepad = GetGamepadForPlayer(playerSlot);
        if (gamepad != null)
        {
            return new InputDevice[] { gamepad };
        }

        List<InputDevice> devices = new List<InputDevice>();

        if (Keyboard.current != null)
        {
            devices.Add(Keyboard.current);
        }

        if (Mouse.current != null)
        {
            devices.Add(Mouse.current);
        }

        return devices.ToArray();
    }

    private static void RefreshAssignments()
    {
        // Drop a controller that was unplugged: its player goes back to the keyboard.
        if (player1Gamepad != null && !IsConnected(player1Gamepad))
        {
            player1Gamepad = null;
        }

        if (player2Gamepad != null && !IsConnected(player2Gamepad))
        {
            player2Gamepad = null;
        }

        // Give controllers nobody has to the first player without one, in the
        // order they were plugged in.
        foreach (Gamepad gamepad in Gamepad.all)
        {
            if (gamepad == null || gamepad == player1Gamepad || gamepad == player2Gamepad)
            {
                continue;
            }

            if (player1Gamepad == null)
            {
                player1Gamepad = gamepad;
            }
            else if (player2Gamepad == null)
            {
                player2Gamepad = gamepad;
            }
            else
            {
                break;
            }
        }
    }

    private static bool IsConnected(Gamepad gamepad)
    {
        if (!gamepad.added || !gamepad.enabled)
        {
            return false;
        }

        foreach (Gamepad connected in Gamepad.all)
        {
            if (connected == gamepad)
            {
                return true;
            }
        }

        return false;
    }
}
