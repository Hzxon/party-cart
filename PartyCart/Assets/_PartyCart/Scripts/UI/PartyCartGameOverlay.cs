using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

/// <summary>
/// Shared persistent Pause/Options UI (Attach 2 Diagonal CTR Settings layout),
/// preserving all scene-check and feature-check contracts.
/// </summary>
[DefaultExecutionOrder(150)]
public sealed class PartyCartGameOverlay : MonoBehaviour
{
    public static PartyCartGameOverlay Instance { get; private set; }
    public static bool IsGamePaused => Instance != null && Instance.paused;
    public bool IsOpen => page != Page.Closed;
    private enum Page { Closed, Pause, Settings, Confirm, DisplayConfirm }
    private Page page;
    private UIDocument document;
    private PanelSettings panel;
    private VisualElement modal, pausePage, settingsPage, confirmPage, warning, resetPrompt, resetFill;
    private VisualElement audioPage, displayPage, controlsPage, gameplayPage, extrasPage;
    private Label resetCaption, status, confirmTitle, confirmMessage, categoryHeading, settingsDiffDesc;
    private Button confirmYes, confirmNo, audioTab, displayTab, controlsTab, gameplayTab, extrasTab;
    private Button settingsDiffRookie, settingsDiffPro, settingsDiffMaster;
    private Slider master, music, effects;
    private DropdownField quality, resolution;
    private Toggle fullscreen;
    private readonly List<Vector2Int> resolutions = new List<Vector2Int>();
    private LapManager laps;
    private FungsiGerak driver;
    private PartyCartPlayerRecovery recovery;
    private PartyCartRacerInventory inventory;
    private VisualElement driftHud, driftFill;
    private Label driftTitle, driftHint;
    private VisualElement itemHud, itemBadge, itemIcon, itemTrack, itemFill;
    private Label itemCode, itemKeycap;
    private readonly Dictionary<PartyCartItemType, StyleBackground> cachedItemBackgrounds = new Dictionary<PartyCartItemType, StyleBackground>();
    private PartyCartItemType cachedDisplayedItem = (PartyCartItemType)(-1);
    private string lastResetCaption, lastDriftTitle, lastDriftHint, lastItemCodeText;
    private float lastResetPct = -1f, lastDriftPct = -1f, lastItemPct = -1f, lastItemOpacity = -1f;
    private Color lastItemFillColor, lastItemCodeColor;
    private bool lastItemFillColorSet, lastItemCodeColorSet;
    private int lastDisplaySeconds = -1;
    private PartyCartGameSettings.Values beforeSettings;
    private bool settingsFromPause, paused, loading, previousAudioPause, previousCursorVisible, suppressControlSfx;
    private float previousTimeScale, displayDeadline, originalMasterVolume;
    private CursorLockMode previousCursorLock;
    private Action confirmed;
    private Coroutine bindRoutine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; SceneManager.sceneLoaded -= SceneLoaded; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= SceneLoaded;
        SceneManager.sceneLoaded += SceneLoaded;
        if (Instance == null) new GameObject("Party Cart Pause and Options").AddComponent<PartyCartGameOverlay>();
    }

    private static void SceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Instance != null) Instance.QueueBind();
    }

    private void Awake()
    {
        if (Instance != null) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        originalMasterVolume = AudioListener.volume;
        PartyCartGameSettings.Initialize();
        var template = FindAnyObjectByType<UIDocument>();
        var tree = Resources.Load<VisualTreeAsset>("PartyCart/GameOverlay");
        if (template == null || template.panelSettings == null || tree == null)
        {
            Debug.LogError("Party Cart overlay needs GameOverlay UXML and the existing scene PanelSettings.");
            enabled = false;
            return;
        }
        panel = Instantiate(template.panelSettings);
        panel.name = "Party Cart Overlay (Runtime)";
        panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        panel.referenceResolution = new Vector2Int(1920, 1080);
        panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
        panel.match = .5f;
        panel.sortingOrder = 100;
        panel.clearColor = false;
        document = gameObject.AddComponent<UIDocument>();
        document.enabled = false;
        document.panelSettings = panel;
        document.sortingOrder = 100;
        document.visualTreeAsset = tree;
        document.enabled = true;
        BindView();
        QueueBind();
    }

    private void BindView()
    {
        var root = document.rootVisualElement;
        cachedDisplayedItem = (PartyCartItemType)(-1);
        lastResetCaption = lastDriftTitle = lastDriftHint = lastItemCodeText = null;
        lastResetPct = lastDriftPct = lastItemPct = lastItemOpacity = -1f;
        lastItemFillColorSet = lastItemCodeColorSet = false;
        lastDisplaySeconds = -1;
        root.pickingMode = PickingMode.Ignore;
        modal = root.Q("game-modal");
        pausePage = root.Q("pause-page");
        settingsPage = root.Q("settings-page");
        confirmPage = root.Q("confirm-page");
        warning = root.Q("wrong-way");
        resetPrompt = root.Q("reset-prompt");
        resetFill = root.Q("reset-fill");
        driftHud = root.Q("drift-hud");
        driftFill = root.Q("drift-fill");
        driftTitle = root.Q<Label>("drift-title");
        driftHint = root.Q<Label>("drift-hint");
        itemHud = root.Q("item-hud");
        itemBadge = root.Q("item-badge");
        itemIcon = root.Q("item-icon");
        itemTrack = root.Q("item-track");
        itemFill = root.Q("item-fill");
        itemCode = root.Q<Label>("item-code");
        itemKeycap = root.Q<Label>("item-keycap");
        resetCaption = root.Q<Label>("reset-caption");
        status = root.Q<Label>("options-status");
        categoryHeading = root.Q<Label>("settings-category-heading");
        settingsDiffDesc = root.Q<Label>("settings-diff-desc");

        audioPage = root.Q("audio-options");
        displayPage = root.Q("display-options");
        controlsPage = root.Q("controls-options");
        gameplayPage = root.Q("gameplay-options");
        extrasPage = root.Q("extras-options");

        audioTab = root.Q<Button>("audio-tab");
        displayTab = root.Q<Button>("display-tab");
        controlsTab = root.Q<Button>("controls-tab");
        gameplayTab = root.Q<Button>("gameplay-tab");
        extrasTab = root.Q<Button>("extras-tab");

        PartyCartArcadeVisuals.AttachDiagonalBluePanel(root.Q("settings-right-rail"), 96f, true);

        audioTab.clicked += () => { PartyCartUISfxManager.PlaySelect(1.04f); SelectCategory(0); };
        displayTab.clicked += () => { PartyCartUISfxManager.PlaySelect(1.04f); SelectCategory(1); };
        if (controlsTab != null) controlsTab.clicked += () => { PartyCartUISfxManager.PlaySelect(1.04f); SelectCategory(2); };
        if (gameplayTab != null) gameplayTab.clicked += () => { PartyCartUISfxManager.PlaySelect(1.04f); SelectCategory(3); };
        if (extrasTab != null) extrasTab.clicked += () => { PartyCartUISfxManager.PlaySelect(1.04f); SelectCategory(4); };

        settingsDiffRookie = root.Q<Button>("settings-diff-rookie");
        settingsDiffPro = root.Q<Button>("settings-diff-pro");
        settingsDiffMaster = root.Q<Button>("settings-diff-master");
        if (settingsDiffRookie != null) settingsDiffRookie.clicked += () => SetDifficulty(PartyCartDifficulty.Rookie);
        if (settingsDiffPro != null) settingsDiffPro.clicked += () => SetDifficulty(PartyCartDifficulty.Pro);
        if (settingsDiffMaster != null) settingsDiffMaster.clicked += () => SetDifficulty(PartyCartDifficulty.Master);

        root.Q<Button>("resume").clicked += () => { PartyCartUISfxManager.PlayPrimary(); Close(); };
        root.Q<Button>("pause-settings").clicked += () => { PartyCartUISfxManager.PlaySelect(1.04f); OpenSettings(true); };
        root.Q<Button>("restart").clicked += () => { PartyCartUISfxManager.PlaySelect(0.95f); Ask("RESTART RACE?", "Current race progress will restart from the beginning.", () => LoadScene(SceneManager.GetActiveScene().name)); };
        root.Q<Button>("main-menu").clicked += () => { PartyCartUISfxManager.PlayBack(); Ask("BACK TO MENU?", "Current race progress will not be saved.", () => LoadScene("MainMenu")); };
        root.Q<Button>("options-back").clicked += () => { PartyCartUISfxManager.PlayBack(); CancelSettings(); };
        root.Q<Button>("options-save").clicked += () => { PartyCartUISfxManager.PlayPrimary(); SaveSettings(); };

        confirmTitle = root.Q<Label>("confirm-title");
        confirmMessage = root.Q<Label>("confirm-message");
        confirmYes = root.Q<Button>("confirm-yes");
        confirmNo = root.Q<Button>("confirm-no");
        confirmYes.clicked += () => { PartyCartUISfxManager.PlayPrimary(); confirmed?.Invoke(); };
        confirmNo.clicked += () => { PartyCartUISfxManager.PlayBack(); CancelConfirm(); };

        master = root.Q<Slider>("master-volume");
        music = root.Q<Slider>("music-volume");
        effects = root.Q<Slider>("effects-volume");
        BindVolume(master, root.Q<Label>("master-value"));
        BindVolume(music, root.Q<Label>("music-value"));
        BindVolume(effects, root.Q<Label>("effects-value"));

        quality = root.Q<DropdownField>("graphics-quality");
        quality.choices = new List<string> { "Low", "Medium", "High" };
        quality.RegisterValueChangedCallback(_ => { if (!suppressControlSfx) PartyCartUISfxManager.PlaySelect(1.02f); });
        resolution = root.Q<DropdownField>("screen-resolution");
        fullscreen = root.Q<Toggle>("fullscreen");
        resolution.RegisterValueChangedCallback(_ => { if (!suppressControlSfx) PartyCartUISfxManager.PlaySelect(1.02f); });
        fullscreen.RegisterValueChangedCallback(evt => { if (!suppressControlSfx) PartyCartUISfxManager.PlayToggle(evt.newValue); });
        Show(Page.Closed);
    }

    private void SetDifficulty(PartyCartDifficulty difficulty)
    {
        PartyCartUISfxManager.PlaySelect();
        PartyCartEconomy.Difficulty = difficulty;
        RefreshGameplayDifficulty();
    }

    private void RefreshGameplayDifficulty()
    {
        var diff = PartyCartEconomy.Difficulty;
        settingsDiffRookie?.EnableInClassList("is-active", diff == PartyCartDifficulty.Rookie);
        settingsDiffPro?.EnableInClassList("is-active", diff == PartyCartDifficulty.Pro);
        settingsDiffMaster?.EnableInClassList("is-active", diff == PartyCartDifficulty.Master);
        if (settingsDiffDesc != null)
            settingsDiffDesc.text = PartyCartEconomy.GetDifficultyDescription(diff);
    }

    private static void BindVolume(Slider slider, Label value)
    {
        var track = slider.Q(className: "unity-base-slider__tracker");
        if (track != null)
        {
            var fill = new VisualElement { name = "volume-fill", pickingMode = PickingMode.Ignore };
            fill.AddToClassList("volume-fill");
            track.Add(fill);
        }
        slider.RegisterValueChangedCallback(evt => { value.text = Mathf.RoundToInt(evt.newValue) + "%"; UpdateVolumeFill(slider); });
    }

    private static void UpdateVolumeFill(Slider slider)
    {
        var fill = slider.Q("volume-fill");
        if (fill != null) fill.style.width = Length.Percent(slider.value);
    }

    private void QueueBind()
    {
        if (bindRoutine != null) StopCoroutine(bindRoutine);
        bindRoutine = StartCoroutine(BindScene());
    }

    private static void EnsureSplineColliders()
    {
        foreach (var extrude in FindObjectsByType<UnityEngine.Splines.SplineExtrude>(FindObjectsInactive.Exclude))
        {
            if (extrude == null) continue;
            var mc = extrude.GetComponent<MeshCollider>();
            var mf = extrude.GetComponent<MeshFilter>();
            if (mc != null && (mc.sharedMesh == null || (mf != null && mf.sharedMesh == null)))
            {
                extrude.Rebuild();
                if (mc.sharedMesh == null && mf != null && mf.sharedMesh != null)
                    mc.sharedMesh = mf.sharedMesh;
            }
        }

        // Anchor all road obstacles (crates, hay bales, barrels, cones) so karts cannot push/launch them,
        // and disable shadow casting on punctual lights to eliminate URP Shadow Atlas overflows.
        foreach (var rb in FindObjectsByType<Rigidbody>(FindObjectsInactive.Exclude))
        {
            if (rb == null || rb.GetComponentInParent<RaceProgressTracker>() != null) continue;
            if (rb.GetComponent<PartyCartBobOmbProjectile>() != null) continue;
            string n = rb.gameObject.name;
            if (rb.GetComponent<ConeSlow>() != null ||
                n.IndexOf("WoodenCrate", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("HayBale", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("WoodenBarrel", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Traffic_Cone", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                if (!rb.isKinematic)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
                rb.isKinematic = true;
                rb.useGravity = false;
                bool isCone = rb.GetComponent<ConeSlow>() != null;
                foreach (var col in rb.GetComponentsInChildren<Collider>(true))
                {
                    if (col != null)
                    {
                        if (isCone && col is BoxCollider && !col.enabled) continue;
                        col.enabled = true;
                        col.isTrigger = false;
                    }
                }
            }
        }

        foreach (var light in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
        {
            if (light != null && light.type != LightType.Directional && light.shadows != LightShadows.None)
                light.shadows = LightShadows.None;
        }
    }

    private IEnumerator BindScene()
    {
        Close();
        loading = false;
        EnsureSplineColliders();
        yield return null;
        laps = FindAnyObjectByType<LapManager>();
        driver = laps != null && laps.PlayerCar != null ? laps.PlayerCar.GetComponent<FungsiGerak>() : null;
        recovery = driver != null ? driver.GetComponent<PartyCartPlayerRecovery>() : null;
        if (driver != null && recovery == null) recovery = driver.gameObject.AddComponent<PartyCartPlayerRecovery>();
        if (driver != null && driver.GetComponent<PartyCartDriftEffects>() == null)
            driver.gameObject.AddComponent<PartyCartDriftEffects>();
        if (driver != null && driver.GetComponent<PartyCartKartVisualJuice>() == null)
            driver.gameObject.AddComponent<PartyCartKartVisualJuice>();
        // Keep plain CameraFollow POV without dynamic FOV/bank/pullback/distortion effects.
        var followCam = FindAnyObjectByType<CameraFollow>();
        if (followCam != null)
        {
            var existingCamFx = followCam.GetComponent<PartyCartRaceCameraEffects>();
            if (existingCamFx != null) existingCamFx.enabled = false;
        }
        if (WaypointManager.Instance != null && PartyCartItemTrackManager.Instance == null)
            new GameObject("Item Boxes").AddComponent<PartyCartItemTrackManager>();
        if (WaypointManager.Instance != null && PartyCartBoostPadManager.Instance == null)
            new GameObject("Boost Pads").AddComponent<PartyCartBoostPadManager>();
        if (PartyCartEnvironmentVfx.Instance == null)
            new GameObject("Environment VFX").AddComponent<PartyCartEnvironmentVfx>();
        PartyCartItemTrackManager.EnsureRacersHaveInventory();
        foreach (var aiCar in FindObjectsByType<CarController>(FindObjectsInactive.Exclude))
        {
            if (aiCar != null && aiCar.GetComponent<PartyCartAIKartVfx>() == null)
                aiCar.gameObject.AddComponent<PartyCartAIKartVfx>();
        }
        inventory = driver != null ? driver.GetComponent<PartyCartRacerInventory>() : null;
        PartyCartGameSettings.BindSceneAudio();
        bindRoutine = null;
    }

    private bool CanPause => !loading && laps != null && driver != null && RaceCountdownController.RaceStarted && !laps.RaceFinished;

    private void Update()
    {
        if (modal == null) return;
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            switch (page)
            {
                case Page.Pause: PartyCartUISfxManager.PlayBack(); Close(); break;
                case Page.Settings: PartyCartUISfxManager.PlayBack(); CancelSettings(); break;
                case Page.Confirm:
                case Page.DisplayConfirm: PartyCartUISfxManager.PlayBack(); CancelConfirm(); break;
                case Page.Closed: if (CanPause) OpenPause(); break;
            }
        }
        if (page == Page.DisplayConfirm)
        {
            int seconds = Mathf.Max(0, Mathf.CeilToInt(displayDeadline - Time.unscaledTime));
            if (seconds != lastDisplaySeconds)
            {
                lastDisplaySeconds = seconds;
                confirmMessage.text = "Keep these display settings? Reverting automatically in " + seconds + " seconds.";
            }
            if (Time.unscaledTime >= displayDeadline) CancelConfirm();
        }
        else lastDisplaySeconds = -1;
        bool racing = page == Page.Closed && CanPause;
        Visible(warning, racing && recovery != null && recovery.WrongWay);
        bool showReset = racing && recovery != null && (recovery.NeedsHelp || recovery.HoldProgress > 0 || !string.IsNullOrEmpty(recovery.Status));
        Visible(resetPrompt, showReset);
        if (showReset && recovery != null)
        {
            float resetPct = recovery.HoldProgress * 100f;
            if (Mathf.Abs(resetPct - lastResetPct) > 0.25f)
            {
                lastResetPct = resetPct;
                resetFill.style.width = Length.Percent(resetPct);
            }
            string caption = string.IsNullOrEmpty(recovery.Status) ? "Return to last safe point" : recovery.Status;
            if (caption != lastResetCaption)
            {
                lastResetCaption = caption;
                resetCaption.text = caption;
            }
        }
        var drift = driver != null ? driver.Drift : null;
        bool resetting = recovery != null && (recovery.NeedsHelp || recovery.HoldProgress > 0 || !string.IsNullOrEmpty(recovery.Status));
        bool showDrift = racing && driver.enabled && !resetting && drift != null && (drift.IsDrifting || drift.IsBoosting);
        Visible(driftHud, showDrift);
        if (showDrift)
        {
            driftHud.EnableInClassList("is-ready", drift.Ready || drift.IsBoosting);
            string title = drift.IsBoosting ? "MINI BOOST!" : drift.Ready ? "BOOST READY!" : "DRIFT";
            string hint = drift.IsBoosting ? "+22%" : drift.Ready ? "RELEASE SPACE" : "HOLD SPACE + STEER";
            if (title != lastDriftTitle) { lastDriftTitle = title; driftTitle.text = title; }
            if (hint != lastDriftHint) { lastDriftHint = hint; driftHint.text = hint; }
            float driftPct = (drift.IsBoosting ? drift.Boost01 : drift.Charge01) * 100f;
            if (Mathf.Abs(driftPct - lastDriftPct) > 0.25f)
            {
                lastDriftPct = driftPct;
                driftFill.style.width = Length.Percent(driftPct);
            }
        }
        UpdateItemHud(racing && driver != null && driver.enabled);
    }

    private void UpdateItemHud(bool show)
    {
        if (itemHud == null) return;
        if (inventory == null && driver != null) inventory = driver.GetComponent<PartyCartRacerInventory>();
        bool visible = show && inventory != null;
        Visible(itemHud, visible);
        if (!visible) return;

        Color cream = new Color(0.965f, 0.953f, 0.906f, 1f);
        Color coral = new Color(0.91f, 0.424f, 0.29f, 1f);
        Color teal = new Color(0.38f, 0.776f, 0.776f, 1f);

        bool ready = inventory.HasItemReady;
        bool activePower = inventory.IsTurboBoosting || inventory.HasActiveShield;
        bool stunned = inventory.IsStunned;

        itemHud.EnableInClassList("is-ready", ready);
        itemHud.EnableInClassList("is-active", !ready && (activePower || inventory.IsRolling) && !stunned);
        itemHud.EnableInClassList("is-stunned", stunned);
        float targetOpacity = ready ? 1f : 0.8f;
        if (itemKeycap != null && !Mathf.Approximately(lastItemOpacity, targetOpacity))
        {
            lastItemOpacity = targetOpacity;
            itemKeycap.style.opacity = targetOpacity;
        }

        if (stunned)
        {
            SetItemIcon(PartyCartItemType.None);
            SetItemCode("!", coral);
            Visible(itemTrack, true);
            SetItemFill(inventory.Stun01 * 100f, coral);
        }
        else if (inventory.IsRolling)
        {
            var preview = inventory.DisplayedRouletteItem;
            Color accent = PartyCartItemDatabase.GetThemeColor(preview);
            SetItemIcon(preview);
            Visible(itemTrack, true);
            SetItemFill(inventory.RollProgress01 * 100f, accent);
        }
        else if (ready)
        {
            SetItemIcon(inventory.HeldItem);
            Visible(itemTrack, false);
        }
        else if (inventory.IsTurboBoosting)
        {
            Color accent = PartyCartItemDatabase.GetThemeColor(PartyCartItemType.TurboBoost);
            SetItemIcon(PartyCartItemType.TurboBoost);
            Visible(itemTrack, true);
            SetItemFill(inventory.Turbo01 * 100f, accent);
        }
        else if (inventory.HasActiveShield)
        {
            SetItemIcon(PartyCartItemType.Shield);
            Visible(itemTrack, true);
            SetItemFill(inventory.Shield01 * 100f, teal);
        }
        else
        {
            SetItemIcon(PartyCartItemType.None);
            SetItemCode("?", cream);
            Visible(itemTrack, false);
        }
    }

    private void SetItemCode(string symbol, Color color)
    {
        if (lastItemCodeText != symbol)
        {
            lastItemCodeText = symbol;
            itemCode.text = symbol;
        }
        if (!lastItemCodeColorSet || lastItemCodeColor != color)
        {
            lastItemCodeColorSet = true;
            lastItemCodeColor = color;
            itemCode.style.color = color;
        }
    }

    private void SetItemFill(float percent, Color color)
    {
        if (Mathf.Abs(percent - lastItemPct) > 0.25f)
        {
            lastItemPct = percent;
            itemFill.style.width = Length.Percent(percent);
        }
        if (!lastItemFillColorSet || lastItemFillColor != color)
        {
            lastItemFillColorSet = true;
            lastItemFillColor = color;
            itemFill.style.backgroundColor = color;
        }
    }

    private void SetItemIcon(PartyCartItemType item)
    {
        if (cachedDisplayedItem == item) return;
        cachedDisplayedItem = item;
        if (!cachedItemBackgrounds.TryGetValue(item, out var bg))
        {
            var tex = PartyCartItemDatabase.GetIconTexture(item);
            bg = tex != null ? new StyleBackground(tex) : default;
            cachedItemBackgrounds[item] = bg;
        }
        bool hasIcon = bg.value.texture != null && itemIcon != null;
        Visible(itemIcon, hasIcon);
        Visible(itemCode, !hasIcon);
        if (hasIcon) itemIcon.style.backgroundImage = bg;
    }

    public void OpenPause()
    {
        if (!CanPause || page != Page.Closed) return;
        SuspendRace();
        Show(Page.Pause);
        document.rootVisualElement.Q<Button>("resume").Focus();
    }

    private void SuspendRace()
    {
        if (paused) return;
        previousTimeScale = Time.timeScale;
        previousAudioPause = AudioListener.pause;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        paused = true;
        recovery?.CancelHold();
        driver?.ClearInput();
        Time.timeScale = 0;
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void Close()
    {
        if (page == Page.DisplayConfirm && beforeSettings != null) PartyCartGameSettings.Apply(beforeSettings, true);
        if (paused)
        {
            Time.timeScale = previousTimeScale;
            AudioListener.pause = previousAudioPause;
            Cursor.lockState = previousCursorLock;
            Cursor.visible = previousCursorVisible;
            paused = false;
            driver?.ClearInput();
            recovery?.CancelHold();
        }
        beforeSettings = null;
        confirmed = null;
        Show(Page.Closed);
    }

    public void OpenSettingsFromMenu()
    {
        if (page != Page.Closed || loading) return;
        OpenSettings(false);
    }

    private void OpenSettings(bool fromPause)
    {
        settingsFromPause = fromPause;
        beforeSettings = PartyCartGameSettings.Current.Copy();
        var value = beforeSettings;
        master.SetValueWithoutNotify(value.master * 100);
        music.SetValueWithoutNotify(value.music * 100);
        effects.SetValueWithoutNotify(value.effects * 100);
        var root = document.rootVisualElement;
        root.Q<Label>("master-value").text = Mathf.RoundToInt(master.value) + "%";
        root.Q<Label>("music-value").text = Mathf.RoundToInt(music.value) + "%";
        root.Q<Label>("effects-value").text = Mathf.RoundToInt(effects.value) + "%";
        UpdateVolumeFill(master);
        UpdateVolumeFill(music);
        UpdateVolumeFill(effects);
        suppressControlSfx = true;
        try
        {
            quality.index = value.quality;
            resolutions.Clear();
            foreach (var entry in Screen.resolutions) AddResolution(entry.width, entry.height);
            AddResolution(value.width, value.height);
            AddResolution(Screen.width, Screen.height);
            int maxWidth = Mathf.Max(Screen.width, Display.main.systemWidth), maxHeight = Mathf.Max(Screen.height, Display.main.systemHeight);
            foreach (var candidate in new[] { new Vector2Int(1280, 720), new Vector2Int(1600, 900), new Vector2Int(1920, 1080) })
                if (candidate.x <= maxWidth && candidate.y <= maxHeight) AddResolution(candidate.x, candidate.y);
            resolutions.Sort((a, b) => (a.x * a.y).CompareTo(b.x * b.y));
            resolution.choices = resolutions.Select(size => size.x + " × " + size.y).ToList();
            resolution.index = Mathf.Max(0, resolutions.IndexOf(new Vector2Int(value.width, value.height)));
            fullscreen.SetValueWithoutNotify(value.fullscreen);
        }
        finally
        {
            suppressControlSfx = false;
        }
        RefreshGameplayDifficulty();
        status.text = "";
        SelectTab(true);
        Show(Page.Settings);
        audioTab.Focus();
    }

    private void AddResolution(int width, int height)
    {
        var size = new Vector2Int(width, height);
        if (width >= 640 && height >= 360 && !resolutions.Contains(size)) resolutions.Add(size);
    }

    // Preserved signature for PartyCartGameFeatureChecks reflection!
    private void SelectTab(bool audio) => SelectCategory(audio ? 0 : 1);

    private void SelectCategory(int index)
    {
        Visible(audioPage, index == 0);
        Visible(displayPage, index == 1);
        Visible(controlsPage, index == 2);
        Visible(gameplayPage, index == 3);
        Visible(extrasPage, index == 4);

        audioTab.EnableInClassList("is-selected", index == 0);
        displayTab.EnableInClassList("is-selected", index == 1);
        controlsTab?.EnableInClassList("is-selected", index == 2);
        gameplayTab?.EnableInClassList("is-selected", index == 3);
        extrasTab?.EnableInClassList("is-selected", index == 4);

        if (categoryHeading != null)
        {
            string[] names = { "AUDIO", "DISPLAY", "CONTROLS", "GAMEPLAY", "EXTRAS" };
            categoryHeading.text = names[Mathf.Clamp(index, 0, names.Length - 1)];
        }

        VisualElement[] pages = { audioPage, displayPage, controlsPage, gameplayPage, extrasPage };
        var active = pages[Mathf.Clamp(index, 0, pages.Length - 1)];
        if (active != null) PartyCartUIiTweenAnimator.AnimateSlideFadeIn(active, 0.22f, 16f);
    }

    private void SaveSettings()
    {
        var size = resolutions[Mathf.Clamp(resolution.index, 0, resolutions.Count - 1)];
        var value = new PartyCartGameSettings.Values
        {
            master = master.value / 100,
            music = music.value / 100,
            effects = effects.value / 100,
            quality = quality.index,
            width = size.x,
            height = size.y,
            fullscreen = fullscreen.value
        };
        bool screenChanged = !Application.isEditor && (value.width != beforeSettings.width || value.height != beforeSettings.height || value.fullscreen != beforeSettings.fullscreen);
        PartyCartGameSettings.Apply(value, true);
        if (screenChanged)
        {
            displayDeadline = Time.unscaledTime + 15;
            confirmTitle.text = "KEEP DISPLAY SETTINGS?";
            confirmYes.text = "KEEP";
            confirmNo.text = "REVERT";
            confirmed = CommitSettings;
            Show(Page.DisplayConfirm);
        }
        else CommitSettings();
    }

    private void CommitSettings()
    {
        PartyCartGameSettings.Save();
        beforeSettings = null;
        confirmed = null;
        if (settingsFromPause) Show(Page.Pause);
        else Close();
    }

    private void CancelSettings()
    {
        beforeSettings = null;
        if (settingsFromPause) Show(Page.Pause);
        else Close();
    }

    private void Ask(string title, string message, Action action)
    {
        confirmTitle.text = title;
        confirmMessage.text = message;
        confirmYes.text = "YES, CONTINUE";
        confirmNo.text = "CANCEL";
        confirmed = action;
        Show(Page.Confirm);
        confirmNo.Focus();
    }

    private void CancelConfirm()
    {
        if (page == Page.DisplayConfirm)
        {
            PartyCartGameSettings.Apply(beforeSettings, true);
            Show(Page.Settings);
            status.text = "Display settings reverted. Not saved.";
        }
        else Show(Page.Pause);
        confirmed = null;
    }

    private void Show(Page value)
    {
        page = value;
        if (modal == null) return;
        Visible(modal, value != Page.Closed);
        Visible(pausePage, value == Page.Pause);
        Visible(settingsPage, value == Page.Settings);
        Visible(confirmPage, value == Page.Confirm || value == Page.DisplayConfirm);

        if (value == Page.Pause) PartyCartUIiTweenAnimator.AnimatePopupIn(pausePage, 0.26f, 26f);
        else if (value == Page.Settings) PartyCartUIiTweenAnimator.AnimateFadeIn(settingsPage, 0.24f);
        else if (value == Page.Confirm || value == Page.DisplayConfirm) PartyCartUIiTweenAnimator.AnimatePopupIn(confirmPage, 0.22f, 20f);
    }

    private static void Visible(VisualElement element, bool visible)
    {
        if (element == null) return;
        DisplayStyle target = visible ? DisplayStyle.Flex : DisplayStyle.None;
        if (element.style.display.value != target) element.style.display = target;
    }

    private void LoadScene(string name)
    {
        if (loading || !Application.CanStreamedLevelBeLoaded(name))
        {
            confirmMessage.text = "Scene belum tersedia.";
            return;
        }
        Close();
        loading = true;
        Time.timeScale = 1;
        SceneManager.LoadSceneAsync(name);
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused && page == Page.Closed && CanPause) OpenPause();
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        Close();
        SceneManager.sceneLoaded -= SceneLoaded;
        PartyCartGameSettings.ReleaseRuntimeGraphics();
        AudioListener.volume = originalMasterVolume;
        if (panel != null) Destroy(panel);
        Instance = null;
    }
}
