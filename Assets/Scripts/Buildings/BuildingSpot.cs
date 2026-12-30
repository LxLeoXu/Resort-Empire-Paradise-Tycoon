using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class BuildingSpot : MonoBehaviour
{
    [Header("UI Okno S9")]
    [SerializeField] private GameObject s9Window;

    [Header("Nastavenia budovy pre S9 (fallback ak chýba GameBalanceConfig)")]
    [SerializeField] private string areaTitle = "The Luxury Pool";
    [SerializeField] private Sprite areaPreview;
    [SerializeField] private string demandAdded = "Relax Demand";
    [SerializeField] private int unlockCost = 1200;

    [Header("Odomknutie reputáciou (fallback)")]
    [SerializeField, Min(0)] private int requiredReputation = 100;
    [HideInInspector][SerializeField] private int requiredWave = 3;

    [Header("Zoznam dostupných budov (Prefaby)")]
    public List<GameObject> buildingPrefabs = new List<GameObject>();

    [Header("Hodnota rezortu (fallback)")]
    [SerializeField] private int resortValueGain = 100;

    [Header("Workers (fallback)")]
    [SerializeField] private bool grantWorkerOnBuild = true;

    [Header("Stav miesta")]
    public bool isOccupied = false;

    [Header("Vzhľad staveniska")]
    [SerializeField] private SpriteRenderer plusSprite;
    [SerializeField] private UnityEngine.UI.Image plusImage;
    [SerializeField] private Color lockedColor = new Color(0.55f, 0.55f, 0.55f, 1f);
    private Color originalSpriteColor = Color.white;
    private Color originalImageColor = Color.white;
    private Canvas[] spotCanvases;
    private GameObject spawnedBuilding;

    private bool purchaseInProgress;
    private WaveManager waveManager;
    private ResourceManager observedResources;
    private Renderer[] allRenderers;
    private Collider2D[] allColliders;
    private AreaUnlockUI areaUnlockUI;

    private GameBalanceConfig.AreaUnlockConfig FindAreaConfig()
    {
        var cfg = GameBalanceConfig.Instance;
        if (cfg == null) return null;

        if (GameBalanceConfig.NormalizeId(areaTitle) == "bungalow")
            return cfg.GetAreaUnlockConfig("bungalows");
        var direct = cfg.GetAreaUnlockConfig(areaTitle);
        if (direct != null) return direct;

        var byName = cfg.GetAreaUnlockConfig(gameObject.name);
        if (byName != null) return byName;

        string titleNorm = GameBalanceConfig.NormalizeId(areaTitle);
        string nameNorm = GameBalanceConfig.NormalizeId(gameObject.name);
        if (cfg.areaUnlocks != null)
        {
            for (int i = 0; i < cfg.areaUnlocks.Count; i++)
            {
                var a = cfg.areaUnlocks[i];
                if (a == null) continue;
                string idNorm = GameBalanceConfig.NormalizeId(a.areaId);
                if (!string.IsNullOrEmpty(idNorm) &&
                    (titleNorm.Contains(idNorm) || nameNorm.Contains(idNorm)))
                    return a;
            }
        }

        if (buildingPrefabs != null && buildingPrefabs.Count > 0 && buildingPrefabs[0] != null)
        {
            var info = buildingPrefabs[0].GetComponentInChildren<BuildingInfo>(true);
            if (info != null)
            {
                if (info.IsSpa) return cfg.GetAreaUnlockConfig("spa");
                string needId = GameBalanceConfig.BuildingIdForNeed(info.offeredNeed);
                if (!string.IsNullOrEmpty(needId)) return cfg.GetAreaUnlockConfig(needId);
            }
        }

        return null;
    }

    private int EffectiveUnlockCost
    {
        get
        {
            var area = FindAreaConfig();
            return area != null ? Mathf.Max(0, area.coinCost) : unlockCost;
        }
    }

    private int EffectiveRequiredReputation
    {
        get
        {
            var area = FindAreaConfig();
            return area != null ? Mathf.Max(0, area.unlockReputationThreshold) : requiredReputation;
        }
    }

    private int EffectiveRequiredWave
    {
        get
        {
            var area = FindAreaConfig();
            return area != null ? Mathf.Max(1, area.unlockAfterWave) : requiredWave;
        }
    }

    private int EffectiveResortValueGain
    {
        get
        {
            var area = FindAreaConfig();
            return area != null ? Mathf.Max(0, area.resortValueOnUnlock) : resortValueGain;
        }
    }

    private int EffectiveWorkersToGrant
    {
        get
        {
            var area = FindAreaConfig();
            if (area != null) return Mathf.Max(0, area.workersIncluded);
            return grantWorkerOnBuild ? 1 : 0;
        }
    }

    private void Awake()
    {
        allRenderers = GetComponentsInChildren<Renderer>(true);
        allColliders = GetComponentsInChildren<Collider2D>(true);
        spotCanvases = GetComponentsInChildren<Canvas>(true);

        if (s9Window != null)
            areaUnlockUI = s9Window.GetComponent<AreaUnlockUI>();
        if (plusSprite != null) originalSpriteColor = plusSprite.color;
        if (plusImage != null) originalImageColor = plusImage.color;
    }

    private void OnEnable()
    {
        if (waveManager != null && waveManager.Session != null)
            UpdateSpotVisual();
    }

    private void Start()
    {
        waveManager = FindObjectOfType<WaveManager>();

        if (waveManager != null && waveManager.Session != null)
        {
            waveManager.Session.StateChanged += UpdateSpotVisual;
            waveManager.Session.WaveStarted += OnWaveStarted;
            waveManager.Session.WaveEnded += OnWaveEnded;
            SetSpotActive(!isOccupied && waveManager.Session.State != WaveState.Running);
        }

        observedResources = ResourceManager.Instance;
        if (observedResources != null)
            observedResources.OnResourceChanged += OnResourceChanged;

        UpdateSpotVisual();
    }

    private void OnDestroy()
    {
        if (waveManager != null && waveManager.Session != null)
        {
            waveManager.Session.StateChanged -= UpdateSpotVisual;
            waveManager.Session.WaveStarted -= OnWaveStarted;
            waveManager.Session.WaveEnded -= OnWaveEnded;
        }

        if (observedResources != null)
            observedResources.OnResourceChanged -= OnResourceChanged;
    }

    private void OnResourceChanged(ResourceType type, int amount)
    {
        if (type == ResourceType.Reputation)
            UpdateSpotVisual();
    }

    private void UpdateSpotVisual()
    {
        bool unlocked = IsAreaUnlocked();
        if (plusSprite != null) plusSprite.color = unlocked ? originalSpriteColor : lockedColor;
        if (plusImage != null) plusImage.color = unlocked ? originalImageColor : lockedColor;
    }

    private void OnWaveStarted(int waveNumber) => SetSpotActive(false);

    private void OnWaveEnded(int waveNumber)
    {
        if (!isOccupied)
        {
            SetSpotActive(true);
            UpdateSpotVisual();
        }
    }

    private void SetSpotActive(bool active)
    {
        foreach (var canvas in spotCanvases)
            if (canvas != null) canvas.enabled = active;
        foreach (var r in allRenderers)
            if (r != null) r.enabled = active;
        foreach (var c in allColliders)
            if (c != null) c.enabled = active;
    }

    private void OnMouseDown() => OpenS9();

    public void OpenS9() => OpenS9(null);

    public void OpenS9(System.Action onShown)
    {
        if (waveManager != null && waveManager.Session != null && waveManager.Session.State == WaveState.Running)
        {
            Debug.LogWarning("Počas bežiacej vlny sa nedá stavať!");
            return;
        }

        if (isOccupied) return;

        if (gameObject.activeInHierarchy)
        {
            ModalWindow.ReserveTransition();
            StartCoroutine(OpenS9Routine(onShown));
        }
        else
            DoOpenS9(onShown);
    }

    private IEnumerator OpenS9Routine(System.Action onShown)
    {
        yield return null;
        DoOpenS9(onShown);
    }

    private void DoOpenS9(System.Action onShown)
    {
        if (isOccupied || waveManager?.Session?.State == WaveState.Running) return;
        if (s9Window != null)
        {
            if (areaUnlockUI == null)
                areaUnlockUI = s9Window.GetComponent<AreaUnlockUI>();

            if (areaUnlockUI != null)
            {
                int coins = ResourceManager.Instance != null
                    ? ResourceManager.Instance.GetResource(ResourceType.Coins)
                    : 0;

                areaUnlockUI.Setup(
                    areaTitle,
                    areaPreview,
                    demandAdded,
                    EffectiveUnlockCost,
                    isOccupied,
                    CanBuyNow(),
                    coins,
                    HandleBuyAndBuild);
            }

            ModalWindow modal = s9Window.GetComponent<ModalWindow>();
            if (modal != null) modal.Open();
            else s9Window.SetActive(true);
            if (s9Window.activeInHierarchy) onShown?.Invoke();

            Debug.Log($"<color=green>[S9 OTVORENÉ]</color> Otvorené S9 pre {areaTitle}");
        }
        else
        {
            Debug.LogError("BuildingSpot nemá priradené s9Window!", this);
        }
    }

    private void HandleBuyAndBuild()
    {
        BuildFirstBuilding();
        if (!isOccupied) return;

        if (s9Window != null)
        {
            ModalWindow modal = s9Window.GetComponent<ModalWindow>();
            if (modal != null) modal.Close();
            else s9Window.SetActive(false);
        }
    }

    public string UnlockAreaId => FindAreaConfig()?.areaId;
    public bool CanOfferUnlock => !isOccupied && s9Window != null && IsAreaUnlocked();

    private bool IsAreaUnlocked()
    {
        var cfg = GameBalanceConfig.Instance;
        if (cfg != null && !cfg.useReputationGatesForUnlocks)
        {
            int completedWaves = 0;
            if (waveManager != null && waveManager.Session != null)
            {
                completedWaves = waveManager.Session.State == WaveState.Running
                    ? waveManager.Session.WaveNumber - 1
                    : waveManager.Session.WaveNumber;
            }
            return completedWaves >= EffectiveRequiredWave;
        }

        return ResourceManager.Instance != null &&
               ResourceManager.Instance.GetResource(ResourceType.Reputation) >= EffectiveRequiredReputation;
    }

    private bool CanBuyNow()
    {
        if (GamePersistence.IsRestoring || waveManager == null ||
            waveManager.Session == null || waveManager.Session.State == WaveState.Running)
            return false;
        return IsAreaUnlocked();
    }

    public void BuildBuilding(int buildingIndex)
    {
        if (purchaseInProgress || isOccupied || !CanBuyNow())
            return;

        var resources = ResourceManager.Instance;
        int cost = EffectiveUnlockCost;
        int workersToGrant = EffectiveWorkersToGrant;
        int rvGain = EffectiveResortValueGain;

        if (resources == null || cost < 0)
            return;

        if (buildingPrefabs == null ||
            buildingIndex < 0 ||
            buildingIndex >= buildingPrefabs.Count ||
            buildingPrefabs[buildingIndex] == null)
        {
            Debug.LogError("Chýba platný prefab budovy!", this);
            return;
        }

        GameObject prefab = buildingPrefabs[buildingIndex];
        BuildingInfo prefabInfo = prefab.GetComponentInChildren<BuildingInfo>(true);
        BuildingService prefabService = prefab.GetComponentInChildren<BuildingService>(true);

        if (prefabInfo == null || (workersToGrant > 0 && prefabService == null))
        {
            Debug.LogError("Prefab budovy nemá potrebný BuildingInfo alebo BuildingService!", this);
            return;
        }

        purchaseInProgress = true;

        try
        {
            if (cost > 0 && !resources.SpendResource(ResourceType.Coins, cost))
                return;

            try
            {
                spawnedBuilding = Instantiate(prefab, transform.position, Quaternion.identity);
            }
            catch
            {
                if (cost > 0) resources.AddResource(ResourceType.Coins, cost);
                throw;
            }

            BuildingInfo info = spawnedBuilding.GetComponentInChildren<BuildingInfo>(true);
            info.isBuilt = true;

            if (workersToGrant > 0)
            {
                BuildingService service = spawnedBuilding.GetComponentInChildren<BuildingService>(true);
                int granted = 0;

                if (service != null && WorkerRoster.Instance != null)
                {
                    for (int i = 0; i < workersToGrant; i++)
                    {
                        if (WorkerRoster.Instance.RecruitAndAssign(service))
                            granted++;
                        else
                            break;
                    }
                }

                if (granted == 0)
                {
                    Debug.LogError("Nepodarilo sa pridať pracovníka. Nákup bol zrušený.", this);
                    Destroy(spawnedBuilding);
                    spawnedBuilding = null;
                    if (cost > 0) resources.AddResource(ResourceType.Coins, cost);
                    return;
                }
            }

            builtPrefabIndex = buildingIndex;
            isOccupied = true;

            if (rvGain > 0)
                resources.AddResource(ResourceType.ResortValue, rvGain);

            gameObject.SetActive(false);
            GameAudio.Play(GameSound.Build);
            GamePersistence.Instance?.SaveNow();

            Debug.Log($"<color=green>[POSTAVENÉ]</color> {spawnedBuilding.name} bola úspešne postavená!");
        }
        finally
        {
            purchaseInProgress = false;
        }
    }

    public void BuildFirstBuilding() => BuildBuilding(0);
    public void BuildSecondBuilding() => BuildBuilding(1);
    public void BuildThirdBuilding() => BuildBuilding(2);
}