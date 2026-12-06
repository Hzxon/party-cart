using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Copies curated Cartoon FX Remaster (JMO) one-shot and loop prefabs into
/// Assets/Resources/PartyCart/VFX/ so runtime VFX scripts can load them via Resources.Load.
/// Never modifies the original ThirdParty prefabs.
/// </summary>
[InitializeOnLoad]
public static class PartyCartVfxSetup
{
    public const string VfxResourcesFolder = "Assets/Resources/PartyCart/VFX";

    private struct PrefabMapping
    {
        public string sourcePath;
        public string targetName;
    }

    private static readonly PrefabMapping[] Mappings =
    {
        new PrefabMapping
        {
            sourcePath = "Assets/ThirdParty/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Explosions/CFXR2 WW Explosion.prefab",
            targetName = "CFXR_Bomb_Explosion_Main.prefab"
        },
        new PrefabMapping
        {
            sourcePath = "Assets/ThirdParty/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Explosions/CFXR3 Fire Explosion B.prefab",
            targetName = "CFXR_Bomb_Explosion_Core.prefab"
        },
        new PrefabMapping
        {
            sourcePath = "Assets/ThirdParty/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Texts/CFXR _BOOM_.prefab",
            targetName = "CFXR_Bomb_BoomText.prefab"
        },
        new PrefabMapping
        {
            sourcePath = "Assets/ThirdParty/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Misc/CFXR Magic Poof.prefab",
            targetName = "CFXR_ItemBox_Poof.prefab"
        },
        new PrefabMapping
        {
            sourcePath = "Assets/ThirdParty/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Misc/CFXR2 Shiny Item (Loop).prefab",
            targetName = "CFXR_ItemBox_Aura.prefab"
        },
        new PrefabMapping
        {
            sourcePath = "Assets/ThirdParty/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Impacts/CFXR Impact Glowing HDR (Blue).prefab",
            targetName = "CFXR_Shield_Impact.prefab"
        },
        new PrefabMapping
        {
            sourcePath = "Assets/ThirdParty/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Misc/CFXR Flash.prefab",
            targetName = "CFXR_Shield_Flash.prefab"
        }
    };

    static PartyCartVfxSetup()
    {
        EditorApplication.delayCall += EnsureSetup;
    }

    [MenuItem("Party Cart/Setup VFX Resources")]
    public static void SetupAll()
    {
        EnsureSetup(true);
    }

    private static void EnsureSetup() => EnsureSetup(false);

    private static void EnsureSetup(bool logSummary)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        if (!Directory.Exists(VfxResourcesFolder))
        {
            Directory.CreateDirectory(VfxResourcesFolder);
        }

        int copied = 0;
        for (int i = 0; i < Mappings.Length; i++)
        {
            string dstPath = VfxResourcesFolder + "/" + Mappings[i].targetName;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(dstPath) != null) continue;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(Mappings[i].sourcePath) == null) continue;

            if (AssetDatabase.CopyAsset(Mappings[i].sourcePath, dstPath))
            {
                copied++;
            }
        }

        if (copied > 0)
        {
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        if (logSummary)
        {
            Debug.Log($"[Party Cart] Setup VFX Resources selesai ({copied} prefab baru disalin ke {VfxResourcesFolder}).");
        }
    }
}
