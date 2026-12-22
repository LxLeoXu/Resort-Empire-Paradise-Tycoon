using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Ladiace menu (TUNING): základ na playtest, teda nová hra, suroviny, vlna a budovy. Na rozdiel od čísel sa toto ukladá s hrou.
/// </summary>
public partial class DevDebugManager
{
    private const float FastForwardScale = 8f;
    private static readonly NeedType[] WaveNeedTypes =
        { NeedType.Rooms, NeedType.Food, NeedType.Drinks, NeedType.Relax, NeedType.OceanView };

    private bool fastForward;
    private bool repeatWave = true;
    private float newGameConfirmUntil;
    private string waveSummary = "";
    private BuildingSpot[] spots = Array.Empty<BuildingSpot>();
    private Action queuedAction;   // stavanie mení počet riadkov okna, preto beží až v Update, nie uprostred OnGUI

    private bool WaveRunning => manager != null && manager.Session != null && manager.Session.State == WaveState.Running;

    private void UpdatePlaytest()
    {
        var action = queuedAction;
        queuedAction = null;
        action?.Invoke();

        if (fastForward && !GamePersistence.IsPaused && !GamePersistence.IsRestoring)
        {
            fastForward = WaveRunning;
            Time.timeScale = fastForward ? FastForwardScale : timeScale;
        }
        if (!repeatWave && manager != null && manager.UseTestWave && manager.Session?.State == WaveState.Result)
            SetPrivateField(manager, "useTestWave", false);
    }

    private void RefreshPlaytest()
    {
        spots = FindObjectsByType<BuildingSpot>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .OrderBy(s => s.RequiredReputation).ToArray();
        waveSummary = DescribeWave();
    }

    private string DescribeWave()
    {
        if (manager == null || manager.Session == null) return "";
        var session = manager.Session;
        if (WaveRunning)
            return $"Wave {session.WaveNumber}: {session.Elapsed:0}/{session.ArrivalDuration:0} s | guests done {session.GuestsServed}/{session.GuestTotal} | " +
                $"needs served {session.ServedCount}/{session.ScheduledCount} | in queues {session.QueuedCount}";

        var built = manager.GetBuiltBuildingNeeds();
        var wave = manager.GetUpcomingWave(built);
        if (wave == null) return "All waves are done.";
        int number = manager.UseTestWave ? manager.TestWaveNumber : session.WaveNumber + 1;
        var needs = WaveNeedTypes.Where(built.Contains).Select(n => $"{n} {wave.GetCount(n)}");
        return $"Next: wave {number}, size {manager.GetWaveMultiplier(number) * waveScaleMultiplier:0.00}×, {wave.guests} guests | {string.Join(", ", needs)}";
    }

    private void DrawQuickStart()
    {
        GUILayout.Label("<b>Quick Start:</b>");
        GUILayout.BeginHorizontal();
        bool sure = Time.unscaledTime < newGameConfirmUntil;
        GUI.color = sure ? Color.red : Color.white;
        if (GUILayout.Button(sure ? "SURE? Deletes the save" : "NEW GAME", GUILayout.Height(45)))
        {
            if (sure) queuedAction = NewGame;
            newGameConfirmUntil = sure ? 0f : Time.unscaledTime + 3f;
        }
        GUI.color = Color.white;
        GUI.enabled = !WaveRunning && !GamePersistence.IsRestoring;
        if (GUILayout.Button("FULL RESORT", GUILayout.Height(45))) queuedAction = FullResort;
        GUI.enabled = true;
        GUILayout.EndHorizontal();
        GUILayout.Label("Full resort: everything built, Lv 5, as many workers as the game lets you hire, no managers.", SmallLabel);
        GUILayout.Space(15);
    }

    private void DrawWaveTools()
    {
        GUILayout.Label(waveSummary, SmallLabel);
        GUILayout.BeginHorizontal();
        GUI.enabled = WaveRunning;
        if (GUILayout.Button(fastForward ? "SKIPPING..." : $"SKIP TO WAVE END ({FastForwardScale:0}×)", GUILayout.Height(45)))
        {
            fastForward = !fastForward;
            if (!fastForward) Time.timeScale = timeScale;
        }
        GUI.enabled = WaveRunning && !manager.Session.ArrivalsEnded;
        if (GUILayout.Button("SUDDEN RUSH", GUILayout.Height(45)))
            queuedAction = () => FindFirstObjectByType<SuddenRushController>()?.SendMessage("TriggerRush");
        GUI.enabled = true;
        if (GUILayout.Button(repeatWave ? "Picked wave: REPEATS" : "Picked wave: ONCE", GUILayout.Height(45))) repeatWave = !repeatWave;
        GUILayout.EndHorizontal();
        GUILayout.Space(10);
    }

    private void DrawResourcesSection()
    {
        if (ResourceManager.Instance == null) return;
        GUILayout.Label("<b>Resources:</b>");
        DrawResourceRow(ResourceType.Coins, 500, 5000);
        DrawResourceRow(ResourceType.Gems, 5, 50);
        DrawResourceRow(ResourceType.Materials, 5, 50);
        DrawResourceRow(ResourceType.Energy, BuildingService.BoostEnergyCost, ResourceManager.MaxEnergy);
        DrawResourceRow(ResourceType.Reputation, 10, 100);
        GUILayout.Space(15);
    }

    private static void DrawResourceRow(ResourceType type, int small, int big)
    {
        var resources = ResourceManager.Instance;
        GUILayout.BeginHorizontal();
        GUILayout.Label($"{type}: <b>{resources.GetResource(type):N0}</b>", GUILayout.Width(300));
        if (GUILayout.Button("0", GUILayout.Width(75), GUILayout.Height(42)))
        {
            var all = resources.CaptureResources();   // reputácia sa minúť nedá, preto cez obnovenie
            all.Find(r => r.type == type).amount = 0;
            resources.RestoreResources(all);
        }
        if (GUILayout.Button($"+{small:N0}", GUILayout.Width(130), GUILayout.Height(42))) resources.AddResource(type, small);
        if (GUILayout.Button($"+{big:N0}", GUILayout.Width(130), GUILayout.Height(42))) resources.AddResource(type, big);
        GUILayout.EndHorizontal();
    }

    private void DrawBuildingsSection()
    {
        GUILayout.Label("<b>Buildings:</b>");
        GUILayout.BeginHorizontal();
        GUILayout.Label("All buildings:", GUILayout.Width(200));
        GUI.enabled = !WaveRunning;
        for (int level = 1; level <= BuildingInfo.MaxLevel; level++)
            if (GUILayout.Button($"Lv {level}", GUILayout.Width(90), GUILayout.Height(45))) SetAllLevels(level);
        GUI.enabled = true;
        GUILayout.EndHorizontal();

        foreach (var spot in spots)
        {
            if (spot == null || spot.isOccupied) continue;
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{spot.AreaTitle}: {spot.RequiredReputation} reputation, {spot.UnlockCost:N0} coins", GUILayout.Width(480));
            GUI.enabled = !WaveRunning && !GamePersistence.IsRestoring;
            if (GUILayout.Button("BUILD (free)", GUILayout.Width(200), GUILayout.Height(42))) queuedAction = () => BuildFree(spot);
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }
        GUILayout.Label("Building, levels and managers from this menu are free and get saved with the game. Resort value doesn't change.", SmallLabel);
        GUILayout.Space(15);
    }

    // Tlačidlá budovy v riadku pracovníkov
    private static void DrawBuildingButtons(BuildingService service, BuildingInfo info)
    {
        GUI.enabled = info != null && info.currentLevel > 1 && !service.IsWaveRunning;
        if (GUILayout.Button("Lv -", GUILayout.Width(75), GUILayout.Height(42))) SetLevel(service, info.currentLevel - 1);
        GUI.enabled = info != null && info.CanUpgrade;
        if (GUILayout.Button("Lv +", GUILayout.Width(75), GUILayout.Height(42))) SetLevel(service, info.currentLevel + 1);
        GUI.enabled = service.ManagerOffer != null;
        GUI.color = service.HasManager ? Color.green : Color.white;
        if (GUILayout.Button("Manager", GUILayout.Width(120), GUILayout.Height(42)))
        {
            service.RestoreManager(!service.HasManager);
            service.NotifyBuildingUpgraded();
        }
        GUI.color = Color.white;
        GUI.enabled = true;
    }

    private static void NewGame()
    {
        GamePersistence.DeleteSaveFiles();
        // ResourceManager prežije načítanie scény aj s odmenou za prvých 5 hviezd
        if (ResourceManager.Instance != null) ResourceManager.Instance.RestoreFirstFiveStarReward(new FirstFiveStarRewardSave());
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private static void FullResort()
    {
        foreach (var spot in FindObjectsByType<BuildingSpot>(FindObjectsInactive.Include, FindObjectsSortMode.None)) BuildFree(spot);
        SetAllLevels(BuildingInfo.MaxLevel);

        var roster = WorkerRoster.Instance;
        var buildings = WorkerRoster.GetOrderedBuildings(BuildingService.All);
        while (roster.FreeCount > 0 || roster.Workers.Count < roster.WorkerLimit)
        {
            var target = buildings.Where(b => roster.CountIn(b) < b.MaxWorkers).OrderBy(roster.CountIn).FirstOrDefault();
            if (target == null || !(roster.AssignFreeWorker(target) || roster.RecruitAndAssign(target))) break;
        }
        foreach (var building in buildings) building.SetWorkers(roster.CountIn(building));   // zruší testovacích z Worker - / +
    }

    private static void BuildFree(BuildingSpot spot)
    {
        if (spot == null || spot.isOccupied) return;
        var building = spot.RestoreBuilding(0);
        building.GetComponentInChildren<BuildingInfo>(true).isBuilt = true;
        if (spot.GrantsWorkerOnBuild)
            WorkerRoster.Instance.RecruitAndAssign(building.GetComponentInChildren<BuildingService>(true));
    }

    private static void SetAllLevels(int level)
    {
        foreach (var service in FindObjectsByType<BuildingService>(FindObjectsSortMode.None)) SetLevel(service, level);
    }

    private static void SetLevel(BuildingService service, int level)
    {
        var info = service.GetComponentInChildren<BuildingInfo>(true);
        if (info == null || !info.isBuilt || info.IsSpa) return;
        var roster = WorkerRoster.Instance;

        while (info.currentLevel < level && info.CanUpgrade) info.ApplyUpgrade();
        if (info.currentLevel > level && !service.IsWaveRunning)   // hosť na zrušenom mieste by sa už neobslúžil
        {
            info.currentLevel = level;
            info.GetComponentInChildren<BuildingLevels>(true)?.RefreshAfterLoad();
            foreach (var worker in roster.Workers.Where(w => w != null && w.building == service).Skip(service.MaxWorkers).ToList())
                roster.Release(worker);
            service.SetWorkers(Mathf.Min(service.Workers, service.MaxWorkers));
            service.NotifyBuildingUpgraded();
        }
        while (roster.FreeCount > 0 && roster.AssignFreeWorker(service)) { }   // pracovníci uvoľnení znížením úrovne sa vrátia
    }
}
