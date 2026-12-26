using UnityEngine;

public partial class BuildingSpot
{
    public bool IsAvailable => !isOccupied && CanBuyNow();
    public int UnlockCost => EffectiveUnlockCost;
    public int RequiredWave => EffectiveRequiredWave;
    public int RequiredReputation => EffectiveRequiredReputation;
    public int CurrentReputation => ResourceManager.Instance != null
        ? ResourceManager.Instance.GetResource(ResourceType.Reputation)
        : 0;
    public int MissingReputation => Mathf.Max(0, EffectiveRequiredReputation - CurrentReputation);
    public bool GrantsWorkerOnBuild => EffectiveWorkersToGrant > 0;
    public string AreaTitle => areaTitle;
    public Sprite AreaPreview => areaPreview;
    public GameObject S9Window => s9Window;
    public int ResortValueGain => EffectiveResortValueGain;

    public bool IsVipOnly
    {
        get
        {
            if (buildingPrefabs == null)
                return false;

            foreach (GameObject prefab in buildingPrefabs)
            {
                BuildingInfo info = prefab != null
                    ? prefab.GetComponentInChildren<BuildingInfo>(true)
                    : null;

                if (info != null && info.IsSpa)
                    return true;
            }

            return false;
        }
    }
}