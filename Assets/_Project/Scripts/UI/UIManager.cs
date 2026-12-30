
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UIManager : MonoBehaviour
{
    [Header("Menu Panels")]
    [SerializeField] private GameObject buildMenuPanel;
    [SerializeField] private GameObject workersMenuPanel;
    [SerializeField] private GameObject guestsMenuPanel;
    [SerializeField] private GameObject settingsPanel;

    private static bool enteredIsland;
    private CanvasGroup gameVisibility;
    private TMP_Text settingsMotionLabel;
    public bool IsTitleOpen { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetTitleSession() => enteredIsland = false;

    private WorkerManagementPanelUI workerManagement;
    private WaveNeedsPanelUI waveNeeds;
    private TapSelector tapSelector;
    private BuildingWorkerIndicator shownAreaHint;
    private GameObject workersReturnPanel;
    private GameObject buildReturnPanel;
    private GuestWaveController waveController;
    private WaveResultsPanelUI resultsPanel;
    private UpgradeSuggestionPanelUI upgradeSuggestion;
    private PrototypeCompletionPanelUI prototypeCompletion;
    private AreaPurchasePanel areaPurchasePanel;
    private UpcomingWavePanelUI upcomingWave;
    private bool showingUpgradeReveal;
    private bool automaticAreaOfferOpen;
    private bool automaticAreaPurchased;
    private string shownCompletionToken;
    private readonly HashSet<ResortNeed> activeBottlenecks = new HashSet<ResortNeed>();
    private readonly Queue<ResortNeed> pendingBottleneckNotices = new Queue<ResortNeed>();
    private Image bottleneckNotice;
    private TMP_Text bottleneckNoticeText;
    private ResortNeed? shownBottleneck;
    private float noticeExpiresAt;
    private Image unlockNotice;
    private TMP_Text unlockNoticeText;
    private float unlockNoticeExpiresAt;
    private SuddenRushNotice rushNotice;
    private RectTransform workerPanelRect;
    private RectTransform menuCanvasRect;
    private TopBarDatabaseUI topBar;
    private Vector2 workerPanelPosition;
    private Vector3 workerPanelScale;
    private bool IsLiveWave => waveController != null && (waveController.CurrentState == GuestWaveState.Active
        || waveController.CurrentState == GuestWaveState.Resolving || waveController.CurrentState == GuestWaveState.Paused);

    public bool IsAnyMenuOpen => IsTitleOpen || showingUpgradeReveal || buildMenuPanel.activeSelf || workersMenuPanel.activeSelf
        || settingsPanel.activeSelf || (upcomingWave != null && upcomingWave.gameObject.activeSelf)
        || (resultsPanel != null && resultsPanel.IsShowing)
        || (upgradeSuggestion != null && upgradeSuggestion.IsShowing)
        || (prototypeCompletion != null && prototypeCompletion.IsShowing);

    private void Awake()
    {
        workerManagement = workersMenuPanel.GetComponent<WorkerManagementPanelUI>();
        if (workerManagement == null) workerManagement = workersMenuPanel.AddComponent<WorkerManagementPanelUI>();
        waveController = FindAnyObjectByType<GuestWaveController>();
        waveNeeds = guestsMenuPanel.GetComponent<WaveNeedsPanelUI>();
        workerManagement.Initialize(waveController, waveNeeds, ShowBuildingUpgrade);
        workerPanelRect = (RectTransform)workersMenuPanel.transform;
        menuCanvasRect = (RectTransform)workerPanelRect.parent;
        topBar = menuCanvasRect.GetComponentInChildren<TopBarDatabaseUI>(true);
        workerPanelPosition = workerPanelRect.anchoredPosition;
        workerPanelScale = workerPanelRect.localScale;

        if (waveNeeds != null) waveNeeds.SetManagementOpener(OpenWorkersForNeed);
        tapSelector = FindAnyObjectByType<TapSelector>();
        GameObject preparation = new GameObject("UpcomingWavePanel", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
        preparation.SetActive(false);
        preparation.transform.SetParent(workersMenuPanel.transform.parent, false);
        upcomingWave = preparation.AddComponent<UpcomingWavePanelUI>();
        upcomingWave.Initialize(waveController, waveNeeds,
            () => OpenWorkersFromView(preparation, (string)null));

        GameObject overlay = new GameObject("WaveResultsOverlay", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
        overlay.SetActive(false);
        overlay.transform.SetParent(workersMenuPanel.transform.parent, false);
        resultsPanel = overlay.AddComponent<WaveResultsPanelUI>();
        resultsPanel.Initialize(waveController, ContinueAfterResults);
        GameObject suggestion = new GameObject("UpgradeSuggestionOverlay", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image));
        suggestion.SetActive(false);
        suggestion.transform.SetParent(workersMenuPanel.transform.parent, false);
        upgradeSuggestion = suggestion.AddComponent<UpgradeSuggestionPanelUI>();
        upgradeSuggestion.Initialize(waveController, OpenSuggestedUpgrade, LaterSuggestedUpgrade);
        GameObject completion = new GameObject("PrototypeCompletionOverlay", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image));
        completion.SetActive(false);
        completion.transform.SetParent(workersMenuPanel.transform.parent, false);
        prototypeCompletion = completion.AddComponent<PrototypeCompletionPanelUI>();
        prototypeCompletion.Initialize(waveController, ReturnFromPrototypeCompletion);
        CreateBottleneckNotice();
        CreateUnlockNotice();
        if (waveController != null)
            rushNotice = new SuddenRushNotice(workersMenuPanel.transform.parent, waveController, OpenWorkersForNeed);
        if (!enteredIsland && waveController != null)
        {
            IsTitleOpen = true;
            waveController.SetTitleScreenOpen(true);
            gameVisibility = menuCanvasRect.GetComponent<CanvasGroup>();
            if (gameVisibility == null) gameVisibility = menuCanvasRect.gameObject.AddComponent<CanvasGroup>();
            gameVisibility.alpha = 0f;
            gameVisibility.interactable = false;
            gameVisibility.blocksRaycasts = false;
            gameObject.AddComponent<ResortTitleScreen>().Initialize(EnterIsland);
        }
    }

    private void EnterIsland()
    {
        enteredIsland = true;
        IsTitleOpen = false;
        gameVisibility.alpha = 1f;
        gameVisibility.interactable = true;
        gameVisibility.blocksRaycasts = true;
        waveController.SetTitleScreenOpen(false);
        RestorePostWavePresentation();
        RefreshWaveNeeds();
    }

    private void Start()
    {
        CloseAllMenus();
        if (tapSelector != null)
        {
            tapSelector.BuildingTapped += OpenWorkersForBuilding;
            tapSelector.HoveredBuildingChanged += HandleAreaHover;
            tapSelector.IslandTapped += HandleIslandTap;
        }
        if (waveController != null)
        {
            waveController.OnDetailedWaveResult += ShowWaveResults;
            waveController.OnWaveStateChanged += HandleWaveStateChanged;
            waveController.OnWaveStarted += ClearBottleneckNotices;
            waveController.OnNeedStatusChanged += HandleNeedStatusChanged;
            waveController.OnSuddenRush += ShowRushNotice;
            waveController.OnRushNoticeRestored += ShowRushNotice;
            waveController.OnServicePerformanceChanged += RefreshRushPerformance;
            waveController.OnBuildingPurchased += HandleAutomaticAreaPurchased;
        }
        if (!IsTitleOpen) RestorePostWavePresentation();
    }

    private void RestorePostWavePresentation()
    {
        if (waveController == null) return;
        PostWaveProgress progress = waveController.PostWaveProgress;
        if (progress?.IsPending == true)
        {
            if (progress.Step == PostWaveStep.ResultsPending)
            {
                SavedWaveResult saved = waveController.GetSavedWaveResult(progress.CompletionToken);
                if (saved != null)
                {
                    HideMenus();
                    resultsPanel.Show(null, saved);
                    shownCompletionToken = progress.CompletionToken;
                }
            }
            else if (progress.Step == PostWaveStep.UpgradeSuggestionPending)
                ShowSavedUpgradeSuggestion();
            else if (progress.Step == PostWaveStep.AreaUnlockPending)
                ShowPendingAreaOffer();
        }
        else if (waveController.IsPrototypeComplete && !waveController.IsPrototypeCompletionAcknowledged)
            ShowPrototypeCompletion();
    }

    private void Update()
    {
        if (IsTitleOpen) return;
        if (automaticAreaPurchased)
        {
            automaticAreaPurchased = false;
            FinishPostWaveToHome();
        }
        rushNotice?.Refresh(IsAnyMenuOpen);
        if (guestsMenuPanel.activeSelf) waveNeeds?.SetRushNoticeVisible(rushNotice?.IsVisible == true);
        if (bottleneckNotice != null)
        {
            bool show = shownBottleneck.HasValue && !IsAnyMenuOpen;
            if (show && !bottleneckNotice.gameObject.activeSelf) bottleneckNotice.transform.SetAsLastSibling();
            bottleneckNotice.gameObject.SetActive(show);
            if (shownBottleneck.HasValue && !show) noticeExpiresAt += Time.unscaledDeltaTime;
        }
        if (shownBottleneck.HasValue && Time.unscaledTime >= noticeExpiresAt)
        {
            HideBottleneckNotice();
            ShowNextBottleneckNotice();
        }
        UpdateUnlockNotice();
    }

    private void ShowRushNotice(ResortNeed need) => rushNotice?.Show(need);

    private void RefreshRushPerformance(ServicePerformance performance) => rushNotice?.HandlePerformanceChanged(performance);

    private void LateUpdate()
    {
        if (IsTitleOpen) return;
        if (bottleneckNotice.gameObject.activeSelf) PositionBottleneckNotice();
        if (settingsPanel.activeSelf) ResortMenuStyle.FitDialog((RectTransform)settingsPanel.transform);
        if (buildMenuPanel.activeSelf) ResortMenuStyle.FitDialog((RectTransform)buildMenuPanel.transform);
        if (upcomingWave != null && upcomingWave.gameObject.activeSelf)
            ResortMenuStyle.FitDialog((RectTransform)upcomingWave.transform);
        if (!workersMenuPanel.activeInHierarchy) return;
        Rect canvas = menuCanvasRect.rect;
        if (canvas.width <= 0f || canvas.height <= 0f) return;

        const float sideInset = 24f;
        const float topInset = 116f;
        const float bottomInset = 114f;
        float fitWidth = (canvas.width - 2f * sideInset) / (workerPanelRect.rect.width * workerPanelScale.x);
        float fitHeight = (canvas.height - topInset - bottomInset) / (workerPanelRect.rect.height * workerPanelScale.y);
        workerPanelRect.localScale = workerPanelScale * Mathf.Clamp(Mathf.Min(fitHeight, fitWidth), 0.1f, 1f);
        workerPanelRect.anchoredPosition = workerPanelPosition;
    }

    private void OnDestroy()
    {
        if (tapSelector != null)
        {
            tapSelector.BuildingTapped -= OpenWorkersForBuilding;
            tapSelector.HoveredBuildingChanged -= HandleAreaHover;
            tapSelector.IslandTapped -= HandleIslandTap;
        }
        if (waveNeeds != null) waveNeeds.SetManagementOpener(null);
        if (waveController != null)
        {
            waveController.OnDetailedWaveResult -= ShowWaveResults;
            waveController.OnWaveStateChanged -= HandleWaveStateChanged;
            waveController.OnWaveStarted -= ClearBottleneckNotices;
            waveController.OnNeedStatusChanged -= HandleNeedStatusChanged;
            waveController.OnSuddenRush -= ShowRushNotice;
            waveController.OnRushNoticeRestored -= ShowRushNotice;
            waveController.OnServicePerformanceChanged -= RefreshRushPerformance;
            waveController.OnBuildingPurchased -= HandleAutomaticAreaPurchased;
        }
    }

    private void PositionBottleneckNotice()
    {
        RectTransform rect = bottleneckNotice.rectTransform;
        ResortMenuStyle.FitDialog(rect);
        Rect safe = ResortMenuStyle.SafeBounds(menuCanvasRect);
        Vector2 offset = new Vector2(safe.center.x - menuCanvasRect.rect.center.x,
            safe.yMax - menuCanvasRect.rect.yMax);
        rect.anchoredPosition = offset - new Vector2(0f, 94f);
        Vector3 bottomLeft = rect.TransformPoint(rect.rect.min);
        Vector3 topRight = rect.TransformPoint(rect.rect.max);
        Rect bounds = Rect.MinMaxRect(bottomLeft.x, bottomLeft.y, topRight.x, topRight.y);
        if (topBar != null && topBar.OverlapsControls(bounds))
            rect.anchoredPosition = offset - new Vector2(0f, 156f);
    }

    private void CreateBottleneckNotice()
    {
        GameObject noticeObject = new GameObject("BottleneckNotice", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image));
        noticeObject.transform.SetParent(workersMenuPanel.transform.parent, false);
        RectTransform rect = (RectTransform)noticeObject.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -94f);
        rect.sizeDelta = new Vector2(392f, 60f);
        bottleneckNotice = noticeObject.GetComponent<Image>();
        ResortMenuStyle.Panel(bottleneckNotice);
        bottleneckNotice.raycastTarget = false;
        Image badge = ResortMenuStyle.Card("BottleneckBadge", rect, new Vector2(-158f, 0f),
            new Vector2(37f, 37f), ResortMenuStyle.Gold);
        ResortMenuStyle.Label("Alert", badge.rectTransform, "!", 23f, ResortMenuStyle.Warning, 3f);
        bottleneckNoticeText = ResortMenuStyle.Label("BottleneckNoticeText", rect, "", 23f, ResortMenuStyle.Ink);
        bottleneckNoticeText.alignment = TextAlignmentOptions.MidlineLeft;
        bottleneckNoticeText.rectTransform.offsetMin = new Vector2(69f, 9f);
        noticeObject.SetActive(false);
    }

    private void CreateUnlockNotice()
    {
        GameObject noticeObject = new GameObject("AreaAvailableNotice", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image));
        noticeObject.transform.SetParent(workersMenuPanel.transform.parent, false);
        RectTransform rect = (RectTransform)noticeObject.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-24f, -182f);
        rect.sizeDelta = new Vector2(398f, 76f);
        unlockNotice = noticeObject.GetComponent<Image>();
        unlockNotice.color = new Color(0.17f, 0.39f, 0.33f, 0.98f);
        unlockNotice.raycastTarget = false;
        unlockNoticeText = WaveNeedRowUI.CreateText("AreaAvailableText", rect,
            Vector2.zero, new Vector2(374f, 68f), 20f, TextAlignmentOptions.Center);
        unlockNoticeText.enableAutoSizing = true;
        unlockNoticeText.fontSizeMin = 17f;
        unlockNoticeText.fontSizeMax = 20f;
        unlockNoticeText.color = new Color(0.98f, 0.87f, 0.57f);
        unlockNoticeText.raycastTarget = false;
        noticeObject.SetActive(false);
    }

    private void UpdateUnlockNotice()
    {
        if (unlockNotice == null || waveController == null) return;
        if (unlockNotice.gameObject.activeSelf)
        {
            if (Time.unscaledTime >= unlockNoticeExpiresAt || IsAnyMenuOpen)
                unlockNotice.gameObject.SetActive(false);
            return;
        }
        if (IsAnyMenuOpen || (waveController.CurrentState != GuestWaveState.Ready
            && !waveController.IsPrototypeComplete)) return;
        if (ShowAreaNotice("POOL", ResortNeed.Relax, "Pool")) return;
        ShowAreaNotice("BUNGALOWS", ResortNeed.OceanView, "Bungalows");
    }

    private bool ShowAreaNotice(string key, ResortNeed need, string name)
    {
        if (!waveController.IsAreaEligible(key) || waveController.IsNeedUnlocked(need)) return false;
        string preference = "AreaNoticeShown." + waveController.PlayerId + "." + key;
        if (PlayerPrefs.GetInt(preference, 0) != 0) return false;
        unlockNoticeText.text = name + " is AVAILABLE!\nTap its site or open Build.";
        unlockNotice.color = key == "BUNGALOWS" ? new Color(0.42f, 0.30f, 0.26f, 0.98f)
            : new Color(0.17f, 0.39f, 0.33f, 0.98f);
        unlockNotice.gameObject.SetActive(true);
        unlockNoticeExpiresAt = Time.unscaledTime + 5f;
        PlayerPrefs.SetInt(preference, 1);
        PlayerPrefs.Save();
        return true;
    }

    private void HandleNeedStatusChanged(ResortNeed need, WaveNeedStatus status, int _)
    {
        if (status == WaveNeedStatus.Bottleneck)
        {
            if (!activeBottlenecks.Add(need)) return;
            pendingBottleneckNotices.Enqueue(need);
            ShowNextBottleneckNotice();
            return;
        }
        if (!activeBottlenecks.Remove(need)) return;
        int remaining = pendingBottleneckNotices.Count;
        for (int i = 0; i < remaining; i++)
        {
            ResortNeed pending = pendingBottleneckNotices.Dequeue();
            if (pending != need) pendingBottleneckNotices.Enqueue(pending);
        }
        if (shownBottleneck == need)
        {
            HideBottleneckNotice();
            ShowNextBottleneckNotice();
        }
    }

    private void ShowNextBottleneckNotice()
    {
        if (shownBottleneck.HasValue) return;
        while (pendingBottleneckNotices.Count > 0)
        {
            ResortNeed need = pendingBottleneckNotices.Dequeue();
            if (!activeBottlenecks.Contains(need)) continue;
            shownBottleneck = need;
            bottleneckNoticeText.text = WaveNeedPresentation.BuildingNameFor(need) + " bottleneck";
            noticeExpiresAt = Time.unscaledTime + 3.5f;
            return;
        }
    }

    private void HideBottleneckNotice()
    {
        shownBottleneck = null;
        if (bottleneckNotice != null) bottleneckNotice.gameObject.SetActive(false);
    }

    private void ClearBottleneckNotices(int _)
    {
        activeBottlenecks.Clear();
        pendingBottleneckNotices.Clear();
        HideBottleneckNotice();
    }

    public void CloseAllMenus()
    {
        if (automaticAreaOfferOpen && waveController?.PostWaveProgress?.Step == PostWaveStep.AreaUnlockPending)
        {
            CloseAreaOffer();
            return;
        }
        if (workersReturnPanel == upgradeSuggestion?.gameObject
            && waveController?.PostWaveProgress?.Step == PostWaveStep.UpgradeSuggestionPending)
        {
            workersReturnPanel = null;
            waveController.ClearPostWaveUpgradePurchase();
            HideMenus();
            ShowSavedUpgradeSuggestion();
            return;
        }
        HideMenus();
        RefreshWaveNeeds();
    }

    private void HideMenus()
    {
        buildMenuPanel.SetActive(false);
        workersMenuPanel.SetActive(false);
        settingsPanel.SetActive(false);
        if (upcomingWave != null) upcomingWave.gameObject.SetActive(false);
    }

    private void RefreshWaveNeeds()
    {
        guestsMenuPanel.SetActive(waveNeeds != null && IsLiveWave && !IsAnyMenuOpen);
    }

    private void OpenMenu(GameObject panel)
    {
        if (IsTitleOpen || showingUpgradeReveal) return;
        if (automaticAreaOfferOpen && panel != buildMenuPanel)
        {
            ShowPendingAreaOffer();
            return;
        }
        ShowAreaHint(null);
        HideMenus();
        panel.SetActive(true);
        RefreshWaveNeeds();
    }

    private void HandleAreaHover(BuildingSlot building) => ShowAreaHint(building);
    private void HandleIslandTap(BuildingSlot building) => ShowAreaHint(building);

    private void ShowAreaHint(BuildingSlot building)
    {
        BuildingWorkerIndicator next = null;
        if (building != null && !building.IsUnlocked
            && (building.BuildingKey == "POOL" || building.BuildingKey == "BUNGALOWS"))
            next = building.GetComponent<BuildingWorkerIndicator>();
        if (shownAreaHint == next) return;
        if (shownAreaHint != null) shownAreaHint.ShowAreaRequirement(false);
        shownAreaHint = next;
        if (shownAreaHint != null) shownAreaHint.ShowAreaRequirement(true);
    }

    public void OpenBuildMenu()
    {
        OpenBuildMenuForArea(null);
    }

    private void OpenBuildMenuForArea(string key)
    {
        if (automaticAreaOfferOpen)
        {
            ShowPendingAreaOffer();
            return;
        }
        AreaPurchasePanel offers = GetAreaPurchasePanel();
        buildReturnPanel = CurrentPanel();
        offers.Focus(key);
        OpenMenu(buildMenuPanel);
    }

    private AreaPurchasePanel GetAreaPurchasePanel()
    {
        if (areaPurchasePanel != null) return areaPurchasePanel;
        areaPurchasePanel = buildMenuPanel.GetComponent<AreaPurchasePanel>();
        if (areaPurchasePanel == null)
        {
            areaPurchasePanel = buildMenuPanel.AddComponent<AreaPurchasePanel>();
            areaPurchasePanel.Initialize(waveController, CloseAreaOffer);
        }
        return areaPurchasePanel;
    }

    private void CloseAreaOffer()
    {
        if (automaticAreaOfferOpen)
        {
            if (waveController?.PostWaveProgress?.Step == PostWaveStep.AreaUnlockPending
                && !waveController.ResolveAreaUnlock()) return;
            FinishPostWaveToHome();
            return;
        }
        GameObject destination = buildReturnPanel;
        buildReturnPanel = null;
        CloseAllMenus();
        if (destination != null && destination != buildMenuPanel) destination.SetActive(true);
    }

    public void OpenWorkersMenu()
    {
        OpenWorkersFromView(null, (ResortNeed?)null);
    }

    public void OpenWorkersForNeed(ResortNeed need)
    {
        OpenWorkersFromView(null, need);
    }

    private void OpenWorkersForBuilding(BuildingSlot building)
    {
        if (building == null || IsAnyMenuOpen) return;
        if (!building.IsUnlocked)
        {
            string key = building.BuildingKey;
            if (waveController != null && (waveController.CurrentState == GuestWaveState.Ready
                || waveController.IsPrototypeComplete)
                && (key == "POOL" || key == "BUNGALOWS") && waveController.IsAreaEligible(key))
                OpenBuildMenuForArea(key);
            return;
        }
        OpenWorkersFromView(null, building.BuildingKey);
    }

    /// <summary>Opens Worker Management and remembers the panel to restore on close.</summary>
    public void OpenWorkersFromView(GameObject originPanel, string buildingKey)
    {
        if (workersMenuPanel.activeSelf) return;
        workersReturnPanel = originPanel != null ? originPanel : CurrentPanel();
        workerManagement.FocusBuilding(buildingKey);
        OpenMenu(workersMenuPanel);
    }

    private void OpenWorkersFromView(GameObject originPanel, ResortNeed? need)
    {
        if (workersMenuPanel.activeSelf) return;
        workersReturnPanel = originPanel != null ? originPanel : CurrentPanel();
        workerManagement.FocusNeed(need);
        OpenMenu(workersMenuPanel);
    }

    public void CloseWorkersMenu()
    {
        GameObject destination = workersReturnPanel;
        workersReturnPanel = null;
        if (destination == upgradeSuggestion?.gameObject)
        {
            waveController?.ClearPostWaveUpgradePurchase();
            HideMenus();
            ShowSavedUpgradeSuggestion();
            return;
        }
        if (destination != null) OpenMenu(destination);
        else CloseAllMenus();
    }

    private GameObject CurrentPanel()
    {
        if (upcomingWave != null && upcomingWave.gameObject.activeSelf) return upcomingWave.gameObject;
        if (buildMenuPanel.activeSelf) return buildMenuPanel;
        if (settingsPanel.activeSelf) return settingsPanel;
        return null;
    }

    public void OpenGuestsMenu()
    {
        if (IsTitleOpen || showingUpgradeReveal) return;
        if (waveController != null && waveController.IsPrototypeComplete)
        {
            ShowPrototypeCompletion();
            return;
        }

        if (IsLiveWave && waveNeeds != null)
        {
            bool expand = !guestsMenuPanel.activeSelf || !waveNeeds.IsExpanded;
            CloseAllMenus();
            waveNeeds.SetExpanded(expand);
        }
        else if (waveController != null && waveController.CurrentState == GuestWaveState.Ready)
        {
            OpenUpcomingWave();
        }
    }

    private void OpenUpcomingWave()
    {
        if (waveController != null && waveController.IsPrototypeComplete)
        {
            ShowPrototypeCompletion();
            return;
        }
        if (upcomingWave != null) OpenMenu(upcomingWave.gameObject);
    }

    private void HandleWaveStateChanged(GuestWaveState state)
    {
        if (state == GuestWaveState.Ready || state == GuestWaveState.Completed)
        {
            ClearBottleneckNotices(0);
            rushNotice?.Clear();
            waveNeeds?.SetExpanded(false);
        }
        if (IsLiveWave && upcomingWave != null) upcomingWave.gameObject.SetActive(false);
        RefreshWaveNeeds();
    }

    public void OpenSettingsMenu()
    {
        if (settingsMotionLabel == null) BuildSettingsMenu();
        settingsMotionLabel.text = ResortTitleScreen.MotionLabel;
        OpenMenu(settingsPanel);
    }

    private void BuildSettingsMenu()
    {
        var panel = (RectTransform)settingsPanel.transform;
        panel.sizeDelta = new Vector2(560f, 318f);
        if (panel.TryGetComponent(out Image background)) ResortMenuStyle.Panel(background);
        Transform oldTitle = panel.Find("MenuTitle");
        if (oldTitle != null) oldTitle.gameObject.SetActive(false);
        Transform oldClose = panel.Find("PrimaryButton");
        if (oldClose != null) oldClose.gameObject.SetActive(false);
        Image header = ResortMenuStyle.Card("Settings Header", panel, new Vector2(0f, 109f),
            new Vector2(520f, 64f), ResortMenuStyle.Teal);
        ResortMenuStyle.Label("Title", header.rectTransform, "Settings", 31f, ResortMenuStyle.Paper);
        TMP_Text detail = WaveNeedRowUI.CreateText("Menu Motion Description", panel,
            new Vector2(0f, 47f), new Vector2(490f, 36f), 22f, TextAlignmentOptions.Center);
        detail.text = "Title screen motion and celebrations";
        detail.color = WaveNeedRowUI.Muted;
        RectTransform toggle = ResortMenuStyle.Group("Menu Motion", panel, Vector2.one * 0.5f,
            new Vector2(0f, -12f), new Vector2(380f, 55f));
        Button button = ResortMenuStyle.Button(toggle, "", 24f, ResortMenuStyle.Mint, ResortMenuStyle.Ink, ToggleMenuMotion);
        settingsMotionLabel = button.GetComponentInChildren<TMP_Text>();
        RectTransform close = ResortMenuStyle.Group("Close Settings", panel, Vector2.one * 0.5f,
            new Vector2(0f, -99f), new Vector2(195f, 58f));
        ResortMenuStyle.Button(close, "Done", 24f, ResortMenuStyle.Gold, ResortMenuStyle.Ink, CloseAllMenus);
    }

    private void ToggleMenuMotion()
    {
        ResortTitleScreen.MenuMotionEnabled = !ResortTitleScreen.MenuMotionEnabled;
        settingsMotionLabel.text = ResortTitleScreen.MotionLabel;
    }

    private void ShowWaveResults(WaveCompletionResult result)
    {
        if (result == null || string.IsNullOrEmpty(result.CompletionToken)
            || result.CompletionToken == shownCompletionToken) return;
        SavedWaveResult saved = null;
        try { saved = waveController.GetSavedWaveResult(result.CompletionToken); }
        catch (System.Exception error) { Debug.LogWarning("Saved wave result could not be read: " + error, this); }
        HideMenus();
        resultsPanel.Show(result, saved);
        RefreshWaveNeeds();
        shownCompletionToken = result.CompletionToken;
    }

    private void ContinueAfterResults()
    {
        if (resultsPanel == null || !resultsPanel.IsShowing) return;
        if (waveController == null || waveController.PostWaveProgress?.Step != PostWaveStep.ResultsPending
            || !waveController.AcknowledgeWaveResults()) return;
        WaveUpgradeRecommendation recommendation = resultsPanel.CurrentUpgradeRecommendation;
        resultsPanel.Hide();
        ShowUpgradeSuggestionOrSkip(recommendation);
    }

    private void ShowSavedUpgradeSuggestion()
    {
        PostWaveProgress progress = waveController?.PostWaveProgress;
        if (progress?.Step != PostWaveStep.UpgradeSuggestionPending) return;
        SavedWaveResult saved = waveController.GetSavedWaveResult(progress.CompletionToken);
        if (saved == null)
        {
            Debug.LogError("Pending upgrade suggestion has no saved wave result.", this);
            return;
        }
        ShowUpgradeSuggestionOrSkip(resultsPanel.GetUpgradeRecommendation(saved));
    }

    private void ShowUpgradeSuggestionOrSkip(WaveUpgradeRecommendation recommendation)
    {
        if (waveController?.PostWaveProgress?.Step != PostWaveStep.UpgradeSuggestionPending) return;
        if (recommendation == null)
        {
            if (waveController.AdvancePastUpgradeSuggestion()) ContinuePostWaveAfterUpgrade();
            return;
        }
        HideMenus();
        upgradeSuggestion.Show(recommendation);
    }

    private void OpenSuggestedUpgrade()
    {
        if (!upgradeSuggestion.IsShowing || waveController?.PostWaveProgress?.Step != PostWaveStep.UpgradeSuggestionPending)
            return;
        string buildingKey = upgradeSuggestion.RecommendedBuildingKey;
        waveController.FocusPostWaveUpgradePurchase(buildingKey);
        upgradeSuggestion.Hide();
        OpenWorkersFromView(upgradeSuggestion.gameObject, buildingKey);
    }

    private void LaterSuggestedUpgrade()
    {
        if (!upgradeSuggestion.IsShowing || waveController?.PostWaveProgress?.Step != PostWaveStep.UpgradeSuggestionPending
            || !waveController.AdvancePastUpgradeSuggestion()) return;
        upgradeSuggestion.Hide();
        ContinuePostWaveAfterUpgrade();
    }

    private void ShowBuildingUpgrade(BuildingSlot building)
    {
        bool fromSuggestion = workersReturnPanel == upgradeSuggestion.gameObject;
        workersReturnPanel = null;
        if (fromSuggestion && building.BuildingKey == upgradeSuggestion.RecommendedBuildingKey
            && waveController.PostWaveProgress?.Step == PostWaveStep.UpgradeSuggestionPending)
            waveController.AdvancePastUpgradeSuggestion();

        showingUpgradeReveal = true;
        HideMenus();
        upgradeSuggestion.Hide();
        RefreshWaveNeeds();
        StartCoroutine(RevealBuildingUpgrade(building, fromSuggestion));
    }

    private IEnumerator RevealBuildingUpgrade(BuildingSlot building, bool fromSuggestion)
    {
        bool animate = ResortTitleScreen.MenuMotionEnabled;
        Camera camera = Camera.main;
        if (camera != null)
            camera.GetComponentInParent<IsoCameraRig>()?.BringIntoView(building.GuestSiteCenter);
        int seats = waveController.GetConfiguredServicePlacesForLevel(building.Level);
        var reveal = new BuildingUpgradeReveal(menuCanvasRect, building, camera, seats, animate);
        if (animate) building.PlayUpgradeReveal();
        float duration = animate ? 1.6f : 1.05f;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            reveal.Draw(elapsed, duration, animate);
            yield return null;
        }

        reveal.Close();
        showingUpgradeReveal = false;
        if (fromSuggestion)
        {
            waveController.ClearPostWaveUpgradePurchase();
            if (waveController.PostWaveProgress?.Step == PostWaveStep.UpgradeSuggestionPending)
                ShowSavedUpgradeSuggestion();
            else
                ContinuePostWaveAfterUpgrade();
        }
        else RefreshWaveNeeds();
    }

    private void ContinuePostWaveAfterUpgrade()
    {
        if (waveController?.PostWaveProgress?.Step == PostWaveStep.AreaUnlockPending)
        {
            ShowPendingAreaOffer();
            return;
        }
        FinishPostWaveToHome();
    }

    private void ShowPendingAreaOffer()
    {
        PostWaveProgress progress = waveController?.PostWaveProgress;
        if (progress?.Step != PostWaveStep.AreaUnlockPending) return;
        string key = progress.CompletedWaveNumber == 3 ? "POOL"
            : progress.CompletedWaveNumber == 6 ? "BUNGALOWS" : null;
        if (key == null)
        {
            Debug.LogError("Pending area unlock has no configured milestone area.", this);
            return;
        }
        ResortNeed need = key == "POOL" ? ResortNeed.Relax : ResortNeed.OceanView;
        if (waveController.IsNeedUnlocked(need))
        {
            if (waveController.ResolveAreaUnlock()) FinishPostWaveToHome();
            return;
        }
        automaticAreaOfferOpen = true;
        buildReturnPanel = null;
        GetAreaPurchasePanel().BeginPostWaveOffer(key);
        OpenMenu(buildMenuPanel);
        string preference = "AreaNoticeShown." + waveController.PlayerId + "." + key;
        if (PlayerPrefs.GetInt(preference, 0) == 0)
        {
            PlayerPrefs.SetInt(preference, 1);
            PlayerPrefs.Save();
        }
        if (unlockNotice != null) unlockNotice.gameObject.SetActive(false);
    }

    private void HandleAutomaticAreaPurchased(string buildingKey)
    {
        PostWaveProgress progress = waveController?.PostWaveProgress;
        string required = progress?.CompletedWaveNumber == 3 ? "POOL"
            : progress?.CompletedWaveNumber == 6 ? "BUNGALOWS" : null;
        if (automaticAreaOfferOpen && buildMenuPanel.activeSelf
            && progress?.Step == PostWaveStep.AreaUnlockPending && buildingKey == required
            && waveController.ResolveAreaUnlock())
            automaticAreaPurchased = true;
    }

    private void FinishPostWaveToHome()
    {
        if (waveController?.PostWaveProgress?.Step != PostWaveStep.FlowCompleted) return;
        automaticAreaOfferOpen = false;
        automaticAreaPurchased = false;
        areaPurchasePanel?.EndPostWaveOffer();
        buildReturnPanel = null;
        workersReturnPanel = null;
        waveController.ClearPostWaveUpgradePurchase();
        CloseAllMenus();
        if (waveController.IsPrototypeComplete) ShowPrototypeCompletion();
        else waveController.PrepareNextWave();
    }

    private void ShowPrototypeCompletion()
    {
        if (waveController == null || !waveController.IsPrototypeComplete) return;
        HideMenus();
        FindAnyObjectByType<GuestWaveUI>()?.ClearWaveResultFeedback();
        prototypeCompletion.Show();
    }

    private void ReturnFromPrototypeCompletion()
    {
        if (waveController == null || !waveController.IsPrototypeComplete) return;
        if (!waveController.IsPrototypeCompletionAcknowledged
            && !waveController.AcknowledgePrototypeCompletion()
            && !waveController.IsPrototypeCompletionAcknowledged) return;
        prototypeCompletion.Hide();
        CloseAllMenus();
    }
}
