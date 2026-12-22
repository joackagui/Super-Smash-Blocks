using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using System.Collections;
using System.Collections.Generic;
using TMPro;

public enum GameMode
{
    SinglePlayer,
    Multiplayer
}

public enum EnemyDifficulty
{
    Normal,
    Hard
}

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    private const string FightSceneName = "FightScene";
    private const string CharacterSelectionSceneName = "CharacterSelectionScene";
    private const string StageSelectionSceneName = "StageSelectionScene";
    private const string MainMenuSceneName = "MainMenuScene";

    [SerializeField] private GameMode currentMode = GameMode.Multiplayer;
    [SerializeField] private GameObject winnerSpawnPoint;
    [Tooltip("Frame rate limit. VSync is off in the quality settings, so without this the game runs as fast as the machine allows. 0 or less = no limit.")]
    [SerializeField] private int targetFrameRate = 60;

    public Player player1;
    public Player player2;
    public Character character1;
    public Character character2;
    public GameObject batmanPrefab;
    public GameObject redHoodPrefab;
    public GameObject jokerPrefab;

    private bool firstTimeFightSceneLoaded = true;
    private Coroutine fightIntroRoutine;
    private Coroutine victoryRoutine;

    [Header("End of match")]
    [Tooltip("Two last-life knockouts this close together (seconds) count as the same moment and start sudden death.")]
    [SerializeField] private float sameTimeKnockoutWindow = 0.2f;
    [Tooltip("Damage (%) both fighters come back with in sudden death, like Smash.")]
    [SerializeField] private float suddenDeathDamage = 300f;
    [Tooltip("Seconds the SUDDEN DEATH text stays on screen.")]
    [SerializeField] private float suddenDeathBannerDuration = 2f;

    private Player firstFinalKnockoutPlayer;
    private float firstFinalKnockoutTime;
    private Coroutine finalKnockoutRoutine;
    private bool winnerLocked;
    private readonly HashSet<Player> suddenDeathPlayers = new HashSet<Player>();
    private CameraController fightCameraController;

    private const float FightIntroDuration = 4f;
    private static readonly Vector3 FightIntroCameraPosition = new Vector3(0f, 3f, 0f);
    private static readonly Quaternion FightIntroPlayer1Rotation = Quaternion.Euler(0f, -90f, 0f);
    private static readonly Quaternion FightIntroPlayer2Rotation = Quaternion.Euler(0f, 90f, 0f);
    private static readonly Vector3 JokerVictoryPosition = new Vector3(0f, 2.22f, 0f);
    private static readonly Vector3 OtherCharacterVictoryPosition = new Vector3(0f, 0.5f, 0f);
    private static readonly Vector3 VictoryCameraPosition = new Vector3(0f, 3f, -5f);
    private static readonly Quaternion VictoryCameraRotation = Quaternion.identity;
    private static readonly Quaternion VictoryCharacterRotation = Quaternion.Euler(0f, 90f, 0f);
    private const float VictorySceneDelayFallback = 1.5f;

    private string player1Selection = "None";
    private string player2Selection = "None";
    private string stageSelection = "None";
    private string winnerSelection = "None";
    private EnemyDifficulty enemyDifficulty = EnemyDifficulty.Normal;

    private bool isVictoryLoading = false;

    public GameMode CurrentMode
    {
        get => currentMode;
        set => currentMode = value;
    }

    public bool IsSinglePlayer => currentMode == GameMode.SinglePlayer;

    // Sudden death is on (both came back at high damage): no healing hearts, like Smash.
    public bool IsSuddenDeath { get; private set; }

    public EnemyDifficulty EnemyAILevel => enemyDifficulty;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            Application.targetFrameRate = targetFrameRate > 0 ? targetFrameRate : -1;
        }
        else
        {
            Destroy(gameObject);
            return;
        }
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void Start()
    {
        InitializeFightScene(SceneManager.GetActiveScene());
        Cursor.visible = false;
    }

    public Player GetPlayer1()
    {
        return player1;
    }

    public Player GetPlayer2()
    {
        return player2;
    }

    public void SetPlayer1(Player player)
    {
        player1 = player;
    }

    public void SetPlayer2(Player player)
    {
        player2 = player;
    }

    public string GetPlayer1Selection()
    {
        return player1Selection;
    }

    public string GetPlayer2Selection()
    {
        return player2Selection;
    }

    public string GetStageSelection()
    {
        return stageSelection;
    }

    public string GetWinnerSelection()
    {
        return winnerSelection;
    }

    public bool GetFirstTimeFightSceneLoaded()
    {
        return firstTimeFightSceneLoaded;
    }

    public void SetFirstTimeFightSceneLoaded(bool value)
    {
        firstTimeFightSceneLoaded = value;
    }

    public void SetPlayer1Selection(string selection)
    {
        player1Selection = selection;
    }

    public void SetPlayer2Selection(string selection)
    {
        player2Selection = selection;
    }

    public void SetStageSelection(string selection)
    {
        stageSelection = selection;
    }

    public void SetWinnerSelection(string selection)
    {
        winnerSelection = selection;
    }

    public void SetEnemyDifficulty(EnemyDifficulty difficulty)
    {
        enemyDifficulty = difficulty;
    }

    public EnemyDifficulty GetEnemyDifficulty()
    {
        return enemyDifficulty;
    }

    public void ClearSelections()
    {
        player1Selection = "None";
        player2Selection = "None";
        stageSelection = "None";
        currentMode = GameMode.Multiplayer;
        enemyDifficulty = EnemyDifficulty.Normal;
    }

    // After a match: fight again with the same fighters, stage, mode and CPU level.
    public void Rematch()
    {
        ClearWinnerSelection();
        SceneManager.LoadScene(FightSceneName);
    }

    // After a match: pick fighters (and then the stage) again, keeping the game
    // mode and the CPU level the players chose before.
    public void GoToCharacterSelection()
    {
        player1Selection = "None";
        player2Selection = "None";
        stageSelection = "None";
        ClearWinnerSelection();
        SceneManager.LoadScene(CharacterSelectionSceneName);
    }

    // After a match: same fighters, mode and CPU level, but pick the stage again.
    public void GoToStageSelection()
    {
        stageSelection = "None";
        ClearWinnerSelection();
        SceneManager.LoadScene(StageSelectionSceneName);
    }

    // After a match: back to the title screen, starting over from scratch.
    public void GoToMainMenu()
    {
        ClearSelections();
        ClearWinnerSelection();
        SceneManager.LoadScene(MainMenuSceneName);
    }

    public void ClearStageSelection()
    {
        stageSelection = "None";
    }

    public void ClearWinnerSelection()
    {
        winnerSelection = "None";
        isVictoryLoading = false;
    }

    public void SetGameMode(GameMode mode)
    {
        currentMode = mode;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == FightSceneName)
        {
            InitializeFightScene(scene);
            return;
        }

        // Left the fight (for example Back to menu from the pause menu): this
        // object outlives the scene, so stop anything the match still had
        // going. The last-KO window used to finish on the main menu and show
        // "GAME!" there.
        ResetEndOfMatchState();
        if (fightIntroRoutine != null)
        {
            StopCoroutine(fightIntroRoutine);
            fightIntroRoutine = null;
        }
        if (victoryRoutine != null)
        {
            StopCoroutine(victoryRoutine);
            victoryRoutine = null;
        }
    }

    private void InitializeFightScene(Scene scene)
    {
        if (!scene.IsValid() || scene.name != FightSceneName)
        {
            return;
        }

        isVictoryLoading = false;
        ResetEndOfMatchState();
        fightCameraController = FindAnyObjectByType<CameraController>();
        
        if (winnerSpawnPoint == null)
        {
            winnerSpawnPoint = GameObject.Find("winnerspawnpoint");
        }
        
        CacheFightScenePlayers();

        PauseMenuManager.SetPauseDisabled(false);
        SetFightInputState(false);

        if (player1 != null)
        {
            SpawnCharacter(player1, true);
            if (player1.character != null)
            {
                player1.character.EnableCombatConstraints();
            }
        }

        if (player2 != null)
        {
            SpawnCharacter(player2, true);
            if (player2.character != null)
            {
                player2.character.EnableCombatConstraints();
            }
        }

        // Put the camera in its intro shot right away: the intro waits a frame
        // before starting, and in that frame the camera used to frame the
        // fighters, then cut to the intro.
        if (fightCameraController != null)
        {
            fightCameraController.SetIntroActive(true);
            fightCameraController.SetIntroPose(FightIntroCameraPosition, FightIntroPlayer1Rotation);
        }

        if (fightIntroRoutine != null)
        {
            StopCoroutine(fightIntroRoutine);
        }

        fightIntroRoutine = StartCoroutine(PlayFightIntroSequence());
    }

    private void CacheFightScenePlayers()
    {
        player1 = null;
        player2 = null;

        Player[] scenePlayers = FindObjectsByType<Player>(FindObjectsInactive.Exclude);

        foreach (Player scenePlayer in scenePlayers)
        {
            RegisterPlayer(scenePlayer);
        }
    }

    public void RegisterPlayer(Player player)
    {
        if (player == null)
        {
            return;
        }

        if (player.Slot == Player.PlayerSlot.Player1 || player.name == "Player1")
        {
            player1 = player;
            return;
        }

        if (player.Slot == Player.PlayerSlot.Player2 || player.name == "Player2")
        {
            player2 = player;
            return;
        }

        if (player1 == null)
        {
            player1 = player;
            return;
        }

        if (player2 == null)
        {
            player2 = player;
        }
    }

    public void UnregisterPlayer(Player player)
    {
        if (player == null)
        {
            return;
        }

        if (player1 == player)
        {
            player1 = null;
        }

        if (player2 == player)
        {
            player2 = null;
        }
    }

    public Character CreateCharacter(string playerSelection)
    {
        return CreateCharacter(playerSelection, Vector3.zero, Quaternion.identity);
    }

    public Character CreateCharacter(string playerSelection, Vector3 position, Quaternion rotation)
    {
        if (playerSelection == "Batman")
        {
            return Instantiate(batmanPrefab, position, rotation).GetComponent<Character>();
        }
        else if (playerSelection == "Joker")
        {
            return Instantiate(jokerPrefab, position, rotation).GetComponent<Character>();
        }
        else if (playerSelection == "RedHood")
        {
            return Instantiate(redHoodPrefab, position, rotation).GetComponent<Character>();
        }

        return null;
    }

    public void CreatePlayers()
    {
        CacheFightScenePlayers();

        if (player1 != null)
        {
            SpawnCharacter(player1, true);
        }

        if (player2 != null)
        {
            SpawnCharacter(player2, true);
        }
    }

    public void SpawnCharacter(Player player)
    {
        SpawnCharacter(player, false);
    }

    public void SpawnCharacter(Player player, bool useInitialSpawnPoint)
    {
        if (player == null)
        {
            return;
        }

        string selection = GetSelectionForPlayer(player);
        GameObject playerSpawnPoint = useInitialSpawnPoint
            ? player.GetInitialSpawnPoint()
            : player.GetSpawnPoint();

        Vector3 spawnPosition = playerSpawnPoint != null
            ? playerSpawnPoint.transform.position
            : player.transform.position;

        Quaternion spawnRotation = playerSpawnPoint != null
            ? playerSpawnPoint.transform.rotation
            : player.transform.rotation;

        Character character = CreateCharacter(selection, spawnPosition, spawnRotation);

        if (character == null) return;

        player.SetCharacter(character, useInitialSpawnPoint);

    }

    private IEnumerator PlayFightIntroSequence()
    {
        yield return null;

        CameraController cameraController = GetFightCameraController();

        if (cameraController != null)
        {
            cameraController.SetIntroActive(true);
            cameraController.SetIntroPose(FightIntroCameraPosition, FightIntroPlayer1Rotation);
        }

        if (player1 != null && player1.character != null)
        {
            player1.character.PlayIntroAnimation();
        }

        yield return new WaitForSeconds(FightIntroDuration);

        if (cameraController != null)
        {
            cameraController.SetIntroPose(FightIntroCameraPosition, FightIntroPlayer2Rotation);
        }

        if (player2 != null && player2.character != null)
        {
            player2.character.PlayIntroAnimation();
        }

        yield return new WaitForSeconds(FightIntroDuration);

        if (cameraController != null)
        {
            cameraController.SetIntroActive(false);
            cameraController.RefreshCharacters();
        }

        ActivateSinglePlayerEnemy();

        SetFightInputState(true);
        fightIntroRoutine = null;
    }

    private void ActivateSinglePlayerEnemy()
    {
        if (!IsSinglePlayer || player2 == null || player2.character == null)
        {
            return;
        }

        EnsureNavMeshAgent(player2.character);
        EnsureEnemyAI(player2.character);
    }

    private void SetFightInputState(bool enabled)
    {
        if (player1 != null)
        {
            player1.SetKeybinds(enabled);
        }

        if (player2 != null)
        {
            player2.SetKeybinds(enabled);
        }
    }

    private CameraController GetFightCameraController()
    {
        if (fightCameraController != null)
        {
            return fightCameraController;
        }

        fightCameraController = FindAnyObjectByType<CameraController>();
        return fightCameraController;
    }

    private void EnsureNavMeshAgent(Character character)
    {
        if (character == null)
        {
            return;
        }

        NavMeshAgent agent = character.GetComponent<NavMeshAgent>();

        if (agent == null)
        {
            agent = character.gameObject.AddComponent<NavMeshAgent>();
        }

        agent.speed = enemyDifficulty == EnemyDifficulty.Hard ? 5.5f : 4f;
        agent.acceleration = enemyDifficulty == EnemyDifficulty.Hard ? 14f : 10f;
        agent.angularSpeed = 0f;
        agent.stoppingDistance = enemyDifficulty == EnemyDifficulty.Hard ? 1.3f : 1.7f;
        agent.autoBraking = false;
        agent.autoTraverseOffMeshLink = false;
        agent.updatePosition = false;
        agent.updateRotation = false;
        agent.baseOffset = 0f;

        if (NavMesh.SamplePosition(character.transform.position, out NavMeshHit hit, 2f, NavMesh.AllAreas))
        {
            agent.Warp(hit.position);
        }
    }

    private void EnsureEnemyAI(Character character)
    {
        if (character == null)
        {
            return;
        }

        NavMeshEnemyAI ai = character.GetComponent<NavMeshEnemyAI>();

        if (ai == null)
        {
            ai = character.gameObject.AddComponent<NavMeshEnemyAI>();
        }

        ai.SetDifficulty(enemyDifficulty);
    }

    private void DisableEnemyMovement(Character character)
    {
        if (character == null)
        {
            return;
        }

        NavMeshEnemyAI ai = character.GetComponent<NavMeshEnemyAI>();
        if (ai != null)
        {
            ai.enabled = false;
        }
    }

    private void PositionCharacterForVictory(Character character)
    {
        if (character == null)
        {
            return;
        }

        Vector3 targetPosition = OtherCharacterVictoryPosition;
        
        if (character.gameObject.name.Contains("Joker") || winnerSelection == "Joker")
        {
            targetPosition = JokerVictoryPosition;
        }
        else
        {
            targetPosition = OtherCharacterVictoryPosition;
        }
        
        if (winnerSpawnPoint != null)
        {
            targetPosition = winnerSpawnPoint.transform.position;
        }

        Quaternion targetRotation = VictoryCharacterRotation;

        Rigidbody body = character.GetComponent<Rigidbody>();
        if (body != null)
        {
            character.DisableConstraintsForExit();
            body.position = targetPosition;
            character.SetForcedRotation(targetRotation);
        }
        else
        {
            character.transform.position = targetPosition;
            character.transform.rotation = targetRotation;
        }
    }

    private float GetAnimationClipLength(Character character, string clipName)
    {
        if (character == null)
        {
            return 0f;
        }

        Animator animator = character.GetComponent<Animator>();
        if (animator == null || animator.runtimeAnimatorController == null)
        {
            return 0f;
        }

        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
        {
            if (clip != null && clip.name == clipName)
            {
                return clip.length;
            }
        }

        return 0f;
    }

    private string GetSelectionForPlayer(Player player)
    {
        if (player == player1)
        {
            return player1Selection;
        }

        if (player == player2)
        {
            return player2Selection;
        }

        return "None";
    }

    private void ResetEndOfMatchState()
    {
        if (finalKnockoutRoutine != null)
        {
            StopCoroutine(finalKnockoutRoutine);
            finalKnockoutRoutine = null;
        }

        firstFinalKnockoutPlayer = null;
        firstFinalKnockoutTime = 0f;
        winnerLocked = false;
        IsSuddenDeath = false;
        suddenDeathPlayers.Clear();
    }

    // A fighter was knocked out on its last life (called at the moment it dies,
    // before the death animation). If the other one also falls on its last life
    // within sameTimeKnockoutWindow, it's sudden death. Otherwise the other one
    // wins and is locked in place right away, so it can't fall or respawn
    // before the victory pose.
    public void OnFinalStockKO(Player player)
    {
        if (player == null || winnerLocked || isVictoryLoading) return;

        if (firstFinalKnockoutPlayer == null)
        {
            firstFinalKnockoutPlayer = player;
            firstFinalKnockoutTime = Time.time;
            finalKnockoutRoutine = StartCoroutine(ResolveFinalKnockoutAfterWindow(player));
            return;
        }

        if (player == firstFinalKnockoutPlayer) return;

        if (Time.time - firstFinalKnockoutTime <= sameTimeKnockoutWindow)
        {
            if (finalKnockoutRoutine != null)
            {
                StopCoroutine(finalKnockoutRoutine);
                finalKnockoutRoutine = null;
            }

            suddenDeathPlayers.Add(firstFinalKnockoutPlayer);
            suddenDeathPlayers.Add(player);
            IsSuddenDeath = true;
            firstFinalKnockoutPlayer = null;
            ShowSuddenDeathBanner();
        }
    }

    private IEnumerator ResolveFinalKnockoutAfterWindow(Player knockedOut)
    {
        yield return new WaitForSeconds(sameTimeKnockoutWindow);

        firstFinalKnockoutPlayer = null;
        finalKnockoutRoutine = null;
        if (SceneManager.GetActiveScene().name != FightSceneName) yield break;
        winnerLocked = true;

        // Smash's "GAME!" call on the match-ending KO: flash, dark band, letters slam in.
        GameSplash.Show("GAME!", 1.8f);
        MusicManager.Instance?.PlayMenuSelect();

        PauseMenuManager.SetPauseDisabled(true);
        SetFightInputState(false);

        Player winner = GetWinnerPlayer(knockedOut);
        if (winner != null && winner.character != null)
        {
            DisableEnemyMovement(winner.character);
            winner.character.LockForMatchEnd();
        }
    }

    // The player's last life is gone (after its death animation). Waits until
    // the same-moment window has closed, then either starts sudden death or
    // ends the match.
    public void OnLastLifeLost(Player player, System.Action onRespawnReady)
    {
        StartCoroutine(LastLifeLostRoutine(player, onRespawnReady));
    }

    private IEnumerator LastLifeLostRoutine(Player player, System.Action onRespawnReady)
    {
        while (finalKnockoutRoutine != null)
            yield return null;

        // Left the fight meanwhile (Back to menu): no victory on the next screen.
        if (player == null || SceneManager.GetActiveScene().name != FightSceneName) yield break;

        if (suddenDeathPlayers.Remove(player))
        {
            player.RestoreForSuddenDeath(suddenDeathDamage);
            onRespawnReady?.Invoke();
            yield break;
        }

        Victory(player);
    }

    private void ShowSuddenDeathBanner()
    {
        ShowBanner("SUDDEN DEATH!", new Color(1f, 0.25f, 0.2f, 1f), suddenDeathBannerDuration, 96f);
    }

    private void ShowBanner(string message, Color color, float duration, float size)
    {
        GameObject canvasObject = new GameObject("Banner");
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;

        GameObject textObject = new GameObject("Text");
        textObject.transform.SetParent(canvasObject.transform, false);
        TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
        text.text = message;
        text.fontSize = size;
        text.fontStyle = FontStyles.Bold | FontStyles.Italic;
        text.alignment = TextAlignmentOptions.Center;
        // The game's text look: black letters with the font's yellow outline.
        LegoTextStyle.Apply(text);
        // Hidden under the pause menu (it used to draw on top of it).
        canvasObject.AddComponent<HideWhilePaused>();

        RectTransform rect = text.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        MusicManager.Instance?.PlayMenuSelect();
        Destroy(canvasObject, duration);
    }

    public void Victory(Player defeatedPlayer)
    {
        if (isVictoryLoading)
        {
            return;
        }

        isVictoryLoading = true;
        PauseMenuManager.SetPauseDisabled(true);
        SetFightInputState(false);

        if (defeatedPlayer == player1)
        {
            winnerSelection = player2Selection;
        }
        else if (defeatedPlayer == player2)
        {
            winnerSelection = player1Selection;
        }
        else
        {
            winnerSelection = "None";
        }

        if (fightIntroRoutine != null)
        {
            StopCoroutine(fightIntroRoutine);
            fightIntroRoutine = null;
        }

        if (victoryRoutine != null)
        {
            StopCoroutine(victoryRoutine);
        }

        victoryRoutine = StartCoroutine(PlayVictorySequence(defeatedPlayer));
    }

    private IEnumerator PlayVictorySequence(Player defeatedPlayer)
    {
        PauseMenuManager.SetPauseDisabled(true);
        SetFightInputState(false);

        Player winnerPlayer = GetWinnerPlayer(defeatedPlayer);
        Character winnerCharacter = winnerPlayer != null ? winnerPlayer.character : null;

        MusicManager.Instance?.PlayVictoryMusic();

        CameraController cameraController = GetFightCameraController();
        if (cameraController != null)
        {
            cameraController.SetIntroActive(true);
            cameraController.SetIntroPose(VictoryCameraPosition, VictoryCameraRotation);
        }

        UIManager uiManager = FindAnyObjectByType<UIManager>();
        if (uiManager != null)
        {
            uiManager.HidePlayerCharacterImages();
            uiManager.HidePlayerHearts();
            uiManager.HidePauseAndBorders();
        }

        if (player1 != null)
        {
            player1.SetDamageTextVisible(false);
        }

        if (player2 != null)
        {
            player2.SetDamageTextVisible(false);
        }

        if (winnerCharacter != null)
        {
            PositionCharacterForVictory(winnerCharacter);
            DisableEnemyMovement(winnerCharacter);
            winnerCharacter.PlayExitAnimation();
        }

        float waitTime = VictorySceneDelayFallback;
        if (winnerCharacter != null)
        {
            waitTime = Mathf.Max(waitTime, GetAnimationClipLength(winnerCharacter, "Exit"));
        }

        yield return new WaitForSeconds(waitTime);
        
        WinnerScreenUI winnerScreenUI = FindAnyObjectByType<WinnerScreenUI>();
        if (winnerScreenUI != null)
        {
            winnerScreenUI.ShowPrompt();
        }

        victoryRoutine = null;
    }

    private Player GetWinnerPlayer(Player defeatedPlayer)
    {
        if (defeatedPlayer == player1)
        {
            return player2;
        }

        if (defeatedPlayer == player2)
        {
            return player1;
        }

        return null;
    }
}