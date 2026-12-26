using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class SatisfactionTracker : MonoBehaviour
{
    [Header("Fallback Tuning Trpezlivosti (použije sa len ak chýba GameBalanceConfig)")]
    public float patienceGrace = 10f;
    public float patienceFloorAfter = 10f;
    public float unitFloor = 0.0f;
    public float waveFloor = 0.40f;

    [Header("Fallback Tuning Kvality Budov (Lv 4–5)")]
    [Range(0f, 3f)] public float qualityBonusScale = 1f;

    [Header("Fallback Váha Ocean View")]
    [Min(1)] public int oceanViewWeight = 2;

    private WaveSession session;
    private WaveS4Connector connector;
    private readonly List<(BuildingService service, Action<WaveNeed, int, float> handler)> serviceSubscriptions = new();

    private float total;
    private float weightedCount;
    private int count;

    public float EffectivePatienceGrace =>
        GameBalanceConfig.Instance != null ? GameBalanceConfig.Instance.patienceGraceS : patienceGrace;

    public float EffectivePatienceFloorAfter =>
        GameBalanceConfig.Instance != null ? GameBalanceConfig.Instance.patienceFloorAfterS : patienceFloorAfter;

    public float EffectiveUnitFloor =>
        GameBalanceConfig.Instance != null ? GameBalanceConfig.Instance.unitFloor : unitFloor;

    public float EffectiveWaveFloor =>
        GameBalanceConfig.Instance != null ? GameBalanceConfig.Instance.waveFloor : waveFloor;

    public float EffectiveQualityBonusScale =>
        GameBalanceConfig.Instance != null ? GameBalanceConfig.Instance.qualityBonusScale : qualityBonusScale;

    public float EffectiveOceanViewWeight =>
        GameBalanceConfig.Instance != null ? Mathf.Max(1f, GameBalanceConfig.Instance.oceanViewWeight) : Mathf.Max(1, oceanViewWeight);

    public float LiveSatisfactionPercent => ComputeWaveSatisfactionRatio(out _, out _) * 100f;

    public int LiveServedCount => Mathf.RoundToInt(weightedCount);

    public int GetNeedWeight(NeedType type) => Mathf.RoundToInt(GetNeedWeightFloat(type));

    public float GetNeedWeightFloat(NeedType type)
    {
        return type == NeedType.OceanView ? EffectiveOceanViewWeight : 1f;
    }

    private float ComputeWaveSatisfactionRatio(out float baseAvg, out float extraPenalty)
    {
        if (weightedCount <= 0f)
        {
            baseAvg = 1f;
            extraPenalty = 0f;
            return 1f;
        }

        baseAvg = Mathf.Clamp01(total / weightedCount);
        float missedFraction = 1f - baseAvg;

        var cfg = GameBalanceConfig.Instance;
        float strength = cfg != null ? Mathf.Max(0f, cfg.unhappyEscalationStrength) : 0f;
        float exponent = cfg != null ? Mathf.Max(1f, cfg.unhappyEscalationExponent) : 3f;

        extraPenalty = strength > 0f && missedFraction > 0f
            ? strength * Mathf.Pow(missedFraction, exponent)
            : 0f;

        return Mathf.Max(EffectiveWaveFloor, baseAvg - extraPenalty);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    public static void EnsureExists()
    {
        if (FindFirstObjectByType<SatisfactionTracker>() == null)
            new GameObject("SatisfactionTracker").AddComponent<SatisfactionTracker>();
    }

    public float GuestSatisfaction(float waitedSeconds)
    {
        float grace = EffectivePatienceGrace;
        float floorAfter = EffectivePatienceFloorAfter;
        float floor = EffectiveUnitFloor;

        if (waitedSeconds <= grace) return 1f;
        if (waitedSeconds >= floorAfter) return floor;

        float t = (waitedSeconds - grace) / Mathf.Max(0.01f, floorAfter - grace);
        return Mathf.Lerp(1f, floor, t);
    }

    public float GuestSatisfaction(float waitedSeconds, BuildingInfo info)
    {
        float baseSatisfaction = GuestSatisfaction(waitedSeconds);
        if (info == null || info.IsSpa) return baseSatisfaction;

        float qualityBonus = Mathf.Max(0f, info.CurrentQualityBonus * EffectiveQualityBonusScale);
        return Mathf.Min(1f, baseSatisfaction + qualityBonus);
    }

    private void Start()
    {
        WaveManager manager = FindFirstObjectByType<WaveManager>();
        if (manager == null || manager.Session == null)
        {
            Debug.LogError("SatisfactionTracker: WaveManager not found.", this);
            enabled = false;
            return;
        }

        connector = FindFirstObjectByType<WaveS4Connector>(FindObjectsInactive.Include);
        if (connector == null)
            Debug.LogWarning("SatisfactionTracker: WaveS4Connector not found, satisfaction will not reach S4.", this);

        session = manager.Session;
        session.WaveStarted += OnWaveStarted;
        session.WaveEnded += OnWaveEnded;
    }

    private void OnDestroy()
    {
        Unsubscribe();
        if (session == null) return;
        session.WaveStarted -= OnWaveStarted;
        session.WaveEnded -= OnWaveEnded;
    }

    private void OnWaveStarted(int wave)
    {
        total = 0f;
        weightedCount = 0f;
        count = 0;
        SubscribeToServices();
    }

    private void SubscribeToServices()
    {
        Unsubscribe();
        BuildingService[] found = FindObjectsByType<BuildingService>(FindObjectsSortMode.None);
        foreach (BuildingService s in found)
        {
            if (s == null) continue;
            BuildingService captured = s;
            Action<WaveNeed, int, float> handler = (need, seatIndex, waitedSeconds) =>
                OnSeated(captured, need, seatIndex, waitedSeconds);
            captured.Seated += handler;
            serviceSubscriptions.Add((captured, handler));
        }
    }

    private void OnSeated(BuildingService service, WaveNeed need, int seatIndex, float waitedSeconds)
    {
        BuildingInfo info = service != null ? service.GetComponentInChildren<BuildingInfo>(true) : null;
        if (info == null && service != null) info = service.GetComponentInParent<BuildingInfo>();

        float weight = GetNeedWeightFloat(need.Type);

        total += GuestSatisfaction(waitedSeconds, info) * weight;
        weightedCount += weight;
        count = Mathf.RoundToInt(weightedCount);
    }

    private void OnWaveEnded(int wave)
    {
        Unsubscribe();

        int percent = Mathf.RoundToInt(ComputeWaveSatisfactionRatio(out float baseAvg, out float extraPenalty) * 100f);
        Debug.Log($"[SPOKOJNOST] Vlna {wave}: {percent}% (základ: {baseAvg * 100f:0.0}%, eskalácia: -{extraPenalty * 100f:0.0}%, váhy: {weightedCount:0.##})");

        if (connector != null)
            connector.SetSatisfactionPercent(percent);
    }

    private void Unsubscribe()
    {
        foreach (var entry in serviceSubscriptions)
        {
            if (entry.service != null && entry.handler != null)
                entry.service.Seated -= entry.handler;
        }
        serviceSubscriptions.Clear();
    }
}