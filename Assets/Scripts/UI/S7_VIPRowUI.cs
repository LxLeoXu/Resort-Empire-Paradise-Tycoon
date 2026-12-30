
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// S7: jeden riadok požiadavky. Vľavo čo a kde, v strede stav, vpravo jediná akcia.
public class S7_VIPRowUI : MonoBehaviour
{
    private static readonly Color ColorText = new Color32(0x45, 0x1A, 0x03, 0xFF);
    private static readonly Color ColorMissing = new Color32(0xB9, 0x1C, 0x1C, 0xFF);
    private static readonly Color ColorReady = new Color32(0x15, 0x80, 0x3D, 0xFF);
    private static readonly Color ColorDone = new Color32(0x6B, 0x4A, 0x2E, 0xFF);
    private const float DoneAlpha = 0.7f;

    [Header("Požiadavka")]
    [SerializeField] private CanvasGroup leftContentCanvasGroup;
    [SerializeField] private Image mainIcon;
    [SerializeField] private TMP_Text requestNameText;
    [SerializeField] private TMP_Text locationNameText;
    [SerializeField] private GameObject bonusBadge;

    [Header("Strop hviezd, keď chýba rola")]
    [SerializeField] private GameObject missingRequirementRoot;
    [SerializeField] private TMP_Text roleCapText;

    [Header("Stav (okrem prebiehajúceho)")]
    [SerializeField] private GameObject stateRoot;
    [SerializeField] private Image stateIcon;
    [SerializeField] private TMP_Text stateText;
    [SerializeField] private Sprite statusMissing;
    [SerializeField] private Sprite statusReady;
    [SerializeField] private Sprite statusCompleted;

    [Header("Prebieha: čas a priebeh")]
    [SerializeField] private GameObject progressRoot;
    [SerializeField] private Slider progressSlider;
    [SerializeField] private TMP_Text timerText;

    [Header("Akcie")]
    [SerializeField] private Button fixButton;
    [SerializeField] private TMP_Text fixAmountText;
    [Tooltip("Len kým požiadavka prebieha, raz na požiadavku.")]
    [SerializeField] private Button speedUpButton;
    [SerializeField] private TMP_Text speedUpCostText;

    private VipRequirement currentReq;
    private Action<VipRequirement> onFixClicked;
    private Action<VipRequirement> onSpeedUpClicked;
    private bool speedUpAvailable = true;

    private void Awake()
    {
        fixButton.onClick.AddListener(() => onFixClicked?.Invoke(currentReq));
        speedUpButton.onClick.AddListener(() => onSpeedUpClicked?.Invoke(currentReq));
        speedUpCostText.text = VipGuestController.SpeedUpEnergyCost.ToString();
    }

    public void SetSpeedUpHandler(Action<VipRequirement> handler)
    {
        onSpeedUpClicked = handler;
    }

    public void SetSpeedUpAvailable(bool available)
    {
        speedUpAvailable = available;
    }

    public void Bind(
        VipRequirement req,
        VipRequirementState state,
        Sprite needIconSprite,
        int playerMaterials,
        float remainingSec,
        float totalDurationSec,
        bool isRoleMissing,
        int starCap,
        Action<VipRequirement> fixCallback,
        int materialCost = -1)
    {
        currentReq = req;
        onFixClicked = fixCallback;

        if (req == null)
        {
            gameObject.SetActive(false);
            return;
        }

        gameObject.SetActive(true);

        mainIcon.sprite = needIconSprite;
        requestNameText.text = GameText.Request(req);
        locationNameText.text = string.IsNullOrWhiteSpace(req.locationName)
            ? GetDefaultLocationName(req.needType)
            : GameText.Area(req.locationName);
        bonusBadge.SetActive(req.bonus);

        bool showCap = isRoleMissing && req.requiredRole != VipRequiredRole.None && starCap < 5;
        missingRequirementRoot.SetActive(showCap);

        if (showCap)
        {
            string roleName = GameText.Role(WorkerRoster.GetRoleDisplayName(req.requiredRole));
            roleCapText.text = GameText.Get("vip_role_cap_no_star", "No {1}, max {0}", starCap, roleName);
        }

        bool inProgress = state == VipRequirementState.InProgress;
        bool missing = state == VipRequirementState.Missing;

        leftContentCanvasGroup.alpha = state == VipRequirementState.Completed ? DoneAlpha : 1f;
        stateRoot.SetActive(!inProgress);
        progressRoot.SetActive(inProgress);
        fixButton.gameObject.SetActive(missing);

        switch (state)
        {
            case VipRequirementState.Missing:
                SetState(statusMissing, GameText.Get("vip_state_missing", "Missing"), ColorMissing);
                break;

            case VipRequirementState.Ready:
                SetState(statusReady, GameText.Get("vip_state_ready", "Ready"), ColorReady);
                break;

            case VipRequirementState.Completed:
                SetState(statusCompleted, GameText.Get("vip_state_completed", "COMPLETED"), ColorDone);
                break;
        }

        if (missing)
        {
            int cost = materialCost >= 0 ? materialCost : req.materials;
            bool enough = playerMaterials >= cost;
            fixAmountText.text = enough ? $"{cost}" : $"{playerMaterials}/{cost}";
            fixAmountText.color = enough ? ColorText : ColorMissing;
        }

        if (inProgress)
            UpdateProgressOnly(remainingSec, totalDurationSec);
        else
            speedUpButton.gameObject.SetActive(false);
    }

    public void UpdateProgressOnly(float remainingSec, float totalDurationSec)
    {
        float progress = Mathf.Clamp01(1f - remainingSec / Mathf.Max(0.1f, totalDurationSec));
        progressSlider.value = progress;
        progressSlider.fillRect.gameObject.SetActive(progress > 0.01f);

        int totalSec = Mathf.CeilToInt(Mathf.Max(0f, remainingSec));
        timerText.text = $"{totalSec / 60}:{totalSec % 60:00}";

        speedUpButton.gameObject.SetActive(
            speedUpAvailable && remainingSec > VipGuestController.MinSpeedUpRemainingSeconds);
    }

    private void SetState(Sprite icon, string label, Color color)
    {
        stateIcon.sprite = icon;
        stateText.text = label;
        stateText.color = color;
    }

    private static string GetDefaultLocationName(NeedType type) => type switch
    {
        NeedType.OceanView => GameText.Get("building_bungalow", "Bungalow"),
        NeedType.None => GameText.Get("common_resort", "Resort"),
        _ => GameText.Building(type)
    };
}
