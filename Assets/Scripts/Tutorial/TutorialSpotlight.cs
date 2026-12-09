using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class TutorialSpotlight : MaskableGraphic, ICanvasRaycastFilter
{
    [Tooltip("Ako veľmi sa hra okolo zvýraznenia stmaví (0 až 1).")]
    [Range(0f, 1f)] [SerializeField] private float dimAlpha = 0.6f;
    [Tooltip("Mäkký okraj diery v jednotkách plátna.")]
    [SerializeField] private float feather = 10f;
    [Tooltip("Farba obrysu okolo zvýraznenia.")]
    [SerializeField] private Color ringColor = new Color(1f, 0.87f, 0.45f, 1f);
    [SerializeField] private float ringWidth = 5f;
    [SerializeField] private float ringGap = 3f;
    [Tooltip("O koľko sa rozšíri pulzujúci obrys.")]
    [SerializeField] private float pulseReach = 18f;
    [SerializeField] private float pulsePeriod = 1.6f;
    [Range(2, 24)] [SerializeField] private int cornerSegments = 10;

    private Rect hole;
    private float radius;
    private bool hasHole;
    private float visibility;
    private float pulse;
    private readonly List<Vector2> inner = new();
    private readonly List<Vector2> outer = new();
    private readonly List<Vector2> ringA = new();
    private readonly List<Vector2> ringB = new();
    private readonly List<Vector2> ringC = new();
    private readonly List<Vector2> ringD = new();

    public bool HasHole => hasHole;
    public Rect Hole => hole;
    public float Visibility => visibility;

    public void SetHole(Rect rect, float cornerRadius)
    {
        hasHole = true;
        hole = rect;
        radius = Mathf.Clamp(cornerRadius, 0f, Mathf.Min(rect.width, rect.height) * 0.5f);
        SetVerticesDirty();
    }

    public void ClearHole()
    {
        hasHole = false;
        SetVerticesDirty();
    }

    public void SetVisibility(float value)
    {
        value = Mathf.Clamp01(value);
        if (Mathf.Approximately(value, visibility)) return;
        visibility = value;
        SetVerticesDirty();
    }

    public void SetBlocking(bool blocking) => raycastTarget = blocking;

    public bool Contains(Vector2 local) => hasHole && RoundedContains(hole, radius, local);

    private void Update()
    {
        if (visibility <= 0f || !hasHole) return;
        pulse = Mathf.Repeat(Time.unscaledTime / Mathf.Max(0.1f, pulsePeriod), 1f);
        SetVerticesDirty();
    }

    public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
    {
        if (!hasHole) return true;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, eventCamera, out var local)) return true;
        return !RoundedContains(hole, radius, local);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (visibility <= 0f) return;
        Rect bounds = rectTransform.rect;
        Color32 dim = Tint(Color.black, dimAlpha * visibility);
        if (!hasHole)
        {
            Quad(vh, new Vector2(bounds.xMin, bounds.yMin), new Vector2(bounds.xMax, bounds.yMax), dim);
            return;
        }

        Contour(inner, 0f);
        Contour(outer, feather);
        Band(vh, inner, outer, Tint(Color.black, 0f), dim);

        float x0 = hole.xMin - feather, x1 = hole.xMax + feather, y0 = hole.yMin - feather, y1 = hole.yMax + feather;
        Quad(vh, new Vector2(bounds.xMin, y1), new Vector2(bounds.xMax, bounds.yMax), dim);
        Quad(vh, new Vector2(bounds.xMin, bounds.yMin), new Vector2(bounds.xMax, y0), dim);
        Quad(vh, new Vector2(bounds.xMin, y0), new Vector2(x0, y1), dim);
        Quad(vh, new Vector2(x1, y0), new Vector2(bounds.xMax, y1), dim);
        int per = cornerSegments + 1;
        Vector2[] corners = { new(x1, y1), new(x0, y1), new(x0, y0), new(x1, y0) };
        for (int c = 0; c < 4; c++)
        {
            int start = vh.currentVertCount;
            vh.AddVert(corners[c], dim, Vector4.zero);
            for (int i = 0; i < per; i++) vh.AddVert(outer[c * per + i], dim, Vector4.zero);
            for (int i = 0; i < per - 1; i++) vh.AddTriangle(start, start + 1 + i, start + 2 + i);
        }

        Ring(vh, ringGap, ringWidth, ringColor.a * visibility);
        float fade = 1f - pulse;
        Ring(vh, ringGap + pulse * pulseReach, ringWidth * 0.6f, ringColor.a * visibility * 0.55f * fade * fade);
    }

    private void Ring(VertexHelper vh, float gap, float width, float alpha)
    {
        if (alpha <= 0.002f || width <= 0f) return;
        Color32 clear = Tint(ringColor, 0f), solid = Tint(ringColor, alpha);
        Contour(ringA, gap - 1f); Contour(ringB, gap); Contour(ringC, gap + width); Contour(ringD, gap + width + 1f);
        Band(vh, ringA, ringB, clear, solid);
        Band(vh, ringB, ringC, solid, solid);
        Band(vh, ringC, ringD, solid, clear);
    }

    private void Contour(List<Vector2> points, float offset)
    {
        points.Clear();
        float r = Mathf.Max(0f, radius + offset);
        float hx = hole.width * 0.5f - radius, hy = hole.height * 0.5f - radius;
        Vector2 center = hole.center;
        Vector2[] centers = { center + new Vector2(hx, hy), center + new Vector2(-hx, hy), center + new Vector2(-hx, -hy), center + new Vector2(hx, -hy) };
        for (int c = 0; c < 4; c++)
            for (int i = 0; i <= cornerSegments; i++)
            {
                float angle = (c + (float)i / cornerSegments) * Mathf.PI * 0.5f;
                points.Add(centers[c] + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r);
            }
    }

    private static void Band(VertexHelper vh, List<Vector2> a, List<Vector2> b, Color32 ca, Color32 cb)
    {
        int start = vh.currentVertCount, n = a.Count;
        for (int i = 0; i < n; i++) { vh.AddVert(a[i], ca, Vector4.zero); vh.AddVert(b[i], cb, Vector4.zero); }
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            int ai = start + i * 2, bi = ai + 1, aj = start + j * 2, bj = aj + 1;
            vh.AddTriangle(ai, aj, bj);
            vh.AddTriangle(ai, bj, bi);
        }
    }

    private static void Quad(VertexHelper vh, Vector2 min, Vector2 max, Color32 color)
    {
        if (max.x <= min.x || max.y <= min.y) return;
        int start = vh.currentVertCount;
        vh.AddVert(new Vector3(min.x, min.y), color, Vector4.zero);
        vh.AddVert(new Vector3(min.x, max.y), color, Vector4.zero);
        vh.AddVert(new Vector3(max.x, max.y), color, Vector4.zero);
        vh.AddVert(new Vector3(max.x, min.y), color, Vector4.zero);
        vh.AddTriangle(start, start + 1, start + 2);
        vh.AddTriangle(start, start + 2, start + 3);
    }

    private Color32 Tint(Color source, float alpha)
    {
        Color tinted = source * color;
        tinted.a = alpha * color.a;
        return tinted;
    }

    private static bool RoundedContains(Rect rect, float r, Vector2 p)
    {
        Vector2 half = rect.size * 0.5f;
        Vector2 q = new Vector2(Mathf.Abs(p.x - rect.center.x), Mathf.Abs(p.y - rect.center.y));
        if (q.x > half.x || q.y > half.y) return false;
        Vector2 corner = q - (half - new Vector2(r, r));
        return corner.x <= 0f || corner.y <= 0f || corner.sqrMagnitude <= r * r;
    }
}
