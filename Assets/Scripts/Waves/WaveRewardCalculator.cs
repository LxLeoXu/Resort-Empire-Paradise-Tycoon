using UnityEngine;

public static class WaveRewardCalculator
{
    private const int FallbackCoinsPerNeed = 16;

    private static readonly int[] FallbackEnergyByStars =
    {
        0, // 0★
        0, // 1★
        1, // 2★
        2, // 3★
        3, // 4★
        5  // 5★
    };

    public static int CoinsPerNeed
    {
        get
        {
            var cfg = GameBalanceConfig.Instance;
            return cfg != null ? Mathf.Max(0, cfg.coinsPerNeed) : FallbackCoinsPerNeed;
        }
    }

    public static int GetStarRating(int satisfactionPercent)
    {
        int satisfaction = Mathf.Clamp(satisfactionPercent, 0, 100);
        var cfg = GameBalanceConfig.Instance;
        if (cfg != null)
            return cfg.GetWaveStars(satisfaction);

        if (satisfaction >= 90) return 5;
        if (satisfaction >= 80) return 4;
        if (satisfaction >= 70) return 3;
        if (satisfaction >= 55) return 2;
        return 1;
    }

    public static int CalculateEnergy(int satisfactionPercent)
    {
        var cfg = GameBalanceConfig.Instance;
        if (cfg != null)
            return Mathf.Max(0, cfg.GetWaveEnergyReward(satisfactionPercent));

        int stars = GetStarRating(satisfactionPercent);
        return FallbackEnergyByStars[stars];
    }

    public static float GetCoinMultiplier(int satisfactionPercent)
    {
        int satisfaction = Mathf.Clamp(satisfactionPercent, 0, 100);
        var cfg = GameBalanceConfig.Instance;
        if (cfg != null)
            return Mathf.Max(0f, cfg.GetWaveCoinMultiplier(satisfaction));

        int stars = GetStarRating(satisfaction);
        return stars == 1 ? 0.4f : satisfaction / 100f;
    }

    public static int CalculateCoins(int servedNeeds, int satisfactionPercent)
    {
        int needs = Mathf.Max(0, servedNeeds);
        return Mathf.RoundToInt(needs * CoinsPerNeed * GetCoinMultiplier(satisfactionPercent));
    }

    public static int CalculateMaterials(int satisfactionPercent)
    {
        int satisfaction = Mathf.Clamp(satisfactionPercent, 0, 100);
        var cfg = GameBalanceConfig.Instance;
        if (cfg != null)
            return Mathf.Max(0, cfg.GetWaveMaterialsReward(satisfaction));

        int stars = GetStarRating(satisfaction);
        if (stars < 4) return 0;
        if (stars == 5) return 3;
        if (satisfaction >= 85) return 2;
        return 1;
    }

    public static int CalculateReputation(int satisfactionPercent)
    => CalculateReputation(0, satisfactionPercent);

    public static int CalculateReputation(int waveId, int satisfactionPercent)
    {
        var cfg = GameBalanceConfig.Instance;
        if (GetStarRating(satisfactionPercent) < 3) return 0;
        int reward = cfg != null ? cfg.GetWaveReputationReward(waveId, satisfactionPercent) : 0;
        // Unnumbered and repeat waves may have no demand row.
        return reward > 0 ? reward : 15;
    }

    public static int CalculateResortValue(int servedNeeds, int satisfactionPercent)
    {
        int needs = Mathf.Max(0, servedNeeds);
        var cfg = GameBalanceConfig.Instance;
        if (cfg != null)
            return Mathf.RoundToInt(needs * cfg.resortValuePerNeed) + cfg.GetWaveResortValueBonus(satisfactionPercent);

        return Mathf.RoundToInt(needs * 1.25f);
    }

    public static WaveRewardsData CalculateRewards(int servedGuests, int satisfactionPercent)
    => CalculateRewards(servedGuests, satisfactionPercent, 0);

    public static WaveRewardsData CalculateRewards(int servedGuests, int satisfactionPercent, int waveId)
    {
        int guests = Mathf.Max(0, servedGuests);
        int satisfaction = Mathf.Clamp(satisfactionPercent, 0, 100);

        int coins = CalculateCoins(guests, satisfaction);
        int energy = CalculateEnergy(satisfaction);
        int resortValue = CalculateResortValue(guests, satisfaction);
        int materials = CalculateMaterials(satisfaction);
        int reputation = CalculateReputation(waveId, satisfaction);

        return new WaveRewardsData(coins, energy, resortValue, materials, reputation);
    }
}