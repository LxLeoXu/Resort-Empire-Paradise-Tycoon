using System.Text;
using UnityEngine;

public partial class DevDebugManager
{
    private float walkSpeed, boatSpeed, queueSpacing;
    private float[] workerSpeeds;
    private (float walk, float boat, float spacing, float[] speeds) peopleDefaults;
    private bool peopleTuned;

    private const float PeopleRefresh = 0.25f;
    private float nextPeopleRefresh;
    private string guestSummary = "";
    private GUIStyle smallLabel;

    private void ReadPeopleDefaults()
    {
        var cfg = GameBalanceConfig.Instance;
        if (cfg != null)
        {
            float[] speeds = cfg.speedByWorkerCount != null && cfg.speedByWorkerCount.Length > 0
                ? (float[])cfg.speedByWorkerCount.Clone()
                : new[] { 1f, 1.5f, 1.8f };
            peopleDefaults = (cfg.guestWalkingSpeed, cfg.boatSpeed, cfg.queueSpacing, speeds);
            ResetPeopleValues();
            return;
        }

        var presentation = manager != null ? manager.Guests : null;
        var guestPrefab = GetPrivateField<GameObject>(presentation, "guestPrefab", null);
        var guest = guestPrefab != null ? guestPrefab.GetComponent<GuestAgent>() : null;
        var service = FindFirstObjectByType<BuildingService>();
        peopleDefaults = (
            GetPrivateField(guest, "cellsPerSecond", 1.6f),
            GetPrivateField(presentation, "boatSpeed", 2f),
            GetPrivateField(service, "queueSpacing", 0.45f),
            GetPrivateField(service, "speedByWorkers", new[] { 1f, 1.5f, 1.8f }));
        ResetPeopleValues();
    }

    private void ResetPeopleValues()
    {
        walkSpeed = peopleDefaults.walk;
        boatSpeed = peopleDefaults.boat;
        queueSpacing = peopleDefaults.spacing;
        workerSpeeds = (float[])peopleDefaults.speeds.Clone();
    }

    private void ApplyPeopleValues()
    {
        var cfg = GameBalanceConfig.Instance;
        if (syncTuningToConfig && cfg != null && peopleTuned)
        {
            cfg.guestWalkingSpeed = walkSpeed;
            cfg.boatSpeed = boatSpeed;
            cfg.queueSpacing = queueSpacing;
            cfg.speedByWorkerCount = (float[])workerSpeeds.Clone();
        }

        if (!peopleTuned) return;
        foreach (var guest in FindObjectsByType<GuestAgent>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            SetPrivateField(guest, "cellsPerSecond", walkSpeed);
        foreach (var service in BuildingService.All)
        {
            SetPrivateField(service, "queueSpacing", queueSpacing);
            SetPrivateField(service, "speedByWorkers", workerSpeeds);
        }
        if (manager != null) SetPrivateField(manager.Guests, "boatSpeed", boatSpeed);
    }

    private void RefreshPeople()
    {
        if ((!isTuningOpen && !peopleTuned) || Time.unscaledTime < nextPeopleRefresh) return;
        nextPeopleRefresh = Time.unscaledTime + PeopleRefresh;
        ApplyPeopleValues();
        if (!isTuningOpen) return;

        int walking = 0, standing = 0, inside = 0;
        foreach (var guest in FindObjectsByType<GuestAgent>(FindObjectsSortMode.None))
        {
            if (!guest.Standing) walking++;
            else if (guest.Hidden) inside++;
            else standing++;
        }
        RefreshPlaytest();
        guestSummary = $"On the island: {walking + standing + inside} (walking {walking}, standing {standing}, being served {inside})";
    }

    private GUIStyle SmallLabel => smallLabel ??= new GUIStyle(GUI.skin.label) { fontSize = 18, richText = true, wordWrap = true };

    private void DrawPeopleSection()
    {
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("All workers: 0", GUILayout.Height(45))) SetAllWorkers(false);
        if (GUILayout.Button("All workers: MAX", GUILayout.Height(45))) SetAllWorkers(true);
        GUILayout.EndHorizontal();
        GUILayout.Label("Worker - / + here is only for testing: it isn't saved and S3 doesn't know about it.", SmallLabel);

        for (int i = 0; i < workerSpeeds.Length; i++)
        {
            int n = i;
            DrawHoldRow($"Speed with {n + 1} Worker{(n > 0 ? "s" : "")}", "workerSpeed" + n, () => workerSpeeds[n],
                v => { workerSpeeds[n] = v; peopleTuned = true; }, 0.05f, 0.05f);
        }
        GUILayout.Space(15);

        GUILayout.Label("<b>Guests & Walking:</b>");
        GUILayout.Label(guestSummary, SmallLabel);
        DrawHoldRow("Guest Walk Speed (cells/s)", "walkSpeed", () => walkSpeed, v => { walkSpeed = v; peopleTuned = true; }, 0.1f, 0.2f);
        DrawHoldRow("Queue Spacing (cells)", "queueSpacing", () => queueSpacing, v => { queueSpacing = v; peopleTuned = true; }, 0.05f, 0.1f);
        DrawHoldRow("Boat Speed", "boatSpeed", () => boatSpeed, v => { boatSpeed = v; peopleTuned = true; }, 0.1f, 0.5f);
    }

    private static void SetAllWorkers(bool full)
    {
        foreach (var service in FindObjectsByType<BuildingService>(FindObjectsSortMode.None))
            service.SetWorkers(full ? service.MaxWorkers : 0);
    }

    private void DrawBuildingStatus(BuildingService service, BuildingInfo info)
    {
        int coming = 0;
        foreach (var _ in service.ApproachingNeeds) coming++;
        var worker = GetPrivateField<GameObject>(service, "workerVisual", null);
        string figure = worker == null ? "" : worker.activeSelf ? " | worker figure shown" : " | worker figure hidden";
        int assigned = WorkerRoster.Instance.CountIn(service);
        string roster = assigned != service.Workers ? $" | <color=yellow>S3 has {assigned}</color>" : "";
        string next = info == null || !info.CanUpgrade ? "" : $" | next level {info.UpgradeCost:N0} coins" +
            (info.UpgradeMaterialCost > 0 ? $", {info.UpgradeMaterialCost} materials" : "");
        string bottleneck = WaveRunning && manager.Session.IsBottleneck(service.Need) ? " | <color=red>BOTTLENECK</color>" : "";
        GUILayout.Label($"seats {service.OccupiedSeats}/{service.Seats} | queue {service.QueueCount} (+{coming} coming) | " +
            $"wait {service.MaxWaitTime:0.0} s | speed {service.Speed:0.00}×{figure}{roster}{next}{bottleneck}", SmallLabel);
    }

    private void DrawCopyValuesButton()
    {
        if (!GUILayout.Button("COPY VALUES (paste into Jira)", GUILayout.Height(50))) return;
        GUIUtility.systemCopyBuffer = DescribeValues();
        Debug.Log("[TUNING] Skopírované do schránky:\n" + GUIUtility.systemCopyBuffer);
    }

    private string DescribeValues()
    {
        var text = new StringBuilder();
        text.AppendLine($"Wave {selectedWaveNumber}, wave scale {waveScaleMultiplier:0.00}");
        text.AppendLine($"Service time with worker: {serviceDuration:0.00} s");
        text.AppendLine($"Empty building speed: {noWorkerSpeed:0.00}");
        for (int i = 0; i < workerSpeeds.Length; i++) text.AppendLine($"Speed with {i + 1} worker(s): {workerSpeeds[i]:0.00}");
        text.AppendLine($"Guest walk speed: {walkSpeed:0.00} cells/s");
        text.AppendLine($"Queue spacing: {queueSpacing:0.00} cells");
        text.AppendLine($"Boat speed: {boatSpeed:0.00}");
        text.AppendLine($"Wave arrival duration: {arrivalDuration:0.00} s");
        text.AppendLine($"Warning: wait {warningWaitTimeThreshold:0.00} s, delay {warningDelay:0.00} s");
        text.AppendLine($"Patience: full {patienceGrace:0.00} s, minimum after {patienceFloorAfter:0.00} s");
        text.AppendLine($"Guest floor {unitFloor:0.00}, wave floor {waveFloor:0.00}, quality bonus scale {qualityBonusScale:0.00}");
        text.AppendLine(waveSummary);
        foreach (var service in FindObjectsByType<BuildingService>(FindObjectsSortMode.None))
        {
            var info = service.GetComponentInChildren<BuildingInfo>(true);
            if (info != null && info.isBuilt)
                text.AppendLine($"{info.buildingName}: Lv {info.currentLevel}, workers {service.Workers}/{service.MaxWorkers}{(service.HasManager ? ", manager" : "")}");
        }
        return text.ToString();
    }
}