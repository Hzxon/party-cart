using UnityEngine;

/// <summary>
/// Configuration asset for cartoon/arcade UI button & transaction click SFX (Profil B + A).
/// Stored at Resources/PartyCart/UISfxConfig.asset so PartyCartUISfxManager loads it automatically.
/// </summary>
[CreateAssetMenu(menuName = "Party Cart/UI SFX Config", fileName = "UISfxConfig")]
public sealed class PartyCartUISfxConfig : ScriptableObject
{
    public const string ResourcePath = "PartyCart/UISfxConfig";

    [Header("7 Core Click & Transaction Clips")]
    [Tooltip("Profil B: klik tombol utama (PLAY, CONTINUE, RACE THIS, RESUME, SAVE, RACE AGAIN).")]
    public AudioClip primaryClick;

    [Tooltip("Profil B bertenaga: tombol START RACE ↗.")]
    public AudioClip startRaceClick;

    [Tooltip("Profil A: pilihan kartu Map/Karakter, tab, difficulty pills, dropdown, Shop/Option.")]
    public AudioClip selectClick;

    [Tooltip("Profil A/B turun: tombol Back, Cancel, Close, Quit, dan Esc.")]
    public AudioClip backClick;

    [Tooltip("Saklar/toggle Fullscreen dan pagination.")]
    public AudioClip toggleSwitch;

    [Tooltip("Transaksi berhasil: Unlock karakter atau Upgrade stat.")]
    public AudioClip purchaseSuccess;

    [Tooltip("Transaksi gagal: koin tidak mencukupi.")]
    public AudioClip purchaseDenied;

    [Header("Per-Clip Volume Scale")]
    [Range(0f, 1.2f)] public float primaryVolume = 0.72f;
    [Range(0f, 1.2f)] public float startRaceVolume = 0.80f;
    [Range(0f, 1.2f)] public float selectVolume = 0.68f;
    [Range(0f, 1.2f)] public float backVolume = 0.62f;
    [Range(0f, 1.2f)] public float toggleVolume = 0.65f;
    [Range(0f, 1.2f)] public float purchaseSuccessVolume = 0.85f;
    [Range(0f, 1.2f)] public float purchaseDeniedVolume = 0.78f;

    public AudioClip ResolvePrimary() => primaryClick != null ? primaryClick : Resources.Load<AudioClip>("PartyCart/Audio/UI/SFX_UI_Click_Primary");
    public AudioClip ResolveStartRace() => startRaceClick != null ? startRaceClick : Resources.Load<AudioClip>("PartyCart/Audio/UI/SFX_UI_Click_StartRace");
    public AudioClip ResolveSelect() => selectClick != null ? selectClick : Resources.Load<AudioClip>("PartyCart/Audio/UI/SFX_UI_Click_Select");
    public AudioClip ResolveBack() => backClick != null ? backClick : Resources.Load<AudioClip>("PartyCart/Audio/UI/SFX_UI_Click_Back");
    public AudioClip ResolveToggle() => toggleSwitch != null ? toggleSwitch : Resources.Load<AudioClip>("PartyCart/Audio/UI/SFX_UI_Toggle_Switch");
    public AudioClip ResolvePurchaseSuccess() => purchaseSuccess != null ? purchaseSuccess : Resources.Load<AudioClip>("PartyCart/Audio/UI/SFX_UI_Purchase_Success");
    public AudioClip ResolvePurchaseDenied() => purchaseDenied != null ? purchaseDenied : Resources.Load<AudioClip>("PartyCart/Audio/UI/SFX_UI_Error_Denied");
}
