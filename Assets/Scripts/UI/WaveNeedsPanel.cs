using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasGroup))]
public class WaveNeedsPanel : MonoBehaviour
{
    [Header("Referencie")]
    [SerializeField] private WaveManager waveManager;
    [SerializeField] private TextMeshProUGUI guestsBadgeText;
    [SerializeField] private TextMeshProUGUI arrivalText;

    [SerializeField] private GameObject complaintRow;
    private TMP_Text complaintText;
    private NeedType displayedComplaint;

    [Header("S4 - Results Integration")]
    [SerializeField] private ClaimRewards claimRewards;
    [SerializeField] private S4FigmaResultsUI resultsUI;

    [Header("Karticky potrieb v paneli")]
    [SerializeField]
    private List<NeedCardUI> needCards = new List<NeedCardUI>();

    [Header("Zasúvanie a Animácia")]
    [SerializeField] private Button overlayButton;
    [SerializeField] private Button toggleTabButton;
    [SerializeField] private float slideDuration = 0.25f;

    private class NeedState
    {
        public int totalNeeded;
        public int servedCount;
        public BuildingService building;
        public NeedCardStatus status;
    }

    private readonly Dictionary<NeedType, NeedState> states = new();

    private CanvasGroup canvasGroup;
    private RectTransform panelRect;
    private WorkerRoster roster;
    private Coroutine slideCoroutine;

    private Vector2 openedPosition;
    private const float HiddenMargin = 200f;
    private Vector2 ClosedPosition => new Vector2(openedPosition.x + panelRect.rect.width + HiddenMargin, openedPosition.y);
    private bool isCollapsed = false;

    private bool waitingForClaim;
    private bool? buildingSpotsVisible;

    [Header("Tuning Bottlenecku (fallback ak chýba GameBalanceConfig)")]
    public float warningWaitTimeThreshold = 3.0f;
    public float warningDelay = 1.5f;

    private float EffectiveWarningWaitThreshold =>
        GameBalanceConfig.Instance != null ? GameBalanceConfig.Instance.warningWaitTimeThresholdS : warningWaitTimeThreshold;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        panelRect = GetComponent<RectTransform>();

        if (waveManager == null)
            waveManager = FindFirstObjectByType<WaveManager>();

        if (resultsUI == null && claimRewards != null)
            resultsUI = claimRewards.GetComponent<S4FigmaResultsUI>();

        if (claimRewards == null && resultsUI != null)
            claimRewards = resultsUI.GetComponent<ClaimRewards>();

        if (complaintRow == null)
            complaintRow = transform.Find("ScrollArea/Rows/Complaint")?.gameObject;
        if (complaintRow != null)
        {
            complaintText = complaintRow.GetComponentInChildren<TMP_Text>(true);
            complaintRow.SetActive(false);
        }

        openedPosition = panelRect.anchoredPosition;

        if (overlayButton != null)
            overlayButton.onClick.AddListener(CollapsePanel);

        if (toggleTabButton != null)
            toggleTabButton.onClick.AddListener(ExpandPanel);

        SetPanelVisible(false);
        if (overlayButton != null) overlayButton.gameObject.SetActive(false);
        if (toggleTabButton != null) toggleTabButton.gameObject.SetActive(false);
    }

    private void Start()
    {
        if (waveManager != null && waveManager.Session != null)
        {
            waveManager.Session.WaveStarted -= OnWaveStarted;
            waveManager.Session.WaveStarted += OnWaveStarted;
            waveManager.Session.StateRestored += OnStateRestored;

            waveManager.Session.WaveEnded -= OnWaveEnded;
            waveManager.Session.WaveEnded += OnWaveEnded;

            waveManager.Session.NeedArrived -= OnNeedArrived;
            waveManager.Session.NeedArrived += OnNeedArrived;

            waveManager.Session.NeedServed -= OnNeedServed;
            waveManager.Session.NeedServed += OnNeedServed;
            waveManager.Session.VisitorArrived -= OnVisitorArrived;
            waveManager.Session.VisitorArrived += OnVisitorArrived;

            waveManager.Session.ArrivalEnded -= OnArrivalEnded;
            waveManager.Session.ArrivalEnded += OnArrivalEnded;
        }
        else
        {
            Debug.LogError("WaveNeedsPanel: WaveManager alebo Session chyba!", this);
        }

        roster = WorkerRoster.Instance;

        if (roster != null)
        {
            roster.Changed -= RefreshWorkers;
            roster.Changed += RefreshWorkers;
        }
        else
        {
            Debug.LogWarning("WaveNeedsPanel: WorkerRoster nie je dostupny.", this);
        }

        if (claimRewards != null)
        {
            claimRewards.OnClaimed -= OnRewardsClaimed;
            claimRewards.OnClaimed += OnRewardsClaimed;
        }
        else
        {
            Debug.LogWarning("S2: ClaimRewards nie je priradeny!", this);
        }
    }

    private void OnDestroy()
    {
        if (waveManager != null && waveManager.Session != null)
        {
            waveManager.Session.WaveStarted -= OnWaveStarted;
            waveManager.Session.StateRestored -= OnStateRestored;
            waveManager.Session.WaveEnded -= OnWaveEnded;
            waveManager.Session.NeedArrived -= OnNeedArrived;
            waveManager.Session.VisitorArrived -= OnVisitorArrived;
            waveManager.Session.NeedServed -= OnNeedServed;
            waveManager.Session.ArrivalEnded -= OnArrivalEnded;
        }

        if (roster != null)
            roster.Changed -= RefreshWorkers;

        if (claimRewards != null)
            claimRewards.OnClaimed -= OnRewardsClaimed;
    }

    private void Update()
    {
        if (waveManager == null || waveManager.Session == null || waveManager.Session.State != WaveState.Running)
            return;

        foreach (var kvp in states)
        {
            NeedType type = kvp.Key;
            NeedState state = kvp.Value;

            NeedCardUI card = GetCard(type);
            if (card == null || !card.gameObject.activeSelf)
                continue;

            var building = state.building;
            if (building == null) continue;
            var status = waveManager.Session.GetCardStatus(type, building.HasWorker,
                building.Seats > 0 && building.OccupiedSeats == building.Seats);
            if (status == state.status) continue;
            state.status = status;
            string buildingName = status == NeedCardStatus.Bottleneck || status == NeedCardStatus.Recovering
                ? GameText.Building(type)
                : string.Empty;
            card.ShowStatus(status, buildingName);
        }

        SetComplaint(waveManager.Session.GetMostDelayedNeed(EffectiveWarningWaitThreshold, currentQueueOnly: true));
    }

    private void SetComplaint(NeedType need)
    {
        if (need == displayedComplaint || complaintRow == null || complaintText == null) return;
        displayedComplaint = need;
        if (need != NeedType.None)
            complaintText.text = GameText.Get($"s2_complaint_{need}", need switch
            {
                NeedType.Rooms => "Check-in is taking too long.",
                NeedType.Food => "We are still waiting for food.",
                NeedType.Drinks => "Where are our drinks?",
                NeedType.Relax => "The pool line is too long.",
                NeedType.OceanView => "We are waiting for an ocean view.",
                _ => string.Empty
            });
        complaintRow.SetActive(need != NeedType.None);
    }

    private void LateUpdate()
    {
        if (!waitingForClaim || resultsUI == null)
            return;

        bool s4Visible = resultsUI.gameObject.activeInHierarchy;
        SetBuildingSpotsVisible(!s4Visible);
    }

    private void OnStateRestored()
    {
        var session = waveManager.Session;
        if (session.State != WaveState.Running)
        {
            if (session.State == WaveState.Result && claimRewards != null && claimRewards.HasPendingReward)
            {
                OnWaveEnded(session.WaveNumber);
            }
            else
            {
                waitingForClaim = false;
                SetPanelVisible(false);
                SetBuildingSpotsVisible(true);
            }
            return;
        }

        ShowWave(session.WaveNumber);
        PlaceOpened();
        foreach (var entry in states)
        {
            entry.Value.servedCount = session.GetServedCount(entry.Key);
            GetCard(entry.Key)?.UpdateProgress(entry.Value.servedCount, entry.Value.totalNeeded);
        }
        UpdateGuestsBadge();
    }

    private void OnWaveStarted(int waveNumber)
    {
        ShowWave(waveNumber);
        panelRect.anchoredPosition = ClosedPosition;
        if (overlayButton != null) overlayButton.gameObject.SetActive(false);
        slideCoroutine = StartCoroutine(AnimateSlide(openedPosition, false));
    }

    private void PlaceOpened()
    {
        panelRect.anchoredPosition = openedPosition;
        if (overlayButton != null) overlayButton.gameObject.SetActive(true);
    }

    private void StopSlide()
    {
        if (slideCoroutine != null) StopCoroutine(slideCoroutine);
        slideCoroutine = null;
    }

    private void ShowWave(int waveNumber)
    {
        Debug.Log($"S2: Wave {waveNumber} started.");

        waitingForClaim = false;
        SetPanelVisible(true);
        SetBuildingSpotsVisible(false);

        states.Clear();
        SetComplaint(NeedType.None);

        StopSlide();
        isCollapsed = false;
        if (toggleTabButton != null) toggleTabButton.gameObject.SetActive(false);

        BuildingService[] services = FindObjectsOfType<BuildingService>();
        Dictionary<NeedType, BuildingService> builtNeeds = new();

        foreach (var s in services)
        {
            if (s.Need != NeedType.None)
                builtNeeds[s.Need] = s;
        }

        foreach (var card in needCards)
        {
            if (card == null)
                continue;

            bool isBuilt = builtNeeds.ContainsKey(card.needType);
            card.gameObject.SetActive(isBuilt);

            if (isBuilt)
            {
                int countForThisWave = waveManager.Session.ScheduledFor(card.needType);

                states[card.needType] = new NeedState
                {
                    totalNeeded = countForThisWave,
                    servedCount = 0,
                    building = builtNeeds[card.needType]
                };

                card.SetBuilding(builtNeeds[card.needType]);
                card.UpdateProgress(0, countForThisWave);
                card.ShowStatus(NeedCardStatus.Ok, string.Empty);
                card.SetWorkerPresent(builtNeeds[card.needType].HasWorker);
            }
        }

        UpdateGuestsBadge();
    }

    public void CollapsePanel() => TryCollapsePanel();

    public bool TryCollapsePanel()
    {
        if (!isActiveAndEnabled || !canvasGroup.interactable || isCollapsed ||
            waveManager == null || waveManager.Session == null || waveManager.Session.State != WaveState.Running)
            return false;

        isCollapsed = true;

        if (overlayButton != null) overlayButton.gameObject.SetActive(false);
        if (toggleTabButton != null) toggleTabButton.gameObject.SetActive(false);

        StopSlide();
        slideCoroutine = StartCoroutine(AnimateSlide(ClosedPosition, true));
        return true;
    }

    public void ExpandPanel()
    {
        if (!isCollapsed) return;
        isCollapsed = false;

        if (toggleTabButton != null) toggleTabButton.gameObject.SetActive(false);

        StopSlide();
        slideCoroutine = StartCoroutine(AnimateSlide(openedPosition, false));
    }

    private IEnumerator AnimateSlide(Vector2 targetPos, bool collapsing)
    {
        Vector2 startPos = panelRect.anchoredPosition;
        float elapsed = 0f;

        while (elapsed < slideDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / slideDuration);
            t = Mathf.SmoothStep(0f, 1f, t);
            panelRect.anchoredPosition = Vector2.Lerp(startPos, targetPos, t);
            yield return null;
        }

        panelRect.anchoredPosition = targetPos;

        if (collapsing)
        {
            if (toggleTabButton != null) toggleTabButton.gameObject.SetActive(true);
        }
        else
        {
            if (overlayButton != null) overlayButton.gameObject.SetActive(true);
        }
    }

    public void RefreshWorkers()
    {
        BuildingService[] services = FindObjectsByType<BuildingService>(FindObjectsSortMode.None);

        foreach (var s in services)
        {
            if (s.Need == NeedType.None)
                continue;

            NeedCardUI card = GetCard(s.Need);
            if (card != null)
                card.SetWorkerPresent(s.HasWorker);
        }
    }

    private void OnNeedArrived(WaveNeed need)
    {
        if (states.TryGetValue(need.Type, out var state))
        {
            int scheduled = waveManager.Session.ScheduledFor(need.Type);
            if (state.totalNeeded != scheduled)
            {
                state.totalNeeded = scheduled;
                UpdateGuestsBadge();
            }

            NeedCardUI card = GetCard(need.Type);
            if (card != null)
                card.UpdateProgress(state.servedCount, state.totalNeeded);
        }
    }

    private void OnNeedServed(WaveNeed need)
    {
        if (states.TryGetValue(need.Type, out var state))
        {
            state.servedCount++;

            NeedCardUI card = GetCard(need.Type);
            if (card != null)
                card.UpdateProgress(state.servedCount, state.totalNeeded);

            UpdateGuestsBadge();
        }
    }

    private void OnWaveEnded(int waveNumber)
    {
        Debug.Log($"S2: Wave {waveNumber} ended.");

        StopSlide();
        SetPanelVisible(false);
        if (overlayButton != null)
            overlayButton.gameObject.SetActive(false);
        if (toggleTabButton != null)
            toggleTabButton.gameObject.SetActive(false);
        isCollapsed = false;

        if (claimRewards != null && resultsUI != null)
        {
            waitingForClaim = true;
            SetBuildingSpotsVisible(false);
        }
        else
        {
            waitingForClaim = false;
            SetBuildingSpotsVisible(true);
            Debug.LogWarning("S2: S4 referencie chybaju. Stavebne miesta obnovene.", this);
        }
    }

    private void OnRewardsClaimed()
    {
        waitingForClaim = false;
        SetPanelVisible(false);
        SetBuildingSpotsVisible(true);
    }

    private void OnVisitorArrived(int id) => UpdateGuestsBadge();

    private void UpdateGuestsBadge()
    {
        if (guestsBadgeText == null || waveManager == null || waveManager.Session == null)
            return;

        guestsBadgeText.text = $"{waveManager.Session.GuestsServed}/{waveManager.Session.GuestTotal}";
        if (arrivalText != null)
            arrivalText.text = waveManager.Session.ArrivalsEnded
                ? GameText.Get("s2_all_guests_arrived", "All guests arrived")
                : GameText.Get("s2_guests_arriving", "Guests arriving...");
    }

    private void OnArrivalEnded(int waveNumber)
    {
        UpdateGuestsBadge();
    }

    private NeedCardUI GetCard(NeedType type)
    {
        for (int i = 0; i < needCards.Count; i++)
        {
            NeedCardUI c = needCards[i];
            if (c != null && c.needType == type) return c;
        }
        return null;
    }

    private void SetPanelVisible(bool visible)
    {
        if (canvasGroup == null)
            return;

        canvasGroup.alpha = visible ? 1f : 0f;
        canvasGroup.blocksRaycasts = visible;
        canvasGroup.interactable = visible;
    }

    private void SetBuildingSpotsVisible(bool visible)
    {
        if (buildingSpotsVisible.HasValue && buildingSpotsVisible.Value == visible)
            return;

        buildingSpotsVisible = visible;

        BuildingSpot[] spots = FindObjectsByType<BuildingSpot>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (var spot in spots)
        {
            if (spot != null && !spot.isOccupied)
                spot.gameObject.SetActive(visible);
        }
    }

    [ContextMenu("Test Simulate Serving 1 Food")]
    public void TestServeFood()
    {
        if (states.TryGetValue(NeedType.Food, out var state) && state.totalNeeded > 0)
        {
            OnNeedServed(new WaveNeed(999, 1, NeedType.Food, 0));
        }
    }
}