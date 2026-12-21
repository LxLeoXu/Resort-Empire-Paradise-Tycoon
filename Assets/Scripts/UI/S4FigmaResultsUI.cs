using TMPro;
using UnityEngine;
using UnityEngine.UI;

public partial class S4FigmaResultsUI : MonoBehaviour
{
    [Header("Performance")]
    [SerializeField] private TMP_Text guestsText;
    [SerializeField] private TMP_Text satisfactionText;
    [SerializeField] private TMP_Text statusLine1Text;
    [SerializeField] private TMP_Text statusLine2Text;
    

[Header("Rewards")]
[SerializeField] private TMP_Text coinsRewardText;
// SCRUM-531: Rozpis ziskanych minci.
[SerializeField] private TMP_Text coinsBreakdownText;
[SerializeField] private TMP_Text energyRewardText;
[SerializeField] private TMP_Text resortValueRewardText;

// SCRUM-503: Zobrazenie ziskanych materialov
[SerializeField] private TMP_Text materialsRewardText;

    [Header("Stars")]
    [SerializeField] private Image[] starImages;

    [SerializeField]
    private Color activeStarColor =
        new Color(1f, 0.75f, 0.10f);

    [SerializeField]
    private Color inactiveStarColor =
        new Color(0.62f, 0.65f, 0.68f);

    [Header("Claim")]
    [SerializeField] private ClaimRewards claimRewards;
    [SerializeField] private bool hideOnStart = true;

    private bool resultsShown;

    public bool HasClaimedWave(int waveId)
    {
        return claimRewards != null &&
               claimRewards.HasClaimedWave(waveId);
    }

    public void BeginTestWave(int waveId)
    {
        claimRewards?.BeginTestWave(waveId);
    }

    private void OnEnable()
    {
        if (claimRewards != null)
        {
            claimRewards.OnClaimed -= HideResults;
            claimRewards.OnClaimed += HideResults;
        }
    }

    private void OnDisable()
    {
        if (claimRewards != null)
            claimRewards.OnClaimed -= HideResults;
    }

    private void Start()
    {
        if (hideOnStart && !resultsShown)
            gameObject.SetActive(false);
    }

    public void ShowResults(
        int servedGuests,
        int satisfactionPercent)
    {
        ShowResults(
            servedGuests,
            -1,
            satisfactionPercent);
    }

    public void ShowResults(
        int servedGuests,
        int totalGuests,
        int satisfactionPercent)
    {
        ShowWaveResults(
            0,
            servedGuests,
            totalGuests,
            satisfactionPercent);
    }

    public bool ShowWaveResults(
        int waveId,
        int servedGuests,
        int totalGuests,
        int satisfactionPercent,
        string positiveFeedback = null,
        string negativeFeedback = null,
        bool restoreExistingReward = false,
        int vipServed = 0,
        int? servedNeeds = null)
    {
        if (waveId < 0)
            return false;

        if (claimRewards == null)
        {
            Debug.LogError(
                "S4: ClaimRewards nie je priradeny!",
                this);

            return false;
        }

        ResourceManager manager = ResourceManager.Instance;

        if (manager == null)
        {
            Debug.LogError(
                "S4: ResourceManager neexistuje!",
                this);

            return false;
        }

        int guests = Mathf.Max(0, servedGuests);
        // Keep rewards and the coin breakdown based on completed services.
        int rewardNeeds = Mathf.Max(0, servedNeeds ?? servedGuests);

        int satisfaction = Mathf.Clamp(
            satisfactionPercent,
            0,
            100);

        WaveRewardsData calculated =
            WaveRewardCalculator.CalculateRewards(
                rewardNeeds,
                satisfaction);

        int currentEnergy =
            manager.GetResource(ResourceType.Energy);

        int energySpace = Mathf.Max(
            0,
            ResourceManager.MaxEnergy - currentEnergy);

        int vipMaterials = Mathf.Max(0, vipServed);

        int waveMaterials = Mathf.Max(
            0,
            calculated.materials);

        int totalMaterials = waveMaterials + vipMaterials;

        WaveRewardsData rewards = new WaveRewardsData(
            Mathf.Max(0, calculated.coins),
            Mathf.Clamp(calculated.energy, 0, energySpace),
            Mathf.Max(0, calculated.resortValue),
            totalMaterials,
            Mathf.Max(0, calculated.reputation));

        int gems = manager.GetFirstFiveStarGemReward(waveId, WaveRewardCalculator.GetStarRating(satisfaction),
            claimRewards.HasPendingFirstFiveStarBonus);
        rewards.gems = gems;
        rewards.firstFiveStarBonus = gems > 0;

        // Iba nova vlna moze pripravit novu odmenu.
        bool alreadyPrepared = restoreExistingReward && claimRewards.HasPendingReward && claimRewards.CaptureState().waveId == waveId;
        if (alreadyPrepared) rewards = claimRewards.CaptureState().rewards;
        if (!alreadyPrepared && !(restoreExistingReward
            ? claimRewards.PrepareCompletedWave(waveId, rewards)
            : claimRewards.SetRewardsForWave(waveId, rewards)))
        {
            Debug.LogWarning(
                "S4: Odmena pre tuto vlnu sa neda znova pripravit.");

            return false;
        }

        if (guestsText != null)
        {
            guestsText.text = totalGuests > 0
                ? guests + "/" + totalGuests
                : guests.ToString();
        }

        if (!IsVipVariant)
        {
            SetWaveHeadings();
            SetNamedText("SatisfactionLabel", GetWaveSatisfactionLabel());
        }

        if (satisfactionText != null)
            satisfactionText.text = satisfaction + "%";

        SetFeedback(statusLine1Text, positiveFeedback);
        SetFeedback(statusLine2Text, negativeFeedback);

        if (coinsRewardText != null)
            coinsRewardText.text =
                GameText.Get("reward_coins", "+{0} Coins", rewards.coins);
            // SCRUM-531: Rozpis musi zodpovedat pripravenej odmene.
ShowCoinsBreakdown(
    rewardNeeds,
    satisfaction,
    rewards.coins);

        if (energyRewardText != null)
            energyRewardText.text = GameText.Get("reward_energy", "+{0} Energy", rewards.energy);

        if (resortValueRewardText != null)
            resortValueRewardText.text =
                GameText.Get("s5_resort_gain", "+{0} Resort Value", rewards.resortValue);

        if (materialsRewardText != null)
            materialsRewardText.text =
                GameText.Get("reward_materials", "+{0} Materials", rewards.materials);

        if (reputationRewardText != null)
            reputationRewardText.text =
                GameText.Get("reward_reputation", "+{0} Reputation", rewards.reputation);

        ShowGemReward(rewards.gems);
        UpdateStars(satisfaction);

        resultsShown = true;
        gameObject.SetActive(true);

        Debug.Log(
            $"[S4 REWARDS] Wave {waveId}: " +
            $"Guests={guests}, " +
            $"Satisfaction={satisfaction}%, " +
            $"Coins={rewards.coins}, " +
            $"Energy={rewards.energy}, " +
            $"ResortValue={rewards.resortValue}, " +
            $"Materials={rewards.materials}, " +
            $"Reputation={rewards.reputation}, " +
            $"VIP Served={vipServed}");

        return true;
    }

    private void SetWaveHeadings()
    {
        SetNamedText("TitleText", GameText.Get("s4_wave_complete", "WAVE COMPLETE!"));
        SetNamedText("PerformanceTitle", GameText.Get("s4_performance", "PERFORMANCE"));
        SetNamedText("GuestsLabel", GameText.Get("s4_guests_served", "Guests Served"));
        SetNamedText("RewardsTitle", GameText.Get("s4_rewards_earned", "REWARDS EARNED"));
    }

    private static string GetWaveSatisfactionLabel() =>
        GameText.Get("WaveSatisfaction_Label", "Wave Satisfaction");

// SCRUM-531 + SCRUM-532 + SCRUM-533
private void ShowCoinsBreakdown(
    int servedNeeds,
    int satisfactionPercent,
    int actualCoins)
{
    if (coinsBreakdownText == null)
        return;

    // Rozpis patri iba beznej vlne S4, nie VIP S8.
    if (IsVipVariant)
    {
        coinsBreakdownText.gameObject.SetActive(false);
        return;
    }

    coinsBreakdownText.gameObject.SetActive(true);

    int stars = WaveRewardCalculator.GetStarRating(
        satisfactionPercent);

    float multiplier = WaveRewardCalculator.GetCoinMultiplier(
        satisfactionPercent);

    int calculatedCoins = WaveRewardCalculator.CalculateCoins(
        servedNeeds,
        satisfactionPercent);

    // Pri obnovenej starej odmene nesmieme zobrazit
    // nespravny matematicky rozpis.
    bool matches = calculatedCoins == actualCoins;

    string key = matches
        ? "WaveCoins_Breakdown"
        : "WaveCoins_Saved";

    string fallback = matches
        ? "{0} needs × {1} Coins × {2:0.00} ({3}★) = {4} Coins"
        : "Saved reward: {0} Coins";

    object[] arguments = matches
        ? new object[]
        {
            servedNeeds,
            WaveRewardCalculator.CoinsPerNeed,
            multiplier,
            stars,
            actualCoins
        }
        : new object[] { actualCoins };

    coinsBreakdownText.text = GameText.Get(key, fallback, arguments);
}
    private void UpdateStars(int satisfaction)
    {
        int stars =
            WaveRewardCalculator.GetStarRating(satisfaction);

        if (starImages == null)
            return;

        for (int i = 0; i < starImages.Length; i++)
        {
            if (starImages[i] != null)
            {
                starImages[i].color =
                    i < stars
                        ? activeStarColor
                        : inactiveStarColor;
            }
        }
    }

    private void SetFeedback(
        TMP_Text textField,
        string message)
    {
        if (textField == null)
            return;

        bool hasMessage =
            !string.IsNullOrWhiteSpace(message);

        textField.gameObject.SetActive(hasMessage);

        if (hasMessage)
            textField.text = message;
    }

    public void HideResults()
    {
        resultsShown = false;
        gameObject.SetActive(false);
    }

    public void ShowVipResults(
        int completedRequests,
        int totalRequests,
        int satisfactionPercent,
        int stars,
        System.Collections.Generic.List<VipReward> earnedRewards)
    {
        if (claimRewards != null)
            claimRewards.PrepareVipDisplayOnly();

        // The fallback reuses S4: ordinary-wave rows must not leak into VIP results.
        if (!IsVipVariant) SetWaveHeadings();
        SetNamedText("SatisfactionLabel", GameText.Get("s8_vip_rating", "VIP rating"));
        if (coinsBreakdownText != null) coinsBreakdownText.gameObject.SetActive(false);
        if (gemsRewardText != null) gemsRewardText.gameObject.SetActive(false);

        if (guestsText != null)
            guestsText.text = $"{completedRequests}/{totalRequests}";

        if (satisfactionText != null)
            satisfactionText.text = $"{satisfactionPercent}%";

        SetFeedback(statusLine1Text, GameText.Get("s8_visit_completed_message", "VIP Visit Completed!"));
        SetFeedback(statusLine2Text, null);

        int coins = 0, energy = 0, resort = 0, materials = 0, reputation = 0;
        if (earnedRewards != null)
        {
            foreach (var r in earnedRewards)
            {
                switch (r.resource)
                {
                    case ResourceType.Coins: coins += r.amount; break;
                    case ResourceType.Energy: energy += r.amount; break;
                    case ResourceType.ResortValue: resort += r.amount; break;
                    case ResourceType.Materials: materials += r.amount; break;
                    case ResourceType.Reputation: reputation += r.amount; break;
                }
            }
        }

        if (coinsRewardText != null) coinsRewardText.text = GameText.Get("reward_coins", "+{0} Coins", coins);
        if (energyRewardText != null) energyRewardText.text = GameText.Get("reward_energy", "+{0} Energy", energy);
        if (resortValueRewardText != null) resortValueRewardText.text = GameText.Get("s5_resort_gain", "+{0} Resort Value", resort);
        if (materialsRewardText != null) materialsRewardText.text = GameText.Get("reward_materials", "+{0} Materials", materials);
        if (reputationRewardText != null) reputationRewardText.text = GameText.Get("reward_reputation", "+{0} Reputation", reputation);

        if (starImages != null)
        {
            for (int i = 0; i < starImages.Length; i++)
            {
                if (starImages[i] != null)
                    starImages[i].color = i < stars ? activeStarColor : inactiveStarColor;
            }
        }

        resultsShown = true;
        gameObject.SetActive(true);
    }

#if UNITY_EDITOR
    public void EditorBind(
        TMP_Text guests,
        TMP_Text satisfaction,
        TMP_Text status1,
        TMP_Text status2,
        TMP_Text coins,
        TMP_Text energy,
        TMP_Text resort,
        Image[] stars,
        ClaimRewards claim)
    {
        guestsText = guests;
        satisfactionText = satisfaction;
        statusLine1Text = status1;
        statusLine2Text = status2;
        coinsRewardText = coins;
        energyRewardText = energy;
        resortValueRewardText = resort;
        starImages = stars;
        claimRewards = claim;
    }
#endif
}