using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Re-runnable EditMode + PlayMode automated verification for BGM playback and AudioListener integrity.
/// </summary>
public static class PartyCartMusicChecks
{
    private const string RequestPath = "Temp/PartyCartMusicChecks.request";
    private const string ResultPath = "Temp/PartyCartMusicChecks.result.json";
    private const string Armed = "PartyCart.MusicChecks.Armed";
    private const string EditReportKey = "PartyCart.MusicChecks.EditReport";
    private const string BatchExitKey = "PartyCart.MusicChecks.BatchExit";
    private const string PrefsKey = "PartyCart.Options.v1";

    private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string SampleScenePath = "Assets/Scenes/SampleScene.unity";

    [Serializable]
    private sealed class Report
    {
        public string error;
        public int passed;
        public List<string> checks = new List<string>();
    }

    private static Report report;
    private static double deadline;
    private static double next;
    private static int stage;
    private static bool previousBackground;
    private static PartyCartStartMenu startMenu;
    private static PartyCartMusicManager manager;
    private static AudioSource fadingLobbySource;

    [InitializeOnLoadMethod]
    private static void Initialize()
    {
        EditorApplication.playModeStateChanged -= PlayChanged;
        EditorApplication.playModeStateChanged += PlayChanged;
        if (File.Exists(RequestPath))
            EditorApplication.delayCall += StartRequested;
    }

    private static void StartRequested()
    {
        if (!File.Exists(RequestPath)) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += StartRequested;
            return;
        }
        File.Delete(RequestPath);
        Start();
    }

    [MenuItem("Party Cart/Diagnostics/Check Music and Audio Listeners")]
    public static void Start()
    {
        if (new DriveInfo(Path.GetPathRoot(Path.GetFullPath("."))).AvailableFreeSpace < 4L * 1024 * 1024 * 1024)
        {
            WriteFailure("Music check skipped: less than 4GB free disk space.");
            if (Application.isBatchMode) EditorApplication.Exit(1);
            return;
        }
        if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().isDirty)
        {
            WriteFailure("Open a saved scene outside Play Mode before running music checks.");
            if (Application.isBatchMode) EditorApplication.Exit(1);
            return;
        }

        var editReport = new Report();
        try
        {
            RunEditModeChecks(editReport);
        }
        catch (Exception ex)
        {
            editReport.error = ex.ToString();
            File.WriteAllText(ResultPath, JsonUtility.ToJson(editReport, true));
            Debug.LogError("MUSIC_CHECKS EditMode failed: " + ex);
            if (Application.isBatchMode) EditorApplication.Exit(1);
            return;
        }

        SessionState.SetString(EditReportKey, JsonUtility.ToJson(editReport));
        SessionState.SetBool(Armed, true);
        SessionState.SetBool(BatchExitKey, Application.isBatchMode);
        SessionState.SetBool(Armed + ".HadPrefs", PlayerPrefs.HasKey(PrefsKey));
        SessionState.SetString(Armed + ".Prefs", PlayerPrefs.GetString(PrefsKey, ""));
        if (string.IsNullOrEmpty(SceneManager.GetActiveScene().path))
            EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }

    private static void RunEditModeChecks(Report editReport)
    {
        int mainMenuListeners = CountSceneAudioListeners(MainMenuScenePath);
        Check(editReport, "MainMenu.unity has exactly 1 active enabled AudioListener", mainMenuListeners == 1);

        int sampleSceneListeners = CountSceneAudioListeners(SampleScenePath);
        Check(editReport, "SampleScene.unity has exactly 1 active enabled AudioListener", sampleSceneListeners == 1);

        var config = Resources.Load<PartyCartMusicConfig>(PartyCartMusicConfig.ResourcePath);
        Check(editReport, "MusicConfig.asset loads from Resources", config != null);
        var lobby = config.ResolveLobbyClip();
        var selection = config.ResolveSelectionClip();
        var race = config.ResolveRaceClip();
        var medievalRace = config.ResolveRaceClip("Map3");
        var results = config.ResolveResultsClip();
        Check(editReport, "MusicConfig resolves BGM_Lobby_Loading1, BGM_Selection_Loading2, BGM_Race_FestivalDay, BGM_Race_MedievalKeep, and BGM_Results_Standings",
            lobby != null && lobby.name == "BGM_Lobby_Loading1" &&
            selection != null && selection.name == "BGM_Selection_Loading2" &&
            race != null && race.name == "BGM_Race_FestivalDay" &&
            medievalRace != null && medievalRace.name == "BGM_Race_MedievalKeep" &&
            results != null && results.name == "BGM_Results_Standings");
    }

    private static int CountSceneAudioListeners(string scenePath)
    {
        Scene targetScene = SceneManager.GetSceneByPath(scenePath);
        bool openedAdditive = false;
        if (!targetScene.isLoaded)
        {
            targetScene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            openedAdditive = true;
        }

        try
        {
            int count = 0;
            foreach (var root in targetScene.GetRootGameObjects())
            {
                foreach (var listener in root.GetComponentsInChildren<AudioListener>(false))
                {
                    if (listener != null && listener.enabled && listener.gameObject.activeInHierarchy)
                        count++;
                }
            }
            return count;
        }
        finally
        {
            if (openedAdditive && targetScene.IsValid() && targetScene.isLoaded)
                EditorSceneManager.CloseScene(targetScene, true);
        }
    }

    private static void PlayChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode && Application.isBatchMode && SessionState.GetBool(BatchExitKey, false))
        {
            int exitCode = SessionState.GetInt(BatchExitKey + ".Code", 1);
            SessionState.EraseBool(BatchExitKey);
            SessionState.EraseInt(BatchExitKey + ".Code");
            EditorApplication.Exit(exitCode);
            return;
        }

        if (!SessionState.GetBool(Armed, false)) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            string editJson = SessionState.GetString(EditReportKey, "");
            report = !string.IsNullOrEmpty(editJson) ? JsonUtility.FromJson<Report>(editJson) : new Report();
            stage = 0;
            deadline = EditorApplication.timeSinceStartup + 75.0;
            next = 0.0;
            fadingLobbySource = null;
            previousBackground = Application.runInBackground;
            Application.runInBackground = true;
            EditorApplication.update += Tick;
        }
        else if (state == PlayModeStateChange.ExitingPlayMode)
        {
            if (report != null && stage != 99)
            {
                report.error = "Music check interrupted before completion.";
                WriteResult();
            }
            SessionState.SetInt(BatchExitKey + ".Code", string.IsNullOrEmpty(report?.error) ? 0 : 1);
            RestorePreferences();
            EditorApplication.update -= Tick;
            SessionState.SetBool(Armed, false);
            SessionState.EraseString(EditReportKey);
        }
    }

    private static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline)
                throw new TimeoutException("Music checks exceeded the 60 second limit at stage " + stage + ".");
            if (EditorApplication.timeSinceStartup < next) return;

            switch (stage)
            {
                case 0:
                    if (SceneManager.GetActiveScene().name != "MainMenu")
                    {
                        SceneManager.LoadScene("MainMenu");
                        Wait(0.4);
                        return;
                    }
                    manager = PartyCartMusicManager.Instance;
                    startMenu = UnityEngine.Object.FindAnyObjectByType<PartyCartStartMenu>();
                    if (manager == null || startMenu == null || startMenu.SetupMenu == null)
                    {
                        Wait(0.1);
                        return;
                    }
                    EnsureUnmutedTestAudioSettings();
                    stage = 1;
                    Wait(1.0);
                    break;

                case 1:
                    Check(report, "Lobby PlayMode has exactly 1 active enabled AudioListener and unmuted output",
                        CountActiveListeners() == 1 && AudioListener.volume > 0.1f && !AudioListener.pause);
                    Check(report, "Lobby plays BGM_Lobby_Loading1 on active unmuted Music AudioBus",
                        !startMenu.IsInSetupMenu &&
                        manager.GetComponent<PartyCartAudioBus>() != null &&
                        manager.ActiveClip != null && manager.ActiveClip.name == "BGM_Lobby_Loading1" &&
                        manager.ActiveSource != null && manager.ActiveSource.isPlaying && manager.ActiveSource.volume > 0.05f);
                    VerifyMusicBusIsolation(report);

                    InvokeMenu("OpenRaceSelection");
                    stage = 2;
                    Wait(1.0);
                    break;

                case 2:
                    Check(report, "Map Selection sets IsInSetupMenu and switches to BGM_Selection_Loading2",
                        startMenu.IsInSetupMenu &&
                        startMenu.SetupMenu.Stage == PartyCartSetupStage.Map &&
                        CountActiveListeners() == 1 &&
                        manager.ActiveClip != null && manager.ActiveClip.name == "BGM_Selection_Loading2" &&
                        manager.ActiveSource != null && manager.ActiveSource.isPlaying && manager.ActiveSource.volume > 0.05f);

                    InvokeSetup("Continue");
                    stage = 3;
                    Wait(0.4);
                    break;

                case 3:
                    Check(report, "Character Selection continues playing BGM_Selection_Loading2 with active volume",
                        startMenu.IsInSetupMenu &&
                        startMenu.SetupMenu.Stage == PartyCartSetupStage.Character &&
                        manager.ActiveClip != null && manager.ActiveClip.name == "BGM_Selection_Loading2" &&
                        manager.ActiveSource != null && manager.ActiveSource.isPlaying && manager.ActiveSource.volume > 0.05f);

                    // Exercise rapid Lobby <-> Shop toggle mid-crossfade.
                    InvokeMenu("ReturnToMainMenu");
                    stage = 4;
                    Wait(0.15);
                    break;

                case 4:
                    InvokeMenu("OpenShop");
                    stage = 5;
                    Wait(1.0);
                    break;

                case 5:
                    Check(report, "Garage Shop after rapid toggle plays BGM_Selection_Loading2 cleanly",
                        startMenu.IsInSetupMenu &&
                        startMenu.SetupMenu.IsShopMode &&
                        manager.ActiveClip != null && manager.ActiveClip.name == "BGM_Selection_Loading2" &&
                        manager.ActiveSource != null && manager.ActiveSource.isPlaying && manager.ActiveSource.volume > 0.05f);

                    InvokeMenu("ReturnToMainMenu");
                    stage = 6;
                    Wait(1.0);
                    break;

                case 6:
                    Check(report, "Returning to Lobby transitions back to BGM_Lobby_Loading1",
                        !startMenu.IsInSetupMenu &&
                        CountActiveListeners() == 1 &&
                        manager.ActiveClip != null && manager.ActiveClip.name == "BGM_Lobby_Loading1" &&
                        manager.ActiveSource != null && manager.ActiveSource.isPlaying && manager.ActiveSource.volume > 0.05f);

                    SetMenuLoading(true);
                    stage = 61;
                    Wait(0.12);
                    break;

                case 61:
                {
                    var sources = (AudioSource[])typeof(PartyCartMusicManager).GetField("sources", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(manager);
                    var weights = (float[])typeof(PartyCartMusicManager).GetField("weights", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(manager);
                    int lobbyIdx = -1;
                    for (int i = 0; i < sources.Length; i++)
                    {
                        if (sources[i] != null && sources[i].isPlaying && sources[i].clip != null && sources[i].clip.name == "BGM_Lobby_Loading1")
                        {
                            lobbyIdx = i;
                            break;
                        }
                    }
                    if (lobbyIdx < 0 || manager.ActiveClip != null || weights[lobbyIdx] <= 0.2f || weights[lobbyIdx] >= 0.99f)
                        throw new InvalidOperationException("Expected BGM_Lobby_Loading1 mid-fade-out before switching to selection clip.");

                    fadingLobbySource = sources[lobbyIdx];
                    SetMenuLoading(false);
                    InvokeMenu("OpenRaceSelection");
                    typeof(PartyCartMusicManager).GetMethod("EvaluateMusicState", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(manager, new object[] { false });
                    typeof(PartyCartMusicManager).GetMethod("StepCrossfade", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(manager, new object[] { 0.016f });

                    int activeIdx = (int)typeof(PartyCartMusicManager).GetField("activeIndex", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(manager);
                    float newWeight = weights[activeIdx];
                    Check(report, "Mid-fade-out switch from silence to different clip preserves fading-out clip and fades new clip in from ~0",
                        fadingLobbySource.clip != null && fadingLobbySource.clip.name == "BGM_Lobby_Loading1" && fadingLobbySource.isPlaying &&
                        manager.ActiveClip != null && manager.ActiveClip.name == "BGM_Selection_Loading2" &&
                        manager.ActiveSource != null && manager.ActiveSource != fadingLobbySource && manager.ActiveSource.isPlaying &&
                        newWeight > 0f && newWeight <= 0.1f);

                    stage = 62;
                    Wait(0.85);
                    break;
                }

                case 62:
                    if (manager.ActiveClip == null || manager.ActiveClip.name != "BGM_Selection_Loading2" ||
                        manager.ActiveSource == null || !manager.ActiveSource.isPlaying || manager.ActiveSource.volume <= 0.05f ||
                        (fadingLobbySource != null && fadingLobbySource.isPlaying))
                    {
                        throw new InvalidOperationException("Expected new selection clip to finish fading in while old lobby clip faded out cleanly.");
                    }
                    InvokeMenu("ReturnToMainMenu");
                    stage = 63;
                    Wait(0.85);
                    break;

                case 63:
                    SceneManager.LoadScene("SampleScene");
                    stage = 7;
                    Wait(0.2);
                    break;

                case 7:
                    if (UnityEngine.Object.FindAnyObjectByType<LapManager>() == null)
                    {
                        Wait(0.1);
                        return;
                    }
                    stage = 8;
                    Wait(0.65);
                    break;

                case 8:
                    Check(report, "SampleScene pre-race camera intro stays silent with exactly 1 AudioListener",
                        !RaceCountdownController.CountdownStarted &&
                        !RaceCountdownController.RaceStarted &&
                        CountActiveListeners() == 1 &&
                        manager.ActiveClip == null &&
                        manager.TargetMixVolume == 0f &&
                        manager.CurrentMixVolume <= 0.001f &&
                        !manager.IsAnySourcePlaying);

                    stage = 9;
                    Wait(0.1);
                    break;

                case 9:
                    if (!RaceCountdownController.CountdownStarted)
                    {
                        Wait(0.1);
                        return;
                    }
                    stage = 10;
                    Wait(0.45);
                    break;

                case 10:
                    Check(report, "3-2-1 GO! countdown starts BGM_Race_FestivalDay with unmuted AudioBus and 1 AudioListener",
                        CountActiveListeners() == 1 &&
                        AudioListener.volume > 0.1f && !AudioListener.pause &&
                        manager.ActiveClip != null && manager.ActiveClip.name == "BGM_Race_FestivalDay" &&
                        manager.ActiveSource != null && manager.ActiveSource.isPlaying && manager.ActiveSource.volume > 0.05f);

                    stage = 11;
                    Wait(0.1);
                    break;

                case 11:
                    if (!RaceCountdownController.RaceStarted)
                    {
                        Wait(0.1);
                        return;
                    }
                    stage = 12;
                    Wait(0.25);
                    break;

                case 12:
                    Check(report, "Race gameplay continues BGM_Race_FestivalDay with 1 AudioListener",
                        RaceCountdownController.RaceStarted &&
                        CountActiveListeners() == 1 &&
                        manager.ActiveClip != null && manager.ActiveClip.name == "BGM_Race_FestivalDay" &&
                        manager.ActiveSource != null && manager.ActiveSource.isPlaying && manager.ActiveSource.volume > 0.05f);

                    var overlay = PartyCartGameOverlay.Instance;
                    if (overlay == null || !overlay.isActiveAndEnabled)
                        throw new InvalidOperationException("PartyCartGameOverlay is required to verify Pause -> MainMenu BGM resume.");
                    overlay.OpenPause();
                    if (!PartyCartGameOverlay.IsGamePaused || !AudioListener.pause || Time.timeScale != 0f)
                        throw new InvalidOperationException("PartyCartGameOverlay.OpenPause did not pause AudioListener and simulation time.");
                    typeof(PartyCartGameOverlay).GetMethod("LoadScene", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(overlay, new object[] { "MainMenu" });
                    stage = 13;
                    Wait(0.4);
                    break;

                case 13:
                    if (SceneManager.GetActiveScene().name != "MainMenu")
                    {
                        Wait(0.1);
                        return;
                    }
                    stage = 14;
                    Wait(0.85);
                    break;

                case 14:
                    Check(report, "PartyCartGameOverlay Pause -> MainMenu clears AudioListener.pause and resumes Lobby BGM",
                        !PartyCartGameOverlay.IsGamePaused &&
                        !AudioListener.pause &&
                        Time.timeScale > 0.5f &&
                        CountActiveListeners() == 1 &&
                        manager.ActiveClip != null && manager.ActiveClip.name == "BGM_Lobby_Loading1" &&
                        manager.ActiveSource != null && manager.ActiveSource.isPlaying && manager.ActiveSource.volume > 0.05f);
                    manager.ReloadConfig();
                    Check(report, "Returning from race to MainMenu resumes BGM_Lobby_Loading1 with 1 AudioListener and immediate ReloadConfig sync",
                        CountActiveListeners() == 1 &&
                        !AudioListener.pause &&
                        manager.ActiveClip != null && manager.ActiveClip.name == "BGM_Lobby_Loading1" &&
                        Mathf.Abs(manager.CurrentMixVolume - manager.TargetMixVolume) < 0.001f &&
                        manager.ActiveSource != null && manager.ActiveSource.isPlaying && manager.ActiveSource.volume > 0.05f);

                    Finish();
                    break;
            }
        }
        catch (Exception ex)
        {
            report.error = ex.ToString();
            Finish();
        }
    }

    private static void EnsureUnmutedTestAudioSettings()
    {
        PartyCartGameSettings.Initialize();
        var current = PartyCartGameSettings.Current ?? new PartyCartGameSettings.Values();
        var testValues = current.Copy();
        testValues.master = 0.8f;
        testValues.music = 0.7f;
        testValues.effects = 0.9f;
        PartyCartGameSettings.Apply(testValues, false);
        AudioListener.pause = false;
    }

    private static int CountActiveListeners()
    {
        int count = 0;
        foreach (var listener in UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude))
        {
            if (listener != null && listener.enabled && listener.gameObject.activeInHierarchy)
                count++;
        }
        return count;
    }

    private static void InvokeMenu(string methodName)
    {
        var method = typeof(PartyCartStartMenu).GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
        if (method == null) throw new MissingMethodException(nameof(PartyCartStartMenu), methodName);
        method.Invoke(startMenu, null);
    }

    private static void InvokeSetup(string methodName)
    {
        var method = typeof(PartyCartRaceSetupMenu).GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
        if (method == null) throw new MissingMethodException(nameof(PartyCartRaceSetupMenu), methodName);
        method.Invoke(startMenu.SetupMenu, null);
    }

    private static void SetMenuLoading(bool value)
    {
        var field = typeof(PartyCartStartMenu).GetField("loading", BindingFlags.Instance | BindingFlags.NonPublic);
        if (field == null) throw new MissingFieldException(nameof(PartyCartStartMenu), "loading");
        field.SetValue(startMenu, value);
    }

    private static void VerifyMusicBusIsolation(Report targetReport)
    {
        var bus = manager.GetComponent<PartyCartAudioBus>();
        var channelField = typeof(PartyCartAudioBus).GetField("channel", BindingFlags.Instance | BindingFlags.NonPublic);
        var channel = channelField != null ? (PartyCartAudioBus.Channel)channelField.GetValue(bus) : PartyCartAudioBus.Channel.Effects;

        var original = PartyCartGameSettings.Current.Copy();
        var mutedMusic = original.Copy();
        mutedMusic.music = 0f;
        mutedMusic.effects = 1f;
        PartyCartGameSettings.Apply(mutedMusic, false);
        bool silenced = manager.ActiveSource != null && manager.ActiveSource.isPlaying && manager.ActiveSource.volume <= 0.0001f;

        var restoredMusic = original.Copy();
        restoredMusic.music = 0.7f;
        restoredMusic.effects = 0.9f;
        PartyCartGameSettings.Apply(restoredMusic, false);
        bool restored = manager.ActiveSource != null && manager.ActiveSource.isPlaying && manager.ActiveSource.volume > 0.05f;

        Check(targetReport, "PartyCartAudioBus Channel.Music scales independently from Effects (music=0, effects=1 silences BGM)",
            channel == PartyCartAudioBus.Channel.Music && silenced && restored);
    }

    private static void Wait(double seconds) => next = EditorApplication.timeSinceStartup + seconds;

    private static void Check(Report targetReport, string label, bool condition)
    {
        if (!condition) throw new InvalidOperationException(label);
        targetReport.checks.Add(label);
        targetReport.passed++;
    }

    private static void Finish()
    {
        stage = 99;
        Application.runInBackground = previousBackground;
        RestorePreferences();
        WriteResult();
        EditorApplication.update -= Tick;
        EditorApplication.ExitPlaymode();
    }

    private static void WriteFailure(string message)
    {
        File.WriteAllText(ResultPath, JsonUtility.ToJson(new Report { error = message }, true));
    }

    private static void WriteResult()
    {
        string json = JsonUtility.ToJson(report, true);
        File.WriteAllText(ResultPath, json);
        if (Application.isBatchMode)
            Debug.Log("MUSIC_CHECKS_JSON " + json);
        if (string.IsNullOrEmpty(report.error))
            Debug.Log("MUSIC_CHECKS Passed " + report.passed + " checks.");
        else
            Debug.LogError("MUSIC_CHECKS Failed after " + report.passed + " checks: " + report.error);
    }

    private static void RestorePreferences()
    {
        if (SessionState.GetBool(Armed + ".HadPrefs", false))
            PlayerPrefs.SetString(PrefsKey, SessionState.GetString(Armed + ".Prefs", ""));
        else
            PlayerPrefs.DeleteKey(PrefsKey);
        PlayerPrefs.Save();
    }
}
