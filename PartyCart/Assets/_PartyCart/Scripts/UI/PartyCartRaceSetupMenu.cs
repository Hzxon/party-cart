using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public enum PartyCartSetupStage { Map, Character }
public enum PartyCartShopTab { Stats, Paint, Parts, Trail }

/// <summary>
/// Bright CTR Arcade UI Toolkit view for choosing maps, AI difficulty, characters, and Garage Shop upgrades.
/// </summary>
public sealed class PartyCartRaceSetupMenu : IDisposable
{
    private readonly VisualElement host;
    private readonly VisualElement screen;
    private readonly VisualElement backdrop;
    private readonly VisualElement setupRail;
    private readonly PartyCartMapOption[] maps;
    private readonly PartyCartCharacterOption[] characters;
    private readonly Action returnToMenu;
    private readonly Action<PartyCartMapOption, PartyCartCharacterOption> startRace;
    private readonly List<Button> visibleChoices = new List<Button>();
    private readonly Button continueButton;
    private readonly Button backButton;
    private readonly Button previousPage;
    private readonly Button nextPage;
    private readonly Button seeAll;
    private readonly Button closeOverlay;
    private readonly VisualElement choices;
    private readonly VisualElement allChoices;
    private readonly VisualElement overlay;
    private readonly ScrollView allScroll;
    private readonly Image preview;
    private readonly VisualElement heroLockOverlay;
    private readonly Label heroLockPrice;
    private readonly Label status;
    private readonly Label walletAmount;
    private readonly Label characterRoleLabel;
    private readonly VisualElement difficultyCard;
    private readonly Button diffRookieBtn;
    private readonly Button diffProBtn;
    private readonly Button diffMasterBtn;
    private readonly Label diffCaption;
    private readonly VisualElement controlsCard;
    private readonly VisualElement garageCard;
    private readonly Label garageProgressLabel;
    private readonly VisualElement shopTabsRow;
    private readonly Button tabStatsBtn;
    private readonly Button tabPaintBtn;
    private readonly Button tabPartsBtn;
    private readonly Button tabTrailBtn;
    private readonly VisualElement cosmeticsCard;
    private readonly Label cosmeticActiveNameLabel;
    private readonly Button cosmeticActionBtn;
    private readonly VisualElement cosmeticListHost;
    private readonly VisualElement partsCard;
    private readonly VisualElement topperListHost;
    private readonly VisualElement underglowListHost;
    private readonly Button partsActionBtn;
    private readonly VisualElement trailCard;
    private readonly VisualElement trailListHost;
    private readonly VisualElement heroStage;
    private readonly VisualElement heroSkinPill;
    private readonly VisualElement heroSkinSwatch;
    private readonly Label heroSkinLabel;
    private readonly VisualElement turntableLayer;
    private readonly PartyCartGarageShowcase3D showcase3D;
    private Color turntableRimColor = Color.white;
    private bool draggingHero;
    private float lastHeroPointerX;
    private PartyCartShopTab activeShopTab = PartyCartShopTab.Stats;
    private string previewedCosmeticId;
    private string previewedTopperId;
    private string previewedUnderglowId;
    private string previewedTrailId;
    private bool lastPartsPickWasUnderglow;
    private readonly VisualElement statsCard;
    private readonly VisualElement speedBoxesHost;
    private readonly VisualElement handlingBoxesHost;
    private readonly VisualElement accuracyBoxesHost;
    private readonly Label speedText;
    private readonly Label handlingText;
    private readonly Label accuracyText;
    private readonly Button upgradeSpeedBtn;
    private readonly Button upgradeHandlingBtn;
    private readonly Button upgradeAccuracyBtn;
    private readonly RoutePreview route;
    private int mapIndex;
    private int characterIndex;
    private int page;
    private bool loading;
    private bool disposed;

    public PartyCartSetupStage Stage { get; private set; }
    public bool IsShopMode { get; private set; }
    public bool IsVisible => host.style.display.value != DisplayStyle.None;
    public bool IsOverlayVisible => overlay.style.display.value != DisplayStyle.None;
    public int MapCount => maps.Length;
    public int CharacterCount => characters.Length;
    public PartyCartMapOption SelectedMap => maps.Length > 0 ? maps[mapIndex] : null;
    public PartyCartCharacterOption SelectedCharacter => characters.Length > 0 ? characters[characterIndex] : null;

    private int Count => Stage == PartyCartSetupStage.Map ? maps.Length : characters.Length;
    private int SelectedIndex => Stage == PartyCartSetupStage.Map ? mapIndex : characterIndex;
    private int PerPage => 3;
    private int PageCount => Mathf.Max(1, Mathf.CeilToInt(Count / (float)PerPage));

    public PartyCartRaceSetupMenu(VisualElement parent, VisualTreeAsset template, PartyCartRaceCatalog catalog,
        Action onReturnToMenu, Action<PartyCartMapOption, PartyCartCharacterOption> onStartRace)
    {
        if (parent == null || template == null || catalog == null) throw new ArgumentNullException("Race setup assets are missing.");
        PartyCartEconomy.Initialize();
        maps = Array.FindAll(catalog.maps ?? Array.Empty<PartyCartMapOption>(),
            item => item != null && !string.IsNullOrWhiteSpace(item.id) && !string.IsNullOrWhiteSpace(item.sceneName));
        characters = Array.FindAll(catalog.characters ?? Array.Empty<PartyCartCharacterOption>(),
            item => item != null && !string.IsNullOrWhiteSpace(item.id));
        returnToMenu = onReturnToMenu;
        startRace = onStartRace;
        mapIndex = Mathf.Max(0, Array.FindIndex(maps, item => item.id == PartyCartRaceChoice.MapId));
        characterIndex = Mathf.Max(0, Array.FindIndex(characters, item => item.id == PartyCartRaceChoice.CharacterId));

        host = new VisualElement { name = "race-setup-host", pickingMode = PickingMode.Ignore };
        host.style.position = Position.Absolute;
        host.style.left = host.style.right = host.style.top = host.style.bottom = 0;
        host.style.display = DisplayStyle.None;
        template.CloneTree(host);
        parent.Add(host);
        screen = Find<VisualElement>("race-selection");
        backdrop = host.Q<VisualElement>("setup-backdrop");
        setupRail = host.Q<VisualElement>("setup-rail");
        continueButton = Find<Button>("setup-continue");
        backButton = Find<Button>("setup-back");
        previousPage = Find<Button>("setup-previous-page");
        nextPage = Find<Button>("setup-next-page");
        seeAll = Find<Button>("setup-see-all");
        closeOverlay = Find<Button>("setup-close-overlay");
        choices = Find<VisualElement>("setup-choices");
        allChoices = Find<VisualElement>("setup-all-choices");
        overlay = Find<VisualElement>("setup-all-overlay");
        allScroll = Find<ScrollView>("setup-all-scroll");
        preview = Find<Image>("setup-preview");
        heroLockOverlay = host.Q<VisualElement>("setup-hero-lock");
        heroLockPrice = host.Q<Label>("setup-hero-lock-price");
        status = Find<Label>("setup-status");
        walletAmount = host.Q<Label>("setup-wallet-amount");
        characterRoleLabel = host.Q<Label>("setup-character-role");
        var coinTex = Resources.Load<Texture2D>("PartyCart/CoinIcon");
        var setupCoinIcon = host.Q("setup-wallet-icon");
        if (setupCoinIcon != null && coinTex != null)
            setupCoinIcon.style.backgroundImage = new StyleBackground(coinTex);
        host.Q("setup-wallet-badge")?.BringToFront();

        if (backdrop != null)
        {
            var bgTex = PartyCartArcadeVisuals.GetOrCreateRadialCheckerTexture(
                "setup_bright_ctr_blue",
                new Color(0.27f, 0.72f, 1.00f, 1f),
                new Color(0.04f, 0.30f, 0.72f, 1f),
                0.055f);
            PartyCartArcadeVisuals.ApplyBackgroundTexture(backdrop, bgTex);
        }

        PartyCartArcadeVisuals.AttachDiagonalBluePanel(setupRail, 100f, true);
        turntableLayer = PartyCartArcadeVisuals.AttachTurntableDisc(host.Q("setup-turntable-disc"), () => turntableRimColor);

        difficultyCard = host.Q<VisualElement>("setup-difficulty-card");
        diffRookieBtn = host.Q<Button>("setup-diff-rookie");
        diffProBtn = host.Q<Button>("setup-diff-pro");
        diffMasterBtn = host.Q<Button>("setup-diff-master");
        diffCaption = host.Q<Label>("setup-diff-caption");
        controlsCard = Find<VisualElement>("setup-controls-card");
        garageCard = host.Q<VisualElement>("setup-garage-card");
        garageProgressLabel = host.Q<Label>("setup-garage-tuning-progress");
        shopTabsRow = host.Q<VisualElement>("setup-shop-tabs");
        tabStatsBtn = host.Q<Button>("setup-tab-stats");
        tabPaintBtn = host.Q<Button>("setup-tab-paint");
        tabPartsBtn = host.Q<Button>("setup-tab-parts");
        tabTrailBtn = host.Q<Button>("setup-tab-trail");
        cosmeticsCard = host.Q<VisualElement>("setup-cosmetics-card");
        cosmeticActiveNameLabel = host.Q<Label>("setup-cosmetic-active-name");
        cosmeticActionBtn = host.Q<Button>("setup-cosmetic-action");
        cosmeticListHost = host.Q<VisualElement>("setup-cosmetic-list");
        partsCard = host.Q<VisualElement>("setup-parts-card");
        topperListHost = host.Q<VisualElement>("setup-topper-list");
        underglowListHost = host.Q<VisualElement>("setup-underglow-list");
        partsActionBtn = host.Q<Button>("setup-parts-action");
        trailCard = host.Q<VisualElement>("setup-trail-card");
        trailListHost = host.Q<VisualElement>("setup-trail-list");
        heroStage = host.Q<VisualElement>("setup-hero");
        heroSkinPill = host.Q<VisualElement>("setup-hero-skin-pill");
        heroSkinSwatch = host.Q<VisualElement>("setup-hero-skin-swatch");
        heroSkinLabel = host.Q<Label>("setup-hero-skin-label");
        showcase3D = new PartyCartGarageShowcase3D(catalog);
        if (heroStage != null)
        {
            heroStage.tooltip = "Drag to rotate 3D kart";
            heroStage.RegisterCallback<PointerDownEvent>(OnHeroPointerDown);
            heroStage.RegisterCallback<PointerMoveEvent>(OnHeroPointerMove);
            heroStage.RegisterCallback<PointerUpEvent>(OnHeroPointerUp);
            heroStage.RegisterCallback<PointerCancelEvent>(OnHeroPointerCancel);
            heroStage.RegisterCallback<PointerCaptureOutEvent>(OnHeroPointerCaptureOut);
        }
        statsCard = Find<VisualElement>("setup-stats-card");
        speedBoxesHost = Find<VisualElement>("setup-stat-speed-boxes");
        handlingBoxesHost = Find<VisualElement>("setup-stat-handling-boxes");
        accuracyBoxesHost = Find<VisualElement>("setup-stat-accuracy-boxes");
        speedText = Find<Label>("setup-stat-speed-text");
        handlingText = Find<Label>("setup-stat-handling-text");
        accuracyText = Find<Label>("setup-stat-accuracy-text");
        upgradeSpeedBtn = host.Q<Button>("setup-upgrade-speed");
        upgradeHandlingBtn = host.Q<Button>("setup-upgrade-handling");
        upgradeAccuracyBtn = host.Q<Button>("setup-upgrade-accuracy");
        route = new RoutePreview();
        Find<VisualElement>("setup-route-host").Add(route);

        continueButton.clicked += Continue;
        backButton.clicked += Back;
        previousPage.clicked += PreviousPage;
        nextPage.clicked += NextPage;
        seeAll.clicked += ShowAll;
        closeOverlay.clicked += CloseAll;

        if (diffRookieBtn != null) diffRookieBtn.clicked += SelectRookie;
        if (diffProBtn != null) diffProBtn.clicked += SelectPro;
        if (diffMasterBtn != null) diffMasterBtn.clicked += SelectMaster;
        if (upgradeSpeedBtn != null) upgradeSpeedBtn.clicked += UpgradeSpeed;
        if (upgradeHandlingBtn != null) upgradeHandlingBtn.clicked += UpgradeHandling;
        if (upgradeAccuracyBtn != null) upgradeAccuracyBtn.clicked += UpgradeAccuracy;
        if (cosmeticActionBtn != null) cosmeticActionBtn.clicked += HandleCosmeticAction;
        if (partsActionBtn != null) partsActionBtn.clicked += HandlePartsAction;
        if (tabStatsBtn != null) tabStatsBtn.clicked += SelectTabStats;
        if (tabPaintBtn != null) tabPaintBtn.clicked += SelectTabPaint;
        if (tabPartsBtn != null) tabPartsBtn.clicked += SelectTabParts;
        if (tabTrailBtn != null) tabTrailBtn.clicked += SelectTabTrail;

        screen.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
        screen.RegisterCallback<NavigationCancelEvent>(OnNavigationCancel);
        screen.RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);
        overlay.RegisterCallback<NavigationMoveEvent>(OnOverlayNavigation);
        HideElement(overlay);
    }

    public void Show()
    {
        if (disposed) return;
        loading = false;
        IsShopMode = false;
        screen.SetEnabled(true);
        host.style.display = DisplayStyle.Flex;
        screen.style.display = DisplayStyle.Flex;
        SetStage(PartyCartSetupStage.Map);
        PartyCartUIiTweenAnimator.AnimateSlideFadeIn(screen, 0.32f, 24f);
    }

    public void ShowShop()
    {
        if (disposed) return;
        loading = false;
        IsShopMode = true;
        screen.SetEnabled(true);
        host.style.display = DisplayStyle.Flex;
        screen.style.display = DisplayStyle.Flex;
        SetStage(PartyCartSetupStage.Character);
        PartyCartUIiTweenAnimator.AnimateSlideFadeIn(screen, 0.32f, 24f);
    }

    public void Hide()
    {
        draggingHero = false;
        showcase3D?.SetActive(false);
        CloseAll(false);
        host.style.display = DisplayStyle.None;
    }

    public void SetLoading(bool value)
    {
        loading = value;
        screen.SetEnabled(!value);
        SetStatus(value ? "LOADING RACE..." : string.Empty);
    }

    public void SetStatus(string message)
    {
        status.text = message;
        SetVisible(status, !string.IsNullOrEmpty(message));
    }

    private T Find<T>(string name) where T : VisualElement
    {
        return host.Q<T>(name) ?? throw new InvalidOperationException("RaceSelection UXML is missing " + name);
    }

    private void ResetCosmeticPreviewsToEquipped()
    {
        string charId = SelectedCharacter?.id;
        previewedCosmeticId = PartyCartEconomy.GetEquippedCosmeticId(charId);
        previewedTopperId = PartyCartEconomy.GetEquippedTopperId(charId);
        previewedUnderglowId = PartyCartEconomy.GetEquippedUnderglowId(charId);
        previewedTrailId = PartyCartEconomy.GetEquippedTrailId(charId);
        lastPartsPickWasUnderglow = false;
    }

    private void SetStage(PartyCartSetupStage value)
    {
        Stage = value;
        page = SelectedIndex / PerPage;
        ResetCosmeticPreviewsToEquipped();
        CloseAll(false);
        SetStatus(string.Empty);
        Render();
        continueButton.Focus();
        PartyCartUIiTweenAnimator.AnimatePunchScale(continueButton, 1.04f, 0.18f);
    }

    private void SelectRookie() => SelectDifficulty(PartyCartDifficulty.Rookie);
    private void SelectPro() => SelectDifficulty(PartyCartDifficulty.Pro);
    private void SelectMaster() => SelectDifficulty(PartyCartDifficulty.Master);

    private void SelectDifficulty(PartyCartDifficulty difficulty)
    {
        if (loading) return;
        float pitch = difficulty == PartyCartDifficulty.Rookie ? 0.95f
            : difficulty == PartyCartDifficulty.Pro ? 1.0f : 1.07f;
        PartyCartUISfxManager.PlaySelect(pitch);
        PartyCartEconomy.Difficulty = difficulty;
        RenderDifficulty();
    }

    private void UpgradeSpeed() => HandleStatUpgrade(PartyCartStatType.Speed);
    private void UpgradeHandling() => HandleStatUpgrade(PartyCartStatType.Handling);
    private void UpgradeAccuracy() => HandleStatUpgrade(PartyCartStatType.Accuracy);

    private void HandleStatUpgrade(PartyCartStatType stat)
    {
        if (loading || SelectedCharacter == null) return;
        if (PartyCartEconomy.TryUpgradeStat(SelectedCharacter, stat, out string message))
            PartyCartUISfxManager.PlayPurchaseSuccess();
        else
            PartyCartUISfxManager.PlayPurchaseDenied();
        Render();
        SetStatus(message);
    }

    private void RenderDifficulty()
    {
        PartyCartDifficulty diff = PartyCartEconomy.Difficulty;
        diffRookieBtn?.EnableInClassList("is-active", diff == PartyCartDifficulty.Rookie);
        diffProBtn?.EnableInClassList("is-active", diff == PartyCartDifficulty.Pro);
        diffMasterBtn?.EnableInClassList("is-active", diff == PartyCartDifficulty.Master);
        if (diffCaption != null)
            diffCaption.text = PartyCartEconomy.GetDifficultyDescription(diff);
    }

    private void Render()
    {
        bool characterStage = Stage == PartyCartSetupStage.Character;
        screen.EnableInClassList("is-character", characterStage);
        screen.EnableInClassList("single-page", Count <= PerPage);

        if (walletAmount != null)
            walletAmount.text = PartyCartEconomy.Coins.ToString("N0");

        Find<Label>("setup-title").text = !characterStage
            ? "SELECT TRACK"
            : (IsShopMode ? "GARAGE SHOP" : "SELECT RACER");

        if (difficultyCard != null) SetVisible(difficultyCard, !characterStage);
        RenderDifficulty();
        if (shopTabsRow != null) SetVisible(shopTabsRow, characterStage);
        tabStatsBtn?.EnableInClassList("is-active", activeShopTab == PartyCartShopTab.Stats);
        tabPaintBtn?.EnableInClassList("is-active", activeShopTab == PartyCartShopTab.Paint);
        tabPartsBtn?.EnableInClassList("is-active", activeShopTab == PartyCartShopTab.Parts);
        tabTrailBtn?.EnableInClassList("is-active", activeShopTab == PartyCartShopTab.Trail);

        bool showStatsTab = characterStage && activeShopTab == PartyCartShopTab.Stats;
        bool showPaintTab = characterStage && activeShopTab == PartyCartShopTab.Paint;
        bool showPartsTab = characterStage && activeShopTab == PartyCartShopTab.Parts;
        bool showTrailTab = characterStage && activeShopTab == PartyCartShopTab.Trail;

        if (controlsCard != null) SetVisible(controlsCard, showStatsTab && !IsShopMode);
        if (garageCard != null) SetVisible(garageCard, showStatsTab && IsShopMode);
        SetVisible(statsCard, showStatsTab);
        if (cosmeticsCard != null) SetVisible(cosmeticsCard, showPaintTab);
        if (partsCard != null) SetVisible(partsCard, showPartsTab);
        if (trailCard != null) SetVisible(trailCard, showTrailTab);
        if (heroSkinPill != null) SetVisible(heroSkinPill, characterStage);

        bool unlocked = !characterStage || PartyCartEconomy.IsUnlocked(SelectedCharacter);
        int unlockPrice = characterStage ? PartyCartEconomy.GetUnlockPrice(SelectedCharacter) : 0;

        PartyCartCosmeticOption activePreviewCosmetic = null;
        PartyCartTopperOption activePreviewTopper = null;
        PartyCartUnderglowOption activePreviewUnderglow = null;
        PartyCartTrailOption activePreviewTrail = null;
        bool isPreviewingLocked = false;
        if (characterStage && SelectedCharacter != null)
        {
            string equippedPaintId = PartyCartEconomy.GetEquippedCosmeticId(SelectedCharacter.id);
            if (string.IsNullOrWhiteSpace(previewedCosmeticId)) previewedCosmeticId = equippedPaintId;
            activePreviewCosmetic = PartyCartCosmetics.GetOption(SelectedCharacter.id, previewedCosmeticId);
            previewedCosmeticId = activePreviewCosmetic.Id;

            string equippedTopperId = PartyCartEconomy.GetEquippedTopperId(SelectedCharacter.id);
            if (string.IsNullOrWhiteSpace(previewedTopperId)) previewedTopperId = equippedTopperId;
            activePreviewTopper = PartyCartCosmetics.GetTopper(previewedTopperId);
            previewedTopperId = activePreviewTopper.Id;

            string equippedUnderglowId = PartyCartEconomy.GetEquippedUnderglowId(SelectedCharacter.id);
            if (string.IsNullOrWhiteSpace(previewedUnderglowId)) previewedUnderglowId = equippedUnderglowId;
            activePreviewUnderglow = PartyCartCosmetics.GetUnderglow(previewedUnderglowId);
            previewedUnderglowId = activePreviewUnderglow.Id;

            string equippedTrailId = PartyCartEconomy.GetEquippedTrailId(SelectedCharacter.id);
            if (string.IsNullOrWhiteSpace(previewedTrailId)) previewedTrailId = equippedTrailId;
            activePreviewTrail = PartyCartCosmetics.GetTrail(previewedTrailId);
            previewedTrailId = activePreviewTrail.Id;

            isPreviewingLocked =
                !PartyCartEconomy.IsCosmeticUnlocked(SelectedCharacter.id, activePreviewCosmetic)
                || !PartyCartEconomy.IsTopperUnlocked(activePreviewTopper)
                || !PartyCartEconomy.IsUnderglowUnlocked(activePreviewUnderglow)
                || !PartyCartEconomy.IsTrailUnlocked(activePreviewTrail);
        }

        bool use3DShowcase = showcase3D != null && showcase3D.HasStudioAssets && showcase3D.Texture != null;
        showcase3D?.SetActive(characterStage && use3DShowcase);
        if (characterStage && use3DShowcase)
        {
            bool inspectTrail = activeShopTab == PartyCartShopTab.Trail;
            showcase3D.SetShowcaseState(
                SelectedCharacter,
                activePreviewCosmetic?.Id,
                activePreviewTopper?.Id,
                activePreviewUnderglow?.Id,
                activePreviewTrail?.Id,
                inspectTrail,
                inspectTrail);
            preview.image = showcase3D.Texture;
        }
        else
        {
            preview.image = characterStage
                ? PartyCartCosmetics.ResolveCosmeticPreviewTexture(SelectedCharacter, activePreviewCosmetic)
                : SelectedMap?.preview;
        }

        preview.scaleMode = characterStage ? ScaleMode.ScaleToFit : ScaleMode.ScaleAndCrop;
        preview.tintColor = (!characterStage || unlocked) ? Color.white : new Color(0.28f, 0.34f, 0.46f, 1f);

        if (characterStage && activePreviewUnderglow != null && !activePreviewUnderglow.IsDefault)
            turntableRimColor = activePreviewUnderglow.EvaluateColor(Time.unscaledTime);
        else if (characterStage && activePreviewCosmetic != null && !activePreviewCosmetic.IsDefault)
            turntableRimColor = Color.Lerp(activePreviewCosmetic.BaseColor, Color.white, 0.18f);
        else
            turntableRimColor = Color.white;
        turntableLayer?.MarkDirtyRepaint();

        if (heroSkinPill != null && activePreviewCosmetic != null)
        {
            if (heroSkinSwatch != null) heroSkinSwatch.style.backgroundColor = activePreviewCosmetic.BaseColor;
            if (heroSkinLabel != null)
            {
                string label = activePreviewCosmetic.DisplayName;
                if (activePreviewTopper != null && !activePreviewTopper.IsDefault) label += " • " + activePreviewTopper.DisplayName;
                if (activePreviewUnderglow != null && !activePreviewUnderglow.IsDefault) label += " • " + activePreviewUnderglow.DisplayName;
                if (isPreviewingLocked) label += " (PREVIEW)";
                heroSkinLabel.text = label;
            }
        }

        if (heroLockOverlay != null) SetVisible(heroLockOverlay, characterStage && !unlocked);
        if (heroLockPrice != null) heroLockPrice.text = unlockPrice.ToString("N0");

        SetVisible(Find<VisualElement>("setup-character-heading"), characterStage);
        SetVisible(Find<VisualElement>("setup-map-nameplate"), !characterStage);
        Find<Label>("setup-character-name").text = DisplayName(SelectedCharacter?.displayName);
        Find<Label>("setup-map-name").text = DisplayName(SelectedMap?.displayName);
        route.SetRoute(SelectedMap?.route);
        SetVisible(Find<VisualElement>("setup-route-host"), SelectedMap?.route != null && SelectedMap.route.Length > 2);

        if (characterStage)
        {
            RenderGarageProfile(SelectedCharacter, unlocked);
            RenderStatRow(SelectedCharacter, PartyCartStatType.Speed, speedBoxesHost, speedText, upgradeSpeedBtn, "is-filled-speed", unlocked);
            RenderStatRow(SelectedCharacter, PartyCartStatType.Handling, handlingBoxesHost, handlingText, upgradeHandlingBtn, "is-filled-handling", unlocked);
            RenderStatRow(SelectedCharacter, PartyCartStatType.Accuracy, accuracyBoxesHost, accuracyText, upgradeAccuracyBtn, "is-filled-accuracy", unlocked);
            if (showPaintTab) RenderCosmetics(SelectedCharacter, activePreviewCosmetic, unlocked);
            if (showPartsTab) RenderPartsTab(SelectedCharacter, unlocked);
            if (showTrailTab) RenderTrailTab(SelectedCharacter, unlocked);
        }

        if (!characterStage)
        {
            continueButton.text = "CHOOSE RACER";
            continueButton.SetEnabled(Count > 0 && SelectedMap != null);
        }
        else if (!unlocked)
        {
            continueButton.text = "UNLOCK " + unlockPrice + " COINS";
            continueButton.SetEnabled(SelectedCharacter != null);
        }
        else if (IsShopMode)
        {
            continueButton.text = "RACE THIS";
            continueButton.SetEnabled(SelectedCharacter != null);
        }
        else
        {
            continueButton.text = "START RACE!";
            continueButton.SetEnabled(Count > 0 && SelectedMap != null && SelectedCharacter != null);
        }

        backButton.text = "← BACK";
        SetVisible(seeAll, Count > PerPage);
        SetVisible(previousPage, Count > PerPage);
        SetVisible(nextPage, Count > PerPage);
        BuildPage();
        if (Count == 0) SetStatus(characterStage ? "No characters available." : "No maps available.");
    }

    private void RenderGarageProfile(PartyCartCharacterOption character, bool unlocked)
    {
        if (character == null) return;
        string id = character.id ?? string.Empty;
        string racerClass = "Balanced Racer";
        string desc = "Steady cornering & balanced acceleration";
        if (string.Equals(id, PartyCartCharacterVehicleApplier.IdCardboardMask, StringComparison.OrdinalIgnoreCase))
        {
            racerClass = "High-Speed Specialist";
            desc = "Highest top speed on straights";
        }
        else if (string.Equals(id, PartyCartCharacterVehicleApplier.IdRobberCar, StringComparison.OrdinalIgnoreCase))
        {
            racerClass = "Agile Specialist";
            desc = "Razor-sharp cornering & grip";
        }

        if (characterRoleLabel != null)
        {
            characterRoleLabel.text = IsShopMode
                ? $"{racerClass} • {desc}"
                : $"{racerClass} • {(unlocked ? "Owned" : "Locked")}";
        }

        if (garageProgressLabel != null)
        {
            int baseSum = PartyCartEconomy.GetBaseBoxes(character, PartyCartStatType.Speed)
                        + PartyCartEconomy.GetBaseBoxes(character, PartyCartStatType.Handling)
                        + PartyCartEconomy.GetBaseBoxes(character, PartyCartStatType.Accuracy);
            int totalSum = PartyCartEconomy.GetTotalBoxes(character, PartyCartStatType.Speed)
                         + PartyCartEconomy.GetTotalBoxes(character, PartyCartStatType.Handling)
                         + PartyCartEconomy.GetTotalBoxes(character, PartyCartStatType.Accuracy);
            int maxPossible = Mathf.Max(1, 15 - baseSum);
            int bought = Mathf.Clamp(totalSum - baseSum, 0, maxPossible);
            int ownedSkins = PartyCartEconomy.CountOwnedPaidCosmetics(character.id);
            garageProgressLabel.text = (bought >= maxPossible ? "TUNED: MAX ★" : $"TUNED: {bought} / {maxPossible}")
                + $"  •  COSMETICS: {ownedSkins} / 3";
        }
    }

    private void RenderCosmetics(PartyCartCharacterOption character, PartyCartCosmeticOption previewSkin, bool vehicleUnlocked)
    {
        if (cosmeticsCard == null || cosmeticListHost == null || character == null) return;

        PartyCartCosmeticOption[] options = PartyCartCosmetics.GetOptions(character.id);
        string equippedId = PartyCartEconomy.GetEquippedCosmeticId(character.id);
        previewSkin ??= options[0];

        bool previewOwned = PartyCartEconomy.IsCosmeticUnlocked(character.id, previewSkin);
        bool previewEquipped = string.Equals(previewSkin.Id, equippedId, StringComparison.OrdinalIgnoreCase);

        if (cosmeticActiveNameLabel != null)
        {
            cosmeticActiveNameLabel.text = $"{previewSkin.DisplayName}";
        }

        if (cosmeticActionBtn != null)
        {
            cosmeticActionBtn.EnableInClassList("is-equipped-btn", previewEquipped);
            if (!vehicleUnlocked)
            {
                cosmeticActionBtn.text = previewSkin.IsDefault ? "LOCKED" : previewSkin.Price + " COINS";
                cosmeticActionBtn.SetEnabled(false);
            }
            else if (previewEquipped)
            {
                cosmeticActionBtn.text = "EQUIPPED ★";
                cosmeticActionBtn.SetEnabled(false);
            }
            else if (previewOwned)
            {
                cosmeticActionBtn.text = "EQUIP";
                cosmeticActionBtn.SetEnabled(true);
            }
            else
            {
                cosmeticActionBtn.text = "BUY " + previewSkin.Price;
                cosmeticActionBtn.SetEnabled(true);
            }
        }

        cosmeticListHost.Clear();
        for (int i = 0; i < options.Length; i++)
        {
            PartyCartCosmeticOption opt = options[i];
            bool owned = PartyCartEconomy.IsCosmeticUnlocked(character.id, opt);
            bool equipped = string.Equals(opt.Id, equippedId, StringComparison.OrdinalIgnoreCase);
            bool previewing = string.Equals(opt.Id, previewSkin.Id, StringComparison.OrdinalIgnoreCase);

            var btn = new Button(() => SelectOrBuyCosmetic(opt))
            {
                name = "setup-cosmetic-" + i,
                tooltip = $"{opt.DisplayName} — {opt.Tagline}"
            };
            btn.AddToClassList("setup-cosmetic-btn");
            btn.EnableInClassList("is-equipped", equipped);
            btn.EnableInClassList("is-previewing", previewing && !equipped);

            var swatch = new VisualElement { pickingMode = PickingMode.Ignore };
            swatch.AddToClassList("setup-cosmetic-swatch");
            var bodySeg = new VisualElement { pickingMode = PickingMode.Ignore };
            bodySeg.AddToClassList("setup-cosmetic-swatch-seg");
            bodySeg.style.backgroundColor = opt.BaseColor;
            var stripeSeg = new VisualElement { pickingMode = PickingMode.Ignore };
            stripeSeg.AddToClassList("setup-cosmetic-swatch-stripe");
            stripeSeg.style.backgroundColor = opt.StripeColor;
            var accSeg = new VisualElement { pickingMode = PickingMode.Ignore };
            accSeg.AddToClassList("setup-cosmetic-swatch-accent");
            accSeg.style.backgroundColor = opt.AccentColor;
            swatch.Add(bodySeg);
            swatch.Add(stripeSeg);
            swatch.Add(accSeg);
            btn.Add(swatch);

            string shortTitle = opt.DisplayName.Split(' ')[0];
            var nameLbl = new Label(shortTitle) { pickingMode = PickingMode.Ignore };
            nameLbl.AddToClassList("setup-cosmetic-name");
            nameLbl.AddToClassList("pit-title");
            btn.Add(nameLbl);

            string tagText = equipped ? "ON" : (owned ? "OWNED" : opt.Price.ToString());
            var tagLbl = new Label(tagText) { pickingMode = PickingMode.Ignore };
            tagLbl.AddToClassList("setup-cosmetic-tag");
            tagLbl.AddToClassList("arcade-sub");
            btn.Add(tagLbl);

            cosmeticListHost.Add(btn);
        }
    }

    private void SelectOrBuyCosmetic(PartyCartCosmeticOption opt)
    {
        if (loading || SelectedCharacter == null || opt == null) return;

        bool alreadyPreviewing = string.Equals(previewedCosmeticId, opt.Id, StringComparison.OrdinalIgnoreCase);
        bool owned = PartyCartEconomy.IsCosmeticUnlocked(SelectedCharacter.id, opt);
        previewedCosmeticId = opt.Id;

        if (owned)
        {
            if (PartyCartEconomy.IsUnlocked(SelectedCharacter))
            {
                PartyCartEconomy.TryPurchaseOrEquipCosmetic(SelectedCharacter, opt, out string msg, out _);
                PartyCartUISfxManager.PlaySelect(1.06f);
                SetStatus(msg);
            }
            else
            {
                PartyCartUISfxManager.PlaySelect(0.95f);
                SetStatus($"PREVIEWING {opt.DisplayName} — UNLOCK {SelectedCharacter.displayName.ToUpperInvariant()} FIRST");
            }
            Render();
            return;
        }

        if (!alreadyPreviewing)
        {
            PartyCartUISfxManager.PlaySelect(1.02f);
            SetStatus($"{opt.DisplayName}: {opt.Tagline} ({opt.Price} COINS) — CLICK AGAIN OR PRESS BUY!");
            Render();
            if (cosmeticActionBtn != null && cosmeticActionBtn.enabledSelf)
                PartyCartUIiTweenAnimator.AnimatePunchScale(cosmeticActionBtn, 1.06f, 0.16f);
            return;
        }

        HandleCosmeticAction();
    }

    private void HandleCosmeticAction()
    {
        if (loading || SelectedCharacter == null) return;
        var opt = PartyCartCosmetics.GetOption(SelectedCharacter.id, previewedCosmeticId);
        if (PartyCartEconomy.TryPurchaseOrEquipCosmetic(SelectedCharacter, opt, out string msg, out bool purchased))
        {
            if (purchased)
                PartyCartUISfxManager.PlayPurchaseSuccess();
            else
                PartyCartUISfxManager.PlaySelect(1.06f);
        }
        else
        {
            PartyCartUISfxManager.PlayPurchaseDenied();
        }
        Render();
        SetStatus(msg);
    }

    private void SelectTabStats() => SwitchShopTab(PartyCartShopTab.Stats);
    private void SelectTabPaint() => SwitchShopTab(PartyCartShopTab.Paint);
    private void SelectTabParts() => SwitchShopTab(PartyCartShopTab.Parts);
    private void SelectTabTrail() => SwitchShopTab(PartyCartShopTab.Trail);

    private void SwitchShopTab(PartyCartShopTab tab)
    {
        if (loading || activeShopTab == tab) return;
        PartyCartUISfxManager.PlaySelect(1.03f);
        activeShopTab = tab;
        SetStatus(string.Empty);
        Render();
    }

    private void RenderPartsTab(PartyCartCharacterOption character, bool vehicleUnlocked)
    {
        if (character == null) return;

        string eqTopper = PartyCartEconomy.GetEquippedTopperId(character.id);
        string eqUg = PartyCartEconomy.GetEquippedUnderglowId(character.id);
        var prevTopper = PartyCartCosmetics.GetTopper(previewedTopperId);
        var prevUg = PartyCartCosmetics.GetUnderglow(previewedUnderglowId);

        if (topperListHost != null)
        {
            topperListHost.Clear();
            for (int i = 0; i < PartyCartCosmetics.Toppers.Length; i++)
            {
                var opt = PartyCartCosmetics.Toppers[i];
                bool owned = PartyCartEconomy.IsTopperUnlocked(opt);
                bool equipped = string.Equals(opt.Id, eqTopper, StringComparison.OrdinalIgnoreCase);
                bool previewing = string.Equals(opt.Id, prevTopper.Id, StringComparison.OrdinalIgnoreCase);

                var btn = new Button(() => HandleTopperClick(opt)) { name = "setup-topper-" + i, tooltip = opt.Tagline };
                btn.AddToClassList("setup-part-btn");
                btn.EnableInClassList("is-equipped", equipped);
                btn.EnableInClassList("is-previewing", previewing && !equipped);

                var pill = new VisualElement { pickingMode = PickingMode.Ignore };
                pill.AddToClassList("setup-part-pill");

                var icon = new Image
                {
                    image = PartyCartCosmetics.GetTopperIcon(opt.Id),
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                icon.AddToClassList("setup-part-icon");
                pill.Add(icon);

                if (!owned && opt.Price > 0)
                {
                    pill.Add(BuildMiniPriceRow(opt.Price));
                }
                btn.Add(pill);

                var nameLbl = new Label(FormatPartCaption(opt.DisplayName, owned, equipped, vehicleUnlocked)) { pickingMode = PickingMode.Ignore };
                nameLbl.AddToClassList("setup-part-sub");
                nameLbl.AddToClassList("arcade-sub");
                btn.Add(nameLbl);

                topperListHost.Add(btn);
            }
        }

        if (underglowListHost != null)
        {
            underglowListHost.Clear();
            for (int i = 0; i < PartyCartCosmetics.Underglows.Length; i++)
            {
                var opt = PartyCartCosmetics.Underglows[i];
                bool owned = PartyCartEconomy.IsUnderglowUnlocked(opt);
                bool equipped = string.Equals(opt.Id, eqUg, StringComparison.OrdinalIgnoreCase);
                bool previewing = string.Equals(opt.Id, prevUg.Id, StringComparison.OrdinalIgnoreCase);

                var btn = new Button(() => HandleUnderglowClick(opt)) { name = "setup-underglow-" + i };
                btn.AddToClassList("setup-part-btn");
                btn.EnableInClassList("is-equipped", equipped);
                btn.EnableInClassList("is-previewing", previewing && !equipped);

                var pill = new VisualElement { pickingMode = PickingMode.Ignore };
                pill.AddToClassList("setup-part-pill");
                pill.AddToClassList("setup-part-pill--glow");

                var barIcon = new Image
                {
                    image = PartyCartCosmetics.GetUnderglowBarIcon(opt),
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                barIcon.AddToClassList("setup-part-bar-icon");
                pill.Add(barIcon);

                if (!owned && opt.Price > 0)
                {
                    pill.Add(BuildMiniPriceRow(opt.Price));
                }
                btn.Add(pill);

                var nameLbl = new Label(FormatPartCaption(opt.DisplayName, owned, equipped, vehicleUnlocked)) { pickingMode = PickingMode.Ignore };
                nameLbl.AddToClassList("setup-part-sub");
                nameLbl.AddToClassList("arcade-sub");
                btn.Add(nameLbl);

                underglowListHost.Add(btn);
            }
        }

        if (partsActionBtn != null)
        {
            bool topperLocked = !PartyCartEconomy.IsTopperUnlocked(prevTopper);
            bool ugLocked = !PartyCartEconomy.IsUnderglowUnlocked(prevUg);
            bool focusUg = lastPartsPickWasUnderglow ? (ugLocked || !topperLocked) : (!topperLocked && ugLocked);

            if (!vehicleUnlocked)
            {
                partsActionBtn.EnableInClassList("is-equipped-btn", false);
                partsActionBtn.text = "UNLOCK CAR FIRST";
                partsActionBtn.SetEnabled(false);
            }
            else if (focusUg && ugLocked)
            {
                partsActionBtn.EnableInClassList("is-equipped-btn", false);
                partsActionBtn.text = $"BUY {prevUg.DisplayName}  •  {prevUg.Price}";
                partsActionBtn.SetEnabled(true);
            }
            else if (topperLocked)
            {
                partsActionBtn.EnableInClassList("is-equipped-btn", false);
                partsActionBtn.text = $"BUY {prevTopper.DisplayName}  •  {prevTopper.Price}";
                partsActionBtn.SetEnabled(true);
            }
            else
            {
                partsActionBtn.EnableInClassList("is-equipped-btn", true);
                partsActionBtn.text = "EQUIPPED ★";
                partsActionBtn.SetEnabled(false);
            }
        }
    }

    private static VisualElement BuildMiniPriceRow(int price)
    {
        var row = new VisualElement { pickingMode = PickingMode.Ignore };
        row.AddToClassList("setup-part-price-row");
        var coin = new VisualElement { pickingMode = PickingMode.Ignore };
        coin.AddToClassList("setup-part-coin");
        var txt = new Label(price.ToString()) { pickingMode = PickingMode.Ignore };
        txt.AddToClassList("setup-part-price-text");
        txt.AddToClassList("pit-title");
        row.Add(coin);
        row.Add(txt);
        return row;
    }

    private static string FormatPartCaption(string displayName, bool owned, bool equipped, bool vehicleUnlocked)
    {
        if (!vehicleUnlocked) return displayName;
        return equipped ? displayName + " ★" : displayName;
    }

    private void OnHeroPointerDown(PointerDownEvent evt)
    {
        if (Stage != PartyCartSetupStage.Character || loading || IsOverlayVisible || evt.button != 0 || heroStage == null)
            return;
        draggingHero = true;
        lastHeroPointerX = evt.position.x;
        heroStage.CapturePointer(evt.pointerId);
        evt.StopPropagation();
    }

    private void OnHeroPointerMove(PointerMoveEvent evt)
    {
        if (!draggingHero || Stage != PartyCartSetupStage.Character) return;
        float dx = evt.position.x - lastHeroPointerX;
        lastHeroPointerX = evt.position.x;
        showcase3D?.AddDragDelta(dx);
        evt.StopPropagation();
    }

    private void OnHeroPointerUp(PointerUpEvent evt)
    {
        ReleaseHeroPointer(evt.pointerId);
    }

    private void OnHeroPointerCancel(PointerCancelEvent evt)
    {
        ReleaseHeroPointer(evt.pointerId);
    }

    private void OnHeroPointerCaptureOut(PointerCaptureOutEvent evt)
    {
        draggingHero = false;
    }

    private void ReleaseHeroPointer(int pointerId)
    {
        if (!draggingHero) return;
        draggingHero = false;
        if (heroStage != null && heroStage.HasPointerCapture(pointerId))
        {
            heroStage.ReleasePointer(pointerId);
        }
    }

    private void RenderTrailTab(PartyCartCharacterOption character, bool vehicleUnlocked)
    {
        if (trailListHost == null || character == null) return;
        trailListHost.Clear();
        string eqTrail = PartyCartEconomy.GetEquippedTrailId(character.id);
        string prevTrail = PartyCartCosmetics.GetTrail(previewedTrailId).Id;

        for (int i = 0; i < PartyCartCosmetics.Trails.Length; i++)
        {
            var opt = PartyCartCosmetics.Trails[i];
            bool owned = PartyCartEconomy.IsTrailUnlocked(opt);
            bool equipped = string.Equals(opt.Id, eqTrail, StringComparison.OrdinalIgnoreCase);
            bool previewing = string.Equals(opt.Id, prevTrail, StringComparison.OrdinalIgnoreCase);

            var row = new Button(() => HandleTrailClick(opt)) { name = "setup-trail-" + i };
            row.AddToClassList("setup-trail-row");
            row.EnableInClassList("is-equipped", equipped);
            row.EnableInClassList("is-owned", owned && !equipped);
            row.EnableInClassList("is-previewing", previewing && !owned);

            var bar = new VisualElement { pickingMode = PickingMode.Ignore };
            bar.AddToClassList("setup-trail-bar");
            var s1 = new VisualElement { pickingMode = PickingMode.Ignore };
            s1.AddToClassList("setup-trail-seg");
            s1.style.backgroundColor = opt.PrimaryColor;
            var s2 = new VisualElement { pickingMode = PickingMode.Ignore };
            s2.AddToClassList("setup-trail-seg");
            s2.style.backgroundColor = opt.SecondaryColor;
            bar.Add(s1);
            bar.Add(s2);
            if (opt.IsRgb)
            {
                var s3 = new VisualElement { pickingMode = PickingMode.Ignore };
                s3.AddToClassList("setup-trail-seg");
                s3.style.backgroundColor = new Color(0.66f, 0.33f, 0.97f, 1f);
                bar.Add(s3);
            }
            row.Add(bar);

            var info = new VisualElement { pickingMode = PickingMode.Ignore };
            info.AddToClassList("setup-trail-info");
            var nameLbl = new Label(opt.DisplayName) { pickingMode = PickingMode.Ignore };
            nameLbl.AddToClassList("setup-trail-name");
            nameLbl.AddToClassList("pit-title");
            var descLbl = new Label(opt.Tagline) { pickingMode = PickingMode.Ignore };
            descLbl.AddToClassList("setup-trail-desc");
            descLbl.AddToClassList("arcade-sub");
            info.Add(nameLbl);
            info.Add(descLbl);
            row.Add(info);

            string badgeText = !vehicleUnlocked ? (opt.IsDefault ? "LOCKED" : opt.Price.ToString())
                : (equipped ? "ON ★" : (owned ? "EQUIP" : (previewing ? "BUY " + opt.Price : "+ " + opt.Price)));
            var badge = new Label(badgeText) { pickingMode = PickingMode.Ignore };
            badge.AddToClassList("setup-trail-badge");
            badge.AddToClassList("pit-title");
            row.Add(badge);

            trailListHost.Add(row);
        }
    }

    private void HandleTopperClick(PartyCartTopperOption opt)
    {
        if (loading || SelectedCharacter == null || opt == null) return;
        bool alreadyPreviewing = string.Equals(previewedTopperId, opt.Id, StringComparison.OrdinalIgnoreCase);
        bool owned = PartyCartEconomy.IsTopperUnlocked(opt);
        previewedTopperId = opt.Id;
        lastPartsPickWasUnderglow = false;

        if (owned)
        {
            if (PartyCartEconomy.IsUnlocked(SelectedCharacter))
            {
                PartyCartEconomy.TryPurchaseOrEquipTopper(SelectedCharacter, opt, out string msg, out _);
                PartyCartUISfxManager.PlaySelect(1.06f);
                SetStatus(msg);
            }
            else
            {
                PartyCartUISfxManager.PlaySelect(0.95f);
                SetStatus($"PREVIEWING {opt.DisplayName} — UNLOCK {SelectedCharacter.displayName.ToUpperInvariant()} FIRST");
            }
            Render();
            return;
        }

        if (!alreadyPreviewing)
        {
            PartyCartUISfxManager.PlaySelect(1.02f);
            SetStatus($"PREVIEWING {opt.DisplayName} ({opt.Price} COINS) — DRAG KART TO INSPECT, CLICK AGAIN OR PRESS BUY!");
            Render();
            if (partsActionBtn != null && partsActionBtn.enabledSelf)
                PartyCartUIiTweenAnimator.AnimatePunchScale(partsActionBtn, 1.06f, 0.16f);
            return;
        }

        PurchasePreviewedTopper();
    }

    private void HandleUnderglowClick(PartyCartUnderglowOption opt)
    {
        if (loading || SelectedCharacter == null || opt == null) return;
        bool alreadyPreviewing = string.Equals(previewedUnderglowId, opt.Id, StringComparison.OrdinalIgnoreCase);
        bool owned = PartyCartEconomy.IsUnderglowUnlocked(opt);
        previewedUnderglowId = opt.Id;
        lastPartsPickWasUnderglow = true;

        if (owned)
        {
            if (PartyCartEconomy.IsUnlocked(SelectedCharacter))
            {
                PartyCartEconomy.TryPurchaseOrEquipUnderglow(SelectedCharacter, opt, out string msg, out _);
                PartyCartUISfxManager.PlaySelect(1.06f);
                SetStatus(msg);
            }
            else
            {
                PartyCartUISfxManager.PlaySelect(0.95f);
                SetStatus($"PREVIEWING {opt.DisplayName} UNDERGLOW — UNLOCK {SelectedCharacter.displayName.ToUpperInvariant()} FIRST");
            }
            Render();
            return;
        }

        if (!alreadyPreviewing)
        {
            PartyCartUISfxManager.PlaySelect(1.02f);
            SetStatus($"PREVIEWING {opt.DisplayName} UNDERGLOW ({opt.Price} COINS) — CLICK AGAIN OR PRESS BUY!");
            Render();
            if (partsActionBtn != null && partsActionBtn.enabledSelf)
                PartyCartUIiTweenAnimator.AnimatePunchScale(partsActionBtn, 1.06f, 0.16f);
            return;
        }

        PurchasePreviewedUnderglow();
    }

    private void HandlePartsAction()
    {
        if (loading || SelectedCharacter == null) return;
        var prevTopper = PartyCartCosmetics.GetTopper(previewedTopperId);
        var prevUg = PartyCartCosmetics.GetUnderglow(previewedUnderglowId);
        bool topperLocked = !PartyCartEconomy.IsTopperUnlocked(prevTopper);
        bool ugLocked = !PartyCartEconomy.IsUnderglowUnlocked(prevUg);

        if (lastPartsPickWasUnderglow && ugLocked)
            PurchasePreviewedUnderglow();
        else if (topperLocked)
            PurchasePreviewedTopper();
        else if (ugLocked)
            PurchasePreviewedUnderglow();
    }

    private void PurchasePreviewedTopper()
    {
        var opt = PartyCartCosmetics.GetTopper(previewedTopperId);
        if (PartyCartEconomy.TryPurchaseOrEquipTopper(SelectedCharacter, opt, out string msg, out bool bought))
        {
            if (bought) PartyCartUISfxManager.PlayPurchaseSuccess();
            else PartyCartUISfxManager.PlaySelect(1.06f);
        }
        else PartyCartUISfxManager.PlayPurchaseDenied();
        Render();
        SetStatus(msg);
    }

    private void PurchasePreviewedUnderglow()
    {
        var opt = PartyCartCosmetics.GetUnderglow(previewedUnderglowId);
        if (PartyCartEconomy.TryPurchaseOrEquipUnderglow(SelectedCharacter, opt, out string msg, out bool bought))
        {
            if (bought) PartyCartUISfxManager.PlayPurchaseSuccess();
            else PartyCartUISfxManager.PlaySelect(1.06f);
        }
        else PartyCartUISfxManager.PlayPurchaseDenied();
        Render();
        SetStatus(msg);
    }

    private void HandleTrailClick(PartyCartTrailOption opt)
    {
        if (loading || SelectedCharacter == null || opt == null) return;
        bool alreadyPreviewing = string.Equals(previewedTrailId, opt.Id, StringComparison.OrdinalIgnoreCase);
        bool owned = PartyCartEconomy.IsTrailUnlocked(opt);
        previewedTrailId = opt.Id;

        if (owned)
        {
            if (PartyCartEconomy.IsUnlocked(SelectedCharacter))
            {
                PartyCartEconomy.TryPurchaseOrEquipTrail(SelectedCharacter, opt, out string msg, out _);
                PartyCartUISfxManager.PlaySelect(1.06f);
                SetStatus(msg);
            }
            else
            {
                PartyCartUISfxManager.PlaySelect(0.95f);
                SetStatus($"PREVIEWING {opt.DisplayName} — UNLOCK {SelectedCharacter.displayName.ToUpperInvariant()} FIRST");
            }
            Render();
            return;
        }

        if (!alreadyPreviewing)
        {
            PartyCartUISfxManager.PlaySelect(1.02f);
            SetStatus($"PREVIEWING {opt.DisplayName} ({opt.Price} COINS) — CLICK AGAIN TO BUY & EQUIP!");
            Render();
            return;
        }

        if (PartyCartEconomy.TryPurchaseOrEquipTrail(SelectedCharacter, opt, out string buyMsg, out bool bought))
        {
            if (bought) PartyCartUISfxManager.PlayPurchaseSuccess();
            else PartyCartUISfxManager.PlaySelect(1.06f);
        }
        else PartyCartUISfxManager.PlayPurchaseDenied();
        Render();
        SetStatus(buyMsg);
    }

    private static string GetUpgradeVisualHint(PartyCartStatType stat, int currentBoxes)
    {
        if (currentBoxes >= 5) return "MAX ★";
        switch (stat)
        {
            case PartyCartStatType.Speed:
                return currentBoxes <= 3 ? "LV4 EXHAUST" : "LV5 NITRO";
            case PartyCartStatType.Handling:
                return currentBoxes <= 3 ? "LV4 SKIRTS" : "LV5 GT WING";
            default:
                return currentBoxes <= 3 ? "LV4 SPLITTER" : "LV5 AERO FIN";
        }
    }

    private static void RenderStatRow(PartyCartCharacterOption character, PartyCartStatType stat,
        VisualElement container, Label pctLabel, Button upgradeBtn, string fillClass, bool unlocked)
    {
        int baseBoxes = PartyCartEconomy.GetBaseBoxes(character, stat);
        int totalBoxes = PartyCartEconomy.GetTotalBoxes(character, stat);
        int clamped = Mathf.Clamp(totalBoxes, 1, 5);
        pctLabel.text = (clamped * 20) + "%  •  " + GetUpgradeVisualHint(stat, clamped);
        container.Clear();
        for (int i = 0; i < 5; i++)
        {
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            box.AddToClassList("setup-stat-box");
            if (i < clamped)
            {
                box.AddToClassList(fillClass);
                if (i >= baseBoxes) box.AddToClassList("is-upgraded");
            }
            container.Add(box);
        }

        if (upgradeBtn != null)
        {
            upgradeBtn.EnableInClassList("is-maxed", unlocked && clamped >= 5);
            if (!unlocked)
            {
                int cost = PartyCartEconomy.GetNextUpgradeCost(character, stat);
                upgradeBtn.text = cost > 0 ? "+ " + cost : "MAX";
                upgradeBtn.SetEnabled(false);
            }
            else if (clamped >= 5)
            {
                upgradeBtn.text = "MAX";
                upgradeBtn.SetEnabled(false);
            }
            else
            {
                int cost = PartyCartEconomy.GetNextUpgradeCost(character, stat);
                upgradeBtn.text = "+ " + cost;
                upgradeBtn.SetEnabled(true);
            }
        }
    }

    private void BuildPage()
    {
        page = Mathf.Clamp(page, 0, PageCount - 1);
        choices.Clear();
        visibleChoices.Clear();
        int first = page * PerPage;
        int end = Mathf.Min(Count, first + PerPage);
        for (int i = first; i < end; i++)
        {
            var button = CreateChoice(i, false);
            choices.Add(button);
            visibleChoices.Add(button);
        }
        previousPage.SetEnabled(page > 0);
        nextPage.SetEnabled(page < PageCount - 1);
    }

    private Button CreateChoice(int index, bool inOverlay)
    {
        bool characterStage = Stage == PartyCartSetupStage.Character;
        bool isLocked = characterStage && !PartyCartEconomy.IsUnlocked(characters[index]);

        var button = new Button(() => Select(index)) { name = "setup-choice-" + index };
        button.AddToClassList("setup-choice");
        button.style.width = Length.Percent(inOverlay ? (Stage == PartyCartSetupStage.Map ? 31f : 23f) : 100f / PerPage - 2f);
        button.EnableInClassList("is-selected", index == SelectedIndex);
        button.EnableInClassList("is-locked-card", isLocked);

        Texture2D cardTex;
        if (characterStage)
        {
            var cOpt = characters[index];
            var eqSkin = PartyCartCosmetics.GetOption(cOpt.id, PartyCartEconomy.GetEquippedCosmeticId(cOpt.id));
            cardTex = PartyCartCosmetics.ResolveCosmeticPreviewTexture(cOpt, eqSkin);
        }
        else
        {
            cardTex = maps[index].preview;
        }

        var image = new Image
        {
            image = cardTex,
            scaleMode = characterStage ? ScaleMode.ScaleToFit : ScaleMode.ScaleAndCrop,
            tintColor = isLocked ? new Color(0.28f, 0.34f, 0.46f, 1f) : Color.white,
            pickingMode = PickingMode.Ignore
        };
        image.AddToClassList("setup-choice-image");
        button.Add(image);

        if (isLocked)
        {
            int price = PartyCartEconomy.GetUnlockPrice(characters[index]);
            var lockWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            lockWrap.AddToClassList("setup-choice-lock-wrap");

            var lockIcon = new VisualElement { pickingMode = PickingMode.Ignore };
            lockIcon.AddToClassList("setup-lock-icon");
            lockWrap.Add(lockIcon);

            var pricePill = new VisualElement { pickingMode = PickingMode.Ignore };
            pricePill.AddToClassList("setup-lock-price-pill");
            var coin = new VisualElement { pickingMode = PickingMode.Ignore };
            coin.AddToClassList("setup-lock-coin");
            var priceLbl = new Label(price.ToString("N0")) { pickingMode = PickingMode.Ignore };
            priceLbl.AddToClassList("setup-lock-price-text");
            priceLbl.AddToClassList("pit-title");
            pricePill.Add(coin);
            pricePill.Add(priceLbl);
            lockWrap.Add(pricePill);
            button.Add(lockWrap);
        }

        var name = new Label(DisplayName(characterStage ? characters[index].displayName : maps[index].displayName))
        { pickingMode = PickingMode.Ignore };
        name.AddToClassList("setup-choice-label");
        name.AddToClassList("pit-title");
        button.Add(name);

        button.tooltip = name.text + (index == SelectedIndex ? " — Selected" : string.Empty);
        return button;
    }

    private void Select(int index)
    {
        if (loading || index < 0 || index >= Count) return;
        PartyCartUISfxManager.PlaySelect();
        if (Stage == PartyCartSetupStage.Map)
        {
            mapIndex = index;
        }
        else
        {
            characterIndex = index;
            ResetCosmeticPreviewsToEquipped();
        }
        page = index / PerPage;
        CloseAll(false);
        SetStatus(string.Empty);
        Render();
        if (visibleChoices.Count > index % PerPage) visibleChoices[index % PerPage].Focus();
    }

    private void Continue()
    {
        if (loading) return;
        if (Stage == PartyCartSetupStage.Map)
        {
            if (SelectedMap == null) return;
            PartyCartUISfxManager.PlayPrimary();
            SetStage(PartyCartSetupStage.Character);
            return;
        }

        if (SelectedCharacter == null) return;
        if (!PartyCartEconomy.IsUnlocked(SelectedCharacter))
        {
            if (PartyCartEconomy.TryUnlock(SelectedCharacter, out string unlockMessage))
                PartyCartUISfxManager.PlayPurchaseSuccess();
            else
                PartyCartUISfxManager.PlayPurchaseDenied();
            Render();
            SetStatus(unlockMessage);
            return;
        }

        if (IsShopMode)
        {
            PartyCartUISfxManager.PlayPrimary();
            IsShopMode = false;
            SetStage(PartyCartSetupStage.Map);
            return;
        }

        if (SelectedMap != null)
        {
            PartyCartUISfxManager.PlayStartRace();
            startRace?.Invoke(SelectedMap, SelectedCharacter);
        }
    }

    private void Back()
    {
        if (loading) return;
        PartyCartUISfxManager.PlayBack();
        if (IsOverlayVisible) CloseAll(true, false);
        else if (Stage == PartyCartSetupStage.Character && !IsShopMode) SetStage(PartyCartSetupStage.Map);
        else returnToMenu?.Invoke();
    }

    private void PreviousPage() { ChangePage(-1); }
    private void NextPage() { ChangePage(1); }
    private void ChangePage(int delta)
    {
        if (loading) return;
        int target = Mathf.Clamp(page + delta, 0, PageCount - 1);
        if (target != page) PartyCartUISfxManager.PlayToggle(delta > 0);
        page = target;
        BuildPage();
    }

    private void ShowAll()
    {
        if (loading || Count == 0) return;
        PartyCartUISfxManager.PlaySelect(1.03f);
        Find<Label>("setup-overlay-title").text = Stage == PartyCartSetupStage.Map ? "ALL MAPS" : "ALL CHARACTERS";
        allChoices.Clear();
        for (int i = 0; i < Count; i++) allChoices.Add(CreateChoice(i, true));
        allScroll.scrollOffset = Vector2.zero;
        overlay.style.display = DisplayStyle.Flex;
        PartyCartUIiTweenAnimator.AnimatePopupIn(overlay, 0.26f, 24f);
        closeOverlay.Focus();
    }

    private void CloseAll() { CloseAll(true, true); }
    private void CloseAll(bool restoreFocus, bool playSfx = false)
    {
        if (playSfx && IsOverlayVisible) PartyCartUISfxManager.PlayBack();
        HideElement(overlay);
        if (restoreFocus && IsVisible) seeAll.Focus();
    }

    private void OnKeyDown(KeyDownEvent evt)
    {
        if (!IsVisible || loading) return;
        if (evt.keyCode == KeyCode.Escape)
        {
            Back(); evt.StopPropagation();
        }
        else if (IsOverlayVisible && evt.keyCode == KeyCode.Tab)
        {
            var buttons = overlay.Query<Button>().ToList();
            int current = buttons.FindIndex(button => button == screen.focusController.focusedElement);
            if (buttons.Count > 0)
            {
                buttons[(current + (evt.shiftKey ? buttons.Count - 1 : 1) + buttons.Count) % buttons.Count].Focus();
                screen.focusController.IgnoreEvent(evt);
                evt.StopPropagation();
            }
        }
        else if (!IsOverlayVisible && (evt.keyCode == KeyCode.PageDown || evt.keyCode == KeyCode.PageUp))
        {
            ChangePage(evt.keyCode == KeyCode.PageDown ? 1 : -1); evt.StopPropagation();
        }
    }

    private void OnNavigationCancel(NavigationCancelEvent evt)
    {
        if (IsVisible && !loading) { Back(); evt.StopPropagation(); }
    }

    private void OnOverlayNavigation(NavigationMoveEvent evt)
    {
        if (!IsOverlayVisible) return;
        var focused = screen.focusController.focusedElement as VisualElement;
        if (focused != null && !overlay.Contains(focused)) closeOverlay.Focus();
    }

    private void OnGeometryChanged(GeometryChangedEvent evt)
    {
        screen.EnableInClassList("compact", evt.newRect.width < 1550f || evt.newRect.height < 900f);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        continueButton.clicked -= Continue;
        backButton.clicked -= Back;
        previousPage.clicked -= PreviousPage;
        nextPage.clicked -= NextPage;
        seeAll.clicked -= ShowAll;
        closeOverlay.clicked -= CloseAll;
        if (diffRookieBtn != null) diffRookieBtn.clicked -= SelectRookie;
        if (diffProBtn != null) diffProBtn.clicked -= SelectPro;
        if (diffMasterBtn != null) diffMasterBtn.clicked -= SelectMaster;
        if (upgradeSpeedBtn != null) upgradeSpeedBtn.clicked -= UpgradeSpeed;
        if (upgradeHandlingBtn != null) upgradeHandlingBtn.clicked -= UpgradeHandling;
        if (upgradeAccuracyBtn != null) upgradeAccuracyBtn.clicked -= UpgradeAccuracy;
        if (cosmeticActionBtn != null) cosmeticActionBtn.clicked -= HandleCosmeticAction;
        if (partsActionBtn != null) partsActionBtn.clicked -= HandlePartsAction;
        if (tabStatsBtn != null) tabStatsBtn.clicked -= SelectTabStats;
        if (tabPaintBtn != null) tabPaintBtn.clicked -= SelectTabPaint;
        if (tabPartsBtn != null) tabPartsBtn.clicked -= SelectTabParts;
        if (tabTrailBtn != null) tabTrailBtn.clicked -= SelectTabTrail;
        if (heroStage != null)
        {
            heroStage.UnregisterCallback<PointerDownEvent>(OnHeroPointerDown);
            heroStage.UnregisterCallback<PointerMoveEvent>(OnHeroPointerMove);
            heroStage.UnregisterCallback<PointerUpEvent>(OnHeroPointerUp);
            heroStage.UnregisterCallback<PointerCancelEvent>(OnHeroPointerCancel);
            heroStage.UnregisterCallback<PointerCaptureOutEvent>(OnHeroPointerCaptureOut);
        }
        showcase3D?.Dispose();
        screen.UnregisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
        screen.UnregisterCallback<NavigationCancelEvent>(OnNavigationCancel);
        screen.UnregisterCallback<GeometryChangedEvent>(OnGeometryChanged);
        overlay.UnregisterCallback<NavigationMoveEvent>(OnOverlayNavigation);
        host.RemoveFromHierarchy();
    }

    private static string DisplayName(string value) => string.IsNullOrWhiteSpace(value) ? "NOT AVAILABLE" : value.ToUpperInvariant();
    private static void SetVisible(VisualElement element, bool visible) => element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    private static void HideElement(VisualElement element) => SetVisible(element, false);

    private sealed class RoutePreview : VisualElement
    {
        private Vector2[] points;
        public RoutePreview()
        {
            AddToClassList("setup-route-drawing");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            RegisterCallback<GeometryChangedEvent>(_ => MarkDirtyRepaint());
        }

        public void SetRoute(Vector2[] value) { points = value; MarkDirtyRepaint(); }

        private void Draw(MeshGenerationContext context)
        {
            if (points == null || points.Length < 3 || contentRect.width < 5f || contentRect.height < 5f) return;
            Vector2 min = points[0], max = points[0];
            foreach (var point in points) { min = Vector2.Min(min, point); max = Vector2.Max(max, point); }
            Vector2 extent = max - min;
            float scale = Mathf.Min((contentRect.width - 14f) / Mathf.Max(1f, extent.x), (contentRect.height - 14f) / Mathf.Max(1f, extent.y));
            Vector2 offset = (contentRect.size - extent * scale) * 0.5f;
            var painter = context.painter2D;
            painter.lineWidth = 5f;
            painter.strokeColor = new Color32(16, 106, 224, 255);
            painter.BeginPath();
            for (int i = 0; i < points.Length; i++)
            {
                Vector2 point = offset + new Vector2(points[i].x - min.x, max.y - points[i].y) * scale;
                if (i == 0) painter.MoveTo(point); else painter.LineTo(point);
            }
            painter.ClosePath(); painter.Stroke();
            Vector2 start = offset + new Vector2(points[0].x - min.x, max.y - points[0].y) * scale;
            painter.fillColor = new Color32(239, 68, 68, 255);
            painter.BeginPath();
            painter.MoveTo(start + new Vector2(-5, -5)); painter.LineTo(start + new Vector2(5, -5));
            painter.LineTo(start + new Vector2(5, 5)); painter.LineTo(start + new Vector2(-5, 5));
            painter.ClosePath(); painter.Fill();
        }
    }
}
