using System.Collections.Generic;
using UnityEngine;

/// <summary>Autonomous visual for one guest across successive services. No input handlers or colliders.</summary>
public sealed partial class GuestAgent : MonoBehaviour
{
    [Tooltip("Rýchlosť chôdze (políčka ostrova za sekundu). Nohy sa prispôsobia samy.")]
    [Min(0.1f)] [SerializeField] private float cellsPerSecond = 1.6f;
    private const float Acceleration = 4.5f;      // cells/s2, up to speed in a third of a second
    private const float Braking = 5f;
    private const float SlowestStep = 0.2f;       // still moves on at the very end of the braking
    private float currentSpeed;
    private float pace = 1f;                      // a little faster or slower than the others: they don't march in step
    private readonly Queue<Vector3> waypoints = new();
    private Vector3 destination;
    private bool returningToBoat;
    private WalkCycle walk;
    private Vector3 displayOffset;
    private Vector3 lastRoutePosition;
    internal Vector3 DisplayPosition { get; set; }
    internal Vector2 Forward { get; private set; }                      // on the ground, the last way it walked
    internal Vector2 Right => new(Forward.y, -Forward.x);
    internal bool Standing => currentSpeed <= 0f;

    // Island ground (cells) <-> screen offsets: screen = ((gx - gy) / 2, (gx + gy) / 4).
    internal static Vector2 ToGround(Vector3 screen) => new(screen.x + 2f * screen.y, 2f * screen.y - screen.x);
    internal static Vector3 FromGround(Vector2 ground) => new((ground.x - ground.y) * 0.5f, (ground.x + ground.y) * 0.25f, 0f);

    // Paths are 0.62 cells wide: a body (~0.08) kept within these offsets stays on the path.
    private const float KeepRightCells = 0.12f;
    private const float MaxOffsetCells = 0.22f;
    private const float MaxSideStep = 0.3f;       // units a second: the body drifts aside, it doesn't jump
    private const float BoardingFade = 0.6f;      // cells before the pier's edge: gone before the step onto the boat

    internal void PrepareSpacing()
    {
        Vector3 position = transform.position;
        Vector2 step = ToGround(position - lastRoutePosition);
        lastRoutePosition = position;
        if (step.sqrMagnitude > 1e-8f) Forward = step.normalized;
        // Keep to the right on shared paths, standing in a queue too. Opposite flows pass on different sides.
        DisplayPosition = position + FromGround(Right * KeepRightCells);
    }

    internal void ApplySpacing()
    {
        if (walk == null) return;
        Vector3 offset = FromGround(Vector2.ClampMagnitude(ToGround(DisplayPosition - transform.position), MaxOffsetCells));
        displayOffset = Vector3.MoveTowards(displayOffset, offset, Time.deltaTime * MaxSideStep);
        if (walk.body) walk.body.transform.localPosition = displayOffset;
        if (walk.shadow) walk.shadow.transform.localPosition = displayOffset;
    }
    private Vector3[] islandRoute = System.Array.Empty<Vector3>();
    private Vector3[] serviceApproach = System.Array.Empty<Vector3>();
    private int disembarkStepsRemaining;
    private Vector2 standFacing = Vector2.up;
    private bool queueRouted;
    private bool hideAtDestination;
    private bool hidden;

    public bool IsVip { get; internal set; }
    public bool Disembarked { get; private set; }
    public bool Boarded { get; private set; }
    public bool IsWaitingInQueue { get; private set; }
    internal bool Hidden => hidden;
    public bool AtDestination => !returningToBoat && Disembarked && waypoints.Count == 0 &&
        Vector3.Distance(transform.position, destination) < 0.025f;

    private void Awake()
    {
        walk = GetComponent<WalkCycle>();
        lastRoutePosition = transform.position;
        pace = Random.Range(0.94f, 1.06f);
    }

    /// <param name="pierWalk">From the boat landing to the pier entrance.</param>
    public void Disembark(Vector3[] pierWalk, Vector3[] route = null)
    {
        waypoints.Clear();
        Disembarked = false;
        Boarded = false;
        returningToBoat = false;
        IsWaitingInQueue = false;
        foreach (var point in pierWalk) waypoints.Enqueue(point);
        disembarkStepsRemaining = pierWalk.Length;
        islandRoute = route ?? System.Array.Empty<Vector3>();
        serviceApproach = System.Array.Empty<Vector3>();
        foreach (var point in islandRoute) waypoints.Enqueue(point);
        destination = pierWalk[pierWalk.Length - 1];
        queueRouted = false;
        standFacing = Vector2.up;
        hideAtDestination = false;
        SetHidden(true, true);   // shows up on the pier, see Advance
    }

    public void MoveTo(Vector3 point)
    {
        if (!returningToBoat && !Boarded) destination = point;
    }

    /// <summary>
    /// Walk along the island route to a place in a building's queue (a point on that route) and wait there
    /// facing <paramref name="facing"/>. A guest further back stops at its place instead of walking to the
    /// entrance first; when the queue moves up, it follows the path to the next place.
    /// </summary>
    public void MoveToQueue(Vector3 slot, Vector2 facing)
    {
        if (returningToBoat || Boarded) return;
        standFacing = facing;
        if (queueRouted && (slot - destination).sqrMagnitude < 1e-8f) return;
        queueRouted = true;
        destination = slot;
        RouteAlongIsland(slot);
    }

    private void RouteAlongIsland(Vector3 slot)
    {
        var route = islandRoute;
        if (route.Length < 2 || Locate(route, slot, out int slotSegment) > 0.05f) return;

        var path = new List<Vector3>(waypoints);
        // The guest is still on its way to the route when the queued points end with a forward run of it.
        int runStart = path.Count, anchor = -1;
        if (path.Count > 0)
        {
            int k = System.Array.IndexOf(route, path[path.Count - 1]);
            if (k >= 0)
            {
                runStart = path.Count - 1;
                anchor = k;
                while (runStart > 0 && anchor > 0 && path[runStart - 1] == route[anchor - 1])
                {
                    runStart--;
                    anchor--;
                }
            }
        }
        path.RemoveRange(runStart, path.Count - runStart);

        if (anchor >= 0 || path.Count > 0)
        {
            // It joins the route at route[anchor] (at its start after the pier).
            anchor = Mathf.Max(anchor, 0);
            if (slotSegment >= anchor)
                for (int i = anchor; i <= slotSegment; i++) path.Add(route[i]);
            else if (anchor > 0)
                for (int i = anchor; i > slotSegment; i--) path.Add(route[i]);
        }
        else
        {
            // Already on the route: follow it from where it stands, forwards or back.
            Locate(route, transform.position, out int here);
            if (slotSegment > here)
                for (int i = here + 1; i <= slotSegment; i++) path.Add(route[i]);
            else
                for (int i = here; i > slotSegment; i--) path.Add(route[i]);
        }

        waypoints.Clear();
        foreach (var point in path) waypoints.Enqueue(point);
    }

    // Nearest segment (route[i] -> route[i + 1]); -1 = the line continued back from route[0]. Returns the distance.
    private static float Locate(Vector3[] route, Vector3 point, out int segment)
    {
        segment = -1;
        Vector3 before = route[0] + (route[0] - route[1]).normalized * 1.5f;
        float best = DistanceToSegment(point, before, route[0]);
        for (int i = 0; i < route.Length - 1; i++)
        {
            float distance = DistanceToSegment(point, route[i], route[i + 1]);
            if (distance >= best) continue;
            best = distance;
            segment = i;
        }
        return best;
    }

    private static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float t = ab.sqrMagnitude > 1e-10f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
        return Vector3.Distance(p, a + ab * t);
    }

    public void JoinQueue() => IsWaitingInQueue = true;

    public void BeginService(Vector3 point, Vector3[] approach = null, bool hideOnArrival = false)
    {
        IsWaitingInQueue = false;
        hideAtDestination = hideOnArrival;
        queueRouted = false;
        standFacing = Vector2.up;
        serviceApproach = approach ?? System.Array.Empty<Vector3>();
        waypoints.Clear();
        foreach (var step in serviceApproach) waypoints.Enqueue(step);
        MoveTo(point);
    }

    public void ContinueTo(Vector3[] route)
    {
        hideAtDestination = false;
        SetHidden(false);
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
        queueRouted = false;
        standFacing = Vector2.up;
    }

    /// <param name="pierWalk">From the boat landing to the pier entrance; walked backwards.</param>
    public void ReturnToBoat(Vector3[] pierWalk, Vector3 boardingPoint)
    {
        // Duplicate completion notifications must not restart a trip from its first point.
        if (returningToBoat || Boarded) return;
        hideAtDestination = false;
        SetHidden(false);
        waypoints.Clear();
        for (int i = serviceApproach.Length - 1; i >= 0; i--) waypoints.Enqueue(serviceApproach[i]);
        // Retrace the same road back from the building before crossing the pier.
        for (int i = islandRoute.Length - 1; i >= 0; i--) waypoints.Enqueue(islandRoute[i]);
        for (int i = pierWalk.Length - 1; i >= 0; i--) waypoints.Enqueue(pierWalk[i]);
        destination = boardingPoint;
        returningToBoat = true;
        IsWaitingInQueue = false;
    }

    private void Update()
    {
        if (Time.deltaTime <= 0 || GamePersistence.IsRestoring) return;
        if (Boarded) return;
        bool arrived = Advance(StepLength(Time.deltaTime));
        // Between the pier's edge and the boat nobody is drawn: that way leads through the boat's side.
        if (returningToBoat && (waypoints.Count == 0 || waypoints.Count == 1 &&
            IslandGuestPaths.GroundDistance(transform.position, waypoints.Peek()) < BoardingFade)) SetHidden(true);
        if (!arrived) return;

        if (returningToBoat)
        {
            Boarded = true;
            gameObject.SetActive(false);
            return;
        }
        if (walk != null) walk.Face(standFacing);
        SetHidden(hideAtDestination);
    }

    // Speeds up from standing and brakes before the place where it stops. Nobody brakes to step onto the boat.
    private float StepLength(float deltaTime)
    {
        currentSpeed = Mathf.MoveTowards(currentSpeed, cellsPerSecond * pace, Acceleration * deltaTime);
        if (!returningToBoat)
        {
            float left = DistanceLeft(currentSpeed * currentSpeed / (2f * Braking));
            currentSpeed = Mathf.Min(currentSpeed, Mathf.Sqrt(2f * Braking * left) + SlowestStep);
        }
        return currentSpeed * deltaTime;
    }

    // Ground cells left to the destination, added up only as far as asked.
    internal float DistanceLeft(float enough)
    {
        Vector3 from = transform.position;
        float sum = 0f;
        foreach (var point in waypoints)
        {
            sum += IslandGuestPaths.GroundDistance(from, point);
            if (sum > enough) return sum;
            from = point;
        }
        return sum + IslandGuestPaths.GroundDistance(from, destination);
    }

    // Walks the given ground cells along the waypoints; true when it stands at the destination. The rest of a step
    // carries on past each waypoint: the routes are dense, and a frame standing on every point would flicker.
    private bool Advance(float cells)
    {
        Vector3 position = transform.position;
        while (true)
        {
            Vector3 target = waypoints.Count > 0 ? waypoints.Peek() : destination;
            float distance = IslandGuestPaths.GroundDistance(position, target);
            if (distance > cells)
            {
                transform.position = Vector3.Lerp(position, target, cells / distance);
                return false;
            }
            position = target;
            cells -= distance;
            if (waypoints.Count == 0) break;
            waypoints.Dequeue();
            if (returningToBoat || Disembarked) continue;
            SetHidden(false);
            if (--disembarkStepsRemaining == 0) Disembarked = true;
        }
        transform.position = position;
        currentSpeed = 0f;
        return true;
    }

    // A guest out of sight (served at a building's entrance or a GuestVanishPlace, or between the pier and the boat):
    // body and shadow stop drawing until it walks on.
    private void SetHidden(bool value, bool instantly = false)
    {
        if (hidden == value) return;
        hidden = value;
        if (walk == null) walk = GetComponent<WalkCycle>();
        if (walk != null) walk.SetVisible(!value, instantly);
    }
}
