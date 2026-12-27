using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class S7_VipRequestBoardUI : MonoBehaviour
{
    private static readonly Color ColorReadySummary = new Color32(0x15, 0x80, 0x3D, 0xFF);
    private static readonly Color ColorNothingReady = new Color32(0x6B, 0x4A, 0x2E, 0xFF);
    private static readonly Color ColorServeEnabled = new Color32(0x45, 0x1A, 0x03, 0xFF);
    private static readonly Color ColorServeDisabled = new Color32(0x75, 0x61, 0x4F, 0xFF);
    private const float ErrorSeconds = 2.5f;

    [Header("Ovládanie okna")]
    [SerializeField] private Button closeButton;

    [Header("Ľavý panel (dynamické prvky)")]
    [SerializeField] private Image portraitImage;
    [SerializeField] private TMP_Text guestNameText;
    [SerializeField] private GameObject servingReadyIcon;
    [SerializeField] private TMP_Text servingAmountText;
    [Tooltip("Červená hláška pod štítkom (málo materiálu alebo energie). Zmizne sama.")]
    [SerializeField] private TMP_Text errorText;

    [Header("Riadky požiadaviek")]
    [SerializeField] private S7_VIPRowUI[] rows = new S7_VIPRowUI[4];

    [Header("Spodné tlačidlo Serve All")]
    [SerializeField] private Button serveAllButton;
    [SerializeField] private Image serveAllIcon;
    [SerializeField] private TMP_Text serveAllText;

    [Header("Ikony potrieb")]
    [SerializeField] private NeedIconSet needIcons;

    private VipGuestController controller;
    private WorkerRoster subscribedRoster;
    private float errorUntil;

    private void Awake()
    {
        if (closeButton != null)
            closeButton.onClick.AddListener(Close);

        if (serveAllButton != null)
            serveAllButton.onClick.AddListener(OnServeAllClicked);
    }

    private void OnEnable()
    {
        if (ResourceManager.Instance != null)
            ResourceManager.Instance.OnResourceChanged += OnResourceChanged;

        subscribedRoster = WorkerRoster.Instance;
        if (subscribedRoster != null)
            subscribedRoster.SpecialistsChanged += Refresh;
    }

    private void OnDisable()
    {
        if (ResourceManager.Instance != null)
            ResourceManager.Instance.OnResourceChanged -= OnResourceChanged;

        if (subscribedRoster != null)
        {
            subscribedRoster.SpecialistsChanged -= Refresh;
            subscribedRoster = null;
        }
    }

    private void OnDestroy()
    {
        if (controller != null)
        {
            controller.Changed -= Refresh;
            controller.VipCompleted -= OnVipCompleted;
        }
    }

    public void Show(VipGuestController vipController)
    {
        if (vipController == null || vipController.Definition == null)
            return;

        if (controller != null)
        {
            controller.Changed -= Refresh;
            controller.VipCompleted -= OnVipCompleted;
        }

        controller = vipController;
        controller.Changed += Refresh;
        controller.VipCompleted += OnVipCompleted;

        HideError();
        gameObject.SetActive(true);
        Refresh();
    }

    public void Close()
    {
        gameObject.SetActive(false);
    }

    private void Update()
    {
        if (!gameObject.activeSelf || controller == null || controller.Definition == null)
            return;

        var reqs = controller.Definition.requirements;
        for (int i = 0; i < rows.Length && i < reqs.Count; i++)
        {
            if (rows[i] == null) continue;
            var req = reqs[i];
            if (controller.GetRequirementState(req) == VipRequirementState.InProgress)
            {
                rows[i].UpdateProgressOnly(
                    controller.GetRemainingSeconds(req.id),
                    controller.GetTotalDuration(req.id));
            }
        }

        if (errorText.gameObject.activeSelf && Time.unscaledTime >= errorUntil)
            HideError();
    }

    private void OnResourceChanged(ResourceType type, int newAmount)
    {
        if (type == ResourceType.Materials && gameObject.activeSelf)
            Refresh();
    }

    private void OnVipCompleted(int completed, int total, int satisfaction, List<VipReward> rewards)
    {
        Close();
    }

    public void Refresh()
    {
        if (controller == null || controller.Definition == null)
            return;

        var def = controller.Definition;

        if (portraitImage != null && def.portrait != null)
            portraitImage.sprite = def.portrait;

        if (guestNameText != null)
            guestNameText.text = GameText.Guest(def.displayName);

        int playerMaterials = ResourceManager.Instance != null
            ? ResourceManager.Instance.GetResource(ResourceType.Materials)
            : 0;

        int readyCount = 0;
        var reqs = def.requirements;

        for (int i = 0; i < rows.Length; i++)
        {
            if (rows[i] == null) continue;

            if (reqs == null || i >= reqs.Count)
            {
                rows[i].gameObject.SetActive(false);
                continue;
            }

            var req = reqs[i];
            var state = controller.GetRequirementState(req);
            if (state == VipRequirementState.Ready) readyCount++;

            bool isRoleMissing = !controller.IsRoleAvailable(req);
            int starCap = controller.GetRequirementStarCap(req);

            rows[i].SetSpeedUpHandler(HandleSpeedUpClicked);
            rows[i].SetSpeedUpAvailable(!controller.WasSpeedUpUsed(req.id));

            rows[i].Bind(
                req,
                state,
                needIcons.For(req),
                playerMaterials,
                controller.GetRemainingSeconds(req.id),
                controller.GetTotalDuration(req.id),
                isRoleMissing,
                starCap,
                HandleFixClicked,
                def.GetEffectiveRequirementMaterials(req));
        }

        UpdateSummaryText(readyCount);
        UpdateServeAllButton(readyCount > 0);
    }

    private void HandleFixClicked(VipRequirement req)
    {
        if (controller == null || req == null) return;

        int have = ResourceManager.Instance != null
            ? ResourceManager.Instance.GetResource(ResourceType.Materials)
            : 0;

        int cost = controller.Definition != null
            ? controller.Definition.GetEffectiveRequirementMaterials(req)
            : req.materials;

        if (have < cost)
        {
            ShowError(GameText.Get("vip_not_enough_materials", "Need {1} materials,\nyou have {0}", have, cost));
            return;
        }

        if (!controller.TryFulfillRequirement(req.id))
            Debug.LogWarning($"S7: Fix zlyhal: {controller.LastError}");
    }

    private void HandleSpeedUpClicked(VipRequirement req)
    {
        if (controller == null || req == null) return;

        VipSpeedUpResult result = controller.TrySpeedUp(req.id);

        if (result == VipSpeedUpResult.NotEnoughEnergy)
        {
            ShowError(GameText.Get("vip_energy_hint", "Not enough energy. Energy is earned from waves."));
        }
        else if (result == VipSpeedUpResult.Failed)
        {
            Debug.LogWarning($"S7: Speed Up zlyhal: {controller.LastError}");
        }
    }

    private void ShowError(string message)
    {
        errorText.text = message;
        errorUntil = Time.unscaledTime + ErrorSeconds;
        errorText.gameObject.SetActive(true);
    }

    private void HideError()
    {
        errorText.gameObject.SetActive(false);
    }

    private void OnServeAllClicked()
    {
        if (controller == null) return;
        controller.StartServeAll();
    }

    private void UpdateSummaryText(int readyCount)
    {
        servingReadyIcon.SetActive(readyCount > 0);
        servingAmountText.text = GameText.Get("vip_ready_to_serve", "{0} ready to serve", readyCount);
        servingAmountText.color = readyCount > 0 ? ColorReadySummary : ColorNothingReady;
    }

    private void UpdateServeAllButton(bool canServe)
    {
        serveAllButton.interactable = canServe;
        serveAllText.color = canServe ? ColorServeEnabled : ColorServeDisabled;
        serveAllIcon.color = new Color(1f, 1f, 1f, canServe ? 1f : 0.55f);
    }
}
