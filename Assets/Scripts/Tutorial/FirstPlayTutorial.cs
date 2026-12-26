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
    public enum Step { Idle, Welcome, Needs, PickWorker, DropWorker, CloseStaff, Serve, Claim, Upgrade, Currencies, Growth, Finished }
    public enum Progress { NotStarted, Running, Completed, Skipped }
    private enum TextArg { None, Need, Building }

    [Serializable]
    private sealed class SaveData
    {
        public int progress;
        public bool moveDone;
    }

    // Kam smie bublina: Below = radšej pod cieľ, Under = iba pod okno, ktoré je skoro cez celú výšku, Beside = iba vedľa tlačidla.
    private enum Place { Auto, Below, Under, Beside }

    private struct Target
    {
        public RectTransform hole;
        public RectTransform point;
        public RectTransform avoid; // bublina to nemá zakryť, hoci to nie je zvýraznené
        public Transform context;
        public string key;
        public TextArg arg;
        public NeedType need;
        public int dot;
        public bool banner;
        public float tapSide; // kam na šírku tlačidla ukazuje prst (-0.5 až 0.5), aby ruka nezakryla nápis ani cenu; 0 = samo
        public Place place;
        public List<RectTransform> pills;
        public bool Card => pills != null;
    }

    [Serializable]
    private struct CurrencyColumn
    {
        public ResourceType type;
        [Tooltip("Nemíňa sa, len rastie: patrí na druhú kartu.")]
        public bool growth;
        public RectTransform root;
        public TMP_Text title;
        public TMP_Text text;
    }

    private const string ResourceName = "FirstPlayTutorial";
    private const float MaxSettleSeconds = 1f;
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

    [Header("Karta s menami")]
    [SerializeField] private RectTransform currencyCard;
    [SerializeField] private TMP_Text currencyTitle;
    [SerializeField] private CurrencyColumn[] currencyColumns;
    [SerializeField] private Button currencyButton;
    [SerializeField] private TMP_Text currencyButtonLabel;
    [SerializeField] private float currencyColumnStep = 336f;
    [SerializeField] private float currencySidePadding = 28f;

    [Header("Vzhľad")]
    [SerializeField] private Color dotCurrent = new Color32(255, 126, 64, 255);
    [SerializeField] private Color dotDone = new Color32(69, 26, 3, 255);
    [SerializeField] private Color dotTodo = new Color32(214, 211, 209, 255);
    [Tooltip("O koľko je zvýraznenie väčšie než cieľ (jednotky plátna).")]
    [SerializeField] private float holePadding = 14f;
    [Tooltip("To isté pre pilulky v hornej lište (vľavo, dole, vpravo, hore). Ich obrázok má priehľadné okraje, dole najväčší, preto je dole záporné.")]
    [SerializeField] private Vector4 pillPadding = new Vector4(2f, -10f, 2f, 10f);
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
    public bool IsActive => !DevDebugManager.DisableTutorial && began && progress == Progress.Running;
    public bool IsBlocking => !DevDebugManager.DisableTutorial && spotlight != null && spotlight.raycastTarget;
    public bool IsSkipConfirmOpen => !DevDebugManager.DisableTutorial && skipConfirm != null && skipConfirm.activeSelf;
    public string SaveKey => "tutorial.v1";

    private Progress progress;
    private Step step = Step.Idle;
    private bool moveDone, began, saveFailed, upgradeSeen, currenciesSeen, growthSeen, shown, settled, covered;
    private float startTimer, waitTimer, claimedAt = -1f, toastUntil, coveredFor, nextCoverage, nextSaveTry;
    private float spotVisibility, handAlpha, bubbleAlpha, skipAlpha, popTime = 1f, hintMissingFor;
    private Vector2 textSize;
    private string bannerKey;
    private int confirmModals;
    private float bannerSince;
    private float placedFor;
    private Rect holeRect, lastTarget, handArea;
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
    private NextWavePanel nextWave;
    private WaveNeedsPanel needsPanel;
    private RectTransform settingsButton;
    private WorkerAssignUI staff;
    private UpgradeModalUI upgrade;
    private RectTransform canvasRect;
    private CanvasGroup handGroup, bubbleGroup, skipGroup;
    private ModalWindow[] modals = Array.Empty<ModalWindow>();
    private NeedCardUI[] needCards = Array.Empty<NeedCardUI>();
    private readonly List<RectTransform> currencyPills = new();
    private readonly List<RectTransform> growthPills = new();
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
        currencyButton.onClick.AddListener(CloseCurrencies);
        currencyCard.gameObject.SetActive(false);
        skipConfirm.SetActive(false);
        ApplyVisuals();
        if (DevDebugManager.DisableTutorial) ForceDisableForDebug();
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

    private void CloseCurrencies()
    {
        if (step == Step.Currencies) currenciesSeen = true;
        else if (step == Step.Growth) growthSeen = true;
    }

    private void Update()
    {
        if (DevDebugManager.DisableTutorial)
        {
            ForceDisableForDebug();
            return;
        }
        if (canvas != null && !canvas.enabled && !(progress == Progress.Completed || progress == Progress.Skipped))
            canvas.enabled = true;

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

    private void ForceDisableForDebug()
    {
        spotVisibility = 0f;
        handAlpha = 0f;
        bubbleAlpha = 0f;
        skipAlpha = 0f;
        toastUntil = 0f;
        if (skipConfirm != null) skipConfirm.SetActive(false);
        if (currencyCard != null) currencyCard.gameObject.SetActive(false);
        if (spotlight != null) spotlight.SetBlocking(false);
        ApplyVisuals();
        if (canvas != null) canvas.enabled = false;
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
        nextWave = FindFirstObjectByType<NextWavePanel>(FindObjectsInactive.Include);
        needsPanel = FindFirstObjectByType<WaveNeedsPanel>(FindObjectsInactive.Include);
        settingsButton = SettingsButton();
        staff = FindFirstObjectByType<WorkerAssignUI>(FindObjectsInactive.Include);
        upgrade = FindFirstObjectByType<UpgradeModalUI>(FindObjectsInactive.Include);
        rushPanel = FindFirstObjectByType<SuddenRushPanel>(FindObjectsInactive.Include);
        needCards = FindObjectsByType<NeedCardUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        currencyPills.Clear();
        growthPills.Clear();
        foreach (var counter in FindObjectsByType<ResourceCounter>(FindObjectsSortMode.None))
            foreach (var column in currencyColumns)
                if (column.type == counter.Type) (column.growth ? growthPills : currencyPills).Add(RectOf(counter));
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
        if (claim == null && Time.unscaledTime >= claimLookupAt)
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
            settled = false;
            placedFor = 0f;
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
                    target = new Target { hole = RectOf(button), point = RectOf(button), avoid = RectOf(nextWave), tapSide = 0.38f, key = "tut_welcome", dot = 1 };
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
                        target = new Target { hole = card, point = card, avoid = RectOf(StaffCard(plannedSource)), context = staff.transform, key = "tut_pick", arg = TextArg.Building, need = plannedSource.Need, dot = 3 };
                        return Step.PickWorker;
                    }
                    if (staffOpen)
                    {
                        var card = WorkerRow(plannedTarget);
                        target = new Target { hole = card, point = card, avoid = RectOf(StaffCard(plannedTarget)), context = staff.transform, key = "tut_drop", arg = TextArg.Building, need = plannedTarget.Need, dot = 3 };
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
                    target = new Target { hole = button, point = button, context = claim.transform, key = "tut_claim", dot = 4, place = Place.Beside, tapSide = -0.2f };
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
                key = canUpgrade ? "tut_upgrade" : "tut_continue", dot = 5, place = Place.Under, tapSide = 0.38f };
            return Step.Upgrade;
        }
        if (upgradeSeen) return ExplainCurrencies(out target);
        if (claimedAt < 0f) claimedAt = Time.unscaledTime;
        return Time.unscaledTime - claimedAt < upgradeGrace ? Step.Idle : ExplainCurrencies(out target);
    }

    private Step ExplainCurrencies(out Target target)
    {
        if (!currenciesSeen && currencyPills.Count > 0)
        {
            target = CardTarget("tut_currencies", currencyPills);
            return Step.Currencies;
        }
        if (!growthSeen && growthPills.Count > 0)
        {
            target = CardTarget("tut_growth", growthPills);
            target.avoid = settingsButton;
            return Step.Growth;
        }
        target = default;
        return Step.Finished;
    }

    private static Target CardTarget(string key, List<RectTransform> pills) =>
        new Target { hole = pills[0], pills = pills, key = key, dot = 6, place = Place.Below };

    private static RectTransform SettingsButton()
    {
        foreach (var button in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                if (button.onClick.GetPersistentMethodName(i) == nameof(ModalWindow.Open) && button.onClick.GetPersistentTarget(i) is ModalWindow window && window.GetComponentInChildren<VolumeSlider>(true) != null)
                    return RectOf(button);
        return null;
    }

    private bool HoleRect(Target target, out Rect rect)
    {
        if (!LocalRect(target.hole, out rect)) return false;
        if (!target.Card) return true;
        foreach (var pill in target.pills)
            if (Visible(pill) && LocalRect(pill, out Rect other))
                rect = Rect.MinMaxRect(Mathf.Min(rect.xMin, other.xMin), Mathf.Min(rect.yMin, other.yMin),
                    Mathf.Max(rect.xMax, other.xMax), Mathf.Max(rect.yMax, other.yMax));
        return true;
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
            !ForeignModalOpen(target.hole) && HoleRect(target, out _);
        if (targetOk && Time.unscaledTime >= nextCoverage)
        {
            nextCoverage = Time.unscaledTime + 0.1f;
            bool reachable = target.Card || Reachable(target.point != null ? target.point : target.hole);
            coveredFor = reachable ? 0f : coveredFor + 0.1f;
            covered = coveredFor >= coveredGrace;
        }
        if (confirm && ActiveModalCount() > confirmModals) { skipConfirm.SetActive(false); confirm = false; }
        bool spot = running && targetOk && !covered && !confirm;
        bool hint = running && !target.banner && !target.Card && !string.IsNullOrEmpty(target.key);
        if (target.key != bannerKey) { bannerKey = target.key; bannerSince = Time.unscaledTime; }
        Transform context = target.hole != null ? target.hole : target.context;
        hintMissingFor = hint && !spot && !confirm && !ForeignModalOpen(context) ? hintMissingFor + dt : 0f;
        bool banner = !string.IsNullOrEmpty(target.key) && !ForeignModalOpen(context) &&
            ((finishing && target.banner) || (running && target.banner && Time.unscaledTime - bannerSince < bannerSeconds) ||
             hintMissingFor > hintFallbackDelay);

        bool settling = false;
        if (spot)
        {
            HoleRect(target, out Rect raw);
            Vector4 pad = target.Card ? pillPadding : Vector4.one * holePadding;
            Rect padded = Rect.MinMaxRect(raw.xMin - pad.x, raw.yMin - pad.y, raw.xMax + pad.z, raw.yMax + pad.w);
            // Okno sa pri otvorení vysúva alebo naskakuje. Zvýraznenie ide s ním, bublina a ruka počkajú, kým sa cieľ zastaví.
            bool firstFrame = placedFor <= 0f, follow = !settled;
            if (!settled && !firstFrame)
                settled = !IntroPlaying(target.hole) && (Same(raw, lastTarget) || placedFor > MaxSettleSeconds);
            settling = !settled;
            placedFor += dt;
            lastTarget = raw;
            if (spotVisibility <= 0.01f || (follow && !firstFrame)) holeRect = padded;
            else if (!firstFrame)
            {
                float k = 1f - Mathf.Exp(-dt * 16f);
                holeRect = new Rect(Vector2.Lerp(holeRect.position, padded.position, k), Vector2.Lerp(holeRect.size, padded.size, k));
            }
            spotlight.SetHole(holeRect, holeRadius);
        }

        bool guide = spot && !settling;
        SetText(guide || banner ? target.key : null, target.arg, target.need, target.Card);
        spotVisibility = Mathf.MoveTowards(spotVisibility, spot ? 1f : 0f, dt / 0.22f);
        handAlpha = Mathf.MoveTowards(handAlpha, guide && target.point != null && !confirm ? 1f : 0f, dt / 0.18f);
        bubbleAlpha = Mathf.MoveTowards(bubbleAlpha, (guide || banner) && shownText != null && !confirm ? 1f : 0f, dt / 0.18f);
        skipAlpha = Mathf.MoveTowards(skipAlpha, running && !confirm ? 1f : 0f, dt / 0.2f);
        popTime += dt;

        if (guide && target.point != null && LocalRect(target.point, out Rect pointRect)) PlaceHand(pointRect, target);
        if (shownText != null)
        {
            if (banner) PlaceBanner(target.dot);
            else if (guide) PlaceBubble(target);
        }
        spotlight.SetBlocking(spot && spotVisibility > 0.05f && !confirm);
        ApplyVisuals();
    }

    private static bool Same(Rect a, Rect b) =>
        (a.min - b.min).sqrMagnitude < 0.25f && (a.max - b.max).sqrMagnitude < 0.25f;

    private static bool IntroPlaying(Transform target)
    {
        var intro = target.GetComponentInParent<WindowIntro>();
        return intro != null && intro.Playing;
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

    private void SetText(string key, TextArg arg, NeedType need, bool card)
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
        currencyCard.gameObject.SetActive(card);
        bubbleText.gameObject.SetActive(!card);
        if (card) FillCurrencyCard(text);
        else
        {
            bubbleText.text = text;
            textSize = MeasureText(text);
        }
        popTime = 0f;
        bubbleAlpha = 0f;
    }

    private void FillCurrencyCard(string title)
    {
        bool growth = step == Step.Growth;
        var columns = Array.FindAll(currencyColumns, column => column.growth == growth);
        foreach (var column in currencyColumns) column.root.gameObject.SetActive(column.growth == growth);
        for (int i = 0; i < columns.Length; i++)
        {
            var column = columns[i];
            column.root.anchoredPosition = new Vector2((i - (columns.Length - 1) * 0.5f) * currencyColumnStep, column.root.anchoredPosition.y);
            column.title.text = GameText.Resource(column.type);
            column.text.text = Localize("tut_currency_" + column.type.ToString().ToLowerInvariant());
        }
        currencyCard.sizeDelta = new Vector2(columns.Length * currencyColumnStep + currencySidePadding * 2f, currencyCard.sizeDelta.y);
        currencyTitle.text = title;
        currencyButtonLabel.text = Localize(!growth && growthPills.Count > 0 ? "tut_currencies_next" : "tut_currencies_ok");
    }

    private void PlaceHand(Rect point, Target target)
    {
        float tapSide = target.tapSide;
        Rect safe = SafeRect();
        float sx = tapSide != 0f ? Mathf.Sign(tapSide) : safe.xMax - point.xMax >= point.xMin - safe.xMin ? 1f : -1f;
        // Pod tlačidlom okna býva bublina, tam ruka nesmie: ukazuje zhora.
        float sy = target.place != Place.Under && target.place != Place.Beside && point.yMin - safe.yMin >= handReach + 40f ? -1f : 1f;
        Vector2 dir = new Vector2(-sx, -sy).normalized;
        Vector2 tip = point.center + new Vector2((tapSide != 0f ? tapSide : sx * 0.2f) * point.width, sy * point.height * 0.15f);
        float cycle = Mathf.Repeat(Time.unscaledTime / 1.3f, 1f);
        const float swing = 26f;
        float offset = cycle < 0.3f ? Mathf.Lerp(swing, 0f, Smooth(cycle / 0.3f))
            : cycle < 0.45f ? 0f : Mathf.Lerp(0f, swing, Smooth((cycle - 0.45f) / 0.55f));
        float press = cycle >= 0.3f && cycle < 0.45f ? Mathf.Sin((cycle - 0.3f) / 0.15f * Mathf.PI) : 0f;
        hand.anchoredPosition = tip - dir * offset;
        hand.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
        hand.localScale = new Vector3(sx, 1f, 1f) * (1f - 0.08f * press);

        // Celá dráha ruky, nie jej okamžitá poloha. Inak by bublina preskakovala v rytme ruky.
        Vector2 back = tip - dir * swing, reach = new Vector2(handReach, handReach);
        Vector2 min = Vector2.Min(tip, back) - reach, max = Vector2.Max(tip, back) + reach;
        handArea = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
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
        if (currencyCard.gameObject.activeSelf) return currencyCard.sizeDelta + new Vector2(0f, withDots ? dotsHeight : 0f);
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
        float x = safe.center.x;
        // Na užšej obrazovke by zakryl potreby v paneli vlny, preto ostane vľavo od neho.
        RectTransform needs = RectOf(needsPanel);
        if (needs != null && Visible(needs) && LocalRect(needs, out Rect panel))
            x = Mathf.Max(safe.xMin + 16f + size.x * 0.5f, Mathf.Min(x, panel.xMin - bubbleGap - size.x * 0.5f));
        bubble.anchoredPosition = new Vector2(x, safe.yMax - 150f - size.y * 0.5f);
    }

    private void PlaceBubble(Target target)
    {
        Vector2 size = BubbleSize(target.dot > 0);
        LayoutBubble(size, target.dot);
        Rect safe = SafeRect();
        Rect hole = holeRect;
        Rect handBox = target.point != null && target.place != Place.Under ? handArea : default;
        Rect avoidBox = LocalRect(target.avoid, out Rect avoidRect) ? avoidRect : default;
        Rect skipBox = LocalRect((RectTransform)skipButton.transform, out Rect skipRect) ? skipRect : default;
        float gap = bubbleGap, w = size.x, h = size.y;
        float bestScore = float.MaxValue;
        Vector2 best = hole.center;
        bool lower = target.place == Place.Auto && hole.center.y < safe.center.y;
        // Na tablete sa vedľa tlačidla nezmestí, vtedy ide pod neho.
        bool beside = target.place == Place.Beside && Mathf.Max(hole.xMin - safe.xMin, safe.xMax - hole.xMax) >= w + gap + 16f;
        float edge = target.place == Place.Under ? 8f : 16f;

        void Try(Vector2 pos, float pref)
        {
            Vector2 p = new Vector2(Mathf.Clamp(pos.x, safe.xMin + edge + w * 0.5f, safe.xMax - edge - w * 0.5f),
                Mathf.Clamp(pos.y, safe.yMin + edge + h * 0.5f, safe.yMax - edge - h * 0.5f));
            Rect box = new Rect(p - size * 0.5f, size);
            float score = Overlap(box, hole) * 8f + Overlap(box, handBox) * 4f + Overlap(box, avoidBox) * 4f + Overlap(box, skipBox) * 8f
                + (p - pos).magnitude * 30f + pref * 2000f + (p - hole.center).magnitude;
            if (score < bestScore) { bestScore = score; best = p; }
        }

        for (int i = 0; i < 5 && !beside; i++)
        {
            float x = i switch { 0 => hole.center.x, 1 => hole.xMin + w * 0.5f, 2 => hole.xMax - w * 0.5f, 3 => hole.center.x - w * 0.5f, _ => hole.center.x + w * 0.5f };
            if (target.place != Place.Under) Try(new Vector2(x, hole.yMax + gap + h * 0.5f), lower ? 0f : 2f);
            Try(new Vector2(x, hole.yMin - gap - h * 0.5f), lower ? 2f : 0f);
        }
        for (int i = 0; i < 3 && target.place != Place.Under; i++)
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
        // Cieľ nemusí sám chytať dotyk (sloty pracovníkov v S3), stačí, že ťuk spracuje to isté tlačidlo.
        var handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(target.gameObject);
        foreach (var hit in hits)
        {
            if (hit.gameObject.transform.IsChildOf(transform)) continue;
            return hit.gameObject.transform.IsChildOf(target) ||
                (handler != null && ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit.gameObject) == handler);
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
            "tut_upgrade" => "Upgrade for more guests, or tap Later.",
            "tut_continue" => "All good! Tap to keep playing.",
            "tut_currencies" => "What you can spend",
            "tut_currency_coins" => "Build, upgrade and hire staff",
            "tut_currency_materials" => "Bigger upgrades and VIP requests",
            "tut_currency_gems" => "Hire managers and VIP staff",
            "tut_currency_energy" => "Speed up busy buildings",
            "tut_growth" => "How your resort grows",
            "tut_currency_resortvalue" => "Score for guests and upgrades",
            "tut_currency_reputation" => "From VIP guests, unlocks new areas",
            "tut_currencies_next" => "Next",
            "tut_currencies_ok" => "Got it",
            "tut_done" => "You're all set! Have fun with your resort.",
            "tut_skip" => "Skip",
            "tut_skip_question" => "Skip the tutorial?",
            "tut_skip_yes" => "Skip",
            "tut_skip_no" => "Back",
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
