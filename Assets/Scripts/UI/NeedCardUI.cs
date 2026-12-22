using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(LayoutElement))]
public class NeedCardUI : MonoBehaviour
{
    [Header("Identifikácia")]
    public NeedType needType;

    [Header("UI Prvky")]
    [SerializeField] private Image iconImage;
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI countText;
    [SerializeField] private Slider progressSlider;
    [SerializeField] private Image workerIndicator;

    [Header("Prémiová potreba (SCRUM-549)")]
    [Tooltip("Objekt s označením Premium (tag/ikona + text). Ukáže sa len pri Ocean View. Vypnutý ho nechaj v prefabe.")]
    [SerializeField] private GameObject premiumBadge;

    [Header("Varovanie (Bottleneck)")]
    [SerializeField] private GameObject warningBox;
    [SerializeField] private Image warningIcon;
    [SerializeField] private TextMeshProUGUI warningText;
    [SerializeField] private Sprite waitingSprite;
    [SerializeField] private Sprite noWorkerSprite;
    [SerializeField] private Sprite fullSprite;

    [Header("Dobieha (RECOVERING)")]
    [Tooltip("Rodičovský objekt RECOVERING boxu (ikona + text). Vypnutý, kým budova nedobieha.")]
    [SerializeField] private GameObject recoveringBox;
    [SerializeField] private Image recoveringIcon;
    [SerializeField] private TextMeshProUGUI recoveringText;
    [SerializeField] private Sprite recoveringSprite;
    [SerializeField] private Sprite satisfiedSprite;

    [Header("Dynamická výška karty")]
    [SerializeField] private float normalHeight = 120f;
    [SerializeField] private float warningHeight = 206f;
    [Tooltip("Satisfied a RECOVERING: riadok bez tlačidla, päť kariet sa tak zmestí naraz.")]
    [SerializeField] private float infoHeight = 176f;

    [Header("Speed Up")]
    [Tooltip("Tlačidlo Speed Up ⚡3. Ukáže sa len pri preťaženej budove, ktorá ešte nemala zrýchlenie v tejto vlne.")]
    [SerializeField] private Button speedUpButton;
    [SerializeField] private TextMeshProUGUI speedUpCostText;
    [Tooltip("Hláška pri < 3 energiách, na chvíľu nahradí text varovania.")]
    [SerializeField] private TextMeshProUGUI speedUpHint;
    [SerializeField] private string speedUpHintMessage = "Not enough energy.";
    [SerializeField] private float speedUpHintSeconds = 2.5f;

    [Header("Bežiace zrýchlenie")]
    [SerializeField] private NeedCardBoost boost;
    [Tooltip("Ikona riadku, keď budova beží zrýchlene a nič iné ju netrápi.")]
    [SerializeField] private Sprite boostedSprite;

    private static readonly Color NormalColor = new Color32(69, 26, 3, 255);
    private static readonly Color ProblemColor = new Color32(185, 28, 28, 255);
    private static readonly Color FullColor = new Color32(107, 74, 46, 255);
    private static readonly Color RecoveringColor = new Color32(180, 83, 9, 255);
    private static readonly Color SatisfiedColor = new Color32(21, 128, 61, 255);
    private static readonly Color BoostedColor = new Color32(3, 105, 161, 255);
    private static readonly Color ProblemCardColor = new Color32(255, 226, 222, 255);
    private static readonly Color BoostedCardColor = new Color32(214, 242, 253, 255);

    private Button cardButton;
    private Image cardImage;
    private LayoutElement layoutElement;
    private BuildingService service;
    private NeedCardStatus status;
    private string buildingName = string.Empty;
    private bool warning;
    private bool boosted;
    private float hintUntil;

    private void Awake()
    {
        if (titleText != null) titleText.text = GameText.Need(needType);
        cardImage = GetComponent<Image>();
        cardButton = GetComponent<Button>();
        if (cardButton != null)
        {
            cardButton.onClick.AddListener(OnCardClicked);
        }

        layoutElement = GetComponent<LayoutElement>();
        SetCardHeight(normalHeight);

        if (recoveringBox != null)
            recoveringBox.SetActive(false);

        if (speedUpButton != null)
        {
            speedUpButton.onClick.AddListener(OnSpeedUpClicked);
            speedUpButton.gameObject.SetActive(false);
        }
        if (speedUpCostText != null)
            speedUpCostText.text = BuildingService.BoostEnergyCost.ToString();
        if (speedUpHint != null)
        {
            speedUpHint.text = GameText.Get("s2_energy_hint", speedUpHintMessage);
            speedUpHint.gameObject.SetActive(false);
        }

        RefreshPremiumBadge();
    }

    private void Update()
    {
        RefreshBoost();

        if (speedUpButton != null)
        {
            BuildingService s = warning ? FindService() : null;
            bool show = s != null && s.CanBoost;
            if (speedUpButton.gameObject.activeSelf != show) speedUpButton.gameObject.SetActive(show);
        }
        if (speedUpHint != null)
        {
            bool showHint = Time.unscaledTime < hintUntil;
            if (speedUpHint.gameObject.activeSelf != showHint) speedUpHint.gameObject.SetActive(showHint);
            if (warningText != null) warningText.enabled = !showHint;
        }
    }

    public void SetBuilding(BuildingService building) => service = building;

    private void RefreshBoost()
    {
        bool running = service != null && service.IsBoosted;
        if (running != boosted)
        {
            boosted = running;
            Refresh();
        }
        if (boost == null) return;

        // Dlhý text vľavo (dobieha) nechá odznaku miesto len na sekundy.
        var row = (warning ? warningBox : recoveringBox).transform as RectTransform;
        boost.Refresh(boosted ? service : null, status == NeedCardStatus.Recovering, row.anchoredPosition.y, Time.deltaTime);
    }

    private BuildingService FindService()
    {
        if (service != null) return service;
        foreach (BuildingService s in FindObjectsByType<BuildingService>(FindObjectsSortMode.None))
        {
            if (s.Need != needType) continue;
            service = s;
            break;
        }
        return service;
    }

    private void OnSpeedUpClicked()
    {
        BuildingService s = FindService();
        if (s == null || !s.CanBoost) return;

        ResourceManager resources = ResourceManager.Instance;
        if (resources == null || !resources.HasEnough(ResourceType.Energy, BuildingService.BoostEnergyCost))
        {
            hintUntil = Time.unscaledTime + speedUpHintSeconds;   // tap costs nothing, just explains where energy comes from
            return;
        }
        s.TryBoost();
    }

    public void Setup(NeedType type, string displayName, Sprite icon)
    {
        needType = type;
        service = null;
        if (titleText != null) titleText.text = GameText.Need(type);
        if (iconImage != null && icon != null) iconImage.sprite = icon;

        RefreshPremiumBadge();

        ShowStatus(NeedCardStatus.Ok, string.Empty);
        UpdateProgress(0, 0);
        SetWorkerPresent(false);
    }

    // Ocean View je prémiová potreba (vyššia váha v spokojnosti vlny).
    private void RefreshPremiumBadge()
    {
        if (premiumBadge != null)
            premiumBadge.SetActive(needType == NeedType.OceanView);
    }

    public void UpdateProgress(int served, int total)
    {
        if (countText != null)
        {
            countText.text = $"{served}/{total}";
        }

        if (progressSlider != null)
        {
            progressSlider.maxValue = total > 0 ? total : 1;
            progressSlider.value = served;
        }
    }

    public void ShowStatus(NeedCardStatus status, string buildingName)
    {
        this.status = status;
        this.buildingName = buildingName;
        Refresh();
    }

    private void Refresh()
    {
        bool full = status == NeedCardStatus.Full;
        bool satisfied = status == NeedCardStatus.Satisfied;
        bool recovering = status == NeedCardStatus.Recovering;
        bool onlyBoosted = boosted && status == NeedCardStatus.Ok;
        bool info = recovering || satisfied || onlyBoosted;
        warning = full || status == NeedCardStatus.NoWorker || status == NeedCardStatus.Bottleneck;
        Color color = onlyBoosted ? BoostedColor : status switch
        {
            NeedCardStatus.Full => FullColor,
            NeedCardStatus.Satisfied => SatisfiedColor,
            NeedCardStatus.Recovering => RecoveringColor,
            NeedCardStatus.Ok => NormalColor,
            _ => ProblemColor
        };
        if (warningBox != null) warningBox.SetActive(warning);
        if (recoveringBox != null) recoveringBox.SetActive(info);
        if (warningIcon != null)
            warningIcon.sprite = full ? fullSprite : status == NeedCardStatus.NoWorker ? noWorkerSprite : waitingSprite;
        if (recoveringIcon != null)
            recoveringIcon.sprite = onlyBoosted ? boostedSprite : satisfied ? satisfiedSprite : recoveringSprite;
        if (cardImage != null)
            cardImage.color = boosted ? BoostedCardColor : warning && !full ? ProblemCardColor : Color.white;
        if (countText != null) countText.color = satisfied ? SatisfiedColor : NormalColor;

        if (warning && warningText != null)
        {
            warningText.color = color;
            warningText.text = status switch
            {
                NeedCardStatus.Full => GameText.Get("s2_full", "Full - upgrade later"),
                NeedCardStatus.NoWorker => GameText.Get("s2_no_worker", "Assign a worker"),
                _ => GameText.Get("s2_waiting_too_long", "Waiting too long")
            };
        }
        if (info && recoveringText != null)
        {
            recoveringText.color = color;
            recoveringText.text = onlyBoosted ? GameText.Get("s2_boost_active", "Working faster")
                : satisfied ? GameText.Get("s2_satisfied", "Satisfied")
                : GameText.Get("s2_catching_up", "{0} is catching up", buildingName);
        }
        SetCardHeight(warning ? warningHeight : info ? infoHeight : normalHeight);
    }

    private void SetCardHeight(float height)
    {
        if (layoutElement != null)
        {
            layoutElement.preferredHeight = height;
            layoutElement.minHeight = height;
        }
    }

    public void SetWorkerPresent(bool hasWorker)
    {
        if (workerIndicator != null)
            workerIndicator.gameObject.SetActive(hasWorker);
    }

    private void OnCardClicked()
    {
        WorkerAssignUI ui = FindFirstObjectByType<WorkerAssignUI>(FindObjectsInactive.Include);
        if (ui != null)
            ui.OpenForNeed(needType);
        else
            Debug.LogError("Nepodarilo sa nájsť WorkerAssignUI (S3) v scéne!");
    }
}