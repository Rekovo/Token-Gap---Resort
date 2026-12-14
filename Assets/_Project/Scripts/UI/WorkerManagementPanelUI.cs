using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Building detail and source selection for moving a Worker to a service need.</summary>
public sealed class WorkerManagementPanelUI : MonoBehaviour
{
    private const float PanelWidth = 640f;
    private static readonly Color WarmWhite = new Color32(255, 252, 241, 255);
    private static readonly Color Warning = new Color32(147, 63, 32, 255);

    private sealed class SourceCard
    {
        public Image Background;
        public Button Button;
        public SegmentedCapacityRingGraphic Ring;
        public TMP_Text Name;
        public TMP_Text Detail;
        public Image ActionBackground;
    }

    private readonly List<BuildingSlot> available = new List<BuildingSlot>(5);
    private readonly List<WaveNeedSnapshot> snapshots = new List<WaveNeedSnapshot>(5);
    private readonly List<float> servicePlaceProgress = new List<float>(7);
    private readonly Dictionary<ResortNeed, SourceCard> sourceCards = new Dictionary<ResortNeed, SourceCard>(5);
    private GuestWaveController controller;
    private WaveNeedsPanelUI guestNeeds;
    private TMP_Text buildingTitle;
    private TMP_Text workforceTotal;
    private TMP_Text buildingDetails;
    private TMP_Text workerState;
    private TMP_Text serviceCondition;
    private TMP_Text sectionTitle;
    private TMP_Text messageText;
    private Image upgradeBackground;
    private LayoutElement upgradeLayout;
    private TMP_Text upgradeCapacity;
    private TMP_Text upgradeAction;
    private TMP_Text upgradeHint;
    private TMP_Text upgradeMissing;
    private Button upgradeButton;
    private TMP_Text upgradeButtonText;
    private Image boostBackground;
    private TMP_Text boostDescription;
    private TMP_Text boostTimer;
    private Button boostButton;
    private TMP_Text boostButtonText;
    private ResortNeed? focusedBoostNeed;
    private ResortNeed? destinationNeed;
    private ResortNeed? selectedSourceNeed;
    private string requestedBuildingKey;
    private string resultMessage;
    private SavedWaveResult lastSavedWave;
    private bool duplicateBuilding;
    private bool upgradePurchaseInProgress;
    private float nextUpgradePressTime;
    private bool boostPressInProgress;
    private float nextBoostPressTime;
    private float nextBoostDisplayTime;
    private float boostFeedbackUntil;
    private string boostFeedbackMessage;

    public void Initialize(GuestWaveController waveController, WaveNeedsPanelUI needPanel)
    {
        controller = waveController;
        guestNeeds = needPanel;
    }

    public void FocusNeed(ResortNeed? need)
    {
        destinationNeed = need;
        requestedBuildingKey = null;
        selectedSourceNeed = null;
        resultMessage = null;
        if (isActiveAndEnabled) Refresh();
    }

    public void FocusBuilding(string buildingKey)
    {
        requestedBuildingKey = buildingKey;
        destinationNeed = TryNeedForKey(buildingKey, out ResortNeed need) ? need : (ResortNeed?)null;
        selectedSourceNeed = null;
        resultMessage = null;
        if (isActiveAndEnabled) Refresh();
    }

    private void OnEnable()
    {
        if (controller == null) controller = FindAnyObjectByType<GuestWaveController>();
        if (sourceCards.Count == 0) BuildUI();
        if (controller != null)
        {
            controller.OnWaveStateChanged += HandleStateChanged;
            controller.OnServicePerformanceChanged += HandlePerformanceChanged;
            controller.OnNeedStateChanged += HandleNeedStateChanged;
            controller.OnBuildingUpgraded += HandleBuildingUpgraded;
        }
        Refresh();
    }

    private void OnDisable()
    {
        if (controller == null) return;
        controller.OnWaveStateChanged -= HandleStateChanged;
        controller.OnServicePerformanceChanged -= HandlePerformanceChanged;
        controller.OnNeedStateChanged -= HandleNeedStateChanged;
        controller.OnBuildingUpgraded -= HandleBuildingUpgraded;
    }

    private void Update()
    {
        if (Time.unscaledTime >= nextBoostDisplayTime)
        {
            nextBoostDisplayTime = Time.unscaledTime + 0.1f;
            UpdateBoostSection();
        }
        if (boostFeedbackUntil > 0f && Time.unscaledTime >= boostFeedbackUntil)
        {
            boostFeedbackUntil = 0f;
            if (resultMessage == boostFeedbackMessage)
            {
                resultMessage = null;
                Refresh(false);
            }
        }
    }

    private void BuildUI()
    {
        RectTransform panel = (RectTransform)transform;
        panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, PanelWidth);
        if (TryGetComponent(out Image background)) background.color = WaveNeedRowUI.CardCream;
        Shadow shadow = gameObject.AddComponent<Shadow>();
        shadow.effectColor = WaveNeedRowUI.CardShadow;
        shadow.effectDistance = new Vector2(0f, -4f);

        VerticalLayoutGroup stack = gameObject.AddComponent<VerticalLayoutGroup>();
        stack.padding = new RectOffset(12, 12, 12, 12);
        stack.spacing = 8f;
        stack.childControlWidth = stack.childControlHeight = true;
        stack.childForceExpandWidth = true;
        stack.childForceExpandHeight = false;
        gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        Transform close = panel.Find("PrimaryButton");
        TMP_Text title = panel.Find("MenuTitle")?.GetComponent<TMP_Text>();
        RectTransform header = AddCard("Header", panel, WaveNeedRowUI.HeaderTeal, 66f).rectTransform;
        if (title != null)
        {
            title.transform.SetParent(header, false);
            StyleText(title, 28f, WarmWhite, 16f, -112f, 4f, 34f);
            title.fontStyle = FontStyles.Bold;
        }
        if (close != null)
        {
            close.SetParent(header, false);
            WaveNeedRowUI.PlaceTop((RectTransform)close, 0f, -12f, 12f, 42f);
            ((RectTransform)close).anchorMin = Vector2.one;
            ((RectTransform)close).offsetMin = new Vector2(-104f, -54f);
            Button button = close.GetComponent<Button>();
            if (button != null && button.targetGraphic != null)
            {
                if (button.targetGraphic is Image image) image.sprite = null;
                button.targetGraphic.color = WaveNeedRowUI.ButtonGold;
            }
            TMP_Text closeText = close.GetComponentInChildren<TMP_Text>();
            if (closeText != null)
            {
                closeText.color = WaveNeedRowUI.Ink;
                closeText.fontSize = 19f;
            }
        }
        workforceTotal = AddLabel("WorkforceTotal", header, 17f, new Color32(210, 242, 226, 255),
            16f, -112f, 35f, 26f);

        RectTransform building = AddCard("SelectedService", panel, WarmWhite, 103f).rectTransform;
        buildingTitle = AddLabel("SelectedBuilding", building, 27f, WaveNeedRowUI.Ink, 14f, -14f, 6f, 32f);
        buildingTitle.fontStyle = FontStyles.Bold;
        buildingDetails = AddLabel("BuildingDetails", building, 19f, WaveNeedRowUI.Muted, 14f, -14f, 40f, 24f);
        workerState = AddLabel("CurrentWorkerState", building, 18f, WaveNeedRowUI.Ink, 14f, -14f, 69f, 23f);
        serviceCondition = AddLabel("ServiceCondition", building, 17f, WaveNeedRowUI.Ink, 194f, -14f, 69f, 23f);
        serviceCondition.alignment = TextAlignmentOptions.MidlineRight;

        upgradeBackground = AddCard("UpgradePreview", panel, new Color32(232, 241, 217, 255), 125f);
        upgradeLayout = upgradeBackground.GetComponent<LayoutElement>();
        RectTransform upgrade = upgradeBackground.rectTransform;
        upgradeCapacity = AddLabel("UpgradeCapacity", upgrade, 24f, WaveNeedRowUI.Ink, 14f, -230f, 6f, 38f);
        upgradeCapacity.fontStyle = FontStyles.Bold;
        upgradeAction = AddLabel("UpgradeBenefit", upgrade, 18f, WaveNeedRowUI.Muted, 14f, -14f, 47f, 22f);
        upgradeHint = AddLabel("UpgradeHistory", upgrade, 17f, WaveNeedRowUI.Muted, 14f, -14f, 71f, 22f);
        upgradeMissing = AddLabel("UpgradeMissing", upgrade, 17f, Warning, 14f, -14f, 95f, 22f);
        upgradeButton = CreateButton("BuildingUpgradeButton", upgrade, out upgradeButtonText);
        upgradeButton.onClick.AddListener(TryUpgradeFocusedBuilding);

        boostBackground = AddCard("SpeedUpPreview", panel, new Color32(226, 243, 244, 255), 79f);
        RectTransform boost = boostBackground.rectTransform;
        boostTimer = AddLabel("SpeedUpTimer", boost, 22f, WaveNeedRowUI.Ink, 14f, -14f, 5f, 38f);
        boostTimer.fontStyle = FontStyles.Bold;
        boostDescription = AddLabel("SpeedUpDescription", boost, 18f, WaveNeedRowUI.Muted, 14f, -14f, 45f, 26f);
        boostButton = CreateButton("SpeedUpButton", boost, out boostButtonText);
        boostBackground.gameObject.SetActive(false);
        boostButton.onClick.AddListener(TryBoostFocusedBuilding);

        sectionTitle = WaveNeedRowUI.CreateText("WorkerSourcesHeading", panel, Vector2.zero, Vector2.zero,
            22f, TextAlignmentOptions.MidlineLeft);
        sectionTitle.margin = new Vector4(12f, 0f, 12f, 0f);
        sectionTitle.color = WaveNeedRowUI.Ink;
        sectionTitle.fontStyle = FontStyles.Bold;
        FitSingleLine(sectionTitle, 18f);
        sectionTitle.gameObject.AddComponent<LayoutElement>().preferredHeight = 32f;

        foreach (ResortNeed need in WaveNeedPresentation.StableOrder)
            sourceCards.Add(need, BuildSourceCard(panel, need));

        Image message = AddCard("WorkerMessageBackground", panel, WarmWhite, 48f);
        messageText = AddLabel("WorkerMessage", message.rectTransform, 18f, WaveNeedRowUI.Ink, 14f, -14f, 3f, 42f);
        messageText.textWrappingMode = TextWrappingModes.Normal;
        messageText.overflowMode = TextOverflowModes.Ellipsis;
    }

    private SourceCard BuildSourceCard(RectTransform panel, ResortNeed need)
    {
        Image background = AddCard("WorkerSource_" + need, panel, WarmWhite, 62f);
        RectTransform rect = background.rectTransform;
        background.raycastTarget = true;
        Button button = background.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => SelectSource(need));

        Image badge = WaveNeedRowUI.AddImage("NeedBadge", rect, WaveNeedPresentation.ColorFor(need));
        Place(badge.rectTransform, new Vector2(35f, 0f), new Vector2(43f, 43f), 0f);
        var ringObject = new GameObject("CapacityRing", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(SegmentedCapacityRingGraphic));
        RectTransform ringRect = (RectTransform)ringObject.transform;
        ringRect.SetParent(badge.transform, false);
        Place(ringRect, Vector2.zero, new Vector2(39f, 39f));
        SegmentedCapacityRingGraphic ring = ringObject.GetComponent<SegmentedCapacityRingGraphic>();
        ring.Thickness = 3f;
        ring.raycastTarget = false;
        Texture icon = guestNeeds != null ? guestNeeds.GetIconFor(need) : null;
        if (icon != null)
        {
            var iconObject = new GameObject("NeedIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            RawImage needIcon = iconObject.GetComponent<RawImage>();
            needIcon.transform.SetParent(badge.transform, false);
            Place(needIcon.rectTransform, Vector2.zero, new Vector2(20f, 20f));
            needIcon.texture = icon;
            needIcon.color = WaveNeedRowUI.Ink;
            needIcon.raycastTarget = false;
        }

        TMP_Text name = AddLabel("SourceName", rect, 23f, WaveNeedRowUI.Ink, 66f, -135f, 4f, 29f);
        name.fontStyle = FontStyles.Bold;
        TMP_Text detail = AddLabel("SourceDetails", rect, 17f, WaveNeedRowUI.Muted, 66f, -135f, 33f, 24f);

        Image actionBackground = WaveNeedRowUI.AddImage("MoveActionBackground", rect, WaveNeedRowUI.ButtonGold);
        Place(actionBackground.rectTransform, new Vector2(-67f, 0f), new Vector2(108f, 36f), 1f);
        TMP_Text action = WaveNeedRowUI.CreateText("SourceAction", actionBackground.transform, Vector2.zero,
            new Vector2(104f, 34f), 18f, TextAlignmentOptions.Center);
        action.fontStyle = FontStyles.Bold;
        FitSingleLine(action, 16f);
        action.color = WaveNeedRowUI.Ink;
        action.text = "Move worker";

        return new SourceCard { Background = background, Button = button, Ring = ring,
            Name = name, Detail = detail, ActionBackground = actionBackground };
    }

    private static Image AddCard(string name, Transform parent, Color color, float height)
    {
        Image image = WaveNeedRowUI.AddImage(name, parent, color);
        image.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        return image;
    }

    private static TMP_Text AddLabel(string name, Transform parent, float size, Color color,
        float left, float right, float top, float height)
    {
        TMP_Text label = WaveNeedRowUI.CreateText(name, parent, Vector2.zero, Vector2.zero, size, TextAlignmentOptions.MidlineLeft);
        StyleText(label, size, color, left, right, top, height);
        return label;
    }

    private static void StyleText(TMP_Text label, float size, Color color, float left, float right, float top, float height)
    {
        label.fontSize = size;
        label.color = color;
        label.raycastTarget = false;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        FitSingleLine(label, size - 2f);
        WaveNeedRowUI.PlaceTop(label.rectTransform, left, right, top, height);
    }

    private void Refresh(bool reloadBuildings = true)
    {
        if (buildingTitle == null) return;
        if (controller == null)
        {
            buildingTitle.text = "Worker data unavailable";
            buildingDetails.text = string.Empty;
            workerState.text = string.Empty;
            serviceCondition.text = string.Empty;
            sectionTitle.gameObject.SetActive(false);
            ShowMessage("Wave controller is missing.");
            upgradeBackground.gameObject.SetActive(false);
            foreach (SourceCard card in sourceCards.Values) card.Button.gameObject.SetActive(false);
            upgradeButton.gameObject.SetActive(false);
            boostBackground.gameObject.SetActive(false);
            boostButton.gameObject.SetActive(false);
            return;
        }

        if (reloadBuildings) CollectAvailableBuildings();
        if (reloadBuildings || controller.CurrentState == GuestWaveState.Completed)
            lastSavedWave = controller.GetLatestSavedWaveResult();
        controller.GetNeedSnapshots(snapshots);
        BuildingSlot destination = ResolveDestination();
        BuildingSlot target = !string.IsNullOrWhiteSpace(requestedBuildingKey)
            ? FindByKey(requestedBuildingKey)
            : destinationNeed.HasValue ? FindAvailable(destinationNeed.Value) : destination;
        int workerCount = 0;
        int unstaffedCount = 0;
        foreach (BuildingSlot building in available)
        {
            if (building.HasWorker) workerCount++;
            else unstaffedCount++;
        }
        workforceTotal.text = $"{workerCount} assigned  •  {unstaffedCount} unstaffed";
        bool targetIsUnstaffed = destination != null && !destination.HasWorker;
        bool transferPhase = controller.CurrentState == GuestWaveState.Ready
            || controller.CurrentState == GuestWaveState.Active
            || controller.CurrentState == GuestWaveState.Resolving
            || controller.IsPrototypeComplete;
        bool upgradePhase = controller.CurrentState == GuestWaveState.Ready
            || controller.CurrentState == GuestWaveState.Completed;
        bool consistent = !duplicateBuilding && unstaffedCount == 1;

        if (target == null)
        {
            buildingTitle.text = "Choose a service building";
            buildingDetails.text = "Tap an open building on the island to view its seats and staffing.";
            workerState.text = string.Empty;
            serviceCondition.text = string.Empty;
        }
        else
        {
            int places = controller.TryGetServicePlaces(NeedForKey(target.BuildingKey), out int activeCapacity)
                ? activeCapacity : controller.GetConfiguredServicePlacesForLevel(Mathf.Max(1, target.Level));
            string name = DisplayName(target);
            buildingTitle.text = name + "  ·  Level " + target.Level;
            string performance = "Service speed unavailable";
            if (TryNeedForKey(target.BuildingKey, out ResortNeed targetNeed)
                && controller.TryGetServicePerformance(targetNeed, out ServicePerformance rate)
                && rate.ServiceRatePerSecond > 0f)
                performance = (rate.Utilization * 100f).ToString("0") + "% speed  •  "
                    + (1f / rate.ServiceRatePerSecond).ToString("0.0") + "s / unit / place";
            buildingDetails.text = places + " service seats  •  " + performance;
            workerState.text = target.HasWorker ? "Worker assigned" : "No worker assigned";
            workerState.color = target.HasWorker ? WaveNeedRowUI.HeaderTeal : Warning;
            if (TryNeedForKey(target.BuildingKey, out targetNeed))
                UpdateFocusedCondition(targetNeed, target.HasWorker, places);
        }

        UpdateUpgradeSection(target, upgradePhase);
        focusedBoostNeed = target != null && target.IsUnlocked
            && TryNeedForKey(target.BuildingKey, out ResortNeed boostNeed) ? boostNeed : (ResortNeed?)null;
        UpdateBoostSection();
        UpdateSourceCards(destination, targetIsUnstaffed && transferPhase && consistent);

        sectionTitle.gameObject.SetActive(true);
        sectionTitle.text = targetIsUnstaffed ? "Move a worker to " + DisplayName(destination) : "Staffed buildings";

        string feedback = resultMessage;
        if (string.IsNullOrEmpty(feedback))
        {
            if (controller.CurrentState == GuestWaveState.Paused)
                feedback = "Resume the wave to move a worker.";
            else if (!consistent)
                feedback = duplicateBuilding ? "Duplicate service buildings found. Transfers disabled."
                    : "One building must be unstaffed before you can move a worker.";
            else if (!transferPhase)
                feedback = "Worker transfers are available before or during a wave.";
        }
        ShowMessage(feedback);
    }

    private void ShowMessage(string text)
    {
        messageText.text = text ?? string.Empty;
        messageText.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(text));
    }

    private BuildingSlot ResolveDestination()
    {
        foreach (BuildingSlot building in available)
            if (!building.HasWorker) return building;
        return null;
    }

    private void UpdateUpgradeSection(BuildingSlot target, bool upgradePhase)
    {
        bool showUpgrade = target != null && target.IsUnlocked && upgradePhase;
        upgradeBackground.gameObject.SetActive(showUpgrade);
        upgradeButton.gameObject.SetActive(showUpgrade);
        if (!showUpgrade) return;

        int currentCapacity = controller.GetConfiguredServicePlacesForLevel(target.Level);
        if (target.Level >= 3)
        {
            upgradeCapacity.text = "Max level";
            upgradeAction.text = currentCapacity + " service seats";
            upgradeButton.gameObject.SetActive(false);
            upgradeHint.text = string.Empty;
            upgradeMissing.text = string.Empty;
            upgradeLayout.preferredHeight = 79f;
            return;
        }

        int nextCapacity = controller.GetConfiguredServicePlacesForLevel(target.Level + 1);
        int cost = controller.GetBuildingUpgradeCost(target.BuildingKey);
        bool canAfford = target.CanUpgrade;
        int addedPlaces = nextCapacity - currentCapacity;
        string benefit = "Adds " + addedPlaces + " service " + (addedPlaces == 1 ? "place" : "places")
            + ". More guests at once; speed unchanged.";
        string history = UpgradeBottleneckHint(target.BuildingKey);
        string missing = !canAfford && cost > controller.CurrentCoins
            ? "Missing: " + (cost - controller.CurrentCoins) + " Coins" : string.Empty;
        upgradeCapacity.text = currentCapacity + " → " + nextCapacity + " service seats";
        upgradeAction.text = benefit;
        upgradeHint.text = history;
        upgradeMissing.text = missing;
        bool showHistory = history.Length > 0;
        bool showMissing = missing.Length > 0;
        WaveNeedRowUI.PlaceTop(upgradeMissing.rectTransform, 14f, -14f, showHistory ? 95f : 71f, 22f);
        upgradeLayout.preferredHeight = showHistory && showMissing ? 125f : showHistory || showMissing ? 101f : 79f;
        upgradeButton.interactable = canAfford;
        upgradeButtonText.text = "Upgrade · " + cost.ToString("N0") + " Coins";
    }

    private void UpdateBoostSection()
    {
        if (boostBackground == null || boostButton == null) return;
        bool hasService = controller != null && focusedBoostNeed.HasValue;
        ResortNeed need = hasService ? focusedBoostNeed.Value : default;
        ServicePerformance performance = default;
        bool hasPerformance = hasService && controller.TryGetServicePerformance(need, out performance);
        bool waveRunning = hasService && (controller.CurrentState == GuestWaveState.Active
            || controller.CurrentState == GuestWaveState.Resolving
            || controller.CurrentState == GuestWaveState.Paused);
        bool active = hasPerformance && waveRunning && performance.EnergyBoosted
            && performance.BoostSecondsRemaining > 0f;
        bool waveAvailable = controller != null && controller.CurrentWaveDefinition != null
            && controller.CurrentWaveDefinition.WaveNumber >= 2;
        bool showAction = hasService && waveAvailable && controller.CurrentState == GuestWaveState.Active
            && IsBottleneck(need) && !controller.HasUsedBoost(need) && !active;
        boostBackground.gameObject.SetActive(active || showAction);
        boostButton.gameObject.SetActive(showAction);
        if (!active && !showAction) return;

        string multiplier = controller.EnergyBoostMultiplier.ToString("0.#");
        if (active)
        {
            boostDescription.text = "Service processing at " + multiplier + "× speed";
            WaveNeedRowUI.PlaceTop(boostTimer.rectTransform, 14f, -14f, 5f, 38f);
            boostTimer.text = "Boost active  ·  "
                + Mathf.CeilToInt(performance.BoostSecondsRemaining) + "s remaining";
        }
        else
        {
            WaveNeedRowUI.PlaceTop(boostTimer.rectTransform, 14f, -230f, 5f, 38f);
            boostTimer.text = "Speed up service";
            boostDescription.text = multiplier + "× service speed for " + controller.EnergyBoostDuration.ToString("0.#") + "s";
            boostButtonText.text = "Speed up · " + controller.EnergyBoostCost + " Energy";
            boostButton.interactable = !boostPressInProgress;
        }
    }

    private void TryBoostFocusedBuilding()
    {
        if (boostPressInProgress || Time.unscaledTime < nextBoostPressTime || controller == null
            || !focusedBoostNeed.HasValue || !boostButton.gameObject.activeInHierarchy) return;
        ResortNeed need = focusedBoostNeed.Value;
        if (controller.CurrentState != GuestWaveState.Active || !IsBottleneck(need)
            || controller.CurrentWaveDefinition == null || controller.CurrentWaveDefinition.WaveNumber < 2
            || controller.HasUsedBoost(need))
        {
            Refresh(false);
            return;
        }

        boostPressInProgress = true;
        boostButton.interactable = false;
        try
        {
            if (controller.TryBoost(need))
            {
                resultMessage = "Speed Up active. Service is processing faster.";
                boostFeedbackMessage = resultMessage;
                boostFeedbackUntil = Time.unscaledTime + 2.5f;
            }
            else if (controller.CurrentEnergy < controller.EnergyBoostCost)
                resultMessage = "Not enough Energy — earn it by completing waves.";
            else
                resultMessage = "Speed Up is unavailable for this building.";
        }
        finally
        {
            nextBoostPressTime = Time.unscaledTime + 0.4f;
            boostPressInProgress = false;
            Refresh(false);
        }
    }

    private string UpgradeBottleneckHint(string buildingKey)
    {
        if (!TryNeedForKey(buildingKey, out ResortNeed need)) return string.Empty;
        if (lastSavedWave == null) return string.Empty;
        string needKey = need == ResortNeed.OceanView ? "OCEAN_VIEW" : need.ToString().ToUpperInvariant();
        foreach (SavedWaveNeedResult service in lastSavedWave.Services)
            if (service.NeedKey == needKey && service.BottleneckSeconds > 0d)
                return "Last wave: " + (need == ResortNeed.OceanView ? "Ocean View" : need.ToString())
                    + " bottleneck. More places may reduce waits.";
        return string.Empty;
    }

    private void UpdateSourceCards(BuildingSlot target, bool canSelectSources)
    {
        foreach (ResortNeed need in WaveNeedPresentation.StableOrder)
        {
            SourceCard card = sourceCards[need];
            BuildingSlot source = FindAvailable(need);
            bool show = source != null && source.HasWorker && source != target;
            card.Button.gameObject.SetActive(show);
            if (!show) continue;
            card.Button.interactable = canSelectSources;
            bool hasSnapshot = TryGetSnapshot(need, out WaveNeedSnapshot snapshot);
            UpdateSourceCard(card, need, source, hasSnapshot && snapshot.Status == WaveNeedStatus.Bottleneck,
                FindProcessingCount(need));
        }
    }

    private void UpdateSourceCard(SourceCard card, ResortNeed need, BuildingSlot source, bool bottleneck, int processing)
    {
        Color accent = bottleneck ? new Color32(255, 202, 166, 255) : WaveNeedPresentation.ColorFor(need);
        card.Background.color = Color.Lerp(Color.white, accent, 0.29f);
        card.Name.text = DisplayName(source);
        card.ActionBackground.gameObject.SetActive(card.Button.interactable);
        int capacity = controller.TryGetServicePlaces(need, out int count) ? count : 0;
        string details = capacity + " seats";
        if (controller.TryGetServicePerformance(need, out ServicePerformance performance))
        {
            details += $"  ·  {performance.Utilization * 100f:0}% speed";
            if (performance.EnergyBoosted) details += "  ·  Boosted";
        }
        if (bottleneck) details += "  ·  Bottleneck";
        card.Detail.text = details;
        card.Detail.color = bottleneck ? Warning : WaveNeedRowUI.Muted;
        controller.GetServicePlaceProgress(need, servicePlaceProgress);
        card.Ring.SetState(capacity, processing, bottleneck, servicePlaceProgress);
    }

    private bool TryGetSnapshot(ResortNeed need, out WaveNeedSnapshot result)
    {
        foreach (WaveNeedSnapshot snapshot in snapshots)
        {
            if (snapshot.Need != need) continue;
            result = snapshot;
            return true;
        }
        result = default;
        return false;
    }

    private void UpdateFocusedCondition(ResortNeed need, bool staffed, int places)
    {
        if (!TryGetSnapshot(need, out WaveNeedSnapshot snapshot))
        {
            serviceCondition.text = string.Empty;
            return;
        }

        string diagnosis = WaveNeedPresentation.CapacityDiagnosis(staffed, places, snapshot);
        serviceCondition.text = diagnosis == "NO WORKER HERE" ? string.Empty
            : diagnosis.Length > 0 ? "Not enough seats"
            : snapshot.Status == WaveNeedStatus.Ok ? string.Empty : WaveNeedPresentation.StatusLabel(snapshot.Status);
        serviceCondition.color = snapshot.Status == WaveNeedStatus.Bottleneck ? Warning : WaveNeedRowUI.HeaderTeal;
    }

    private bool IsBottleneck(ResortNeed need)
    {
        foreach (WaveNeedSnapshot snapshot in snapshots)
            if (snapshot.Need == need) return snapshot.Status == WaveNeedStatus.Bottleneck;
        return false;
    }

    private int FindProcessingCount(ResortNeed need)
    {
        foreach (WaveNeedSnapshot snapshot in snapshots)
            if (snapshot.Need == need) return snapshot.Processing;
        return 0;
    }

    private void CollectAvailableBuildings()
    {
        available.Clear();
        duplicateBuilding = false;
        BuildingSlot[] sceneBuildings = FindObjectsByType<BuildingSlot>(FindObjectsInactive.Include);
        foreach (ResortNeed need in WaveNeedPresentation.StableOrder)
        {
            BuildingSlot found = null;
            foreach (BuildingSlot building in sceneBuildings)
            {
                if (!building.gameObject.activeInHierarchy || !building.enabled) continue;
                if (!TryNeedForKey(building.BuildingKey, out ResortNeed candidate) || candidate != need) continue;
                building.RefreshPersistedState();
                if (!building.IsUnlocked) continue;
                if (found != null) duplicateBuilding = true;
                else found = building;
            }
            if (found != null) available.Add(found);
        }
    }

    private BuildingSlot FindAvailable(ResortNeed need)
    {
        foreach (BuildingSlot building in available)
            if (TryNeedForKey(building.BuildingKey, out ResortNeed candidate) && candidate == need)
                return building;
        return null;
    }

    private BuildingSlot FindByKey(string key)
    {
        foreach (BuildingSlot building in available)
            if (building.BuildingKey == key) return building;
        return null;
    }

    private void SelectSource(ResortNeed need)
    {
        selectedSourceNeed = need;
        resultMessage = null;
        TryTransferSelectedWorker();
    }

    private void TryTransferSelectedWorker()
    {
        if (controller == null || !selectedSourceNeed.HasValue) return;
        CollectAvailableBuildings();
        BuildingSlot target = ResolveDestination();
        BuildingSlot source = FindAvailable(selectedSourceNeed.Value);
        bool allowed = controller.CurrentState == GuestWaveState.Ready
            || controller.CurrentState == GuestWaveState.Active
            || controller.CurrentState == GuestWaveState.Resolving
            || controller.IsPrototypeComplete;
        int unstaffedCount = 0;
        foreach (BuildingSlot building in available) if (!building.HasWorker) unstaffedCount++;
        if (duplicateBuilding || unstaffedCount != 1 || !allowed || target == null || target.HasWorker
            || source == null || !source.HasWorker || !source.TryMoveWorkerTo(target))
        {
            resultMessage = "Worker movement is unavailable. Check the selected building and wave state.";
            Refresh();
            return;
        }

        string sourceName = DisplayName(source);
        string destinationName = DisplayName(target);
        source.GetComponent<BuildingWorkerIndicator>()?.RefreshFromSave();
        target.GetComponent<BuildingWorkerIndicator>()?.RefreshFromSave();
        selectedSourceNeed = null;
        requestedBuildingKey = null;
        resultMessage = destinationName + " is staffed. " + sourceName + " will run unstaffed.";
        Refresh();
    }

    private void TryUpgradeFocusedBuilding()
    {
        if (upgradePurchaseInProgress || Time.unscaledTime < nextUpgradePressTime) return;
        upgradePurchaseInProgress = true;
        upgradeButton.interactable = false;
        try
        {
            CollectAvailableBuildings();
            BuildingSlot target = !string.IsNullOrWhiteSpace(requestedBuildingKey)
                ? FindByKey(requestedBuildingKey)
                : destinationNeed.HasValue ? FindAvailable(destinationNeed.Value) : ResolveDestination();
            if (target == null)
                resultMessage = "Selected building is unavailable.";
            else if (controller.CurrentState != GuestWaveState.Ready
                && controller.CurrentState != GuestWaveState.Completed)
                resultMessage = "Upgrades are unavailable during this wave phase.";
            else if (target.Level >= 3)
                resultMessage = DisplayName(target) + " is already at maximum level.";
            else
            {
                int cost = controller.GetBuildingUpgradeCost(target.BuildingKey);
                if (cost >= 0 && controller.CurrentCoins < cost)
                    resultMessage = "Missing: " + (cost - controller.CurrentCoins) + " Coins";
                else
                {
                    int previousCapacity = controller.GetConfiguredServicePlacesForLevel(target.Level);
                    if (target.TryPurchaseUpgrade())
                    {
                        target.RefreshPersistedState();
                        int capacity = controller.TryGetServicePlaces(NeedForKey(target.BuildingKey),
                            out int savedCapacity) ? savedCapacity
                            : controller.GetConfiguredServicePlacesForLevel(target.Level);
                        resultMessage = DisplayName(target) + " upgraded to Level " + target.Level
                            + ". Capacity increased from " + previousCapacity + " to " + capacity + " places.";
                        nextUpgradePressTime = Time.unscaledTime + 0.4f;
                    }
                    else
                        resultMessage = "Purchase failed. Please try again.";
                }
            }
        }
        catch (System.Exception error)
        {
            Debug.LogError("Building upgrade failed: " + error, this);
            resultMessage = "Purchase failed. Please try again.";
        }
        finally
        {
            upgradePurchaseInProgress = false;
            Refresh();
        }
    }

    private void HandleStateChanged(GuestWaveState _) => Refresh(false);
    private void HandlePerformanceChanged(ServicePerformance _) => Refresh(false);
    private void HandleNeedStateChanged(WaveNeedSnapshot snapshot)
    {
        for (int i = 0; i < snapshots.Count; i++)
        {
            if (snapshots[i].Need != snapshot.Need) continue;
            snapshots[i] = snapshot;
            break;
        }
        BuildingSlot focused = !string.IsNullOrWhiteSpace(requestedBuildingKey)
            ? FindByKey(requestedBuildingKey)
            : destinationNeed.HasValue ? FindAvailable(destinationNeed.Value) : ResolveDestination();
        if (focused != null && TryNeedForKey(focused.BuildingKey, out ResortNeed focusedNeed)
            && focusedNeed == snapshot.Need)
        {
            int places = controller.TryGetServicePlaces(focusedNeed, out int count) ? count : 0;
            UpdateFocusedCondition(focusedNeed, focused.HasWorker, places);
        }
        if (focusedBoostNeed.HasValue && focusedBoostNeed.Value == snapshot.Need)
            UpdateBoostSection();
        if (!sourceCards.TryGetValue(snapshot.Need, out SourceCard card) || !card.Button.gameObject.activeSelf)
            return;
        BuildingSlot source = FindAvailable(snapshot.Need);
        if (source == null) return;
        UpdateSourceCard(card, snapshot.Need, source, snapshot.Status == WaveNeedStatus.Bottleneck, snapshot.Processing);
    }

    private void HandleBuildingUpgraded(BuildingUpgradeInfo _)
    {
        if (!upgradePurchaseInProgress) Refresh();
    }

    private static string DisplayName(BuildingSlot building)
    {
        if (building == null) return "Unknown building";
        if (TryNeedForKey(building.BuildingKey, out ResortNeed need))
        {
            switch (need)
            {
                case ResortNeed.Rooms: return "Reception";
                case ResortNeed.Drinks: return "Beach Bar";
                case ResortNeed.Food: return "Restaurant";
                case ResortNeed.Relax: return "Pool";
                case ResortNeed.OceanView: return "Bungalows";
            }
        }
        return building.name;
    }

    private static bool TryNeedForKey(string key, out ResortNeed need)
    {
        switch (key)
        {
            case "RECEPTION": need = ResortNeed.Rooms; return true;
            case "BEACH_BAR": need = ResortNeed.Drinks; return true;
            case "RESTAURANT": need = ResortNeed.Food; return true;
            case "POOL": need = ResortNeed.Relax; return true;
            case "BUNGALOWS": need = ResortNeed.OceanView; return true;
            default: need = default; return false;
        }
    }

    private static ResortNeed NeedForKey(string key) =>
        TryNeedForKey(key, out ResortNeed need) ? need : default;

    private static Button CreateButton(string objectName, RectTransform panel, out TMP_Text label)
    {
        Image image = WaveNeedRowUI.AddImage(objectName, panel, WaveNeedRowUI.HeaderTeal);
        image.raycastTarget = true;
        Place(image.rectTransform, new Vector2(-115f, -25f), new Vector2(202f, 38f), 1f, 1f);
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color32(208, 244, 224, 255);
        colors.pressedColor = new Color32(181, 222, 201, 255);
        colors.disabledColor = new Color32(99, 123, 108, 255);
        button.colors = colors;
        label = WaveNeedRowUI.CreateText(objectName + "Label", image.transform, Vector2.zero,
            new Vector2(188f, 34f), 18f, TextAlignmentOptions.Center);
        FitSingleLine(label, 16f);
        label.fontStyle = FontStyles.Bold;
        label.color = WarmWhite;
        return button;
    }

    private static void FitSingleLine(TMP_Text label, float minimumSize)
    {
        label.fontSizeMin = minimumSize;
        label.fontSizeMax = label.fontSize;
        label.enableAutoSizing = true;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Truncate;
    }

    private static void Place(RectTransform rect, Vector2 position, Vector2 size, float anchorX = 0.5f, float anchorY = 0.5f)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(anchorX, anchorY);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
