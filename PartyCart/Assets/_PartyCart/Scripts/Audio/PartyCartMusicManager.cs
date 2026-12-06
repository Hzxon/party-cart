using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Persistent dual-source crossfade music manager:
/// - Main Menu (Lobby): Loading 1
/// - Map & Character Selection / Shop: Loading 2
/// - Pre-race Intro Camera (showing karts): Silent
/// - 3-2-1 GO! & Race: Festival Day
/// Controlled automatically by the Options Music Volume slider via PartyCartAudioBus.
/// </summary>
[DefaultExecutionOrder(160)]
public sealed class PartyCartMusicManager : MonoBehaviour
{
    public static PartyCartMusicManager Instance { get; private set; }

    public AudioClip ActiveClip => currentClip;
    public AudioSource ActiveSource => sources[activeIndex];
    public float CurrentMixVolume => currentMixVolume;
    public float TargetMixVolume => targetMixVolume;
    public bool IsAnySourcePlaying => (sources[0] != null && sources[0].isPlaying) || (sources[1] != null && sources[1].isPlaying);

    private PartyCartMusicConfig config;
    private PartyCartAudioBus audioBus;
    private readonly AudioSource[] sources = new AudioSource[2];
    private readonly float[] weights = new float[2];
    private int activeIndex;

    private AudioClip currentClip;
    private float targetMixVolume;
    private float currentMixVolume;
    private float targetPitch = 1f;
    private float currentPitch = 1f;
    private float activeFadeSeconds = 0.75f;
    private bool inRaceScene;
    private string activeSceneName;
    private LapManager lapManager;
    private PartyCartStartMenu startMenu;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        if (Instance == null)
        {
            var host = new GameObject("Party Cart Music Manager");
            host.AddComponent<PartyCartMusicManager>();
        }
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Instance != null) Instance.RefreshSceneState();
    }

    private void Awake()
    {
        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        PartyCartGameSettings.Initialize();

        for (int i = 0; i < 2; i++)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = 0f;
            src.volume = 1f;
            src.priority = 64;
            sources[i] = src;
            weights[i] = 0f;
        }

        audioBus = gameObject.AddComponent<PartyCartAudioBus>();
        audioBus.SetChannel(PartyCartAudioBus.Channel.Music);
        audioBus.SetMixWeight(0, 0f);
        audioBus.SetMixWeight(1, 0f);

        LoadConfig();
        RefreshSceneState();
    }

    public void ReloadConfig()
    {
        LoadConfig();
        EvaluateMusicState(true);
    }

    private void LoadConfig()
    {
        config = Resources.Load<PartyCartMusicConfig>(PartyCartMusicConfig.ResourcePath);
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<PartyCartMusicConfig>();
            config.hideFlags = HideFlags.DontSave;
        }
    }

    private void RefreshSceneState()
    {
        activeSceneName = SceneManager.GetActiveScene().name;
        lapManager = FindAnyObjectByType<LapManager>();
        startMenu = lapManager == null ? FindAnyObjectByType<PartyCartStartMenu>() : null;
        inRaceScene = lapManager != null;
        EvaluateMusicState(false);
    }

    private void Update()
    {
        if (config == null) return;
        if (inRaceScene && lapManager == null)
        {
            lapManager = FindAnyObjectByType<LapManager>();
        }
        else if (!inRaceScene && startMenu == null)
        {
            startMenu = FindAnyObjectByType<PartyCartStartMenu>();
        }

        EvaluateMusicState(false);
        StepCrossfade(Time.unscaledDeltaTime);
    }

    private void EvaluateMusicState(bool immediate)
    {
        if (config == null) return;

        AudioClip desiredClip;
        float desiredVolume;
        float desiredPitch = 1f;
        float desiredFade = config.fadeSeconds;

        if (!inRaceScene || lapManager == null)
        {
            if (startMenu != null && startMenu.IsLoading)
            {
                desiredClip = null;
                desiredVolume = 0f;
                desiredFade = config.introFadeOutSeconds;
            }
            else if (startMenu != null && startMenu.IsInSetupMenu)
            {
                desiredClip = config.ResolveSelectionClip();
                desiredVolume = config.selectionVolume;
            }
            else if (startMenu != null && startMenu.IsOnTitleScreen)
            {
                desiredClip = config.ResolveLobbyClip();
                desiredVolume = config.lobbyVolume * 0.85f;
            }
            else
            {
                desiredClip = config.ResolveLobbyClip();
                desiredVolume = config.lobbyVolume;
            }
        }
        else if (!RaceCountdownController.CountdownStarted && !RaceCountdownController.RaceStarted)
        {
            // Keep pre-race camera showcase of user & AI karts silent.
            desiredClip = null;
            desiredVolume = 0f;
            desiredFade = config.introFadeOutSeconds;
        }
        else if (lapManager.RaceFinished)
        {
            string sceneName = !string.IsNullOrEmpty(activeSceneName) ? activeSceneName : SceneManager.GetActiveScene().name;
            var resultsClip = config.ResolveResultsClip();
            desiredClip = resultsClip != null ? resultsClip : config.ResolveRaceClip(sceneName);
            desiredVolume = resultsClip != null ? config.resultsVolume : Mathf.Min(config.raceVolume, config.resultsVolume);
        }
        else if (lapManager.TotalLaps > 1 && lapManager.CurrentLap >= lapManager.TotalLaps)
        {
            string sceneName = !string.IsNullOrEmpty(activeSceneName) ? activeSceneName : SceneManager.GetActiveScene().name;
            var finalClip = config.ResolveFinalLapClip();
            if (finalClip != null)
            {
                desiredClip = finalClip;
                desiredVolume = config.finalLapVolume;
            }
            else
            {
                desiredClip = config.ResolveRaceClip(sceneName);
                desiredVolume = config.finalLapVolume;
                desiredPitch = config.finalLapPitch;
            }
        }
        else
        {
            string sceneName = !string.IsNullOrEmpty(activeSceneName) ? activeSceneName : SceneManager.GetActiveScene().name;
            desiredClip = config.ResolveRaceClip(sceneName);
            desiredVolume = config.raceVolume;
            if (!RaceCountdownController.RaceStarted)
            {
                desiredFade = config.countdownFadeInSeconds;
            }
        }

        activeFadeSeconds = Mathf.Max(0.05f, desiredFade);
        targetMixVolume = Mathf.Clamp01(desiredVolume);
        targetPitch = Mathf.Clamp(desiredPitch, 0.75f, 1.35f);

        if (desiredClip != currentClip)
        {
            SwitchToClip(desiredClip, immediate);
        }
        else if (immediate)
        {
            if (currentClip == null)
            {
                weights[0] = 0f;
                weights[1] = 0f;
            }
            else
            {
                weights[activeIndex] = 1f;
                weights[1 - activeIndex] = 0f;
            }
            currentMixVolume = targetMixVolume;
            currentPitch = targetPitch;
            ApplyCurrentMixToBus();
        }
    }

    private void SwitchToClip(AudioClip clip, bool immediate)
    {
        currentClip = clip;

        if (clip == null)
        {
            if (immediate)
            {
                weights[0] = 0f;
                weights[1] = 0f;
                for (int i = 0; i < 2; i++)
                {
                    if (sources[i].isPlaying) sources[i].Stop();
                    sources[i].clip = null;
                }
                currentMixVolume = targetMixVolume;
                currentPitch = targetPitch;
                ApplyCurrentMixToBus();
            }
            return;
        }

        for (int i = 0; i < 2; i++)
        {
            if (sources[i].clip == clip && sources[i].isPlaying)
            {
                activeIndex = i;
                if (immediate)
                {
                    int other = 1 - i;
                    weights[i] = 1f;
                    weights[other] = 0f;
                    if (sources[other].isPlaying) sources[other].Stop();
                    sources[other].clip = null;
                    currentMixVolume = targetMixVolume;
                    currentPitch = targetPitch;
                    ApplyCurrentMixToBus();
                }
                return;
            }
        }

        int nextIndex = ChooseCrossfadeSlot();
        int otherIndex = 1 - nextIndex;
        var nextSource = sources[nextIndex];
        var otherSource = sources[otherIndex];

        if (nextSource.isPlaying) nextSource.Stop();
        weights[nextIndex] = 0f;
        audioBus?.SetMixWeight(nextIndex, 0f);

        nextSource.clip = clip;
        nextSource.time = 0f;
        nextSource.pitch = currentPitch;
        nextSource.Play();

        activeIndex = nextIndex;

        if (immediate)
        {
            weights[nextIndex] = 1f;
            weights[otherIndex] = 0f;
            if (otherSource.isPlaying) otherSource.Stop();
            otherSource.clip = null;
            currentMixVolume = targetMixVolume;
            currentPitch = targetPitch;
            ApplyCurrentMixToBus();
        }
    }

    private int ChooseCrossfadeSlot()
    {
        int fallback = 1 - activeIndex;
        if (!sources[fallback].isPlaying || sources[fallback].clip == null) return fallback;
        if (!sources[activeIndex].isPlaying || sources[activeIndex].clip == null) return activeIndex;
        return weights[fallback] <= weights[activeIndex] ? fallback : activeIndex;
    }

    private void ApplyCurrentMixToBus()
    {
        if (audioBus == null) return;
        for (int i = 0; i < 2; i++)
        {
            if (sources[i] != null) sources[i].pitch = currentPitch;
            audioBus.SetMixWeight(i, weights[i] * currentMixVolume);
        }
    }

    private void StepCrossfade(float dt)
    {
        if (dt <= 0f) return;

        float fadeDuration = Mathf.Max(0.05f, activeFadeSeconds);
        float fadeRate = dt / fadeDuration;

        currentMixVolume = Mathf.MoveTowards(currentMixVolume, targetMixVolume, fadeRate * 1.4f);
        currentPitch = Mathf.MoveTowards(currentPitch, targetPitch, dt * 0.25f);

        for (int i = 0; i < 2; i++)
        {
            bool isActive = i == activeIndex && currentClip != null && sources[i].clip == currentClip;
            float targetWeight = isActive ? 1f : 0f;
            weights[i] = Mathf.MoveTowards(weights[i], targetWeight, fadeRate);

            sources[i].pitch = currentPitch;
            audioBus.SetMixWeight(i, weights[i] * currentMixVolume);

            if (!isActive && weights[i] <= 0.0001f && sources[i].isPlaying)
            {
                sources[i].Stop();
                sources[i].clip = null;
            }
        }
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Instance = null;
    }
}
