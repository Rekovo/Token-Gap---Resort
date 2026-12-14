using System;
using System.Collections.Generic;
using UnityEngine;

public enum WaveNeedStatus { Ok, Bottleneck, Recovering, Satisfied }

/// <summary>A read-only view of authoritative service demand for presentation.</summary>
public readonly struct WaveNeedSnapshot
{
    public ResortNeed Need { get; }
    public int Completed { get; }
    public int Total { get; }
    public int Generated => Total;
    public int Arrived { get; }
    public int Waiting { get; }
    public int Processing { get; }
    public WaveNeedStatus Status { get; }

    public WaveNeedSnapshot(ResortNeed need, int completed, int total, int arrived,
        int waiting, int processing, WaveNeedStatus status)
    {
        Need = need;
        Completed = completed;
        Total = total;
        Arrived = arrived;
        Waiting = waiting;
        Processing = processing;
        Status = status;
    }
}

/// <summary>Current effective service performance exposed to UI and other systems.</summary>
public readonly struct ServicePerformance
{
    public ResortNeed Need { get; }
    public bool Staffed { get; }
    public float Utilization { get; }
    public float ServiceRatePerSecond { get; }
    public bool EnergyBoosted { get; }
    public float BoostSecondsRemaining { get; }

    public ServicePerformance(ResortNeed need, bool staffed, float utilization,
        float serviceRatePerSecond, bool energyBoosted, float boostSecondsRemaining)
    {
        Need = need;
        Staffed = staffed;
        Utilization = utilization;
        ServiceRatePerSecond = serviceRatePerSecond;
        EnergyBoosted = energyBoosted;
        BoostSecondsRemaining = boostSecondsRemaining;
    }
}

public readonly struct WaveNeedPerformance
{
    public ResortNeed Need { get; }
    public int DemandTotal { get; }
    public int UnitsServed { get; }
    public float AverageContribution { get; }
    public float BottleneckSeconds { get; }

    public WaveNeedPerformance(ResortNeed need, int demandTotal, int unitsServed,
        float averageContribution, float bottleneckSeconds)
    {
        Need = need;
        DemandTotal = demandTotal;
        UnitsServed = unitsServed;
        AverageContribution = averageContribution;
        BottleneckSeconds = bottleneckSeconds;
    }
}

public sealed class WaveCompletionResult
{
    internal const int ReputationPerWave = 100;

    public int WaveNumber { get; }
    public string CompletionToken { get; }
    public float Satisfaction { get; }
    public int Rating { get; }
    public bool PerfectStay => Rating == 6;
    public int Coins { get; }
    public int Energy { get; }
    public int Reputation => ReputationPerWave;
    public int TotalNeedUnits { get; }
    public int CompletedNeedUnits { get; }
    public int VisualGuestCount { get; }
    public long StartedAtUnixSeconds { get; }
    public long CompletedAtUnixSeconds { get; }
    public IReadOnlyList<WaveNeedPerformance> Services { get; }
    public WaveNeedPerformance? MostSignificantBottleneck { get; }

    public WaveCompletionResult(int waveNumber, string completionToken, float satisfaction, int rating,
        int coins, int energy, int totalNeedUnits, int completedNeedUnits, int visualGuestCount,
        long startedAtUnixSeconds, long completedAtUnixSeconds, IReadOnlyList<WaveNeedPerformance> services)
    {
        WaveNumber = waveNumber;
        CompletionToken = completionToken;
        Satisfaction = satisfaction;
        Rating = rating;
        Coins = coins;
        Energy = energy;
        TotalNeedUnits = totalNeedUnits;
        CompletedNeedUnits = completedNeedUnits;
        VisualGuestCount = visualGuestCount;
        StartedAtUnixSeconds = startedAtUnixSeconds;
        CompletedAtUnixSeconds = completedAtUnixSeconds;
        Services = services == null ? Array.Empty<WaveNeedPerformance>()
            : new List<WaveNeedPerformance>(services).AsReadOnly();
        foreach (WaveNeedPerformance service in Services)
            if (service.BottleneckSeconds > 0f
                && (!MostSignificantBottleneck.HasValue
                    || service.BottleneckSeconds > MostSignificantBottleneck.Value.BottleneckSeconds))
                MostSignificantBottleneck = service;
    }
}

/// <summary>Processes wave demand independently for each service building.</summary>
public sealed class WaveSimulation
{
    [Serializable]
    internal sealed class ServicePlace
    {
        public bool Occupied;
        // Remaining base-efficiency service work. Keeping work, rather than a
        // percentage tied to the current speed, preserves progress on reassignment.
        public float RemainingWork;
    }

    [Serializable]
    internal sealed class NeedState
    {
        public ResortNeed Need;
        public int Total;
        public int BaseTotal;
        public int BaseArrived;
        public int Arrived;
        public int Served;
        public int RushTotal;
        public int RushArrived;
        public float RushStart;
        public float RushDuration;
        public int Capacity;
        public bool Staffed;
        public float BoostRemaining;
        public bool BoostUsed;
        public int Trend;
        [NonSerialized] public Queue<float> Queue = new Queue<float>();
        public float[] WaitingSince;
        public List<ServicePlace> ServicePlaces = new List<ServicePlace>();
        public List<float> WaitingTimeHistory = new List<float>();

        public NeedState ForSave()
        {
            var copy = (NeedState)MemberwiseClone();
            copy.WaitingSince = Queue.ToArray();
            return copy;
        }
        public float SatisfactionTotal;
        public float SatisfactionWeight;
        public int ScoredUnits;
        public int LastQueueCount;
        public float QueueGrowthSeconds;
        public float BottleneckSeconds;
        public WaveNeedStatus Status;

        public int Waiting => Queue.Count;
        public int InService
        {
            get
            {
                int occupied = 0;
                foreach (ServicePlace place in ServicePlaces)
                    if (place.Occupied) occupied++;
                return occupied;
            }
        }
        public int Outstanding => Waiting + InService;
    }

    private readonly WaveBalanceConfig config;
    private readonly List<NeedState> needs = new List<NeedState>();
    private float time;
    private bool arrivalClosed;
    private bool started;

    public event Action<ResortNeed, int, int> NeedProgressChanged;
    public event Action<WaveNeedSnapshot> NeedStateChanged;
    public event Action<ResortNeed, int> NeedArrived;
    public event Action<ResortNeed, WaveNeedStatus, int> NeedStatusChanged;
    public event Action<float> ArrivalProgressChanged;
    public event Action<float, int, int> Completed;
    public event Action<ServicePerformance> PerformanceChanged;
    public bool IsActive { get; private set; }
    public bool ArrivalsEnded => arrivalClosed;
    public float Elapsed => time;
    public IReadOnlyList<WaveNeedPerformance> FinalNeedResults { get; private set; } = Array.Empty<WaveNeedPerformance>();
    public int FinalTotalNeedUnits { get; private set; }
    public int FinalCompletedNeedUnits { get; private set; }

    /// <summary>Diagnostic state; queue counts exclude guests in service places.</summary>
    public string DrainStatus
    {
        get
        {
            var parts = new List<string>(needs.Count);
            foreach (NeedState state in needs)
            {
                var work = new List<string>(state.ServicePlaces.Count);
                foreach (ServicePlace place in state.ServicePlaces)
                    work.Add(place.Occupied ? place.RemainingWork.ToString("F2") : "empty");
                parts.Add($"{state.Need}: generated {state.Total}, arrived {state.Arrived}, waiting {state.Waiting}, processing {state.InService}, completed {state.Served}, outstanding {state.Outstanding}, places [{string.Join(",", work)}], rate {ServiceRate(state):F3}/s, staffed {state.Staffed}");
            }
            return string.Join("; ", parts);
        }
    }

    public WaveSimulation(WaveBalanceConfig balanceConfig)
    {
        config = balanceConfig ?? throw new ArgumentNullException(nameof(balanceConfig));
    }

    public int WaitingCount(ResortNeed need) => FindNeed(need)?.Waiting ?? 0;
    public int InServiceCount(ResortNeed need) => FindNeed(need)?.InService ?? 0;
    public int OutstandingCount(ResortNeed need) => FindNeed(need)?.Outstanding ?? 0;
    public int FilledCount(ResortNeed need) => FindNeed(need)?.Served ?? 0;

    internal NeedState[] CaptureNeeds() => needs.ConvertAll(state => state.ForSave()).ToArray();

    internal void Restore(WaveCheckpoint wave, WaveDefinition definition, ISet<ResortNeed> unlocked)
    {
        time = wave.elapsed;
        arrivalClosed = wave.arrivalsClosed;
        if (!(time >= 0f && time < 86400f) || arrivalClosed != (time >= config.NeedArrivalWindow)
            || wave.services.Length != unlocked.Count || unlocked.Count == 0)
            throw new ArgumentException("Invalid wave timer or service count.");

        bool hasRush = false;
        foreach (NeedState state in wave.services)
        {
            int units = Array.Find(definition.Demands, demand => demand.need == state.Need).units;
            state.Queue = new Queue<float>(state.WaitingSince);
            if (!unlocked.Contains(state.Need) || FindNeed(state.Need) != null || state.BaseTotal != units
                || state.BaseArrived < 0 || state.BaseArrived > units || state.RushTotal < 0
                || state.RushArrived < 0 || state.RushArrived > state.RushTotal
                || state.Total != units + state.RushTotal || state.Arrived != state.BaseArrived + state.RushArrived
                || state.Served < 0 || state.Served + state.Outstanding != state.Arrived
                || state.ScoredUnits != state.Served + state.InService || state.WaitingTimeHistory.Count != state.ScoredUnits
                || state.Capacity != state.ServicePlaces.Count || state.Capacity <= 0
                || !(state.BoostRemaining >= 0 && state.BoostRemaining <= config.EnergyBoostDuration)
                || (state.BoostRemaining > 0 && !state.BoostUsed)
                || !Enum.IsDefined(typeof(WaveNeedStatus), state.Status))
                throw new ArgumentException("Invalid saved service counters.");
            foreach (float arrival in state.Queue)
                if (!(arrival >= 0 && arrival <= time + 0.0001f)) throw new ArgumentException("Invalid queued arrival.");
            foreach (ServicePlace place in state.ServicePlaces)
                if (place.Occupied ? !(place.RemainingWork > 0 && place.RemainingWork <= config.ServiceTime)
                    : place.RemainingWork != 0) throw new ArgumentException("Invalid saved service work.");
            if (state.RushTotal > 0)
            {
                if (hasRush || wave.number != 2 || state.RushTotal != definition.SuddenRushUnits
                    || state.RushStart != definition.SuddenRushStartSeconds || state.RushDuration != definition.SuddenRushDurationSeconds)
                    throw new ArgumentException("Incompatible rush schedule.");
                hasRush = true;
            }
            needs.Add(state);
        }
        if ((hasRush && !wave.rushScheduled) || wave.finished != (arrivalClosed && AllNeedsDrained()))
            throw new ArgumentException("Inconsistent wave phase.");
        started = IsActive = true;
        // Rebuild final results before connecting gameplay listeners. No arrivals or rewards are replayed.
        if (wave.finished) Complete();
    }

    internal void PublishRestoredState()
    {
        ArrivalProgressChanged?.Invoke(Mathf.Clamp01(time / config.NeedArrivalWindow));
        foreach (NeedState state in needs)
        {
            Notify(state);
            NeedStatusChanged?.Invoke(state.Need, state.Status, state.Waiting);
        }
        PublishPerformanceState();
    }

    /// <summary>Read-only once-per-wave boost use for presentation after the timer expires.</summary>
    public bool HasUsedBoost(ResortNeed need) => FindNeed(need)?.BoostUsed ?? false;

    /// <summary>Copies current simulation values so a UI opened mid-wave can initialize immediately.</summary>
    public void GetNeedSnapshots(List<WaveNeedSnapshot> destination)
    {
        if (destination == null) throw new ArgumentNullException(nameof(destination));
        destination.Clear();
        foreach (NeedState state in needs)
            destination.Add(CreateSnapshot(state));
    }

    /// <summary>Copies service-place progress for display; -1 means free, 0 means newly occupied.</summary>
    public void GetServicePlaceProgress(ResortNeed need, List<float> destination)
    {
        if (destination == null) throw new ArgumentNullException(nameof(destination));
        destination.Clear();
        NeedState state = FindNeed(need);
        if (state == null) return;
        foreach (ServicePlace place in state.ServicePlaces)
            destination.Add(place.Occupied
                ? Mathf.Clamp01(1f - place.RemainingWork / config.ServiceTime) : -1f);
    }

    public bool TryGetServicePerformance(ResortNeed need, out ServicePerformance performance)
    {
        NeedState state = FindNeed(need);
        if (state == null)
        {
            performance = default;
            return false;
        }

        performance = CreatePerformance(state);
        return true;
    }

    public void PublishPerformanceState()
    {
        foreach (NeedState state in needs)
            PerformanceChanged?.Invoke(CreatePerformance(state));
    }

    /// <summary>Returns an immutable snapshot of completed waiting durations for final scoring.</summary>
    public IReadOnlyList<float> GetWaitingTimeHistory(ResortNeed need)
    {
        NeedState state = FindNeed(need);
        return state == null ? Array.Empty<float>() : state.WaitingTimeHistory.ToArray();
    }

    public void Start(WaveDefinition definition, ISet<ResortNeed> activeNeeds = null)
    {
        if (definition == null) throw new ArgumentNullException(nameof(definition));
        if (definition.Demands == null || definition.Demands.Length == 0)
            throw new ArgumentException("WaveDefinition must include at least one demand.", nameof(definition));

        needs.Clear();
        FinalNeedResults = Array.Empty<WaveNeedPerformance>();
        FinalTotalNeedUnits = 0;
        FinalCompletedNeedUnits = 0;
        foreach (NeedDemand demand in definition.Demands)
        {
            if (activeNeeds != null && !activeNeeds.Contains(demand.need)) continue;
            if (demand.units <= 0) continue;
            var state = new NeedState
            {
                Need = demand.need,
                Total = demand.units,
                BaseTotal = demand.units,
                Capacity = config.CapacityForLevel(1)
            };
            for (int i = 0; i < state.Capacity; i++) state.ServicePlaces.Add(new ServicePlace());
            needs.Add(state);
        }

        time = 0f;
        arrivalClosed = false;
        started = true;
        IsActive = needs.Count > 0;
        AddArrivals();
        DispatchAll();
        foreach (NeedState state in needs) Notify(state);
        if (!IsActive) Complete();
    }

    /// <summary>Schedules additional need units without changing the normal arrival curve.</summary>
    public bool AddSuddenRush(ResortNeed need, int units, float startSeconds, float durationSeconds)
    {
        NeedState state = FindNeed(need);
        if (!IsActive || state == null || units <= 0 || state.RushTotal > 0) return false;

        state.RushTotal = units;
        state.Total += units;
        state.RushStart = Mathf.Max(0f, startSeconds);
        state.RushDuration = Mathf.Max(0.1f, durationSeconds);
        Notify(state);
        return true;
    }

    public bool IsRushQueueActive(ResortNeed need)
    {
        NeedState state = FindNeed(need);
        return state != null && state.RushTotal > 0
            && (state.RushArrived < state.RushTotal || state.Waiting > 0 || state.InService > 0);
    }

    public bool SetBuilding(ResortNeed need, int level, bool staffed)
    {
        NeedState state = FindNeed(need);
        if (!IsActive || state == null) return false;

        int newCapacity = config.CapacityForLevel(level);
        // Do not remove occupied places when downgrading; callers may retry once
        // those guests have completed service.
        for (int i = newCapacity; i < state.ServicePlaces.Count; i++)
            if (state.ServicePlaces[i].Occupied) return false;

        bool workerArrived = !state.Staffed && staffed;
        state.Capacity = newCapacity;
        state.Staffed = staffed;
        while (state.ServicePlaces.Count < state.Capacity) state.ServicePlaces.Add(new ServicePlace());
        while (state.ServicePlaces.Count > state.Capacity) state.ServicePlaces.RemoveAt(state.ServicePlaces.Count - 1);
        Dispatch(state);
        if (workerArrived && state.Status == WaveNeedStatus.Bottleneck)
        {
            // A successful reassignment gives immediate recovery feedback, but
            // the actual waiting queue still determines whether recovery lasts.
            state.QueueGrowthSeconds = 0f;
            state.Trend = 0;
            state.LastQueueCount = state.Waiting;
            SetStatus(state, WaveNeedStatus.Recovering);
        }
        PerformanceChanged?.Invoke(CreatePerformance(state));
        Notify(state);
        return true;
    }

    public bool TryBoost(ResortNeed need, int energyAvailable)
    {
        NeedState state = FindNeed(need);
        if (!CanBoost(need, energyAvailable)) return false;
        state.BoostUsed = true;
        state.BoostRemaining = config.EnergyBoostDuration;
        PerformanceChanged?.Invoke(CreatePerformance(state));
        return true;
    }

    public bool CanBoost(ResortNeed need, int energyAvailable)
    {
        NeedState state = FindNeed(need);
        return IsActive && state != null && !state.BoostUsed && state.BoostRemaining <= 0f
            && energyAvailable >= config.EnergyCostPerBoost;
    }

    public void Tick(float deltaTime)
    {
        if (!IsActive || deltaTime <= 0f) return;

        float previousTime = time;
        time += deltaTime;

        foreach (NeedState state in needs)
        {
            bool wasBoosted = state.BoostRemaining > 0f;
            ProcessServices(state, deltaTime);
            state.BoostRemaining = Mathf.Max(0f, state.BoostRemaining - deltaTime);
            if (wasBoosted && state.BoostRemaining <= 0f)
                PerformanceChanged?.Invoke(CreatePerformance(state));
        }

        // Release every scheduled arrival crossed by this frame before draining
        // newly freed places. The queue retains each unit's scheduled arrival time.
        AddArrivals();
        foreach (NeedState state in needs)
        {
            CompleteServices(state);
            Dispatch(state);
        }

        if (!arrivalClosed && time >= config.NeedArrivalWindow)
        {
            arrivalClosed = true;
            ArrivalProgressChanged?.Invoke(1f);
        }
        else if (!arrivalClosed)
            ArrivalProgressChanged?.Invoke(Mathf.Clamp01(time / config.NeedArrivalWindow));

        // Evaluate terminal need states after closing arrivals, including when
        // the final active service finishes on the arrival boundary itself.
        foreach (NeedState state in needs) UpdateStatus(state, time - previousTime);
        if (arrivalClosed && AllNeedsDrained()) Complete();
        foreach (NeedState state in needs) Notify(state);
    }

    private void ProcessServices(NeedState state, float deltaTime)
    {
        float boostedSeconds = Mathf.Min(deltaTime, state.BoostRemaining);
        float normalSeconds = deltaTime - boostedSeconds;
        float utilization = config.UtilizationFor(state.Staffed);
        float boostedRate = utilization * BoostMultiplier();
        float normalRate = utilization;

        foreach (ServicePlace place in state.ServicePlaces)
        {
            if (!place.Occupied) continue;
            place.RemainingWork -= boostedRate * boostedSeconds + normalRate * normalSeconds;
        }
    }

    private float BoostMultiplier() => config.EnergyBoostMultiplier;
    private ServicePerformance CreatePerformance(NeedState state)
    {
        float utilization = config.UtilizationFor(state.Staffed);
        float rate = utilization * (state.BoostRemaining > 0f ? BoostMultiplier() : 1f) / config.ServiceTime;
        return new ServicePerformance(state.Need, state.Staffed, utilization, rate,
            state.BoostRemaining > 0f, state.BoostRemaining);
    }

    private float ServiceRate(NeedState state) => CreatePerformance(state).ServiceRatePerSecond;

    private void AddArrivals()
    {
        foreach (NeedState state in needs)
        {
            while (state.BaseArrived < state.BaseTotal)
            {
                float arrivalTime = config.NeedArrivalWindow * (state.BaseArrived + 1) / state.BaseTotal;
                if (arrivalTime > time + 0.0001f) break;
                ReleaseNeedUnit(state, arrivalTime);
                state.BaseArrived++;
            }

            while (state.RushArrived < state.RushTotal)
            {
                float arrivalTime = state.RushStart + state.RushDuration * (state.RushArrived + 1) / state.RushTotal;
                if (arrivalTime > time + 0.0001f) break;
                ReleaseNeedUnit(state, arrivalTime);
                state.RushArrived++;
            }
        }
    }

    private void ReleaseNeedUnit(NeedState state, float arrivalTime)
    {
        int unitIndex = state.Arrived;
        state.Queue.Enqueue(arrivalTime);
        state.Arrived++;
        NeedArrived?.Invoke(state.Need, unitIndex);
    }

    private void CompleteServices(NeedState state)
    {
        foreach (ServicePlace place in state.ServicePlaces)
        {
            if (!place.Occupied || place.RemainingWork > 0f) continue;
            place.Occupied = false;
            place.RemainingWork = 0f;
            state.Served++;
        }
    }

    private bool AllNeedsDrained()
    {
        foreach (NeedState state in needs)
            if (state.Arrived < state.Total || state.Waiting != 0 || state.InService != 0 || state.Served != state.Total)
                return false;
        return true;
    }

    private void DispatchAll() { foreach (NeedState state in needs) Dispatch(state); }

    private void Dispatch(NeedState state)
    {
        foreach (ServicePlace place in state.ServicePlaces)
        {
            if (state.Queue.Count == 0) break;
            if (place.Occupied) continue;

            float arrivedAt = state.Queue.Dequeue();
            float wait = Mathf.Max(0f, time - arrivedAt);
            state.WaitingTimeHistory.Add(wait);
            float contribution = wait <= config.PatienceGrace ? 1f
                : wait >= config.PatienceFloorAfter ? config.UnitFloor
                : Mathf.Lerp(1f, config.UnitFloor,
                    (wait - config.PatienceGrace) / (config.PatienceFloorAfter - config.PatienceGrace));
            float weight = state.Need == ResortNeed.OceanView ? config.OceanViewSatisfactionWeight : 1f;
            state.SatisfactionTotal += Mathf.Max(config.UnitFloor, contribution) * weight;
            state.SatisfactionWeight += weight;
            state.ScoredUnits++;
            place.Occupied = true;
            place.RemainingWork = config.ServiceTime;
        }
    }

    private void UpdateStatus(NeedState state, float deltaTime)
    {
        if (state.Status == WaveNeedStatus.Bottleneck)
            state.BottleneckSeconds += deltaTime;
        int queueCount = state.Waiting;
        if (queueCount > state.LastQueueCount) state.Trend = 1;
        else if (queueCount < state.LastQueueCount) state.Trend = -1;
        state.LastQueueCount = queueCount;

        WaveNeedStatus next = state.Status;
        if (arrivalClosed && queueCount == 0 && state.InService == 0 && state.Served == state.Total)
        {
            next = WaveNeedStatus.Satisfied;
            state.QueueGrowthSeconds = 0f;
        }
        else if (queueCount <= config.BottleneckThreshold)
        {
            next = WaveNeedStatus.Ok;
            state.QueueGrowthSeconds = 0f;
            state.Trend = 0;
        }
        else if (state.Trend > 0)
        {
            state.QueueGrowthSeconds += deltaTime;
            if (state.QueueGrowthSeconds >= config.BottleneckHysteresisSeconds)
                next = WaveNeedStatus.Bottleneck;
        }
        else if (state.Trend < 0)
        {
            state.QueueGrowthSeconds = 0f;
            if (state.Status == WaveNeedStatus.Bottleneck || state.Status == WaveNeedStatus.Recovering)
                next = WaveNeedStatus.Recovering;
        }

        SetStatus(state, next);
    }

    private void SetStatus(NeedState state, WaveNeedStatus next)
    {
        if (next == state.Status) return;
        state.Status = next;
        NeedStatusChanged?.Invoke(state.Need, next, state.Waiting);
    }

    private NeedState FindNeed(ResortNeed need) => needs.Find(n => n.Need == need);
    private WaveNeedSnapshot CreateSnapshot(NeedState state) => new WaveNeedSnapshot(
        state.Need, state.Served, state.Total, state.Arrived, state.Waiting, state.InService, state.Status);

    private void Notify(NeedState state)
    {
        NeedProgressChanged?.Invoke(state.Need, state.Served, state.Total);
        NeedStateChanged?.Invoke(CreateSnapshot(state));
    }

    private void Complete()
    {
        if (!started || !IsActive) return;
        IsActive = false;
        float weight = 0f, score = 0f;
        int total = 0;
        int completed = 0;
        var serviceResults = new List<WaveNeedPerformance>(needs.Count);
        foreach (NeedState state in needs)
        {
            float needWeight = state.Need == ResortNeed.OceanView ? config.OceanViewSatisfactionWeight : 1f;
            int unscoredUnits = Mathf.Max(0, state.Total - state.ScoredUnits);
            score += state.SatisfactionTotal + unscoredUnits * config.UnitFloor * needWeight;
            weight += state.SatisfactionWeight + unscoredUnits * needWeight;
            total += state.Total;
            completed += state.Served;
            serviceResults.Add(new WaveNeedPerformance(state.Need, state.Total, state.Served,
                state.SatisfactionWeight > 0f ? state.SatisfactionTotal / state.SatisfactionWeight : 0f,
                state.BottleneckSeconds));
        }
        float satisfaction = Mathf.Max(config.WaveFloor, weight > 0f ? score / weight : config.WaveFloor);
        int rating = 1;
        for (int i = 0; i < 6; i++) if (satisfaction >= config.RatingThreshold(i)) rating = i + 1;
        float multiplier = config.CoinsRatingMultiplier(rating - 1);
        float rewardAmount = total * (float)config.CoinsPerUnit * multiplier;
        if (config.CoinsPerUnit < 0 || float.IsNaN(multiplier) || float.IsInfinity(multiplier)
            || multiplier < 0f || float.IsNaN(rewardAmount) || float.IsInfinity(rewardAmount)
            || rewardAmount < 0f || rewardAmount > int.MaxValue)
            throw new InvalidOperationException("Wave Coin reward configuration is invalid.");
        int coins = Mathf.RoundToInt(rewardAmount);
        FinalNeedResults = serviceResults.AsReadOnly();
        FinalTotalNeedUnits = total;
        FinalCompletedNeedUnits = completed;
        Completed?.Invoke(satisfaction, rating, coins);
    }
}
