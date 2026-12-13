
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

    private WorkerManagementPanelUI workerManagement;
    private WaveNeedsPanelUI waveNeeds;
    private TapSelector tapSelector;
    private BuildingWorkerIndicator shownAreaHint;
    private GameObject workersReturnPanel;
    private GameObject buildReturnPanel;
    private GuestWaveController waveController;
    private WaveResultsPanelUI resultsPanel;
    private UpcomingWavePanelUI upcomingWave;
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
    private Vector2 workerPanelPosition;
    private Vector3 workerPanelScale;
    private bool IsLiveWave => waveController != null && (waveController.CurrentState == GuestWaveState.Active
        || waveController.CurrentState == GuestWaveState.Resolving || waveController.CurrentState == GuestWaveState.Paused);

    public bool IsAnyMenuOpen => buildMenuPanel.activeSelf || workersMenuPanel.activeSelf
        || settingsPanel.activeSelf || (upcomingWave != null && upcomingWave.gameObject.activeSelf)
        || (resultsPanel != null && resultsPanel.IsShowing);

    private void Awake()
    {
        workerManagement = workersMenuPanel.GetComponent<WorkerManagementPanelUI>();
        if (workerManagement == null) workerManagement = workersMenuPanel.AddComponent<WorkerManagementPanelUI>();
        waveController = FindAnyObjectByType<GuestWaveController>();
        workerManagement.Initialize(waveController);
        workerPanelRect = (RectTransform)workersMenuPanel.transform;
        menuCanvasRect = (RectTransform)workerPanelRect.parent;
        workerPanelPosition = workerPanelRect.anchoredPosition;
        workerPanelScale = workerPanelRect.localScale;

        waveNeeds = guestsMenuPanel.GetComponent<WaveNeedsPanelUI>();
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
        CreateBottleneckNotice();
        CreateUnlockNotice();
        if (waveController != null)
            rushNotice = new SuddenRushNotice(workersMenuPanel.transform.parent, waveController, OpenWorkersForNeed);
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
            waveController.OnSuddenRush += rushNotice.Show;
            waveController.OnServicePerformanceChanged += rushNotice.HandlePerformanceChanged;
        }
    }

    private void Update()
    {
        rushNotice?.Refresh(IsAnyMenuOpen);
        if (guestsMenuPanel.activeSelf) waveNeeds?.SetRushNoticeVisible(rushNotice?.IsVisible == true);
        if (bottleneckNotice != null)
        {
            bool workersDocked = workersMenuPanel.activeInHierarchy && IsLiveWave
                && menuCanvasRect.rect.width > menuCanvasRect.rect.height;
            bool show = shownBottleneck.HasValue && (!IsAnyMenuOpen || workersDocked);
            if (show)
            {
                RectTransform noticeRect = bottleneckNotice.rectTransform;
                bool noticeOnLeft = workersDocked || guestsMenuPanel.activeSelf;
                noticeRect.anchorMin = noticeRect.anchorMax = noticeRect.pivot = new Vector2(noticeOnLeft ? 0f : 1f, 1f);
                noticeRect.anchoredPosition = new Vector2(noticeOnLeft ? 24f : -24f,
                    !noticeOnLeft && rushNotice?.IsVisible == true ? -268f : -116f);
            }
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

    private void LateUpdate()
    {
        if (!workersMenuPanel.activeInHierarchy) return;
        Rect canvas = menuCanvasRect.rect;
        if (IsLiveWave && canvas.width > canvas.height)
        {
            float fitHeight = (canvas.height - 230f) / workerPanelRect.rect.height;
            float fitWidth = (canvas.width * 0.48f - 24f) / workerPanelRect.rect.width;
            workerPanelRect.localScale = workerPanelScale * Mathf.Clamp(Mathf.Min(fitHeight, fitWidth), 0.25f, 1f);
            workerPanelRect.anchoredPosition = new Vector2(
                canvas.width * 0.5f - workerPanelRect.rect.width * workerPanelRect.localScale.x * 0.5f - 24f, 0f);
            return;
        }
        workerPanelRect.localScale = workerPanelScale;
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
            waveController.OnSuddenRush -= rushNotice.Show;
            waveController.OnServicePerformanceChanged -= rushNotice.HandlePerformanceChanged;
        }
    }

    private void CreateBottleneckNotice()
    {
        GameObject noticeObject = new GameObject("BottleneckNotice", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image));
        noticeObject.transform.SetParent(workersMenuPanel.transform.parent, false);
        RectTransform rect = (RectTransform)noticeObject.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-24f, -116f);
        rect.sizeDelta = new Vector2(390f, 54f);
        bottleneckNotice = noticeObject.GetComponent<Image>();
        bottleneckNotice.color = WaveNeedPresentation.StatusBackground(WaveNeedStatus.Bottleneck);
        bottleneckNotice.raycastTarget = false;
        bottleneckNoticeText = WaveNeedRowUI.CreateText("BottleneckNoticeText", rect,
            Vector2.zero, new Vector2(366f, 46f), 20f, TextAlignmentOptions.Center);
        bottleneckNoticeText.enableAutoSizing = true;
        bottleneckNoticeText.fontSizeMin = 17f;
        bottleneckNoticeText.fontSizeMax = 20f;
        bottleneckNoticeText.textWrappingMode = TextWrappingModes.NoWrap;
        bottleneckNoticeText.color = WaveNeedPresentation.StatusColor(WaveNeedStatus.Bottleneck);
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
        if (IsAnyMenuOpen || waveController.CurrentState != GuestWaveState.Ready) return;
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
            bottleneckNoticeText.text = WaveNeedPresentation.BuildingNameFor(need) + "  •  BOTTLENECK";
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
        if (!buildMenuPanel.TryGetComponent<AreaPurchasePanel>(out AreaPurchasePanel offers))
        {
            offers = buildMenuPanel.AddComponent<AreaPurchasePanel>();
            offers.Initialize(waveController, CloseAreaOffer);
        }
        buildReturnPanel = CurrentPanel();
        offers.Focus(key);
        OpenMenu(buildMenuPanel);
    }

    private void CloseAreaOffer()
    {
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
            if (waveController != null && waveController.CurrentState == GuestWaveState.Ready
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
        if (IsLiveWave && waveNeeds != null)
        {
            bool expand = !guestsMenuPanel.activeSelf || !waveNeeds.IsExpanded;
            CloseAllMenus();
            waveNeeds.SetExpanded(expand);
        }
        else if (waveController != null && waveController.CurrentState == GuestWaveState.Ready)
            OpenUpcomingWave();
    }

    private void OpenUpcomingWave()
    {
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
        // The forecast may still be open when the controller publishes Active.
        if (IsLiveWave && upcomingWave != null) upcomingWave.gameObject.SetActive(false);
        RefreshWaveNeeds();
        if (state == GuestWaveState.Ready) OpenUpcomingWave();
    }

    public void OpenSettingsMenu()
    {
        OpenMenu(settingsPanel);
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
        resultsPanel.Hide();
        CloseAllMenus();
        waveController?.PrepareNextWave();
    }
}
