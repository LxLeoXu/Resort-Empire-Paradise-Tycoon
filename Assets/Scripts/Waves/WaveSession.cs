using System;
using System.Collections.Generic;
using UnityEngine;

public enum WaveState { Waiting, Running, Result }

public readonly struct WaveNeed
{
    public int Id { get; }
    public int WaveNumber { get; }
    public NeedType Type { get; }
    public double ArrivalTime { get; }

    // SCRUM-474: VIP host
    public bool IsVip { get; }

    public WaveNeed(
        int id,
        int waveNumber,
        NeedType type,
        double arrivalTime,
        bool isVip = false)
    {
        Id = id;
        WaveNumber = waveNumber;
        Type = type;
        ArrivalTime = arrivalTime;
        IsVip = isVip;
    }
}

public sealed partial class WaveSession
{
    private static readonly NeedType[] Types =
        { NeedType.Rooms, NeedType.Drinks, NeedType.Food, NeedType.Relax, NeedType.OceanView };
    private readonly WaveCatalog catalog;
    private readonly List<NeedType> arrivals = new();
    private readonly Dictionary<int, WaveNeed> pending = new();
    private readonly HashSet<int> inService = new();
    private readonly HashSet<int> inTransit = new();
    // A slot is one scheduled need. Guest IDs are stable even if a rush inserts slots.
    private readonly List<int> guestOwners = new();
    private readonly Dictionary<NeedType, int> scheduledByType = new();
    private readonly Dictionary<int, int> previousNeed = new();
    private readonly Dictionary<int, int> nextNeed = new();
    private int visitorsWithoutNeeds;
    public int VisitorsArrived => visitorsArrived;
    private int visitorsArrived;
    private int nextId;
    private bool endingArrivals;
    private bool guestReturnPending;

    public WaveState State { get; private set; } = WaveState.Waiting;
    public int WaveNumber { get; private set; }
    public int NextWaveNumber => WaveNumber + 1;
    public bool CanStartWave => State != WaveState.Running && WaveNumber < catalog.Count;
    public double ArrivalDuration { get; private set; }
    public double Elapsed { get; private set; }
    public bool ArrivalsEnded { get; private set; }
    public int EmittedCount { get; private set; }
    public int PendingCount => pending.Count;
    public int QueuedCount => pending.Count - inService.Count - inTransit.Count;
    public int InTransitCount => inTransit.Count;
    public int InServiceCount => inService.Count;
    public int ServedCount { get; private set; }
    // SCRUM-474: Pocet uspesne obsluzenych VIP hosti
public int VipServedCount { get; private set; }

    // Docasne pravidlo pre testovanie: kazdy piaty host je VIP
    public int VipEveryNthGuest { get; set; } = 5;
    public int ScheduledCount => arrivals.Count;
    public int ScheduledFor(NeedType type) => scheduledByType.TryGetValue(type, out int count) ? count : 0;
    public int GuestTotal { get; private set; }
    public int GuestsServed { get; private set; }
    public event Action<int> VisitorArrived;

    private int FirstNeedId => nextId - EmittedCount + 1;
    public int GuestForNeed(int id)
    {
        int slot = id - FirstNeedId;
        return slot >= 0 && slot < EmittedCount ? guestOwners[slot] : 0;
    }
    public bool IsFirstNeed(int id) => !previousNeed.ContainsKey(id);
    public bool IsCurrentNeed(int id) =>
        !previousNeed.TryGetValue(id, out int previous) || !pending.ContainsKey(previous);

    public NeedType FollowingNeed(int id) => nextNeed.TryGetValue(id, out int next)
        ? arrivals[next - FirstNeedId] : NeedType.None;

    private void PlanGuests()
    {
        guestOwners.Clear();
        GuestTotal = Math.Max(1, CurrentWave.guests);
        GuestsServed = visitorsArrived = 0;
        visitorsWithoutNeeds = Math.Max(0, GuestTotal - arrivals.Count);
        int assigned = Math.Min(GuestTotal, arrivals.Count);
        // Consecutive slots form balanced itineraries. First visits span the entire wave.
        for (int i = 0; i < arrivals.Count; i++)
            guestOwners.Add(1 + (int)((long)i * assigned / arrivals.Count));
        LinkVisits();
    }

    private void LinkVisits()
    {
        scheduledByType.Clear();
        previousNeed.Clear();
        nextNeed.Clear();
        var last = new Dictionary<int, int>();
        for (int i = 0; i < guestOwners.Count; i++)
        {
            var type = arrivals[i];
            scheduledByType[type] = ScheduledFor(type) + 1;
            int id = FirstNeedId + i;
            int owner = guestOwners[i];
            if (last.TryGetValue(owner, out int previous))
            {
                previousNeed[id] = previous;
                nextNeed[previous] = id;
            }
            last[owner] = id;
        }
    }

    public bool HoldArrivalsOpen { get; set; }
    public IEnumerable<WaveNeed> PendingNeeds => pending.Values;
    public WaveDefinition CurrentWave { get; private set; }

    public event Action<WaveNeed> NeedServed;
    // SCRUM-474: Uspesne obsluzenie VIP potreby
    public event Action<WaveNeed> VipNeedServed;
    public event Action StateChanged;
    public event Action<int> WaveStarted;
    public event Action<WaveNeed> NeedArrived;
    public event Action<int> ArrivalEnded;
    public event Action<int> WaveEnded;

    public WaveSession(WaveCatalog catalog)
    {
        this.catalog = catalog != null ? catalog : throw new ArgumentNullException(nameof(catalog));
    }

    public void SetWaveIndex(int index)
    {
        if (State == WaveState.Running) return;
        if (index >= 0 && index < catalog.Count)
        {
            WaveNumber = index;
            State = WaveState.Waiting;
        }
    }

    // 1. Verzia s 2 parametrami pre spätnú kompatibilitu
    public bool StartWave(double duration, ICollection<NeedType> allowedNeeds = null)
    {
        return StartWave(duration, allowedNeeds, null);
    }

    // 2. Verzia s 3 parametrami pre adaptívny mäkký debut
    public bool StartWave(double duration, ICollection<NeedType> allowedNeeds, WaveDefinition waveOverride)
    {
        if (!CanStartWave) return false;
        if (double.IsNaN(duration) || double.IsInfinity(duration) || duration <= 0)
            throw new ArgumentOutOfRangeException(nameof(duration));

        CurrentWave = waveOverride ?? catalog.GetWave(WaveNumber);

        BuildSchedule(CurrentWave, allowedNeeds);
        WaveNumber++;
        ArrivalDuration = duration;
        Elapsed = 0;
        EmittedCount = 0;
        PlanGuests();
        ArrivalsEnded = false;
        pending.Clear();
        inService.Clear();
        inTransit.Clear();
        ServedCount = 0;
        ResetQueueWaitStatistics();
        bottlenecks.Clear();
        VipServedCount = 0;
        servedByType.Clear();
        guestReturnPending = false;
        State = WaveState.Running;
        StateChanged?.Invoke();
        WaveStarted?.Invoke(WaveNumber);
        return true;
    }

    private void BuildSchedule(WaveDefinition wave, ICollection<NeedType> allowedNeeds)
    {
        arrivals.Clear();
        var emitted = new int[Types.Length];
        var counts = new int[Types.Length];
        int activeTotalNeeds = 0;

        for (int i = 0; i < Types.Length; i++)
        {
            NeedType type = Types[i];
            int catalogCount = wave.GetCount(type);
            bool isAllowed = allowedNeeds == null || allowedNeeds.Contains(type);

            if (!isAllowed && catalogCount > 0)
            {
                counts[i] = 0;
            }
            else
            {
                counts[i] = catalogCount;
            }

            activeTotalNeeds += counts[i];
        }

        if (activeTotalNeeds == 0) return;

        for (int slot = 0; slot < activeTotalNeeds; slot++)
        {
            int best = -1;
            double bestDeficit = double.NegativeInfinity;
            for (int i = 0; i < Types.Length; i++)
            {
                if (emitted[i] >= counts[i]) continue;
                double deficit = (slot + 1.0) * counts[i] / activeTotalNeeds - emitted[i];
                if (deficit > bestDeficit) { best = i; bestDeficit = deficit; }
            }

            if (best >= 0)
            {
                arrivals.Add(Types[best]);
                emitted[best]++;
            }
        }
    }

    public void Tick(double deltaTime)
    {
        if (double.IsNaN(deltaTime) || double.IsInfinity(deltaTime) || deltaTime < 0)
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        if (State != WaveState.Running || ArrivalsEnded) return;

        Elapsed = Math.Min(ArrivalDuration, Elapsed + deltaTime);

        // Filtering unavailable buildings may leave some visitors without a service.
        // They still visit the pier, but never generate synthetic needs or rewards.
        while (visitorsArrived < visitorsWithoutNeeds &&
               (visitorsArrived + 0.5) * ArrivalDuration / visitorsWithoutNeeds <= Elapsed)
        {
            GuestsServed++;
            visitorsArrived++;
            VisitorArrived?.Invoke(-visitorsArrived);
        }

        if (arrivals.Count == 0 && Elapsed >= ArrivalDuration && !HoldArrivalsOpen)
        {
            ArrivalsEnded = true;
            endingArrivals = true;
            try { ArrivalEnded?.Invoke(WaveNumber); }
            finally { endingArrivals = false; }
            TryFinishWave();
            return;
        }

        while (EmittedCount < arrivals.Count)
        {
            double due = (EmittedCount + 0.5) * ArrivalDuration / arrivals.Count;
            if (due > Elapsed) break;
// SCRUM-474: VIP identifikacia pri prichode hosta
int arrivalIndex = EmittedCount++;

bool isVip = VipEveryNthGuest > 0 &&
    (arrivalIndex + 1) % VipEveryNthGuest == 0;

var need = new WaveNeed(
    ++nextId,
    WaveNumber,
    arrivals[arrivalIndex],
    due,
    isVip
);

pending.Add(need.Id, need);
NeedArrived?.Invoke(need);
        }

        if (Elapsed >= ArrivalDuration && !HoldArrivalsOpen)
        {
            ArrivalsEnded = true;
            endingArrivals = true;
            try { ArrivalEnded?.Invoke(WaveNumber); }
            finally { endingArrivals = false; }
            TryFinishWave();
        }
    }

    public bool BeginService(int id)
    {
        return State == WaveState.Running && pending.ContainsKey(id) && IsCurrentNeed(id) && !inTransit.Contains(id) && inService.Add(id);
    }

    public bool MarkInTransit(int id) => State == WaveState.Running && pending.ContainsKey(id)
        && !inService.Contains(id) && inTransit.Add(id);

    public bool JoinQueue(int id) => State == WaveState.Running && IsCurrentNeed(id) && inTransit.Remove(id);

    /// <summary>SCRUM-22: sudden rush. `count` extra needs of one type arrive right now, on top of the schedule.
    /// They are inserted into the schedule so saving, S2 totals and the wave end all stay consistent.</summary>
    public int EmitRush(NeedType type, int count)
    {
        if (State != WaveState.Running || ArrivalsEnded || count <= 0 || type == NeedType.None) return 0;
        // Insert both lists before notifying listeners. A rush can split an itinerary.
        int lastOwner = 0;
        foreach (int owner in guestOwners) lastOwner = Math.Max(lastOwner, owner);
        GuestTotal += count;
        for (int i = 0; i < count; i++)
        {
            arrivals.Insert(EmittedCount + i, type);
            guestOwners.Insert(EmittedCount + i, ++lastOwner);
        }
        LinkVisits();
        for (int i = 0; i < count; i++)
        {
            var need = new WaveNeed(++nextId, WaveNumber, arrivals[EmittedCount++], Elapsed);
            pending.Add(need.Id, need);
            NeedArrived?.Invoke(need);
        }
        return count;
    }

    public int GetQueueCount(NeedType type)
    {
        int count = 0;
        foreach (var need in pending.Values)
            if (need.Type == type && !inTransit.Contains(need.Id) && !inService.Contains(need.Id)) count++;
        return count;
    }

public bool ResolveNeed(int id)
{
    if (State == WaveState.Running && inService.Remove(id))
    {
        if (pending.TryGetValue(id, out var need))
        {
            pending.Remove(id);

            ServedCount++;
            if (!nextNeed.ContainsKey(id)) GuestsServed++;

            servedByType.TryGetValue(
                need.Type,
                out int served
            );

            servedByType[need.Type] = served + 1;

            // Povodna udalost obsluhy
            NeedServed?.Invoke(need);

            // SCRUM-474: VIP odmena
            if (need.IsVip)
            {
                VipServedCount++;

                Debug.Log(
                    $"[VIP] Host {need.Id} obsluzeny. " +
                    $"VIP odmeny v tejto vlne: {VipServedCount}"
                );

                // Ak si uz pridal udalost VipNeedServed,
                // ponechaj jej vyvolanie tu.
            }

            TryFinishWave();
            return true;
        }
    }

    return false;
}

    public void SetGuestReturnPending(bool value)
    {
        guestReturnPending = value;
        if (!value) TryFinishWave();
    }

    private void TryFinishWave()
    {
        if (State != WaveState.Running || !ArrivalsEnded || endingArrivals || guestReturnPending || pending.Count != 0) return;
        State = WaveState.Result;
        int completedWave = WaveNumber;
        RecommendationReady?.Invoke(GetRecommendedNeed());
        WaveEnded?.Invoke(completedWave);
        StateChanged?.Invoke();
    }

    public WaveDefinition GetCurrentWaveDefinition()
    {
        if (CurrentWave != null) return CurrentWave;
        int index = Math.Clamp(WaveNumber - 1, 0, catalog.Count - 1);
        return catalog.GetWave(index);
    }
}
