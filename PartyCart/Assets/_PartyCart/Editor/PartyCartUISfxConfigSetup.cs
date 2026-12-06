using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Configures the 7 UI SFX clips for low-latency DecompressOnLoad mono playback
/// and creates/populates Resources/PartyCart/UISfxConfig.asset.
/// </summary>
[InitializeOnLoad]
internal static class PartyCartUISfxConfigSetup
{
    private const string AssetPath = "Assets/Resources/PartyCart/UISfxConfig.asset";
    private const string PrimaryPath = "Assets/Resources/PartyCart/Audio/UI/SFX_UI_Click_Primary.ogg";
    private const string StartRacePath = "Assets/Resources/PartyCart/Audio/UI/SFX_UI_Click_StartRace.ogg";
    private const string SelectPath = "Assets/Resources/PartyCart/Audio/UI/SFX_UI_Click_Select.ogg";
    private const string BackPath = "Assets/Resources/PartyCart/Audio/UI/SFX_UI_Click_Back.ogg";
    private const string TogglePath = "Assets/Resources/PartyCart/Audio/UI/SFX_UI_Toggle_Switch.ogg";
    private const string PurchaseSuccessPath = "Assets/Resources/PartyCart/Audio/UI/SFX_UI_Purchase_Success.ogg";
    private const string PurchaseDeniedPath = "Assets/Resources/PartyCart/Audio/UI/SFX_UI_Error_Denied.ogg";

    static PartyCartUISfxConfigSetup()
    {
        EditorApplication.delayCall += EnsureSetup;
    }

    [MenuItem("Party Cart/Audio/Select UI SFX Config")]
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

    private static PartyCartUISfxConfig EnsureAssetExists()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return AssetDatabase.LoadAssetAtPath<PartyCartUISfxConfig>(AssetPath);

        ConfigureSfxImporter(PrimaryPath);
        ConfigureSfxImporter(StartRacePath);
        ConfigureSfxImporter(SelectPath);
        ConfigureSfxImporter(BackPath);
        ConfigureSfxImporter(TogglePath);
        ConfigureSfxImporter(PurchaseSuccessPath);
        ConfigureSfxImporter(PurchaseDeniedPath);

        var config = AssetDatabase.LoadAssetAtPath<PartyCartUISfxConfig>(AssetPath);
        bool created = false;
        if (config == null)
        {
            string dir = Path.GetDirectoryName(AssetPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            config = ScriptableObject.CreateInstance<PartyCartUISfxConfig>();
            AssetDatabase.CreateAsset(config, AssetPath);
            created = true;
        }

        bool dirty = created;
        AssignIfEmpty(ref config.primaryClick, PrimaryPath, ref dirty);
        AssignIfEmpty(ref config.startRaceClick, StartRacePath, ref dirty);
        AssignIfEmpty(ref config.selectClick, SelectPath, ref dirty);
        AssignIfEmpty(ref config.backClick, BackPath, ref dirty);
        AssignIfEmpty(ref config.toggleSwitch, TogglePath, ref dirty);
        AssignIfEmpty(ref config.purchaseSuccess, PurchaseSuccessPath, ref dirty);
        AssignIfEmpty(ref config.purchaseDenied, PurchaseDeniedPath, ref dirty);

        if (dirty)
        {
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
        }
        return config;
    }

    private static void AssignIfEmpty(ref AudioClip target, string path, ref bool dirty)
    {
        if (target != null) return;
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        if (clip != null)
        {
            target = clip;
            dirty = true;
        }
    }

    private static void ConfigureSfxImporter(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null) return;

        bool changed = false;
        if (!importer.forceToMono)
        {
            importer.forceToMono = true;
            changed = true;
        }
        if (importer.loadInBackground)
        {
            importer.loadInBackground = false;
            changed = true;
        }

        var settings = importer.defaultSampleSettings;
        if (settings.loadType != AudioClipLoadType.DecompressOnLoad ||
            settings.compressionFormat != AudioCompressionFormat.PCM ||
            !settings.preloadAudioData)
        {
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.PCM;
            settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings;
            changed = true;
        }

        if (changed)
        {
            importer.SaveAndReimport();
        }
    }
}
