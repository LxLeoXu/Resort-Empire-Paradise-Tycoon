using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Batch-only, isolated Edit Mode checks. Never saves scenes or touches the player's save.
public static class Sprint4ReviewTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static int passed;
    private static void Set(object o, string field, object value) => o.GetType().GetField(field, Private).SetValue(o, value);
    private static T Get<T>(object o, string field) => (T)o.GetType().GetField(field, Private).GetValue(o);
    private static void Call(object o, string method) => o.GetType().GetMethod(method, Private).Invoke(o, null);
    private static void Check(string name, bool ok)
    {
        if (!ok) throw new InvalidOperationException("SPRINT 4 FAIL: " + name);
        passed++;
    }

    public static void RunBatch()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a separate batch Editor process.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var failures = new List<string>();
        foreach (Action suite in new Action[] { WaveFeedbackTests.Run, GuestWaveVerification.VerifySession,
            GameSaveVerification.VerifyStore, ProgressionVerification.VerifyLogic, MaterialsPersistenceTests.Run,
            CoinsSpendingTests.Run, VipGemsTests.Run, Sprint3RegressionTests.Run, StaffAndNeedCardTests.Run, VerifyBehaviour, VerifyAssets })
        {
            try { suite(); Debug.Log("SPRINT 4 SUITE PASS: " + suite.Method.DeclaringType.Name + "." + suite.Method.Name); }
            catch (Exception error) { failures.Add(suite.Method.Name + ": " + error); Debug.LogException(error); }
        }
        if (failures.Count > 0) throw new InvalidOperationException(string.Join("\n", failures));
        Debug.Log("SPRINT 4 PASS: " + passed + " checks; existing regression suites completed.");
    }

    private static void VerifyBehaviour()
    {
        var catalog = ScriptableObject.CreateInstance<WaveCatalog>();
        var root = new GameObject("Sprint 4 isolated objects");
        root.SetActive(false);
        var oldResources = ResourceManager.Instance;
        var instance = typeof(ResourceManager).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic);
        try
        {
            var manager = root.AddComponent<WaveManager>();
            var session = new WaveSession(catalog);
            typeof(WaveManager).GetField("<Session>k__BackingField", Private).SetValue(manager, session);
            var buttonObject = new GameObject("Welcome", typeof(RectTransform), typeof(Button), typeof(CanvasGroup));
            buttonObject.transform.SetParent(root.transform);
            var visibility = buttonObject.AddComponent<WelcomeGuestsVisibility>();
            Call(visibility, "Awake");
            Set(visibility, "session", session);
            Call(visibility, "OnEnable");
            var group = buttonObject.GetComponent<CanvasGroup>();
            buttonObject.GetComponent<Button>().interactable = false;
            Check("Unrelated disabled button stays visible", group.alpha == 1);
            Check("Wave starts", session.StartWave(1));
            Check("Active wave hides welcome and input", group.alpha == 0 && !group.blocksRaycasts && !group.interactable);
            Check("Second wave rejected", !session.StartWave(1));
            session.RestoreState(new WaveSave { state = WaveState.Result, number = 1 });
            session.NotifyStateRestored();
            Check("Restored result shows welcome", group.alpha == 1 && group.blocksRaycasts);
            session.RestoreState(new WaveSave { state = WaveState.Running, number = 1 });
            session.NotifyStateRestored();
            Check("Restored running wave hides welcome", group.alpha == 0);
            Call(visibility, "OnDisable");
            session.RestoreState(new WaveSave { state = WaveState.Result, number = 1 });
            session.NotifyStateRestored();
            Call(visibility, "OnEnable");
            Check("Re-enabled welcome refreshes", group.alpha == 1);

            var resources = root.AddComponent<ResourceManager>();
            instance.SetValue(null, resources);
            resources.RestoreResources(resources.CaptureStartingResources());
            var textObject = new GameObject("Gems text", typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(root.transform);
            var text = textObject.GetComponent<TextMeshProUGUI>();
            var counter = textObject.AddComponent<ResourceCounter>();
            Set(counter, "resourceType", ResourceType.Gems); Set(counter, "valueText", text);
            Call(counter, "Start");
            Check("Initial Gems text", text.text == "0");
            resources.AddResource(ResourceType.Gems, 25);
            Check("Earned Gems immediate", text.text == "25");
            resources.SpendResource(ResourceType.Gems, 5);
            Check("Spent Gems immediate", text.text == "20");
            resources.RestoreResources(new List<ResourceSave> { new ResourceSave { type = ResourceType.Gems, amount = 7 } });
            Check("Restored Gems immediate", text.text == "7");
            Call(counter, "OnDestroy");

            var iconObject = new GameObject("Plus", typeof(RectTransform), typeof(Image));
            iconObject.transform.SetParent(root.transform);
            var icon = iconObject.GetComponent<Image>();
            var spot = root.AddComponent<BuildingSpot>();
            Set(spot, "plusImage", icon); Call(spot, "Awake"); Set(spot, "waveManager", manager);
            foreach (int required in new[] { 3, 6 })
            {
                Set(spot, "requiredWave", required);
                session.RestoreState(new WaveSave { state = WaveState.Result, number = required - 1 });
                Call(spot, "UpdateSpotVisual");
                Check("Locked grey at " + required, !spot.IsAvailable && icon.color.r == .55f);
                session.RestoreState(new WaveSave { state = WaveState.Result, number = required });
                Call(spot, "UpdateSpotVisual");
                Check("Unlocked after wave " + required, spot.IsAvailable && icon.color == Color.white);
                session.RestoreState(new WaveSave { state = WaveState.Running, number = required + 1 });
                Check("Purchase blocked during wave " + required, !spot.IsAvailable);
            }
            Check("Debug UI defaults off", !DevDebugManager.DebugUIEnabled);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            instance.SetValue(null, oldResources);
            UnityEngine.Object.DestroyImmediate(catalog);
        }

        var menu = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Panels/BuildingActionMenu.prefab"));
        try
        {
            var centering = menu.GetComponent<MoveWorkerCentering>();
            var move = Get<RectTransform>(centering, "moveWorkerButton");
            var panel = Get<RectTransform>(centering, "menuPanel");
            Check("Prefab centering references", move != null && panel != null && Get<GameObject>(centering, "upgradeButton") != null);
            Check("No conflicting move parent layout", move.parent.GetComponent<LayoutGroup>() == null);
            var original = move.anchoredPosition;
            for (int i = 0; i < 20; i++)
            {
                centering.Refresh(true); centering.Refresh(true);
                Check("Move centered " + i, Mathf.Abs(move.TransformPoint(move.rect.center).x - panel.TransformPoint(panel.rect.center).x) < .01f);
                Call(centering, "OnDisable");
                Check("No reopen drift " + i, move.anchoredPosition == original);
            }
            centering.Refresh(true); centering.Refresh(false);
            Check("Between waves restores position", move.anchoredPosition == original);
        }
        finally { UnityEngine.Object.DestroyImmediate(menu); }
    }

    private static void VerifyAssets()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Check("No missing prefab scripts: " + path, asset.GetComponentsInChildren<Transform>(true).All(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) == 0));
        }
        var s2 = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Panels/S2_WaveNeedsPanel.prefab");
        Check("S2 prefab binder removed", s2.GetComponentsInChildren<S2LiveSatisfactionBinder>(true).Length == 0);
        Check("S2 prefab satisfaction hidden", !s2.transform.Find("Header/SatisfactionSection").gameObject.activeSelf);
        var scroll = s2.GetComponentInChildren<ScrollRect>(true);
        Check("Scroll references and vertical direction", scroll.content != null && scroll.viewport != null && scroll.vertical && !scroll.horizontal);
        foreach (var resolution in new[] { new Vector2(2400, 1080), new Vector2(1600, 720),
            new Vector2(2340, 1080), new Vector2(2160, 1080), new Vector2(1920, 1080) })
        {
            // MatchWidthOrHeight=.5: geometric mean of the width/height scale factors.
            // Geometry only; this deliberately makes no claim about rendered text or island occlusion.
            float scale = Mathf.Sqrt(resolution.x / 2400f * resolution.y / 1080f);
            var canvas = new GameObject("Isolated layout canvas", typeof(RectTransform), typeof(Canvas));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var canvasRect = (RectTransform)canvas.transform;
            canvasRect.sizeDelta = resolution / scale;
            try
            {
                var instance = UnityEngine.Object.Instantiate(s2, canvas.transform, false);
                var rect = (RectTransform)instance.transform;
                var viewport = instance.GetComponentInChildren<ScrollRect>(true).viewport;
                var corners = new Vector3[4]; rect.GetWorldCorners(corners);
                Check("S2 stable width " + resolution, Mathf.Abs(rect.rect.width - 820) < .01f);
                Check("S2 right edge " + resolution, Mathf.Abs(corners[2].x - canvasRect.rect.xMax) < .01f);
                viewport.GetWorldCorners(corners);
                Check("Viewport top gap " + resolution, Mathf.Abs(canvasRect.rect.yMax - corners[2].y - 110) < .01f);
                Check("Viewport bottom margin " + resolution, Mathf.Abs(corners[0].y - canvasRect.rect.yMin - 20) < .01f);
                Check("Cards fit viewport width " + resolution, viewport.rect.width >= 785);
            }
            finally { UnityEngine.Object.DestroyImmediate(canvas); }
        }
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        var roots = scene.GetRootGameObjects();
        Check("Scene no missing scripts", roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).All(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) == 0));
        var gems = roots.SelectMany(r => r.GetComponentsInChildren<ResourceCounter>(true)).Where(c => Get<ResourceType>(c, "resourceType") == ResourceType.Gems).ToArray();
        Check("One Gems counter and TMP reference", gems.Length == 1 && Get<TMP_Text>(gems[0], "valueText") != null);
        var spots = roots.SelectMany(r => r.GetComponentsInChildren<BuildingSpot>(true)).ToArray();
        Check("Two construction spots", spots.Length == 2);
        foreach (var spot in spots)
            Check("Spot references " + spot.name, Get<Image>(spot, "plusImage") != null && spot.S9Window != null && spot.buildingPrefabs.All(p => p != null));
        Check("Pool threshold", spots.Single(s => s.AreaTitle == "Pool").RequiredWave == 3);
        Check("Bungalow threshold", spots.Single(s => s.AreaTitle == "Bungalow").RequiredWave == 6);
        var panel = roots.SelectMany(r => r.GetComponentsInChildren<WaveNeedsPanel>(true)).Single();
        Check("Scene S2 binder removed", panel.GetComponent<S2LiveSatisfactionBinder>() == null);
        Check("Scene S2 satisfaction hidden", !panel.transform.Find("Header/SatisfactionSection").gameObject.activeSelf);
        var s4 = roots.SelectMany(r => r.GetComponentsInChildren<S4FigmaResultsUI>(true)).Single();
        Check("S4 satisfaction retained", Get<TMP_Text>(s4, "satisfactionText") != null);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
    }
}
