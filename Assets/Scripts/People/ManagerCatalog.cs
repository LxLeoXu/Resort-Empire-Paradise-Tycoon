using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Resort/Manager Catalog")]
public sealed class ManagerCatalog : ScriptableObject
{
    [Serializable]
    public sealed class Entry
    {
        [Tooltip("Role name key in the GameTexts string table.")]
        public string displayName;
        public NeedType buildingNeed;
        [Min(1)] public int coinPrice = 800;
        [Min(1)] public int gemPrice = 5;
        public Sprite portrait;
        [Min(1f)] public float speedMultiplier = 1.2f;
        [NonSerialized] public int resortValueGain = -1;

        public string GetHireLabel(bool hired)
        {
            string role = GameText.Role(displayName);
            return GameText.Get(hired ? "s3_manager_hired" : "s3_manager_hire",
                hired ? "{0} (\u00d7{1:0.##}) \u2022 Hired" : "Hire {0} (\u00d7{1:0.##}) \u2022 {2} coins",
                role, speedMultiplier, coinPrice);
        }
    }

    [SerializeField] private Entry[] managers = Array.Empty<Entry>();

    public Entry ForBuilding(NeedType need)
    {
        Entry baseEntry = null;
        foreach (var entry in managers)
        {
            if (entry != null && entry.buildingNeed == need)
            {
                baseEntry = entry;
                break;
            }
        }
        if (baseEntry == null) return null;

        var cfg = GameBalanceConfig.Instance?.GetManagerConfig(need);
        if (cfg == null) return baseEntry;

        return new Entry
        {
            displayName = baseEntry.displayName,
            buildingNeed = baseEntry.buildingNeed,
            coinPrice = Mathf.Max(0, cfg.coinPrice),
            gemPrice = Mathf.Max(0, cfg.gemPrice),
            portrait = baseEntry.portrait,
            speedMultiplier = Mathf.Max(1f, cfg.speedMultiplier),
            resortValueGain = Mathf.Max(0, cfg.resortValueGain)
        };
    }
}