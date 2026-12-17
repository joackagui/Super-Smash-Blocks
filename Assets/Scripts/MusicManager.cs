using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MusicManager : MonoBehaviour
{
    public static MusicManager Instance;

    [Header("Music Clips")]
    public AudioClip mainMenuMusic;
    public AudioClip fightMusic;
    public AudioClip victoryMusic;
    public AudioClip selectionMusic;

    [Header("Victory Music by Character")]
    public AudioClip batmanVictoryClip;
    public AudioClip batmanVictoryTheme;
    public AudioClip jokerVictoryClip;
    public AudioClip jokerVictoryTheme;
    public AudioClip redHoodVictoryClip;
    public AudioClip redHoodVictoryTheme;

    [Header("Victory Theme Start Times (seconds)")]
    [Tooltip("Where each winner's theme starts playing, in seconds from the start of the track.")]
    public float batmanVictoryThemeStart = 115f;
    public float jokerVictoryThemeStart = 50f;
    public float redHoodVictoryThemeStart = 15f;

    [Header("SFX Clips")]
    public AudioClip menuMoveClip;
    public AudioClip menuSelectClip;
    public AudioClip menuBackClip;
    public AudioClip menuErrorClip;
    public AudioClip deathClip;
    public AudioClip respawnClip;

    [Header("Volume Settings")]
    [Range(0f, 1f)] public float musicVolume = 0.5f;
    [Range(0f, 1f)] public float sfxVolume = 1f;

    private AudioSource musicSource;
    private AudioSource sfxSource;
    private AudioSource victorySource;
    private Coroutine victoryThemeRoutine;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.loop = true;
        musicSource.playOnAwake = false;
        musicSource.volume = musicVolume;

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.loop = false;
        sfxSource.playOnAwake = false;
        sfxSource.volume = sfxVolume;

        victorySource = gameObject.AddComponent<AudioSource>();
        victorySource.loop = false;
        victorySource.playOnAwake = false;
        victorySource.volume = musicVolume;
    }

    private void OnEnable()  { SceneManager.sceneLoaded += OnSceneLoaded; }
    private void OnDisable() { SceneManager.sceneLoaded -= OnSceneLoaded; }

    private void Update()
    {
        musicSource.volume = musicVolume;
        sfxSource.volume = sfxVolume;
        victorySource.volume = musicVolume;
    }

    private AudioClip GetVictoryClip()
    {
        if (GameManager.Instance == null) return victoryMusic;

        string winner = GameManager.Instance.GetWinnerSelection();

        return winner switch
        {
            "Batman"  => batmanVictoryClip  != null ? batmanVictoryClip  : victoryMusic,
            "Joker"   => jokerVictoryClip   != null ? jokerVictoryClip   : victoryMusic,
            "RedHood" => redHoodVictoryClip != null ? redHoodVictoryClip : victoryMusic,
            _         => victoryMusic
        };
    }

    private AudioClip GetVictoryTheme()
    {
        if (GameManager.Instance == null) return victoryMusic;

        string winner = GameManager.Instance.GetWinnerSelection();

        return winner switch
        {
            "Batman"  => batmanVictoryTheme  != null ? batmanVictoryTheme  : victoryMusic,
            "Joker"   => jokerVictoryTheme   != null ? jokerVictoryTheme   : victoryMusic,
            "RedHood" => redHoodVictoryTheme != null ? redHoodVictoryTheme : victoryMusic,
            _         => victoryMusic
        };
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        switch (scene.name)
        {
            case "MainMenuScene":
            case "CharacterSelectionScene":
            case "StageSelectionScene":
                // Coming back from a match plays the menu music again; coming
                // from the main menu it simply keeps playing.
                PlayMusic(mainMenuMusic);
                break;
            case "FightScene":
                PlayMusic(fightMusic);
                break;
        }
    }

    private float GetVictoryThemeStart()
    {
        if (GameManager.Instance == null) return 0f;

        return GameManager.Instance.GetWinnerSelection() switch
        {
            "Batman"  => batmanVictoryThemeStart,
            "Joker"   => jokerVictoryThemeStart,
            "RedHood" => redHoodVictoryThemeStart,
            _         => 0f
        };
    }

    // Called when a match is won: stops the fight music, plays the winner's
    // laugh or gun sound and starts the winner's theme at its start time.
    public void PlayVictoryMusic()
    {
        AudioClip clip  = GetVictoryClip();
        AudioClip theme = GetVictoryTheme();

        StopVictoryThemeRoutine();
        musicSource.Stop();

        if (clip != null)
        {
            victorySource.loop   = false;
            victorySource.clip   = clip;
            victorySource.volume = musicVolume;
            victorySource.Play();
        }

        if (theme != null)
        {
            victoryThemeRoutine = StartCoroutine(PlayThemeFrom(theme, GetVictoryThemeStart()));
        }
    }

    private IEnumerator PlayThemeFrom(AudioClip theme, float startTime)
    {
        // The themes don't preload, and the start time can only be set once the
        // audio data is in memory.
        if (theme.loadState != AudioDataLoadState.Loaded)
        {
            theme.LoadAudioData();
        }

        float giveUpTime = Time.unscaledTime + 3f;
        while ((theme.loadState == AudioDataLoadState.Loading || theme.loadState == AudioDataLoadState.Unloaded)
               && Time.unscaledTime < giveUpTime)
        {
            yield return null;
        }

        musicSource.loop   = true;
        musicSource.clip   = theme;
        musicSource.volume = musicVolume;
        musicSource.Play();

        if (startTime > 0f && startTime < theme.length)
        {
            musicSource.time = startTime;
        }

        victoryThemeRoutine = null;
    }

    private void StopVictoryThemeRoutine()
    {
        if (victoryThemeRoutine != null)
        {
            StopCoroutine(victoryThemeRoutine);
            victoryThemeRoutine = null;
        }
    }

    public void PlayMusic(AudioClip clip, bool loop = true)
    {
        if (clip == null) return;
        StopVictoryThemeRoutine();
        if (musicSource.clip == clip && musicSource.isPlaying) return;
        musicSource.loop = loop;
        musicSource.clip = clip;
        musicSource.volume = musicVolume;
        musicSource.Play();
    }

    public void StopMusic() { musicSource.Stop(); }

    public void PlayMenuMove()   { if (menuMoveClip   != null) sfxSource.PlayOneShot(menuMoveClip,   sfxVolume); }
    public void PlayMenuSelect() { if (menuSelectClip != null) sfxSource.PlayOneShot(menuSelectClip, sfxVolume); }
    public void PlayMenuBack()   { if (menuBackClip   != null) sfxSource.PlayOneShot(menuBackClip,   sfxVolume); }
    public void PlayMenuError()  { if (menuErrorClip  != null) sfxSource.PlayOneShot(menuErrorClip,  sfxVolume); }
    public void PlayCharacterDeath(){ if (deathClip != null) sfxSource.PlayOneShot(deathClip, sfxVolume); }
    public void PlayCharacterRespawn(){ if (respawnClip != null) sfxSource.PlayOneShot(respawnClip, sfxVolume); }
}