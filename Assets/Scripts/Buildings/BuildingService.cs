using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class BuildingService : MonoBehaviour
{
    private sealed class Seat
    {
        public bool Occupied;
        public WaveNeed Need;
        public float Progress;
    }

    [Header("Obsluha (fallback ak chýba GameBalanceConfig)")]
    [Min(0.1f)][SerializeField] private float serviceDuration = 4f;
    [Range(0.05f, 1f)][SerializeField] private float noWorkerSpeed = 0.33f;

    [Header("Pracovník")]
    [SerializeField] private float[] speedByWorkers = { 1f, 1.5f, 1.8f };
    [SerializeField] private GameObject workerVisual;

    [Header("Zrýchlenie (energia, fallback)")]
    [SerializeField] private float boostMultiplier = 2f;
    [SerializeField] private float boostDuration = 15f;

    public static int BoostEnergyCost
    {
        get
        {
            var cfg = GameBalanceConfig.Instance;
            return cfg != null ? Mathf.Max(1, cfg.waveBoostEnergyCost) : 3;
        }
    }

    [Header("Prístup hostí")]
    [SerializeField] private Transform[] serviceApproach = Array.Empty<Transform>();
    [SerializeField] private Vector2 queueStep = new(-0.24f, -0.12f);
    [SerializeField] private Vector2 queueRowStep = new(0.15f, -0.28f);
    [Min(0.1f)][SerializeField] private float queueSpacing = 0.45f;
    [SerializeField] private bool guestsVanishAtEntrance = true;

    [Header("Ladenie")]
    [SerializeField] private bool logEvents;

    private WaveManager manager;
    private WaveSession session;
    private BuildingInfo info;
    private GuestPlaces places;
    private Seat[] seats = Array.Empty<Seat>();
    private readonly Queue<(WaveNeed need, float queuedAt)> queue = new();

    public float MaxWaitTime => queue.Count > 0 ? (Time.time - queue.Peek().queuedAt) : 0f;

    private readonly List<WaveNeed> approaching = new();
    private int workers;
    private SpeedBoostEffect speedBoost;
    private bool boostUsedThisWave;
    private int boostsUsedCountThisWave;

    private float EffectiveServiceDuration =>
        GameBalanceConfig.Instance != null ? GameBalanceConfig.Instance.GetServiceDurationForNeed(Need) : serviceDuration;

    private float EffectiveNoWorkerSpeed =>
        GameBalanceConfig.Instance != null ? GameBalanceConfig.Instance.noWorkerSpeed : noWorkerSpeed;

    private float[] EffectiveSpeedByWorkers
    {
        get
        {
            var cfg = GameBalanceConfig.Instance;
            if (cfg != null && cfg.speedByWorkerCount != null && cfg.speedByWorkerCount.Length > 0)
                return cfg.speedByWorkerCount;
            return speedByWorkers;
        }
    }

    private float EffectiveBoostMultiplier =>
        GameBalanceConfig.Instance != null ? Mathf.Max(1f, GameBalanceConfig.Instance.waveBoostMultiplier) : boostMultiplier;

    private float EffectiveBoostDuration =>
        GameBalanceConfig.Instance != null ? Mathf.Max(1f, GameBalanceConfig.Instance.waveBoostDurationS) : boostDuration;

    private int EffectiveMaxBoostsPerWave =>
        GameBalanceConfig.Instance != null ? Mathf.Max(1, GameBalanceConfig.Instance.maxBoostsPerBuildingPerWave) : 1;

    private float EffectiveQueueSpacing =>
        GameBalanceConfig.Instance != null ? Mathf.Max(0.1f, GameBalanceConfig.Instance.queueSpacing) : queueSpacing;

    public bool IsRecovering => session != null &&
                                session.State == WaveState.Running &&
                                session.IsRecovering(Need);

    public NeedType Need => info != null ? info.offeredNeed : NeedType.None;
    public int Seats => (places == null || places.Count == 0) ? 0 : (info != null ? info.CurrentCapacity : places.Count);
    public int MaxWorkers => info != null ? info.CurrentWorkerSlots : 1;
    public int QueueCount => queue.Count;
    public int ApproachingCount => approaching.Count;
    public bool IsWaveRunning => session != null && session.State == WaveState.Running;
    public int Workers => workers;
    public bool HasWorker => workers > 0;
    public ManagerCatalog.Entry ManagerOffer { get; private set; }
    public bool HasManager { get; private set; }
    public bool CanHireManager => CanHireManagerWith(ResourceType.Coins);

    public bool CanHireManagerWith(ResourceType currency)
    {
        if (currency != ResourceType.Coins && currency != ResourceType.Gems) return false;
        if (session == null || session.State == WaveState.Running || GamePersistence.IsRestoring ||
            HasManager || info == null || !info.isBuilt || ManagerOffer == null) return false;
        int cost = currency == ResourceType.Gems ? ManagerOffer.gemPrice : ManagerOffer.coinPrice;
        return cost > 0 && ResourceManager.Instance != null && ResourceManager.Instance.HasEnough(currency, cost);
    }

    public bool TryHireManager() => TryHireManager(ResourceType.Coins);

    public bool TryHireManager(ResourceType currency)
    {
        if (!CanHireManagerWith(currency)) return false;
        int cost = currency == ResourceType.Gems ? ManagerOffer.gemPrice : ManagerOffer.coinPrice;
        HasManager = true;
        if (!ResourceManager.Instance.SpendResource(currency, cost))
        {
            HasManager = false;
            return false;
        }
        int rvGain = ManagerOffer != null ? ManagerOffer.resortValueGain : -1;
        WorkerRoster.Instance.CompleteHire(rvGain);
        Changed?.Invoke();
        return true;
    }

    internal void RestoreManager(bool hired) => HasManager = hired && ManagerOffer != null;
    public bool IsBoosted => speedBoost != null && speedBoost.IsPlaying;
    public float BoostRemaining => speedBoost != null ? speedBoost.Remaining : 0f;
    public float BoostFraction => speedBoost != null ? speedBoost.Fraction : 0f;
    public bool BoostUsedThisWave => boostUsedThisWave;

    public bool CanBoost => speedBoost != null && info != null && info.isBuilt && !boostUsedThisWave
        && session != null && session.State == WaveState.Running;

    public bool TryBoost()
    {
        if (!CanBoost) return false;

        var resources = ResourceManager.Instance;
        if (resources == null || !resources.SpendResource(ResourceType.Energy, BoostEnergyCost)) return false;

        boostsUsedCountThisWave++;
        boostUsedThisWave = boostsUsedCountThisWave >= EffectiveMaxBoostsPerWave;
        speedBoost.Play(EffectiveBoostDuration);
        GameAudio.Play(GameSound.SpeedUp);
        Changed?.Invoke();
        return true;
    }

    public float Speed
    {
        get
        {
            float[] table = EffectiveSpeedByWorkers;
            float baseSpeed = workers <= 0 || table == null || table.Length == 0
                ? EffectiveNoWorkerSpeed
                : table[Mathf.Min(workers, table.Length) - 1];

            float staffSpeed = Mathf.Max(0.05f, baseSpeed * (IsBoosted ? EffectiveBoostMultiplier : 1f));
            return HasManager && ManagerOffer != null ? staffSpeed * ManagerOffer.speedMultiplier : staffSpeed;
        }
    }

    public Vector3 SeatPosition(int index) => places.GetPosition(index);
    public bool SeatHidesGuest(int index) => places != null && places.HidesGuest(index);
    public bool GuestsVanishAtEntrance =>
        GameBalanceConfig.Instance != null ? GameBalanceConfig.Instance.guestsVanishAtEntrance : guestsVanishAtEntrance;

    public IEnumerable<WaveNeed> QueuedNeeds
    {
        get { foreach (var entry in queue) yield return entry.need; }
    }

    public IEnumerable<WaveNeed> ApproachingNeeds
    {
        get { foreach (var need in approaching) if (session.IsCurrentNeed(need.Id)) yield return need; }
    }

    private IslandGuestPaths islandPaths;
    private bool islandPathsSearched;

    private IslandGuestPaths IslandPaths
    {
        get
        {
            if (!islandPathsSearched)
            {
                islandPaths = FindFirstObjectByType<IslandGuestPaths>();
                islandPathsSearched = true;
            }
            return islandPaths;
        }
    }

    public Vector2 QueueFacing(int index) =>
        IslandPaths != null && IslandPaths.TryGetQueueSlot(Need, index * EffectiveQueueSpacing, out _, out var facing)
            ? facing : Vector2.up;

    public Vector3 QueuePosition(int index)
    {
        if (IslandPaths != null && IslandPaths.TryGetQueueSlot(Need, index * EffectiveQueueSpacing, out var slot, out _))
            return slot;

        if (!queueAnchorSearched)
        {
            queueAnchor = transform.Find("GuestQueue");
            queueAnchorSearched = true;
        }
        var anchor = queueAnchor;
        Vector3 front = anchor != null ? anchor.position : SeatPosition(0) + new Vector3(-0.3f, -0.35f, 0f);

        Vector2 offset = queueStep * (index % 6) + queueRowStep * (index / 6);
        return front + new Vector3(offset.x, offset.y, 0f);
    }

    public Vector3[] GetServiceApproach()
    {
        var points = new Vector3[serviceApproach.Length];
        for (int i = 0; i < points.Length; i++)
            points[i] = serviceApproach[i].position;
        return points;
    }

    public int OccupiedSeats
    {
        get
        {
            int n = 0;
            for (int i = 0; i < Mathf.Min(Seats, seats.Length); i++)
                if (seats[i].Occupied) n++;
            return n;
        }
    }

    public event Action<WaveNeed, int, float> Seated;
    public event Action<WaveNeed, int> ServiceCompleted;
    public event Action Changed;

    public void NotifyBuildingUpgraded()
    {
        EnsureSeats();
        Changed?.Invoke();
    }

    public void SetWorkers(int value)
    {
        value = Mathf.Clamp(value, 0, MaxWorkers);
        if (workers == value) return;

        int previous = workers;
        workers = value;

        if (!GamePersistence.IsRestoring &&
            workers > previous &&
            session != null &&
            session.State == WaveState.Running)
        {
            session.RequestRecovery(Need);
        }

        Changed?.Invoke();
    }

    private Transform queueAnchor;
    private bool queueAnchorSearched;

    private static readonly List<BuildingService> all = new List<BuildingService>();
    public static IReadOnlyList<BuildingService> All => all;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetAll() => all.Clear();

    private void Awake()
    {
        all.Add(this);
        info = GetComponentInChildren<BuildingInfo>(true);
        if (info != null && !info.IsSpa)
            ManagerOffer = Resources.Load<ManagerCatalog>("ManagerCatalog")?.ForBuilding(info.offeredNeed);
        places = GetComponentInChildren<GuestPlaces>(true);
        speedBoost = GetComponent<SpeedBoostEffect>();

        if (info == null || places == null)
        {
            Debug.LogError("BuildingService: BuildingInfo or GuestPlaces missing on this building.", this);
            enabled = false;
        }
    }

    private void Start()
    {
        manager = FindFirstObjectByType<WaveManager>();

        if (manager == null || manager.Session == null)
        {
            Debug.LogError("BuildingService: WaveManager not found.", this);
            enabled = false;
            return;
        }

        session = manager.Session;
        session.NeedArrived += OnNeedArrived;
        session.WaveStarted += OnWaveStarted;
        session.WaveEnded += OnWaveEnded;
        SeatIndicator.AddTo(this);
    }

    private void OnDestroy()
    {
        all.Remove(this);
        if (session == null) return;

        session.NeedArrived -= OnNeedArrived;
        session.WaveStarted -= OnWaveStarted;
        session.WaveEnded -= OnWaveEnded;
    }

    private void Update()
    {
        if (workerVisual != null && workerVisual.activeSelf != HasWorker)
            workerVisual.SetActive(HasWorker);

        if (Time.deltaTime <= 0 || GamePersistence.IsRestoring || session == null)
            return;

        if (session.State != WaveState.Running)
            return;

        EnsureSeats();

        float step = Time.deltaTime * Speed / Mathf.Max(0.1f, EffectiveServiceDuration);

        for (int i = 0; i < Seats; i++)
        {
            if (!seats[i].Occupied) continue;

            if (manager.Guests != null && manager.Guests.enabled &&
                !manager.Guests.IsAtDestination(seats[i].Need.Id))
                continue;

            seats[i].Progress += step;

            if (seats[i].Progress >= 1f)
                Complete(i);
        }

        AdmitApproachingGuests();
        TrySeat();
    }

    private void OnNeedArrived(WaveNeed need)
    {
        if (need.Type != Need || !info.isBuilt) return;

        if (manager.Guests != null && manager.Guests.enabled)
        {
            if (!session.MarkInTransit(need.Id)) return;
            approaching.Add(need);
            return;
        }

        queue.Enqueue((need, Time.time));
        Log($"{name}: need {need.Id} queued ({need.Type}), queue {queue.Count}");
        Changed?.Invoke();
    }

    private void OnWaveStarted(int wave)
    {
        ClearRecovery();
        boostsUsedCountThisWave = 0;
        boostUsedThisWave = false;

        if (speedBoost != null)
            speedBoost.Stop();

        queue.Clear();
        approaching.Clear();

        foreach (var s in seats)
        {
            s.Occupied = false;
            s.Progress = 0f;
        }

        Changed?.Invoke();
    }

    private void OnWaveEnded(int wave) => ClearRecovery();

    private void ClearRecovery()
    {
        if (session == null) return;
        session.ClearRecovery();
        Changed?.Invoke();
    }

    private void EnsureSeats()
    {
        if (seats.Length >= Seats) return;

        int old = seats.Length;
        Array.Resize(ref seats, Seats);

        for (int i = old; i < seats.Length; i++)
            seats[i] = new Seat();
    }

    private int FindFreeSeat()
    {
        for (int i = 0; i < Seats; i++)
            if (!seats[i].Occupied) return i;
        return -1;
    }

    private void AdmitApproachingGuests()
    {
        for (int i = 0; i < approaching.Count;)
        {
            var need = approaching[i];
            if (!session.IsCurrentNeed(need.Id))
            {
                i++;
                continue;
            }

            if (manager.Guests != null && manager.Guests.enabled &&
                !manager.Guests.IsAtQueuePosition(need.Id, QueuePosition(queue.Count)))
                return;

            if (!session.JoinQueue(need.Id)) return;

            approaching.RemoveAt(i);
            queue.Enqueue((need, Time.time));

            if (manager.Guests != null && manager.Guests.enabled)
                manager.Guests.JoinQueue(need.Id);

            Changed?.Invoke();
        }
    }

    private void TrySeat()
    {
        while (queue.Count > 0)
        {
            int free = FindFreeSeat();
            if (free < 0) return;

            var (need, queuedAt) = queue.Peek();

            if (manager.Guests != null && manager.Guests.enabled &&
                !manager.Guests.IsAtDestination(need.Id))
                return;

            if (!manager.BeginService(need.Id)) return;

            queue.Dequeue();

            seats[free].Occupied = true;
            seats[free].Need = need;
            seats[free].Progress = 0f;

            float waited = Time.time - queuedAt;
            session.RecordQueueWait(need.Type, waited);

            Log($"{name}: need {need.Id} seated on {free + 1}, waited {waited:0.0}s");
            Seated?.Invoke(need, free, waited);
            Changed?.Invoke();
        }
    }

    private void Complete(int index)
    {
        WaveNeed need = seats[index].Need;
        seats[index].Occupied = false;
        seats[index].Progress = 0f;

        Log($"{name}: need {need.Id} served on {index + 1}");
        ServiceCompleted?.Invoke(need, index);
        manager.ResolveNeed(need.Id);
        Changed?.Invoke();
    }

    private void Log(string message)
    {
        if (logEvents) Debug.Log(message, this);
    }
}