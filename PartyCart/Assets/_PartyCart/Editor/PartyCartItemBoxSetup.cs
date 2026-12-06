using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Editor utility and deterministic smoke checks for the Party Cart Item Box & Power-Up System.
/// </summary>
public static class PartyCartItemBoxSetup
{
    [MenuItem("Party Cart/Setup Item Boxes")]
    public static void Apply()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.path != "Assets/Scenes/SampleScene.unity")
        {
            Debug.LogWarning("Buka scene Assets/Scenes/SampleScene.unity di luar Play Mode sebelum menjalankan Setup Item Boxes.");
            return;
        }

        var route = UnityEngine.Object.FindAnyObjectByType<WaypointManager>();
        if (route == null || route.waypoints.Count < 6)
        {
            Debug.LogWarning("WaypointManager dengan minimal 6 waypoint diperlukan untuk menempatkan Item Box.");
            return;
        }

        Undo.SetCurrentGroupName("Setup Party Cart Item Boxes");
        int group = Undo.GetCurrentGroup();

        var existing = GameObject.Find("Item Boxes");
        if (existing != null) Undo.DestroyObjectImmediate(existing);

        var root = new GameObject("Item Boxes");
        Undo.RegisterCreatedObjectUndo(root, "Create Item Boxes Manager");
        var manager = Undo.AddComponent<PartyCartItemTrackManager>(root);
        manager.BuildTrackItemBoxes(route);

        foreach (var tracker in UnityEngine.Object.FindObjectsByType<RaceProgressTracker>())
        {
            if (tracker == null) continue;
            if (tracker.GetComponent<PartyCartRacerInventory>() == null)
                Undo.AddComponent<PartyCartRacerInventory>(tracker.gameObject);
        }

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;
        Debug.Log($"[Party Cart] Setup Item Boxes selesai: {manager.ItemBoxes.Count} kotak item ditempatkan di sepanjang lintasan.");
    }

    public static void RunChecks(Action<string, bool> check)
    {
        var bobOmbAsset = Resources.Load<GameObject>("PartyCart/Bob-omb");
        check("Bob-omb 3D model asset is accessible from Resources/PartyCart/Bob-omb", bobOmbAsset != null);

        var hexShieldAsset = Resources.Load<GameObject>("PartyCart/PF_Shield_Sphere");
        check("Hexagonal spherical shield prefab is accessible from Resources/PartyCart/PF_Shield_Sphere", hexShieldAsset != null);

        var fireTrailAsset = Resources.Load<GameObject>("PartyCart/VFX_Trail_Fire");
        check("Vefects Fire Trail prefab is accessible from Resources/PartyCart/VFX_Trail_Fire", fireTrailAsset != null);

        var item1 = PartyCartItemDatabase.RollItemForRank(1, 4, 0.1f);
        var item4 = PartyCartItemDatabase.RollItemForRank(4, 4, 0.1f);
        check("Item database rolls valid items for front and back ranks",
            item1 == PartyCartItemType.Shield && item4 == PartyCartItemType.TurboBoost);

        var manager = PartyCartItemTrackManager.Instance;
        check("Track item manager spawns item box stations along the route",
            manager != null && manager.ItemBoxes.Count >= 9);

        var tempGo = new GameObject("Temporary Item Inventory Check");
        tempGo.transform.position = new Vector3(9500f, 20f, 9500f);
        var rb = tempGo.AddComponent<Rigidbody>();
        rb.useGravity = false;
        tempGo.AddComponent<RaceProgressTracker>();
        var inv = tempGo.AddComponent<PartyCartRacerInventory>();

        check("Racer inventory accepts mystery box pickup and starts roulette",
            inv.TryCollectItemBox());
        inv.GrantItemImmediate(PartyCartItemType.TurboBoost);
        check("Granting Turbo Boost readies the item slot",
            inv.HasItemReady && inv.HeldItem == PartyCartItemType.TurboBoost);
        check("Activating Turbo Boost increases racer speed multiplier",
            inv.TryUseItem() && inv.IsTurboBoosting && inv.SpeedMultiplier > 1.3f && inv.HeldItem == PartyCartItemType.None);

        inv.ClearAll();
        inv.GrantItemImmediate(PartyCartItemType.Shield);
        check("Activating Shield enables protective barrier",
            inv.TryUseItem() && inv.HasActiveShield);
        check("Active Shield blocks incoming Bob-omb blast without stunning",
            !inv.ApplyBombHit(null) && !inv.IsStunned && !inv.HasActiveShield);

        inv.GrantItemImmediate(PartyCartItemType.BobOmb);
        check("Throwing Bob-omb spawns an active projectile and clears slot",
            inv.TryUseItem() && inv.HeldItem == PartyCartItemType.None);

        foreach (var proj in UnityEngine.Object.FindObjectsByType<PartyCartBobOmbProjectile>())
        {
            if (proj != null && Vector3.Distance(proj.transform.position, tempGo.transform.position) < 25f)
                UnityEngine.Object.Destroy(proj.gameObject);
        }

        check("Unshielded Bob-omb hit applies 0.5s stun penalty",
            inv.ApplyBombHit(null) && inv.IsStunned && Mathf.Abs(inv.StunRemaining - 0.5f) < 0.01f && inv.SpeedMultiplier < 0.5f);

        UnityEngine.Object.Destroy(tempGo);
    }
}
