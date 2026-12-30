using UnityEngine;
using UnityEngine.UI;

public class VipGuestHUD : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private VipGuestController controller;
    [SerializeField] private Button vipButton;
    [SerializeField] private VipGuestCardUI vipCard;

    private void Awake()
    {
        vipButton.onClick.AddListener(OpenCard);
    }

    private void OnEnable()
    {
        if (controller == null) return;

        controller.GuestArrived += OnVipArrived;
        controller.VisitRestored += OnVipArrived;
        controller.Changed += Refresh;

        Refresh();
    }

    private void Start()
    {
        Refresh();
    }

    private void OnDisable()
    {
        if (controller == null) return;

        controller.GuestArrived -= OnVipArrived;
        controller.VisitRestored -= OnVipArrived;
        controller.Changed -= Refresh;
    }

    private void OnVipArrived(VipGuestDefinition definition)
    {
        Refresh();
        pendingOpen = true;
    }

    private bool pendingOpen;

    private void Update()
    {
        if (!pendingOpen || controller == null) return;
        if (!controller.IsWaiting || controller.ReadyToFinish) pendingOpen = false;
        else if (controller.CanOpenCard)
        {
            pendingOpen = false;
            vipCard.Show(controller);
        }
    }

    private void OpenCard()
    {
        if (controller != null && controller.CanOpenCard)
        {
            pendingOpen = false;
            vipCard.Show(controller);
        }
    }

    private void Refresh()
    {
        if (vipButton == null || controller == null)
            return;

        vipButton.gameObject.SetActive(controller.IsWaiting);
    }
}