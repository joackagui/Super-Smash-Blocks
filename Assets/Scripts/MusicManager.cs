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

    [Header("Main Menu Music")]
    [Tooltip("Where the main menu song starts, in seconds, skipping its quiet intro. It also loops back here instead of 0:00. Set to 0 to start from the beginning.")]
    public float mainMenuMusicStart = 20f;
    [Tooltip("How much louder the main menu song plays than the other music (1 = same as Music Volume). Capped at full volume.")]
    [Range(0f, 3f)] public float mainMenuMusicVolumeScale = 1.5f;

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
    private Coroutine delayedStartRoutine;
    private float lastMusicTime;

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
        musicSource.volume = GetMusicVolume(musicSource.clip);
        sfxSource.volume = sfxVolume;
        victorySource.volume = musicVolume;

        LoopMainMenuMusicFromStart();
    }

    // The main menu song plays a little louder than the rest of the music.
    private float GetMusicVolume(AudioClip clip)
    {
        if (clip != null && clip == mainMenuMusic)
        {
            return Mathf.Clamp01(musicVolume * mainMenuMusicVolumeScale);
        }
        return musicVolume;
    }

    // When the main menu song reaches its end and wraps to 0:00, jump past
    // the intro again so it keeps looping from its start time.
    private void LoopMainMenuMusicFromStart()
    {
        if (musicSource.clip == null || musicSource.clip != mainMenuMusic || !musicSource.isPlaying)
        {
            lastMusicTime = 0f;
            return;
        }

        float time = musicSource.time;
        bool wrapped = time + 1f < lastMusicTime;
        if (wrapped && mainMenuMusicStart > 0f && mainMenuMusicStart < musicSource.clip.length && time < mainMenuMusicStart)
        {
            musicSource.time = mainMenuMusicStart;
            time = mainMenuMusicStart;
        }
        lastMusicTime = time;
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
        // The winner's victory sound belongs to the fight it was played in.
        if (victorySource != null) victorySource.Stop();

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

        StopDelayedStartRoutine();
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
            delayedStartRoutine = StartCoroutine(PlayClipFrom(theme, GetVictoryThemeStart(), true));
        }
    }

    private IEnumerator PlayClipFrom(AudioClip theme, float startTime, bool loop)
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

        musicSource.loop   = loop;
        musicSource.clip   = theme;
        musicSource.volume = GetMusicVolume(theme);
        musicSource.Play();

        if (startTime > 0f && startTime < theme.length)
        {
            musicSource.time = startTime;
        }
        lastMusicTime = musicSource.time;

        delayedStartRoutine = null;
    }

    private void StopDelayedStartRoutine()
    {
        if (delayedStartRoutine != null)
        {
            StopCoroutine(delayedStartRoutine);
            delayedStartRoutine = null;
        }
    }

    public void PlayMusic(AudioClip clip, bool loop = true)
    {
        if (clip == null) return;
        StopDelayedStartRoutine();
        if (musicSource.clip == clip && musicSource.isPlaying) return;

        // The main menu song skips its intro, which needs its audio loaded first.
        if (clip == mainMenuMusic && mainMenuMusicStart > 0f)
        {
            musicSource.Stop();
            delayedStartRoutine = StartCoroutine(PlayClipFrom(clip, mainMenuMusicStart, loop));
            return;
        }

        musicSource.loop = loop;
        musicSource.clip = clip;
        musicSource.volume = GetMusicVolume(clip);
        musicSource.Play();
    }

    public void StopMusic() { musicSource.Stop(); }

    // The sound effects source already plays at sfxVolume (set in Update), so the
    // clips play at full scale here: passing sfxVolume again squared it.
    public void PlayMenuMove()   { if (menuMoveClip   != null) sfxSource.PlayOneShot(menuMoveClip); }
    public void PlayMenuSelect() { if (menuSelectClip != null) sfxSource.PlayOneShot(menuSelectClip); }
    public void PlayMenuBack()   { if (menuBackClip   != null) sfxSource.PlayOneShot(menuBackClip); }
    public void PlayMenuError()  { if (menuErrorClip  != null) sfxSource.PlayOneShot(menuErrorClip); }
    public void PlayCharacterDeath(){ if (deathClip != null) sfxSource.PlayOneShot(deathClip); }
    public void PlayCharacterRespawn(){ if (respawnClip != null) sfxSource.PlayOneShot(respawnClip); }
}