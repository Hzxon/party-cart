using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Ensures Resources/PartyCart/MusicConfig.asset exists, configures imported BGM clips
/// with clean streaming/Vorbis compression, and wires Lobby / Selection / Race clips.
/// </summary>
[InitializeOnLoad]
internal static class PartyCartMusicConfigSetup
{
    private const string AssetPath = "Assets/Resources/PartyCart/MusicConfig.asset";
    private const string LobbyAudioPath = "Assets/Resources/PartyCart/Audio/BGM_Lobby_Loading1.wav";
    private const string SelectionAudioPath = "Assets/Resources/PartyCart/Audio/BGM_Selection_Loading2.wav";
    private const string RaceAudioPath = "Assets/Resources/PartyCart/Audio/BGM_Race_FestivalDay.wav";
    private const string MedievalRaceAudioPath = "Assets/Resources/PartyCart/Audio/BGM_Race_MedievalKeep.wav";
    private const string ResultsAudioPath = "Assets/Resources/PartyCart/Audio/BGM_Results_Standings.wav";

    static PartyCartMusicConfigSetup()
    {
        EditorApplication.delayCall += EnsureSetup;
    }

    [MenuItem("Party Cart/Audio/Select Music Config")]
    public static void SelectConfig()
    {
        var asset = EnsureAssetExists();
        if (asset != null)
        {
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }
    }

    private static void EnsureSetup()
    {
        EnsureAssetExists();
    }

    private static PartyCartMusicConfig EnsureAssetExists()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return AssetDatabase.LoadAssetAtPath<PartyCartMusicConfig>(AssetPath);

        ConfigureMusicImporter(LobbyAudioPath);
        ConfigureMusicImporter(SelectionAudioPath);
        ConfigureMusicImporter(RaceAudioPath);
        ConfigureMusicImporter(MedievalRaceAudioPath);
        ConfigureMusicImporter(ResultsAudioPath);

        var config = AssetDatabase.LoadAssetAtPath<PartyCartMusicConfig>(AssetPath);
        bool created = false;
        if (config == null)
        {
            string dir = Path.GetDirectoryName(AssetPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            config = ScriptableObject.CreateInstance<PartyCartMusicConfig>();
            AssetDatabase.CreateAsset(config, AssetPath);
            created = true;
        }

        bool dirty = created;
        var lobbyClip = AssetDatabase.LoadAssetAtPath<AudioClip>(LobbyAudioPath);
        var selectionClip = AssetDatabase.LoadAssetAtPath<AudioClip>(SelectionAudioPath);
        var raceClip = AssetDatabase.LoadAssetAtPath<AudioClip>(RaceAudioPath);
        var medievalRaceClip = AssetDatabase.LoadAssetAtPath<AudioClip>(MedievalRaceAudioPath);
        var resultsClip = AssetDatabase.LoadAssetAtPath<AudioClip>(ResultsAudioPath);

        if (config.lobbyMusic == null && lobbyClip != null) { config.lobbyMusic = lobbyClip; dirty = true; }
        if (config.selectionMusic == null && selectionClip != null) { config.selectionMusic = selectionClip; dirty = true; }
        if (config.raceMusic == null && raceClip != null) { config.raceMusic = raceClip; dirty = true; }
        if (config.medievalRaceMusic == null && medievalRaceClip != null) { config.medievalRaceMusic = medievalRaceClip; dirty = true; }
        if (config.resultsMusic == null && resultsClip != null)
        {
            config.resultsMusic = resultsClip;
            if (Mathf.Approximately(config.resultsVolume, 0.50f))
                config.resultsVolume = 0.74f;
            dirty = true;
        }

        if (dirty)
        {
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
        }
        return config;
    }

    private static void ConfigureMusicImporter(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null) return;

        bool changed = false;
        if (!importer.loadInBackground)
        {
            importer.loadInBackground = true;
            changed = true;
        }

        var settings = importer.defaultSampleSettings;
        if (settings.loadType != AudioClipLoadType.Streaming ||
            settings.compressionFormat != AudioCompressionFormat.Vorbis ||
            Mathf.Abs(settings.quality - 0.75f) > 0.01f)
        {
            settings.loadType = AudioClipLoadType.Streaming;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.75f;
            importer.defaultSampleSettings = settings;
            changed = true;
        }

        if (changed)
        {
            importer.SaveAndReimport();
        }
    }
}
