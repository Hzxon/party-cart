using UnityEngine;

/// <summary>
/// Configuration asset for Lobby, Map/Character Selection, and Race background music.
/// Stored at Resources/PartyCart/MusicConfig.asset so PartyCartMusicManager loads it across all scenes.
/// </summary>
[CreateAssetMenu(menuName = "Party Cart/Music Config", fileName = "MusicConfig")]
public sealed class PartyCartMusicConfig : ScriptableObject
{
    public const string ResourcePath = "PartyCart/MusicConfig";

    [Header("Background Music Clips")]
    [Tooltip("Musik latar saat berada di Main Menu (Lobby).")]
    public AudioClip lobbyMusic;

    [Tooltip("Musik latar saat berada di menu pemilihan map, karakter, dan Garage Shop.")]
    public AudioClip selectionMusic;

    [Tooltip("Musik latar utama saat hitung mundur 3-2-1 GO! dan balapan berlangsung.")]
    public AudioClip raceMusic;

    [Tooltip("Opsional: musik khusus lap terakhir. Jika kosong dan balapan lebih dari 1 lap, musik balapan utama sedikit dipercepat.")]
    public AudioClip finalLapMusic;

    [Tooltip("Musik saat layar hasil finish muncul (Standings). Jika kosong, musik balapan diturunkan volumenya secara halus.")]
    public AudioClip resultsMusic;

    [Header("Map-Specific Race Music")]
    [Tooltip("Musik balapan khusus untuk map Medieval Keep (scene Map3).")]
    public AudioClip medievalRaceMusic;

    [Header("Playback Mix")]
    [Range(0f, 1f)] public float lobbyVolume = 0.72f;
    [Range(0f, 1f)] public float selectionVolume = 0.74f;
    [Range(0f, 1f)] public float raceVolume = 0.80f;
    [Range(0f, 1f)] public float finalLapVolume = 0.88f;
    [Range(0f, 1f)] public float resultsVolume = 0.74f;

    [Header("Transitions & Tension")]
    [Tooltip("Durasi crossfade antar lagu di menu/balapan (detik).")]
    [Min(0.05f)] public float fadeSeconds = 0.75f;

    [Tooltip("Durasi fade-out saat masuk ke intro kamera balapan agar intro hening tanpa BGM.")]
    [Min(0.05f)] public float introFadeOutSeconds = 0.40f;

    [Tooltip("Durasi fade-in saat angka 3-2-1 GO! mulai muncul.")]
    [Min(0.05f)] public float countdownFadeInSeconds = 0.25f;

    [Tooltip("Kenaikan pitch/tempo ringan pada lap terakhir (bila tidak memakai finalLapMusic terpisah).")]
    [Range(1f, 1.2f)] public float finalLapPitch = 1.05f;

    public AudioClip ResolveLobbyClip() => lobbyMusic != null ? lobbyMusic : Resources.Load<AudioClip>("PartyCart/Audio/BGM_Lobby_Loading1");
    public AudioClip ResolveSelectionClip() => selectionMusic != null ? selectionMusic : Resources.Load<AudioClip>("PartyCart/Audio/BGM_Selection_Loading2");
    public AudioClip ResolveRaceClip() => raceMusic != null ? raceMusic : Resources.Load<AudioClip>("PartyCart/Audio/BGM_Race_FestivalDay");
    public AudioClip ResolveMedievalRaceClip() => medievalRaceMusic != null ? medievalRaceMusic : Resources.Load<AudioClip>("PartyCart/Audio/BGM_Race_MedievalKeep");
    public AudioClip ResolveRaceClip(string sceneName)
    {
        if (string.Equals(sceneName, "Map3", System.StringComparison.OrdinalIgnoreCase))
        {
            var medieval = ResolveMedievalRaceClip();
            if (medieval != null) return medieval;
        }
        return ResolveRaceClip();
    }
    public AudioClip ResolveFinalLapClip() => finalLapMusic != null ? finalLapMusic : Resources.Load<AudioClip>("PartyCart/Audio/FinalLapMusic");
    public AudioClip ResolveResultsClip() => resultsMusic != null ? resultsMusic : Resources.Load<AudioClip>("PartyCart/Audio/BGM_Results_Standings");
}
