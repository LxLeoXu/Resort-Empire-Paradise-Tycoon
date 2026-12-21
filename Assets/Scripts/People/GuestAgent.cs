using System.Collections.Generic;
using UnityEngine;

/// <summary>Autonomous visual for one guest across successive services. No input handlers or colliders.</summary>
public sealed partial class GuestAgent : MonoBehaviour
{
    [Min(0.1f)] [SerializeField] private float speed = 1.8f;
    private readonly Queue<Vector3> waypoints = new();
    private Vector3 destination;
    private bool returningToBoat;
    private WalkCycle walk;
    private Vector3 displayOffset;
    private Vector3 lastRoutePosition;
    internal Vector3 DisplayPosition { get; set; }

    internal void PrepareSpacing()
    {
        Vector3 position = transform.position;
        Vector3 step = position - lastRoutePosition;
        lastRoutePosition = position;
        // Keep to the right on shared paths. Opposite flows pass on different sides.
        float side = returningToBoat && waypoints.Count == 0 ? 0f : 0.15f;
        DisplayPosition = position + new Vector3(step.y, -step.x, 0f).normalized * side;
    }

    internal void ApplySpacing()
    {
        if (walk == null) return;
        Vector3 offset = Vector3.ClampMagnitude(DisplayPosition - transform.position, 0.48f);
        displayOffset = Vector3.MoveTowards(displayOffset, offset, Time.deltaTime * 1.25f);
        if (walk.body) walk.body.transform.localPosition = displayOffset;
        if (walk.shadow) walk.shadow.transform.localPosition = displayOffset;
    }
    private Vector3[] islandRoute = System.Array.Empty<Vector3>();
    private Vector3[] serviceApproach = System.Array.Empty<Vector3>();
    private int disembarkStepsRemaining;

    public bool IsVip { get; internal set; }
    public bool Disembarked { get; private set; }
    public bool Boarded { get; private set; }
    public bool IsWaitingInQueue { get; private set; }
    public bool AtDestination => !returningToBoat && Disembarked && waypoints.Count == 0 &&
        Vector3.Distance(transform.position, destination) < 0.025f;

    private void Awake()
    {
        walk = GetComponent<WalkCycle>();
        lastRoutePosition = transform.position;
    }

    public void Disembark(Vector3 landing, Vector3 entrance, Vector3[] route = null)
    {
        waypoints.Clear();
        Disembarked = false;
        Boarded = false;
        returningToBoat = false;
        IsWaitingInQueue = false;
        waypoints.Enqueue(landing);
        waypoints.Enqueue(entrance);
        disembarkStepsRemaining = 2;
        islandRoute = route ?? System.Array.Empty<Vector3>();
        serviceApproach = System.Array.Empty<Vector3>();
        foreach (var point in islandRoute) waypoints.Enqueue(point);
        destination = entrance;
    }

    public void MoveTo(Vector3 point)
    {
        if (!returningToBoat && !Boarded) destination = point;
    }

    public void JoinQueue() => IsWaitingInQueue = true;

    public void BeginService(Vector3 point, Vector3[] approach = null)
    {
        IsWaitingInQueue = false;
        serviceApproach = approach ?? System.Array.Empty<Vector3>();
        waypoints.Clear();
        foreach (var step in serviceApproach) waypoints.Enqueue(step);
        MoveTo(point);
    }

    public void ContinueTo(Vector3[] route)
    {
        route ??= System.Array.Empty<Vector3>();
        waypoints.Clear();
        for (int i = serviceApproach.Length - 1; i >= 0; i--) waypoints.Enqueue(serviceApproach[i]);
        // Return only as far as the junction shared by the two island paths.
        int common = 0;
        while (common < islandRoute.Length && common < route.Length &&
               islandRoute[common] == route[common]) common++;
        for (int i = islandRoute.Length - 1; i >= Mathf.Max(0, common - 1); i--)
            waypoints.Enqueue(islandRoute[i]);
        for (int i = common; i < route.Length; i++) waypoints.Enqueue(route[i]);
        serviceApproach = System.Array.Empty<Vector3>();
        islandRoute = route;
        destination = route.Length > 0 ? route[route.Length - 1] : transform.position;
    }

    public void ReturnToBoat(Vector3 entrance, Vector3 landing, Vector3 boardingPoint)
    {
        // Duplicate completion notifications must not restart a trip from its first point.
        if (returningToBoat || Boarded) return;
        waypoints.Clear();
        for (int i = serviceApproach.Length - 1; i >= 0; i--) waypoints.Enqueue(serviceApproach[i]);
        // Retrace the same road back from the building before crossing the pier.
        for (int i = islandRoute.Length - 1; i >= 0; i--) waypoints.Enqueue(islandRoute[i]);
        waypoints.Enqueue(entrance);
        waypoints.Enqueue(landing);
        destination = boardingPoint;
        returningToBoat = true;
        IsWaitingInQueue = false;
    }

    private void Update()
    {
        if (Time.deltaTime <= 0 || GamePersistence.IsRestoring) return;
        if (returningToBoat)
        {
            AdvanceReturn(Time.deltaTime);
            return;
        }

        Vector3 target = waypoints.Count > 0 ? waypoints.Peek() : destination;
        transform.position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
        if (Vector3.Distance(transform.position, target) > 0.01f) return;
        if (waypoints.Count > 0)
        {
            waypoints.Dequeue();
            if (!Disembarked && --disembarkStepsRemaining == 0)
                Disembarked = true;
        }
        else if (walk != null) walk.Face(Vector2.up);
    }

    // WalkCycle reads the actual displacement in LateUpdate, including turns at the pier.
    private void AdvanceReturn(float deltaTime)
    {
        if (Boarded || deltaTime <= 0f) return;
        float remaining = speed * deltaTime;
        Vector3 position = transform.position;
        // Consume short and coincident segments without an idle frame at each waypoint.
        while (waypoints.Count > 0)
        {
            Vector3 point = waypoints.Peek();
            float distance = Vector3.Distance(position, point);
            if (distance > remaining)
            {
                transform.position = Vector3.MoveTowards(position, point, remaining);
                return;
            }

            position = waypoints.Dequeue();
            remaining -= distance;
        }

        // Ease the last step onto the boat without asymptotically stopping short.
        float toBoat = Vector3.Distance(position, destination);
        const float boardingDistance = 0.3f;
        if (toBoat < boardingDistance)
            remaining *= 0.5f + 0.5f * (toBoat / boardingDistance);
        transform.position = Vector3.MoveTowards(position, destination, remaining);
        if (toBoat > remaining) return;

        Boarded = true;
        gameObject.SetActive(false);
    }
}
