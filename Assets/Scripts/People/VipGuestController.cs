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
    public int afterWave;
    public List<string> fulfilled = new();
    public List<string> completed = new();
    public List<string> speedUpUsed = new();
    public VipStayResult result;
    // Optional in older saves: running VIP work resumes without counting offline time.
    public List<VipRequirementTimerSave> activeTimers = new();
}

/// <summary>
/// Jeden VIP hosť v poradí príchodov + číslo vlny, po ktorej príde.
/// </summary>
[Serializable]
public sealed class VipGuestSlot
{
    public VipGuestDefinition definition;

    [Tooltip("Hosť príde po tejto dokončenej vlne (a až keď skončil predchádzajúci hosť v zozname).")]
    [Min(1)] public int arrivalAfterWave = 3;
}

public sealed class VipGuestController : MonoBehaviour, IGameSaveParticipant
{
    public const int SpeedUpEnergyCost = BuildingService.BoostEnergyCost;
    public const float MinSpeedUpRemainingSeconds = 0.5f;

    [Header("VIP hostia (poradie = poradie príchodov)")]
    [Tooltip("Hostia chodia jeden po druhom zhora nadol. Čísla vĺn by mali rásť (napr. 3, 5, 6, 8).")]
    [SerializeField] private List<VipGuestSlot> guests = new();
    [SerializeField, Min(11)] private int vipReputationReward = 100;
    [SerializeField] private UnityEvent onVipArrived = new();

    [Header("VIP Speed Up (Inspector)")]
    [Tooltip("Na akú časť ZOSTÁVAJÚCEHO času sa požiadavka skráti po Speed Upe. 0.5 = na polovicu.")]
    [Range(0.05f, 0.95f)][SerializeField] private float speedUpRemainingFraction = 0.5f;

    [Header("VIP Spokojnosť a Hranice hviezdičiek (Inspector)")]
    [Tooltip("Koľko percent z celkovej spokojnosti tvorí splnenie bonusovej požiadavky.")]
    [Range(0, 100)][SerializeField] private int bonusWeightPercent = 25;
    [Range(0, 100)][SerializeField] private int star1Threshold = 0;
    [Range(0, 100)][SerializeField] private int star2Threshold = 30;
    [Range(0, 100)][SerializeField] private int star3Threshold = 50;
    [Range(0, 100)][SerializeField] private int star4Threshold = 70;
    [Range(0, 100)][SerializeField] private int star5Threshold = 90;

    [Header("VIP Strop hviezd pri chýbajúcej role (Inspector)")]
    [Tooltip("Strop hviezd, keď požiadavke chýba špecialista, manažér alebo Spa (jeden spôsob pre všetky tri).")]
    [Range(1, 5)][SerializeField] private int missingRoleStarCap = 3;

    [Header("S8 Výsledok")]
    [SerializeField] private S4FigmaResultsUI resultsUI;

    public event Action<VipGuestDefinition> GuestArrived;
    public event Action<VipGuestDefinition> VisitRestored;
    public event Action Changed;
    public event Action<int, int, int, List<VipReward>> VipCompleted;

    /// <summary>
    /// Hosť aktuálnej návštevy (čakajúci alebo práve skončený).
    /// Pred prvým príchodom je to prvý hosť v zozname.
    /// </summary>
    public VipGuestDefinition Definition => definition;

    public VipVisitSave CurrentVisit =>
        JsonUtility.FromJson<VipVisitSave>(CaptureSaveJson());

    public bool IsWaiting => visit.waiting;
    public bool HasPendingResult => visit.result != null && !visit.waiting && !visit.rewarded;
    public VipStayResult PendingResult => HasPendingResult ? JsonUtility.FromJson<VipStayResult>(JsonUtility.ToJson(visit.result)) : null;
    public bool IsReady => ready;
    public int Star3Threshold => star3Threshold;
    public int Star4Threshold => star4Threshold;
    public int Star5Threshold => star5Threshold;
    public int MissingRoleStarCap => missingRoleStarCap;
    public int ReputationReward => vipReputationReward;

    public string SaveKey => "vip-guests.v1";
    public string LastError { get; private set; }

    // Zvyšok skriptu používa "definition" ako doteraz, len už nie je z jedného poľa,
    // ale z hosťa, ktorý je práve v návšteve (visit.guestId).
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

    // Aktívne odpočty pre požiadavky v stave IN_PROGRESS
    private readonly Dictionary<string, float> inProgressRemaining = new();
    private readonly Dictionary<string, float> inProgressDuration = new();
    private readonly List<string> finishedBuffer = new();

    // =====================================================
    // ZOZNAM HOSTÍ
    // =====================================================

    private VipGuestDefinition DefinitionAt(int index)
    {
        if (guests == null || index < 0 || index >= guests.Count)
            return null;

        return guests[index] != null ? guests[index].definition : null;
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

    // Index hosťa aktuálnej návštevy. Pred prvým príchodom (alebo pri neznámom id) = 0.
    private int CurrentGuestIndex
    {
        get
        {
            int index = IndexOfGuest(visit.guestId);
            return index < 0 ? 0 : index;
        }
    }

    // Index hosťa, ktorý má prísť ako ďalší. -1 = nikto (čaká hosť, alebo už prišli všetci).
    private int GetNextGuestIndex()
    {
        if (guests == null || guests.Count == 0)
            return -1;

        if (!visit.offered)
            return 0;

        if (visit.waiting)
            return -1;

        int current = IndexOfGuest(visit.guestId);
        if (current < 0)
            return -1;

        int next = current + 1;
        return next < guests.Count ? next : -1;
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
            {
                Debug.LogWarning("VipGuestController: hosť '" + slot.definition.name +
                    "' nie je platný (treba presne 3 bežné + 1 bonusovú požiadavku, unikátne id, materiály > 0). Nikdy nepríde.", this);
            }

            if (!ids.Add(slot.definition.guestId))
            {
                Debug.LogWarning("VipGuestController: duplicitné guestId '" +
                    slot.definition.guestId + "' (slot " + i + ").", this);
            }

            if (i > 0 && guests[i - 1] != null &&
                slot.arrivalAfterWave < guests[i - 1].arrivalAfterWave)
            {
                Debug.LogWarning("VipGuestController: slot " + i +
                    " má nižšie číslo vlny ako predchádzajúci hosť.", this);
            }
        }
    }

    // =====================================================
    // ŽIVOTNÝ CYKLUS
    // =====================================================

    private IEnumerator Start()
    {
        while (GamePersistence.Instance == null ||
               !GamePersistence.Instance.IsReady)
        {
            yield return null;
        }

        session = FindFirstObjectByType<WaveManager>()?.Session;

        if (session == null)
            yield break;

        session.WaveEnded += OnWaveEnded;

        subscribedRoster = WorkerRoster.Instance;
        if (subscribedRoster != null)
            subscribedRoster.SpecialistsChanged += OnSpecialistsChanged;

        ready = true;

        if (visit.waiting)
            VisitRestored?.Invoke(definition);

        CheckArrival();
    }

    private void OnDestroy()
    {
        if (session != null)
            session.WaveEnded -= OnWaveEnded;

        if (subscribedRoster != null)
            subscribedRoster.SpecialistsChanged -= OnSpecialistsChanged;
    }

    private void OnSpecialistsChanged()
    {
        if (ready && visit.waiting)
            Changed?.Invoke();
    }

    // Android often suspends the process rather than calling OnApplicationQuit.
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

        // Checkpoint only: no resources or progress are changed here.
        if (!GamePersistence.Instance.SaveNow())
            Debug.LogWarning("VIP: Timer checkpoint save failed; remaining timers are still active.", this);
    }

    private void OnWaveEnded(int wave)
    {
        CheckArrival();
    }

    private void Update()
    {
        if (!ready) return;

        // 1. Kontrola príchodu ďalšieho VIP (keď práve žiadny nečaká)
        if (!visit.waiting && Time.unscaledTime >= retryAt)
        {
            retryAt = Time.unscaledTime + 1f;
            CheckArrival();
        }

        // 2. Odpočet požiadaviek v stave IN_PROGRESS
        if (inProgressRemaining.Count > 0 && Time.deltaTime > 0f && !GamePersistence.IsPaused && !GamePersistence.IsRestoring)
        {
            finishedBuffer.Clear();
            var keys = new List<string>(inProgressRemaining.Keys);

            foreach (var id in keys)
            {
                inProgressRemaining[id] -= Time.deltaTime;
                if (inProgressRemaining[id] <= 0f)
                {
                    finishedBuffer.Add(id);
                }
            }

            // Avoid retrying a failed save every frame (including after the timer reached zero).
            if (finishedBuffer.Count > 0 && Time.unscaledTime >= nextRequirementSaveRetryAt)
            {
                CompleteFinishedRequirements(finishedBuffer);
            }
        }

        // A periodic checkpoint limits progress loss if Android terminates the app.
        // The saved duration NEVER advances while the player is offline.
        if (inProgressRemaining.Count > 0 &&
            Time.unscaledTime >= nextTimerCheckpointAt &&
            !GamePersistence.IsPaused && !GamePersistence.IsRestoring && !transaction)
        {
            nextTimerCheckpointAt = Time.unscaledTime + TimerCheckpointInterval;
            SaveActiveTimersIfPossible();
        }

        // A failed final save must not leave a completed VIP stuck with no Ready buttons.
        // Also recover an already-completed, still-waiting visit after a restart.
        if (Time.unscaledTime >= nextVipFinishRetryAt &&
            CanAct() &&
            inProgressRemaining.Count == 0 &&
            definition.requirements.Where(r => !r.bonus)
                .All(r => GetRequirementState(r) == VipRequirementState.Completed))
        {
            nextVipFinishRetryAt = Time.unscaledTime + 2f;
            TryFinishAndOpenS8();
        }
    }

    public bool IsRoleAvailable(VipRequirement req)
    {
        if (req == null || req.requiredRole == VipRequiredRole.None)
            return true;

        var roster = subscribedRoster != null ? subscribedRoster : WorkerRoster.Instance;
        return roster != null && roster.IsRoleAvailable(req.requiredRole);
    }

    public int GetRequirementStarCap(VipRequirement req)
    {
        if (req == null || IsRoleAvailable(req))
            return 5;

        int cap = req.missingRoleStarCap > 0 ? req.missingRoleStarCap : missingRoleStarCap;
        return Mathf.Clamp(cap, 1, 5);
    }

    public int GetActiveStayStarCap()
    {
        var def = definition;

        if (def == null || def.requirements == null)
            return 5;

        int lowestCap = 5;
        foreach (var r in def.requirements)
        {
            if (r == null || r.requiredRole == VipRequiredRole.None)
                continue;

            bool affectsStay = !r.bonus || GetRequirementState(r) == VipRequirementState.Completed;
            if (!affectsStay) continue;

            if (!IsRoleAvailable(r))
                lowestCap = Mathf.Min(lowestCap, GetRequirementStarCap(r));
        }

        return lowestCap;
    }

    public VipRequirementState GetRequirementState(VipRequirement req)
    {
        if (req == null) return VipRequirementState.Missing;

        if (visit.completed != null && visit.completed.Contains(req.id))
            return VipRequirementState.Completed;

        if (inProgressRemaining.ContainsKey(req.id))
            return VipRequirementState.InProgress;

        if (req.startsReady || (visit.fulfilled != null && visit.fulfilled.Contains(req.id)))
            return VipRequirementState.Ready;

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
        {
            if (GetRequirementState(r) == VipRequirementState.Ready)
                count++;
        }
        return count;
    }

    public bool CheckArrival()
    {
        if (!ready ||
            transaction ||
            GamePersistence.IsRestoring ||
            visit.waiting)
            return false;

        int nextIndex = GetNextGuestIndex();
        if (nextIndex < 0)
            return false;

        var slot = guests[nextIndex];
        var nextGuest = DefinitionAt(nextIndex);

        if (slot == null || nextGuest == null || !nextGuest.IsValid())
            return false;

        int completed = session.State == WaveState.Running
            ? session.WaveNumber - 1
            : session.WaveNumber;

        if (completed < Mathf.Max(1, slot.arrivalAfterWave))
            return false;

        return Commit(
            () =>
            {
                // Nová návšteva úplne nahradí tú predchádzajúcu (čisté fulfilled/completed/timery).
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

    /// <summary>
    /// Tlačidlo FIX: Minie materiály cez SpendResource a prepne požiadavku na READY.
    /// </summary>
    public bool TryFulfillRequirement(string requirementId)
    {
        if (!CanAct())
            return false;

        var requirement = definition.requirements.Find(r => r.id == requirementId);
        if (requirement == null)
            return false;

        if (GetRequirementState(requirement) != VipRequirementState.Missing)
            return false;

        return Commit(() =>
        {
            if (!ResourceManager.Instance.SpendResource(ResourceType.Materials, requirement.materials))
                return false;

            if (!visit.fulfilled.Contains(requirement.id))
                visit.fulfilled.Add(requirement.id);

            return true;
        });
    }

    /// <summary>
    /// Tlačidlo SERVE ALL: Spustí všetky aktuálne READY požiadavky do stavu IN_PROGRESS.
    /// </summary>
    public bool StartServeAll()
    {
        if (!CanAct()) return false;

        // Stage only READY requirements, preserving any already-running timers.
        var toStart = definition.requirements
            .Where(req => GetRequirementState(req) == VipRequirementState.Ready)
            .ToList();
        if (toStart.Count == 0) return false;

        bool committed = false;
        try
        {
            // Commit saves the new timer snapshot along with all game progress.
            // Its existing Changed event updates S7 after a successful save.
            committed = Commit(() =>
            {
                foreach (var req in toStart)
                {
                    float duration = Mathf.Max(1f, req.serveDurationSeconds);
                    inProgressDuration[req.id] = duration;
                    inProgressRemaining[req.id] = duration;
                }
                return true;
            });
            if (committed)
                nextTimerCheckpointAt = Time.unscaledTime + TimerCheckpointInterval;
            return committed;
        }
        finally
        {
            // Commit already restores visit/resources on a failed save; also
            // revert the new runtime timers so the player can press Serve All again.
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
        if (!CanAct() || definition == null)
            return VipSpeedUpResult.NotAvailable;

        var requirement = definition.requirements.Find(r => r != null && r.id == requirementId);
        if (requirement == null || GetRequirementState(requirement) != VipRequirementState.InProgress)
            return VipSpeedUpResult.NotAvailable;

        if (WasSpeedUpUsed(requirementId))
            return VipSpeedUpResult.NotAvailable;

        if (!inProgressRemaining.TryGetValue(requirementId, out float before) ||
            before <= MinSpeedUpRemainingSeconds)
            return VipSpeedUpResult.NotAvailable;

        var resources = ResourceManager.Instance;
        if (resources == null)
            return VipSpeedUpResult.Failed;

        if (!resources.HasEnough(ResourceType.Energy, SpeedUpEnergyCost))
            return VipSpeedUpResult.NotEnoughEnergy;

        float after = before * Mathf.Clamp(speedUpRemainingFraction, 0.05f, 0.95f);

        bool committed = false;
        try
        {
            committed = Commit(() =>
            {
                if (!resources.SpendResource(ResourceType.Energy, SpeedUpEnergyCost))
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
        // Keep the finished timers until their Completed state is saved successfully.
        // Otherwise a save failure leaves neither a Ready row nor a running timer to retry.
        if (!Commit(() =>
        {
            visit.completed ??= new List<string>();
            foreach (var id in finishedIds)
            {
                if (!visit.completed.Contains(id))
                    visit.completed.Add(id);
            }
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

        // Update() now handles the final save and its retries after all timers are gone.
    }

    public bool TryFinishAndOpenS8()
    {
        if (!CanAct()) return false;

        // Hosť tejto návštevy. Zostáva rovnaký aj po zápise waiting = false.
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

            var rewards = new List<VipReward>(guest.rewards);

            bool bonusDone = guest.requirements
                .Where(r => r.bonus)
                .All(r => GetRequirementState(r) == VipRequirementState.Completed);

            if (bonusDone)
                rewards.AddRange(guest.bonusRewards);

            rewards.Add(new VipReward
            {
                resource = ResourceType.Reputation,
                amount = vipReputationReward
            });

            foreach (var reward in rewards)
            {
                if (!ResourceManager.Instance.AddResource(reward.resource, reward.amount))
                    return false;
            }

            grantedRewards = rewards;
            completedTotal = guest.requirements.Count(r => GetRequirementState(r) == VipRequirementState.Completed);
            int rawSatisfaction = CalculateSatisfactionPercent();
            int stayCap = GetActiveStayStarCap();
            stars = Mathf.Min(CalculateVipStars(rawSatisfaction), stayCap);
            satisfactionPercent = CapSatisfactionForStars(rawSatisfaction, stars);

            visit.waiting = false;
            visit.rewarded = true;
            return true;
        });

        if (ok)
        {
            GameAudio.Play(GameSound.VipEnd);
            VipCompleted?.Invoke(completedTotal, totalCount, satisfactionPercent, grantedRewards);

            // S7 has already committed all VIP rewards at this point.
            // Prefer the real purple S8 prefab; do not grant any resources in S8.
            if (!S8VipFigmaPanel.TryShowCompleted(
                    guest, CurrentVisit, stars, grantedRewards))
            {
                Debug.LogWarning("VIP: Purple S8 is unavailable; using the S4 results fallback.");
                if (resultsUI == null)
                    resultsUI = FindFirstObjectByType<S4FigmaResultsUI>(FindObjectsInactive.Include);

                if (resultsUI != null)
                    resultsUI.ShowVipResults(completedTotal, totalCount,
                        satisfactionPercent, stars, grantedRewards);
            }
        }

        return ok;
    }

    public int CurrentSatisfactionPercent =>
        CapSatisfactionForStars(CalculateSatisfactionPercent(), CurrentStarRating);

    public int CurrentStarRating =>
        Mathf.Min(CalculateVipStars(CalculateSatisfactionPercent()), GetActiveStayStarCap());

    public int CalculateSatisfactionPercent()
    {
        var def = definition;

        if (def == null || def.requirements == null || def.requirements.Count == 0)
            return 0;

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
                if (done) bonusDone++;
            }
            else
            {
                requiredTotal++;
                if (done) requiredDone++;
            }
        }

        float mainPool = 100f - bonusWeightPercent;
        float mainScore = requiredTotal > 0 ? (mainPool * requiredDone / requiredTotal) : mainPool;
        float bonusScore = bonusTotal > 0 ? ((float)bonusWeightPercent * bonusDone / bonusTotal) : 0f;

        return Mathf.Clamp(Mathf.RoundToInt(mainScore + bonusScore), 0, 100);
    }

    public int CalculateVipStars(int satisfactionPercent)
    {
        if (satisfactionPercent >= star5Threshold) return 5;
        if (satisfactionPercent >= star4Threshold) return 4;
        if (satisfactionPercent >= star3Threshold) return 3;
        if (satisfactionPercent >= star2Threshold) return 2;
        if (satisfactionPercent >= star1Threshold) return 1;
        return 1;
    }

    private int CapSatisfactionForStars(int rawSatisfaction, int starCap)
    {
        int maxAllowed = starCap switch
        {
            <= 1 => Mathf.Max(0, star2Threshold - 1),
            2 => Mathf.Max(0, star3Threshold - 1),
            3 => Mathf.Max(0, star4Threshold - 1),
            4 => Mathf.Max(0, star5Threshold - 1),
            _ => 100
        };

        return Mathf.Clamp(Mathf.Min(rawSatisfaction, maxAllowed), 0, 100);
    }

    // Spätná kompatibilita pre staršie volania
    public bool TryAccept()
    {
        if (!CanAct()) return false;
        foreach (var r in definition.requirements)
        {
            if (!r.bonus && !visit.fulfilled.Contains(r.id)) return false;
            if (visit.fulfilled.Contains(r.id) && !visit.completed.Contains(r.id))
                visit.completed.Add(r.id);
        }
        return TryFinishAndOpenS8();
    }

    public bool TryMaybeLater() => CanAct();

    public bool TryDecline()
    {
        if (!CanAct()) return false;
        bool ok = Commit(() =>
        {
            visit.waiting = false;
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
        // Save a copy, never mutate the live visit from a serialization callback.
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
            saved.activeTimers ??= new List<VipRequirementTimerSave>(); // legacy saves
        }

        if (saved == null ||
            saved.afterWave < 0 ||
            saved.fulfilled.Any(string.IsNullOrWhiteSpace) ||
            saved.fulfilled.Distinct().Count() != saved.fulfilled.Count ||
            saved.completed.Any(string.IsNullOrWhiteSpace) ||
            saved.completed.Distinct().Count() != saved.completed.Count ||
            saved.speedUpUsed.Any(string.IsNullOrWhiteSpace) ||
            saved.speedUpUsed.Distinct().Count() != saved.speedUpUsed.Count ||
            (saved.waiting &&
             (!saved.offered ||
              saved.rewarded ||
              string.IsNullOrWhiteSpace(saved.guestId))))
        {
            throw new ArgumentException("Invalid saved VIP visit.");
        }

        // Časovače sa overujú voči hosťovi z uloženej návštevy (nie voči aktuálnemu stavu).
        int savedGuestIndex = IndexOfGuest(saved.guestId);
        var savedDefinition = DefinitionAt(savedGuestIndex < 0 ? 0 : savedGuestIndex);

        // Validate the full saved timer list before touching runtime state.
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
        nextTimerCheckpointAt = Time.unscaledTime + TimerCheckpointInterval;
    }
}