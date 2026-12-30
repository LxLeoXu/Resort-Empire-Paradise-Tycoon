using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;

public enum VipRequirementState
{
    Missing,
    Ready,
    InProgress,
    Completed
}

public enum VipSpeedUpResult
{
    Success,
    NotAvailable,
    NotEnoughEnergy,
    Failed
}

[Serializable]
public sealed class VipRequirementTimerSave
{
    public string requirementId;
    public float remainingSeconds;
    public float durationSeconds;
}

[Serializable]
public sealed class VipVisitSave
{
    public bool offered, waiting, rewarded;
    public string guestId;
    public int afterWave, nextOfferWave;
    public List<int> paidMaterials = new();
    public List<string> fulfilled = new();
    public List<string> completed = new();
    public List<string> speedUpUsed = new();
    public VipStayResult result;
    public List<VipRequirementTimerSave> activeTimers = new();
}

[Serializable]
public sealed class VipGuestSlot
{
    public VipGuestDefinition definition;
    [Min(1)] public int arrivalAfterWave = 3;
}

public sealed class VipGuestController : MonoBehaviour, IGameSaveParticipant
{
    public static int SpeedUpEnergyCost
    {
        get
        {
            var cfg = GameBalanceConfig.Instance;
            return cfg != null ? Mathf.Max(1, cfg.vipSpeedUpEnergyCost) : BuildingService.BoostEnergyCost;
        }
    }

    public const float MinSpeedUpRemainingSeconds = 0.5f;

    [Header("VIP hostia (poradie = poradie príchodov)")]
    [SerializeField] private List<VipGuestSlot> guests = new();
    [Header("Fallback hodnoty (ak chýba GameBalanceConfig)")]
    [SerializeField, Min(1)] private int vipReputationReward = 100;
    [SerializeField, Min(1)] private int returnAfterWaves = 1;
    [SerializeField] private UnityEvent onVipArrived = new();

    [Header("VIP Speed Up (fallback)")]
    [Range(0.05f, 0.95f)][SerializeField] private float speedUpRemainingFraction = 0.5f;

    [Header("VIP Spokojnosť a Hranice hviezdičiek (fallback)")]
    [Range(0, 100)][SerializeField] private int bonusWeightPercent = 25;
    [Range(0, 100)][SerializeField] private int star1Threshold = 0;
    [Range(0, 100)][SerializeField] private int star2Threshold = 30;
    [Range(0, 100)][SerializeField] private int star3Threshold = 50;
    [Range(0, 100)][SerializeField] private int star4Threshold = 70;
    [Range(0, 100)][SerializeField] private int star5Threshold = 90;

    [Header("VIP Strop hviezd pri chýbajúcej role (fallback)")]
    [Range(1, 5)][SerializeField] private int missingRoleStarCap = 3;

    [Header("S8 Výsledok")]
    [SerializeField] private S4FigmaResultsUI resultsUI;

    public event Action<VipGuestDefinition> GuestArrived;
    public event Action<VipGuestDefinition> VisitRestored;
    public event Action Changed;
    public event Action<int, int, int, List<VipReward>> VipCompleted;

    private float EffectiveMinSpeedUpRemainingSeconds =>
        GameBalanceConfig.Instance != null ? Mathf.Max(0.1f, GameBalanceConfig.Instance.vipMinSpeedUpRemainingS) : MinSpeedUpRemainingSeconds;

    private float EffectiveSpeedUpRemainingFraction =>
        GameBalanceConfig.Instance != null ? Mathf.Clamp(GameBalanceConfig.Instance.vipSpeedUpRemainingFraction, 0.05f, 0.95f) : speedUpRemainingFraction;

    private int EffectiveBonusWeightPercent =>
        GameBalanceConfig.Instance != null ? Mathf.Clamp(GameBalanceConfig.Instance.vipBonusWeightPercent, 0, 100) : bonusWeightPercent;

    private int EffectiveStar1Threshold =>
        GameBalanceConfig.Instance != null ? Mathf.Clamp(GameBalanceConfig.Instance.vipStar1Threshold, 0, 100) : star1Threshold;

    private int EffectiveStar2Threshold =>
        GameBalanceConfig.Instance != null ? Mathf.Clamp(GameBalanceConfig.Instance.vipStar2Threshold, 0, 100) : star2Threshold;

    private int EffectiveStar3Threshold =>
        GameBalanceConfig.Instance != null ? Mathf.Clamp(GameBalanceConfig.Instance.vipStar3Threshold, 0, 100) : star3Threshold;

    private int EffectiveStar4Threshold =>
        GameBalanceConfig.Instance != null ? Mathf.Clamp(GameBalanceConfig.Instance.vipStar4Threshold, 0, 100) : star4Threshold;

    private int EffectiveStar5Threshold =>
        GameBalanceConfig.Instance != null ? Mathf.Clamp(GameBalanceConfig.Instance.vipStar5Threshold, 0, 100) : star5Threshold;

    private int EffectiveMissingRoleStarCap =>
        GameBalanceConfig.Instance != null ? Mathf.Clamp(GameBalanceConfig.Instance.vipMissingRoleStarCap, 1, 5) : missingRoleStarCap;

    private float EffectiveTimerCheckpointInterval =>
        GameBalanceConfig.Instance != null ? Mathf.Max(1f, GameBalanceConfig.Instance.vipTimerCheckpointIntervalS) : TimerCheckpointInterval;

    private int EffectiveReputationRewardFor(VipGuestDefinition guestDef)
    {
        var cfg = GameBalanceConfig.Instance;
        if (cfg != null)
        {
            var guestCfg = guestDef != null ? cfg.GetVipGuestConfig(guestDef.guestId) : null;
            if (guestCfg != null) return Mathf.Max(0, guestCfg.reputationReward);
            return Mathf.Max(0, cfg.defaultVipReputationReward);
        }
        return Mathf.Max(0, vipReputationReward);
    }

    public VipGuestDefinition Definition => definition;

    public VipVisitSave CurrentVisit =>
        JsonUtility.FromJson<VipVisitSave>(CaptureSaveJson());

    public bool IsWaiting => visit.waiting;
    public bool HasPendingResult => visit.result != null && !visit.waiting && !visit.rewarded;
    public VipStayResult PendingResult => HasPendingResult ? JsonUtility.FromJson<VipStayResult>(JsonUtility.ToJson(visit.result)) : null;
    public bool IsReady => ready;
    public int Star3Threshold => EffectiveStar3Threshold;
    public int Star4Threshold => EffectiveStar4Threshold;
    public int Star5Threshold => EffectiveStar5Threshold;
    public int MissingRoleStarCap => EffectiveMissingRoleStarCap;
    public int ReputationReward => EffectiveReputationRewardFor(definition);

    public string SaveKey => "vip-guests.v1";
    public string LastError { get; private set; }

    private VipGuestDefinition definition => DefinitionAt(CurrentGuestIndex);

    private VipVisitSave visit = new();
    private WaveSession session;
    private WorkerRoster subscribedRoster;
    private bool ready, transaction;
    private float retryAt;
    private float nextRequirementSaveRetryAt;
    private float nextVipFinishRetryAt;
    private float nextTimerCheckpointAt;
    private const float TimerCheckpointInterval = 10f;

    private readonly Dictionary<string, float> inProgressRemaining = new();
    private readonly Dictionary<string, float> inProgressDuration = new();
    private readonly List<string> finishedBuffer = new();

    private VipGuestDefinition DefinitionAt(int index)
    {
        if (guests == null || index < 0 || index >= guests.Count)
            return null;
        return guests[index] != null ? guests[index].definition : null;
    }

    private int GetArrivalAfterWave(int index)
    {
        var slot = guests[index];
        var def = DefinitionAt(index);
        var guestCfg = def != null ? GameBalanceConfig.Instance?.GetVipGuestConfig(def.guestId) : null;
        if (guestCfg != null) return Mathf.Max(1, guestCfg.arrivalAfterWave);
        return Mathf.Max(1, slot.arrivalAfterWave);
    }

    private int IndexOfGuest(string guestId)
    {
        if (guests == null || string.IsNullOrEmpty(guestId))
            return -1;
        for (int i = 0; i < guests.Count; i++)
        {
            var def = DefinitionAt(i);
            if (def != null && def.guestId == guestId)
                return i;
        }
        return -1;
    }

    private int CurrentGuestIndex
    {
        get
        {
            int index = IndexOfGuest(visit.guestId);
            return index < 0 ? 0 : index;
        }
    }

    private int GetNextGuestIndex()
    {
        if (guests == null || guests.Count == 0) return -1;
        if (!visit.offered) return 0;
        if (visit.waiting) return -1;
        int current = IndexOfGuest(visit.guestId);
        if (current < 0) return -1;
        return (current + 1) % guests.Count;
    }

    private void OnValidate()
    {
        if (guests == null) return;
        var ids = new HashSet<string>();

        for (int i = 0; i < guests.Count; i++)
        {
            var slot = guests[i];
            if (slot == null || slot.definition == null)
            {
                Debug.LogWarning("VipGuestController: slot " + i + " nemá VIP hosťa.", this);
                continue;
            }
            if (!slot.definition.IsValid())
                Debug.LogWarning("VipGuestController: hosť '" + slot.definition.name + "' nie je platný.", this);
            if (!ids.Add(slot.definition.guestId))
                Debug.LogWarning("VipGuestController: duplicitné guestId '" + slot.definition.guestId + "' (slot " + i + ").", this);
            if (i > 0 && guests[i - 1] != null && slot.arrivalAfterWave < guests[i - 1].arrivalAfterWave)
                Debug.LogWarning("VipGuestController: slot " + i + " má nižšie číslo vlny ako predchádzajúci hosť.", this);
        }
    }

    private IEnumerator Start()
    {
        while (GamePersistence.Instance == null || !GamePersistence.Instance.IsReady)
            yield return null;

        session = FindFirstObjectByType<WaveManager>()?.Session;
        if (session == null) yield break;

        session.WaveEnded += OnWaveEnded;

        subscribedRoster = WorkerRoster.Instance;
        if (subscribedRoster != null)
            subscribedRoster.SpecialistsChanged += OnSpecialistsChanged;

        ready = true;
        if (visit.waiting) VisitRestored?.Invoke(definition);
        CheckArrival();
    }

    private void OnDestroy()
    {
        if (session != null) session.WaveEnded -= OnWaveEnded;
        if (subscribedRoster != null) subscribedRoster.SpecialistsChanged -= OnSpecialistsChanged;
    }

    private void OnSpecialistsChanged()
    {
        if (ready && visit.waiting) Changed?.Invoke();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) SaveActiveTimersIfPossible();
    }

    private void OnApplicationQuit() => SaveActiveTimersIfPossible();

    private void SaveActiveTimersIfPossible()
    {
        if (!ready || transaction || !visit.waiting || visit.rewarded ||
            inProgressRemaining.Count == 0 || GamePersistence.IsRestoring ||
            GamePersistence.Instance == null || !GamePersistence.Instance.IsReady)
            return;

        if (!GamePersistence.Instance.SaveNow())
            Debug.LogWarning("VIP: Timer checkpoint save failed; remaining timers are still active.", this);
    }

    private void OnWaveEnded(int wave) => retryAt = Time.unscaledTime;

    public bool CanOpenCard => CanAct() && !ReadyToFinish && ModalWindow.CanShowBetweenWaves(session);
    public bool ReadyToFinish => CanAct() && inProgressRemaining.Count == 0 &&
        definition.requirements.All(r => r.bonus || GetRequirementState(r) == VipRequirementState.Completed);

    private void EndVisit()
    {
        visit.waiting = false;
        visit.nextOfferWave = Mathf.Max(visit.afterWave, session?.WaveNumber ?? 0) + Mathf.Max(1, returnAfterWaves);
    }

    private void Update()
    {
        if (!ready) return;

        if (!visit.waiting && Time.unscaledTime >= retryAt)
        {
            retryAt = Time.unscaledTime + 1f;
            CheckArrival();
        }

        if (inProgressRemaining.Count > 0 && Time.deltaTime > 0f && !GamePersistence.IsPaused && !GamePersistence.IsRestoring)
        {
            finishedBuffer.Clear();
            var keys = new List<string>(inProgressRemaining.Keys);

            foreach (var id in keys)
            {
                inProgressRemaining[id] -= Time.deltaTime;
                if (inProgressRemaining[id] <= 0f)
                    finishedBuffer.Add(id);
            }

            if (finishedBuffer.Count > 0 && Time.unscaledTime >= nextRequirementSaveRetryAt)
                CompleteFinishedRequirements(finishedBuffer);
        }

        if (inProgressRemaining.Count > 0 &&
            Time.unscaledTime >= nextTimerCheckpointAt &&
            !GamePersistence.IsPaused && !GamePersistence.IsRestoring && !transaction)
        {
            nextTimerCheckpointAt = Time.unscaledTime + EffectiveTimerCheckpointInterval;
            SaveActiveTimersIfPossible();
        }

        if (Time.unscaledTime >= nextVipFinishRetryAt &&
            ReadyToFinish)
        {
            nextVipFinishRetryAt = Time.unscaledTime + 2f;
            TryFinishAndOpenS8();
        }
    }

    public bool IsRoleAvailable(VipRequirement req)
    {
        if (req == null || req.requiredRole == VipRequiredRole.None) return true;
        var roster = subscribedRoster != null ? subscribedRoster : WorkerRoster.Instance;
        return roster != null && roster.IsRoleAvailable(req.requiredRole);
    }

    public int GetRequirementStarCap(VipRequirement req)
    {
        if (req == null || IsRoleAvailable(req)) return 5;
        int reqCap = definition != null ? definition.GetEffectiveMissingRoleStarCap(req) : req.missingRoleStarCap;
        int cap = reqCap > 0 ? reqCap : EffectiveMissingRoleStarCap;
        return Mathf.Clamp(cap, 1, 5);
    }

    public int GetActiveStayStarCap() => StayCap(true);

    private int StayCap(bool includeBonus)
    {
        var def = definition;
        if (def == null || def.requirements == null) return 5;

        int lowestCap = 5;
        foreach (var r in def.requirements)
        {
            if (r == null || r.requiredRole == VipRequiredRole.None) continue;
            bool affectsStay = !r.bonus || (includeBonus && GetRequirementState(r) == VipRequirementState.Completed);
            if (!affectsStay) continue;
            if (!IsRoleAvailable(r))
                lowestCap = Mathf.Min(lowestCap, GetRequirementStarCap(r));
        }
        return lowestCap;
    }

    public VipRequirementState GetRequirementState(VipRequirement req)
    {
        if (req == null) return VipRequirementState.Missing;
        if (visit.completed != null && visit.completed.Contains(req.id)) return VipRequirementState.Completed;
        if (inProgressRemaining.ContainsKey(req.id)) return VipRequirementState.InProgress;
        if (req.startsReady || (visit.fulfilled != null && visit.fulfilled.Contains(req.id))) return VipRequirementState.Ready;
        return VipRequirementState.Missing;
    }

    public float GetRemainingSeconds(string requirementId)
    {
        return inProgressRemaining.TryGetValue(requirementId, out float rem) ? Mathf.Max(0f, rem) : 0f;
    }

    public float GetTotalDuration(string requirementId)
    {
        return inProgressDuration.TryGetValue(requirementId, out float dur) ? Mathf.Max(0.1f, dur) : 12f;
    }

    public bool WasSpeedUpUsed(string requirementId)
    {
        return visit.speedUpUsed != null && visit.speedUpUsed.Contains(requirementId);
    }

    public int GetReadyCount()
    {
        var def = definition;
        if (def == null || def.requirements == null) return 0;
        int count = 0;
        foreach (var r in def.requirements)
            if (GetRequirementState(r) == VipRequirementState.Ready) count++;
        return count;
    }

    public bool CheckArrival()
    {
        if (!ready || transaction || GamePersistence.IsRestoring || visit.waiting) return false;
        int nextIndex = GetNextGuestIndex();
        if (nextIndex < 0) return false;

        var nextGuest = DefinitionAt(nextIndex);
        if (guests[nextIndex] == null || nextGuest == null || !nextGuest.IsValid()) return false;

        int completed = session.State == WaveState.Running ? session.WaveNumber - 1 : session.WaveNumber;
        int earliest = visit.nextOfferWave;
        if (visit.offered && earliest == 0) earliest = visit.afterWave + Mathf.Max(1, returnAfterWaves);
        if (completed < Mathf.Max(earliest, GetArrivalAfterWave(nextIndex)) ||
            !ModalWindow.CanShowBetweenWaves(session)) return false;

        return Commit(
            () =>
            {
                inProgressRemaining.Clear();
                inProgressDuration.Clear();
                visit = new VipVisitSave
                {
                    offered = true,
                    waiting = true,
                    guestId = nextGuest.guestId,
                    afterWave = completed
                };
                return true;
            },
            () =>
            {
                GameAudio.Play(GameSound.VipArrive);
                GuestArrived?.Invoke(nextGuest);
                onVipArrived?.Invoke();
            });
    }

    public bool TryFulfillRequirement(string requirementId)
    {
        if (!CanAct()) return false;
        var requirement = definition.requirements.Find(r => r.id == requirementId);
        if (requirement == null) return false;
        if (GetRequirementState(requirement) != VipRequirementState.Missing) return false;

        int materialCost = definition.GetEffectiveRequirementMaterials(requirement);

        return Commit(() =>
        {
            if (materialCost > 0 && !ResourceManager.Instance.SpendResource(ResourceType.Materials, materialCost))
                return false;

            visit.fulfilled.Add(requirement.id);
            visit.paidMaterials.Add(materialCost);
            return true;
        });
    }

    public bool StartServeAll()
    {
        if (!CanAct()) return false;

        var toStart = definition.requirements
            .Where(req => GetRequirementState(req) == VipRequirementState.Ready)
            .ToList();
        if (toStart.Count == 0) return false;

        bool committed = false;
        try
        {
            committed = Commit(() =>
            {
                foreach (var req in toStart)
                {
                    float duration = definition.GetEffectiveServeDuration(req);
                    inProgressDuration[req.id] = duration;
                    inProgressRemaining[req.id] = duration;
                }
                return true;
            });
            if (committed)
                nextTimerCheckpointAt = Time.unscaledTime + EffectiveTimerCheckpointInterval;
            return committed;
        }
        finally
        {
            if (!committed)
            {
                foreach (var req in toStart)
                {
                    inProgressRemaining.Remove(req.id);
                    inProgressDuration.Remove(req.id);
                }
            }
        }
    }

    public VipSpeedUpResult TrySpeedUp(string requirementId)
    {
        if (!CanAct() || definition == null) return VipSpeedUpResult.NotAvailable;

        var requirement = definition.requirements.Find(r => r != null && r.id == requirementId);
        if (requirement == null || GetRequirementState(requirement) != VipRequirementState.InProgress)
            return VipSpeedUpResult.NotAvailable;

        if (WasSpeedUpUsed(requirementId)) return VipSpeedUpResult.NotAvailable;

        if (!inProgressRemaining.TryGetValue(requirementId, out float before) ||
            before <= EffectiveMinSpeedUpRemainingSeconds)
            return VipSpeedUpResult.NotAvailable;

        var resources = ResourceManager.Instance;
        if (resources == null) return VipSpeedUpResult.Failed;

        int energyCost = SpeedUpEnergyCost;
        if (!resources.HasEnough(ResourceType.Energy, energyCost))
            return VipSpeedUpResult.NotEnoughEnergy;

        float after = before * EffectiveSpeedUpRemainingFraction;

        bool committed = false;
        try
        {
            committed = Commit(() =>
            {
                if (!resources.SpendResource(ResourceType.Energy, energyCost))
                    return false;

                visit.speedUpUsed ??= new List<string>();
                if (!visit.speedUpUsed.Contains(requirementId))
                    visit.speedUpUsed.Add(requirementId);

                inProgressRemaining[requirementId] = after;
                return true;
            });
        }
        finally
        {
            if (!committed && inProgressRemaining.ContainsKey(requirementId))
                inProgressRemaining[requirementId] = before;
        }

        if (!committed) return VipSpeedUpResult.Failed;
        GameAudio.Play(GameSound.SpeedUp);
        return VipSpeedUpResult.Success;
    }

    private void CompleteFinishedRequirements(List<string> finishedIds)
    {
        if (!Commit(() =>
        {
            visit.completed ??= new List<string>();
            foreach (var id in finishedIds)
                if (!visit.completed.Contains(id))
                    visit.completed.Add(id);
            return true;
        }))
        {
            nextRequirementSaveRetryAt = Time.unscaledTime + 2f;
            Debug.LogWarning("VIP: Could not save completed requirements; retrying safely.", this);
            return;
        }

        nextRequirementSaveRetryAt = 0f;
        foreach (var id in finishedIds)
        {
            inProgressRemaining.Remove(id);
            inProgressDuration.Remove(id);
        }
    }

    public bool TryFinishAndOpenS8()
    {
        if (!ReadyToFinish || !ModalWindow.CanShowBetweenWaves(session, true)) return false;

        var guest = definition;
        var grantedRewards = new List<VipReward>();
        int completedTotal = 0;
        int totalCount = guest.requirements.Count;
        int satisfactionPercent = 0;
        int stars = 1;

        bool ok = Commit(() =>
        {
            if (guest.requirements.Any(r => !r.bonus && GetRequirementState(r) != VipRequirementState.Completed))
                return false;

            int rawSatisfaction = CalculateSatisfactionPercent();
            stars = CurrentStarRating;
            satisfactionPercent = CapSatisfactionForStars(rawSatisfaction, stars);

            var rewards = guest.GetEffectiveRewards();

            bool bonusDone = guest.requirements
                .Where(r => r.bonus)
                .All(r => GetRequirementState(r) == VipRequirementState.Completed);

            var cfg = GameBalanceConfig.Instance;
            bool payBelow5 = cfg == null || cfg.payVipBonusRewardsBelow5Stars;
            if (bonusDone && (stars >= 5 || payBelow5))
                rewards.AddRange(guest.GetEffectiveBonusRewards());

            int repReward = EffectiveReputationRewardFor(guest);
            if (repReward > 0)
            {
                rewards.Add(new VipReward
                {
                    resource = ResourceType.Reputation,
                    amount = repReward
                });
            }

            if (!RefundUnservedMaterials()) return false;
            foreach (var reward in rewards)
            {
                if (reward == null || reward.amount <= 0) continue;
                int amount = reward.amount;
                if (reward.resource == ResourceType.Energy)
                    amount = Mathf.Min(amount, ResourceManager.MaxEnergy - ResourceManager.Instance.GetResource(ResourceType.Energy));
                if (amount <= 0) continue;
                grantedRewards.Add(new VipReward { resource = reward.resource, amount = amount });
                if (!ResourceManager.Instance.AddResource(reward.resource, amount))
                    return false;
            }

            completedTotal = guest.requirements.Count(r => GetRequirementState(r) == VipRequirementState.Completed);
            EndVisit();
            visit.rewarded = true;
            return true;
        });

        if (ok)
        {
            GameAudio.Play(GameSound.VipEnd);
            VipCompleted?.Invoke(completedTotal, totalCount, satisfactionPercent, grantedRewards);

            if (!S8VipFigmaPanel.TryShowCompleted(guest, CurrentVisit, stars, grantedRewards))
            {
                Debug.LogWarning("VIP: Purple S8 is unavailable; using the S4 results fallback.");
                if (resultsUI == null)
                    resultsUI = FindFirstObjectByType<S4FigmaResultsUI>(FindObjectsInactive.Include);

                if (resultsUI != null)
                    resultsUI.ShowVipResults(completedTotal, totalCount, satisfactionPercent, stars, grantedRewards);
            }
        }

        return ok;
    }

    public int CurrentSatisfactionPercent =>
        CapSatisfactionForStars(CalculateSatisfactionPercent(), CurrentStarRating);

    public int CurrentStarRating =>
        Mathf.Max(Mathf.Min(CalculateVipStars(Score(false)), StayCap(false)),
                  Mathf.Min(CalculateVipStars(Score(true)), StayCap(true)));

    public int CalculateSatisfactionPercent() => Score(true);

    private int Score(bool includeBonus)
    {
        var def = definition;
        if (def == null || def.requirements == null || def.requirements.Count == 0) return 0;

        int requiredTotal = 0;
        int requiredDone = 0;
        int bonusTotal = 0;
        int bonusDone = 0;

        foreach (var r in def.requirements)
        {
            if (r == null) continue;
            bool done = GetRequirementState(r) == VipRequirementState.Completed;
            if (r.bonus)
            {
                bonusTotal++;
                if (includeBonus && done) bonusDone++;
            }
            else
            {
                requiredTotal++;
                if (done) requiredDone++;
            }
        }

        int bonusPct = EffectiveBonusWeightPercent;
        float mainPool = 100f - bonusPct;
        float mainScore = requiredTotal > 0 ? (mainPool * requiredDone / requiredTotal) : mainPool;
        float bonusScore = bonusTotal > 0 ? ((float)bonusPct * bonusDone / bonusTotal) : 0f;

        return Mathf.Clamp(Mathf.RoundToInt(mainScore + bonusScore), 0, 100);
    }

    public int CalculateVipStars(int satisfactionPercent)
    {
        if (satisfactionPercent >= EffectiveStar5Threshold) return 5;
        if (satisfactionPercent >= EffectiveStar4Threshold) return 4;
        if (satisfactionPercent >= EffectiveStar3Threshold) return 3;
        if (satisfactionPercent >= EffectiveStar2Threshold) return 2;
        if (satisfactionPercent >= EffectiveStar1Threshold) return 1;
        return 1;
    }

    private int CapSatisfactionForStars(int rawSatisfaction, int starCap)
    {
        int maxAllowed = starCap switch
        {
            <= 1 => Mathf.Max(0, EffectiveStar2Threshold - 1),
            2 => Mathf.Max(0, EffectiveStar3Threshold - 1),
            3 => Mathf.Max(0, EffectiveStar4Threshold - 1),
            4 => Mathf.Max(0, EffectiveStar5Threshold - 1),
            _ => 100
        };

        return Mathf.Clamp(Mathf.Min(rawSatisfaction, maxAllowed), 0, 100);
    }

    public bool TryAccept()
    {
        if (!CanAct() || !ModalWindow.CanShowBetweenWaves(session, true) || inProgressRemaining.Count > 0) return false;
        foreach (var r in definition.requirements)
        {
            if (!r.bonus && !visit.fulfilled.Contains(r.id)) return false;
            if (visit.fulfilled.Contains(r.id) && !visit.completed.Contains(r.id))
                visit.completed.Add(r.id);
        }
        return TryFinishAndOpenS8();
    }

    public bool TryMaybeLater() => CanAct();

    private bool RefundUnservedMaterials()
    {
        int refund = 0;
        for (int i = 0; i < visit.fulfilled.Count; i++)
        {
            string id = visit.fulfilled[i];
            if (visit.completed.Contains(id)) continue;
            refund = checked(refund + visit.paidMaterials[i]);
        }
        return refund == 0 || ResourceManager.Instance.AddResource(ResourceType.Materials, refund);
    }

    public bool TryDecline()
    {
        if (!CanAct() || ReadyToFinish) return false;
        bool ok = Commit(() =>
        {
            if (!RefundUnservedMaterials()) return false;
            EndVisit();
            return true;
        });
        if (ok)
        {
            inProgressRemaining.Clear();
            inProgressDuration.Clear();
        }
        return ok;
    }

    private bool CanAct()
    {
        return ready &&
               !transaction &&
               !GamePersistence.IsPaused &&
               !GamePersistence.IsRestoring &&
               visit.waiting &&
               !visit.rewarded &&
               definition != null &&
               definition.IsValid() &&
               visit.guestId == definition.guestId;
    }

    private bool Commit(Func<bool> change, Action afterSave = null)
    {
        if (transaction ||
            ResourceManager.Instance == null ||
            GamePersistence.Instance == null ||
            !GamePersistence.Instance.IsReady)
            return false;

        transaction = true;
        string previous = CaptureSaveJson();
        var resources = ResourceManager.Instance.CaptureResources();
        bool committed = false;

        try
        {
            if (!change() || !GamePersistence.Instance.SaveNow())
            {
                LastError = "VIP action could not be completed or saved.";
                return false;
            }
            committed = true;
            LastError = null;
        }
        finally
        {
            if (!committed)
            {
                visit = JsonUtility.FromJson<VipVisitSave>(previous);
                ResourceManager.Instance.RestoreResources(resources);
            }
            transaction = false;
        }

        Changed?.Invoke();
        afterSave?.Invoke();
        return true;
    }

    public string CaptureSaveJson()
    {
        var snapshot = JsonUtility.FromJson<VipVisitSave>(JsonUtility.ToJson(visit));
        snapshot.activeTimers = new List<VipRequirementTimerSave>();

        if (visit.waiting && !visit.rewarded)
        {
            foreach (var id in inProgressRemaining.Keys.OrderBy(id => id, StringComparer.Ordinal))
            {
                if (visit.completed != null && visit.completed.Contains(id)) continue;
                if (!inProgressDuration.TryGetValue(id, out float duration)) continue;

                snapshot.activeTimers.Add(new VipRequirementTimerSave
                {
                    requirementId = id,
                    remainingSeconds = Mathf.Clamp(inProgressRemaining[id], 0f, duration),
                    durationSeconds = duration
                });
            }
        }

        return JsonUtility.ToJson(snapshot);
    }

    public void RestoreSaveJson(string json)
    {
        var saved = JsonUtility.FromJson<VipVisitSave>(json);
        if (saved != null)
        {
            saved.fulfilled ??= new List<string>();
            saved.completed ??= new List<string>();
            saved.speedUpUsed ??= new List<string>();
            saved.activeTimers ??= new List<VipRequirementTimerSave>();
        }

        if (saved == null ||
            saved.afterWave < 0 ||
            saved.fulfilled.Any(string.IsNullOrWhiteSpace) ||
            saved.fulfilled.Distinct().Count() != saved.fulfilled.Count ||
            saved.completed.Any(string.IsNullOrWhiteSpace) ||
            saved.completed.Distinct().Count() != saved.completed.Count ||
            saved.speedUpUsed.Any(string.IsNullOrWhiteSpace) ||
            saved.speedUpUsed.Distinct().Count() != saved.speedUpUsed.Count ||
            (saved.waiting && (!saved.offered || saved.rewarded || string.IsNullOrWhiteSpace(saved.guestId))))
        {
            throw new ArgumentException("Invalid saved VIP visit.");
        }

        int savedGuestIndex = IndexOfGuest(saved.guestId);
        var savedDefinition = DefinitionAt(savedGuestIndex < 0 ? 0 : savedGuestIndex);

        // Older visits recorded IDs only. Use their configured costs once during migration.
        saved.paidMaterials ??= new List<int>();
        if (saved.paidMaterials.Count == 0)
        {
            foreach (string id in saved.fulfilled)
            {
                var req = savedDefinition?.requirements?.Find(r => r != null && r.id == id);
                saved.paidMaterials.Add(req == null ? 0 : savedDefinition.GetEffectiveRequirementMaterials(req));
            }
        }
        if (saved.paidMaterials.Count != saved.fulfilled.Count || saved.paidMaterials.Any(cost => cost < 0))
            throw new ArgumentException("Invalid VIP material costs.");

        var timerIds = new HashSet<string>();
        foreach (var timer in saved.activeTimers)
        {
            if (timer == null || string.IsNullOrWhiteSpace(timer.requirementId) ||
                !timerIds.Add(timer.requirementId) ||
                float.IsNaN(timer.remainingSeconds) || float.IsInfinity(timer.remainingSeconds) ||
                float.IsNaN(timer.durationSeconds) || float.IsInfinity(timer.durationSeconds) ||
                timer.durationSeconds < 1f || timer.remainingSeconds < 0f ||
                timer.remainingSeconds > timer.durationSeconds ||
                !saved.waiting || saved.rewarded ||
                saved.completed.Contains(timer.requirementId) ||
                savedDefinition == null || savedDefinition.requirements == null ||
                !savedDefinition.requirements.Any(req => req != null &&
                    req.id == timer.requirementId &&
                    (req.startsReady || saved.fulfilled.Contains(req.id))))
                throw new ArgumentException("Invalid saved VIP requirement timer.");
        }

        inProgressRemaining.Clear();
        inProgressDuration.Clear();
        foreach (var timer in saved.activeTimers)
        {
            inProgressRemaining.Add(timer.requirementId, timer.remainingSeconds);
            inProgressDuration.Add(timer.requirementId, timer.durationSeconds);
        }
        visit = saved;
        nextTimerCheckpointAt = Time.unscaledTime + EffectiveTimerCheckpointInterval;
    }
}