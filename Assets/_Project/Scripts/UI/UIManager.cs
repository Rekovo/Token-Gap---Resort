
using UnityEngine;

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
    private GameObject workersReturnPanel;
    private GuestWaveController waveController;
    private WaveResultsPanelUI resultsPanel;
    private UpcomingWavePanelUI upcomingWave;
    private string shownCompletionToken;

    public bool IsAnyMenuOpen => buildMenuPanel.activeSelf || workersMenuPanel.activeSelf
        || (guestsMenuPanel.activeSelf && (waveNeeds == null || waveNeeds.BlocksIslandInput))
        || settingsPanel.activeSelf || (upcomingWave != null && upcomingWave.gameObject.activeSelf)
        || (resultsPanel != null && resultsPanel.IsShowing);

    private void Awake()
    {
        workerManagement = workersMenuPanel.GetComponent<WorkerManagementPanelUI>();
        if (workerManagement == null) workerManagement = workersMenuPanel.AddComponent<WorkerManagementPanelUI>();
        waveController = FindAnyObjectByType<GuestWaveController>();
        workerManagement.Initialize(waveController);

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
    }

    private void Start()
    {
        CloseAllMenus();
        if (tapSelector != null) tapSelector.BuildingTapped += OpenWorkersForBuilding;
        if (waveController != null)
        {
            waveController.OnDetailedWaveResult += ShowWaveResults;
            waveController.OnWaveStateChanged += HandleWaveStateChanged;
            if (waveController.CurrentState == GuestWaveState.Ready) OpenUpcomingWave();
        }
    }

    private void OnDestroy()
    {
        if (tapSelector != null) tapSelector.BuildingTapped -= OpenWorkersForBuilding;
        if (waveNeeds != null) waveNeeds.SetManagementOpener(null);
        if (waveController != null)
        {
            waveController.OnDetailedWaveResult -= ShowWaveResults;
            waveController.OnWaveStateChanged -= HandleWaveStateChanged;
        }
    }

    public void CloseAllMenus()
    {
        buildMenuPanel.SetActive(false);
        workersMenuPanel.SetActive(false);
        guestsMenuPanel.SetActive(false);
        settingsPanel.SetActive(false);
        if (upcomingWave != null) upcomingWave.gameObject.SetActive(false);
    }

    private void OpenMenu(GameObject panel)
    {
        CloseAllMenus();
        panel.SetActive(true);
    }

    public void OpenBuildMenu()
    {
        if (!buildMenuPanel.TryGetComponent<AreaPurchasePanel>(out _))
            buildMenuPanel.AddComponent<AreaPurchasePanel>().Initialize(waveController);
        OpenMenu(buildMenuPanel);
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
        if (building == null || !building.IsUnlocked || IsAnyMenuOpen) return;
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
        CloseAllMenus();
        if (destination != null) destination.SetActive(true);
    }

    private GameObject CurrentPanel()
    {
        if (upcomingWave != null && upcomingWave.gameObject.activeSelf) return upcomingWave.gameObject;
        if (guestsMenuPanel.activeSelf) return guestsMenuPanel;
        if (buildMenuPanel.activeSelf) return buildMenuPanel;
        if (settingsPanel.activeSelf) return settingsPanel;
        return null;
    }

    public void OpenGuestsMenu()
    {
        if (waveController != null && waveController.CurrentState == GuestWaveState.Ready)
            OpenUpcomingWave();
        else OpenMenu(guestsMenuPanel);
    }

    private void OpenUpcomingWave()
    {
        if (upcomingWave != null) OpenMenu(upcomingWave.gameObject);
    }

    private void HandleWaveStateChanged(GuestWaveState state)
    {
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
        resultsPanel.Show(result, saved);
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
