using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class VipGuestCardUI : MonoBehaviour
{
    [Header("Card")]
    [SerializeField] private GameObject cardRoot;
    [SerializeField] private GameObject requestsRoot;

    [Header("VIP")]
    [SerializeField] private Image portraitImage;
    [SerializeField] private TMP_Text guestNameText;
    [SerializeField] private TMP_Text requestSummaryText;
    [SerializeField] private S7_VipRequestBoardUI vipRequestBoard;

    [Header("S6 Obtiažnosť a odmena")]
    [Tooltip("Napr. 'Difficulty: Medium'.")]
    [SerializeField] private TMP_Text difficultyText;
    [Tooltip("Rozsah odmeny v minciach, napr. '2 000 - 3 000 Coins'. Horná hranica = Perfect Stay.")]
    [SerializeField] private TMP_Text rewardRangeText;

    [Header("S6 Pripravenosť služieb (Good / Risky)")]
    [Tooltip("Jeden text na požiadavku, v rovnakom poradí ako Requirement Texts. Ak ostane prázdne, stav sa pripíše za text požiadavky.")]
    [SerializeField] private TMP_Text[] readinessTexts;
    [SerializeField] private Color goodColor = new Color(0.4f, 1f, 0.4f);
    [SerializeField] private Color riskyColor = new Color(1f, 0.55f, 0.25f);

    [Header("Requirements")]
    [SerializeField] private TMP_Text[] requirementTexts;
    [SerializeField] private Button[] requirementButtons;

    [Header("Buttons")]
    [SerializeField] private Button openRequestsButton;
    [SerializeField] private Button maybeLaterButton;
    [SerializeField] private Button declineButton;
    [SerializeField] private Button closeRequestsButton;
    [SerializeField] private Button acceptButton;

    private VipGuestController controller;

    private void Awake()
    {
        if (maybeLaterButton != null)
            maybeLaterButton.onClick.AddListener(MaybeLater);

        if (declineButton != null)
            declineButton.onClick.AddListener(Decline);

        if (closeRequestsButton != null)
            closeRequestsButton.onClick.AddListener(CloseRequests);

        if (acceptButton != null)
            acceptButton.onClick.AddListener(Accept);

        if (requirementButtons != null)
        {
            for (int i = 0; i < requirementButtons.Length; i++)
            {
                int index = i;

                if (requirementButtons[i] != null)
                {
                    requirementButtons[i].onClick.AddListener(
                        () => FulfillRequirement(index));
                }
            }
        }

        if (openRequestsButton != null)
        {
            openRequestsButton.interactable = true;
            openRequestsButton.onClick.AddListener(OpenRequests);
        }

        if (requestsRoot != null)
            requestsRoot.SetActive(false);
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

    public void Show(VipGuestController vipController)
    {
        if (vipController == null)
            return;

        if (controller != null)
            controller.Changed -= Refresh;

        controller = vipController;
        controller.Changed += Refresh;

        if (cardRoot != null && !cardRoot.activeSelf)
            cardRoot.SetActive(true);

        if (requestsRoot != null)
            requestsRoot.SetActive(false);

        Refresh();
    }

    public void Hide()
    {
        if (requestsRoot != null)
            requestsRoot.SetActive(false);

        if (cardRoot != null)
            cardRoot.SetActive(false);
    }

    private void CloseRequests()
    {
        if (requestsRoot != null)
            requestsRoot.SetActive(false);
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

    private void Accept()
    {
        if (controller != null && controller.TryAccept())
            Hide();
        else
            Refresh();
    }

    private void FulfillRequirement(int index)
    {
        if (controller == null ||
            controller.Definition == null ||
            index < 0 ||
            index >= controller.Definition.requirements.Count)
            return;

        string requirementId =
            controller.Definition.requirements[index].id;

        if (!controller.TryFulfillRequirement(requirementId))
        {
            Debug.LogWarning(
                "VIP requirement could not be fulfilled: " +
                controller.LastError);
        }

        Refresh();
    }

    private void Refresh()
    {
        if (controller == null ||
            controller.Definition == null)
            return;

        var definition = controller.Definition;
        var visit = controller.CurrentVisit;

        if (definition.requirements == null ||
            visit.fulfilled == null)
            return;

        if (portraitImage != null)
            portraitImage.sprite = definition.portrait;

        if (guestNameText != null)
            guestNameText.text = GameText.Guest(definition.displayName);

        if (difficultyText != null)
            difficultyText.text = "Difficulty: " + GetDifficultyLabel(definition.difficulty);

        if (rewardRangeText != null)
            rewardRangeText.text = FormatCoinRange(definition);

        bool allRequiredFulfilled =
            definition.requirements
                .Where(r => !r.bonus)
                .All(r => visit.fulfilled.Contains(r.id));

        if (requestSummaryText != null)
        {
            int completed = definition.requirements.Count(
                r => visit.fulfilled.Contains(r.id));

            requestSummaryText.text = GameText.Get("vip_requests_progress", "REQUESTS {0}/{1}",
                completed, definition.requirements.Count);
        }

        if (requirementTexts != null)
        {
            for (int i = 0; i < requirementTexts.Length; i++)
            {
                if (requirementTexts[i] == null)
                    continue;

                if (i >= definition.requirements.Count)
                {
                    requirementTexts[i].gameObject.SetActive(false);
                    continue;
                }

                var requirement = definition.requirements[i];

                bool fulfilled =
                    visit.fulfilled.Contains(requirement.id);

                requirementTexts[i].gameObject.SetActive(true);

                string text = GameText.Get(
                    fulfilled ? "vip_request_cost_completed" : "vip_request_cost",
                    fulfilled ? "{0} - {1} Materials - COMPLETED" : "{0} - {1} Materials",
                    GameText.Request(requirement), requirement.materials);

                // Bez samostatného textu pripravenosti ju pripíšeme za požiadavku.
                if (!HasReadinessText(i))
                {
                    text += " - " + (controller.IsRoleAvailable(requirement)
                        ? "Good"
                        : "Risky");
                }

                requirementTexts[i].text = text;
            }
        }

        RefreshReadiness(definition);

        if (requirementButtons != null)
        {
            for (int i = 0; i < requirementButtons.Length; i++)
            {
                if (requirementButtons[i] == null)
                    continue;

                if (i >= definition.requirements.Count)
                {
                    requirementButtons[i].gameObject.SetActive(false);
                    continue;
                }

                var requirement = definition.requirements[i];

                bool fulfilled =
                    visit.fulfilled.Contains(requirement.id);

                requirementButtons[i].gameObject.SetActive(true);

                requirementButtons[i].interactable =
                    controller.IsWaiting &&
                    !fulfilled &&
                    ResourceManager.Instance != null &&
                    ResourceManager.Instance.HasEnough(
                        ResourceType.Materials,
                        requirement.materials);
            }
        }

        if (acceptButton != null)
        {
            acceptButton.interactable =
                controller.IsWaiting &&
                allRequiredFulfilled;
        }
    }

    // Good = potrebná rola (manažér, špecialista alebo Spa) existuje, Risky = chýba.
    private void RefreshReadiness(VipGuestDefinition definition)
    {
        if (readinessTexts == null)
            return;

        for (int i = 0; i < readinessTexts.Length; i++)
        {
            if (readinessTexts[i] == null)
                continue;

            if (i >= definition.requirements.Count)
            {
                readinessTexts[i].gameObject.SetActive(false);
                continue;
            }

            bool good = controller.IsRoleAvailable(definition.requirements[i]);

            readinessTexts[i].gameObject.SetActive(true);
            readinessTexts[i].text = good ? "Good" : "Risky";
            readinessTexts[i].color = good ? goodColor : riskyColor;
        }
    }

    private bool HasReadinessText(int index)
    {
        return readinessTexts != null &&
               index < readinessTexts.Length &&
               readinessTexts[index] != null;
    }

    private static string GetDifficultyLabel(VipDifficulty difficulty)
    {
        switch (difficulty)
        {
            case VipDifficulty.Medium: return "Medium";
            case VipDifficulty.Hard: return "Hard";
            default: return "Easy";
        }
    }

    // Rovnaké čísla ako S8: dolná hranica bez bonusu, horná s bonusom (Perfect Stay).
    private static string FormatCoinRange(VipGuestDefinition definition)
    {
        definition.GetRewardRange(ResourceType.Coins, out int min, out int max);

        if (max <= min)
            return min.ToString("N0");

        return min.ToString("N0") + " - " + max.ToString("N0");
    }

    private void OnDestroy()
    {
        if (controller != null)
            controller.Changed -= Refresh;
    }
}
