using System;
using UnityEngine;

public class BuildingInfo : MonoBehaviour
{
    [Tooltip("Stable save identity. Keep unchanged when renaming or moving the building.")]
    [SerializeField] private string saveKey;
    public string SaveKey => saveKey;

    [Header("Building Information")]
    public string buildingName;
    public Sprite buildingIcon;

    [Header("Building Status")]
    public bool isBuilt = true;

    [Header("Spa (bez vylepšení na Lv 2–5, pokiaľ allowSpaUpgrades = false)")]
    [SerializeField] private bool isSpa;

    [Header("Level & Capacity (Lv 1–5)")]
    [Range(1, MaxLevel)] public int currentLevel = 1;
    public const int MaxLevel = 5;

    [Header("Fallback parametre úrovní 1–5 (použijú sa len ak chýba GameBalanceConfig)")]
    [SerializeField] private int[] capacitiesByLevel = { 3, 5, 7, 7, 10 };
    [SerializeField] private int[] workerSlotsByLevel = { 1, 1, 1, 2, 3 };
    [SerializeField] private int[] upgradeCosts = { 500, 1200, 2500, 5000 };
    [SerializeField] private int[] upgradeMaterialCosts = { 0, 0, 3, 5 };
    [SerializeField] private int[] resortValueGains = { 100, 100, 200, 300 };
    [SerializeField] private float[] qualityBonusByLevel = { 0f, 0f, 0f, 0.10f, 0.20f };

    [Header("Need")]
    public NeedType offeredNeed;

    public bool IsSpa => isSpa || SpaWord(buildingName, ref spaNameChecked, ref spaNameHit)
                              || SpaWord(saveKey, ref spaKeyChecked, ref spaKeyHit);

    public int EffectiveMaxLevel
    {
        get
        {
            if (!IsSpa) return MaxLevel;
            var cfg = GameBalanceConfig.Instance;
            if (cfg != null && cfg.allowSpaUpgrades && cfg.spaLevels != null && cfg.spaLevels.Count > 0)
                return Mathf.Clamp(cfg.spaLevels.Count, 1, MaxLevel);
            return 1;
        }
    }

    public int CurrentCapacity => GetCapacity(currentLevel);

    public int NextCapacity => currentLevel < EffectiveMaxLevel
        ? GetCapacity(currentLevel + 1)
        : CurrentCapacity;

    public int CurrentWorkerSlots => IsSpa ? 0 : GetWorkerSlots(currentLevel);

    public int NextWorkerSlots => IsSpa
        ? 0
        : (currentLevel < EffectiveMaxLevel ? GetWorkerSlots(currentLevel + 1) : CurrentWorkerSlots);

    public int UpgradeCost => CanUpgrade ? GetUpgradeCost(currentLevel) : 0;
    public int UpgradeMaterialCost => CanUpgrade ? GetUpgradeMaterialCost(currentLevel) : 0;
    public int ResortValueGain => CanUpgrade ? GetResortValueGain(currentLevel) : 0;
    public float CurrentQualityBonus => IsSpa ? 0f : GetQualityBonus(currentLevel);

    public float NextQualityBonus => IsSpa
        ? 0f
        : (currentLevel < EffectiveMaxLevel ? GetQualityBonus(currentLevel + 1) : CurrentQualityBonus);

    public bool CanUpgrade => isBuilt && currentLevel < EffectiveMaxLevel;

    private GameBalanceConfig.BuildingLevelConfig GetConfigLevel(int level)
    {
        var cfg = GameBalanceConfig.Instance;
        if (cfg == null || level < 1) return null;

        if (IsSpa)
        {
            if (cfg.spaLevels != null && level <= cfg.spaLevels.Count)
                return cfg.spaLevels[level - 1];
            return null;
        }

        var building = cfg.GetBuildingConfig(offeredNeed);
        if (building != null && building.levels != null && level <= building.levels.Count)
            return building.levels[level - 1];
        return null;
    }

    public int GetCapacity(int level)
    {
        int clamped = Mathf.Clamp(level, 1, MaxLevel);
        var cfgLevel = GetConfigLevel(clamped);
        if (cfgLevel != null && cfgLevel.capacity > 0)
            return cfgLevel.capacity;

        int idx = clamped - 1;
        if (capacitiesByLevel != null && idx < capacitiesByLevel.Length && capacitiesByLevel[idx] > 0)
            return capacitiesByLevel[idx];
        return DefaultCapacityForLevel(clamped);
    }

    public int GetWorkerSlots(int level)
    {
        if (IsSpa) return 0;
        int clamped = Mathf.Clamp(level, 1, MaxLevel);
        var cfgLevel = GetConfigLevel(clamped);
        if (cfgLevel != null && cfgLevel.workerSlots > 0)
            return cfgLevel.workerSlots;

        int idx = clamped - 1;
        if (workerSlotsByLevel != null && idx < workerSlotsByLevel.Length && workerSlotsByLevel[idx] > 0)
            return workerSlotsByLevel[idx];
        return DefaultWorkerSlotsForLevel(clamped);
    }

    public int GetUpgradeCost(int fromLevel)
    {
        int clamped = Mathf.Clamp(fromLevel, 1, MaxLevel);
        var nextCfg = GetConfigLevel(clamped + 1);
        if (nextCfg != null)
            return Mathf.Max(0, nextCfg.coinCost);

        int idx = clamped - 1;
        if (idx >= 0 && upgradeCosts != null && idx < upgradeCosts.Length && upgradeCosts[idx] >= 0)
            return upgradeCosts[idx];
        return DefaultUpgradeCostFromLevel(clamped);
    }

    public int GetUpgradeMaterialCost(int fromLevel)
    {
        int clamped = Mathf.Clamp(fromLevel, 1, MaxLevel);
        var nextCfg = GetConfigLevel(clamped + 1);
        if (nextCfg != null)
            return Mathf.Max(0, nextCfg.materialCost);

        int idx = clamped - 1;
        if (idx >= 0 && upgradeMaterialCosts != null && idx < upgradeMaterialCosts.Length && upgradeMaterialCosts[idx] >= 0)
            return upgradeMaterialCosts[idx];
        return DefaultUpgradeMaterialCostFromLevel(clamped);
    }

    public int GetResortValueGain(int fromLevel)
    {
        int clamped = Mathf.Clamp(fromLevel, 1, MaxLevel);
        var nextCfg = GetConfigLevel(clamped + 1);
        if (nextCfg != null)
            return Mathf.Max(0, nextCfg.resortValueGain);

        int idx = clamped - 1;
        if (idx >= 0 && resortValueGains != null && idx < resortValueGains.Length && resortValueGains[idx] >= 0)
            return resortValueGains[idx];
        return DefaultResortValueGainFromLevel(clamped);
    }

    public float GetQualityBonus(int level)
    {
        if (IsSpa) return 0f;
        int clamped = Mathf.Clamp(level, 1, MaxLevel);
        var cfgLevel = GetConfigLevel(clamped);
        if (cfgLevel != null)
            return Mathf.Max(0f, cfgLevel.qualityBonus);

        int idx = clamped - 1;
        if (qualityBonusByLevel != null && idx < qualityBonusByLevel.Length && qualityBonusByLevel[idx] >= 0f)
            return qualityBonusByLevel[idx];
        return DefaultQualityBonusForLevel(clamped);
    }

    public static int DefaultCapacityForLevel(int level) => level switch
    {
        1 => 3,
        2 => 5,
        3 => 7,
        4 => 7,
        5 => 10,
        _ => 3
    };

    public static int DefaultWorkerSlotsForLevel(int level)
    {
        var cfg = GameBalanceConfig.Instance;
        if (cfg != null && cfg.buildings != null && level >= 1)
        {
            int maxSlots = 0;
            for (int i = 0; i < cfg.buildings.Count; i++)
            {
                var b = cfg.buildings[i];
                if (b == null || b.levels == null || level > b.levels.Count) continue;
                var l = b.levels[level - 1];
                if (l != null && l.workerSlots > maxSlots) maxSlots = l.workerSlots;
            }
            if (maxSlots > 0) return maxSlots;
        }

        return level switch
        {
            1 => 1,
            2 => 1,
            3 => 1,
            4 => 2,
            5 => 3,
            _ => 1
        };
    }

    public static int DefaultUpgradeCostFromLevel(int fromLevel) => fromLevel switch
    {
        1 => 500,
        2 => 1200,
        3 => 2500,
        4 => 5000,
        _ => 0
    };

    public static int DefaultUpgradeMaterialCostFromLevel(int fromLevel) => fromLevel switch
    {
        3 => 3,
        4 => 5,
        _ => 0
    };

    public static int DefaultResortValueGainFromLevel(int fromLevel) => fromLevel switch
    {
        1 => 100,
        2 => 100,
        3 => 200,
        4 => 300,
        _ => 0
    };

    public static float DefaultQualityBonusForLevel(int level) => level switch
    {
        4 => 0.10f,
        5 => 0.20f,
        _ => 0f
    };

    public void ApplyUpgrade()
    {
        if (!CanUpgrade) return;

        currentLevel++;
        GetComponentInChildren<BuildingLevels>(true)?.RefreshAfterLoad();
        GetComponentInChildren<BuildingService>(true)?.NotifyBuildingUpgraded();
        Debug.Log($"<color=green>[UPGRADE]</color> {buildingName} bola vylepšená na Level {currentLevel}! Kapacita: {CurrentCapacity}, Sloty: {CurrentWorkerSlots}");
    }

    private void OnValidate()
    {
        EnsureIntArray(ref capacitiesByLevel, MaxLevel, DefaultCapacityForLevel);
        EnsureIntArray(ref workerSlotsByLevel, MaxLevel, DefaultWorkerSlotsForLevel);
        EnsureIntArray(ref upgradeCosts, MaxLevel - 1, DefaultUpgradeCostFromLevel);
        EnsureIntArray(ref upgradeMaterialCosts, MaxLevel - 1, DefaultUpgradeMaterialCostFromLevel);
        EnsureIntArray(ref resortValueGains, MaxLevel - 1, DefaultResortValueGainFromLevel);
        EnsureFloatArray(ref qualityBonusByLevel, MaxLevel, DefaultQualityBonusForLevel);
        currentLevel = Mathf.Clamp(currentLevel, 1, EffectiveMaxLevel);
    }

    private static void EnsureIntArray(ref int[] arr, int expectedLength, Func<int, int> defaultFor1BasedLevel)
    {
        if (arr != null && arr.Length == expectedLength) return;
        int oldLen = arr != null ? arr.Length : 0;
        Array.Resize(ref arr, expectedLength);
        for (int i = oldLen; i < expectedLength; i++)
            arr[i] = defaultFor1BasedLevel(i + 1);
    }

    private static void EnsureFloatArray(ref float[] arr, int expectedLength, Func<int, float> defaultFor1BasedLevel)
    {
        if (arr != null && arr.Length == expectedLength) return;
        int oldLen = arr != null ? arr.Length : 0;
        Array.Resize(ref arr, expectedLength);
        for (int i = oldLen; i < expectedLength; i++)
            arr[i] = defaultFor1BasedLevel(i + 1);
    }

    private string spaNameChecked, spaKeyChecked;
    private bool spaNameHit, spaKeyHit;

    private static bool SpaWord(string value, ref string checkedValue, ref bool hit)
    {
        if (!ReferenceEquals(value, checkedValue))
        {
            checkedValue = value;
            hit = HasSpaWord(value);
        }
        return hit;
    }

    private static bool HasSpaWord(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        string[] parts = value.Split(new[] { ' ', '_', '-', '.' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (string part in parts)
            if (string.Equals(part, "spa", StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    private void OnMouseDown()
    {
        if (UnityEngine.EventSystems.EventSystem.current != null &&
            UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
            return;

        if (isBuilt && BuildingActionMenuUI.Instance != null)
            BuildingActionMenuUI.Instance.Open(this);
    }
}