using System.Collections.Generic;
using UnityEngine;

/// <summary>Boat arrival and guest visuals driven by the authoritative building queues.</summary>
[RequireComponent(typeof(WaveManager))]
public sealed partial class GuestWavePresentation : MonoBehaviour
{
    [SerializeField] private GameObject guestPrefab;
    [SerializeField] private GameObject boatPrefab;
    [SerializeField] private Transform boatApproach;
    [SerializeField] private Transform boatDock;
    [SerializeField] private Transform boatDepart;
    [SerializeField] private Transform pierEntrance;
    [SerializeField] private Transform guestExit;
    [SerializeField] private IslandGuestPaths islandPaths;
    [Min(0.1f)] [SerializeField] private float boatSpeed = 2f;

    private WaveSession session;
    private GameObject boat;
    private bool departing;
    private readonly Dictionary<int, GuestAgent> guests = new();
    private readonly List<BuildingService> services = new();
    private readonly Queue<GuestAgent> waitingOnBoat = new();
    private readonly List<GuestAgent> visibleGuests = new();
    private const float ExitInterval = 0.3f;
    private float nextExit;
    private Transform visualRoot;
    private Vector3[] pierWalk;

    public bool BoatDocked { get; private set; } = true;
    public int GuestCount => guests.Count;
    public bool TripInProgress => boat != null;
    public event System.Action TripFinished;
    public bool AllGuestsBoarded
    {
        get
        {
            foreach (var guest in guests.Values)
                if (guest == null || !guest.Boarded) return false;
            return true;
        }
    }
    public bool AllGuestsDisembarked
    {
        get
        {
            foreach (var guest in guests.Values)
                if (guest != null && !guest.Disembarked) return false;
            return true;
        }
    }

    public bool IsAtDestination(int id) => guests.TryGetValue(session.GuestForNeed(id), out var guest) && guest != null && guest.AtDestination;
    public bool IsAtQueuePosition(int id, Vector3 position) => guests.TryGetValue(session.GuestForNeed(id), out var guest) &&
        guest != null && guest.AtDestination && !guest.Boarded && Vector3.Distance(guest.transform.position, position) < 0.025f;

    public void JoinQueue(int id)
    {
        if (guests.TryGetValue(session.GuestForNeed(id), out var guest) && guest != null) guest.JoinQueue();
    }

    private void Start()
    {
        session = GetComponent<WaveManager>().Session;
        if (islandPaths == null) islandPaths = FindFirstObjectByType<IslandGuestPaths>();
        if (session == null || guestPrefab == null || boatPrefab == null || boatApproach == null ||
            boatDock == null || boatDepart == null || pierEntrance == null || guestExit == null)
        {
            Debug.LogError("GuestWavePresentation: assign guest/boat prefabs and the island's arrival anchors.", this);
            enabled = false;
            return;
        }
        pierWalk = islandPaths != null
            ? islandPaths.GetPierWalk(guestExit.position, pierEntrance.position)
            : new[] { guestExit.position, pierEntrance.position };
        visualRoot = new GameObject("WaveGuests").transform;
        // The manager lives on a UI Canvas. Guests must stay in world coordinates.
        visualRoot.SetParent(null);
        session.WaveStarted += OnWaveStarted;
        session.NeedArrived += OnNeedArrived;
        session.VisitorArrived += OnVisitorArrived;
    }

    private void OnWaveStarted(int wave)
    {
        waitingOnBoat.Clear();
        nextExit = 0f;
        foreach (Transform child in visualRoot) Destroy(child.gameObject);
        guests.Clear();
        guestTypes.Clear();
        session.SetGuestReturnPending(true);
        UnsubscribeServices();
        foreach (var service in FindObjectsByType<BuildingService>(FindObjectsSortMode.None))
        {
            service.Seated += OnSeated;
            service.ServiceCompleted += OnServiceCompleted;
            services.Add(service);
        }
        if (boat != null) Destroy(boat);
        boat = Instantiate(boatPrefab, boatApproach.position, Quaternion.identity, visualRoot);
        departing = false;
        BoatDocked = false;
        session.HoldArrivalsOpen = true;
    }

    private void Update()
    {
        if (Time.deltaTime <= 0 || GamePersistence.IsRestoring) return;
        if (boat == null) return;
        if (waitingOnBoat.Count > 0 && Time.time >= nextExit)
        {
            waitingOnBoat.Dequeue().gameObject.SetActive(true);
            nextExit = Time.time + ExitInterval;
        }
        for (int i = 1; i <= session.VisitorsArrived; i++)
            if (guests.TryGetValue(-i, out var visitor) && visitor.AtDestination)
                visitor.ReturnToBoat(pierWalk, boatDock.position);
        if (!departing && BoatDocked && session.ArrivalsEnded && session.PendingCount == 0)
        {
            // Release S4 independently of the visual return, including restored trips.
            if (session.State == WaveState.Running)
                session.SetGuestReturnPending(false);

            if (!AllGuestsBoarded) return;
            departing = true;
            BoatDocked = false;
        }
        Vector3 target = departing ? boatDepart.position : boatDock.position;
        boat.transform.position = Vector3.MoveTowards(boat.transform.position, target, boatSpeed * Time.deltaTime);
        if (boat.transform.position != target) return;
        if (departing)
        {
            Destroy(boat);
            boat = null;
            TripFinished?.Invoke();
        }
        else BoatDocked = true;
    }

    private void LateUpdate()
    {
        if (Time.deltaTime <= 0 || GamePersistence.IsRestoring || boat == null) return;
        visibleGuests.Clear();
        foreach (var guest in guests.Values)
        {
            if (!guest.gameObject.activeSelf || guest.Hidden) continue;
            guest.PrepareSpacing();
            visibleGuests.Add(guest);
        }
        foreach (var service in services)
        {
            if (service == null || service.Seats == 0) continue;
            int index = 0;
            foreach (var need in service.QueuedNeeds)
            {
                if (guests.TryGetValue(session.GuestForNeed(need.Id), out var guest) && guest != null)
                    MoveToQueue(guest, service, index);
                index++;
            }
            foreach (var need in service.ApproachingNeeds)
            {
                if (guests.TryGetValue(session.GuestForNeed(need.Id), out var guest) && guest != null)
                    MoveToQueue(guest, service, index);
                index++;
            }
        }
        SpaceGuests();
    }

    // The queue stands along the walking route, so the guest stops at its place on the path.
    private static void MoveToQueue(GuestAgent guest, BuildingService service, int index) =>
        guest.MoveToQueue(service.QueuePosition(index), service.QueueFacing(index));

    // Only the sprites yield, measured on the island's ground (cells) so nobody is pushed off a path
    // that runs across the screen. Queue admission, service and boarding always use the route.
    private void SpaceGuests()
    {
        const float gap = 0.32f;
        for (int i = 0; i < visibleGuests.Count; i++)
        {
            var a = visibleGuests[i];
            for (int j = i + 1; j < visibleGuests.Count; j++)
            {
                var b = visibleGuests[j];
                if (a.Standing != b.Standing)
                {
                    if (a.Standing) WalkAround(b, a, gap);
                    else WalkAround(a, b, gap);
                    continue;
                }
                Vector2 delta = GuestAgent.ToGround(a.DisplayPosition - b.DisplayPosition);
                if (delta.sqrMagnitude >= gap * gap) continue;
                float distance = delta.magnitude;
                Vector2 direction = distance > 0.001f ? delta / distance : Vector2.right;
                Vector3 shift = GuestAgent.FromGround(direction * ((gap - distance) * 0.5f));
                a.DisplayPosition += shift;
                b.DisplayPosition -= shift;
            }
            a.ApplySpacing();
        }
    }

    // Who stands stays put; the one passing by steps aside in time, to the left unless the other stands there.
    private static void WalkAround(GuestAgent walker, GuestAgent standing, float gap)
    {
        const float notice = 0.9f, passed = -0.3f;
        Vector2 delta = GuestAgent.ToGround(standing.DisplayPosition - walker.DisplayPosition);
        float ahead = Vector2.Dot(delta, walker.Forward);
        float right = Vector2.Dot(delta, walker.Right);
        // Whoever stands past the walker's own stop (the queue it joins) isn't in the way.
        if (ahead > notice || ahead < passed || Mathf.Abs(right) >= gap || ahead > walker.DistanceLeft(notice)) return;
        float shift = right > -0.06f ? right - gap : right + gap;
        float weight = Mathf.Clamp01((notice - ahead) / 0.5f);
        walker.DisplayPosition += GuestAgent.FromGround(walker.Right * (shift * weight));
    }

    private void ScheduleExit(GuestAgent guest)
    {
        if (waitingOnBoat.Count == 0 && Time.time >= nextExit)
            nextExit = Time.time + ExitInterval;
        else
        {
            guest.gameObject.SetActive(false);
            waitingOnBoat.Enqueue(guest);
        }
    }

    private void OnNeedArrived(WaveNeed need)
    {
        if (session.IsFirstNeed(need.Id))
            Spawn(session.GuestForNeed(need.Id), need.Type, need.IsVip);
    }

    private void OnVisitorArrived(int id) => Spawn(id, NeedType.None, false);

    private void Spawn(int id, NeedType type, bool vip)
    {
        session.HoldArrivalsOpen = true;
        var instance = Instantiate(guestPrefab, boatDock.position, Quaternion.identity, visualRoot);
        instance.name = vip ? $"VIP_Guest_{id}_{type}" : $"Guest_{id}_{type}";
        var guest = instance.GetComponent<GuestAgent>();
        guest.IsVip = vip;
        guest.Disembark(pierWalk,
            islandPaths != null && type != NeedType.None ? islandPaths.GetRoute(type) : null);
        guests.Add(id, guest);
        guestTypes.Add(id, type);
        ScheduleExit(guest);
    }

    private void OnSeated(WaveNeed need, int seat, float waited)
    {
        foreach (var service in services)
            if (service.Need == need.Type && guests.TryGetValue(session.GuestForNeed(need.Id), out var guest))
            {
                // The front of the queue is the end of the route, just before the entrance: the guest disappears there.
                if (service.GuestsVanishAtEntrance)
                    guest.BeginService(service.QueuePosition(0), null, true);
                else
                    guest.BeginService(service.SeatPosition(seat), service.GetServiceApproach(), service.SeatHidesGuest(seat));
                break;
            }
    }

    private void OnServiceCompleted(WaveNeed need, int seat)
    {
        int owner = session.GuestForNeed(need.Id);
        if (!guests.TryGetValue(owner, out var guest)) return;
        var next = session.FollowingNeed(need.Id);
        if (next != NeedType.None)
        {
            guestTypes[owner] = next;
            guest.ContinueTo(islandPaths != null ? islandPaths.GetRoute(next) : null);
        }
        else
            guest.ReturnToBoat(pierWalk, boatDock.position);
    }

    private void UnsubscribeServices()
    {
        foreach (var service in services)
        {
            if (service == null) continue;
            service.Seated -= OnSeated;
            service.ServiceCompleted -= OnServiceCompleted;
        }
        services.Clear();
    }

    private void OnDestroy()
    {
        UnsubscribeServices();
        if (session != null)
        {
            session.WaveStarted -= OnWaveStarted;
            session.NeedArrived -= OnNeedArrived;
            session.VisitorArrived -= OnVisitorArrived;
        }
        if (visualRoot != null) Destroy(visualRoot.gameObject);
    }
}
