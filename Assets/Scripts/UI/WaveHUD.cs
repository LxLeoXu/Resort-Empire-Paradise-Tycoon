using TMPro;
using UnityEngine;
using UnityEngine.Localization.Components;

public sealed class WaveHUD : MonoBehaviour
{
    [SerializeField] private WaveManager manager;
    [SerializeField] private UnityEngine.UI.Button startWave;
    [SerializeField] private TMP_Text startLabel;
    [SerializeField] private TMP_Text statusLabel;
    [SerializeField] private LocalizeStringEvent startLocalization;
    [SerializeField] private LocalizeStringEvent statusLocalization;

    private WaveSession session;
    private ClaimRewards claim;

    private void OnEnable()
    {
        // Start runs after all Awake calls, including WaveManager's initialization.
        if (session != null) Bind();
    }

    private void Start()
    {
        if (manager == null || manager.Session == null || startWave == null || startLabel == null || statusLabel == null
            || startLocalization == null || statusLocalization == null)
        {
            Debug.LogError("WaveHUD: Missing wave manager, button or labels.", this);
            enabled = false;
            return;
        }

        session = manager.Session;
        Bind();
    }

    private void Bind()
    {
        session.StateChanged += Refresh;
        claim = ClaimRewards.FindOrdinaryClaim();
        if (claim != null) claim.OnClaimed += RefreshStartButton;
        if (manager.Guests != null) manager.Guests.TripFinished += RefreshStartButton;
        startWave.onClick.AddListener(manager.StartWave);
        Refresh();
    }

    private void OnDisable()
    {
        if (session == null) return;
        session.StateChanged -= Refresh;
        if (claim != null) claim.OnClaimed -= RefreshStartButton;
        if (manager != null && manager.Guests != null) manager.Guests.TripFinished -= RefreshStartButton;
        startWave.onClick.RemoveListener(manager.StartWave);
    }

    private void RefreshStartButton()
    {
        // StartWave can reopen an unpaid result even while the boat is still at the pier.
        bool busy = manager.Guests != null && manager.Guests.enabled && manager.Guests.TripInProgress;
        startWave.interactable = session.CanStartWave && (!busy || (claim != null && claim.HasPendingReward));
    }

    private void Refresh()
    {
        RefreshStartButton();
        startLocalization.StringReference.SetReference("GameTexts", "welcome_guests");
        statusLocalization.StringReference.SetReference("GameTexts", session.State == WaveState.Running
            ? "wave_in_progress" : session.CanStartWave ? "ready_for_guests" : "all_waves_complete");
        startLocalization.RefreshString();
        statusLocalization.RefreshString();
    }
}
