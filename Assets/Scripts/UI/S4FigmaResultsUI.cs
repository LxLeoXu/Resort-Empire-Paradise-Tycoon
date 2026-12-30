using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class S4FigmaResultsUI : MonoBehaviour
{
    [Serializable]
    private sealed class FeedbackRow
    {
        public GameObject root;
        public Image icon;
        public TMP_Text text;
    }

    [Header("Výkon")]
    [SerializeField] private TMP_Text waveText;
    [SerializeField] private TMP_Text guestsText;
    [SerializeField] private TMP_Text satisfactionText;
    [SerializeField] private FeedbackRow positiveRow;
    [SerializeField] private FeedbackRow improvementRow;
    [SerializeField] private Sprite goodIcon;
    [SerializeField] private Sprite warningIcon;
    [SerializeField] private StarRow stars;

    [Header("Odmeny")]
    [SerializeField] private TMP_Text coinsBreakdownText;
    [SerializeField] private GameObject coinBoostTag;
    [SerializeField] private TMP_Text coinBoostText;
    [SerializeField] private RewardRow[] rewardRows;
    [SerializeField] private ClaimRewards claimRewards;

    [SerializeField] private bool hideOnStart = true;

    private bool resultsShown;
    private static S4FigmaResultsUI visible;
    public static bool IsShowing => visible != null && visible.isActiveAndEnabled && visible.resultsShown;

    public bool HasClaimedWave(int waveId) => claimRewards != null && claimRewards.HasClaimedWave(waveId);

    public void BeginTestWave(int waveId) => claimRewards?.BeginTestWave(waveId);

    private void OnEnable()
    {
        if (claimRewards == null) return;
        claimRewards.OnClaimed -= HideResults;
        claimRewards.OnClaimed += HideResults;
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
        if (waveId < 0) return false;

        if (claimRewards == null)
        {
            Debug.LogError("S4: ClaimRewards nie je priradeny!", this);
            return false;
        }

        ResourceManager manager = ResourceManager.Instance;
        if (manager == null)
        {
            Debug.LogError("S4: ResourceManager neexistuje!", this);
            return false;
        }

        int guests = Mathf.Max(0, servedGuests);
        int rewardNeeds = Mathf.Max(0, servedNeeds ?? servedGuests);
        int satisfaction = Mathf.Clamp(satisfactionPercent, 0, 100);

        WaveRewardsData calculated = WaveRewardCalculator.CalculateRewards(rewardNeeds, satisfaction, waveId);
        int energySpace = Mathf.Max(0, ResourceManager.MaxEnergy - manager.GetResource(ResourceType.Energy));

        int totalMaterials = Mathf.Max(0, calculated.materials);

        WaveRewardsData rewards = new WaveRewardsData(
            Mathf.Max(0, calculated.coins),
            Mathf.Clamp(calculated.energy, 0, energySpace),
            Mathf.Max(0, calculated.resortValue),
            totalMaterials,
            Mathf.Max(0, calculated.reputation));

        rewards.gems = manager.GetFirstFiveStarGemReward(waveId, WaveRewardCalculator.GetStarRating(satisfaction),
            claimRewards.HasPendingFirstFiveStarBonus);
        rewards.firstFiveStarBonus = rewards.gems > 0;

        bool alreadyPrepared = restoreExistingReward && claimRewards.HasPendingReward && claimRewards.CaptureState().waveId == waveId;
        if (alreadyPrepared) rewards = claimRewards.CaptureState().rewards;
        if (!alreadyPrepared && !(restoreExistingReward
            ? claimRewards.PrepareCompletedWave(waveId, rewards)
            : claimRewards.SetRewardsForWave(waveId, rewards)))
        {
            Debug.LogWarning("S4: Odmena pre tuto vlnu sa neda znova pripravit.");
            return false;
        }

        Put(waveText, GameText.Get("s4_wave_number", "Wave {0}", waveId));
        Put(guestsText, totalGuests > 0 ? guests + "/" + totalGuests : guests.ToString());
        Put(satisfactionText, satisfaction + "%");
        ShowFeedback(positiveRow,
            WithHeading("s4_what_went_well", "What went well", positiveFeedback),
            positiveFeedback != GameText.Get("WaveFeedback_NoData", "Not enough data yet"));
        ShowFeedback(improvementRow,
            WithHeading("s4_needs_improvement", "Needs improvement", negativeFeedback),
            negativeFeedback == GameText.Get("WaveFeedback_Smooth", "Everything ran smoothly"));
        ShowCoinsBreakdown(rewardNeeds, satisfaction, rewards.coins);
        ShowRewards(type => type switch
        {
            ResourceType.Reputation => rewards.reputation,
            ResourceType.Coins => rewards.coins,
            ResourceType.Energy => rewards.energy,
            ResourceType.Materials => rewards.materials,
            ResourceType.ResortValue => rewards.resortValue,
            ResourceType.Gems => rewards.gems,
            _ => 0
        });
        Open(WaveRewardCalculator.GetStarRating(satisfaction));

        Debug.Log(
            $"[S4 REWARDS] Wave {waveId}: Guests={guests}, Satisfaction={satisfaction}%, " +
            $"Coins={rewards.coins}, Energy={rewards.energy}, ResortValue={rewards.resortValue}, " +
            $"Materials={rewards.materials}, Reputation={rewards.reputation}, VIP Served={vipServed}");
        return true;
    }

    public void ShowVipResults(
        int completedRequests,
        int totalRequests,
        int satisfactionPercent,
        int rating,
        List<VipReward> earnedRewards)
    {
        if (claimRewards != null)
            claimRewards.PrepareVipDisplayOnly();

        Put(waveText, GameText.Get("s8_visit_completed_message", "VIP Visit Completed!"));
        Put(guestsText, completedRequests + "/" + totalRequests);
        Put(satisfactionText, satisfactionPercent + "%");
        ShowFeedback(positiveRow, null, true);
        ShowFeedback(improvementRow, null, true);
        if (coinsBreakdownText != null)
            coinsBreakdownText.gameObject.SetActive(false);
        if (coinBoostTag != null)
            coinBoostTag.SetActive(false);

        ShowRewards(type =>
        {
            int amount = 0;
            if (earnedRewards != null)
                foreach (var reward in earnedRewards)
                    if (reward.resource == type)
                        amount += reward.amount;
            return amount;
        });
        Open(rating);
    }

    public void HideResults()
    {
        resultsShown = false;
        gameObject.SetActive(false);
    }

    private void Open(int rating)
    {
        visible = this;
        resultsShown = true;
        gameObject.SetActive(true);
        if (stars != null)
            stars.Show(rating);
    }

    private void ShowRewards(Func<ResourceType, int> amountOf)
    {
        if (rewardRows == null) return;
        foreach (var row in rewardRows)
            row.Show(amountOf(row.resource));
    }

    private void ShowFeedback(FeedbackRow row, string message, bool good)
    {
        if (row == null || row.root == null) return;
        row.root.SetActive(!string.IsNullOrWhiteSpace(message));
        row.icon.sprite = good ? goodIcon : warningIcon;
        row.text.text = message;
    }

    private static string WithHeading(string key, string fallback, string message) =>
        string.IsNullOrWhiteSpace(message)
            ? message
            : "<size=70%><b>" + GameText.Get(key, fallback) + "</b></size>\n" + message;

    private void ShowCoinsBreakdown(int servedNeeds, int satisfactionPercent, int actualCoins)
    {
        if (coinsBreakdownText == null) return;

        bool matches = WaveRewardCalculator.CalculateCoins(servedNeeds, satisfactionPercent) == actualCoins;
        coinsBreakdownText.gameObject.SetActive(true);
        coinsBreakdownText.text = matches
            ? GameText.Get("WaveCoins_Breakdown", "{0} needs × {1} × satisfaction", servedNeeds, WaveRewardCalculator.CoinsPerNeed)
            : GameText.Get("WaveCoins_Saved", "Includes a saved reward");

        if (coinBoostTag == null) return;
        coinBoostTag.SetActive(matches);
        Put(coinBoostText, GameText.Get("WaveCoins_Boost", "×{0}",
            WaveRewardCalculator.GetCoinMultiplier(satisfactionPercent).ToString("0.##", CultureInfo.InvariantCulture)));
    }

    private static void Put(TMP_Text field, string value)
    {
        if (field != null)
            field.text = value;
    }
}