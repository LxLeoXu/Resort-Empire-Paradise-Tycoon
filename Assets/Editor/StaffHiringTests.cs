using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class StaffHiringTests
{
    private static void Check(bool result, string message)
    {
        if (!result) throw new InvalidOperationException(message);
    }

    private static void Invoke(object obj, string method) =>
        obj.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(obj, null);

    [MenuItem("Tools/Tests/S5 staff hiring")]
    public static void Run()
    {
        if (Application.isPlaying || UnityEngine.Object.FindFirstObjectByType<WaveManager>() != null)
            throw new InvalidOperationException("Run the hiring test in an empty scene.");

        using var locale = new EnglishLocalizationTestScope();
        var root = new GameObject("Staff hiring test");
        var catalog = ScriptableObject.CreateInstance<WaveCatalog>();
        var walletProperty = typeof(ResourceManager).GetProperty(nameof(ResourceManager.Instance));
        var oldWallet = ResourceManager.Instance;
        try
        {
            var wallet = root.AddComponent<ResourceManager>();
            walletProperty.SetValue(null, wallet);
            var roster = root.AddComponent<WorkerRoster>();
            Invoke(roster, "Awake");
            var manager = root.AddComponent<WaveManager>();
            var session = new WaveSession(catalog);
            typeof(WaveManager).GetProperty(nameof(WaveManager.Session)).SetValue(manager, session);
            var buildings = new List<BuildingService>();
            foreach (NeedType need in new[]{NeedType.Rooms, NeedType.Food, NeedType.Drinks, NeedType.Relax, NeedType.OceanView})
            {
                var obj = new GameObject(need.ToString());
                obj.transform.SetParent(root.transform);
                var info = obj.AddComponent<BuildingInfo>();
                info.offeredNeed = need;
                obj.AddComponent<GuestPlaces>();
                var service = obj.AddComponent<BuildingService>();
                Invoke(service, "Awake");
                typeof(BuildingService).GetField("session", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(service, session);
                buildings.Add(service);
                Check(service.ManagerOffer.portrait != null && service.ManagerOffer.portrait.name.Contains(service.ManagerOffer.displayName), "Portrait for "+need);
            }
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Panels/S5_UpgradeModal.prefab");
            var modal = UnityEngine.Object.Instantiate(asset,root.transform).GetComponent<UpgradeModalUI>();
            var fields = new SerializedObject(modal);
            Button Button(string field) => (Button)fields.FindProperty(field).objectReferenceValue;
            string Label(Button b) => b.GetComponentInChildren<TMP_Text>(true).text;
            var worker = Button("hireWorkerButton");
            var gems = Button("managerGemsButton");
            var hireManager = Button("hireManagerButton");
            var portrait = (Image)fields.FindProperty("managerPortrait").objectReferenceValue;
            Invoke(modal, "Awake");
            modal.OpenForBuilding(buildings[0].GetComponent<BuildingInfo>());
            Invoke(modal, "OnEnable");
            Check(!gems.interactable && !worker.interactable && !hireManager.interactable,"Unaffordable offers disabled");
            wallet.AddResource(ResourceType.Coins, 5000);
            wallet.AddResource(ResourceType.Gems, 20);
            Check(gems.interactable && hireManager.interactable && worker.interactable && Label(worker).Contains("400"), "Affordable offers and first price");
            Check(roster.WorkerLimit==4,"Five slots permit four workers including starting workers");
            Button("buildingSelector").onClick.Invoke();
            Check(modal.TargetBuilding.offeredNeed==NeedType.Food && portrait.sprite==buildings[1].ManagerOffer.portrait,"Selected restaurant and Chef portrait");
            worker.onClick.Invoke();
            Check(roster.CountIn(buildings[1])==1 && roster.WorkerPrice==600 && wallet.GetResource(ResourceType.Coins)==4600,"First hire assigned and charged");
            gems.onClick.Invoke();
            Check(buildings[1].HasManager && portrait.gameObject.activeSelf && !hireManager.interactable &&
                wallet.GetResource(ResourceType.Gems)==15 && wallet.GetResource(ResourceType.Coins)==4600,"Manager gems and retained portrait");
            Check(!buildings[1].TryHireManager() && !buildings[1].TryHireManager(ResourceType.Gems),"No duplicate manager");
            Button("buildingSelector").onClick.Invoke();
            worker.onClick.Invoke();
            Check(!worker.interactable && ((TMP_Text)fields.FindProperty("workerNote").objectReferenceValue).text=="Upgrade buildings to open more shifts" &&
                roster.WorkerPrice==800 && wallet.GetResource(ResourceType.Coins)==4000,"Second price and localized limit");
            hireManager.onClick.Invoke();
            Button("butlerGemsButton").onClick.Invoke();
            Button("hireCaptainButton").onClick.Invoke();
            Check(roster.HasSpecialist(VipRequiredRole.Butler) && roster.HasSpecialist(VipRequiredRole.Captain) &&
                !roster.TryHireSpecialist(VipRequiredRole.Butler) && wallet.GetResource(ResourceType.Gems)==10,"Specialists paid once");
            int specialistCost = roster.GetSpecialistHireCost(VipRequiredRole.Captain);
            Check(wallet.GetResource(ResourceType.Coins)==4000-buildings[2].ManagerOffer.coinPrice-specialistCost &&
                wallet.GetResource(ResourceType.ResortValue)==300,"Each hire credits resort value once");
            var ids = buildings.ToDictionary(b=>b,b=>b.Need.ToString());
            var workers = roster.CaptureState(ids);
            var specialists = roster.CaptureSaveJson();
            var buildingSave = buildings[1].CaptureState("Food");
            roster.RestoreState(workers,ids.ToDictionary(p=>p.Value,p=>p.Key));
            roster.RestoreSaveJson(specialists);
            Check(buildingSave.hasManager && roster.WorkerPrice==800 && roster.CountIn(buildings[1])==1 &&
                roster.HasSpecialist(VipRequiredRole.Butler),"Save preserves prices, roles and assignment");
            roster.RestoreSaveJson(null);
            buildings[3].GetComponent<BuildingInfo>().currentLevel=5;
            session.StartWave(1,null,new WaveDefinition(1,1,0,0,0,0));
            Check(!roster.TryHireWorker(buildings[3]) && !buildings[3].TryHireManager(ResourceType.Gems) &&
                !roster.TryHireSpecialist(VipRequiredRole.Butler,ResourceType.Gems),"Active wave blocks hiring");
            Invoke(modal,"OnDisable");
            Debug.Log("S5 STAFF HIRING PASS");
        }
        finally
        {
            walletProperty.SetValue(null,oldWallet);
            UnityEngine.Object.DestroyImmediate(root);
            UnityEngine.Object.DestroyImmediate(catalog);
        }
    }
}