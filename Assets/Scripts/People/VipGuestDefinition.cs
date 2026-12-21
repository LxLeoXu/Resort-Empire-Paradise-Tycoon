using System;
using System.Collections.Generic;
using UnityEngine;

public enum VipRequiredRole
{
    None = 0,

    // Špecialisti (bez budovy)
    Butler = 1,
    Captain = 2,

    // Manažéri budov (pripravené pre kolegov)
    Receptionist = 10,
    Chef = 11,
    Bartender = 12,
    Lifeguard = 13,
    Bellhop = 14,

    // VIP budova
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
    [Tooltip("Rola potrebná pre plnú kvalitu (špecialista, manažér alebo Spa). Ak chýba, požiadavka sa dá splniť, ale s nižším stropom hviezd.")]
    public VipRequiredRole requiredRole = VipRequiredRole.None;

    [Tooltip("Strop hviezd pri chýbajúcej role (0 = použije sa hlavné číslo z VipGuestController, napr. 3★).")]
    [Range(0, 5)] public int missingRoleStarCap = 0;

    [Header("S7 Vizuál a časovanie")]
    public NeedType needType = NeedType.Drinks;
    [Tooltip("Ak je prázdne, názov miesta sa doplní automaticky podľa Need Type.")]
    public string locationName;
    [Tooltip("Voliteľná vlastná ikona. Ak je prázdna, použije sa ikona podľa Need Type.")]
    public Sprite icon;
    [Tooltip("Zaškrtni, ak požiadavka nevyžaduje Fix a začína rovno ako READY.")]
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

    /// <summary>
    /// Rozsah odmeny pre jeden zdroj (napr. mince) pre kartu S6.
    /// min = splnené len povinné požiadavky, max = aj bonusová (Perfect Stay).
    /// Rovnaké čísla ako výsledok na S8 (rewards + bonusRewards).
    /// </summary>
    public void GetRewardRange(ResourceType resource, out int min, out int max)
    {
        min = SumRewards(rewards, resource);
        max = min + SumRewards(bonusRewards, resource);
    }

    private static int SumRewards(List<VipReward> list, ResourceType resource)
    {
        int total = 0;

        if (list == null)
            return total;

        foreach (var r in list)
        {
            if (r != null && r.resource == resource)
                total += r.amount;
        }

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