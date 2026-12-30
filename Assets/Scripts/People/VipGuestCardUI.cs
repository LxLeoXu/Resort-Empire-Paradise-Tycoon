
using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// S6: karta VIP hosťa. Požiadavky sa plnia až na S7, tu sa hráč len rozhoduje.
public class VipGuestCardUI : MonoBehaviour
{
    [Serializable]
    private sealed class RequestRow
    {
        public GameObject root;
        public Image icon;
        public TMP_Text nameText;
        public GameObject bonusTag;
        public TMP_Text materialsText;
        public Image stateIcon;
        public TMP_Text stateText;
    }

    [Serializable]
    private sealed class RewardTag
    {
        public ResourceType resource;
        public GameObject root;
        public TMP_Text amountText;
    }

    private static readonly Color GoodColor = new Color32(0x15, 0x80, 0x3D, 0xFF);
    private static readonly Color RiskyColor = new Color32(0xB9, 0x1C, 0x1C, 0xFF);

    [Header("Card")]
    [SerializeField] private GameObject cardRoot;
    [SerializeField] private S7_VipRequestBoardUI vipRequestBoard;

    [Header("VIP")]
    [SerializeField] private Image portraitImage;
    [SerializeField] private TMP_Text guestNameText;
    [SerializeField] private TMP_Text difficultyText;

    [Header("Requests")]
    [SerializeField] private RequestRow[] requestRows;
    [SerializeField] private NeedIconSet needIcons;
    [SerializeField] private Sprite goodIcon;
    [SerializeField] private Sprite riskyIcon;

    [Header("You can earn")]
    [SerializeField] private RewardTag[] rewardTags;

    [Header("Buttons")]
    [SerializeField] private Button openRequestsButton;
    [SerializeField] private Button maybeLaterButton;
    [SerializeField] private Button declineButton;

    private VipGuestController controller;

    private void Awake()
    {
        if (openRequestsButton != null)
            openRequestsButton.onClick.AddListener(OpenRequests);

        if (maybeLaterButton != null)
            maybeLaterButton.onClick.AddListener(MaybeLater);

        if (declineButton != null)
            declineButton.onClick.AddListener(Decline);
    }

    private void OpenRequests()
    {
        if (controller == null) return;

        if (vipRequestBoard == null)
            vipRequestBoard = FindFirstObjectByType<S7_VipRequestBoardUI>(FindObjectsInactive.Include);

        if (vipRequestBoard != null)
        {
            Hide();
            vipRequestBoard.Show(controller);
        }
        else
        {
            Debug.LogError("VipGuestCardUI: S7_VipRequestBoardUI sa nenašiel v scéne!", this);
        }
    }

    private static VipGuestCardUI shown;
    public static bool IsShowing => shown != null && shown.cardRoot != null && shown.cardRoot.activeInHierarchy;

    public void Show(VipGuestController vipController)
    {
        shown = this;
        if (vipController == null)
            return;

        if (controller != null)
            controller.Changed -= Refresh;

        controller = vipController;
        controller.Changed += Refresh;

        if (cardRoot != null && !cardRoot.activeSelf)
            cardRoot.SetActive(true);

        Refresh();
    }

    public void Hide()
    {
        if (cardRoot != null)
            cardRoot.SetActive(false);
    }

    private void MaybeLater()
    {
        if (controller != null && controller.TryMaybeLater())
            Hide();
    }

    private void Decline()
    {
        if (controller != null && controller.TryDecline())
            Hide();
    }

    private void Refresh()
    {
        if (controller == null || controller.Definition == null)
            return;

        var definition = controller.Definition;

        if (portraitImage != null)
            portraitImage.sprite = definition.portrait;

        if (guestNameText != null)
            guestNameText.text = GameText.Guest(definition.displayName);

        if (difficultyText != null)
            difficultyText.text = GetDifficultyLabel(definition.difficulty);

        for (int i = 0; i < requestRows.Length; i++)
        {
            bool used = definition.requirements != null && i < definition.requirements.Count;
            requestRows[i].root.SetActive(used);

            if (used)
                RefreshRow(requestRows[i], definition.requirements[i]);
        }

        foreach (var tag in rewardTags)
            RefreshReward(tag, definition);
    }

    // Good = potrebná rola (manažér, špecialista alebo Spa) existuje, Risky = chýba.
    private void RefreshRow(RequestRow row, VipRequirement requirement)
    {
        bool good = controller.IsRoleAvailable(requirement);

        row.icon.sprite = needIcons.For(requirement);
        row.nameText.text = GameText.Request(requirement);
        row.bonusTag.SetActive(requirement.bonus);

        int materialCost = controller.Definition.GetEffectiveRequirementMaterials(requirement);
        row.materialsText.text = materialCost.ToString();

        row.stateIcon.sprite = good ? goodIcon : riskyIcon;
        row.stateText.text = good
            ? GameText.Get("vip_service_good", "Good")
            : GameText.Get("vip_service_risky", "Risky");
        row.stateText.color = good ? GoodColor : RiskyColor;
    }

    // Rovnaké čísla ako S8: dolná hranica bez bonusu, horná s bonusom (Perfect Stay).
    private void RefreshReward(RewardTag tag, VipGuestDefinition definition)
    {
        definition.GetRewardRange(tag.resource, out int min, out int max);

        if (tag.resource == ResourceType.Reputation)
        {
            min += controller.ReputationReward;
            max += controller.ReputationReward;
        }

        tag.root.SetActive(max > 0);
        tag.amountText.text = max > min
            ? Number(min) + "-" + Number(max)
            : Number(max);
    }

    // Oddeľovač tisícov ako v hornej lište, nezávisle od jazyka telefónu.
    private static string Number(int value) => value.ToString("N0", CultureInfo.InvariantCulture);

    private static string GetDifficultyLabel(VipDifficulty difficulty) => difficulty switch
    {
        VipDifficulty.Medium => GameText.Get("vip_difficulty_medium", "Medium visit"),
        VipDifficulty.Hard => GameText.Get("vip_difficulty_hard", "Hard visit"),
        _ => GameText.Get("vip_difficulty_easy", "Easy visit")
    };

    private void OnDestroy()
    {
        if (controller != null)
            controller.Changed -= Refresh;
    }
}
