using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Published after a building upgrade is committed to the player save.</summary>
public readonly struct BuildingUpgradeInfo
{
    public string BuildingKey { get; }
    public int PreviousLevel { get; }
    public int NewLevel { get; }
    public int ServicePlaces { get; }
    public int CoinCost { get; }

    public BuildingUpgradeInfo(string buildingKey, int previousLevel, int newLevel,
        int servicePlaces, int coinCost)
    {
        BuildingKey = buildingKey;
        PreviousLevel = previousLevel;
        NewLevel = newLevel;
        ServicePlaces = servicePlaces;
        CoinCost = coinCost;
    }
}

public class GuestWaveController : MonoBehaviour
{
    [Header("Prototype data assets")]
    [SerializeField] private WaveBalanceConfig balanceConfig;
    [SerializeField] private WaveDefinition waveDefinition;
    [SerializeField, Min(0f)] private float guestReturnTimeout = 10f;
    [SerializeField] private string playerId = "test-player-001";

    public GuestWaveState CurrentState { get; private set; } = GuestWaveState.Ready;
    public event Action<int> OnWaveStarted;
    public event Action OnWaveCompleted;
    public event Action<float, int, int> OnWaveResult;
    public event Action<WaveCompletionResult> OnDetailedWaveResult;
    public event Action<GuestWaveState> OnWaveStateChanged;
    public event Action<int, int> OnGuestCountChanged;
    public event Action<float> OnArrivalProgressChanged;
    public event Action<ResortNeed, int, int> OnNeedProgressChanged;
    public event Action<WaveNeedSnapshot> OnNeedStateChanged;
    public event Action<ResortNeed, int> OnNeedArrived;
    public event Action<ResortNeed, WaveNeedStatus, int> OnNeedStatusChanged;
    public event Action<ServicePerformance> OnServicePerformanceChanged;
    public event Action<ResortNeed> OnSuddenRush;
    internal event Action<ResortNeed> OnRushNoticeRestored;
    internal bool RushDismissed { get; set; }
    public event Action<BuildingUpgradeInfo> OnBuildingUpgraded;
    public event Action<string> OnBuildingPurchased;
    public string PlayerId => playerId;
    public string SaveLoadError { get; private set; }
    public int CurrentResortValue => database != null ? database.GetResortValue(playerId) : 0;
    public event Action<int> OnResortValueChanged;
    public event Action OnCurrencyChanged;
    public int TotalGuests { get; private set; }
    public WaveCompletionResult LatestCompletedResult { get; private set; }
    public PostWaveProgress PostWaveProgress => database?.GetPostWaveProgress(playerId);
    public int CompletedWaveNumber => database?.GetHighestWaveCompleted(playerId) ?? 0;
    public bool IsPrototypeComplete => CompletedWaveNumber >= 8 && PostWaveProgress?.IsPending == false;
    public bool IsPrototypeCompletionAcknowledged =>
        database != null && database.IsPrototypeCompletionAcknowledged(playerId);
    public int NextAvailableWaveNumber => database?.GetNextPlayableWaveNumber(playerId) ?? 0;
    public event Action<PostWaveProgress> OnPostWaveProgressChanged;
    public SavedWaveResult GetSavedWaveResult(string completionToken) =>
        database?.GetCompletedWaveResult(playerId, completionToken);
    public SavedWaveResult GetLatestSavedWaveResult() => database?.GetLatestCompletedWaveResult(playerId);
    public int GuestsArrived { get; private set; }
    public int GuestsLeft { get; private set; }
    public float Elapsed => simulation != null ? simulation.Elapsed : 0f;
    public string ServiceDiagnostics => simulation != null ? simulation.DrainStatus : "Wave not running.";
    public WaveDefinition CurrentWaveDefinition => IsPrototypeComplete ? null
        : activeWaveDefinition ?? ResolveNextWaveDefinition();
    public float WaveDuration => balanceConfig != null ? balanceConfig.WaveTimer : 0f;
    public float NeedArrivalWindow => balanceConfig != null ? balanceConfig.NeedArrivalWindow : 0f;
    /// <summary>Existing simulation patience boundaries, exposed read-only for cosmetic presentation.</summary>
    public float PatienceGrace => balanceConfig != null ? balanceConfig.PatienceGrace : 0f;
    public float PatienceFloorAfter => balanceConfig != null ? balanceConfig.PatienceFloorAfter : 0f;
    public int CurrentReputation => database?.GetCurrencyAmount(playerId, ResortDatabase.ReputationCurrency) ?? 0;
    public int CurrentCoins => database != null ? database.GetCurrencyAmount(playerId, "COINS") : 0;
    public int CurrentEnergy => database != null ? database.GetCurrencyAmount(playerId, "ENERGY") : 0;
    public int EnergyBoostCost => balanceConfig != null ? balanceConfig.EnergyCostPerBoost : 0;
    public float EnergyBoostDuration => balanceConfig != null ? balanceConfig.EnergyBoostDuration : 0f;
    public float EnergyBoostMultiplier => balanceConfig != null ? balanceConfig.EnergyBoostMultiplier : 1f;
    public bool AreNeedArrivalsClosed => simulation != null && simulation.ArrivalsEnded;

    /// <summary>Read-only boost use for hiding a spent action until the next wave.</summary>
    public bool HasUsedBoost(ResortNeed need) => simulation != null && simulation.HasUsedBoost(need);

#if UNITY_EDITOR
    /// <summary>Refreshes currency listeners after an editor-only, already committed resource write.</summary>
    public void NotifyExternalCurrencyChange() => OnCurrencyChanged?.Invoke();
#endif

    /// <summary>Copies live demand for UI initialization and refresh after reopening a menu.</summary>
    public void GetNeedSnapshots(List<WaveNeedSnapshot> destination)
    {
        if (destination == null) throw new ArgumentNullException(nameof(destination));
        if (simulation == null) destination.Clear();
        else simulation.GetNeedSnapshots(destination);
    }

    /// <summary>Copies read-only progress from the authoritative occupied service places.</summary>
    public void GetServicePlaceProgress(ResortNeed need, List<float> destination)
    {
        if (destination == null) throw new ArgumentNullException(nameof(destination));
        if (simulation == null) destination.Clear();
        else simulation.GetServicePlaceProgress(need, destination);
    }

    /// <summary>Uses saved building availability; demand generation remains owned by SCRUM-90.</summary>
    public bool IsNeedUnlocked(ResortNeed need)
    {
        if (database == null) return false;
        BuildingStateRecord state = database.GetBuildingState(playerId, BuildingKeyFor(need));
        return state != null && state.is_unlocked == 1;
    }

    private float returnWaitTimer;
    private WaveSimulation simulation;
    private ResortDatabase database;
    private WaveDefinition activeWaveDefinition;
    private readonly HashSet<ResortNeed> activeWaveNeeds = new HashSet<ResortNeed>();
    private bool suddenRushScheduled;
    private bool simulationFinished;
    private string activeWaveCompletionToken;
    private string suggestedUpgradeBuildingKey;
    private long activeWaveStartedAtUnixSeconds;
    private float nextCompletionSaveAttemptTime;
    private float finalSatisfaction;
    private int finalRating;
    private int finalCoins;
    private float nextDrainDiagnosticTime;
    private GuestSpawner spawner;
    private string pendingCheckpoint;
    private float nextCheckpointTime;
    private bool suspended;
    private bool skipResumeFrame;
    internal bool IsTitleScreenOpen { get; private set; }

    internal void SetTitleScreenOpen(bool open) => IsTitleScreenOpen = open;

    private void Awake()
    {
        try
        {
        database = new ResortDatabase();
        database.CreateNewPlayer(playerId);
        if (database.GetPostWaveProgress(playerId).IsPending || database.GetHighestWaveCompleted(playerId) >= 8)
            CurrentState = GuestWaveState.Completed;
        WaveDefinition next = ResolveNextWaveDefinition();
        TotalGuests = next != null ? next.VisualGuestCount : 0;
        if (next != null && CurrentState == GuestWaveState.Ready)
            pendingCheckpoint = database.ReadWaveCheckpoint(playerId, next.WaveNumber);
        }
        catch (Exception exception)
        {
            database?.Dispose();
            database = null;
            SaveLoadError = "Your resort save could not be loaded. Your saved progress has been kept. Please restart with a compatible game version or contact support.";
            Debug.LogError(SaveLoadError + "\n" + exception.Message, this);
        }
    }

    private void Update()
    {
        if (IsTitleScreenOpen) return;
        // All scene Start methods (including HUD subscriptions) have now run.
        if (pendingCheckpoint != null)
        {
            string payload = pendingCheckpoint;
            pendingCheckpoint = null;
            RestoreCheckpoint(payload);
            return;
        }
        if (suspended || skipResumeFrame)
        {
            skipResumeFrame = false;
            return;
        }
        if ((CurrentState == GuestWaveState.Active || CurrentState == GuestWaveState.Resolving) && simulation != null)
        {
            ScheduleSuddenRushIfDue(Time.deltaTime);
            simulation.Tick(Time.deltaTime);
            if (simulation.IsActive && simulation.Elapsed >= WaveDuration && simulation.Elapsed >= nextDrainDiagnosticTime)
            {
                nextDrainDiagnosticTime = simulation.Elapsed + 10f;
                Debug.Log($"Wave drain at {simulation.Elapsed:F0}s: {simulation.DrainStatus}; guests returned {GuestsLeft}/{TotalGuests}.", this);
            }
        }
        if ((CurrentState == GuestWaveState.Active || CurrentState == GuestWaveState.Resolving) && simulationFinished)
        {
        returnWaitTimer += Time.deltaTime;
        if (returnWaitTimer >= guestReturnTimeout) FinalizeWave();
        }
    }

    public void StartWaveFromButton()
    {
        if (CompletedWaveNumber >= 8) return;
        WaveDefinition next = ResolveNextWaveDefinition();
        if (next != null) StartWave(next.VisualGuestCount);
        else Debug.LogError("All scripted waves are complete or no WaveDefinition is configured.", this);
    }

    public void StartWave(int guestCount)
    {
        if (IsTitleScreenOpen || database == null || pendingCheckpoint != null || !string.IsNullOrEmpty(SaveLoadError))
            return;
        if (CurrentState != GuestWaveState.Ready || guestCount <= 0 || NextAvailableWaveNumber == 0) return;
        activeWaveDefinition = ResolveNextWaveDefinition();
        if (balanceConfig == null || activeWaveDefinition == null)
        {
            Debug.LogError("Assign both WaveBalanceConfig and WaveDefinition assets before starting a wave.", this);
            return;
        }

        activeWaveCompletionToken = Guid.NewGuid().ToString("N");
        activeWaveStartedAtUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        nextCompletionSaveAttemptTime = 0f;
        returnWaitTimer = 0f;

        simulation = new WaveSimulation(balanceConfig);
        ConnectSimulation();
        CollectActiveNeeds(activeWaveDefinition);
        simulation.Start(activeWaveDefinition, activeWaveNeeds);

        foreach (ResortNeed need in activeWaveNeeds) RefreshBuildingPerformance(need);

        TotalGuests = guestCount;
        GuestsArrived = 0;
        GuestsLeft = 0;
        simulationFinished = false;
        suddenRushScheduled = false;
        RushDismissed = false;
        nextDrainDiagnosticTime = balanceConfig.WaveTimer;
        ChangeState(GuestWaveState.Active);
        OnWaveStarted?.Invoke(TotalGuests);
        OnGuestCountChanged?.Invoke(GuestsArrived, TotalGuests);
        SaveCheckpoint();
    }

    private void ConnectSimulation()
    {
        simulation.NeedProgressChanged += (need, served, total) => OnNeedProgressChanged?.Invoke(need, served, total);
        simulation.NeedStateChanged += snapshot => OnNeedStateChanged?.Invoke(snapshot);
        simulation.NeedArrived += (need, unitIndex) => OnNeedArrived?.Invoke(need, unitIndex);
        simulation.NeedStatusChanged += (need, status, queue) => OnNeedStatusChanged?.Invoke(need, status, queue);
        simulation.ArrivalProgressChanged += progress => OnArrivalProgressChanged?.Invoke(progress);
        simulation.PerformanceChanged += performance => OnServicePerformanceChanged?.Invoke(performance);
        simulation.Completed += HandleSimulationCompleted;
    }

    private void CollectActiveNeeds(WaveDefinition definition)
    {
        activeWaveNeeds.Clear();
        foreach (NeedDemand demand in definition.Demands)
            if (demand.units > 0 && IsNeedUnlocked(demand.need)) activeWaveNeeds.Add(demand.need);
    }

    public void SetBuilding(ResortNeed need, int level, bool staffed)
    {
        simulation?.SetBuilding(need, level, staffed);
    }

    /// <summary>Re-reads the saved assignment and updates this building's live simulation performance.</summary>
    public bool RefreshBuildingPerformance(string buildingKey)
    {
        if (!TryNeedForBuildingKey(buildingKey, out ResortNeed need)) return false;
        return RefreshBuildingPerformance(need);
    }

    /// <summary>Recalculates from the authoritative persisted worker assignment.</summary>
    public bool RefreshBuildingPerformance(ResortNeed need)
    {
        if (database == null || balanceConfig == null) return false;
        BuildingStateRecord savedState = database.GetBuildingState(playerId, BuildingKeyFor(need));
        if (savedState == null) return false;

        if (simulation != null && simulation.IsActive
            && simulation.SetBuilding(need, Mathf.Max(1, savedState.level), savedState.workers_assigned > 0))
            return true; // WaveSimulation raises the performance-changed event immediately.

        float utilization = balanceConfig.UtilizationFor(savedState.workers_assigned > 0);
        var performance = new ServicePerformance(need, savedState.workers_assigned > 0, utilization,
            utilization / balanceConfig.ServiceTime, false, 0f);
        OnServicePerformanceChanged?.Invoke(performance);
        return true;
    }

    /// <summary>Returns current simulation performance, or the configured preparation value.</summary>
    public bool TryGetServicePerformance(ResortNeed need, out ServicePerformance performance)
    {
        if (simulation != null && simulation.TryGetServicePerformance(need, out performance)) return true;
        if (database != null && balanceConfig != null)
        {
            BuildingStateRecord savedState = database.GetBuildingState(playerId, BuildingKeyFor(need));
            if (savedState != null)
            {
                bool staffed = savedState.workers_assigned > 0;
                float utilization = balanceConfig.UtilizationFor(staffed);
                performance = new ServicePerformance(need, staffed, utilization,
                    utilization / balanceConfig.ServiceTime, false, 0f);
                return true;
            }
        }

        performance = default;
        return false;
    }

    /// <summary>Reads the saved building level using the existing balance table.</summary>
    public bool TryGetServicePlaces(ResortNeed need, out int places)
    {
        places = 0;
        if (database == null || balanceConfig == null) return false;
        BuildingStateRecord state = database.GetBuildingState(playerId, BuildingKeyFor(need));
        if (state == null || state.is_unlocked != 1 || state.level < 1) return false;
        places = balanceConfig.CapacityForLevel(state.level);
        return true;
    }

    public int GetConfiguredServicePlacesForLevel(int level) =>
        balanceConfig != null ? balanceConfig.CapacityForLevel(level) : 0;

    /// <summary>Read-only saved level for result recommendations; locked services are excluded.</summary>
    public bool TryGetUnlockedServiceLevel(ResortNeed need, out int level)
    {
        level = 0;
        if (database == null) return false;
        BuildingStateRecord state = database.GetBuildingState(playerId, BuildingKeyFor(need));
        if (state == null || state.is_unlocked != 1 || state.level < 1) return false;
        level = state.level;
        return true;
    }

    public bool CanBoost(ResortNeed need)
    {
        if ((CurrentState != GuestWaveState.Active && CurrentState != GuestWaveState.Resolving)
            || database == null || simulation == null || balanceConfig == null)
            return false;

        return simulation.CanBoost(need, database.GetCurrencyAmount(playerId, "ENERGY"));
    }

    public bool IsRushQueueActive(ResortNeed need) => simulation?.IsRushQueueActive(need) ?? false;

    public bool TryBoost(ResortNeed need)
    {
        if ((CurrentState != GuestWaveState.Active && CurrentState != GuestWaveState.Resolving)
            || database == null || simulation == null || balanceConfig == null) return false;
        int energy = database.GetCurrencyAmount(playerId, "ENERGY");
        if (!simulation.CanBoost(need, energy)) return false;
        // Persist the proposed boost with the debit, then publish its effects only after commit.
        try
        {
            var checkpoint = CaptureCheckpoint();
            var service = Array.Find(checkpoint.services, item => item.Need == need);
            service.BoostUsed = true;
            service.BoostRemaining = EnergyBoostDuration;
            if (!database.TrySpendForBoost(playerId, EnergyBoostCost, checkpoint)) return false;
        }
        catch (Exception error)
        {
            Debug.LogWarning("Energy boost could not be saved. " + error.Message, this);
            return false;
        }
        bool boosted = simulation.TryBoost(need, energy);
        OnCurrencyChanged?.Invoke();
        return boosted;
    }


    public void GuestArrived()
    {
        if (CurrentState == GuestWaveState.Active && GuestsArrived < TotalGuests)
        {
            GuestsArrived++;
            OnGuestCountChanged?.Invoke(GuestsArrived, TotalGuests);
        }
    }

    public void GuestLeftResort()
    {
        if ((CurrentState != GuestWaveState.Active && CurrentState != GuestWaveState.Resolving) || GuestsLeft >= TotalGuests) return;
        GuestsLeft++;
        if (simulationFinished && GuestsLeft >= TotalGuests) FinalizeWave();
    }

    public void FinishArrivals() { }

    private void HandleSimulationCompleted(float satisfaction, int rating, int coins)
    {
        simulationFinished = true;
        returnWaitTimer = 0f;
        if (CurrentState == GuestWaveState.Active)
            ChangeState(GuestWaveState.Resolving);
        StoreScore(satisfaction, rating, coins);
        OnWaveCompleted?.Invoke();
        if (GuestsLeft >= TotalGuests) FinalizeWave();
    }

    private void StoreScore(float satisfaction, int rating, int coins)
    {
        finalSatisfaction = satisfaction;
        finalRating = rating;
        finalCoins = coins;
    }

    private void FinalizeWave()
    {
        if ((CurrentState != GuestWaveState.Active && CurrentState != GuestWaveState.Resolving)
            || Time.unscaledTime < nextCompletionSaveAttemptTime) return;
        if (database == null || activeWaveDefinition == null || simulation == null) return;

        WaveCompletionResult result;
        bool rewardRecorded;
        try
        {
            int energyReward = balanceConfig.EnergyRewardForRating(finalRating);
            result = new WaveCompletionResult(activeWaveDefinition.WaveNumber, activeWaveCompletionToken,
                finalSatisfaction, finalRating, finalCoins, energyReward, simulation.FinalTotalNeedUnits,
                simulation.FinalCompletedNeedUnits, TotalGuests, activeWaveStartedAtUnixSeconds,
                DateTimeOffset.UtcNow.ToUnixTimeSeconds(), simulation.FinalNeedResults);
            rewardRecorded = database.RecordWaveCompletionOnce(playerId, result,
                balanceConfig.ResortValueForWave(finalRating));
            if (!rewardRecorded && database.GetCompletedWaveResult(playerId, result.CompletionToken) == null)
                throw new InvalidOperationException("The completed wave belongs to another run.");
        }
        catch (Exception error)
        {
            nextCompletionSaveAttemptTime = Time.unscaledTime + 5f;
            Debug.LogError($"Wave result could not be saved; completion will retry. {error}", this);
            return;
        }

        LatestCompletedResult = result;
        if (rewardRecorded)
        {
            OnCurrencyChanged?.Invoke();
            OnResortValueChanged?.Invoke(CurrentResortValue);
        }
        ChangeState(GuestWaveState.Completed);
        OnPostWaveProgressChanged?.Invoke(PostWaveProgress);
        OnWaveResult?.Invoke(finalSatisfaction, finalRating, finalCoins);
        OnDetailedWaveResult?.Invoke(result);
    }

    private void ChangeState(GuestWaveState newState)
    {
        CurrentState = newState;
        OnWaveStateChanged?.Invoke(newState);
        Debug.Log("Guest Wave State: " + CurrentState, this);
    }

    private static string BuildingKeyFor(ResortNeed need)
    {
        switch (need)
        {
            case ResortNeed.Rooms: return "RECEPTION";
            case ResortNeed.Drinks: return "BEACH_BAR";
            case ResortNeed.Food: return "RESTAURANT";
            case ResortNeed.Relax: return "POOL";
            case ResortNeed.OceanView: return "BUNGALOWS";
            default: throw new ArgumentOutOfRangeException(nameof(need), need, null);
        }
    }

    private static bool TryNeedForBuildingKey(string buildingKey, out ResortNeed need)
    {
        switch (buildingKey)
        {
            case "RECEPTION": need = ResortNeed.Rooms; return true;
            case "BEACH_BAR": need = ResortNeed.Drinks; return true;
            case "RESTAURANT": need = ResortNeed.Food; return true;
            case "POOL": need = ResortNeed.Relax; return true;
            case "BUNGALOWS": need = ResortNeed.OceanView; return true;
            default: need = default; return false;
        }
    }

    public void PrepareNextWave()
    {
        if (CurrentState == GuestWaveState.Completed && PostWaveProgress?.IsPending == false
            && CompletedWaveNumber < 8)
        {
            simulation = null;
            activeWaveDefinition = null;
            WaveDefinition next = ResolveNextWaveDefinition();
            TotalGuests = next != null ? next.VisualGuestCount : 0;
            ChangeState(GuestWaveState.Ready);
        }
    }

    public bool AcknowledgeWaveResults() => AdvancePostWave(progress => database.AcknowledgeWaveResults(
        playerId, progress.CompletedWaveNumber, progress.CompletionToken));

    public bool AdvancePastUpgradeSuggestion() => AdvancePostWave(progress => database.AdvancePastUpgradeSuggestion(
        playerId, progress.CompletedWaveNumber, progress.CompletionToken));

    public bool ResolveAreaUnlock() => AdvancePostWave(progress => database.ResolveAreaUnlock(
        playerId, progress.CompletedWaveNumber, progress.CompletionToken));

    public bool AcknowledgePrototypeCompletion() => database != null && IsPrototypeComplete
        && database.AcknowledgePrototypeCompletion(playerId);

    private bool AdvancePostWave(Func<PostWaveProgress, bool> transition)
    {
        if (database == null || CurrentState != GuestWaveState.Completed) return false;
        PostWaveProgress progress = PostWaveProgress;
        if (progress == null || !progress.IsPending || !transition(progress)) return false;
        OnPostWaveProgressChanged?.Invoke(PostWaveProgress);
        return true;
    }

    /// <summary>Unlocks a purchased service and assigns its one new Worker in the same save transaction.</summary>
    public bool TryUnlockServiceBuilding(string buildingKey)
    {
        if (database == null || balanceConfig == null || !IsBuildingUpgradePhase) return false;
        int coinCost = GetBuildingUnlockCost(buildingKey);
        if (coinCost < 0 || !database.TryUnlockBuilding(playerId, buildingKey, coinCost,
            balanceConfig.ResortValueBuildingPurchase)) return false;
        OnResortValueChanged?.Invoke(CurrentResortValue);
        OnBuildingPurchased?.Invoke(buildingKey);
        OnCurrencyChanged?.Invoke();
        RefreshBuildingPerformance(buildingKey);
        return true;
    }

    public bool IsAreaEligible(string buildingKey) =>
        database != null && database.IsAreaEligible(playerId, buildingKey);

    public int GetAreaReputationThreshold(string buildingKey) => database?.GetAreaReputationThreshold(buildingKey) ?? 0;

    public bool CanPurchaseArea(string buildingKey)
    {
        int cost = GetBuildingUnlockCost(buildingKey);
        return IsBuildingUpgradePhase && cost >= 0 && IsAreaEligible(buildingKey) && CurrentCoins >= cost;
    }

    /// <summary>Whether the selected unlocked building can be upgraded in a preparation or post-wave phase.</summary>
    public bool CanUpgradeServiceBuilding(string buildingKey)
    {
        if (!IsBuildingUpgradePhase || database == null || balanceConfig == null
            || string.IsNullOrWhiteSpace(buildingKey)) return false;

        BuildingStateRecord state = database.GetBuildingState(playerId, buildingKey);
        if (state == null || state.is_unlocked != 1 || state.level < 1 || state.level >= 3) return false;

        int cost = balanceConfig.BuildingUpgradeCost(state.level + 1);
        return cost >= 0 && database.GetCurrencyAmount(playerId, "COINS") >= cost;
    }

    public void FocusPostWaveUpgradePurchase(string buildingKey)
    {
        suggestedUpgradeBuildingKey = PostWaveProgress?.Step == PostWaveStep.UpgradeSuggestionPending
            ? buildingKey : null;
    }

    public void ClearPostWaveUpgradePurchase() => suggestedUpgradeBuildingKey = null;

    /// <summary>Returns the configured cost of the next legal level, or -1 when no upgrade is available.</summary>
    public int GetBuildingUpgradeCost(string buildingKey)
    {
        if (!IsBuildingUpgradePhase || database == null || balanceConfig == null
            || string.IsNullOrWhiteSpace(buildingKey)) return -1;
        BuildingStateRecord state = database.GetBuildingState(playerId, buildingKey);
        if (state == null || state.is_unlocked != 1 || state.level < 1 || state.level >= 3) return -1;
        return balanceConfig.BuildingUpgradeCost(state.level + 1);
    }

    /// <summary>Purchases exactly one configured level; it is intentionally unavailable during a wave.</summary>
    public bool TryUpgradeServiceBuilding(string buildingKey)
    {
        if (!IsBuildingUpgradePhase || database == null || balanceConfig == null
            || string.IsNullOrWhiteSpace(buildingKey)) return false;

        BuildingStateRecord before = database.GetBuildingState(playerId, buildingKey);
        if (before == null || before.is_unlocked != 1 || before.level < 1 || before.level >= 3) return false;

        int nextLevel = before.level + 1;
        int cost = balanceConfig.BuildingUpgradeCost(nextLevel);
        PostWaveProgress progress = PostWaveProgress;
        string postWaveToken = buildingKey == suggestedUpgradeBuildingKey
            && progress?.Step == PostWaveStep.UpgradeSuggestionPending
            ? progress.CompletionToken : null;
        if (cost < 0 || database.GetCurrencyAmount(playerId, "COINS") < cost
            || !database.TryUpgradeBuilding(playerId, buildingKey, cost,
                balanceConfig.ResortValueForUpgrade(nextLevel), before.level, postWaveToken)) return false;
        if (postWaveToken != null) OnPostWaveProgressChanged?.Invoke(PostWaveProgress);
        OnResortValueChanged?.Invoke(CurrentResortValue);

        BuildingStateRecord after = database.GetBuildingState(playerId, buildingKey);
        if (after == null || after.level != nextLevel)
            throw new System.InvalidOperationException("The purchased building upgrade was not persisted at its expected level.");

        RefreshBuildingPerformance(buildingKey);
        OnCurrencyChanged?.Invoke();
        OnBuildingUpgraded?.Invoke(new BuildingUpgradeInfo(buildingKey, before.level,
            after.level, balanceConfig.CapacityForLevel(after.level), cost));
        return true;
    }

    private bool IsBuildingUpgradePhase => CurrentState == GuestWaveState.Ready
        || CurrentState == GuestWaveState.Completed;

    public int GetBuildingUnlockCost(string buildingKey) =>
        balanceConfig != null ? balanceConfig.BuildingUnlockCost(buildingKey) : -1;

    private WaveDefinition ResolveNextWaveDefinition()
    {
        if (database == null || !string.IsNullOrEmpty(SaveLoadError)) return null;
        if (NextAvailableWaveNumber == 0) return null;
        if (balanceConfig == null) return waveDefinition;
        int nextWaveNumber = NextAvailableWaveNumber;
        WaveDefinition configured = balanceConfig.GetWaveDefinition(nextWaveNumber);
        if (configured == null && waveDefinition != null && waveDefinition.WaveNumber == nextWaveNumber)
            configured = waveDefinition;
        if (configured != null && (nextWaveNumber == 4 || nextWaveNumber == 7))
        {
            WaveDefinition previous = balanceConfig.GetWaveDefinition(nextWaveNumber - 1);
            if (!configured.ValidateServiceDebut(previous, out string error))
            {
                Debug.LogError(error, configured);
                return null;
            }
        }
        return configured;
    }

    private void ScheduleSuddenRushIfDue(float deltaTime)
    {
        if (suddenRushScheduled || activeWaveDefinition == null || activeWaveDefinition.WaveNumber != 2
            || activeWaveDefinition.SuddenRushUnits <= 0
            || simulation == null || simulation.Elapsed + deltaTime < activeWaveDefinition.SuddenRushStartSeconds)
            return;

        if (!TryFindUnstaffedNeed(out ResortNeed rushNeed))
        {
            Debug.LogWarning($"Wave {activeWaveDefinition.WaveNumber} has a Sudden Rush but no unlocked unstaffed service with demand.", this);
            suddenRushScheduled = true;
            return;
        }

        suddenRushScheduled = simulation.AddSuddenRush(rushNeed, activeWaveDefinition.SuddenRushUnits,
            activeWaveDefinition.SuddenRushStartSeconds, activeWaveDefinition.SuddenRushDurationSeconds);
        if (suddenRushScheduled) OnSuddenRush?.Invoke(rushNeed);
    }

    private bool TryFindUnstaffedNeed(out ResortNeed need)
    {
        foreach (ResortNeed candidate in activeWaveNeeds)
        {
            BuildingStateRecord state = database.GetBuildingState(playerId, BuildingKeyFor(candidate));
            if (state != null && state.is_unlocked == 1 && state.workers_assigned == 0)
            {
                need = candidate;
                return true;
            }
        }
        need = default;
        return false;
    }

    public void PauseWave()
    {
        if (CurrentState != GuestWaveState.Active && CurrentState != GuestWaveState.Resolving) return;
        ChangeState(GuestWaveState.Paused);
        SaveCheckpoint();
    }

    public void ResumeWave()
    {
        if (CurrentState == GuestWaveState.Paused)
        {
            // Re-publish saved boost durations and effective rates for HUD listeners.
            simulation?.PublishPerformanceState();
            ChangeState(simulationFinished ? GuestWaveState.Resolving : GuestWaveState.Active);
        }
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
        {
            suspended = true;
            PauseWave();
        }
        else if (suspended)
        {
            suspended = false;
            skipResumeFrame = true;
            ResumeWave();
        }
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused) SaveCheckpoint();
    }

    private void OnApplicationQuit() => SaveCheckpoint();

    private void LateUpdate()
    {
        if (CurrentState != GuestWaveState.Paused && Time.unscaledTime >= nextCheckpointTime)
            SaveCheckpoint();
    }

    private WaveCheckpoint CaptureCheckpoint()
    {
        if (spawner == null) spawner = FindAnyObjectByType<GuestSpawner>();
        return new WaveCheckpoint
        {
            version = WaveCheckpoint.CurrentVersion, number = activeWaveDefinition.WaveNumber,
            token = activeWaveCompletionToken, startedAt = activeWaveStartedAtUnixSeconds,
            state = CurrentState, finished = simulationFinished, returnWait = returnWaitTimer,
            elapsed = Elapsed, arrivalsClosed = AreNeedArrivalsClosed, arrivalWindow = NeedArrivalWindow,
            serviceTime = balanceConfig.ServiceTime, rushScheduled = suddenRushScheduled, rushDismissed = RushDismissed,
            totalGuests = TotalGuests, arrived = GuestsArrived, left = GuestsLeft,
            services = simulation.CaptureNeeds(), group = spawner.Capture()
        };
    }

    private void SaveCheckpoint()
    {
        if (simulation == null || CurrentState == GuestWaveState.Completed || database == null) return;
        nextCheckpointTime = Time.unscaledTime + 2f;
        try
        {
            database.SaveWaveCheckpoint(playerId, CaptureCheckpoint());
        }
        catch (Exception error)
        {
            Debug.LogWarning("Wave checkpoint failed. Keeping the last successful save. " + error, this);
        }
    }

    private void RestoreCheckpoint(string payload)
    {
        WaveDefinition definition = ResolveNextWaveDefinition();
        WaveCheckpoint wave;
        var restored = new WaveSimulation(balanceConfig);
        try
        {
            wave = WaveCheckpoint.Read(payload, definition, balanceConfig);
            CollectActiveNeeds(definition);
            restored.Completed += StoreScore;
            restored.Restore(wave, definition, activeWaveNeeds);
            restored.Completed -= StoreScore;
            foreach (var service in wave.services)
            {
                var building = database.GetBuildingState(playerId, BuildingKeyFor(service.Need));
                if (service.Capacity != balanceConfig.CapacityForLevel(building.level))
                    throw new ArgumentException("Building capacity changed.");
                service.Staffed = building.workers_assigned > 0;
            }
            spawner = FindAnyObjectByType<GuestSpawner>();
            if (spawner == null) throw new InvalidOperationException("Missing guest spawner.");
        }
        catch (Exception error)
        {
            Debug.LogWarning("Cannot resume this checkpoint. The wave can be restarted. " + error.Message, this);
            return;
        }

        simulation = restored;
        ConnectSimulation();
        activeWaveDefinition = definition;
        activeWaveCompletionToken = wave.token;
        activeWaveStartedAtUnixSeconds = wave.startedAt;
        TotalGuests = wave.totalGuests;
        GuestsArrived = wave.arrived;
        GuestsLeft = wave.left;
        suddenRushScheduled = wave.rushScheduled;
        RushDismissed = wave.rushDismissed;
        returnWaitTimer = wave.returnWait;
        simulationFinished = wave.finished;
        nextDrainDiagnosticTime = WaveDuration;
        ChangeState(suspended ? GuestWaveState.Paused : wave.finished ? GuestWaveState.Resolving : GuestWaveState.Active);
        OnWaveStarted?.Invoke(TotalGuests);
        spawner.Restore(wave);
        OnGuestCountChanged?.Invoke(GuestsArrived, TotalGuests);
        simulation.PublishRestoredState();
        if (!RushDismissed && !wave.finished)
            foreach (var service in wave.services)
                if (simulation.IsRushQueueActive(service.Need)) OnRushNoticeRestored?.Invoke(service.Need);
    }

    private void OnDestroy()
    {
        database?.Dispose();
    }
}
