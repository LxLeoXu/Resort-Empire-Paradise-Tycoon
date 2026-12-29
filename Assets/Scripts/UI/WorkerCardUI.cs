using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class WorkerCardUI : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
{
    [Header("Farby okraja (Border)")]
    [SerializeField] private Image borderImage;
    [SerializeField] private Color normalBorderColor = new Color(0.42f, 0.23f, 0.08f, 1f); // Hnedá
    [SerializeField] private Color selectedBorderColor = new Color(0.06f, 0.65f, 0.91f, 1f); // Modrá (Selected)
    [SerializeField] private Color emptyBorderColor = new Color(0.98f, 0.45f, 0.09f, 1f); // Oranžová (Empty)
    [SerializeField] private Color focusBorderColor = new Color(0.13f, 0.77f, 0.37f, 1f); // Zelená (z menu budovy)

    private Image buildingIcon;
    private TMP_Text buildingName;
    private GameObject noManagerBadge;
    private Button hireButton;
    private TMP_Text hireText, gemHireText;
    private Button gemHireButton;
    private GameObject managerBadge;
    private TMP_Text managerBadgeText;
    private Transform workerBadge;
    private Image managerPortrait;
    private TMP_Text managerName, managerNote;

    private readonly List<Image> slotIcons = new();
    private Sprite occupiedSprite;
    private Sprite emptySprite;

    private BuildingService cardBuilding;
    private WorkerAssignUI parentAssignUI;
    private WaveManager waveManager;
    private bool isDragging;
    private bool captured;

    public BuildingService Building => cardBuilding;

    private void Awake() => Capture();

    private void Capture()
    {
        if (captured) return;
        captured = true;

        if (borderImage == null) borderImage = GetComponent<Image>();

        buildingIcon = transform.Find("BuildingIcon")?.GetComponent<Image>();
        buildingName = transform.Find("BuildingName")?.GetComponent<TMP_Text>();
        noManagerBadge = transform.Find("NoManagerBadge")?.gameObject;
        if (noManagerBadge != null)
        {
            hireButton = noManagerBadge.GetComponent<Button>() ?? noManagerBadge.AddComponent<Button>();
            hireButton.targetGraphic = noManagerBadge.GetComponent<Image>();
            var gemBadge = transform.Find("ManagerGemPrice");
            if (gemBadge == null)
            {
                var rect = (RectTransform)noManagerBadge.transform;
                var copy = Instantiate(noManagerBadge, transform);
                copy.name = "ManagerGemPrice";
                gemBadge = copy.transform;
                float height = rect.rect.height;
                rect.sizeDelta -= new Vector2(0f, height * .45f);
                rect.anchoredPosition += Vector2.up * height * .22f;
                var gemRect = (RectTransform)gemBadge;
                gemRect.sizeDelta -= new Vector2(0f, height * .57f);
                gemRect.anchoredPosition -= Vector2.up * height * .29f;
            }
            gemHireButton = gemBadge.GetComponent<Button>();
            gemHireText = gemBadge.GetComponentInChildren<TMP_Text>(true);
            gemHireButton.onClick.AddListener(() =>
            {
                if (cardBuilding != null && cardBuilding.TryHireManager(ResourceType.Gems)) RefreshManager();
            });
            hireButton.onClick.AddListener(HireManager);
            hireText = noManagerBadge.GetComponentInChildren<TMP_Text>(true);
        }
        managerBadge = transform.Find("ManagerBadge")?.gameObject;
        if (managerBadge != null)
            managerBadgeText = managerBadge.GetComponentInChildren<TMP_Text>(true);
        workerBadge = transform.Find("WorkerBadge");
        managerPortrait = transform.Find("ManagerPortrait")?.GetComponent<Image>();
        managerName = transform.Find("ManagerName")?.GetComponent<TMP_Text>();
        managerNote = transform.Find("ManagerNote")?.GetComponent<TMP_Text>();

        if (workerBadge != null)
        {
            foreach (Transform child in workerBadge)
            {
                var img = child.GetComponent<Image>();
                if (img != null) slotIcons.Add(img);
            }
        }

        if (slotIcons.Count > 0 && slotIcons[0] != null) occupiedSprite = slotIcons[0].sprite;
        if (slotIcons.Count > 1 && slotIcons[1] != null) emptySprite = slotIcons[1].sprite;
    }

    public void Bind(BuildingService building, BuildingService selectedSource, WorkerRoster roster, WorkerAssignUI assignUI)
    {
        Capture();
        cardBuilding = building;
        parentAssignUI = assignUI;
        if (building == null || roster == null) return;

        var info = building.GetComponentInChildren<BuildingInfo>(true);
        if (buildingName != null)
            buildingName.text = info != null && !string.IsNullOrEmpty(info.buildingName)
                ? GameText.Building(info.offeredNeed, info.buildingName)
                : building.name.Replace("(Clone)", string.Empty).Trim();

        if (buildingIcon != null && info != null && info.buildingIcon != null)
            buildingIcon.sprite = info.buildingIcon;

        int workers = roster.CountIn(building);
        int maxSlots = Mathf.Max(1, building.MaxWorkers);

        bool isSelected = building == selectedSource;
        bool isEmpty = workers == 0;

        // VIZUÁL OKRAJA:
        // 1. Ak je vybratá -> MODRÁ
        // 2. Ak je prázdna (0 pracovníkov) -> ORANŽOVÁ
        // 3. Ostatné unselected s pracovníkom -> HNEDÁ
        if (borderImage != null)
        {
            borderImage.color = isSelected
                ? selectedBorderColor
                : (isEmpty ? emptyBorderColor : normalBorderColor);
        }

        // Manažér badge
        RefreshManager();

        // Sloty pracovníkov
        if (workerBadge != null && slotIcons.Count > 0)
        {
            var template = slotIcons.Count > 1 && slotIcons[1] != null ? slotIcons[1] : slotIcons[0];
            while (slotIcons.Count < maxSlots && template != null)
                slotIcons.Add(Instantiate(template, workerBadge));

            for (int i = 0; i < slotIcons.Count; i++)
            {
                if (slotIcons[i] == null) continue;
                bool active = i < maxSlots;
                slotIcons[i].gameObject.SetActive(active);
                if (active)
                    slotIcons[i].sprite = (i < workers ? occupiedSprite : emptySprite) ?? slotIcons[i].sprite;
            }
        }
    }

    // Zvýrazní budovu, z ktorej menu sa okno otvorilo
    public void Highlight()
    {
        if (borderImage != null) borderImage.color = focusBorderColor;
    }

    // =====================================================
    // EVENTY PRE DOTYK / PREŤAHOVANIE (DRAG & DROP)
    // =====================================================

    private void HireManager()
    {
        if (cardBuilding != null && cardBuilding.TryHireManager())
            RefreshManager();
    }

    private void RefreshManager()
    {
        var offer = cardBuilding.ManagerOffer;
        bool hired = cardBuilding.HasManager;
        if (managerBadge != null) managerBadge.SetActive(hired);
        if (offer != null)
        {
            if (hireText != null) hireText.text = offer.coinPrice.ToString();
            if (gemHireText != null) gemHireText.text = offer.gemPrice.ToString();
        }
        if (managerPortrait != null)
        {
            managerPortrait.sprite = offer?.portrait;
            managerPortrait.gameObject.SetActive(managerPortrait.sprite != null);
        }
        if (managerName != null)
            managerName.text = offer != null ? GameText.Role(offer.displayName) : GameText.Get("s5_no_manager", "No manager available");
        if (managerNote != null)
            managerNote.text = offer != null
                ? GameText.Get("s3_manager_note", "Manager, \u00d7{0:0.##} speed", offer.speedMultiplier)
                : string.Empty;
        Update();
    }

    private bool IsWaveRunning()
    {
        if (waveManager == null) waveManager = FindFirstObjectByType<WaveManager>();
        return waveManager != null && waveManager.Session != null && waveManager.Session.State == WaveState.Running;
    }

    // Vlna sa môže začať alebo skončiť aj pri otvorenom okne
    private void Update()
    {
        bool showHire = cardBuilding != null && !cardBuilding.HasManager
            && cardBuilding.ManagerOffer != null && !IsWaveRunning();
        if (noManagerBadge != null) noManagerBadge.SetActive(showHire);
        if (gemHireButton != null)
        {
            gemHireButton.gameObject.SetActive(showHire);
            gemHireButton.interactable = cardBuilding != null && cardBuilding.CanHireManagerWith(ResourceType.Gems);
        }
        if (hireButton != null)
            hireButton.interactable = cardBuilding != null && cardBuilding.CanHireManager;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        isDragging = false;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (cardBuilding == null || parentAssignUI == null) return;

        // Ťahať sa dá len z budovy, ktorá má aspoň 1 pracovníka
        int workers = WorkerRoster.Instance != null ? WorkerRoster.Instance.CountIn(cardBuilding) : 0;
        if (workers <= 0) return;

        isDragging = true;
        parentAssignUI.StartDraggingWorker(cardBuilding, occupiedSprite, eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!isDragging || parentAssignUI == null) return;
        parentAssignUI.UpdateDragPosition(eventData);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!isDragging || parentAssignUI == null) return;
        isDragging = false;
        parentAssignUI.EndDraggingWorker(cardBuilding, eventData);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        // Ak to bol drag, neklikáme
        if (isDragging) return;

        if (parentAssignUI != null && cardBuilding != null)
            parentAssignUI.HandleCardClicked(cardBuilding);
    }
}