using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class WaveSession
{
    private readonly Dictionary<NeedType, int> servedByType = new();
    public event Action StateRestored;
    public int GetServedCount(NeedType need) => servedByType.TryGetValue(need, out int count) ? count : 0;
    public bool TryGetNeed(int id, out WaveNeed need) => pending.TryGetValue(id, out need);

    public WaveSave CaptureState()
    {
        var data = new WaveSave
        {
            state = State,
            number = WaveNumber,
            nextId = nextId,
            emitted = EmittedCount,
            served = ServedCount,
            vipServed = VipServedCount,
            vipEveryNthGuest = VipEveryNthGuest,
            hasVipState = true,
            duration = ArrivalDuration,
            elapsed = Elapsed,
            arrivalsEnded = ArrivalsEnded,
            holdArrivals = HoldArrivalsOpen,
            guestReturnPending = guestReturnPending,
            definition = CurrentWave,
            guestOwners = new List<int>(guestOwners),
            visitorsWithoutNeeds = visitorsWithoutNeeds,
            visitorsArrived = visitorsArrived,
            arrivals = new List<NeedType>(arrivals),
            inService = new List<int>(inService),
            inTransit = new List<int>(inTransit)
        };
        foreach (var need in pending.Values) data.pending.Add(new NeedSave(need));
        foreach (var entry in servedByType) data.servedByType.Add(new CountSave { type = entry.Key, count = entry.Value });
        data.queueWaits = CaptureQueueWaitStatistics();
        data.bottlenecks = CaptureBottlenecks();
        return data;
    }

    public void RestoreState(WaveSave data)
    {
        if (data.number > catalog.Count) throw new InvalidOperationException("Saved wave is not in the catalog.");
        State = data.state; WaveNumber = data.number; nextId = data.nextId; EmittedCount = data.emitted;
        VipServedCount = data.vipServed;
        VipEveryNthGuest = data.hasVipState ? System.Math.Max(0, data.vipEveryNthGuest) : 0;
        ServedCount = data.served; ArrivalDuration = data.duration; Elapsed = data.elapsed; ArrivalsEnded = data.arrivalsEnded;
        HoldArrivalsOpen = data.holdArrivals; guestReturnPending = data.guestReturnPending; CurrentWave = data.definition;
        arrivals.Clear(); arrivals.AddRange(data.arrivals);
        pending.Clear(); foreach (var need in data.pending) pending.Add(need.id, need.ToNeed());
        guestOwners.Clear();
        if (data.guestOwners == null || data.guestOwners.Count == 0)
        {
            for (int i = 0; i < arrivals.Count; i++) guestOwners.Add(FirstNeedId + i);
        }
        else guestOwners.AddRange(data.guestOwners);
        visitorsWithoutNeeds = data.visitorsWithoutNeeds;
        visitorsArrived = data.visitorsArrived;
        GuestTotal = new HashSet<int>(guestOwners).Count + visitorsWithoutNeeds;
        LinkVisits();
        GuestsServed = visitorsArrived;
        for (int i = 0; i < EmittedCount; i++)
        {
            int id = FirstNeedId + i;
            if (!pending.ContainsKey(id) && !nextNeed.ContainsKey(id)) GuestsServed++;
        }
        inService.Clear(); foreach (int id in data.inService) inService.Add(id);
        inTransit.Clear(); foreach (int id in data.inTransit) inTransit.Add(id);
        servedByType.Clear(); foreach (var count in data.servedByType) servedByType.Add(count.type, count.count);
        endingArrivals = false;
        RestoreQueueWaitStatistics(data.queueWaits);
        RestoreBottlenecks(data.bottlenecks);
    }

    public void NotifyStateRestored() { StateChanged?.Invoke(); StateRestored?.Invoke(); }
}

public sealed partial class WaveManager
{
    public void CaptureProgress(GameState data)
    {
        data.wave = Session.CaptureState(); data.relaxDebuted = hasRelaxDebuted;
        data.oceanViewDebuted = hasOceanViewDebuted; data.lastExecutedWave = lastExecutedWave;
    }

    public void RestoreProgress(GameState data, bool restoreWave = true)
    {
        useTestWave = false; hasRelaxDebuted = data.relaxDebuted; hasOceanViewDebuted = data.oceanViewDebuted;
        lastExecutedWave = data.lastExecutedWave;
        if (restoreWave) Session.RestoreState(data.wave);
    }

    public void StartFreshProgress()
    {
        useTestWave = false; hasRelaxDebuted = hasOceanViewDebuted = false; lastExecutedWave = null;
        Session.RestoreState(new WaveSave());
    }

    public void RestartSavedWave(WaveSave saved)
    {
        int number = Mathf.Clamp(saved.number, 1, catalog.Count);
        Session.RestoreState(new WaveSave { number = number - 1 });
        var definition = saved.definition;
        if (definition == null || definition.guests < 1 || definition.rooms < 0 || definition.drinks < 0 ||
            definition.food < 0 || definition.relax < 0 || definition.oceanView < 0 || definition.TotalNeeds < 1 || definition.TotalNeeds > 10000)
            definition = catalog.GetWave(number - 1);
        float cfgDuration = GameBalanceConfig.Instance != null ? GameBalanceConfig.Instance.waveArrivalDurationS : arrivalDuration;
        double duration = saved.duration > 0 && !double.IsNaN(saved.duration) && !double.IsInfinity(saved.duration)
            ? saved.duration : cfgDuration;
        lastExecutedWave = definition;
        Session.StartWave(duration, GetBuiltBuildingNeeds(), definition);
    }

    public void RestoreIdleProgress(WaveSave saved)
    {
        Session.RestoreState(new WaveSave
        {
            number = Mathf.Clamp(saved.number, 0, catalog.Count),
            state = saved.state == WaveState.Result ? WaveState.Result : WaveState.Waiting
        });
    }
}

public partial class ResourceManager
{
    public List<ResourceSave> CaptureResources()
    {
        var data = new List<ResourceSave>();
        foreach (ResourceType type in Enum.GetValues(typeof(ResourceType)))
            data.Add(new ResourceSave { type = type, amount = GetResource(type) });
        return data;
    }

    public void RestoreResources(List<ResourceSave> data)
    {
        resources.Clear();
        foreach (var r in data)
        {
            resources[r.type] = r.amount;
            OnResourceChanged?.Invoke(r.type, r.amount);
        }
    }
}

public sealed partial class BuildingService
{
    public BuildingSave CaptureState(string id)
    {
        var data = new BuildingSave { id = id, need = Need, level = info.currentLevel, hasManager = HasManager };
        foreach (var entry in queue) data.queue.Add(new QueueSave { id = entry.need.Id, waited = Mathf.Max(0, Time.time - entry.queuedAt) });
        foreach (var need in approaching) data.approaching.Add(need.Id);
        for (int i = 0; i < seats.Length; i++)
            if (seats[i].Occupied) data.seats.Add(new SeatSave { index = i, id = seats[i].Need.Id, progress = seats[i].Progress });
        var boost = GetComponent<SpeedBoostEffect>();
        if (boost != null) data.boost = boost.CaptureState();
        data.boostUsed = boostUsedThisWave;
        return data;
    }

    public void RestoreState(BuildingSave data)
    {
        EnsureSeats(); queue.Clear(); approaching.Clear();
        foreach (var seat in seats) { seat.Occupied = false; seat.Progress = 0; }
        foreach (var entry in data.queue)
        {
            if (!session.TryGetNeed(entry.id, out var need)) throw new InvalidOperationException("Queued need is missing.");
            queue.Enqueue((need, Time.time - entry.waited));
        }
        foreach (int id in data.approaching)
        {
            if (!session.TryGetNeed(id, out var need)) throw new InvalidOperationException("Incoming need is missing.");
            approaching.Add(need);
        }
        foreach (var saved in data.seats)
        {
            if (saved.index >= Seats || !session.TryGetNeed(saved.id, out var need)) throw new InvalidOperationException("Saved seat is unavailable.");
            seats[saved.index].Occupied = true; seats[saved.index].Need = need; seats[saved.index].Progress = saved.progress;
        }
        boostUsedThisWave = data.boostUsed;
        if (data.boost != null) GetComponent<SpeedBoostEffect>()?.RestoreState(data.boost);
        Changed?.Invoke();
    }
}

public partial class BuildingSpot
{
    private int builtPrefabIndex = -1;
    public GameObject SpawnedBuilding => spawnedBuilding;
    public int BuiltPrefabIndex => builtPrefabIndex;

    public GameObject RestoreBuilding(int index)
    {
        if (spawnedBuilding != null) return spawnedBuilding;
        if (index < 0 || index >= buildingPrefabs.Count || buildingPrefabs[index] == null)
            throw new InvalidOperationException("Saved building prefab is unavailable.");
        spawnedBuilding = Instantiate(buildingPrefabs[index], transform.position, Quaternion.identity);
        builtPrefabIndex = index; isOccupied = true; gameObject.SetActive(false);
        return spawnedBuilding;
    }

    public void ResetRestoredBuilding()
    {
        if (spawnedBuilding != null) { spawnedBuilding.SetActive(false); Destroy(spawnedBuilding); }
        spawnedBuilding = null; builtPrefabIndex = -1; isOccupied = false;
        gameObject.SetActive(true); SetSpotActive(true);
    }
}

public sealed partial class WorkerRoster
{
    public List<WorkerSave> CaptureState(Dictionary<BuildingService, string> buildings)
    {
        var result = new List<WorkerSave>();
        foreach (var w in workers)
            result.Add(new WorkerSave
            {
                purchased = w.purchased,
                buildingId = w.building != null && buildings.TryGetValue(w.building, out var id) ? id : null
            });
        return result;
    }

    public void RestoreState(List<WorkerSave> data, Dictionary<string, BuildingService> buildings)
    {
        foreach (var b in buildings.Values) b.SetWorkers(0);
        workers.Clear();

        var unassigned = new List<Worker>();
        if (data != null)
        {
            foreach (var saved in data)
            {
                if (saved == null) continue;
                var w = new Worker { purchased = saved.purchased };
                workers.Add(w);

                if (!string.IsNullOrEmpty(saved.buildingId) &&
                    buildings.TryGetValue(saved.buildingId, out var target) &&
                    CountIn(target) < GetMaxWorkersFor(target))
                {
                    w.building = target;
                    target.SetWorkers(CountIn(target));
                }
                else
                {
                    unassigned.Add(w);
                }
            }
        }

        if (unassigned.Count > 0)
        {
            var ordered = GetOrderedBuildings(buildings.Values);
            foreach (var w in unassigned)
            {
                foreach (var candidate in ordered)
                {
                    if (CountIn(candidate) < GetMaxWorkersFor(candidate))
                    {
                        w.building = candidate;
                        candidate.SetWorkers(CountIn(candidate));
                        break;
                    }
                }
            }
        }

        Changed?.Invoke();
    }
}

public sealed partial class GuestAgent
{
    public GuestSave CaptureState(int id, NeedType need) => new()
    {
        id = id,
        need = need,
        vip = IsVip,
        position = transform.position,
        destination = destination,
        speed = cellsPerSecond,
        returning = returningToBoat,
        disembarked = Disembarked,
        boarded = Boarded,
        waiting = IsWaitingInQueue,
        disembarkSteps = disembarkStepsRemaining,
        hideAtDestination = hideAtDestination,
        waypoints = new List<Vector3>(waypoints),
        islandRoute = new List<Vector3>(islandRoute),
        serviceApproach = new List<Vector3>(serviceApproach)
    };

    public void RestoreState(GuestSave data)
    {
        transform.position = data.position; destination = data.destination; returningToBoat = data.returning;
        Disembarked = data.disembarked; Boarded = data.boarded; IsWaitingInQueue = data.waiting; disembarkStepsRemaining = data.disembarkSteps;
        hideAtDestination = data.hideAtDestination;
        waypoints.Clear(); foreach (var p in data.waypoints) waypoints.Enqueue(p);
        islandRoute = data.islandRoute.ToArray(); serviceApproach = data.serviceApproach.ToArray();
        SetHidden(!Disembarked, true);
        gameObject.SetActive(!Boarded);
    }
}

public sealed partial class GuestWavePresentation
{
    private readonly Dictionary<int, NeedType> guestTypes = new();

    public GuestPresentationSave CaptureState()
    {
        var data = new GuestPresentationSave
        {
            boatExists = boat != null,
            boatPosition = boat != null ? boat.transform.position : Vector3.zero,
            docked = BoatDocked,
            departing = departing
        };
        foreach (var entry in guests)
            if (entry.Value != null)
                data.guests.Add(entry.Value.CaptureState(entry.Key, guestTypes[entry.Key]));
        return data;
    }

    // Rebuild only the visuals. Re-emitting arrivals or seating guests again
    // would duplicate queue events and change satisfaction and served counts.
    public void RebuildRunningGuests(WaveSave wave, List<BuildingSave> savedBuildings,
        Dictionary<string, BuildingService> buildings)
    {
        var view = new GuestPresentationSave { boatExists = true, docked = true, boatPosition = boatDock.position };
        var seats = new Dictionary<int, (BuildingService service, int index)>();
        foreach (var building in savedBuildings)
            foreach (var seat in building.seats)
                seats.Add(seat.id, (buildings[building.id], seat.index));

        var owners = new Dictionary<int, GuestSave>();
        int first = wave.nextId - wave.emitted + 1;
        for (int i = 0; i < wave.emitted; i++)
        {
            int id = first + i;
            int owner = session.GuestForNeed(id);
            if (!owners.TryGetValue(owner, out var guest))
            {
                guest = new GuestSave { id = owner, speed = 1f, disembarked = true };
                owners.Add(owner, guest);
                view.guests.Add(guest);
            }
            if (!session.IsCurrentNeed(id)) continue;
            bool pending = session.TryGetNeed(id, out var need);
            guest.need = pending ? need.Type : wave.arrivals[i];
            guest.boarded = !pending && session.FollowingNeed(id) == NeedType.None;
            guest.vip |= pending && need.IsVip;
            guest.position = guest.destination = guest.boarded ? boatDock.position : pierEntrance.position;
            if (seats.TryGetValue(id, out var seat))
            {
                var service = seat.service;
                guest.position = guest.destination = service.GuestsVanishAtEntrance
                    ? service.QueuePosition(0) : service.SeatPosition(seat.index);
                guest.hideAtDestination = service.GuestsVanishAtEntrance || service.SeatHidesGuest(seat.index);
            }
            else guest.waiting = pending && !wave.inTransit.Contains(id);
        }
        for (int i = 1; i <= wave.visitorsArrived; i++)
            view.guests.Add(new GuestSave { id = -i, speed = 1f, disembarked = true, boarded = true,
                position = boatDock.position, destination = boatDock.position });
        RestoreState(view);
    }

    public void RestoreState(GuestPresentationSave data)
    {
        UnsubscribeServices();
        foreach (var service in FindObjectsByType<BuildingService>(FindObjectsSortMode.None))
        {
            service.Seated += OnSeated;
            service.ServiceCompleted += OnServiceCompleted;
            services.Add(service);
        }
        if (visualRoot == null) visualRoot = new GameObject("WaveGuests").transform;
        foreach (Transform child in visualRoot) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
        guests.Clear(); guestTypes.Clear(); boat = null;
        waitingOnBoat.Clear();
        nextExit = 0f;
        BoatDocked = data.docked; departing = data.departing;
        if (data.boatExists) boat = Instantiate(boatPrefab, data.boatPosition, Quaternion.identity, visualRoot);
        foreach (var saved in data.guests)
        {
            var instance = Instantiate(guestPrefab, saved.position, Quaternion.identity, visualRoot);
            bool isVip = saved.vip || (session != null && session.TryGetNeed(saved.id, out var need) &&
                session.GuestForNeed(saved.id) == saved.id && need.IsVip);
            instance.name = isVip ? $"VIP_Guest_{saved.id}_{saved.need}" : $"Guest_{saved.id}_{saved.need}";
            var guest = instance.GetComponent<GuestAgent>(); guest.RestoreState(saved); guest.IsVip = isVip;
            guests.Add(saved.id, guest); guestTypes.Add(saved.id, saved.need);
            if (!saved.disembarked && !saved.boarded && !saved.returning && saved.position == boatDock.position)
                ScheduleExit(guest);
        }
    }
}

public sealed partial class SatisfactionTracker
{
    public void CaptureState(GameState data)
    {
        data.satisfactionTotal = total;
        data.satisfactionCount = count;
        data.satisfactionWeightTotal = weightedCount;
    }

    public int CurrentPercent => weightedCount > 0f ? Mathf.RoundToInt(total / weightedCount * 100f) : 100;

    public void RestoreState(GameState data)
    {
        total = data.satisfactionTotal;
        count = data.satisfactionCount;
        weightedCount = data.satisfactionWeightTotal > 0f ? data.satisfactionWeightTotal : data.satisfactionCount;
        SubscribeToServices();
    }
}

public partial class ClaimRewards
{
    public bool HasPendingReward => rewardPrepared && !claimed && pendingRewards != null;
    public RewardSave CaptureState() => new() { prepared = rewardPrepared, claimed = claimed, waveId = lastWaveId, rewards = pendingRewards };

    public void RestoreState(RewardSave data)
    {
        if (data == null || !data.IsValid())
            throw new InvalidOperationException("Invalid saved reward.");
        pendingRewards = data.rewards; rewardPrepared = data.prepared; claimed = data.claimed; lastWaveId = data.waveId; RefreshButton();
    }
}

public sealed partial class SpeedBoostEffect
{
    public BoostSave CaptureState() => new()
    {
        duration = duration,
        remaining = remaining,
        time = time,
        ending = ending,
        clock = clock,
        shift = shift,
        active = effect != null && effect.gameObject.activeSelf
    };

    public void RestoreState(BoostSave data)
    {
        duration = data.duration; remaining = data.remaining; time = data.time; ending = data.ending; clock = data.clock; shift = data.shift;
        if (effect == null) return;
        Capture(); effect.gameObject.SetActive(data.active); if (data.active) Apply();
    }
}
