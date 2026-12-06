using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;

/// <summary>
/// Renders real 1600x900 3D in-engine screenshots of Map2 (Frost Valley) and Map3 (Medieval Keep)
/// onto their Map Select preview textures without modifying the saved scenes.
/// </summary>
[InitializeOnLoad]
public static class PartyCartMapScreenshotCapturer
{
    private const string RequestPath = "Temp/PartyCartCaptureMaps.request";

    static PartyCartMapScreenshotCapturer()
    {
        if (File.Exists(RequestPath))
            EditorApplication.delayCall += CaptureWhenReady;
    }

    private static void CaptureWhenReady()
    {
        if (!File.Exists(RequestPath)) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += CaptureWhenReady;
            return;
        }

        // Never discard unsaved scene changes in the active Editor session.
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            if (SceneManager.GetSceneAt(i).isDirty)
                return;
        }

        File.Delete(RequestPath);
        CaptureAll();
    }

    [MenuItem("Party Cart/Capture Track Previews (Map2 & Map3)")]
    public static void CaptureAll()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Exit Play Mode before capturing track previews.");
            return;
        }

        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            if (SceneManager.GetSceneAt(i).isDirty)
            {
                Debug.LogWarning("Save open scene changes before capturing track previews.");
                return;
            }
        }

        string previousScene = SceneManager.GetActiveScene().path;
        try
        {
            CaptureTrack("Assets/Scenes/Map2.unity", "Assets/_PartyCart/UI/Selection/Map_WinterFrost.png", 0.121f);
            CaptureTrack("Assets/Scenes/Map3.unity", "Assets/_PartyCart/UI/Selection/Map_MedievalKeep.png", 0.079f);
        }
        finally
        {
            if (!string.IsNullOrEmpty(previousScene) && File.Exists(previousScene))
                EditorSceneManager.OpenScene(previousScene, OpenSceneMode.Single);
        }

        AssetDatabase.ImportAsset("Assets/_PartyCart/UI/Selection/Map_WinterFrost.png", ImportAssetOptions.ForceUpdate);
        AssetDatabase.ImportAsset("Assets/_PartyCart/UI/Selection/Map_MedievalKeep.png", ImportAssetOptions.ForceUpdate);
        AssetDatabase.Refresh();
        Debug.Log("Party Cart: Captured real 3D track previews for Map2 and Map3.");
    }

    public static void CaptureAndBuildPerf()
    {
        CaptureAll();
        PartyCartPerformanceBuild.Build();
    }

    private static void CaptureTrack(string scenePath, string outPngPath, float targetFraction)
    {
        if (!File.Exists(scenePath)) return;
        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        // Rebuild extruded road and spline barriers/props so the track renders completely.
        var extrude = UnityEngine.Object.FindAnyObjectByType<SplineExtrude>();
        if (extrude != null) extrude.Rebuild();
        foreach (var inst in UnityEngine.Object.FindObjectsByType<SplineInstantiate>(FindObjectsInactive.Exclude))
        {
            if (inst != null) inst.UpdateInstances();
        }

        // Hide player, AI karts, HUDs, and transparent checkpoint quads temporarily (scene is not saved).
        SetActiveIfFound("Mobil", false);
        SetActiveIfFound("Opponents", false);
        SetActiveIfFound("Lap HUD", false);
        SetActiveIfFound("Race Countdown HUD", false);
        SetActiveIfFound("Race Info HUD", false);
        foreach (var cp in UnityEngine.Object.FindObjectsByType<Checkpoint>(FindObjectsInactive.Exclude))
        {
            if (cp == null) continue;
            if (cp.checkpointIndex == 0)
            {
                cp.EnsureFinishCheckeredVisuals();
            }
            foreach (var mf in cp.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.gameObject.name == "FinishCheckeredStrip") continue;
                if (mf.gameObject.name == "Transparent Marker" || (mf.sharedMesh != null && mf.sharedMesh.name == "Quad"))
                {
                    var mr = mf.GetComponent<MeshRenderer>();
                    if (mr != null) mr.enabled = false;
                }
            }
        }

        // Apply crisp lighting & fog matching runtime atmosphere
        if (scenePath.EndsWith("Map2.unity"))
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.76f, 0.87f, 0.97f, 1f);
            RenderSettings.fogDensity = 0.0017f;
            if (RenderSettings.sun != null) { RenderSettings.sun.color = new Color(0.92f, 0.96f, 1f, 1f); RenderSettings.sun.intensity = 1.55f; }
        }
        else if (scenePath.EndsWith("Map3.unity"))
        {
            RenderSettings.fog = false;
            if (RenderSettings.sun != null) { RenderSettings.sun.color = new Color(1f, 0.96f, 0.86f, 1f); RenderSettings.sun.intensity = 1.5f; }
        }

        // Pick camera framing along the scenic spline curve.
        Vector3 camPos = new Vector3(0f, 12f, -15f);
        Vector3 lookTarget = Vector3.zero;
        var waypoints = UnityEngine.Object.FindAnyObjectByType<WaypointManager>();
        if (waypoints != null)
        {
            waypoints.BuildWaypointList();
            int count = waypoints.waypoints.Count;
            if (count > 10)
            {
                int idx = Mathf.Clamp(Mathf.RoundToInt(targetFraction * count), 0, count - 1);
                Vector3 basePos = waypoints.GetWaypoint(idx).transform.position;
                Vector3 fwdPos = waypoints.GetWaypoint(idx + 5).transform.position;
                Vector3 dir = Vector3.ProjectOnPlane(fwdPos - basePos, Vector3.up).normalized;
                if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
                Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;

                // Elevated hero angle matching Map_HutanSakura: ~10m above track looking along curve
                camPos = basePos - dir * 12f + right * 4.5f + Vector3.up * 10.5f;
                lookTarget = basePos + dir * 48f + Vector3.up * 2.2f;
            }
        }

        Camera cam = Camera.main;
        bool createdTempCam = false;
        if (cam == null)
        {
            var camGo = new GameObject("TempPreviewCam");
            cam = camGo.AddComponent<Camera>();
            createdTempCam = true;
        }

        var prevTarget = cam.targetTexture;
        var prevPos = cam.transform.position;
        var prevRot = cam.transform.rotation;
        float prevFov = cam.fieldOfView;

        const int width = 1600;
        const int height = 900;
        var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
        var prevActive = RenderTexture.active;

        try
        {
            cam.transform.position = camPos;
            cam.transform.rotation = Quaternion.LookRotation((lookTarget - camPos).normalized, Vector3.up);
            cam.fieldOfView = 54f;
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();

            string dirName = Path.GetDirectoryName(outPngPath);
            if (!string.IsNullOrEmpty(dirName)) Directory.CreateDirectory(dirName);
            File.WriteAllBytes(outPngPath, tex.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = prevActive;
            cam.targetTexture = prevTarget;
            cam.transform.position = prevPos;
            cam.transform.rotation = prevRot;
            cam.fieldOfView = prevFov;
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
            if (createdTempCam) UnityEngine.Object.DestroyImmediate(cam.gameObject);
        }
    }

    private static void SetActiveIfFound(string name, bool active)
    {
        var go = GameObject.Find(name);
        if (go != null) go.SetActive(active);
    }
}
