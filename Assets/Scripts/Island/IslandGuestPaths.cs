using System;
using UnityEngine;

/// <summary>Authored walking routes along the paths painted on the island.</summary>
public sealed class IslandGuestPaths : MonoBehaviour
{
    [Serializable]
    public sealed class Route
    {
        public NeedType need;
        public Transform[] points = Array.Empty<Transform>();
    }

    [SerializeField] private Route[] routes = Array.Empty<Route>();
    [Tooltip("Middle of the pier's walkway between the boat landing and the pier entrance, starting at the boat.")]
    [SerializeField] private Transform[] pierPoints = Array.Empty<Transform>();

    // Queue slots are sampled every frame for every queued guest: keep each route's points and the
    // ground distance from its end.
    private readonly System.Collections.Generic.Dictionary<NeedType, (Vector3[] points, float[] fromEnd)> queueLines = new();

    /// <summary>Distance on the island's ground (cells) between two world points; screen = ((gx - gy) / 2, (gx + gy) / 4).</summary>
    public static float GroundDistance(Vector3 a, Vector3 b)
    {
        float dx = b.x - a.x, dy = b.y - a.y;
        float gx = dx + 2f * dy, gy = 2f * dy - dx;
        return Mathf.Sqrt(gx * gx + gy * gy);
    }

    /// <summary>
    /// The place <paramref name="distance"/> ground cells back from the route's end, which is the front of the
    /// building's queue, and the screen direction towards the front. Past the first point the line goes on
    /// along the route's first leg (towards the pier).
    /// </summary>
    public bool TryGetQueueSlot(NeedType need, float distance, out Vector3 point, out Vector2 facing)
    {
        point = default;
        facing = Vector2.up;
        if (!queueLines.TryGetValue(need, out var line))
        {
            var points = GetRoute(need);
            var fromEnd = new float[points.Length];
            for (int i = points.Length - 2; i >= 0; i--)
                fromEnd[i] = fromEnd[i + 1] + GroundDistance(points[i], points[i + 1]);
            line = (points, fromEnd);
            queueLines[need] = line;
        }
        var p = line.points;
        var s = line.fromEnd;
        if (p.Length < 2) return false;
        distance = Mathf.Max(0f, distance);
        for (int i = p.Length - 2; i >= 0; i--)
        {
            if (distance > s[i] && i > 0) continue;
            float length = s[i] - s[i + 1];
            float t = length > 1e-5f ? 1f - (distance - s[i + 1]) / length : 0f;
            point = Vector3.LerpUnclamped(p[i], p[i + 1], t);   // t < 0 past the first point
            facing = ((Vector2)(p[i + 1] - p[i])).normalized;
            return true;
        }
        return false;
    }

    /// <summary>The walk across the pier: the boat landing, the middle of the walkway, the pier entrance.</summary>
    public Vector3[] GetPierWalk(Vector3 landing, Vector3 entrance)
    {
        var walk = new System.Collections.Generic.List<Vector3>(pierPoints.Length + 2) { landing };
        foreach (var point in pierPoints)
            if (point != null) walk.Add(point.position);
        walk.Add(entrance);
        return walk.ToArray();
    }

    public Vector3[] GetRoute(NeedType need)
    {
        foreach (var route in routes)
        {
            if (route.need != need) continue;
            var positions = new Vector3[route.points.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                if (route.points[i] == null)
                {
                    Debug.LogError($"IslandGuestPaths: missing point for {need}.", this);
                    return Array.Empty<Vector3>();
                }
                positions[i] = route.points[i].position;
            }
            return positions;
        }
        Debug.LogError($"IslandGuestPaths: no walking route for {need}.", this);
        return Array.Empty<Vector3>();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.white;
        for (int i = 0; i < pierPoints.Length; i++)
        {
            if (pierPoints[i] == null) continue;
            Gizmos.DrawWireSphere(pierPoints[i].position, 0.045f);
            if (i > 0 && pierPoints[i - 1] != null) Gizmos.DrawLine(pierPoints[i - 1].position, pierPoints[i].position);
        }
        for (int routeIndex = 0; routeIndex < routes.Length; routeIndex++)
        {
            var route = routes[routeIndex];
            Gizmos.color = Color.HSVToRGB(routeIndex / (float)Mathf.Max(1, routes.Length), 0.75f, 1f);
            Transform previous = null;
            foreach (var point in route.points)
            {
                if (point == null) continue;
                Gizmos.DrawWireSphere(point.position, 0.045f);
                if (previous != null) Gizmos.DrawLine(previous.position, point.position);
                previous = point;
            }
        }
    }
}
