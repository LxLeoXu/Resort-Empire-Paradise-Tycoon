using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

[RequireComponent(typeof(ModalWindow))]
public class UpgradeModalUI : MonoBehaviour, IGameSaveParticipant
{
    [Header("BuildingCard")]
    [SerializeField] private Image buildingIcon;
    [SerializeField] private TextMeshProUGUI buildingTitle;
    [SerializeField] private TextMeshProUGUI buildingDescription;

    [Header("Capacity")]
    [SerializeField] private TextMeshProUGUI capacityLabel;
    [SerializeField] private TextMeshProUGUI capacityBefore;
    [SerializeField] private TextMeshProUGUI capacityAfter;

    [Header("Worker Slots")]
    [SerializeField] private TextMeshProUGUI slotsBefore;
    [SerializeField] private TextMeshProUGUI slotsAfter;

    [Header("Quality")]
    [SerializeField] private TextMeshProUGUI qualityLabel;
    [SerializeField] private TextMeshProUGUI qualityBefore;
    [SerializeField] private TextMeshProUGUI qualityAfter;

    [Header("Resources")]
    [SerializeField] private TextMeshProUGUI costText;
    [SerializeField] private TextMeshProUGUI materialCostText;
    [SerializeField] private TextMeshProUGUI resortValueText;
    [SerializeField] private TextMeshProUGUI missingCoinsText;

    [Header("VIP Špecialisti")]
    [SerializeField] private Button hireButlerButton;
    [SerializeField] private Button hireCaptainButton;

    [Header("Buttons")]
    [SerializeField] private Button upgradeButton;
    [SerializeField] private Button laterButton;
    [SerializeField] private Sprite mainButtonSprite, secondaryButtonSprite;

    [Header("Recommendation presentation")]
    [SerializeField] private TextMeshProUGUI windowTitle;
    [SerializeField] private RectTransform windowRect;
    [SerializeField] private GameObject[] upgradeOnlyContent;
    [SerializeField] private GameObject noUpgradeContent;
    [SerializeField] private TextMeshProUGUI laterButtonLabel;
    private bool presentationCaptured;
    private TMP_Text messageLabel, upgradeButtonLabel;
    private bool[] originalContentVisible;

    [Header("Hiring")]
    [SerializeField] private Button buildingSelector, hireWorkerButton, hireManagerButton, managerGemsButton;
    [SerializeField] private Button butlerGemsButton, captainGemsButton;
    [SerializeField] private Image managerPortrait;
    [SerializeField] private TMP_Text workerNote, managerName, managerNote;
    private string managerNameDefault, managerNoteDefault;
    private BuildingService staffBuilding;
    private readonly System.Collections.Generic.List<BuildingService> staffBuildings = new();

    [Header("S9 Area Unlock Reťazec")]
    [SerializeField] private WaveManager waveManager;
    [SerializeField] private BuildingSpot poolSpot;
    [SerializeField] private BuildingSpot bungalowsSpot;

    private bool purchaseInProgress, purchaseCompleted;
    private ResourceManager observedResources;
    private WorkerRoster observedRoster;
    private WaveSession observedSession;
    private ModalWindow modalWindow;
    private BuildingInfo targetBuilding;
    public BuildingInfo TargetBuilding => targetBuilding;
    private BuildingSpot spotToOpenAfterClose;
    [System.Serializable]
    private sealed class Offers { public bool pool, bungalows; }
    private Offers offered = new();
    public string SaveKey => "area-offers.v1";
    public string CaptureSaveJson() => JsonUtility.ToJson(offered);
    public void RestoreSaveJson(string json) => offered = JsonUtility.FromJson<Offers>(json) ?? new Offers();

    private void Awake()
    {
        modalWindow = GetComponent<ModalWindow>();
        CapturePresentation();

        if (laterButton != null)
            laterButton.onClick.AddListener(OnLaterClicked);

        if (upgradeButton != null)
            upgradeButton.onClick.AddListener(OnUpgradeClicked);

        if (hireButlerButton != null)
            hireButlerButton.onClick.AddListener(OnHireButlerClicked);

        if (hireCaptainButton != null)
            hireCaptainButton.onClick.AddListener(OnHireCaptainClicked);

        if (buildingSelector != null) buildingSelector.onClick.AddListener(SelectNextBuilding);
        if (hireWorkerButton != null) hireWorkerButton.onClick.AddListener(() => WorkerRoster.Instance.TryHireWorker(staffBuilding));
        if (hireManagerButton != null) hireManagerButton.onClick.AddListener(() => HireManager(ResourceType.Coins));
        if (managerGemsButton != null) managerGemsButton.onClick.AddListener(() => HireManager(ResourceType.Gems));
        if (butlerGemsButton != null) butlerGemsButton.onClick.AddListener(() => WorkerRoster.Instance.TryHireSpecialist(VipRequiredRole.Butler, ResourceType.Gems));
        if (captainGemsButton != null) captainGemsButton.onClick.AddListener(() => WorkerRoster.Instance.TryHireSpecialist(VipRequiredRole.Captain, ResourceType.Gems));
        FindReferencesIfMissing();
    }

    private void CapturePresentation()
    {
        if (presentationCaptured) return;
        presentationCaptured = true;
        if (noUpgradeContent != null) messageLabel = noUpgradeContent.GetComponent<TMP_Text>();
        if (upgradeButton != null) upgradeButtonLabel = upgradeButton.GetComponentInChildren<TMP_Text>(true);
        if (managerName != null) managerNameDefault = managerName.text;
        if (managerNote != null) managerNoteDefault = managerNote.text;
        originalContentVisible = new bool[upgradeOnlyContent != null ? upgradeOnlyContent.Length : 0];
        for (int i = 0; i < originalContentVisible.Length; i++)
            originalContentVisible[i] = upgradeOnlyContent[i] != null && upgradeOnlyContent[i].activeSelf;
    }

    private void SetRecommendationPresentation(bool hasRecommendation)
    {
        CapturePresentation();
        for (int i = 0; i < originalContentVisible.Length; i++)
            if (upgradeOnlyContent[i] != null) upgradeOnlyContent[i].SetActive(hasRecommendation && originalContentVisible[i]);
        if (upgradeButton != null) upgradeButton.gameObject.SetActive(hasRecommendation);
        // V okne je vždy jedno hlavné tlačidlo: bez ponuky vylepšenia je ním Continue.
        if (laterButton != null && mainButtonSprite != null && secondaryButtonSprite != null)
            laterButton.image.sprite = hasRecommendation ? secondaryButtonSprite : mainButtonSprite;
        if (noUpgradeContent != null) noUpgradeContent.SetActive(!hasRecommendation);
    }

    private void FindReferencesIfMissing()
    {
        if (waveManager == null) waveManager = FindObjectOfType<WaveManager>();
        if (poolSpot == null || bungalowsSpot == null)
        {
            BuildingSpot[] spots = FindObjectsOfType<BuildingSpot>(true);
            foreach (var s in spots)
            {
                string area = s.UnlockAreaId ?? s.gameObject.name.ToLowerInvariant();
                if (area.Contains("pool")) poolSpot = s;
                else if (area.Contains("bungal")) bungalowsSpot = s;
            }
        }
    }

    /// <summary>
    /// Spustí sa VŽDY, keď sa S5 zatvorí (Upgrade, Later, alebo klik mimo okna)
    /// </summary>
    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
        observedResources = ResourceManager.Instance;
        if (observedResources != null) observedResources.OnResourceChanged += OnResourceChanged;
        observedSession = waveManager != null ? waveManager.Session : null;
        if (observedSession != null) observedSession.StateChanged += RefreshHiringButtons;
        observedRoster = WorkerRoster.Instance;
        if (observedRoster != null) observedRoster.Changed += RefreshHiringButtons;
        RefreshAffordability();
        RefreshHiringButtons();
    }

    private void OnResourceChanged(ResourceType type, int amount)
    {
        if (type == ResourceType.Coins || type == ResourceType.Materials)
            RefreshAffordability();
        if (type == ResourceType.Coins || type == ResourceType.Gems) RefreshHiringButtons();
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        if (observedResources != null) observedResources.OnResourceChanged -= OnResourceChanged;
        observedResources = null;
        if (observedRoster != null) observedRoster.Changed -= RefreshHiringButtons;
        observedRoster = null;
        if (observedSession != null) observedSession.StateChanged -= RefreshHiringButtons;
        observedSession = null;
        targetBuilding = null;
        if (spotToOpenAfterClose != null)
        {
            BuildingSpot target = spotToOpenAfterClose;
            spotToOpenAfterClose = null;

            Debug.Log($"<color=yellow>[S5 ZATVORENÉ]</color> Otváram S9 pre: {target.gameObject.name}");
            if (!target.CanOfferUnlock || GamePersistence.IsRestoring || !gameObject.scene.isLoaded) return;
            target.OpenS9(() =>
            {
                if (target == poolSpot) offered.pool = true;
                else if (target == bungalowsSpot) offered.bungalows = true;
                GamePersistence.Instance?.SaveNow();
            });
        }
    }

    public void OpenRecommended()
    {
        FindReferencesIfMissing();

        CheckIfShouldQueueS9();

        // SCRUM-38: only a measured bottleneck may create a recommendation.
        BuildingInfo[] allBuildings = FindObjectsOfType<BuildingInfo>();
        BuildingInfo bestCandidate = null;
        NeedType recommended = waveManager != null && waveManager.Session != null ? waveManager.Session.GetRecommendedNeed() : NeedType.None;

        foreach (var b in allBuildings)
        {
            if (b != null && b.isBuilt && b.offeredNeed == recommended && recommended != NeedType.None)
            {
                bestCandidate = b;
                break;
            }
        }

        OpenForBuilding(bestCandidate);
    }

    private void CheckIfShouldQueueS9()
    {
        spotToOpenAfterClose = null;
        if (!offered.pool && poolSpot != null && poolSpot.CanOfferUnlock)
            spotToOpenAfterClose = poolSpot;
        else if (!offered.bungalows && bungalowsSpot != null && bungalowsSpot.CanOfferUnlock)
            spotToOpenAfterClose = bungalowsSpot;
    }

    public void OpenForBuilding(BuildingInfo building)
    {
        if (purchaseInProgress) return;
        purchaseCompleted = false;
        staffBuildings.Clear();
        staffBuildings.AddRange(WorkerRoster.GetOrderedBuildings(FindObjectsByType<BuildingService>(FindObjectsSortMode.None)));
        staffBuilding = building == null ? null : staffBuildings.Find(b => b.GetComponentInChildren<BuildingInfo>(true) == building);
        if (staffBuilding == null && building == null && staffBuildings.Count > 0) staffBuilding = staffBuildings[0];
        targetBuilding = building;
        SetRecommendationPresentation(building != null && building.CanUpgrade);
        if (modalWindow != null) modalWindow.Open(); else gameObject.SetActive(true);
        RefreshContent();
    }

    private void OnLocaleChanged(Locale locale) => RefreshContent();

    private void RefreshContent()
    {
        RefreshHiringButtons();

        var building = targetBuilding;
        bool offerUpgrade = building != null && building.CanUpgrade;
        string bName = building == null ? null : GameText.Building(building.offeredNeed, building.buildingName);
        if (laterButtonLabel != null) laterButtonLabel.text = offerUpgrade ? GameText.Get("s5_later", "Later") : GameText.Get("s5_continue", "Continue");
        if (buildingIcon != null) buildingIcon.enabled = building != null && building.buildingIcon != null;
        if (!offerUpgrade)
        {
            bool atMax = building != null && building.currentLevel >= building.EffectiveMaxLevel;
            if (windowTitle != null) windowTitle.text = atMax ? GameText.Get("s5_max_level", "Max level reached") : GameText.Get("s5_no_upgrade_needed", "No upgrade needed");
            if (messageLabel != null)
                messageLabel.text = atMax ? GameText.Get("s5_max_level_message", "{0} is already at its maximum level.", bName) : GameText.Get("s5_no_upgrade_message", "All buildings kept up with demand this wave.");
            if (missingCoinsText != null) missingCoinsText.gameObject.SetActive(false);
            SetRowVisible(slotsBefore, false);
            SetRowVisible(qualityBefore, false);
            SetMaterialCostVisible(false);
            if (upgradeButton != null) upgradeButton.interactable = false;
            RebuildRightSideLayouts();
            return;
        }

        if (windowTitle != null) windowTitle.text = GameText.Get("s5_upgrade_available", "Upgrade available");
        if (upgradeButtonLabel != null) upgradeButtonLabel.text = GameText.Get("s5_upgrade_now", "Upgrade now");
        if (buildingTitle != null) buildingTitle.text = bName;
        if (buildingIcon != null && building.buildingIcon != null) buildingIcon.sprite = building.buildingIcon;

        string description = building.NextCapacity > building.CurrentCapacity
            ? GameText.Get("s5_upgrade_description", "Upgrade to add more seats.")
            : GameText.Get("s5_upgrade_description_slots", "Upgrade to add a worker slot and improve quality.");

        bool slotsIncrease = building.NextWorkerSlots > building.CurrentWorkerSlots;
        bool qualityIncrease = building.NextQualityBonus > building.CurrentQualityBonus;
        SetRowVisible(slotsBefore, slotsIncrease);
        SetRowVisible(capacityBefore, building.NextCapacity > building.CurrentCapacity);
        SetRowVisible(qualityBefore, qualityIncrease);

        if (slotsBefore != null && slotsAfter != null)
        {
            slotsBefore.text = $"{building.CurrentWorkerSlots}";
            slotsAfter.text = $"{building.NextWorkerSlots}";
        }
        else if (slotsIncrease)
        {
            string slotsLine = GameText.Get(
                "s5_worker_slots_change",
                "Worker slots: {0} -> {1}",
                building.CurrentWorkerSlots,
                building.NextWorkerSlots);
            description = $"{description}\n{slotsLine}";
        }

        if (buildingDescription != null)
            buildingDescription.text = description;

        if (capacityLabel != null) capacityLabel.text = GameText.Get("s5_capacity", "{0} Seats", bName);
        if (capacityBefore != null) capacityBefore.text = $"{building.CurrentCapacity}";
        if (capacityAfter != null) capacityAfter.text = $"{building.NextCapacity}";

        if (qualityLabel != null) qualityLabel.text = GameText.Get("s5_quality", "{0} Quality", GameText.Need(building.offeredNeed));
        if (qualityBefore != null) qualityBefore.text = FormatQualityTier(building.currentLevel);
        if (qualityAfter != null) qualityAfter.text = FormatQualityTier(building.currentLevel + 1);

        int cost = building.UpgradeCost;
        int materialCost = building.UpgradeMaterialCost;
        int gain = targetBuilding.ResortValueGain;

        if (materialCostText != null)
        {
            if (costText != null) costText.text = $"{cost}";
            materialCostText.text = $"{materialCost}";
            SetMaterialCostVisible(materialCost > 0);
        }
        else if (costText != null)
        {
            costText.text = materialCost > 0
                ? GameText.Get("s5_cost_coins_materials", "{0} + {1} Materials", cost, materialCost)
                : $"{cost}";
        }

        if (resortValueText != null) resortValueText.text = $"+{gain}";

        RefreshAffordability();
        RebuildRightSideLayouts();
    }

    private void RebuildRightSideLayouts()
    {
        if (!gameObject.activeInHierarchy) return;

        ForceUpdateText(capacityBefore);
        ForceUpdateText(capacityAfter);
        ForceUpdateText(qualityBefore);
        ForceUpdateText(qualityAfter);
        ForceUpdateText(slotsBefore);
        ForceUpdateText(slotsAfter);

        Canvas.ForceUpdateCanvases();
        RebuildParentLayout(capacityBefore);
        RebuildParentLayout(qualityBefore);
        RebuildParentLayout(slotsBefore);

        if (windowRect != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(windowRect);
    }

    private static void ForceUpdateText(TMP_Text text)
    {
        if (text != null && text.gameObject.activeInHierarchy)
            text.ForceMeshUpdate();
    }

    private static void RebuildParentLayout(TMP_Text childText)
    {
        if (childText == null || !childText.gameObject.activeInHierarchy) return;
        var parent = childText.transform.parent as RectTransform;
        if (parent != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(parent);
    }

    // Riadok, v ktorom sa nič nemení (7 -> 7), sa neukazuje.
    private static void SetRowVisible(TMP_Text before, bool visible)
    {
        if (before == null) return;
        Transform row = before.transform.parent != null ? before.transform.parent.parent : null;
        if (row != null) row.gameObject.SetActive(visible);
    }

    private void SetMaterialCostVisible(bool visible)
    {
        if (materialCostText == null) return;
        // Materiály sú vlastná skupina (ikona + číslo) v tlačidle UPGRADE NOW.
        Transform group = materialCostText.transform.parent;
        (group != null ? group.gameObject : materialCostText.gameObject).SetActive(visible);
    }

    // =====================================================
    // NAJATIE ŠPECIALISTU PRE TLAČIDLÁ V S5
    // =====================================================

    public bool TryHireSpecialist(VipRequiredRole role)
    {
        var roster = observedRoster != null ? observedRoster : WorkerRoster.Instance;
        if (roster == null || !roster.TryHireSpecialist(role))
            return false;

        RefreshAffordability();
        RefreshHiringButtons();
        return true;
    }

    public void OnHireButlerClicked() => TryHireSpecialist(VipRequiredRole.Butler);
    public void OnHireCaptainClicked() => TryHireSpecialist(VipRequiredRole.Captain);

    private void RefreshHiringButtons()
    {
        var roster = observedRoster != null ? observedRoster : WorkerRoster.Instance;
        if (roster == null) return;

        RefreshSingleSpecialistButton(roster, VipRequiredRole.Butler, hireButlerButton);
        RefreshSingleSpecialistButton(roster, VipRequiredRole.Captain, hireCaptainButton);
        if (hireWorkerButton == null) return;
        var offer = staffBuilding != null ? staffBuilding.ManagerOffer : null;
        bool hired = staffBuilding != null && staffBuilding.HasManager;
        bool atLimit = roster.Workers.Count >= roster.WorkerLimit;
        SetAction(buildingSelector, staffBuilding == null ? GameText.Get("s5_select_building", "Select building") :
            GameText.Building(staffBuilding.Need), staffBuildings.Count > 1 || (targetBuilding != null && staffBuilding == null));
        // Riadky personálu: na tlačidle je len cena (ikona mince je v prefabe), stav ide do popisu riadku.
        SetAction(hireWorkerButton, $"{roster.WorkerPrice}", roster.CanHireWorker(staffBuilding));
        hireWorkerButton.gameObject.SetActive(!atLimit);
        if (workerNote != null)
            workerNote.text = atLimit ? GameText.Get("s5_worker_limit", "Upgrade buildings to open more shifts") : GameText.Get("s5_worker_count", "{0} / {1} hired", roster.Workers.Count, roster.WorkerLimit);
        SetAction(hireManagerButton, offer != null ? $"{offer.coinPrice}" : string.Empty, offer != null && staffBuilding.CanHireManager);
        if (hireManagerButton != null) hireManagerButton.gameObject.SetActive(offer != null && !hired);
        SetHiredBadge(hireManagerButton, hired);
        if (managerName != null) managerName.text = offer != null ? GameText.Role(offer.displayName) : GameText.Get("role_manager", managerNameDefault);
        if (managerNote != null) managerNote.text = offer != null ? GameText.Get("role_manager", managerNoteDefault) : GameText.Get("s5_no_manager", "No manager available");
        if (managerPortrait != null)
        {
            managerPortrait.sprite = offer?.portrait;
            managerPortrait.gameObject.SetActive(managerPortrait.sprite != null);
        }
        SetGemAction(managerGemsButton, offer != null && !hired, offer?.gemPrice ?? 0,
            offer != null && staffBuilding.CanHireManagerWith(ResourceType.Gems));
        RefreshSpecialistGems(roster, VipRequiredRole.Butler, butlerGemsButton);
        RefreshSpecialistGems(roster, VipRequiredRole.Captain, captainGemsButton);
    }

    private static void RefreshSpecialistGems(WorkerRoster roster, VipRequiredRole role, Button button)
    {
        var specialist = roster.GetSpecialist(role);
        SetGemAction(button, specialist != null && !specialist.hired, specialist?.gemPrice ?? 0,
            roster.CanHireSpecialist(role, ResourceType.Gems));
    }

    private static void SetGemAction(Button button, bool visible, int cost, bool available)
    {
        if (button == null) return;
        button.gameObject.SetActive(visible);
        SetAction(button, $"{cost}", available);
    }

    // Odznak "Hired" je súrodenec tlačidla (rovnaký kontajner), ukáže sa namiesto cien.
    private static void SetHiredBadge(Button button, bool hired)
    {
        var badge = button != null && button.transform.parent != null ? button.transform.parent.Find("Hired") : null;
        if (badge != null) badge.gameObject.SetActive(hired);
    }

    private void SelectNextBuilding()
    {
        if (staffBuildings.Count == 0) return;
        var next = staffBuildings[(staffBuildings.IndexOf(staffBuilding) + 1) % staffBuildings.Count];
        OpenForBuilding(next.GetComponentInChildren<BuildingInfo>(true));
    }

    private void HireManager(ResourceType currency)
    {
        if (staffBuilding != null && staffBuilding.TryHireManager(currency)) RefreshHiringButtons();
    }

    private static void SetAction(Button button, string label, bool available)
    {
        if (button == null) return;
        button.GetComponentInChildren<TMP_Text>(true).text = label;
        button.interactable = available;
    }

    private static void RefreshSingleSpecialistButton(WorkerRoster roster, VipRequiredRole role, Button button)
    {
        if (button == null) return;

        bool hired = roster.HasSpecialist(role);
        bool canHire = roster.CanHireSpecialist(role);
        int cost = roster.GetSpecialistHireCost(role);

        button.interactable = !hired && canHire;
        button.gameObject.SetActive(!hired);
        SetHiredBadge(button, hired);

        // Na tlačidle je len cena, najatie ukazuje odznak vedľa neho.
        var costLabel = button.GetComponentInChildren<TMP_Text>(true);
        if (costLabel != null) costLabel.text = $"{cost}";
    }

    private static string FormatQualityTier(int level) => level switch
    {
        1 => GameText.Get("s5_basic", "Basic"),
        2 => GameText.Get("s5_improved", "Improved"),
        3 => GameText.Get("s5_premium", "Premium"),
        4 => GameText.Get("s5_luxurious", "Luxurious"),
        _ => GameText.Get("s5_royal", "Royal")
    };

    private void RefreshAffordability()
    {
        if (targetBuilding == null)
        {
            if (upgradeButton != null) upgradeButton.interactable = false;
            return;
        }

        var resources = ResourceManager.Instance;
        int cost = targetBuilding.UpgradeCost;
        int materialCost = targetBuilding.UpgradeMaterialCost;

        int coins = resources != null ? resources.GetResource(ResourceType.Coins) : 0;
        int materials = resources != null ? resources.GetResource(ResourceType.Materials) : 0;

        int missingCoins = Mathf.Max(0, cost - coins);
        int missingMaterials = Mathf.Max(0, materialCost - materials);
        bool canAfford = resources != null && missingCoins == 0 && missingMaterials == 0;

        if (upgradeButton != null)
        {
            upgradeButton.interactable = !purchaseInProgress && !purchaseCompleted &&
                targetBuilding.CanUpgrade && (cost > 0 || materialCost > 0) && canAfford;
        }

        if (missingCoinsText == null) return;

        bool canShowMissing = resources != null && targetBuilding.CanUpgrade;
        bool showCoins = canShowMissing && missingCoins > 0;
        bool showMats = canShowMissing && missingMaterials > 0;
        missingCoinsText.gameObject.SetActive(showCoins || showMats);

        if (showCoins && showMats)
        {
            string missingMatText = GameText.Get("s5_missing_materials", "Missing: {0} Materials", missingMaterials);
            missingCoinsText.text = $"{GameText.Get("s5_missing_coins", "Missing: {0} Coins", missingCoins)}\n{missingMatText}";
        }
        else if (showCoins)
        {
            missingCoinsText.text = GameText.Get("s5_missing_coins", "Missing: {0} Coins", missingCoins);
        }
        else if (showMats)
        {
            missingCoinsText.text = GameText.Get("s5_missing_materials", "Missing: {0} Materials", missingMaterials);
        }
    }

    private void OnUpgradeClicked()
    {
        if (purchaseInProgress || purchaseCompleted || targetBuilding == null || !targetBuilding.CanUpgrade)
            return;

        var resources = ResourceManager.Instance;
        if (resources == null) return;

        var building = targetBuilding;
        int cost = building.UpgradeCost;
        int materialCost = building.UpgradeMaterialCost;
        int gain = building.ResortValueGain;

        if (!resources.HasEnough(ResourceType.Coins, cost) ||
            !resources.HasEnough(ResourceType.Materials, materialCost))
        {
            RefreshAffordability();
            return;
        }

        purchaseInProgress = true; // SpendResource invokes listeners synchronously.
        bool coinsSpent = false;
        try
        {
            if (cost > 0)
            {
                if (!resources.SpendResource(ResourceType.Coins, cost)) return;
                coinsSpent = true;
            }

            if (materialCost > 0 && !resources.SpendResource(ResourceType.Materials, materialCost))
            {
                if (coinsSpent) resources.AddResource(ResourceType.Coins, cost);
                return;
            }

            building.ApplyUpgrade();
            purchaseCompleted = true;
            GameAudio.Play(GameSound.Upgrade);
            resources.AddResource(ResourceType.ResortValue, gain);
            GamePersistence.Instance?.SaveNow();
            CloseWindow();
        }
        finally
        {
            purchaseInProgress = false;
            RefreshAffordability();
        }
    }

    private void OnLaterClicked()
    {
        CloseWindow();
    }

    private void CloseWindow()
    {
        if (modalWindow != null)
            modalWindow.Close();
        else
            gameObject.SetActive(false);
    }
}