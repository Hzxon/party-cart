using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

/// <summary>
/// One-time project setup: creates the menu scene without changing SampleScene,
/// then places MainMenu before SampleScene in Build Settings.
/// </summary>
[InitializeOnLoad]
internal static class PartyCartMainMenuSceneSetup
{
    private const string MenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string GameScenePath = "Assets/Scenes/SampleScene.unity";
    private const string PanelSettingsPath = "Assets/Settings/PartyCartMenuPanelSettings.asset";
    private const string MenuUxmlPath = "Assets/Resources/Figma/Untitled/start.uxml";
    private const string ControllerPath = "Assets/_PartyCart/Scripts/UI/PartyCartStartMenu.cs";

    static PartyCartMainMenuSceneSetup()
    {
        EditorApplication.delayCall += EnsureMenuScene;
    }

    private static void EnsureMenuScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        var visualTree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(MenuUxmlPath);
        var controller = AssetDatabase.LoadAssetAtPath<MonoScript>(ControllerPath);
        if (visualTree == null || controller == null)
        {
            Debug.LogError("Party Cart menu setup stopped: the runtime UXML or controller asset is missing.");
            return;
        }

        var panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
        if (panelSettings == null)
        {
            panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            panelSettings.name = "Party Cart Menu Panel Settings";
            panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panelSettings.referenceResolution = new Vector2Int(2022, 1129);
            panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panelSettings.match = 0.5f;
            AssetDatabase.CreateAsset(panelSettings, PanelSettingsPath);
        }

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuScenePath) == null)
            CreateMenuScene(visualTree, panelSettings, controller);

        EnsureRaceCatalogMeshes();
        PutScenesInBuildOrder();
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuScenePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static void EnsureRaceCatalogMeshes()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<PartyCartRaceCatalog>("Assets/Resources/PartyCart/RaceCatalog.asset");
        if (catalog == null || catalog.characters == null) return;

        bool dirty = false;
        foreach (var ch in catalog.characters)
        {
            if (ch == null) continue;
            string fbxPath = null;
            if (ch.id == PartyCartCharacterVehicleApplier.IdCardboardMask)
                fbxPath = "Assets/_PartyCart/Models/Cardboard Mask/mii_cardboard_mask_kart.fbx";
            else if (ch.id == PartyCartCharacterVehicleApplier.IdRobberCar)
                fbxPath = "Assets/_PartyCart/Models/Robber in Food Car.fbxz/robber_food_car.fbx";

            if (!string.IsNullOrEmpty(fbxPath))
            {
                var mesh = AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<Mesh>().FirstOrDefault();
                if (mesh != null && !mesh.isReadable)
                {
                    var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                    if (importer != null)
                    {
                        importer.isReadable = true;
                        importer.SaveAndReimport();
                        mesh = AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<Mesh>().FirstOrDefault();
                    }
                }
                if (mesh != null && ch.sourceMesh != mesh)
                {
                    ch.sourceMesh = mesh;
                    dirty = true;
                }
            }
        }

        dirty |= AssignIfNull(ref catalog.potHeadBodyMesh, "Assets/_PartyCart/Models/PotHeadRacer/Body.asset");
        dirty |= AssignIfNull(ref catalog.potHeadBodyMaterial, "Assets/_PartyCart/Materials/PartyCartBodyPaint.mat");
        dirty |= AssignIfNull(ref catalog.wheelRimMaterial, "Assets/_PartyCart/Materials/Liveries/WeekendClub_Rim.mat");
        dirty |= AssignIfNull(ref catalog.tireRubberMaterial, "Assets/_PartyCart/Models/PotHeadRacer/SeparatedWheels/TireRubber.mat");

        string[] wheelNames = { "FrontLeft", "FrontRight", "RearLeft", "RearRight" };
        if (catalog.wheelRotatingMeshes == null || catalog.wheelRotatingMeshes.Length != 4)
        {
            catalog.wheelRotatingMeshes = new Mesh[4];
            dirty = true;
        }
        if (catalog.wheelFenderMeshes == null || catalog.wheelFenderMeshes.Length != 4)
        {
            catalog.wheelFenderMeshes = new Mesh[4];
            dirty = true;
        }
        if (catalog.wheelFenderMaterials == null || catalog.wheelFenderMaterials.Length != 4)
        {
            catalog.wheelFenderMaterials = new Material[4];
            dirty = true;
        }
        for (int i = 0; i < 4; i++)
        {
            dirty |= AssignIfNull(ref catalog.wheelRotatingMeshes[i], $"Assets/_PartyCart/Models/PotHeadRacer/SeparatedWheels/{wheelNames[i]}_Rotating.asset");
            dirty |= AssignIfNull(ref catalog.wheelFenderMeshes[i], $"Assets/_PartyCart/Models/PotHeadRacer/SeparatedWheels/{wheelNames[i]}_FixedLiner.asset");
            dirty |= AssignIfNull(ref catalog.wheelFenderMaterials[i], $"Assets/_PartyCart/Materials/Liveries/WeekendClub_{wheelNames[i]}FenderLiner.mat");
        }

        if (dirty)
        {
            EditorUtility.SetDirty(catalog);
        }
    }

    private static bool AssignIfNull<T>(ref T field, string assetPath) where T : Object
    {
        if (field != null) return false;
        var loaded = AssetDatabase.LoadAssetAtPath<T>(assetPath);
        if (loaded == null) return false;
        field = loaded;
        return true;
    }

    private static void CreateMenuScene(VisualTreeAsset visualTree, PanelSettings panelSettings, MonoScript controller)
    {
        var previousActiveScene = SceneManager.GetActiveScene();
        var menuScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);

        var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
        var camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.31f, 0.66f, 0.93f, 1f);
        camera.depth = -10f;
        camera.cullingMask = 0;
        cameraObject.transform.position = new Vector3(0f, 0f, -10f);
        cameraObject.AddComponent<AudioListener>();

        var menuObject = new GameObject("Main Menu UI");
        menuObject.SetActive(false);
        var document = menuObject.AddComponent<UIDocument>();
        document.panelSettings = panelSettings;
        document.visualTreeAsset = visualTree;
        menuObject.AddComponent(controller.GetClass());
        menuObject.SetActive(true);

        EditorSceneManager.MarkSceneDirty(menuScene);
        if (!EditorSceneManager.SaveScene(menuScene, MenuScenePath))
            Debug.LogError("Party Cart menu scene could not be saved.");

        EditorSceneManager.CloseScene(menuScene, true);
        if (previousActiveScene.IsValid() && previousActiveScene.isLoaded)
            SceneManager.SetActiveScene(previousActiveScene);
    }

    private static void PutScenesInBuildOrder()
    {
        var scenes = EditorBuildSettings.scenes.ToList();
        var sampleSceneExists = scenes.Any(scene => scene.path == GameScenePath);
        var menuIsAlreadyFirst = scenes.Count > 0
            && scenes[0].path == MenuScenePath
            && scenes[0].enabled
            && sampleSceneExists;
        if (menuIsAlreadyFirst)
            return;

        scenes.RemoveAll(scene => scene.path == MenuScenePath);
        scenes.Insert(0, new EditorBuildSettingsScene(MenuScenePath, true));

        if (!scenes.Any(scene => scene.path == GameScenePath))
            scenes.Add(new EditorBuildSettingsScene(GameScenePath, true));

        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
