using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class BuildingSpot : MonoBehaviour
{
    [Header("UI Okno S9")]
    [Tooltip("Sem pretiahni objekt S9_AreaUnlock z Canvasu")]
    [SerializeField] private GameObject s9Window;

    [Header("Nastavenia budovy pre S9")]
    [SerializeField] private string areaTitle = "The Luxury Pool";
    [SerializeField] private Sprite areaPreview;
    [SerializeField] private string demandAdded = "Relax Demand";
    [SerializeField] private int unlockCost = 1200;

    [Header("Odomknutie reputáciou")]
    [Tooltip("Koľko reputácie treba na odomknutie tohto staveniska.")]
    [SerializeField, Min(0)] private int requiredReputation = 100;
    [HideInInspector][SerializeField] private int requiredWave = 3;

    [Header("Zoznam dostupných budov (Prefaby)")]
    public List<GameObject> buildingPrefabs = new List<GameObject>();

    [Header("Hodnota rezortu")]
    [SerializeField] private int resortValueGain = 100;

    [Header("Workers")]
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

        if (waveManager != null &&
            waveManager.Session != null)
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
        if (waveManager != null &&
            waveManager.Session != null)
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

    private void OnWaveStarted(int waveNumber)
    {
        SetSpotActive(false);
    }

    private void OnWaveEnded(int waveNumber)
    {
        if (!isOccupied)
            SetSpotActive(true);
    }

    private void SetSpotActive(bool active)
    {
        foreach (var canvas in spotCanvases)
            if (canvas != null) canvas.enabled = active;

        foreach (var r in allRenderers)
        {
            if (r != null)
                r.enabled = active;
        }

        foreach (var c in allColliders)
        {
            if (c != null)
                c.enabled = active;
        }
    }

    private void OnMouseDown()
    {
        OpenS9();
    }

    public void OpenS9()
    {
        if (waveManager != null &&
            waveManager.Session != null &&
            waveManager.Session.State == WaveState.Running)
        {
            Debug.LogWarning(
                "Počas bežiacej vlny sa nedá stavať!");

            return;
        }

        if (isOccupied)
            return;

        if (gameObject.activeInHierarchy)
        {
            StartCoroutine(OpenS9Routine());
        }
        else
        {
            DoOpenS9();
        }
    }

    private IEnumerator OpenS9Routine()
    {
        yield return null;
        DoOpenS9();
    }

    private void DoOpenS9()
    {
        if (s9Window != null)
        {
            if (areaUnlockUI == null)
                areaUnlockUI = s9Window.GetComponent<AreaUnlockUI>();

            if (areaUnlockUI != null)
            {
                int coins = ResourceManager.Instance != null
                    ? ResourceManager.Instance.GetResource(ResourceType.Coins)
                    : 0;

                bool isEligible = CanBuyNow();

                areaUnlockUI.Setup(
                    areaTitle,
                    areaPreview,
                    demandAdded,
                    unlockCost,
                    isOccupied,
                    isEligible,
                    coins,
                    HandleBuyAndBuild);
            }

            ModalWindow modal =
                s9Window.GetComponent<ModalWindow>();

            if (modal != null)
                modal.Open();
            else
                s9Window.SetActive(true);

            Debug.Log(
                $"<color=green>[S9 OTVORENÉ]</color> Otvorené S9 pre {areaTitle}");
        }
        else
        {
            Debug.LogError(
                "BuildingSpot nemá priradené s9Window!",
                this);
        }
    }

    private void HandleBuyAndBuild()
    {
        BuildFirstBuilding();

        if (!isOccupied)
            return;

        if (s9Window != null)
        {
            ModalWindow modal =
                s9Window.GetComponent<ModalWindow>();

            if (modal != null)
                modal.Close();
            else
                s9Window.SetActive(false);
        }
    }

    private bool IsAreaUnlocked()
    {
        return ResourceManager.Instance != null &&
               ResourceManager.Instance.GetResource(ResourceType.Reputation) >= requiredReputation;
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
        if (purchaseInProgress ||
            isOccupied ||
            !CanBuyNow())
            return;

        var resources = ResourceManager.Instance;

        if (resources == null || unlockCost <= 0)
            return;

        if (buildingPrefabs == null ||
            buildingIndex < 0 ||
            buildingIndex >= buildingPrefabs.Count ||
            buildingPrefabs[buildingIndex] == null)
        {
            Debug.LogError(
                "Chýba platný prefab budovy!",
                this);

            return;
        }

        GameObject prefab = buildingPrefabs[buildingIndex];

        BuildingInfo prefabInfo =
            prefab.GetComponentInChildren<BuildingInfo>(true);

        BuildingService prefabService =
            prefab.GetComponentInChildren<BuildingService>(true);

        if (prefabInfo == null ||
            (grantWorkerOnBuild && prefabService == null))
        {
            Debug.LogError(
                "Prefab budovy nemá potrebný BuildingInfo alebo BuildingService!",
                this);

            return;
        }

        purchaseInProgress = true;

        try
        {
            if (!resources.SpendResource(
                ResourceType.Coins,
                unlockCost))
                return;

            try
            {
                spawnedBuilding = Instantiate(
                    prefab,
                    transform.position,
                    Quaternion.identity);
            }
            catch
            {
                resources.AddResource(
                    ResourceType.Coins,
                    unlockCost);

                throw;
            }

            BuildingInfo info =
                spawnedBuilding.GetComponentInChildren<BuildingInfo>(true);

            info.isBuilt = true;

            if (grantWorkerOnBuild)
            {
                BuildingService service =
                    spawnedBuilding.GetComponentInChildren<BuildingService>(true);

                if (service == null || WorkerRoster.Instance == null ||
                    !WorkerRoster.Instance.RecruitAndAssign(service))
                {
                    Debug.LogError(
                        "Nepodarilo sa pridať pracovníka. Nákup bol zrušený.",
                        this);

                    Destroy(spawnedBuilding);
                    spawnedBuilding = null;

                    resources.AddResource(
                        ResourceType.Coins,
                        unlockCost);

                    return;
                }
            }

            builtPrefabIndex = buildingIndex;
            isOccupied = true;

            resources.AddResource(
                ResourceType.ResortValue,
                resortValueGain);

            gameObject.SetActive(false);
            GameAudio.Play(GameSound.Build);

            GamePersistence.Instance?.SaveNow();

            Debug.Log(
                $"<color=green>[POSTAVENÉ]</color> {spawnedBuilding.name} bola úspešne postavená!");
        }
        finally
        {
            purchaseInProgress = false;
        }
    }

    public void BuildFirstBuilding()
    {
        BuildBuilding(0);
    }

    public void BuildSecondBuilding()
    {
        BuildBuilding(1);
    }

    public void BuildThirdBuilding()
    {
        BuildBuilding(2);
    }
}