using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(
    fileName = "GameBalanceConfig",
    menuName = "Resort Empire/Game Balance Config",
    order = 0)]
public sealed class GameBalanceConfig : ScriptableObject
{
    public const string ResourcePath = "GameBalanceConfig";

    private static GameBalanceConfig cachedInstance;

    public static GameBalanceConfig Instance
    {
        get
        {
            if (cachedInstance == null)
                cachedInstance = Resources.Load<GameBalanceConfig>(ResourcePath);
            return cachedInstance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticCache() => cachedInstance = null;

    // =========================================================================
    // 1. ŠTARTOVACIE MENY A ENERGY CAP
    // =========================================================================
    [Header("1. Štartovacie meny (nová hra)")]
    [Min(0)] public int startingCoins = 0;
    [Min(0)] public int startingEnergy = 0;
    [Tooltip("Horný strop energie (platí vždy).")]
    [Min(1)] public int energyCap = 10;
    [Min(0)] public int startingReputation = 0;
    [Min(0)] public int startingMaterials = 0;
    [Min(0)] public int startingGems = 0;
    [Min(0)] public int startingResortValue = 700;

    // =========================================================================
    // 2. DENNÁ / COMEBACK ODMENA
    // =========================================================================
    [Header("2. Denná / comeback odmena")]
    public ResourceBundle dailyReward = new ResourceBundle
    {
        coins = 0,
        energy = 3,
        materials = 0,
        gems = 0,
        reputation = 0,
        resortValue = 0
    };

    // =========================================================================
    // 3. VLNY — PRÍCHOD, NÁSOBIČ, SOFT DEBUT A TABUĽKA 8 VĹN
    // =========================================================================
    [Header("3. Vlny — príchod, násobič a soft debut")]
    [Min(1f)] public float waveArrivalDurationS = 90f;
    [Min(0.1f)] public float waveScaleMultiplier = 1f;
    [Range(0.1f, 1f)] public float newNeedDebutRatio = 0.50f;

    public List<WaveDemandRow> waves = new List<WaveDemandRow>
    {
        new WaveDemandRow { waveNumber = 1, waveScale = 1.00f, reputationReward = 15, visualGuests = 12, rooms = 8,  drinks = 8,  food = 6,  relax = 0,  oceanView = 0  },
        new WaveDemandRow { waveNumber = 2, waveScale = 1.00f, reputationReward = 20, visualGuests = 18, rooms = 12, drinks = 16, food = 10, relax = 0,  oceanView = 0  },
        new WaveDemandRow { waveNumber = 3, waveScale = 2.35f, reputationReward = 25, visualGuests = 24, rooms = 16, drinks = 18, food = 14, relax = 0,  oceanView = 0  },
        new WaveDemandRow { waveNumber = 4, waveScale = 3.00f, reputationReward = 30, visualGuests = 26, rooms = 16, drinks = 18, food = 14, relax = 8,  oceanView = 0  },
        new WaveDemandRow { waveNumber = 5, waveScale = 3.00f, reputationReward = 35, visualGuests = 34, rooms = 20, drinks = 22, food = 18, relax = 16, oceanView = 0  },
        new WaveDemandRow { waveNumber = 6, waveScale = 3.00f, reputationReward = 40, visualGuests = 40, rooms = 25, drinks = 28, food = 22, relax = 20, oceanView = 0  },
        new WaveDemandRow { waveNumber = 7, waveScale = 3.00f, reputationReward = 45, visualGuests = 42, rooms = 25, drinks = 28, food = 22, relax = 20, oceanView = 10 },
        new WaveDemandRow { waveNumber = 8, waveScale = 3.00f, reputationReward = 50, visualGuests = 52, rooms = 31, drinks = 35, food = 28, relax = 25, oceanView = 16 },
    };

    // =========================================================================
    // 4. MINI-EVENT: SUDDEN RUSH (vždy v 2. vlne)
    // =========================================================================
    [Header("4. Mini-event: Sudden Rush")]
    public bool enableSuddenRush = true;
    public int rushWave => 2;
    [Min(1f)] public float rushStartTimeS = 45f;
    [Min(1)] public int rushExtraUnits = 4;
    [Min(1f)] public float rushDurationS = 4f;

    // =========================================================================
    // 5. HOSTIA — POHYB, RAD, TRPEZLIVOSŤ, SPOKOJNOSŤ A VÁHY
    // =========================================================================
    [Header("5. Hostia — pohyb a rad")]
    [Min(0.1f)] public float guestWalkingSpeed = 1.8f;
    [Min(0.1f)] public float workerWalkingSpeed = 1.8f;
    [Min(0.1f)] public float boatSpeed = 2.0f;
    [Min(0.1f)] public float queueSpacing = 0.45f;
    public bool guestsVanishAtEntrance = true;

    [Header("5b. Spokojnosť hostí a podlahy")]
    [Min(0f)] public float patienceGraceS = 9f;
    [Min(0f)] public float patienceFloorAfterS = 9f;
    [Range(-2f, 1f)] public float unitFloor = -1.45f;
    [Range(0f, 10f)] public float unhappyEscalationStrength = 3.25f;
    [Range(1f, 10f)] public float unhappyEscalationExponent = 10f;
    [Range(0f, 1f)] public float waveFloor = 0.40f;
    [Range(0f, 3f)] public float qualityBonusScale = 1.0f;
    [Min(1f)] public float oceanViewWeight = 1.5f;
    [Range(0f, 1f)] public float oceanViewGuestShare = 0.30f;
    public int[] leavingGuestsByTier = new int[] { 6, 4, 2, 1, 0, 0 };

    // =========================================================================
    // 6. VAROVANIA / BOTTLENECK NA PANELI S2 A FEEDBACK NA S4
    // =========================================================================
    [Header("6. Varovania a Bottleneck (S2 & S4 feedback)")]
    [Min(1)] public int bottleneckQueueThreshold = 4;
    [Min(0f)] public float bottleneckHysteresisS = 3.0f;
    [Min(0.5f)] public float warningWaitTimeThresholdS = 3.0f;
    [Min(0f)] public float warningDelayS = 1.5f;
    [Min(0f)] public float queueDelayThresholdSeconds = 8.0f;

    // =========================================================================
    // 7. HODNOTENIE A ODMENY Z NORMÁLNEJ VLNY (S4)
    // =========================================================================
    [Header("7. Hodnotenie bežnej vlny (hranice hviezd %)")]
    [Range(0, 100)] public int wave1StarThreshold = 40;
    [Range(0, 100)] public int wave2StarThreshold = 55;
    [Range(0, 100)] public int wave3StarThreshold = 70;
    [Range(0, 100)] public int wave4StarThreshold = 80;
    [Range(0, 100)] public int wave5StarThreshold = 90;
    [Range(0, 100)] public int wavePerfectThreshold = 100;

    [Header("7b. Odmeny z bežnej vlny")]
    [Min(0)] public int coinsPerNeed = 8;
    public bool useStarTableForCoinMultiplier = true;
    public float[] coinMultiplierByTier = new float[] { 0.4f, 0.6f, 0.8f, 1.0f, 1.2f, 1.3f };
    public int[] energyByWaveTier = new int[] { 1, 2, 3, 4, 5, 6 };
    [Min(0)] public int materialsFor4StarLow = 11;
    [Range(0, 100)] public int materials4StarHighMinPercent = 85;
    [Min(0)] public int materialsFor4StarHigh = 11;
    [Min(0)] public int materialsFor5Star = 16;
    [Min(0)] public int materialsForPerfect = 21;
    public int[] reputationByWaveTier = new int[] { 0, 0, 0, 0, 0, 0 };
    [Min(0f)] public float resortValuePerNeed = 1.25f;
    public int[] resortValueBonusByWaveTier = new int[] { 0, 0, 0, 0, 0, 0 };
    [Min(0)] public int first5StarWaveGems = 10;
    [Min(0)] public int firstPerfectWaveGems = 0;

    // =========================================================================
    // 8. BUDOVY, OBSLUHA, KAPACITA A CENY UPGRADOV (Lv1–Lv5 + SPA)
    // =========================================================================
    [Header("8. Obsluha v budovách (čas)")]
    [Min(0.1f)] public float defaultServiceDurationS = 4f;
    public bool allowPerBuildingServiceDuration = false;

    [Header("8b. Úrovne a ceny upgradov budov (Lv1–Lv5)")]
    public List<BuildingConfig> buildings = new List<BuildingConfig>
    {
        CreateDefaultWaveBuilding("reception",  "Reception",  "Rooms"),
        CreateDefaultWaveBuilding("restaurant", "Restaurant", "Food"),
        CreateDefaultWaveBuilding("beach_bar",  "Beach Bar",  "Drinks"),
        CreateDefaultWaveBuilding("pool",       "Pool",       "Relax"),
        CreateDefaultWaveBuilding("bungalows",  "Bungalows",  "Ocean View"),
    };

    [Header("8c. Spa (VIP budova bez wave potrieb a bez worker slotov)")]
    public bool allowSpaUpgrades = false;
    public List<BuildingLevelConfig> spaLevels = new List<BuildingLevelConfig>
    {
        new BuildingLevelConfig { level = 1, capacity = 0, workerSlots = 0, coinCost = 0,    materialCost = 0,  resortValueGain = 200, qualityBonus = 0f },
        new BuildingLevelConfig { level = 2, capacity = 0, workerSlots = 0, coinCost = 1500, materialCost = 10, resortValueGain = 250, qualityBonus = 0f },
        new BuildingLevelConfig { level = 3, capacity = 0, workerSlots = 0, coinCost = 3000, materialCost = 20, resortValueGain = 350, qualityBonus = 0f },
    };

    // =========================================================================
    // 9. WORKERI, MANAGERI, SPECIALISTI
    // =========================================================================
    [Header("9. Workeri — rýchlosť a najímanie")]
    [Range(0.05f, 1f)] public float noWorkerSpeed = 0.3f;
    public float[] speedByWorkerCount = new float[] { 1.0f, 1.5f, 1.8f };
    [Min(0)] public int startingWorkers = 2;
    [Min(0)] public int workersIncludedPerNewBuilding = 1;
    [Min(0)] public int workerHireBaseCoinCost = 400;
    [Min(0)] public int workerHireCoinCostStep = 200;
    [Min(0)] public int workerHireResortValue = 50;
    [Range(0.1f, 0.99f)] public float workerCapRatio = 0.8f;

    [Header("9b. Manageri (5 — násobič výkonu wave budovy + VIP roster)")]
    public List<ManagerConfig> managers = new List<ManagerConfig>
    {
        new ManagerConfig { managerId = "receptionist", displayName = "Receptionist", buildingId = "reception",  coinPrice = 1500, gemPrice = 5, speedMultiplier = 1.2f, resortValueGain = 50 },
        new ManagerConfig { managerId = "chef",         displayName = "Chef",         buildingId = "restaurant", coinPrice = 1500, gemPrice = 5, speedMultiplier = 1.2f, resortValueGain = 50 },
        new ManagerConfig { managerId = "bartender",    displayName = "Bartender",    buildingId = "beach_bar",  coinPrice = 1500, gemPrice = 5, speedMultiplier = 1.2f, resortValueGain = 50 },
        new ManagerConfig { managerId = "lifeguard",    displayName = "Lifeguard",    buildingId = "pool",       coinPrice = 1500, gemPrice = 5, speedMultiplier = 1.2f, resortValueGain = 50 },
        new ManagerConfig { managerId = "bellhop",      displayName = "Bellhop",      buildingId = "bungalows",  coinPrice = 1500, gemPrice = 5, speedMultiplier = 1.2f, resortValueGain = 50 },
    };

    [Header("9c. Specialisti (2 — bez budovy, len pre VIP roster)")]
    public List<SpecialistConfig> specialists = new List<SpecialistConfig>
    {
        new SpecialistConfig { specialistId = "butler",  displayName = "Butler",  coinPrice = 2000, gemPrice = 5, resortValueGain = 50 },
        new SpecialistConfig { specialistId = "captain", displayName = "Captain", coinPrice = 2000, gemPrice = 5, resortValueGain = 50 },
    };

    // =========================================================================
    // 10. ODOMYKANIE NOVÝCH BUDOV / OBLASTÍ (S9) — jediné miesto pre prahy Reputácie
    // =========================================================================
    [Header("10. Area Unlocks (S9)")]
    public bool useReputationGatesForUnlocks = true;

    public List<AreaUnlockConfig> areaUnlocks = new List<AreaUnlockConfig>
    {
        new AreaUnlockConfig { areaId = "pool",      displayName = "Pool",      isVipOnly = false, unlockAfterWave = 1, unlockReputationThreshold = 50,  coinCost = 1200, workersIncluded = 1, resortValueOnUnlock = 150 },
        new AreaUnlockConfig { areaId = "bungalows", displayName = "Bungalows", isVipOnly = false, unlockAfterWave = 1, unlockReputationThreshold = 350, coinCost = 2500, workersIncluded = 1, resortValueOnUnlock = 250 },
        new AreaUnlockConfig { areaId = "spa",       displayName = "Spa",       isVipOnly = true,  unlockAfterWave = 1, unlockReputationThreshold = 100, coinCost = 3000, workersIncluded = 0, resortValueOnUnlock = 400 },
    };

    // =========================================================================
    // 11. ENERGY BOOSTY A REWARDED VIDEO
    // =========================================================================
    [Header("11. Energy boosty (Mode A — vlna)")]
    [Min(1)] public int waveBoostEnergyCost = 3;
    [Min(1f)] public float waveBoostMultiplier = 2.0f;
    [Min(1f)] public float waveBoostDurationS = 15f;
    [Min(1)] public int maxBoostsPerBuildingPerWave = 1;

    [Header("11b. Energy boosty (VIP Speed Up / Mode B)")]
    [Min(1)] public int vipSpeedUpEnergyCost = 3;
    [Range(0.05f, 0.95f)] public float vipSpeedUpRemainingFraction = 0.5f;
    [Min(0.1f)] public float vipMinSpeedUpRemainingS = 0.5f;
    [Range(0, 2)] public int vipModeBQualityCapBonus = 0;

    [Header("11c. Rewarded Video")]
    [Min(0)] public int rewardedVideoEnergyReward = 5;
    [Min(1f)] public float rewardedVideoTipsMultiplier = 2.0f;

    // =========================================================================
    // 12. VIP HOSTIA — GLOBÁLNE PRAVIDLÁ, HRANICE A REPUTÁCIA
    // =========================================================================
    [Header("12. VIP — globálne pravidlá a hranice hviezd")]
    [Range(0, 100)] public int vipBonusWeightPercent = 25;
    [Range(0, 100)] public int vipStar1Threshold = 0;
    [Range(0, 100)] public int vipStar2Threshold = 30;
    [Range(0, 100)] public int vipStar3Threshold = 50;
    [Range(0, 100)] public int vipStar4Threshold = 70;
    [Range(0, 100)] public int vipStar5Threshold = 90;
    [Range(0, 100)] public int vipPerfectThreshold = 100;
    [Range(1, 5)] public int vipMissingRoleStarCap = 3;
    public bool payVipBonusRewardsBelow5Stars = true;
    [Min(0)] public int defaultVipReputationReward = 100;
    [Min(0)] public int firstPerfectVipGems = 10;
    [Min(1f)] public float vipTimerCheckpointIntervalS = 10f;
    [Min(0f)] public float vipOfferDurationS = 0f;

    [Header("12b. Štyria VIP hostia (príchody, náklady, odmeny)")]
    public bool overrideVipGuestAssets = true;

    public List<VipGuestConfig> vipGuests = new List<VipGuestConfig>
    {
        new VipGuestConfig
        {
            guestId = "travel-blogger",
            displayName = "Travel Blogger",
            arrivalAfterWave = 5,
            reputationReward = 100,
            previewCoinsMin = 1000,
            previewCoinsMax = 1500,
            baseRewards  = new ResourceBundle { coins = 1000, energy = 4, materials = 0, gems = 0, reputation = 80,  resortValue = 150 },
            bonusRewards = new ResourceBundle { coins = 500,  energy = 2, materials = 0, gems = 0, reputation = 20,  resortValue = 100 },
            requirements = new List<VipRequirementConfig>
            {
                new VipRequirementConfig { requirementId = "welcome-basket",         isBonus = false, startsReady = false, materialsCost = 5,  serveDurationSeconds = 12f },
                new VipRequirementConfig { requirementId = "room-preparation",       isBonus = false, startsReady = false, materialsCost = 7,  serveDurationSeconds = 12f },
                new VipRequirementConfig { requirementId = "photo-spot",             isBonus = false, startsReady = false, materialsCost = 5,  serveDurationSeconds = 12f },
                new VipRequirementConfig { requirementId = "local-souvenirs",        isBonus = true,  startsReady = false, materialsCost = 9,  serveDurationSeconds = 12f },
            }
        },
        new VipGuestConfig
        {
            guestId = "wedding-couple",
            displayName = "Wedding Couple",
            arrivalAfterWave = 6,
            reputationReward = 120,
            previewCoinsMin = 1250,
            previewCoinsMax = 1750,
            baseRewards  = new ResourceBundle { coins = 1250, energy = 4, materials = 0, gems = 0, reputation = 90,  resortValue = 200 },
            bonusRewards = new ResourceBundle { coins = 1750, energy = 2, materials = 0, gems = 0, reputation = 30,  resortValue = 150 },
            requirements = new List<VipRequirementConfig>
            {
                new VipRequirementConfig { requirementId = "honeymoon-suite",        isBonus = false, startsReady = false, materialsCost = 6,  serveDurationSeconds = 12f },
                new VipRequirementConfig { requirementId = "candlelight-dinner",     isBonus = false, startsReady = false, materialsCost = 7,  serveDurationSeconds = 12f },
                new VipRequirementConfig { requirementId = "couples-spa",            isBonus = false, startsReady = false, materialsCost = 10, serveDurationSeconds = 12f },
                new VipRequirementConfig { requirementId = "sunset-champagne-toast", isBonus = true,  startsReady = false, materialsCost = 9,  serveDurationSeconds = 12f },
            }
        },
        new VipGuestConfig
        {
            guestId = "investor",
            displayName = "Investor",
            arrivalAfterWave = 7,
            reputationReward = 140,
            previewCoinsMin = 1500,
            previewCoinsMax = 2000,
            baseRewards  = new ResourceBundle { coins = 1500, energy = 4, materials = 0, gems = 0, reputation = 100, resortValue = 250 },
            bonusRewards = new ResourceBundle { coins = 2000, energy = 2, materials = 0, gems = 0, reputation = 40,  resortValue = 200 },
            requirements = new List<VipRequirementConfig>
            {
                new VipRequirementConfig { requirementId = "private-business-suite", isBonus = false, startsReady = false, materialsCost = 10, serveDurationSeconds = 12f },
                new VipRequirementConfig { requirementId = "executive-lunch",        isBonus = false, startsReady = false, materialsCost = 12, serveDurationSeconds = 12f },
                new VipRequirementConfig { requirementId = "resort-boat-tour",       isBonus = false, startsReady = false, materialsCost = 15, serveDurationSeconds = 12f },
                new VipRequirementConfig { requirementId = "premium-cocktails",      isBonus = true,  startsReady = false, materialsCost = 13, serveDurationSeconds = 12f },
            }
        },
        new VipGuestConfig
        {
            guestId = "influencer",
            displayName = "Influencer",
            arrivalAfterWave = 8,
            reputationReward = 160,
            previewCoinsMin = 1750,
            previewCoinsMax = 2250,
            baseRewards  = new ResourceBundle { coins = 1750, energy = 4, materials = 0, gems = 0, reputation = 110, resortValue = 300 },
            bonusRewards = new ResourceBundle { coins = 2250, energy = 2, materials = 0, gems = 0, reputation = 50,  resortValue = 250 },
            requirements = new List<VipRequirementConfig>
            {
                new VipRequirementConfig { requirementId = "photo-ready-room",       isBonus = false, startsReady = false, materialsCost = 12, serveDurationSeconds = 12f },
                new VipRequirementConfig { requirementId = "beach-drinks-shoot",     isBonus = false, startsReady = false, materialsCost = 14, serveDurationSeconds = 12f },
                new VipRequirementConfig { requirementId = "pool-reel",              isBonus = false, startsReady = false, materialsCost = 16, serveDurationSeconds = 12f },
                new VipRequirementConfig { requirementId = "wellness-content-shoot", isBonus = true,  startsReady = false, materialsCost = 18, serveDurationSeconds = 12f },
            }
        },
    };

    // =========================================================================
    // 13. POMOCNÉ A LOOKUP METÓDY
    // =========================================================================
    public float GetWaveMultiplier(int waveNum)
    {
        if (waves != null)
        {
            for (int i = 0; i < waves.Count; i++)
            {
                var row = waves[i];
                if (row != null && row.waveNumber == waveNum)
                    return row.waveScale > 0f ? row.waveScale : 1f;
            }
            int idx = waveNum - 1;
            if (idx >= 0 && idx < waves.Count && waves[idx] != null)
                return waves[idx].waveScale > 0f ? waves[idx].waveScale : 1f;
        }
        return 1f;
    }

    public int GetWaveStars(int satisfactionPercent)
    {
        int s = Mathf.Clamp(satisfactionPercent, 0, 100);
        if (s >= wave5StarThreshold) return 5;
        if (s >= wave4StarThreshold) return 4;
        if (s >= wave3StarThreshold) return 3;
        if (s >= wave2StarThreshold) return 2;
        return 1;
    }

    public int GetWaveTierIndex(int satisfactionPercent)
    {
        int s = Mathf.Clamp(satisfactionPercent, 0, 100);
        if (s >= wavePerfectThreshold) return 5;
        return Mathf.Clamp(GetWaveStars(s) - 1, 0, 4);
    }

    public float GetWaveCoinMultiplier(int satisfactionPercent)
    {
        int s = Mathf.Clamp(satisfactionPercent, 0, 100);
        if (!useStarTableForCoinMultiplier)
            return GetWaveStars(s) == 1 ? 0.4f : s / 100f;
        if (coinMultiplierByTier == null || coinMultiplierByTier.Length < 6)
            return 1f;
        return coinMultiplierByTier[GetWaveTierIndex(s)];
    }

    public int GetWaveEnergyReward(int satisfactionPercent)
    {
        if (energyByWaveTier == null || energyByWaveTier.Length < 6) return 0;
        return energyByWaveTier[GetWaveTierIndex(satisfactionPercent)];
    }

    public int GetWaveMaterialsReward(int satisfactionPercent)
    {
        int s = Mathf.Clamp(satisfactionPercent, 0, 100);
        int stars = GetWaveStars(s);
        if (stars < 4) return 0;
        if (s >= wavePerfectThreshold) return materialsForPerfect;
        if (stars == 5) return materialsFor5Star;
        return s >= materials4StarHighMinPercent ? materialsFor4StarHigh : materialsFor4StarLow;
    }

    public int GetWaveReputationReward(int waveId, int satisfactionPercent)
    {
        if (waveId > 0 && waves != null)
        {
            for (int i = 0; i < waves.Count; i++)
            {
                var row = waves[i];
                if (row != null && row.waveNumber == waveId)
                    return Mathf.Max(0, row.reputationReward);
            }
            int idx = waveId - 1;
            if (idx >= 0 && idx < waves.Count && waves[idx] != null)
                return Mathf.Max(0, waves[idx].reputationReward);
        }
        return GetWaveReputationReward(satisfactionPercent);
    }

    public int GetWaveReputationReward(int satisfactionPercent)
    {
        if (reputationByWaveTier == null || reputationByWaveTier.Length < 6) return 0;
        return Mathf.Max(0, reputationByWaveTier[GetWaveTierIndex(satisfactionPercent)]);
    }

    public int GetWaveResortValueBonus(int satisfactionPercent)
    {
        if (resortValueBonusByWaveTier == null || resortValueBonusByWaveTier.Length < 6) return 0;
        return Mathf.Max(0, resortValueBonusByWaveTier[GetWaveTierIndex(satisfactionPercent)]);
    }

    public int GetLeavingGuests(int satisfactionPercent)
    {
        if (leavingGuestsByTier == null || leavingGuestsByTier.Length < 6) return 0;
        return Mathf.Max(0, leavingGuestsByTier[GetWaveTierIndex(satisfactionPercent)]);
    }

    public int GetVipStars(int satisfactionPercent)
    {
        int s = Mathf.Clamp(satisfactionPercent, 0, 100);
        if (s >= vipStar5Threshold) return 5;
        if (s >= vipStar4Threshold) return 4;
        if (s >= vipStar3Threshold) return 3;
        if (s >= vipStar2Threshold) return 2;
        return 1;
    }

    public static string NormalizeId(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        return raw.Trim().ToLowerInvariant().Replace("-", "").Replace("_", "").Replace(" ", "");
    }

    public static string BuildingIdForNeed(NeedType need) => need switch
    {
        NeedType.Rooms => "reception",
        NeedType.Food => "restaurant",
        NeedType.Drinks => "beach_bar",
        NeedType.Relax => "pool",
        NeedType.OceanView => "bungalows",
        _ => string.Empty
    };

    public BuildingConfig GetBuildingConfig(NeedType need)
    {
        string targetId = NormalizeId(BuildingIdForNeed(need));
        if (string.IsNullOrEmpty(targetId) || buildings == null) return null;
        for (int i = 0; i < buildings.Count; i++)
        {
            var b = buildings[i];
            if (b != null && NormalizeId(b.buildingId) == targetId) return b;
        }
        return null;
    }

    public ManagerConfig GetManagerConfig(NeedType need)
    {
        string targetBuilding = NormalizeId(BuildingIdForNeed(need));
        if (string.IsNullOrEmpty(targetBuilding) || managers == null) return null;
        for (int i = 0; i < managers.Count; i++)
        {
            var m = managers[i];
            if (m != null && NormalizeId(m.buildingId) == targetBuilding) return m;
        }
        return null;
    }

    public SpecialistConfig GetSpecialistConfig(string roleKey)
    {
        string target = NormalizeId(roleKey);
        if (string.IsNullOrEmpty(target) || specialists == null) return null;
        for (int i = 0; i < specialists.Count; i++)
        {
            var s = specialists[i];
            if (s != null && (NormalizeId(s.specialistId) == target || NormalizeId(s.displayName) == target))
                return s;
        }
        return null;
    }

    public AreaUnlockConfig GetAreaUnlockConfig(string areaIdOrTitle)
    {
        string target = NormalizeId(areaIdOrTitle);
        if (string.IsNullOrEmpty(target) || areaUnlocks == null) return null;
        for (int i = 0; i < areaUnlocks.Count; i++)
        {
            var a = areaUnlocks[i];
            if (a != null && (NormalizeId(a.areaId) == target || NormalizeId(a.displayName) == target))
                return a;
        }
        return null;
    }

    public VipGuestConfig GetVipGuestConfig(string guestId)
    {
        if (!overrideVipGuestAssets || vipGuests == null) return null;
        string target = NormalizeId(guestId);
        if (string.IsNullOrEmpty(target)) return null;
        for (int i = 0; i < vipGuests.Count; i++)
        {
            var g = vipGuests[i];
            if (g != null && (NormalizeId(g.guestId) == target || NormalizeId(g.displayName) == target))
                return g;
        }
        return null;
    }

    public float GetServiceDurationForNeed(NeedType need)
    {
        if (allowPerBuildingServiceDuration)
        {
            var cfg = GetBuildingConfig(need);
            if (cfg != null && cfg.serviceDurationOverride > 0f)
                return Mathf.Max(0.1f, cfg.serviceDurationOverride);
        }
        return Mathf.Max(0.1f, defaultServiceDurationS);
    }

    public List<VipReward> ToVipRewards(ResourceBundle bundle)
    {
        var result = new List<VipReward>();
        if (bundle == null) return result;
        AddReward(result, ResourceType.Coins, bundle.coins);
        AddReward(result, ResourceType.Energy, bundle.energy);
        AddReward(result, ResourceType.Materials, bundle.materials);
        AddReward(result, ResourceType.Gems, bundle.gems);
        AddReward(result, ResourceType.Reputation, bundle.reputation);
        AddReward(result, ResourceType.ResortValue, bundle.resortValue);
        return result;
    }

    private static void AddReward(List<VipReward> list, ResourceType type, int amount)
    {
        if (amount > 0) list.Add(new VipReward { resource = type, amount = amount });
    }

    private void OnValidate()
    {
        energyCap = Mathf.Max(1, energyCap);
        defaultServiceDurationS = Mathf.Max(0.1f, defaultServiceDurationS);
        waveArrivalDurationS = Mathf.Max(1f, waveArrivalDurationS);
        noWorkerSpeed = Mathf.Clamp(noWorkerSpeed, 0.05f, 1f);
        workerCapRatio = Mathf.Clamp(workerCapRatio, 0.1f, 0.99f);
        waveFloor = Mathf.Clamp01(waveFloor);
        unitFloor = Mathf.Clamp(unitFloor, -2f, 1f);
        unhappyEscalationStrength = Mathf.Max(0f, unhappyEscalationStrength);
        unhappyEscalationExponent = Mathf.Clamp(unhappyEscalationExponent, 1f, 10f);
        oceanViewWeight = Mathf.Max(1f, oceanViewWeight);

        if (waves != null)
        {
            for (int i = 0; i < waves.Count; i++)
                if (waves[i] != null && waves[i].waveScale <= 0f)
                    waves[i].waveScale = 1f;
        }
    }

    // =========================================================================
    // DÁTOVÉ ŠTRUKTÚRY
    // =========================================================================
    [Serializable]
    public sealed class ResourceBundle
    {
        [Min(0)] public int coins;
        [Min(0)] public int energy;
        [Min(0)] public int materials;
        [Min(0)] public int gems;
        [Min(0)] public int reputation;
        [Min(0)] public int resortValue;
    }

    [Serializable]
    public sealed class WaveDemandRow
    {
        [Min(1)] public int waveNumber = 1;
        [Min(0.1f)] public float waveScale = 1.0f;
        [Min(0)] public int reputationReward;
        [Min(1)] public int visualGuests = 12;
        [Min(0)] public int rooms;
        [Min(0)] public int drinks;
        [Min(0)] public int food;
        [Min(0)] public int relax;
        [Min(0)] public int oceanView;
    }

    [Serializable]
    public sealed class BuildingLevelConfig
    {
        [Min(1)] public int level = 1;
        [Min(0)] public int capacity = 3;
        [Min(0)] public int workerSlots = 1;
        [Min(0)] public int coinCost;
        [Min(0)] public int materialCost;
        [Min(0)] public int resortValueGain;
        [Range(0f, 1f)] public float qualityBonus;
    }

    [Serializable]
    public sealed class BuildingConfig
    {
        public string buildingId;
        public string displayName;
        public string offeredNeedName;
        [Min(0f)] public float serviceDurationOverride;
        public List<BuildingLevelConfig> levels = new List<BuildingLevelConfig>();
    }

    [Serializable]
    public sealed class ManagerConfig
    {
        public string managerId;
        public string displayName;
        public string buildingId;
        [Min(0)] public int coinPrice = 1500;
        [Min(0)] public int gemPrice = 5;
        [Range(1f, 2f)] public float speedMultiplier = 1.2f;
        [Min(0)] public int resortValueGain = 50;
    }

    [Serializable]
    public sealed class SpecialistConfig
    {
        public string specialistId;
        public string displayName;
        [Min(0)] public int coinPrice = 2000;
        [Min(0)] public int gemPrice = 5;
        [Min(0)] public int resortValueGain = 50;
    }

    [Serializable]
    public sealed class AreaUnlockConfig
    {
        public string areaId;
        public string displayName;
        public bool isVipOnly;
        [Min(1)] public int unlockAfterWave = 1;
        [Min(0)] public int unlockReputationThreshold = 50;
        [Min(0)] public int coinCost = 1200;
        [Min(0)] public int workersIncluded = 1;
        [Min(0)] public int resortValueOnUnlock = 150;
    }

    [Serializable]
    public sealed class VipRequirementConfig
    {
        public string requirementId;
        public bool isBonus;
        public bool startsReady;
        [Min(0)] public int materialsCost = 10;
        [Min(1f)] public float serveDurationSeconds = 12f;
        [Range(0, 5)] public int missingRoleStarCap;
    }

    [Serializable]
    public sealed class VipGuestConfig
    {
        public string guestId;
        public string displayName;
        [Min(1)] public int arrivalAfterWave = 5;
        [Min(0)] public int reputationReward = 100;
        [Min(0)] public int previewCoinsMin = 1000;
        [Min(0)] public int previewCoinsMax = 1500;
        public ResourceBundle baseRewards = new ResourceBundle();
        public ResourceBundle bonusRewards = new ResourceBundle();
        public List<VipRequirementConfig> requirements = new List<VipRequirementConfig>();
    }

    private static BuildingConfig CreateDefaultWaveBuilding(string id, string displayName, string needName)
    {
        return new BuildingConfig
        {
            buildingId = id,
            displayName = displayName,
            offeredNeedName = needName,
            serviceDurationOverride = 0f,
            levels = new List<BuildingLevelConfig>
            {
                new BuildingLevelConfig { level = 1, capacity = 3,  workerSlots = 1, coinCost = 0,    materialCost = 0, resortValueGain = 0,   qualityBonus = 0f    },
                new BuildingLevelConfig { level = 2, capacity = 5,  workerSlots = 1, coinCost = 500,  materialCost = 0, resortValueGain = 100, qualityBonus = 0f    },
                new BuildingLevelConfig { level = 3, capacity = 7,  workerSlots = 1, coinCost = 1200, materialCost = 0, resortValueGain = 100, qualityBonus = 0f    },
                new BuildingLevelConfig { level = 4, capacity = 7,  workerSlots = 2, coinCost = 2500, materialCost = 3, resortValueGain = 200, qualityBonus = 0.10f },
                new BuildingLevelConfig { level = 5, capacity = 10, workerSlots = 3, coinCost = 5000, materialCost = 5, resortValueGain = 300, qualityBonus = 0.20f },
            }
        };
    }
}