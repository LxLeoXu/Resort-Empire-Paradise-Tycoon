using System;
using System.Collections;
using UnityEngine;

public sealed class DailyRewardController : MonoBehaviour, IGameSaveParticipant
{
    [SerializeField] private DailyRewardWindow rewardWindow;
    [Header("Fallback (použije sa len ak chýba GameBalanceConfig)")]
    [SerializeField] private ResourceType rewardType = ResourceType.Energy;
    [SerializeField, Min(1)] private int rewardAmount = 3;
    [SerializeField] private Sprite rewardIcon;

    [Header("Odmena po návrate")]
    [Tooltip("Po koľkých dňoch bez hrania hráč dostane odmenu.")]
    [SerializeField, Min(1)] private int comebackAfterDays = 3;
    [Tooltip("Pevná výška odmeny v minciach, nerastie s počtom dní.")]
    [SerializeField, Min(1)] private int comebackCoins = 200;
    [Tooltip("Ikona v okne. Ak je prázdna, použije sa ikona dennej odmeny.")]
    [SerializeField] private Sprite comebackIcon;

    private DailyRewardCalendar calendar = new();
    private bool ready, transaction;

    public string SaveKey => "daily-reward.v1";
    public int LatestSeenDay => calendar.latestSeenDay;
    public int LastClaimDay => calendar.lastClaimDay;
    public bool IsReady => ready;
    public bool IsAvailable => ready && (calendar.comebackPending || calendar.CanClaim(Today()));
    public string LastError { get; private set; }

#if UNITY_EDITOR
    public Func<DateTime> DateOverride;
#endif

    private DateTime Today()
    {
#if UNITY_EDITOR
        if (DateOverride != null) return DateOverride().Date;
#endif
        return DateTime.Today;
    }

    private WaveManager waves;
    private float nextCheck;
    private DateTime evaluatedDay;

    private void Update()
    {
        if (!ready || Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + 1f;
        if (Today() != evaluatedDay) EvaluateDay();
    }

    private IEnumerator Start()
    {
        while (GamePersistence.Instance == null || !GamePersistence.Instance.IsReady) yield return null;
        waves = FindFirstObjectByType<WaveManager>();
        ready = true;
        if (rewardWindow != null)
        {
            rewardWindow.ClaimRequested = TryClaim;
            rewardWindow.Closed += EvaluateDay;
        }
        EvaluateDay();
    }

    private void OnDestroy()
    {
        if (rewardWindow != null)
        {
            rewardWindow.ClaimRequested = null;
            rewardWindow.Closed -= EvaluateDay;
        }
    }

    private void OnApplicationPause(bool paused)
    {
        if (!paused && ready) EvaluateDay();
    }

    public void EvaluateDay()
    {
        if (DevDebugManager.DisableDailyReward)
        {
            if (rewardWindow != null && rewardWindow.IsOpen) rewardWindow.Hide();
            return;
        }
        if (!ready || transaction) return;
        if ((rewardWindow == null || !rewardWindow.IsOpen) && !ModalWindow.CanShowBetweenWaves(waves?.Session))
        {
            evaluatedDay = default;
            return;
        }
        evaluatedDay = Today();
        // Nárok na odmenu po návrate sa uloží hneď spolu s dňom
        if (calendar.Observe(Today(), comebackAfterDays)) GamePersistence.Instance.SaveNow();
        if (rewardWindow == null) return;

        bool comeback = calendar.comebackPending;
        if (!comeback && !calendar.CanClaim(Today()))
        {
            if (rewardWindow.IsOpen) rewardWindow.Hide();
            return;
        }
        if (rewardWindow.IsOpen && rewardWindow.IsWelcomeBack == comeback) return;

        // Najprv odmena po návrate, denná sa ukáže po zatvorení okna
        if (comeback)
        {
            Sprite icon = comebackIcon != null ? comebackIcon : rewardIcon;
            rewardWindow.Show(icon, comebackCoins, GameText.Resource(ResourceType.Coins), true);
            return;
        }

        GetPreview(out ResourceType showType, out int showAmount);
        int displayAmount = showType == ResourceType.Energy
            ? Mathf.Min(showAmount, Mathf.Max(0, ResourceManager.MaxEnergy - ResourceManager.Instance.GetResource(ResourceType.Energy)))
            : showAmount;
        rewardWindow.Show(rewardIcon, displayAmount, GameText.Resource(showType));
    }

    public bool TryClaim()
    {
        if (DevDebugManager.DisableDailyReward) return false;
        if (!ready || transaction || GamePersistence.IsRestoring || GamePersistence.IsPaused) return false;
        DateTime today = Today();
        calendar.Observe(today, comebackAfterDays);
        bool comeback = calendar.comebackPending;

        // Okno ukazuje inú odmenu, než je na rade: najprv ho prekresli
        if (rewardWindow != null && rewardWindow.IsOpen && rewardWindow.IsWelcomeBack != comeback)
        {
            EvaluateDay();
            return false;
        }

        if (!comeback && !calendar.CanClaim(today))
        {
            LastError = "Daily reward is not available for this date.";
            EvaluateDay();
            return false;
        }

        var resources = ResourceManager.Instance;
        if (resources == null) return false;

        var before = resources.CaptureResources();
        int prevClaim = calendar.lastClaimDay;
        transaction = true;
        bool committed = false;

        try
        {
            if (comeback)
            {
                calendar.comebackPending = false;
                if (!TryAdd(resources, ResourceType.Coins, comebackCoins))
                {
                    LastError = "The reward cannot be added (resource limit reached).";
                    return false;
                }
            }
            else
            {
                calendar.lastClaimDay = DailyRewardCalendar.Day(today);
                var cfg = GameBalanceConfig.Instance;

                if (cfg != null && cfg.dailyReward != null)
                {
                    var r = cfg.dailyReward;
                    if (!TryAdd(resources, ResourceType.Coins, r.coins) ||
                        !TryAdd(resources, ResourceType.Energy, r.energy) ||
                        !TryAdd(resources, ResourceType.Materials, r.materials) ||
                        !TryAdd(resources, ResourceType.Gems, r.gems) ||
                        !TryAdd(resources, ResourceType.Reputation, r.reputation) ||
                        !TryAdd(resources, ResourceType.ResortValue, r.resortValue))
                    {
                        LastError = "The reward cannot be added (resource limit reached).";
                        return false;
                    }
                }
                else
                {
                    if (rewardAmount <= 0 || !Enum.IsDefined(typeof(ResourceType), rewardType)) return false;
                    if (!TryAdd(resources, rewardType, rewardAmount))
                    {
                        LastError = "The reward cannot be added (resource limit reached).";
                        return false;
                    }
                }
            }

            if (!GamePersistence.Instance.SaveNow())
            {
                LastError = "Could not save the daily reward. Please try again.";
                return false;
            }

            committed = true;
            LastError = null;
            return true;
        }
        catch (Exception error)
        {
            LastError = error.Message;
            return false;
        }
        finally
        {
            try
            {
                if (!committed)
                {
                    calendar.lastClaimDay = prevClaim;
                    calendar.comebackPending = comeback;
                    resources.RestoreResources(before);
                }
            }
            finally { transaction = false; }
        }
    }

    private void GetPreview(out ResourceType type, out int amount)
    {
        var r = GameBalanceConfig.Instance?.dailyReward;
        if (r != null)
        {
            if (r.energy > 0) { type = ResourceType.Energy; amount = r.energy; return; }
            if (r.coins > 0) { type = ResourceType.Coins; amount = r.coins; return; }
            if (r.materials > 0) { type = ResourceType.Materials; amount = r.materials; return; }
            if (r.gems > 0) { type = ResourceType.Gems; amount = r.gems; return; }
        }
        type = rewardType;
        amount = rewardAmount;
    }

    private static bool TryAdd(ResourceManager resources, ResourceType type, int amount)
    {
        if (amount <= 0) return true;
        if (type == ResourceType.Energy && resources.GetResource(ResourceType.Energy) >= ResourceManager.MaxEnergy)
            return true;
        return resources.AddResource(type, amount);
    }

    public string CaptureSaveJson() => JsonUtility.ToJson(calendar);

    public void RestoreSaveJson(string json)
    {
        var saved = JsonUtility.FromJson<DailyRewardCalendar>(json);
        if (saved == null || !saved.IsValid()) throw new ArgumentException("Invalid daily reward calendar.");
        calendar = saved;
    }
}