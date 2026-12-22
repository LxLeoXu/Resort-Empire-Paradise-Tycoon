using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class WorkerRoster : MonoBehaviour, IGameSaveParticipant
{
    [Serializable]
    public sealed class Worker
    {
        [NonSerialized] public BuildingService building;
        public bool purchased;
        public bool IsFree => building == null;
    }

    [Serializable]
    public sealed class SpecialistData
    {
        public VipRequiredRole role = VipRequiredRole.Butler;
        public string displayName = "Butler";
        [Min(0)] public int hireCost = 1000;
        [Min(1)] public int gemPrice = 5;
        [NonSerialized] public bool hired;
    }

    [Serializable]
    private sealed class SpecialistsSaveData
    {
        public List<int> hiredRoles = new();
    }

    [SerializeField] private List<Worker> workers = new()
    {
        new Worker(),
        new Worker()
    };

    [Header("VIP Špecialisti (bez budovy, vo vlnách nerobia nič)")]
    [SerializeField] private List<SpecialistData> specialists = new()
    {
        new SpecialistData { role = VipRequiredRole.Butler, displayName = "Butler", hireCost = 1000 },
        new SpecialistData { role = VipRequiredRole.Captain, displayName = "Captain", hireCost = 1000 }
    };

    // Pripravené pre kolegov, keď neskôr pridajú najímanie manažérov.
    private readonly HashSet<VipRequiredRole> unlockedRoles = new();

    private static WorkerRoster instance;

    public static WorkerRoster Instance
    {
        get
        {
            if (instance != null) return instance;
            instance = FindFirstObjectByType<WorkerRoster>();
            if (instance == null)
                instance = new GameObject("WorkerRoster").AddComponent<WorkerRoster>();
            return instance;
        }
    }

    public IReadOnlyList<Worker> Workers => workers;
    public IReadOnlyList<SpecialistData> Specialists => specialists;
    public string SaveKey => "specialists.v1";

    public int FreeCount
    {
        get
        {
            int n = 0;
            foreach (var w in workers)
                if (w != null && w.IsFree) n++;
            return n;
        }
    }

    public event Action Changed;
    public event Action<Worker, BuildingService, BuildingService> WorkerMoved;
    public event Action SpecialistsChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() => instance = null;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        EnsureDefaultSpecialists();
    }

    private void Start()
    {
        AssignFreeWorkersToBuiltBuildings();
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    private void OnValidate()
    {
        EnsureDefaultSpecialists();
    }

    private void EnsureDefaultSpecialists()
    {
        specialists ??= new List<SpecialistData>();
        if (!specialists.Exists(s => s != null && s.role == VipRequiredRole.Butler))
            specialists.Add(new SpecialistData { role = VipRequiredRole.Butler, displayName = "Butler", hireCost = 1000 });
        if (!specialists.Exists(s => s != null && s.role == VipRequiredRole.Captain))
            specialists.Add(new SpecialistData { role = VipRequiredRole.Captain, displayName = "Captain", hireCost = 1000 });
    }

    public static int GetMaxWorkersFor(BuildingService building) =>
        building != null ? building.MaxWorkers : 0;

    public int CountIn(BuildingService building)
    {
        int n = 0;
        foreach (var w in workers)
            if (w != null && w.building == building) n++;
        return n;
    }

    public bool CanAssign(Worker worker, BuildingService building) =>
        worker != null &&
        building != null &&
        worker.building != building &&
        CountIn(building) < GetMaxWorkersFor(building);

    public bool CanMoveOne(BuildingService from, BuildingService to) =>
        from != null &&
        to != null &&
        from != to &&
        CountIn(from) > 0 &&
        CountIn(to) < GetMaxWorkersFor(to);

    public bool MoveOneWorker(BuildingService from, BuildingService to)
    {
        if (!CanMoveOne(from, to)) return false;

        foreach (var w in workers)
        {
            if (w != null && w.building == from)
                return Assign(w, to);
        }

        return false;
    }

    public bool AssignFreeWorker(BuildingService to)
    {
        if (to == null || CountIn(to) >= GetMaxWorkersFor(to)) return false;

        foreach (var w in workers)
        {
            if (w != null && w.IsFree)
                return Assign(w, to);
        }

        return false;
    }

    public bool Assign(Worker worker, BuildingService building)
    {
        if (!CanAssign(worker, building)) return false;

        BuildingService previousBuilding = worker.building;

        worker.building = building;

        if (previousBuilding != null)
            previousBuilding.SetWorkers(CountIn(previousBuilding));

        building.SetWorkers(CountIn(building));

        Changed?.Invoke();

        if (previousBuilding != null)
        {
            GameAudio.Play(GameSound.WorkerMove);
            WorkerMoved?.Invoke(worker, previousBuilding, building);
        }

        return true;
    }

    public bool Release(Worker worker)
    {
        if (worker == null || worker.IsFree) return false;

        var building = worker.building;
        worker.building = null;

        if (building != null)
            building.SetWorkers(CountIn(building));

        Changed?.Invoke();
        return true;
    }

    public bool Toggle(Worker worker, BuildingService building)
    {
        if (worker == null) return false;

        return worker.building == building
            ? Release(worker)
            : Assign(worker, building);
    }

    [Header("Hiring")]
    [Min(1)] [SerializeField] private int firstWorkerPrice = 400;
    [Min(0)] [SerializeField] private int workerPriceStep = 200;
    [Min(1)] [SerializeField] private int hireResortValue = 50;

    public int WorkerPrice
    {
        get
        {
            int purchased = 0;
            foreach (var worker in workers)
                if (worker != null && worker.purchased) purchased++;
            return firstWorkerPrice + purchased * workerPriceStep;
        }
    }

    public int WorkerLimit
    {
        get
        {
            int slots = 0;
            foreach (var service in GetOrderedBuildings(BuildingService.All))
                if (service.gameObject.activeInHierarchy) slots += service.MaxWorkers;
            return slots * 4 / 5;
        }
    }

    private bool HiringOpen()
    {
        var wave = FindFirstObjectByType<WaveManager>();
        return !GamePersistence.IsRestoring && wave != null && wave.Session != null && wave.Session.State != WaveState.Running;
    }

    public bool CanHireWorker(BuildingService target)
    {
        if (target == null || !target.gameObject.activeInHierarchy || !HiringOpen()) return false;
        var info = target.GetComponentInChildren<BuildingInfo>(true);
        return info != null && info.isBuilt && !info.IsSpa && CountIn(target) < target.MaxWorkers &&
            workers.Count < WorkerLimit && ResourceManager.Instance != null &&
            ResourceManager.Instance.HasEnough(ResourceType.Coins, WorkerPrice);
    }

    public bool TryHireWorker(BuildingService target)
    {
        if (!CanHireWorker(target)) return false;
        int price = WorkerPrice;
        var worker = new Worker { building = target, purchased = true };
        workers.Add(worker);
        if (!ResourceManager.Instance.SpendResource(ResourceType.Coins, price))
        {
            workers.Remove(worker);
            return false;
        }
        target.SetWorkers(CountIn(target));
        CompleteHire();
        Changed?.Invoke();
        return true;
    }

    internal void CompleteHire()
    {
        GameAudio.Play(GameSound.Hire);
        ResourceManager.Instance.AddResource(ResourceType.ResortValue, hireResortValue);
        GamePersistence.Instance?.SaveNow();
    }

    public bool RecruitAndAssign(BuildingService building)
    {
        if (building == null || CountIn(building) >= GetMaxWorkersFor(building))
            return false;

        Worker worker = new Worker { building = building };
        workers.Add(worker);

        building.SetWorkers(CountIn(building));
        Changed?.Invoke();

        return true;
    }

    private void AssignFreeWorkersToBuiltBuildings()
    {
        if (FreeCount == 0) return;

        var built = GetOrderedBuildings(FindObjectsByType<BuildingService>(FindObjectsSortMode.None));
        bool anyAssigned = false;

        foreach (var w in workers)
        {
            if (w == null || !w.IsFree) continue;
            foreach (var b in built)
            {
                if (CountIn(b) < GetMaxWorkersFor(b))
                {
                    w.building = b;
                    b.SetWorkers(CountIn(b));
                    anyAssigned = true;
                    break;
                }
            }
        }

        if (anyAssigned)
            Changed?.Invoke();
    }

    public static List<BuildingService> GetOrderedBuildings(IEnumerable<BuildingService> source)
    {
        var result = new List<BuildingService>();
        if (source == null) return result;

        foreach (var s in source)
        {
            if (s == null) continue;
            var info = s.GetComponentInChildren<BuildingInfo>(true);
            if (info == null || !info.isBuilt || info.IsSpa || s.MaxWorkers <= 0) continue;
            result.Add(s);
        }

        result.Sort((a, b) => GetNeedSortOrder(a.Need).CompareTo(GetNeedSortOrder(b.Need)));
        return result;
    }

    public static int GetNeedSortOrder(NeedType need) => need switch
    {
        NeedType.Rooms => 0,
        NeedType.Food => 1,
        NeedType.Drinks => 2,
        NeedType.Relax => 3,
        NeedType.OceanView => 4,
        _ => 5
    };

    public static VipRequiredRole GetManagerRoleForNeed(NeedType need) => need switch
    {
        NeedType.Rooms => VipRequiredRole.Receptionist,
        NeedType.Food => VipRequiredRole.Chef,
        NeedType.Drinks => VipRequiredRole.Bartender,
        NeedType.Relax => VipRequiredRole.Lifeguard,
        NeedType.OceanView => VipRequiredRole.Bellhop,
        _ => VipRequiredRole.None
    };

    // =====================================================
    // VIP ŠPECIALISTI (BUTLER / CAPTAIN) & JEDNOTNÉ ROLE
    // =====================================================

    public SpecialistData GetSpecialist(VipRequiredRole role)
    {
        EnsureDefaultSpecialists();
        foreach (var s in specialists)
            if (s != null && s.role == role)
                return s;
        return null;
    }

    public bool IsSpecialistRole(VipRequiredRole role) =>
        role == VipRequiredRole.Butler || role == VipRequiredRole.Captain || GetSpecialist(role) != null;

    public bool HasSpecialist(VipRequiredRole role)
    {
        var s = GetSpecialist(role);
        return s != null && s.hired;
    }

    public int GetSpecialistHireCost(VipRequiredRole role)
    {
        var s = GetSpecialist(role);
        return s != null ? Mathf.Max(0, s.hireCost) : 0;
    }

    public string GetSpecialistName(VipRequiredRole role)
    {
        var s = GetSpecialist(role);
        return s != null && !string.IsNullOrWhiteSpace(s.displayName)
            ? s.displayName
            : GetRoleDisplayName(role);
    }

    public bool CanHireSpecialist(VipRequiredRole role, ResourceType currency = ResourceType.Coins)
    {
        if (currency != ResourceType.Coins && currency != ResourceType.Gems) return false;
        var specialist = GetSpecialist(role);
        if (specialist == null || specialist.hired || !HiringOpen()) return false;
        int cost = currency == ResourceType.Gems ? specialist.gemPrice : specialist.hireCost;
        return ResourceManager.Instance != null && ResourceManager.Instance.HasEnough(currency, cost);
    }

    public bool TryHireSpecialist(VipRequiredRole role, ResourceType currency = ResourceType.Coins)
    {
        if (!CanHireSpecialist(role, currency)) return false;
        var specialist = GetSpecialist(role);
        int cost = currency == ResourceType.Gems ? specialist.gemPrice : specialist.hireCost;
        specialist.hired = true;
        if (cost > 0 && !ResourceManager.Instance.SpendResource(currency, cost))
        {
            specialist.hired = false;
            return false;
        }
        CompleteHire();
        SpecialistsChanged?.Invoke();
        Changed?.Invoke();
        return true;
    }

    /// <summary>Najatie špecialistu podľa ID/mena (napr. "Butler" alebo "Captain").</summary>
    public bool TryHireSpecialist(string roleName)
    {
        if (string.IsNullOrWhiteSpace(roleName)) return false;
        if (Enum.TryParse<VipRequiredRole>(roleName.Trim(), true, out var role) && IsSpecialistRole(role))
            return TryHireSpecialist(role);

        foreach (var s in specialists)
            if (s != null && string.Equals(s.displayName, roleName.Trim(), StringComparison.OrdinalIgnoreCase))
                return TryHireSpecialist(s.role);

        return false;
    }

    public bool TryHireButler() => TryHireSpecialist(VipRequiredRole.Butler);
    public bool TryHireCaptain() => TryHireSpecialist(VipRequiredRole.Captain);

    public void HireButler() => TryHireButler();
    public void HireCaptain() => TryHireCaptain();

    /// <summary>Pre kolegov: odomkne/označí najatého manažéra alebo rolu.</summary>
    public void SetRoleUnlocked(VipRequiredRole role, bool unlocked)
    {
        if (role == VipRequiredRole.None) return;

        var spec = GetSpecialist(role);
        if (spec != null)
        {
            if (spec.hired == unlocked) return;
            spec.hired = unlocked;
        }
        else
        {
            bool changed = unlocked ? unlockedRoles.Add(role) : unlockedRoles.Remove(role);
            if (!changed) return;
        }

        SpecialistsChanged?.Invoke();
        Changed?.Invoke();
    }

    /// <summary>Jeden jednotný spôsob kontroly pre špecialistu, manažéra aj Spa.</summary>
    public bool IsRoleAvailable(VipRequiredRole role)
    {
        switch (role)
        {
            case VipRequiredRole.None:
                return true;

            case VipRequiredRole.Butler:
            case VipRequiredRole.Captain:
                return HasSpecialist(role);

            case VipRequiredRole.Spa:
                return IsSpaBuilt();

            default:
                if (unlockedRoles.Contains(role)) return true;
                foreach (var building in FindObjectsByType<BuildingService>(FindObjectsSortMode.None))
                    if (building.HasManager && GetManagerRoleForNeed(building.Need) == role)
                        return true;
                return false;
        }
    }

    public static bool IsSpaBuilt()
    {
        var infos = FindObjectsByType<BuildingInfo>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var info in infos)
        {
            if (info != null && info.IsSpa)
                return info.isBuilt && info.gameObject.activeInHierarchy;
        }

        var spots = FindObjectsByType<BuildingSpot>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var spot in spots)
        {
            if (spot != null && spot.gameObject.name.IndexOf("spa", StringComparison.OrdinalIgnoreCase) >= 0)
                return spot.isOccupied;
        }

        var shuttle = FindFirstObjectByType<SpaBoatShuttle>(FindObjectsInactive.Include);
        if (shuttle != null)
            return shuttle.gameObject.activeInHierarchy;

        return false;
    }

    public static string GetRoleDisplayName(VipRequiredRole role) => role switch
    {
        VipRequiredRole.Butler => "Butler",
        VipRequiredRole.Captain => "Captain",
        VipRequiredRole.Receptionist => "Receptionist",
        VipRequiredRole.Chef => "Chef",
        VipRequiredRole.Bartender => "Bartender",
        VipRequiredRole.Lifeguard => "Lifeguard",
        VipRequiredRole.Bellhop => "Bellhop",
        VipRequiredRole.Spa => "Spa",
        _ => string.Empty
    };

    public string CaptureSaveJson()
    {
        var save = new SpecialistsSaveData();
        EnsureDefaultSpecialists();
        foreach (var s in specialists)
            if (s != null && s.hired)
                save.hiredRoles.Add((int)s.role);
        return JsonUtility.ToJson(save);
    }

    public void RestoreSaveJson(string json)
    {
        EnsureDefaultSpecialists();
        foreach (var s in specialists)
            if (s != null) s.hired = false;

        if (!string.IsNullOrWhiteSpace(json))
        {
            var save = JsonUtility.FromJson<SpecialistsSaveData>(json);
            if (save != null && save.hiredRoles != null)
            {
                foreach (int roleValue in save.hiredRoles)
                {
                    var role = (VipRequiredRole)roleValue;
                    var spec = GetSpecialist(role);
                    if (spec != null) spec.hired = true;
                }
            }
        }

        SpecialistsChanged?.Invoke();
        Changed?.Invoke();
    }
}