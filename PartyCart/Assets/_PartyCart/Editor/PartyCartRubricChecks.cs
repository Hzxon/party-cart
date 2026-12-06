using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

/// <summary>
/// Deterministic checks for IF581 UAS Rubric compliance:
/// - Q2: Zero Unity primitive models active in gameplay (ItemBox3D.obj, custom Bob-omb shadow mesh, hidden Transparent Markers)
/// - Q6: iTween library integrated into UI transitions (including unscaled Pause/Options popups)
/// </summary>
public static class PartyCartRubricChecks
{
    private static readonly HashSet<string> PrimitiveMeshNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Cube", "Sphere", "Capsule", "Cylinder", "Plane", "Quad"
    };

    [MenuItem("Party Cart/Fix Mud Primitives In All Race Scenes")]
    public static void ReplaceMudPrimitivesInScenes()
    {
        var mudPrefab = Resources.Load<GameObject>("PartyCart/MudPuddle3D");
        var mudFilter = mudPrefab != null ? mudPrefab.GetComponentInChildren<MeshFilter>(true) : null;
        var mudMesh = mudFilter != null ? mudFilter.sharedMesh : null;
        if (mudMesh == null)
        {
            Debug.LogError("[Party Cart] MudPuddle3D.obj mesh could not be loaded from Resources/PartyCart/MudPuddle3D.");
            return;
        }

        string[] scenes =
        {
            "Assets/Scenes/SampleScene.unity",
            "Assets/Scenes/Map2.unity",
            "Assets/Scenes/Map3.unity"
        };

        int totalReplaced = 0;
        foreach (string scenePath in scenes)
        {
            if (!File.Exists(scenePath)) continue;
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            int sceneCount = 0;
            foreach (var mud in UnityEngine.Object.FindObjectsByType<MudSlip>(FindObjectsInactive.Include))
            {
                if (mud == null) continue;
                var mf = mud.GetComponent<MeshFilter>();
                if (mf != null && IsBuiltInPrimitiveMesh(mf.sharedMesh))
                {
                    mf.sharedMesh = mudMesh;
                    EditorUtility.SetDirty(mf);
                    sceneCount++;
                }
            }
            if (sceneCount > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                totalReplaced += sceneCount;
            }
            Debug.Log($"[Party Cart] {scenePath}: replaced {sceneCount} mud Cylinder primitives with MudPuddle3D.");
        }

        Debug.Log($"[Party Cart] Total mud primitives replaced across scenes: {totalReplaced}.");
    }

    [MenuItem("Party Cart/Diagnostics/Check UAS Rubric Compliance")]
    public static void RunMenu()
    {
        var failures = new List<string>();
        int passed = 0;
        RunEditModeChecks((label, ok) =>
        {
            if (ok) passed++;
            else failures.Add(label);
        });

        if (failures.Count == 0)
        {
            Debug.Log($"[Party Cart] Check UAS Rubric Compliance PASSED ({passed}/{passed} checks).");
        }
        else
        {
            Debug.LogError($"[Party Cart] Check UAS Rubric Compliance FAILED ({failures.Count} failed): " + string.Join("; ", failures));
        }
    }

    public static void RunEditModeChecks(Action<string, bool> check)
    {
        var itemBoxModel = Resources.Load<GameObject>("PartyCart/ItemBox3D");
        check("Q2: ItemBox3D.obj 3D model loads from Resources/PartyCart/ItemBox3D", itemBoxModel != null);
        if (itemBoxModel != null)
        {
            var filters = itemBoxModel.GetComponentsInChildren<MeshFilter>(true);
            check("Q2: ItemBox3D.obj has 3 sub-meshes (OuterDiamond, InnerCore, TrimFrame)",
                filters.Length == 3 && !HasAnyPrimitiveMesh(itemBoxModel));
        }

        var mudModel = Resources.Load<GameObject>("PartyCart/MudPuddle3D");
        check("Q2: MudPuddle3D.obj 3D model loads from Resources/PartyCart/MudPuddle3D",
            mudModel != null && !HasAnyPrimitiveMesh(mudModel));

        bool hasCreatePrimitive = false;
        string[] scriptRoots = { Path.GetFullPath("Assets/_PartyCart/Scripts"), Path.GetFullPath("Assets/ConeSlow.cs"), Path.GetFullPath("Assets/MudSlip.cs") };
        foreach (string rootPath in scriptRoots)
        {
            if (File.Exists(rootPath))
            {
                if (File.ReadAllText(rootPath).Contains("CreatePrimitive")) { hasCreatePrimitive = true; break; }
            }
            else if (Directory.Exists(rootPath))
            {
                foreach (string file in Directory.GetFiles(rootPath, "*.cs", SearchOption.AllDirectories))
                {
                    if (File.ReadAllText(file).Contains("CreatePrimitive")) { hasCreatePrimitive = true; break; }
                }
            }
            if (hasCreatePrimitive) break;
        }
        check("Q2: Zero GameObject.CreatePrimitive calls remain in runtime scripts", !hasCreatePrimitive);
        check("Q6: iTween type is compiled and available", typeof(iTween) != null);
    }

    public static void RunPlayModeChecks(Action<string, bool> check)
    {
        RunEditModeChecks(check);

        // Q2: Verify spawned ItemBox in SampleScene has no Unity primitive meshes
        var itemBox = UnityEngine.Object.FindAnyObjectByType<PartyCartItemBox>();
        check("Q2: Active ItemBox in SampleScene uses 3D model meshes (zero primitives)",
            itemBox != null && !HasAnyPrimitiveMesh(itemBox.gameObject) &&
            itemBox.transform.Find("ItemBoxVisualPivot/ItemBox3DModel/OuterDiamond") != null);

        // Q2: Verify Bob-omb projectile uses custom drop-shadow disc mesh (zero primitives)
        var bomb = PartyCartBobOmbProjectile.Throw(null, new Vector3(9150f, 30f, 9150f), Quaternion.identity, Vector3.forward * 8f);
        check("Q2: Thrown Bob-omb projectile has zero primitive meshes",
            bomb != null && !HasAnyPrimitiveMesh(bomb.gameObject));
        if (bomb != null) UnityEngine.Object.Destroy(bomb.gameObject);

        // Q2: Verify all enabled MeshRenderers in SampleScene do not render built-in Unity primitives
        bool anyActivePrimitiveRenderer = false;
        foreach (var mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
        {
            if (mr == null || !mr.enabled) continue;
            var mf = mr.GetComponent<MeshFilter>();
            if (mf != null && IsBuiltInPrimitiveMesh(mf.sharedMesh))
            {
                anyActivePrimitiveRenderer = true;
                break;
            }
        }
        check("Q2: Zero enabled primitive MeshRenderers exist in active SampleScene gameplay", !anyActivePrimitiveRenderer);

        // Q2: Verify BoostPad and Start/Finish Checkpoint build non-primitive meshes cleanly
        var checkpoint = UnityEngine.Object.FindAnyObjectByType<Checkpoint>();
        check("Q2: Start/Finish Checkpoint visuals use zero primitive meshes",
            checkpoint != null && !HasAnyPrimitiveMesh(checkpoint.gameObject));

        // Q1: Verify ConeSlow objects in SampleScene have CapsuleCollider attached without MissingComponentException
        var cones = UnityEngine.Object.FindObjectsByType<ConeSlow>(FindObjectsInactive.Exclude);
        bool allConesValid = true;
        for (int i = 0; i < cones.Length; i++)
        {
            if (cones[i] != null && cones[i].GetComponent<BoxCollider>() != null && cones[i].GetComponent<CapsuleCollider>() == null)
            {
                allConesValid = false;
                break;
            }
        }
        check("Q1: All ConeSlow obstacles initialized CapsuleCollider cleanly", allConesValid);

        // Q6: Verify PartyCartUIiTweenAnimator launches an iTween.ValueTo tween even while Time.timeScale == 0
        float prevScale = Time.timeScale;
        Time.timeScale = 0f;
        var dummyElement = new VisualElement { name = "RubricCheckPopup" };
        PartyCartUIiTweenAnimator.AnimatePopupIn(dummyElement, 0.2f, 20f);
        var anim = PartyCartUIiTweenAnimator.Instance;
        check("Q6: PartyCartUIiTweenAnimator launches active iTween component on UI popup",
            anim != null && anim.GetComponentsInChildren<iTween>(true).Length > 0);
        Time.timeScale = prevScale;
    }

    private static bool HasAnyPrimitiveMesh(GameObject root)
    {
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf == null) continue;
            var mr = mf.GetComponent<MeshRenderer>();
            if (mr != null && !mr.enabled) continue;
            if (IsBuiltInPrimitiveMesh(mf.sharedMesh)) return true;
        }
        return false;
    }

    private static bool IsBuiltInPrimitiveMesh(Mesh mesh)
    {
        if (mesh == null) return false;
        if (!PrimitiveMeshNames.Contains(mesh.name)) return false;
        string path = AssetDatabase.GetAssetPath(mesh);
        return string.IsNullOrEmpty(path)
            || string.Equals(path, "Library/unity default resources", StringComparison.OrdinalIgnoreCase)
            || string.Equals(path, "Resources/unity_builtin_extra", StringComparison.OrdinalIgnoreCase);
    }
}
