
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ResourceCounter : MonoBehaviour
{
    [SerializeField] private ResourceType resourceType;
    [SerializeField] private TMP_Text valueText;
    [Tooltip("Len pre Reputation: voliteľný slider s postupom k ďalšiemu odomknutiu.")]
    [SerializeField] private Slider reputationProgress;

    private ResourceManager manager;
    private BuildingSpot[] spots;
    private int shownAmount = -1;
    private int shownTarget = -1;

    public ResourceType Type => resourceType;

    private void Start()
    {
        manager = ResourceManager.Instance;

        if (manager == null || valueText == null)
        {
            Debug.LogError("ResourceCounter: Missing manager or text!");
            return;
        }

        // Nová suma sa v lište dopočíta, nepreskočí.
        valueText.gameObject.AddComponent<RollingNumber>();

        // SampleScene already binds this label through LocalizedResortValue.
        if (resourceType == ResourceType.ResortValue &&
            valueText.TryGetComponent<LocalizedResortValue>(out var localized) && localized.isActiveAndEnabled)
            return;

        if (resourceType == ResourceType.Reputation)
            spots = FindObjectsByType<BuildingSpot>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        manager.OnResourceChanged += OnResourceChanged;
        Refresh();
    }

    private void Update()
    {
        if (manager != null && resourceType == ResourceType.Reputation)
            Refresh();
    }

    private void OnDestroy()
    {
        if (manager != null)
            manager.OnResourceChanged -= OnResourceChanged;
    }

    private void OnResourceChanged(ResourceType type, int amount)
    {
        if (type == resourceType)
            Refresh();
    }

    private int GetNextReputationTarget(int amount)
    {
        int target = 0;

        if (spots == null)
            return target;

        foreach (BuildingSpot spot in spots)
        {
            if (spot == null || spot.isOccupied || spot.RequiredReputation <= amount)
                continue;

            if (target == 0 || spot.RequiredReputation < target)
                target = spot.RequiredReputation;
        }

        return target;
    }

    private void Refresh()
    {
        int amount = manager.GetResource(resourceType);

        switch (resourceType)
        {
            case ResourceType.Energy:
                valueText.text =
                    $"{amount}/{ResourceManager.MaxEnergy}";
                break;

            case ResourceType.ResortValue:
                valueText.text =
                    GameText.Get("resort_value", "Resort Value: {0}", amount.ToString("N0", CultureInfo.InvariantCulture));
                break;

            case ResourceType.Coins:
                valueText.text =
                    amount.ToString("N0", CultureInfo.InvariantCulture);
                break;

            case ResourceType.Reputation:
                int target = GetNextReputationTarget(amount);

                if (amount == shownAmount && target == shownTarget)
                    return;

                shownAmount = amount;
                shownTarget = target;

                valueText.text = target > 0
                    ? $"{amount}/{target}"
                    : amount.ToString();

                if (reputationProgress != null)
                {
                    reputationProgress.minValue = 0f;
                    reputationProgress.maxValue = 1f;
                    reputationProgress.value = target > 0
                        ? Mathf.Clamp01((float)amount / target)
                        : 1f;
                }
                break;

            default:
                valueText.text = amount.ToString();
                break;
        }
    }
}