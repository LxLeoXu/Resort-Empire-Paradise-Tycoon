using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public enum AreaUnlockState
{
    Locked,
    Available,
    NotAffordable,
    Unlocked
}

public class AreaUnlockUI : MonoBehaviour
{

    [Header("Dynamický obsah")]
    [SerializeField] private TMP_Text headerBadgeText;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text demandText;
    [SerializeField] private TMP_Text satisfactionText;
    [SerializeField] private TMP_Text workerText;
    [SerializeField] private TMP_Text priceText;
    [SerializeField] private Image previewImage;

    [Header("Tlačidlo nákupu")]
    [SerializeField] private Button unlockButton;
    [SerializeField] private TMP_Text unlockButtonText;

    // Uložená akcia VÝHRADNE pre aktuálne otvorené stavenisko
    private Action currentUnlockAction = null;
    private bool purchaseInProgress, currentBuilt, currentEligible;
    private int currentCost;
    private ResourceManager observedResources;

    private void OnEnable()
    {
        observedResources = ResourceManager.Instance;
        if (observedResources != null)
        {
            observedResources.OnResourceChanged += OnCoinsChanged;
            OnCoinsChanged(ResourceType.Coins, observedResources.GetResource(ResourceType.Coins));
        }
    }

    private void OnCoinsChanged(ResourceType type, int amount)
    {
        if (type == ResourceType.Coins && currentUnlockAction != null)
            RefreshState(currentCost, currentBuilt, currentEligible, amount);
    }

    private void Awake()
    {
        if (unlockButton != null)
        {
            unlockButton.onClick.RemoveAllListeners();
            unlockButton.onClick.AddListener(OnButtonClicked);
        }
    }

    private void OnDisable()
    {
        // Po zatvorení okna okamžite zmažeme prepojenie na stavenisko
        currentUnlockAction = null;
        if (observedResources != null) observedResources.OnResourceChanged -= OnCoinsChanged;
        observedResources = null;
    }

    private void OnButtonClicked()
    {
        if (purchaseInProgress || currentUnlockAction == null || unlockButton == null || !unlockButton.interactable) return;
        purchaseInProgress = true;
        try { currentUnlockAction.Invoke(); }
        finally { purchaseInProgress = false; }
        // OnDisable clears successful purchases; failed purchases remain retryable.
    }

    /// <summary>
    /// Nastaví dáta a priradí nákup LEN pre jedno konkrétne stavenisko
    /// </summary>
    public void Setup(string title, Sprite preview, string demand, int cost, bool isBuilt, bool isEligible, int playerCoins, Action onConfirmAction)
    {
        // Nastavíme callback len pre túto konkrétnu budovu
        currentUnlockAction = onConfirmAction;
        currentCost = cost; currentBuilt = isBuilt; currentEligible = isEligible;

        if (titleText != null) titleText.text = GameText.Area(title);
        if (previewImage != null && preview != null) previewImage.sprite = preview;
        if (priceText != null) priceText.text = cost.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

        if (demandText != null)
            demandText.text = demand switch
            {
                "Spa requests for VIP guests" => GameText.Get("s9_demand_vip", "Adds Spa requests for VIP guests"),
                "Relax Demand" => GameText.Get("s9_adds_demand", "Adds {0}", GameText.Get("s9_demand_relax", demand)),
                "Ocean View Demand" => GameText.Get("s9_adds_demand", "Adds {0}", GameText.Get("s9_demand_ocean_view", demand)),
                _ => GameText.Get("s9_adds_demand", "Adds {0}", demand)
            };

        if (satisfactionText != null)
            satisfactionText.text = GameText.Get("s9_feature_satisfaction", "Higher satisfaction potential");

        if (workerText != null)
            workerText.text = GameText.Get("s9_feature_worker", "+1 Worker");

        RefreshState(cost, isBuilt, isEligible, playerCoins);
    }

    private void RefreshState(int cost, bool isBuilt, bool isEligible, int playerCoins)
    {
        if (unlockButton == null || unlockButtonText == null) return;
        if (isBuilt)
        {
            unlockButton.interactable = false;
            unlockButtonText.text = GameText.Get("s9_btn_already_built", "Already built");
            if (headerBadgeText != null) 
                headerBadgeText.text = GameText.Get("s9_badge_available", "New area available!");
        }
        else if (!isEligible || cost <= 0 || ResourceManager.Instance == null)
        {
            unlockButton.interactable = false;
            unlockButtonText.text = GameText.Get("s9_btn_locked", "Locked");
            if (headerBadgeText != null) 
                headerBadgeText.text = GameText.Get("s9_badge_locked", "Area locked");
        }
        else if (playerCoins < cost)
        {
            unlockButton.interactable = false;
            int missing = cost - playerCoins;
            unlockButtonText.text = GameText.Get("s9_btn_missing_coins", "Need {0:N0} more",
                missing.ToString("N0", System.Globalization.CultureInfo.InvariantCulture));
            if (headerBadgeText != null) 
                headerBadgeText.text = GameText.Get("s9_badge_available", "New area available!");
        }
        else
        {
            unlockButton.interactable = true;
            unlockButtonText.text = GameText.Get("s9_btn_unlock", "Unlock & expand");
            if (headerBadgeText != null) 
                headerBadgeText.text = GameText.Get("s9_badge_available", "New area available!");
        }
    }

}