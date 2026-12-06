using System;
using UnityEngine;

[Serializable]
public sealed class PartyCartMapOption
{
    public string id;
    public string displayName;
    [Tooltip("An enabled scene in Build Settings.")]
    public string sceneName;
    public Texture2D preview;
    [Tooltip("Optional X/Z centerline points for the route preview.")]
    public Vector2[] route = Array.Empty<Vector2>();
}

[Serializable]
public sealed class PartyCartCharacterOption
{
    public string id;
    public string displayName;
    public Texture2D preview;
    public Texture2D portrait;
    [Tooltip("Source 3D mesh model for additional characters (optional for default Pot Head).")]
    public Mesh sourceMesh;
    // Maximum scale for 5-box stats (1 box = 20%).
    public const float MaxSpeedScale = 50f;
    public const float MaxTurnScale = 125f;
    public const float MaxGripScale = 10f;

    [Tooltip("Top speed (m/s) from FungsiGerak. Pot Head = 30 matching SampleScene tuning (max scale 50).")]
    public float speed = 30f;
    [Tooltip("Steering speed (deg/s) from FungsiGerak. Default Pot Head = 100 (max scale 125).")]
    public float turnSpeed = 100f;
    [Tooltip("Tire track grip from FungsiGerak. Default Pot Head = 8 (max scale 10).")]
    public float grip = 8f;
    [Tooltip("Coin price required to unlock this vehicle in the Shop (0 = unlocked by default).")]
    public int unlockPrice = 0;

    public int SpeedBoxes => ToFiveBoxes(speed > 0.01f ? speed : 30f, MaxSpeedScale);
    public int HandlingBoxes => ToFiveBoxes(turnSpeed > 0.01f ? turnSpeed : 100f, MaxTurnScale);
    public int AccuracyBoxes => ToFiveBoxes(grip > 0.01f ? grip : 8f, MaxGripScale);

    public static int ToFiveBoxes(float value, float maxScale)
    {
        return Mathf.Clamp(Mathf.RoundToInt((value / Mathf.Max(0.01f, maxScale)) * 5f), 1, 5);
    }
}

/// <summary>Real menu content, separate from the illustrative design mockups.</summary>
[CreateAssetMenu(menuName = "Party Cart/Race Catalog", fileName = "RaceCatalog")]
public sealed class PartyCartRaceCatalog : ScriptableObject
{
    public PartyCartMapOption[] maps = Array.Empty<PartyCartMapOption>();
    // Additional character models must also be integrated with gameplay when authored.
    // The first real entry is the Pot Head racer already present in SampleScene.
    public PartyCartCharacterOption[] characters = Array.Empty<PartyCartCharacterOption>();

    [Header("Shared 3D Kart Studio Assets (Auto-populated for Editor & Builds)")]
    public Mesh potHeadBodyMesh;
    public Material potHeadBodyMaterial;
    public Material wheelRimMaterial;
    public Material tireRubberMaterial;
    public Mesh[] wheelRotatingMeshes = Array.Empty<Mesh>();
    public Mesh[] wheelFenderMeshes = Array.Empty<Mesh>();
    public Material[] wheelFenderMaterials = Array.Empty<Material>();
}

/// <summary>Confirmed choices survive scene changes/replay, but not a new play session.</summary>
public static class PartyCartRaceChoice
{
    public static string MapId { get; private set; } = string.Empty;
    public static string CharacterId { get; private set; } = string.Empty;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        MapId = string.Empty;
        CharacterId = string.Empty;
    }

    public static void Confirm(PartyCartMapOption map, PartyCartCharacterOption character)
    {
        MapId = map.id;
        CharacterId = character.id;
    }
}
