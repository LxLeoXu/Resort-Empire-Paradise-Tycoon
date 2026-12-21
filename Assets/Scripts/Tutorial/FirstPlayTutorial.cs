using System;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class FirstPlayTutorial : MonoBehaviour, IGameSaveParticipant
{
    public enum Step { Idle, Welcome, Needs, PickWorker, DropWorker, CloseStaff, Serve, Claim, Upgrade, Finished }
    public enum Progress { NotStarted, Running, Completed, Skipped }
    private enum TextArg { None, Need, Building }

    [Serializable]
    private sealed class SaveData
    {
        public int progress;
        public bool moveDone;
    }

    private struct Target
    {
        public RectTransform hole;
        public RectTransform point;
        public Transform context;
        public string key;
        public TextArg arg;
        public NeedType need;
        public int dot;
        public bool banner;
        public bool below;
    }

    private const string ResourceName = "FirstPlayTutorial";
    private const int DotCount = 5;
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    [Header("Časti")]
    [SerializeField] private Canvas canvas;
    [SerializeField] private TutorialSpotlight spotlight;
    [SerializeField] private RectTransform safeArea;
    [SerializeField] private RectTransform hand;
    [SerializeField] private RectTransform bubble;
    [SerializeField] private TMP_Text bubbleText;
    [SerializeField] private RectTransform dotsRow;
    [SerializeField] private Image[] dots;
    [SerializeField] private Button skipButton;
    [SerializeField] private TMP_Text skipLabel;
    [SerializeField] private GameObject skipConfirm;
    [SerializeField] private TMP_Text skipQuestion;
    [SerializeField] private Button skipYes;
    [SerializeField] private TMP_Text skipYesLabel;
    [SerializeField] private Button skipNo;
    [SerializeField] private TMP_Text skipNoLabel;

    [Header("Vzhľad")]
    [SerializeField] private Color dotCurrent = new Color32(255, 126, 64, 255);
    [SerializeField] private Color dotDone = new Color32(69, 26, 3, 255);
    [SerializeField] private Color dotTodo = new Color32(214, 211, 209, 255);
    [Tooltip("O koľko je zvýraznenie väčšie než cieľ (jednotky plátna).")]
    [SerializeField] private float holePadding = 14f;
    [SerializeField] private float holeRadius = 30f;
    [SerializeField] private float bubbleMaxWidth = 680f;
    [SerializeField] private float bubbleMinWidth = 360f;
    [SerializeField] private Vector2 bubblePadding = new Vector2(44f, 30f);
    [SerializeField] private float bubbleGap = 34f;
    [SerializeField] private float dotsHeight = 30f;
    [SerializeField] private float handReach = 120f;

    [Header("Časovanie")]
    [Tooltip("Pauza po zatvorení okna dennej odmeny, kým sa tutoriál ukáže.")]
    [SerializeField] private float startDelay = 0.6f;
    [Tooltip("Ako dlho po Claim Rewards čakať, či sa otvorí S5.")]
    [SerializeField] private float upgradeGrace = 2f;
    [SerializeField] private float toastSeconds = 3.2f;
    [Tooltip("Ako dlho ostane informačný pruh počas vlny, kým sám zmizne.")]
    [SerializeField] private float bannerSeconds = 5f;
    [Tooltip("Ako dlho musí byť cieľ zakrytý iným oknom, kým tutoriál uvoľní obrazovku.")]
    [SerializeField] private float coveredGrace = 0.3f;
    [Tooltip("Ak cieľ kroku nie je vidno dlhšie než toto, text kroku sa ukáže ako nenápadný pruh hore.")]
    [SerializeField] private float hintFallbackDelay = 1.5f;

    public static FirstPlayTutorial Instance { get; private set; }
    public Progress State => progress;
    public Step CurrentStep => step;
    public bool IsActive => began && progress == Progress.Running;
    public bool IsBlocking => spotlight != null && spotlight.raycastTarget;
    public bool IsSkipConfirmOpen => skipConfirm != null && skipConfirm.activeSelf;
    public string SaveKey => "tutorial.v1";

    private Progress progress;
    private Step step = Step.Idle;
    private bool moveDone, began, saveFailed, upgradeSeen, shown, snapHole, covered;
    private float startTimer, waitTimer, claimedAt = -1f, toastUntil, coveredFor, nextCoverage, nextSaveTry;
    private float spotVisibility, handAlpha, bubbleAlpha, skipAlpha, popTime = 1f, hintMissingFor;
    private Vector2 textSize;
    private string bannerKey;
    private int confirmModals;
    private float bannerSince;
    private Rect holeRect;
    private Target current;
    private string shownText;
    private string lastKey;
    private TextArg lastArg;
    private NeedType lastNeed;
    private BuildingService plannedSource, plannedTarget;
    private WaveManager manager;
    private WorkerRoster roster;
    private ClaimRewards subscribedClaim;
    private DailyRewardWindow dailyWindow;
    private DailyRewardController dailyController;
    private SuddenRushPanel rushPanel;
    private WelcomeGuestsVisibility welcome;
    private WorkerAssignUI staff;
    private UpgradeModalUI upgrade;
    private RectTransform canvasRect;
    private CanvasGroup handGroup, bubbleGroup, skipGroup;
    private ModalWindow[] modals = Array.Empty<ModalWindow>();
    private NeedCardUI[] needCards = Array.Empty<NeedCardUI>();
    private readonly List<RaycastResult> hits = new();
    private readonly Vector3[] corners = new Vector3[4];
    private readonly HashSet<string> warned = new();
    private List<BuildingService> buildings = new();
    private float buildingsAt, claimLookupAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Instance != null || FindFirstObjectByType<WaveManager>() == null) return;
        var prefab = Resources.Load<FirstPlayTutorial>(ResourceName);
        if (prefab == null) { Debug.LogError("FirstPlayTutorial prefab is missing from Resources."); return; }
        Instantiate(prefab).name = ResourceName;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        canvasRect = (RectTransform)canvas.transform;
        handGroup = hand.GetComponent<CanvasGroup>();
        bubbleGroup = bubble.GetComponent<CanvasGroup>();
        skipGroup = skipButton.GetComponent<CanvasGroup>();
        skipButton.onClick.AddListener(OpenSkipConfirm);
        skipYes.onClick.AddListener(Skip);
        skipNo.onClick.AddListener(CloseSkipConfirm);
        skipConfirm.SetActive(false);
        ApplyVisuals();
    }

    private void OnDestroy()
    {
        if (roster != null) roster.WorkerMoved -= OnWorkerMoved;
        if (subscribedClaim != null) subscribedClaim.OnClaimed -= OnClaimed;
        if (Instance == this) Instance = null;
    }

    public string CaptureSaveJson() => JsonUtility.ToJson(new SaveData { progress = (int)progress, moveDone = moveDone });

    public void RestoreSaveJson(string json)
    {
        var data = JsonUtility.FromJson<SaveData>(json);
        if (data == null || !Enum.IsDefined(typeof(Progress), data.progress)) throw new ArgumentException("Invalid tutorial state.");
        progress = (Progress)data.progress;
        moveDone = data.moveDone;
    }

    public void Skip()
    {
        if (progress == Progress.Completed || progress == Progress.Skipped) return;
        Debug.Log("[Tutorial] Skipped at step " + step);
        progress = Progress.Skipped;
        skipConfirm.SetActive(false);
        toastUntil = 0f;
        Save();
    }

    private void OpenSkipConfirm()
    {
        if (!IsActive) return;
        skipQuestion.text = Localize("tut_skip_question");
        skipYesLabel.text = Localize("tut_skip_yes");
        skipNoLabel.text = Localize("tut_skip_no");
        confirmModals = ActiveModalCount();
        skipConfirm.SetActive(true);
    }

    private void CloseSkipConfirm() => skipConfirm.SetActive(false);

    private void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        if (saveFailed && Time.unscaledTime >= nextSaveTry) Save();
        if (!began && (progress == Progress.NotStarted || progress == Progress.Running)) TryBegin(dt);
        if (began && progress == Progress.Running) Advance(dt);
        Animate(dt);
        bool finished = progress == Progress.Completed || progress == Progress.Skipped;
        if (finished && !saveFailed && Time.unscaledTime >= toastUntil && bubbleAlpha <= 0f && spotVisibility <= 0f && skipAlpha <= 0f)
        {
            canvas.enabled = false;
            enabled = false;
        }
    }

    private void TryBegin(float dt)
    {
        var persistence = GamePersistence.Instance;
        if (persistence == null || !persistence.IsReady || GamePersistence.IsRestoring) return;
        if (manager == null) manager = FindFirstObjectByType<WaveManager>();
        if (manager == null || manager.Session == null) return;
        var session = manager.Session;
        if (progress == Progress.NotStarted && (session.WaveNumber > 0 || session.State != WaveState.Waiting))
        {
            progress = Progress.Completed;
            return;
        }
        waitTimer += dt;
        if (dailyController == null) dailyController = FindFirstObjectByType<DailyRewardController>(FindObjectsInactive.Include);
        var daily = dailyController;
        if (daily != null && daily.isActiveAndEnabled && !daily.IsReady && waitTimer < 10f) return;
        if (dailyWindow == null) dailyWindow = FindFirstObjectByType<DailyRewardWindow>(FindObjectsInactive.Include);
        if (GameIntro.Playing || (dailyWindow != null && dailyWindow.IsOpen)) { startTimer = 0f; return; }
        startTimer += dt;
        if (startTimer < startDelay) return;

        began = true;
        progress = Progress.Running;
        roster = WorkerRoster.Instance;
        roster.WorkerMoved += OnWorkerMoved;
        welcome = FindFirstObjectByType<WelcomeGuestsVisibility>(FindObjectsInactive.Include);
        staff = FindFirstObjectByType<WorkerAssignUI>(FindObjectsInactive.Include);
        upgrade = FindFirstObjectByType<UpgradeModalUI>(FindObjectsInactive.Include);
        rushPanel = FindFirstObjectByType<SuddenRushPanel>(FindObjectsInactive.Include);
        needCards = FindObjectsByType<NeedCardUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        modals = FindObjectsByType<ModalWindow>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        skipLabel.text = Localize("tut_skip");
        Debug.Log("[Tutorial] Started at wave " + session.WaveNumber + " (" + session.State + ")");
    }

    private void OnWorkerMoved(WorkerRoster.Worker worker, BuildingService from, BuildingService to)
    {
        if (IsActive) moveDone = true;
    }

    private void OnClaimed() => claimedAt = Time.unscaledTime;

    private void Advance(float dt)
    {
        var claim = subscribedClaim;
        if ((claim == null || claim.IsVipResult) && Time.unscaledTime >= claimLookupAt)
        {
            claimLookupAt = Time.unscaledTime + 1f;
            claim = ClaimRewards.FindOrdinaryClaim();
        }
        if (claim != subscribedClaim)
        {
            if (subscribedClaim != null) subscribedClaim.OnClaimed -= OnClaimed;
            subscribedClaim = claim;
            if (claim != null) claim.OnClaimed += OnClaimed;
        }
        Step next = Resolve(manager.Session, claim, out Target target);
        if (next != step)
        {
            Debug.Log("[Tutorial] " + step + " -> " + next);
            step = next;
            snapHole = true;
            covered = false;
            coveredFor = 0f;
            modals = FindObjectsByType<ModalWindow>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        }
        if (step == Step.Finished)
        {
            progress = Progress.Completed;
            skipConfirm.SetActive(false);
            current = new Target { key = "tut_done", banner = true };
            toastUntil = Time.unscaledTime + toastSeconds;
            Save();
            return;
        }
        current = target;
    }

    private Step Resolve(WaveSession session, ClaimRewards claim, out Target target)
    {
        target = default;
        bool staffOpen = staff != null && staff.isActiveAndEnabled;
        if (staffOpen && (moveDone || session.State != WaveState.Running))
        {
            var close = RectOf(StaffCloseButton());
            target = new Target { hole = close, point = close, context = staff.transform, key = "tut_close_staff", dot = 3 };
            return Step.CloseStaff;
        }
        switch (session.State)
        {
            case WaveState.Waiting:
                if (session.WaveNumber == 0)
                {
                    var button = welcome != null ? welcome.GetComponent<Button>() : null;
                    target = new Target { hole = RectOf(button), point = RectOf(button), key = "tut_welcome", dot = 1 };
                    return Step.Welcome;
                }
                return AfterClaim(out target);
            case WaveState.Running:
                if (session.WaveNumber > 1) return Step.Finished;
                if (!moveDone && !PlanMove()) moveDone = true;
                if (!moveDone)
                {
                    if (staffOpen && staff.SelectedSource == null)
                    {
                        var card = WorkerRow(plannedSource);
                        target = new Target { hole = card, point = card, context = staff.transform, key = "tut_pick", arg = TextArg.Building, need = plannedSource.Need, dot = 3 };
                        return Step.PickWorker;
                    }
                    if (staffOpen)
                    {
                        var card = WorkerRow(plannedTarget);
                        target = new Target { hole = card, point = card, context = staff.transform, key = "tut_drop", arg = TextArg.Building, need = plannedTarget.Need, dot = 3 };
                        return Step.DropWorker;
                    }
                    var need = RectOf(NeedCard(plannedTarget.Need));
                    target = new Target { hole = need, point = need, key = "tut_needs", arg = TextArg.Need, need = plannedTarget.Need, dot = 2 };
                    return Step.Needs;
                }
                target = new Target { key = "tut_serve", dot = 3, banner = true };
                return Step.Serve;
            default:
                if (session.WaveNumber > 1) return Step.Finished;
                if (claim != null && claim.HasPendingReward)
                {
                    claimedAt = -1f;
                    var button = RectOf(Field<Button>(claim, "claimButton"));
                    target = new Target { hole = button, point = button, context = claim.transform, key = "tut_claim", dot = 4, below = true };
                    return Step.Claim;
                }
                if (claim != null && !claim.HasClaimedWave(session.WaveNumber))
                {
                    target = new Target { key = "tut_serve", dot = 3, banner = true };
                    return Step.Serve;
                }
                return AfterClaim(out target);
        }
    }

    private Step AfterClaim(out Target target)
    {
        target = default;
        if (upgrade != null && upgrade.isActiveAndEnabled)
        {
            upgradeSeen = true;
            var window = Field<RectTransform>(upgrade, "windowRect");
            var upgradeButton = Field<Button>(upgrade, "upgradeButton");
            bool canUpgrade = upgradeButton != null && upgradeButton.isActiveAndEnabled && upgradeButton.IsInteractable();
            var point = canUpgrade ? RectOf(upgradeButton) : RectOf(Field<Button>(upgrade, "laterButton"));
            target = new Target { hole = window != null ? window : (RectTransform)upgrade.transform, point = point, context = upgrade.transform,
                key = canUpgrade ? "tut_upgrade" : "tut_continue", dot = 5 };
            return Step.Upgrade;
        }
        if (upgradeSeen) return Step.Finished;
        if (claimedAt < 0f) claimedAt = Time.unscaledTime;
        return Time.unscaledTime - claimedAt < upgradeGrace ? Step.Idle : Step.Finished;
    }

    private bool PlanMove()
    {
        if (roster == null) return false;
        if (Time.unscaledTime >= buildingsAt)
        {
            buildingsAt = Time.unscaledTime + 1f;
            buildings = WorkerRoster.GetOrderedBuildings(FindObjectsByType<BuildingService>(FindObjectsSortMode.None));
        }
        bool targetValid = plannedTarget != null && plannedTarget.MaxWorkers > 0 && roster.CountIn(plannedTarget) == 0;
        if (!targetValid)
        {
            plannedTarget = null;
            foreach (var b in buildings)
                if (b.MaxWorkers > 0 && roster.CountIn(b) == 0 && (plannedTarget == null || b.QueueCount > plannedTarget.QueueCount))
                    plannedTarget = b;
        }
        if (plannedTarget == null) return false;
        bool sourceValid = plannedSource != null && plannedSource != plannedTarget && roster.CountIn(plannedSource) > 0;
        if (!sourceValid)
        {
            plannedSource = null;
            var wave = manager.Session.CurrentWave;
            foreach (var b in buildings)
            {
                if (b == plannedTarget || roster.CountIn(b) == 0) continue;
                if (plannedSource == null || Demand(b, wave) < Demand(plannedSource, wave)) plannedSource = b;
            }
        }
        return plannedSource != null;
    }

    private static float Demand(BuildingService building, WaveDefinition wave) =>
        building.QueueCount * 1000f + (wave != null ? wave.GetCount(building.Need) : 0);

    private NeedCardUI NeedCard(NeedType need)
    {
        foreach (var card in needCards)
            if (card != null && card.needType == need && card.isActiveAndEnabled) return card;
        return null;
    }

    private WorkerCardUI StaffCard(BuildingService building)
    {
        if (staff == null || building == null) return null;
        foreach (var card in staff.GetComponentsInChildren<WorkerCardUI>())
            if (card.Building == building) return card;
        return null;
    }

    private RectTransform WorkerRow(BuildingService building)
    {
        var card = StaffCard(building);
        if (card == null) return null;
        var row = Field<Transform>(card, "workerBadge") as RectTransform;
        return row != null && row.gameObject.activeInHierarchy ? row : (RectTransform)card.transform;
    }

    private Button StaffCloseButton()
    {
        if (staff == null) return null;
        var modal = staff.GetComponentInParent<ModalWindow>(true);
        Button best = null;
        float bestArea = float.MaxValue;
        foreach (var button in staff.GetComponentsInChildren<Button>())
        {
            if (button.GetComponentInParent<WorkerCardUI>() != null) continue;
            for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
            {
                var owner = button.onClick.GetPersistentTarget(i);
                if ((owner != staff && (modal == null || owner != modal)) || button.onClick.GetPersistentMethodName(i) != "Close") continue;
                var rect = ((RectTransform)button.transform).rect;
                if (rect.width * rect.height < bestArea) { best = button; bestArea = rect.width * rect.height; }
            }
        }
        if (best == null) Warn("S3 close button");
        return best;
    }

    private static RectTransform RectOf(Component component) => component != null ? component.transform as RectTransform : null;

    private T Field<T>(object owner, string name) where T : class
    {
        if (owner == null) return null;
        var field = owner.GetType().GetField(name, Fields);
        if (field != null) return field.GetValue(owner) as T;
        Warn(owner.GetType().Name + "." + name);
        return null;
    }

    private void Warn(string what)
    {
        if (warned.Add(what)) Debug.LogWarning("[Tutorial] Cannot find " + what + "; that step falls back to a softer hint.");
    }

    private void Animate(float dt)
    {
        bool running = IsActive;
        bool finishing = progress == Progress.Completed && Time.unscaledTime < toastUntil;
        Target target = running || finishing ? current : default;
        bool confirm = IsSkipConfirmOpen;

        bool targetOk = !target.banner && target.hole != null && Visible(target.hole) &&
            (target.point == null || (Visible(target.point) && Interactable(target.point))) &&
            !ForeignModalOpen(target.hole) && LocalRect(target.hole, out Rect hole);
        if (targetOk && Time.unscaledTime >= nextCoverage)
        {
            nextCoverage = Time.unscaledTime + 0.1f;
            bool reachable = Reachable(target.point != null ? target.point : target.hole);
            coveredFor = reachable ? 0f : coveredFor + 0.1f;
            covered = coveredFor >= coveredGrace;
        }
        if (confirm && ActiveModalCount() > confirmModals) { skipConfirm.SetActive(false); confirm = false; }
        bool spot = running && targetOk && !covered && !confirm;
        bool hint = running && !target.banner && !string.IsNullOrEmpty(target.key);
        if (target.key != bannerKey) { bannerKey = target.key; bannerSince = Time.unscaledTime; }
        Transform context = target.hole != null ? target.hole : target.context;
        hintMissingFor = hint && !spot && !confirm && !ForeignModalOpen(context) ? hintMissingFor + dt : 0f;
        bool banner = !string.IsNullOrEmpty(target.key) && !ForeignModalOpen(context) &&
            ((finishing && target.banner) || (running && target.banner && Time.unscaledTime - bannerSince < bannerSeconds) ||
             hintMissingFor > hintFallbackDelay);

        if (spot)
        {
            LocalRect(target.hole, out Rect raw);
            Rect padded = new Rect(raw.x - holePadding, raw.y - holePadding, raw.width + holePadding * 2f, raw.height + holePadding * 2f);
            if (snapHole || spotVisibility <= 0.01f) holeRect = padded;
            else
            {
                float k = 1f - Mathf.Exp(-dt * 16f);
                holeRect = new Rect(Vector2.Lerp(holeRect.position, padded.position, k), Vector2.Lerp(holeRect.size, padded.size, k));
            }
            snapHole = false;
            spotlight.SetHole(holeRect, holeRadius);
        }

        SetText(spot || banner ? target.key : null, target.arg, target.need);
        spotVisibility = Mathf.MoveTowards(spotVisibility, spot ? 1f : 0f, dt / 0.22f);
        handAlpha = Mathf.MoveTowards(handAlpha, spot && target.point != null && !confirm ? 1f : 0f, dt / 0.18f);
        bubbleAlpha = Mathf.MoveTowards(bubbleAlpha, (spot || banner) && shownText != null && !confirm ? 1f : 0f, dt / 0.18f);
        skipAlpha = Mathf.MoveTowards(skipAlpha, running && !confirm ? 1f : 0f, dt / 0.2f);
        popTime += dt;

        if (spot && target.point != null && LocalRect(target.point, out Rect pointRect)) PlaceHand(pointRect);
        if (shownText != null)
        {
            if (banner) PlaceBanner(target.dot);
            else if (spot) PlaceBubble(target.dot, target.below);
        }
        spotlight.SetBlocking(spot && spotVisibility > 0.05f && !confirm);
        ApplyVisuals();
    }

    private void ApplyVisuals()
    {
        spotlight.SetVisibility(spotVisibility);
        if (spotVisibility <= 0f) spotlight.SetBlocking(false);
        SetGroup(handGroup, handAlpha);
        float pop = Mathf.Clamp01(popTime / 0.28f);
        SetGroup(bubbleGroup, bubbleAlpha);
        bubble.localScale = Vector3.one * Mathf.LerpUnclamped(0.9f, 1f, EaseOutBack(pop));
        SetGroup(skipGroup, skipAlpha);
    }

    private static void SetGroup(CanvasGroup group, float alpha)
    {
        group.alpha = alpha;
        group.blocksRaycasts = alpha > 0.5f;
        group.interactable = alpha > 0.5f;
    }

    private void SetText(string key, TextArg arg, NeedType need)
    {
        if (key == lastKey && arg == lastArg && need == lastNeed) return;
        lastKey = key;
        lastArg = arg;
        lastNeed = need;
        if (key == null) { shownText = null; return; }
        string text = arg switch
        {
            TextArg.Need => Localize(key, GameText.Need(need)),
            TextArg.Building => Localize(key, GameText.Building(need)),
            _ => Localize(key),
        };
        if (text == shownText) return;
        shownText = text;
        bubbleText.text = text;
        textSize = MeasureText(text);
        popTime = 0f;
        bubbleAlpha = 0f;
    }

    private void PlaceHand(Rect point)
    {
        Rect safe = SafeRect();
        float sx = safe.xMax - point.xMax >= point.xMin - safe.xMin ? 1f : -1f;
        float sy = point.yMin - safe.yMin >= handReach + 40f ? -1f : 1f;
        Vector2 dir = new Vector2(-sx, -sy).normalized;
        Vector2 tip = point.center + new Vector2(sx * point.width * 0.2f, sy * point.height * 0.15f);
        float cycle = Mathf.Repeat(Time.unscaledTime / 1.3f, 1f);
        float offset = cycle < 0.3f ? Mathf.Lerp(26f, 0f, Smooth(cycle / 0.3f))
            : cycle < 0.45f ? 0f : Mathf.Lerp(0f, 26f, Smooth((cycle - 0.45f) / 0.55f));
        float press = cycle >= 0.3f && cycle < 0.45f ? Mathf.Sin((cycle - 0.3f) / 0.15f * Mathf.PI) : 0f;
        hand.anchoredPosition = tip - dir * offset;
        hand.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
        hand.localScale = new Vector3(sx, 1f, 1f) * (1f - 0.08f * press);
    }

    private Vector2 MeasureText(string text)
    {
        float maxInner = bubbleMaxWidth - bubblePadding.x * 2f;
        Vector2 single = bubbleText.GetPreferredValues(text, 100000f, 0f);
        float inner = Mathf.Min(single.x + 4f, maxInner);
        if (single.x > maxInner)
        {
            int lines = Mathf.CeilToInt(single.x / maxInner);
            inner = Mathf.Min(maxInner, single.x / lines + 24f);
            while (inner < maxInner && bubbleText.GetPreferredValues(text, inner, 0f).y > single.y * (lines + 0.5f))
                inner = Mathf.Min(maxInner, inner + 12f);
        }
        return new Vector2(inner, bubbleText.GetPreferredValues(text, inner, 0f).y);
    }

    private Vector2 BubbleSize(bool withDots)
    {
        float width = Mathf.Clamp(textSize.x + bubblePadding.x * 2f, bubbleMinWidth, bubbleMaxWidth);
        return new Vector2(width, textSize.y + bubblePadding.y * 2f + (withDots ? dotsHeight : 0f));
    }

    private void LayoutBubble(Vector2 size, int dot)
    {
        bubble.sizeDelta = size;
        var text = bubbleText.rectTransform;
        text.offsetMin = new Vector2(bubblePadding.x, bubblePadding.y + (dot > 0 ? dotsHeight : 0f));
        text.offsetMax = new Vector2(-bubblePadding.x, -bubblePadding.y);
        dotsRow.gameObject.SetActive(dot > 0);
        for (int i = 0; i < dots.Length; i++)
            dots[i].color = i + 1 < dot ? dotDone : i + 1 == dot ? dotCurrent : dotTodo;
    }

    private void PlaceBanner(int dot)
    {
        Vector2 size = BubbleSize(dot > 0);
        LayoutBubble(size, dot);
        Rect safe = SafeRect();
        bubble.anchoredPosition = new Vector2(safe.center.x, safe.yMax - 150f - size.y * 0.5f);
    }

    private void PlaceBubble(int dot, bool preferBelow)
    {
        Vector2 size = BubbleSize(dot > 0);
        LayoutBubble(size, dot);
        Rect safe = SafeRect();
        Rect hole = holeRect;
        Rect handBox = new Rect(hand.anchoredPosition - new Vector2(handReach, handReach), new Vector2(handReach, handReach) * 2f);
        Rect skipBox = LocalRect((RectTransform)skipButton.transform, out Rect skipRect) ? skipRect : default;
        float gap = bubbleGap, w = size.x, h = size.y;
        float bestScore = float.MaxValue;
        Vector2 best = hole.center;
        bool lower = !preferBelow && hole.center.y < safe.center.y;

        void Try(Vector2 pos, float pref)
        {
            Vector2 p = new Vector2(Mathf.Clamp(pos.x, safe.xMin + 16f + w * 0.5f, safe.xMax - 16f - w * 0.5f),
                Mathf.Clamp(pos.y, safe.yMin + 16f + h * 0.5f, safe.yMax - 16f - h * 0.5f));
            Rect box = new Rect(p - size * 0.5f, size);
            float score = Overlap(box, hole) * 8f + Overlap(box, handBox) * 4f + Overlap(box, skipBox) * 8f
                + (p - pos).magnitude * 30f + pref * 2000f + (p - hole.center).magnitude;
            if (score < bestScore) { bestScore = score; best = p; }
        }

        for (int i = 0; i < 5; i++)
        {
            float x = i switch { 0 => hole.center.x, 1 => hole.xMin + w * 0.5f, 2 => hole.xMax - w * 0.5f, 3 => hole.center.x - w * 0.5f, _ => hole.center.x + w * 0.5f };
            Try(new Vector2(x, hole.yMax + gap + h * 0.5f), lower ? 0f : 2f);
            Try(new Vector2(x, hole.yMin - gap - h * 0.5f), lower ? 2f : 0f);
        }
        for (int i = 0; i < 3; i++)
        {
            float y = i switch { 0 => hole.center.y, 1 => hole.yMax - h * 0.5f, _ => hole.yMin + h * 0.5f };
            Try(new Vector2(hole.xMin - gap - w * 0.5f, y), 1f);
            Try(new Vector2(hole.xMax + gap + w * 0.5f, y), 1f);
        }
        bubble.anchoredPosition = best;
    }

    private static float Overlap(Rect a, Rect b)
    {
        float w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
        float h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
        return w > 0f && h > 0f ? w * h : 0f;
    }

    private Rect SafeRect() => LocalRect(safeArea, out Rect rect) ? rect : canvasRect.rect;

    private bool LocalRect(RectTransform target, out Rect rect)
    {
        rect = default;
        if (target == null) return false;
        target.GetWorldCorners(corners);
        Camera from = CanvasCamera(target), to = CanvasCamera(canvasRect);
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
        for (int i = 0; i < 4; i++)
        {
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(from, corners[i]);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, to, out Vector2 local)) return false;
            min = Vector2.Min(min, local);
            max = Vector2.Max(max, local);
        }
        rect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        return rect.width > 1f && rect.height > 1f && rect.Overlaps(canvasRect.rect);
    }

    private static Camera CanvasCamera(Transform target)
    {
        var owner = target.GetComponentInParent<Canvas>();
        if (owner == null) return null;
        owner = owner.rootCanvas;
        return owner.renderMode == RenderMode.ScreenSpaceOverlay ? null : owner.worldCamera;
    }

    private static bool Visible(RectTransform target)
    {
        if (target == null || !target.gameObject.activeInHierarchy) return false;
        Transform t = target;
        while (t != null)
        {
            if (t.TryGetComponent(out CanvasGroup group) && group.enabled)
            {
                if (group.alpha < 0.5f) return false;
                if (group.ignoreParentGroups) break;
            }
            t = t.parent;
        }
        return true;
    }

    private static bool Interactable(RectTransform target)
    {
        var button = target.GetComponent<Selectable>();
        return button == null || button.IsInteractable();
    }

    private int ActiveModalCount()
    {
        int count = 0;
        foreach (var modal in modals)
            if (modal != null && modal.isActiveAndEnabled) count++;
        return count;
    }

    private bool ForeignModalOpen(Transform target)
    {
        if (dailyWindow != null && dailyWindow.IsOpen) return true;
        if (rushPanel != null && rushPanel.IsOpen) return true;
        foreach (var modal in modals)
            if (modal != null && modal.isActiveAndEnabled && (target == null || !target.IsChildOf(modal.transform))) return true;
        return false;
    }

    private bool Reachable(RectTransform target)
    {
        var events = EventSystem.current;
        if (events == null) return true;
        Vector3 center = target.TransformPoint(target.rect.center);
        var data = new PointerEventData(events) { position = RectTransformUtility.WorldToScreenPoint(CanvasCamera(target), center) };
        hits.Clear();
        events.RaycastAll(data, hits);
        foreach (var hit in hits)
        {
            if (hit.gameObject.transform.IsChildOf(transform)) continue;
            return hit.gameObject.transform.IsChildOf(target);
        }
        return true;
    }

    private void Save()
    {
        var persistence = GamePersistence.Instance;
        saveFailed = persistence == null || !persistence.SaveNow();
        if (saveFailed) nextSaveTry = Time.unscaledTime + 1f;
    }

    private static string Localize(string key, params object[] args)
    {
        string fallback = key switch
        {
            "tut_welcome" => "Guests are waiting! Tap Welcome Guests.",
            "tut_needs" => "No one is serving {0} yet. Tap the card.",
            "tut_pick" => "Tap {0} to take one of its workers.",
            "tut_drop" => "Now tap {0} to move the worker there.",
            "tut_close_staff" => "Great! Close the panel to watch your guests.",
            "tut_serve" => "Your staff is serving the guests. Watch the wave!",
            "tut_claim" => "Wave complete! Claim your rewards.",
            "tut_upgrade" => "Upgrade now to serve more guests, or later.",
            "tut_continue" => "All good! Tap to keep playing.",
            "tut_done" => "You're all set! Have fun with your resort.",
            "tut_skip" => "SKIP",
            "tut_skip_question" => "Skip the tutorial?",
            "tut_skip_yes" => "SKIP",
            "tut_skip_no" => "BACK",
            _ => string.Empty
        };
        return GameText.Get(key, fallback, args);
    }

    private static float Smooth(float t) => t * t * (3f - 2f * t);

    private static float EaseOutBack(float t)
    {
        const float overshoot = 1.70158f;
        float u = t - 1f;
        return 1f + (overshoot + 1f) * u * u * u + overshoot * u * u;
    }
}
