using UnityEngine;

/// <summary>
/// Persistent UI click & transaction SFX player (Profil B + A).
/// Routed through PartyCartAudioBus (Channel.Effects) with ignoreListenerPause = true
/// so pause/options buttons stay audible while simulation audio is paused.
/// </summary>
[DefaultExecutionOrder(165)]
public sealed class PartyCartUISfxManager : MonoBehaviour
{
    private const float DuplicateGuardSeconds = 0.025f;

    public static PartyCartUISfxManager Instance { get; private set; }

    private PartyCartUISfxConfig config;
    private AudioSource sfxSource;
    private PartyCartAudioBus audioBus;
    private AudioClip lastClip;
    private float lastPlayedAt = -10f;
    private bool initialized;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        EnsureInstance();
    }

    public static PartyCartUISfxManager EnsureInstance()
    {
        if (Instance != null) return Instance;
        var host = new GameObject("Party Cart UI SFX Manager");
        var mgr = host.AddComponent<PartyCartUISfxManager>();
        mgr.EnsureInitialized();
        return mgr;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        EnsureInitialized();
    }

    public void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;
        Instance = this;
        if (Application.isPlaying) DontDestroyOnLoad(gameObject);
        PartyCartGameSettings.Initialize();

        sfxSource = GetComponent<AudioSource>();
        if (sfxSource == null) sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.loop = false;
        sfxSource.spatialBlend = 0f;
        sfxSource.volume = 1f;
        sfxSource.priority = 32;
        sfxSource.ignoreListenerPause = true;

        audioBus = GetComponent<PartyCartAudioBus>();
        if (audioBus == null) audioBus = gameObject.AddComponent<PartyCartAudioBus>();
        audioBus.SetChannel(PartyCartAudioBus.Channel.Effects);

        ReloadConfig();
    }

    public void ReloadConfig()
    {
        config = Resources.Load<PartyCartUISfxConfig>(PartyCartUISfxConfig.ResourcePath);
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<PartyCartUISfxConfig>();
            config.hideFlags = HideFlags.DontSave;
        }
    }

    public static void PlayPrimary()
    {
        var mgr = EnsureInstance();
        if (mgr == null || mgr.config == null) return;
        mgr.PlayClip(mgr.config.ResolvePrimary(), mgr.config.primaryVolume, Random.Range(0.97f, 1.03f));
    }

    public static void PlayStartRace()
    {
        var mgr = EnsureInstance();
        if (mgr == null || mgr.config == null) return;
        mgr.PlayClip(mgr.config.ResolveStartRace(), mgr.config.startRaceVolume, 1f);
    }

    public static void PlaySelect(float basePitch = 1f)
    {
        var mgr = EnsureInstance();
        if (mgr == null || mgr.config == null) return;
        float pitch = Mathf.Clamp(basePitch + Random.Range(-0.04f, 0.04f), 0.75f, 1.35f);
        mgr.PlayClip(mgr.config.ResolveSelect(), mgr.config.selectVolume, pitch);
    }

    public static void PlayBack()
    {
        var mgr = EnsureInstance();
        if (mgr == null || mgr.config == null) return;
        mgr.PlayClip(mgr.config.ResolveBack(), mgr.config.backVolume, Random.Range(0.96f, 1.02f));
    }

    public static void PlayToggle(bool isOn = true)
    {
        var mgr = EnsureInstance();
        if (mgr == null || mgr.config == null) return;
        mgr.PlayClip(mgr.config.ResolveToggle(), mgr.config.toggleVolume, isOn ? 1.04f : 0.94f);
    }

    public static void PlayPurchaseSuccess()
    {
        var mgr = EnsureInstance();
        if (mgr == null || mgr.config == null) return;
        mgr.PlayClip(mgr.config.ResolvePurchaseSuccess(), mgr.config.purchaseSuccessVolume, 1f);
    }

    public static void PlayPurchaseDenied()
    {
        var mgr = EnsureInstance();
        if (mgr == null || mgr.config == null) return;
        mgr.PlayClip(mgr.config.ResolvePurchaseDenied(), mgr.config.purchaseDeniedVolume, 1f);
    }

    private void PlayClip(AudioClip clip, float volumeScale, float pitch)
    {
        if (clip == null || sfxSource == null) return;

        float now = Time.unscaledTime;
        if (clip == lastClip && now - lastPlayedAt < DuplicateGuardSeconds)
            return;

        lastClip = clip;
        lastPlayedAt = now;

        sfxSource.pitch = Mathf.Clamp(pitch, 0.7f, 1.4f);
        sfxSource.PlayOneShot(clip, Mathf.Clamp(volumeScale, 0f, 1.5f));
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
