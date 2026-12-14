using System;
using System.Collections.Generic;
using UnityEngine;

// A single frame of simulation and presentation. All durations use game time.
[Serializable]
internal sealed class WaveCheckpoint
{
    public const int CurrentVersion = 1;
    public int version, number, totalGuests, arrived, left;
    public string token;
    public long startedAt;
    public GuestWaveState state;
    public float elapsed, arrivalWindow, serviceTime, returnWait;
    public bool arrivalsClosed, finished, rushScheduled, rushDismissed;
    public WaveSimulation.NeedState[] services;
    public GuestSpawner.SavedGroup group;

    internal static WaveCheckpoint Read(string payload, WaveDefinition definition, WaveBalanceConfig config)
    {
        if (payload.Length <= 32 || payload.Length > 2000000)
            throw new ArgumentException("Invalid checkpoint size.");
        string json = payload.Substring(32);
        if (Hash128.Compute(json).ToString() != payload.Substring(0, 32))
            throw new ArgumentException("Checkpoint integrity check failed.");
        var wave = JsonUtility.FromJson<WaveCheckpoint>(json);
        if (wave.version != CurrentVersion || wave.number != definition.WaveNumber
            || wave.arrivalWindow != config.NeedArrivalWindow || wave.serviceTime != config.ServiceTime
            || !Guid.TryParseExact(wave.token, "N", out _) || wave.startedAt <= 0
            || wave.state != GuestWaveState.Paused && wave.state != (wave.finished ? GuestWaveState.Resolving : GuestWaveState.Active)
            || !(wave.returnWait >= 0 && wave.returnWait < 86400)
            || wave.totalGuests <= 0 || wave.totalGuests > 1000
            || wave.arrived < 0 || wave.arrived > wave.totalGuests || wave.left < 0 || wave.left > wave.totalGuests
            || wave.group.guests.Length > wave.totalGuests || wave.group.nextRecipient < 0
            || wave.group.nextRecipient >= wave.totalGuests || !(wave.group.countdown >= 0 && wave.group.countdown < 60))
            throw new ArgumentException("Incompatible wave checkpoint.");
        var visits = new HashSet<(ResortNeed, int)>();
        void CheckVisit(ResortNeed need, int index)
        {
            var service = Array.Find(wave.services, item => item.Need == need);
            if (service == null || index < 0 || index >= service.Arrived || !visits.Add((need, index)))
                throw new ArgumentException("Unknown or duplicate guest visit.");
        }
        foreach (var pending in wave.group.pending) CheckVisit(pending.Need, pending.UnitIndex);
        foreach (var guest in wave.group.guests)
        {
            if (guest.queued == null || guest.hasVisit && guest.visit == null
                || guest.waiting && !guest.hasVisit || !(guest.position.sqrMagnitude < 1e10f)
                || wave.finished != (guest.returning || guest.returned))
                throw new ArgumentException("Invalid guest state.");
            if (guest.hasVisit) CheckVisit(guest.visit.Need, guest.visit.UnitIndex);
            foreach (var visit in guest.queued) CheckVisit(visit.Need, visit.UnitIndex);
        }
        return wave;
    }
}
