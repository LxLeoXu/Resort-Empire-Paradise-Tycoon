using UnityEngine;

/// <summary>
/// Small pill over a building while a wave runs: one dot for every seat, a filled dot is a taken seat (SCRUM-802).
/// BuildingService adds it from Resources at start, so the building prefabs stay as they are. The brown is neutral
/// on purpose: full seats are a healthy state, not a warning.
/// </summary>
public sealed class SeatIndicator : MonoBehaviour
{
    [Tooltip("Pozadie ukazovateľa (SpriteRenderer, Sliced).")]
    [SerializeField] private SpriteRenderer pill;
    [Tooltip("Vzor jedného miesta: prázdna bodka.")]
    [SerializeField] private SpriteRenderer seat;
    [Tooltip("Vzor obsadeného miesta: plná bodka.")]
    [SerializeField] private SpriteRenderer taken;

    [Header("Rozmery (jednotky sveta)")]
    [Tooltip("Stred spodného riadku voči stredu značky „bez obsluhy“: ukazovateľ je tesne nad ňou, nad strechou.")]
    [SerializeField] private Vector2 offset = new(0f, 0.43f);
    [Tooltip("Vzdialenosť stredov dvoch bodiek.")]
    [SerializeField] private float spacing = 0.145f;
    [Tooltip("Miesto od stredu krajnej bodky po okraj.")]
    [SerializeField] private float margin = 0.12f;
    [Tooltip("Najviac bodiek v jednom riadku; viac miest sa rozdelí do dvoch riadkov.")]
    [Min(1)] [SerializeField] private int maxPerRow = 7;

    private const float FillTime = 0.2f;
    private const float ShowTime = 0.25f;

    private BuildingService service;
    private BuildingInfo info;
    private SpriteRenderer[] seats = System.Array.Empty<SpriteRenderer>();
    private Transform[] fills = System.Array.Empty<Transform>();
    private float[] filled = System.Array.Empty<float>();
    private Vector3 fullScale;
    private float shown;

    public static void AddTo(BuildingService service)
    {
        var info = service.GetComponentInChildren<BuildingInfo>(true);
        var marker = service.GetComponent<NoWorkerMarker>();
        var prefab = Resources.Load<SeatIndicator>("SeatIndicator");
        if (prefab == null || info == null || info.IsSpa || marker == null) return;

        var indicator = Instantiate(prefab, service.transform);
        indicator.name = prefab.name;
        indicator.service = service;
        indicator.info = info;
        indicator.transform.position = marker.BadgeRestPosition + (Vector3)indicator.offset;
        // The buildings' roots are scaled differently, the pill is the same size over each.
        Vector3 root = service.transform.lossyScale;
        indicator.fullScale = new Vector3(1f / root.x, 1f / root.y, 1f);
        indicator.Show(0f);
    }

    private void Update()
    {
        if (service == null) return;
        bool show = service.IsWaveRunning && info.isBuilt && service.Seats > 0;
        if (show && seats.Length != service.Seats) Build(service.Seats);
        if (show || shown > 0f) Show(Mathf.MoveTowards(shown, show ? 1f : 0f, Time.deltaTime / ShowTime));
        if (shown <= 0f) return;

        int occupied = service.OccupiedSeats;
        for (int i = 0; i < fills.Length; i++)
        {
            float target = i < occupied ? 1f : 0f;
            if (filled[i] == target) continue;
            filled[i] = Mathf.MoveTowards(filled[i], target, Time.deltaTime / FillTime);
            fills[i].localScale = Vector3.one * (target > 0f ? EaseOutBack(filled[i]) : filled[i]);
        }
    }

    private void Show(float value)
    {
        shown = value;
        pill.gameObject.SetActive(shown > 0f);
        transform.localScale = fullScale * Mathf.LerpUnclamped(0.6f, 1f, EaseOutBack(shown));
    }

    private void Build(int count)
    {
        foreach (var old in seats) Destroy(old.gameObject);
        seats = new SpriteRenderer[count];
        fills = new Transform[count];
        filled = new float[count];

        int rows = Mathf.CeilToInt(count / (float)maxPerRow);
        int perRow = Mathf.CeilToInt(count / (float)rows);
        pill.transform.localPosition = new Vector3(0f, (rows - 1) * 0.5f * spacing, 0f);   // a second row grows upwards
        pill.size = new Vector2((perRow - 1) * spacing + 2f * margin, (rows - 1) * spacing + 2f * margin);
        for (int i = 0; i < count; i++)
        {
            int row = i / perRow;
            int inRow = Mathf.Min(perRow, count - row * perRow);
            var place = new Vector3((i % perRow - (inRow - 1) * 0.5f) * spacing, ((rows - 1) * 0.5f - row) * spacing, 0f);
            seats[i] = Instantiate(seat, pill.transform);
            seats[i].transform.localPosition = place;
            seats[i].gameObject.SetActive(true);
            var fill = Instantiate(taken, seats[i].transform);
            fill.transform.localPosition = Vector3.zero;
            fill.transform.localScale = Vector3.zero;
            fill.gameObject.SetActive(true);
            fills[i] = fill.transform;
        }
    }

    private static float EaseOutBack(float t)
    {
        const float overshoot = 1.70158f;
        float u = t - 1f;
        return 1f + (overshoot + 1f) * u * u * u + overshoot * u * u;
    }
}
