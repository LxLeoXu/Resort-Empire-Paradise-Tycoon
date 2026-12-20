using UnityEngine;

public class WaveS4Connector : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private WaveManager waveManager;
    [SerializeField] private S4FigmaResultsUI resultsUI;

    [Header("Wave Feedback")]
[SerializeField, Min(0f)]
private float queueDelayThresholdSeconds = 8f;

    [Header("Temporary Testing Only")]
    [SerializeField] private bool useTestSatisfaction = false;

    [SerializeField, Range(0, 100)]
    private int testSatisfaction = 88;

    private WaveSession session;
    private SatisfactionTracker satisfactionTracker;
    private int? completedWaveId;
    private int? actualSatisfaction;

    private bool resultsDisplayed;
    public float QueueDelayThresholdSeconds => queueDelayThresholdSeconds;

    private void Start()
    {
        if (waveManager == null || resultsUI == null)
        {
            Debug.LogError(
                "WaveS4Connector: Missing references!", this);
            enabled = false;
            return;
        }

        session = waveManager.Session;

        if (session == null)
        {
            Debug.LogError(
                "WaveS4Connector: WaveSession is missing!", this);
            enabled = false;
            return;
        }

        session.WaveStarted += OnWaveStarted;
        satisfactionTracker = FindFirstObjectByType<SatisfactionTracker>();
        session.StateRestored += OnWaveRestored;
        waveManager.OnWaveEnded.AddListener(OnWaveEnded);
    }

    private void OnWaveStarted(int waveId)
    {
        completedWaveId = null;
        actualSatisfaction = null;
        resultsDisplayed = false;
        if (waveManager.UseTestWave) resultsUI.BeginTestWave(waveId);
    }

    // Zavola buduci system spokojnosti.
    public void SetSatisfactionPercent(int percent)
    {
        actualSatisfaction = Mathf.Clamp(percent, 0, 100);

        TryShowResults();
    }

    private void OnWaveEnded(int waveId)
    {
        completedWaveId = waveId;
        if (!actualSatisfaction.HasValue && !useTestSatisfaction && satisfactionTracker != null)
            actualSatisfaction = Mathf.RoundToInt(satisfactionTracker.LiveSatisfactionPercent);

        Debug.Log("Wave ended: " + waveId);

        TryShowResults();
    }

    private void OnWaveRestored()
    {
        actualSatisfaction = null;
        resultsDisplayed = false;
        if (session.State == WaveState.Result)
            ShowUnclaimedResult();
    }

    // Also handles saves made after the boat left but before S4 prepared the reward.
    public bool ShowUnclaimedResult()
    {
        if (session == null || session.State != WaveState.Result || resultsUI == null ||
            resultsUI.HasClaimedWave(session.WaveNumber)) return false;
        if (!resultsUI.gameObject.activeInHierarchy || !resultsDisplayed)
        {
            resultsDisplayed = false;
            OnWaveEnded(session.WaveNumber);
        }
        return true;
    }

    private void TryShowResults()
    {
        if (resultsDisplayed ||
            session == null ||
            !completedWaveId.HasValue)
            return;

        int waveId = completedWaveId.Value;

        if (session.State != WaveState.Result ||
            session.WaveNumber != waveId)
            return;

        if (!actualSatisfaction.HasValue &&
            !useTestSatisfaction)
        {
            Debug.LogWarning(
                "S4: Wave ended, but satisfaction " +
                "data is not available yet.");
            return;
        }

        int satisfaction = actualSatisfaction
            ?? testSatisfaction;

        int completedNeeds = session.ServedCount;
        int totalNeeds = session.EmittedCount;

        // SCRUM-474: Pocet obsluzenych VIP hosti
        int vipServed = session.VipServedCount;

        Debug.Log(
            $"[VIP REWARDS] Wave {waveId}: " +
            $"{vipServed} VIP hostia = +{vipServed} Materials"
);

// SCRUM-474: Pocet uspesne obsluzenych VIP hosti


BuildFeedback(session, queueDelayThresholdSeconds, out string positiveFeedback, out string negativeFeedback);

resultsDisplayed = resultsUI.ShowWaveResults(
    waveId,
    session.GuestsServed,
    session.GuestTotal,
    satisfaction,
    positiveFeedback: positiveFeedback,
    negativeFeedback: negativeFeedback,
    restoreExistingReward: true,
    vipServed: vipServed,
    servedNeeds: completedNeeds
);

        if (resultsDisplayed)
{
    Debug.Log(
        $"S4 opened: Wave {waveId}, " +
        $"Needs {completedNeeds}/{totalNeeds}, " +
        $"Satisfaction {satisfaction}%");

    Debug.Log(
        $"[WAVE FEEDBACK] Positive: {positiveFeedback}");

    Debug.Log(
        $"[WAVE FEEDBACK] Improvement: {negativeFeedback}");
}
    }

    private void OnDestroy()
    {
        if (session != null)
        {
            session.WaveStarted -= OnWaveStarted;
            session.StateRestored -= OnWaveRestored;
        }

        if (waveManager != null)
            waveManager.OnWaveEnded.RemoveListener(OnWaveEnded);
    }
    public static void BuildFeedback(WaveSession source, float threshold, out string positive, out string negative)
    {
        NeedType best = source.GetBestServedNeedType();
        NeedType delayed = source.HasBottleneckMeasurements ? source.GetRecommendedNeed() : source.GetMostDelayedNeed(threshold);
        positive = best == NeedType.None
            ? GameText.Get("WaveFeedback_NoData", "Not enough data yet")
            : GameText.Get("WaveFeedback_Positive", "{0} went great!", GameText.Need(best));
        negative = delayed == NeedType.None
            ? GameText.Get("WaveFeedback_Smooth", "Everything ran smoothly")
            : GameText.Get("WaveFeedback_Improvement", "{0} capacity needs improvement", GameText.Building(delayed));
    }

}
