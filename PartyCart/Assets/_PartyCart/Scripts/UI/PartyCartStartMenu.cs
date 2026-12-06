using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

/// <summary>
/// Controls the Party Cart Title Screen, Main Menu Hub, Loading Screen, and transitions into Race Setup / Garage Shop.
/// </summary>
public sealed class PartyCartStartMenu : MonoBehaviour
{
    private const string CatalogResource = "PartyCart/RaceCatalog";
    private const string SelectionResource = "PartyCart/RaceSelection";

    private static readonly string[] LoadingTips =
    {
        "Hold SPACE while turning to drift and charge Turbo Boost! Press E to use items.",
        "Higher difficulty multiplies your coin rewards: ROOKIE 1.0x • PRO 1.35x • MASTER 1.75x!",
        "Visit Garage Shop to unlock Robber Car & Cardboard Mask and upgrade stats to 100%.",
        "Landing Rockets and blocking attacks with Shield earns extra coins at the finish line!"
    };

    /// <summary>Set by RaceFinishController when the user clicks GARAGE SHOP after a race.</summary>
    public static bool PendingOpenShop { get; set; }

    private UIDocument document;
    private VisualElement titleScreen;
    private Button titleBeginButton;
    private VisualElement mainMenu;
    private VisualElement menuRail;
    private VisualElement loadingScreen;
    private VisualElement loadingBackdrop;
    private VisualElement loadingBarFill;
    private Label loadingTrackName;
    private Label loadingRacerPill;
    private Label loadingDiffPill;
    private Label loadingTipText;
    private Label loadingBarText;

    private Button playButton;
    private Button quitButton;
    private Button shopButton;
    private Button optionButton;
    private Label menuStatus;
    private Label menuWalletAmount;

    private bool onTitleScreen = true;
    private bool loading;
    private float titleOpenedAt;
    private Coroutine loadRoutine;

    public PartyCartRaceSetupMenu SetupMenu { get; private set; }
    public bool IsInSetupMenu => SetupMenu != null && SetupMenu.IsVisible;
    public bool IsOnTitleScreen => onTitleScreen && !IsInSetupMenu && !loading;
    public bool IsLoading => loading;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        PendingOpenShop = false;
    }

    private void OnEnable()
    {
        PartyCartEconomy.Initialize();
        document = GetComponent<UIDocument>();
        var root = document.rootVisualElement;
        loading = false;

        titleScreen = root.Q("title-screen");
        titleBeginButton = root.Q<Button>("title-begin-button");
        mainMenu = root.Q("main-menu");
        menuRail = root.Q("menu-rail");
        loadingScreen = root.Q("loading-screen");
        loadingBackdrop = root.Q("loading-backdrop");
        loadingBarFill = root.Q("loading-bar-fill");
        loadingTrackName = root.Q<Label>("loading-track-name");
        loadingRacerPill = root.Q<Label>("loading-racer-pill");
        loadingDiffPill = root.Q<Label>("loading-diff-pill");
        loadingTipText = root.Q<Label>("loading-tip-text");
        loadingBarText = root.Q<Label>("loading-bar-text");

        menuStatus = root.Q<Label>("menu-status");
        menuWalletAmount = root.Q<Label>("menu-wallet-amount");

        var coinTex = Resources.Load<Texture2D>("PartyCart/CoinIcon");
        var menuCoinIcon = root.Q("menu-wallet-icon");
        if (menuCoinIcon != null && coinTex != null)
            menuCoinIcon.style.backgroundImage = new StyleBackground(coinTex);

        SetupArcadeVisuals(root);
        RefreshWalletLabel();
        PartyCartEconomy.EconomyChanged += RefreshWalletLabel;

        playButton = root.Q<Button>("play-button");
        if (playButton == null)
        {
            Debug.LogError("Party Cart main menu could not find the PLAY button.");
            return;
        }

        playButton.clicked += OpenRaceSelection;
        quitButton = root.Q<Button>("quit-button") ?? root.Query<Button>().ToList()
            .FirstOrDefault(button => string.Equals(button.text, "QUIT", StringComparison.OrdinalIgnoreCase));
        if (quitButton != null)
            quitButton.clicked += QuitGame;

        shopButton = root.Q<Button>("shop-button");
        optionButton = root.Q<Button>("option-button");
        if (shopButton != null) shopButton.clicked += OpenShop;
        if (optionButton != null) optionButton.clicked += ShowOptionStatus;
        if (titleBeginButton != null) titleBeginButton.clicked += EnterHubFromTitle;
        titleScreen?.RegisterCallback<PointerDownEvent>(OnTitlePointerDown);

        var catalog = Resources.Load<PartyCartRaceCatalog>(CatalogResource);
        var selection = Resources.Load<VisualTreeAsset>(SelectionResource);
        if (catalog != null && selection != null)
            SetupMenu = new PartyCartRaceSetupMenu(root, selection, catalog, ReturnToMainMenu, StartGame);

        if (PendingOpenShop && SetupMenu != null)
        {
            PendingOpenShop = false;
            OpenShop();
        }
        else
        {
            ShowTitleScreen(true);
        }
    }

    private void SetupArcadeVisuals(VisualElement root)
    {
        var titleBg = root.Q("title-backdrop");
        if (titleBg != null)
        {
            var redTex = PartyCartArcadeVisuals.GetOrCreateRadialCheckerTexture(
                "title_carnival_red_v2",
                new Color(1.00f, 0.56f, 0.14f, 1f),
                new Color(0.62f, 0.06f, 0.03f, 1f),
                0.055f);
            PartyCartArcadeVisuals.ApplyBackgroundTexture(titleBg, redTex);
        }

        PartyCartArcadeVisuals.AttachTitleEmblem(root.Q("title-emblem"));
        PartyCartArcadeVisuals.AttachConfettiLayer(root.Q("title-confetti"), 14);
        PartyCartArcadeVisuals.AttachDiagonalBluePanel(menuRail, 102f, true);
    }

    private void Update()
    {
        if (loading || !onTitleScreen || IsInSetupMenu) return;
        if (PartyCartGameOverlay.Instance != null && PartyCartGameOverlay.Instance.IsOpen) return;

        if (Time.unscaledTime - titleOpenedAt > 0.25f && Input.anyKeyDown && !Input.GetMouseButtonDown(1))
        {
            EnterHubFromTitle();
        }
    }

    private void LateUpdate()
    {
        if (loading || onTitleScreen || IsInSetupMenu) return;
        if (PartyCartGameOverlay.Instance != null && PartyCartGameOverlay.Instance.IsOpen) return;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            PartyCartUISfxManager.PlayBack();
            ShowTitleScreen(false);
        }
    }

    private void OnTitlePointerDown(PointerDownEvent evt)
    {
        if (evt.button == 0)
            EnterHubFromTitle();
    }

    private void ShowTitleScreen(bool immediate)
    {
        onTitleScreen = true;
        titleOpenedAt = Time.unscaledTime;
        if (titleScreen != null) titleScreen.style.display = DisplayStyle.Flex;
        if (mainMenu != null) mainMenu.style.display = DisplayStyle.None;
        if (loadingScreen != null) loadingScreen.style.display = DisplayStyle.None;

        if (!immediate && titleScreen != null)
            PartyCartUIiTweenAnimator.AnimateFadeIn(titleScreen, 0.28f);
        else if (titleBeginButton != null)
            PartyCartUIiTweenAnimator.AnimatePunchScale(titleBeginButton, 1.05f, 0.35f);

        titleBeginButton?.Focus();
    }

    private void EnterHubFromTitle()
    {
        if (loading || !onTitleScreen) return;
        PartyCartUISfxManager.PlayPrimary();
        onTitleScreen = false;
        if (titleScreen != null) titleScreen.style.display = DisplayStyle.None;
        if (mainMenu != null) mainMenu.style.display = DisplayStyle.Flex;
        RefreshWalletLabel();
        PartyCartUIiTweenAnimator.AnimateSlideFadeIn(mainMenu, 0.34f, 20f);
        playButton?.Focus();
    }

    private void OnDisable()
    {
        if (loadRoutine != null)
        {
            StopCoroutine(loadRoutine);
            loadRoutine = null;
        }
        PartyCartEconomy.EconomyChanged -= RefreshWalletLabel;
        if (playButton != null)
            playButton.clicked -= OpenRaceSelection;
        if (quitButton != null)
            quitButton.clicked -= QuitGame;
        if (shopButton != null) shopButton.clicked -= OpenShop;
        if (optionButton != null) optionButton.clicked -= ShowOptionStatus;
        if (titleBeginButton != null) titleBeginButton.clicked -= EnterHubFromTitle;
        titleScreen?.UnregisterCallback<PointerDownEvent>(OnTitlePointerDown);
        SetupMenu?.Dispose();
        SetupMenu = null;
    }

    private void RefreshWalletLabel()
    {
        if (menuWalletAmount != null)
            menuWalletAmount.text = PartyCartEconomy.Coins.ToString("N0");
    }

    private void OpenRaceSelection()
    {
        if (loading) return;
        if (SetupMenu == null)
        {
            if (menuStatus != null) menuStatus.text = "Race selection is not available.";
            Debug.LogError("MainMenu requires the RaceCatalog and RaceSelection Resources assets.", this);
            return;
        }
        PartyCartUISfxManager.PlayPrimary();
        onTitleScreen = false;
        if (titleScreen != null) titleScreen.style.display = DisplayStyle.None;
        if (mainMenu != null) mainMenu.style.display = DisplayStyle.None;
        SetupMenu.Show();
    }

    private void OpenShop()
    {
        if (loading) return;
        if (SetupMenu == null)
        {
            if (menuStatus != null) menuStatus.text = "Garage shop is not available.";
            return;
        }
        PartyCartUISfxManager.PlaySelect(1.04f);
        onTitleScreen = false;
        if (titleScreen != null) titleScreen.style.display = DisplayStyle.None;
        if (mainMenu != null) mainMenu.style.display = DisplayStyle.None;
        SetupMenu.ShowShop();
    }

    private void ReturnToMainMenu()
    {
        if (loading) return;
        onTitleScreen = false;
        SetupMenu?.Hide();
        if (titleScreen != null) titleScreen.style.display = DisplayStyle.None;
        RefreshWalletLabel();
        if (mainMenu != null) mainMenu.style.display = DisplayStyle.Flex;
        PartyCartUIiTweenAnimator.AnimateSlideFadeIn(mainMenu, 0.32f, 20f);
        playButton?.Focus();
    }

    private void StartGame(PartyCartMapOption map, PartyCartCharacterOption character)
    {
        if (loading || map == null || character == null) return;
        if (!Application.CanStreamedLevelBeLoaded(map.sceneName))
        {
            SetupMenu.SetStatus("This map scene is not added to Build Settings.");
            return;
        }
        PartyCartRaceChoice.Confirm(map, character);
        loading = true;
        SetupMenu.SetLoading(true);
        Time.timeScale = 1f;

        if (loadingScreen != null)
        {
            ShowLoadingOverlay(map, character);
            if (loadRoutine != null) StopCoroutine(loadRoutine);
            loadRoutine = StartCoroutine(LoadRaceRoutine(map.sceneName));
            return;
        }

        try
        {
            if (SceneManager.LoadSceneAsync(map.sceneName) == null)
                throw new InvalidOperationException("The selected race scene could not be loaded.");
        }
        catch (Exception error)
        {
            loading = false;
            SetupMenu.SetLoading(false);
            SetupMenu.SetStatus("Failed to load map. Please try again.");
            Debug.LogException(error, this);
        }
    }

    private void ShowLoadingOverlay(PartyCartMapOption map, PartyCartCharacterOption character)
    {
        SetupMenu?.Hide();
        if (titleScreen != null) titleScreen.style.display = DisplayStyle.None;
        if (mainMenu != null) mainMenu.style.display = DisplayStyle.None;

        if (loadingTrackName != null)
            loadingTrackName.text = (map.displayName ?? "RACE TRACK").ToUpperInvariant();
        if (loadingRacerPill != null)
            loadingRacerPill.text = (character.displayName ?? "POT HEAD").ToUpperInvariant();
        if (loadingDiffPill != null)
        {
            var diff = PartyCartEconomy.Difficulty;
            loadingDiffPill.text = $"{PartyCartEconomy.GetDifficultyName(diff)} • {PartyCartEconomy.GetDifficultyCoinMultiplier(diff):0.##}x COINS";
        }
        if (loadingTipText != null)
            loadingTipText.text = LoadingTips[UnityEngine.Random.Range(0, LoadingTips.Length)];
        if (loadingBackdrop != null && map.preview != null)
            loadingBackdrop.style.backgroundImage = new StyleBackground(map.preview);

        UpdateLoadingProgress(0.08f);
        loadingScreen.style.display = DisplayStyle.Flex;
        PartyCartUIiTweenAnimator.AnimateFadeIn(loadingScreen, 0.25f);
    }

    private IEnumerator LoadRaceRoutine(string sceneName)
    {
        AsyncOperation op = null;
        try
        {
            op = SceneManager.LoadSceneAsync(sceneName);
            if (op == null)
                throw new InvalidOperationException("The selected race scene could not be loaded.");
        }
        catch (Exception error)
        {
            loading = false;
            if (loadingScreen != null) loadingScreen.style.display = DisplayStyle.None;
            SetupMenu?.Show();
            SetupMenu?.SetLoading(false);
            SetupMenu?.SetStatus("Failed to load map. Please try again.");
            Debug.LogException(error, this);
            yield break;
        }

        op.allowSceneActivation = false;
        float elapsed = 0f;
        const float minDisplaySeconds = 0.65f;

        while (op.progress < 0.9f || elapsed < minDisplaySeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            float scenePct = Mathf.Clamp01(op.progress / 0.9f);
            float visualPct = Mathf.Min(scenePct, Mathf.Clamp01(elapsed / minDisplaySeconds));
            UpdateLoadingProgress(Mathf.Lerp(0.12f, 0.96f, visualPct));
            yield return null;
        }

        UpdateLoadingProgress(1f);
        yield return null;
        op.allowSceneActivation = true;
    }

    private void UpdateLoadingProgress(float ratio)
    {
        float clamped = Mathf.Clamp01(ratio);
        if (loadingBarFill != null)
            loadingBarFill.style.width = Length.Percent(clamped * 100f);
        if (loadingBarText != null)
        {
            int pct = Mathf.RoundToInt(clamped * 100f);
            loadingBarText.text = pct >= 100 ? "READY! 100%" : $"LOADING... {pct}%";
        }
    }

    private void ShowOptionStatus()
    {
        PartyCartUISfxManager.PlaySelect(1.04f);
        PartyCartGameOverlay.Instance?.OpenSettingsFromMenu();
    }

    private static void QuitGame()
    {
        PartyCartUISfxManager.PlayBack();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
