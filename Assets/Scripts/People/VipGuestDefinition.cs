using System;
using System.Collections.Generic;
using UnityEngine;

public enum VipRequiredRole
{
    None = 0,
    Butler = 1,
    Captain = 2,
    Receptionist = 10,
    Chef = 11,
    Bartender = 12,
    Lifeguard = 13,
    Bellhop = 14,
    Spa = 20
}

public enum VipDifficulty
{
    Easy = 0,
    Medium = 1,
    Hard = 2
}

[Serializable]
public sealed class VipRequirement
{
    public string id;
    public string description;
    public bool bonus;
    [Min(0)] public int materials = 10;

    [Header("Požadovaná rola (VIP pripravenosť)")]
    public VipRequiredRole requiredRole = VipRequiredRole.None;
    [Range(0, 5)] public int missingRoleStarCap = 0;

    [Header("S7 Vizuál a časovanie")]
    public NeedType needType = NeedType.Drinks;
    public string locationName;
    public Sprite icon;
    public bool startsReady = false;
    [Min(1f)] public float serveDurationSeconds = 12f;
}

[Serializable]
public sealed class VipReward
{
    public ResourceType resource = ResourceType.Coins;
    [Min(1)] public int amount = 100;
}

[CreateAssetMenu(menuName = "Paradise Tycoon/VIP Guest")]
public sealed class VipGuestDefinition : ScriptableObject
{
    public string guestId = "travel-blogger";
    public string displayName = "Travel Blogger";
    public Sprite portrait;

    [Header("Obtiažnosť (S6 karta)")]
    public VipDifficulty difficulty = VipDifficulty.Easy;

    public List<VipRequirement> requirements = new();
    public List<VipReward> rewards = new();
    public List<VipReward> bonusRewards = new();

    private GameBalanceConfig.VipRequirementConfig FindConfigRequirement(VipRequirement req)
    {
        if (req == null) return null;
        var guestCfg = GameBalanceConfig.Instance?.GetVipGuestConfig(guestId);
        if (guestCfg == null || guestCfg.requirements == null) return null;

        string target = GameBalanceConfig.NormalizeId(req.id);
        for (int i = 0; i < guestCfg.requirements.Count; i++)
        {
            var r = guestCfg.requirements[i];
            if (r != null && GameBalanceConfig.NormalizeId(r.requirementId) == target)
                return r;
        }
        return null;
    }

    public int GetEffectiveRequirementMaterials(VipRequirement req)
    {
        var reqCfg = FindConfigRequirement(req);
        if (reqCfg != null) return Mathf.Max(0, reqCfg.materialsCost);
        return req != null ? Mathf.Max(0, req.materials) : 0;
    }

    public float GetEffectiveServeDuration(VipRequirement req)
    {
        var reqCfg = FindConfigRequirement(req);
        if (reqCfg != null) return Mathf.Max(1f, reqCfg.serveDurationSeconds);
        return req != null ? Mathf.Max(1f, req.serveDurationSeconds) : 12f;
    }

    public int GetEffectiveMissingRoleStarCap(VipRequirement req)
    {
        var reqCfg = FindConfigRequirement(req);
        if (reqCfg != null) return reqCfg.missingRoleStarCap;
        return req != null ? req.missingRoleStarCap : 0;
    }

    public List<VipReward> GetEffectiveRewards()
    {
        var cfg = GameBalanceConfig.Instance;
        var guestCfg = cfg?.GetVipGuestConfig(guestId);
        if (guestCfg != null)
            return cfg.ToVipRewards(guestCfg.baseRewards);
        return rewards != null ? new List<VipReward>(rewards) : new List<VipReward>();
    }

    public List<VipReward> GetEffectiveBonusRewards()
    {
        var cfg = GameBalanceConfig.Instance;
        var guestCfg = cfg?.GetVipGuestConfig(guestId);
        if (guestCfg != null)
            return cfg.ToVipRewards(guestCfg.bonusRewards);
        return bonusRewards != null ? new List<VipReward>(bonusRewards) : new List<VipReward>();
    }

    public void GetRewardRange(ResourceType resource, out int min, out int max)
    {
        min = SumRewards(GetEffectiveRewards(), resource);
        max = min + SumRewards(GetEffectiveBonusRewards(), resource);
    }

    private static int SumRewards(List<VipReward> list, ResourceType resource)
    {
        int total = 0;
        if (list == null) return total;
        foreach (var r in list)
            if (r != null && r.resource == resource)
                total += r.amount;
        return total;
    }

    public bool IsValid()
    {
        if (string.IsNullOrWhiteSpace(guestId) ||
            string.IsNullOrWhiteSpace(displayName) ||
            requirements == null ||
            requirements.Count != 4 ||
            rewards == null ||
            bonusRewards == null)
            return false;

        int required = 0, bonus = 0;
        var ids = new HashSet<string>();

        foreach (var r in requirements)
        {
            if (r == null || string.IsNullOrWhiteSpace(r.id) || !ids.Add(r.id))
                return false;

            if (!r.startsReady && r.materials <= 0)
                return false;

            if (r.bonus) bonus++;
            else required++;
        }

        foreach (var r in rewards)
            if (r == null || r.amount <= 0 || !Enum.IsDefined(typeof(ResourceType), r.resource))
                return false;

        foreach (var r in bonusRewards)
            if (r == null || r.amount <= 0 || !Enum.IsDefined(typeof(ResourceType), r.resource))
                return false;

        return required == 3 && bonus == 1;
    }
}