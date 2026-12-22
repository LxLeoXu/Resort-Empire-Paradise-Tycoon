using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// SCRUM-708: start animation of the game logo, played over the game on every launch; a tap fades the logo out as it looks then.
// Built at runtime from Assets/Resources/GameIntro (sprites + intro.json exported by the art tools): no prefab, no scene edit.
// The timeline is the approved GIF's (intro_r7): times in seconds, positions in reference px (2400 x 1080 stage, y down)
// or logo px (intro.json "parts", y down). Rotations in the data are clockwise on screen.
public sealed class GameIntro : MonoBehaviour, IPointerDownHandler
{
    private const string Folder = "GameIntro";
    private const float StageW = 2400f, StageH = 1080f;
    private const float FromBlack = 0.30f, LogoOut = 0.30f, BgOutDelay = 0.20f, BgOut = 0.55f;
    // The intro was designed in gamma space and the project blends in linear: light overlays get alpha^p (p > 1), the hut's shadow p < 1.
    // Measured against the GIF frames (cap/b3_pow.py): 1.25 for the sky light (sun glow, rays, haze), 1.45 for the light on the sea.
    // Dark contours fading over the bright scene look thinner in linear blending: the contours' alpha ramps and the logo's exit fade
    // get ^0.65 (no effect at rest, where the alpha is 1).
    private const float LightAlphaPow = 1.25f, SeaLightAlphaPow = 1.45f, ShadowAlphaPow = 0.9f, DarkFadePow = 0.65f;
    private static readonly int AlphaPowId = Shader.PropertyToID("_AlphaPow"), RectId = Shader.PropertyToID("_Rect"), FxId = Shader.PropertyToID("_Fx"),
        SrcBlendId = Shader.PropertyToID("_SrcBlend");
    // The sound is one clip on this timeline, started after the slow first frames of a launch. The picture then follows what is heard:
    // it runs up to a third faster or slower until they meet, because a jump in the sound would be noticed.
    private const float SoundFrom = 0.10f, Follow = 3f, MaxFollow = 0.35f;
    private const int CaptureLayer = 5;                    // UI: the only layer the snapshot camera sees

    public static bool Playing { get; private set; }
    private static bool played;

    [Serializable] private sealed class Cloud { public float x, y, k; }
    [Serializable] private sealed class Glint { public float x, y, w, phase; }
    [Serializable] private sealed class Glitter { public float dx, dy, w, thick; }
    [Serializable] private sealed class Part { public string name, group, part; public int index; public float[] rect, pivot; }
    [Serializable] private sealed class Data
    {
        public float[] logoSize, logoPos, sun, waterCenter, hutBase, isletPivot, word, glass, exitRect;
        public float logoScale, horizon, cloudSpeed, exitTime, flagLength, flagWave;
        public Cloud[] clouds; public Glint[] glints; public Glitter[] glitter; public Part[] parts;
    }
    private sealed class El { public RectTransform rt; public Image img; public Material mat; public Part part; }

    private static readonly (float t0, float dur, float s0, float s1, bool ambient)[] Ripples =
        { (0.26f, 1.0f, 0.95f, 1.45f, false), (0.64f, 1.0f, 0.95f, 1.45f, false), (1.70f, 1.6f, 0.97f, 1.20f, true), (3.15f, 1.6f, 0.97f, 1.20f, true) };
    private static readonly (float t0, float x, float y)[] Sparkles = { (2.45f, 0.10f, 0.50f), (2.62f, 0.83f, 0.47f), (2.80f, 0.70f, 0.90f) };

    private Data d;
    private readonly Dictionary<string, Sprite> sprites = new();
    private readonly List<Material> materials = new();
    private readonly List<El> parts = new(), clouds = new(), glints = new(), glitter = new(), ripples = new(), puffs = new(), sparkles = new();
    private CanvasGroup group;
    private RectTransform bg, logoLayer;
    private El rays, glow, reflect, black, shadow, sweep, glass, exitLogo, islet;
    private Material lightMat, snapMat;
    private float ambientT, logoT, pushFrozenAt = -1f, skipAt = -1f;
    private bool started, sounding;
    private GameObject capture;                            // camera + canvas with a copy of the logo, alive for the one frame it renders
    private RenderTexture snapRT;
    private RawImage snap;
    private int captureFrame;
    private bool snapReady;                                // the capture camera has rendered into snapRT

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        played = false; Playing = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (played || FindFirstObjectByType<WaveManager>() == null) return;
        played = true;
        if (DevDebugManager.SkipGameIntro) return;         // the "skip game intro" checkbox on _DevDebugManager (Editor / dev builds)
        new GameObject("GameIntro", typeof(RectTransform)).AddComponent<GameIntro>();
    }

    private void Awake()
    {
        var json = Resources.Load<TextAsset>(Folder + "/intro");
        var baseMat = Resources.Load<Material>(Folder + "/IntroUI");
        foreach (var s in Resources.LoadAll<Sprite>(Folder)) sprites[s.name] = s;
        if (json == null || baseMat == null || sprites.Count == 0) { Debug.LogError("GameIntro: Resources/GameIntro is incomplete."); Destroy(gameObject); return; }
        d = JsonUtility.FromJson<Data>(json.text);
        Build(baseMat);
        Playing = true;
        Apply();
    }

    private void Update()
    {
        if (!started) { started = true; return; }       // the first rendered frame shows t = 0 (launch black)
        if (capture != null && (snapReady || Time.frameCount > captureFrame + 2)) EndCapture();
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        float heard = GameAudio.IntroHeard;
        if (heard >= 0f && skipAt < 0f) dt *= 1f + Mathf.Clamp(Follow * (heard - logoT), -MaxFollow, MaxFollow);
        ambientT += dt; logoT += dt;
        if (!sounding && logoT >= SoundFrom) { sounding = true; GameAudio.PlayIntro(logoT); }
        Apply();
        if (logoT >= d.exitTime + BgOutDelay + BgOut) Finish();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (logoT >= d.exitTime) return;
        skipAt = logoT;                                   // the logo freezes as it is and leaves from there (not the finished one)
        pushFrozenAt = ambientT;                          // the background keeps its zoom
        logoT = d.exitTime;
        sounding = true;                                  // tapped before the sound began: it stays silent
        GameAudio.FadeIntro(LogoOut);
        Apply();
        Capture();
    }

    // Faded part by part, the overlaps would show through (dark contours behind the letters, the islet behind the hut), so the
    // posed logo is copied onto a camera canvas that renders it once into a texture this frame; from the next frame that one
    // image fades instead of the live logo. Without a render texture the parts fade themselves (the fallback in Apply).
    private void Capture()
    {
        var main = GetComponent<Canvas>();
        int w = Mathf.RoundToInt(main.pixelRect.width), h = Mathf.RoundToInt(main.pixelRect.height);
        if (w < 8 || h < 8 || !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGB32)) return;
        // URP needs a depth buffer on a camera's target, without one the frame logs two render pass errors
        snapRT = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "GameIntro logo" };
        if (!snapRT.Create()) { Destroy(snapRT); snapRT = null; return; }

        capture = new GameObject("GameIntroCapture");
        capture.transform.position = new Vector3(0f, 0f, -100000f);      // far from the world, so it sees nothing but its canvas
        var cam = capture.AddComponent<Camera>();
        cam.orthographic = true; cam.nearClipPlane = 0.01f; cam.farClipPlane = 10f; cam.depth = -100f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.clear; cam.cullingMask = 1 << CaptureLayer;
        cam.allowHDR = false; cam.allowMSAA = false; cam.useOcclusionCulling = false; cam.targetTexture = snapRT;
        var cv = new GameObject("Canvas", typeof(RectTransform)) { layer = CaptureLayer };
        cv.transform.SetParent(capture.transform, false);
        var canvas = cv.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1f;
        canvas.scaleFactor = main.scaleFactor;                            // same pixels, same layout as the live logo
        var copy = Instantiate(logoLayer.gameObject, cv.transform, false);
        foreach (var tr in copy.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = CaptureLayer;
        captureFrame = Time.frameCount;
        UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += OnCaptureRendered;

        var go = new GameObject("logo_snapshot", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        var rt = (RectTransform)go.transform; rt.SetParent(logoLayer.parent, false); Stretch(rt);
        rt.SetSiblingIndex(logoLayer.GetSiblingIndex() + 1);
        snap = go.GetComponent<RawImage>();
        snap.raycastTarget = false; snap.texture = snapRT; snap.material = snapMat; snap.enabled = false;
    }

    private void OnCaptureRendered(UnityEngine.Rendering.ScriptableRenderContext context, Camera cam)
    {
        if (capture != null && cam.gameObject == capture) snapReady = true;
    }

    // the snapshot replaces the live logo, or if the camera never rendered (2 frames) the live parts fade instead
    private void EndCapture()
    {
        UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= OnCaptureRendered;
        var cam = capture.GetComponent<Camera>();
        cam.targetTexture = null;                         // a camera torn down with its target releases that texture
        capture.SetActive(false); Destroy(capture); capture = null;
        if (snapReady) { logoLayer.gameObject.SetActive(false); snap.enabled = true; return; }
        Destroy(snap.gameObject); snap = null;
        snapRT.Release(); Destroy(snapRT); snapRT = null;
    }

    private void OnDestroy()
    {
        Playing = false;
        foreach (var m in materials) if (m != null) Destroy(m);
        UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= OnCaptureRendered;
        if (capture != null) Destroy(capture);
        if (snapRT != null) { snapRT.Release(); Destroy(snapRT); }
        var textures = new HashSet<Texture2D>();
        foreach (var s in sprites.Values) if (s != null && s.texture != null) textures.Add(s.texture);
        foreach (var tex in textures) Resources.UnloadAsset(tex);
    }

    private void Finish()
    {
        enabled = false; Playing = false;
        foreach (var img in GetComponentsInChildren<Image>(true)) { img.enabled = false; img.sprite = null; }
        if (snap != null) { snap.enabled = false; snap.texture = null; }
        Destroy(gameObject);
    }

    // ---------------------------------------------------------------- build

    private void Build(Material baseMat)
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32500;                       // above SaveRecoveryTestPanel (32000) and everything else
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(StageW, StageH);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;   // the 2400 x 1080 stage always fits, sky and sea fill the rest
        gameObject.AddComponent<GraphicRaycaster>();

        lightMat = Mat(baseMat, null, LightAlphaPow);
        var shadowMat = Mat(baseMat, null, ShadowAlphaPow);
        var seaMat = Mat(baseMat, null, SeaLightAlphaPow);
        snapMat = Mat(baseMat, "_SNAP", 1f);                       // premultiplied render texture
        snapMat.SetFloat(SrcBlendId, (float)UnityEngine.Rendering.BlendMode.One);
        var root = Node("Root", transform, true);
        group = root.gameObject.AddComponent<CanvasGroup>();
        var blocker = Add(root, "Blocker", null, null); Stretch(blocker.rt); blocker.img.color = Color.clear; blocker.img.raycastTarget = true;

        bg = Node("Background", root, true);
        float hz = Mathf.Floor(d.horizon);                 // whole px like the art tools: no half-covered row at the horizon
        var sky = Add(bg, "sky", "sky", null); Stretch(sky.rt, 0.5f, 1f); sky.rt.offsetMin = new Vector2(0, StageH / 2 - hz);
        var sunStage = Node("Sky", bg, false);
        rays = Add(sunStage, "rays", "sun_rays", lightMat); Native(rays, 0.5f, 0.5f); At(rays.rt, d.sun[0], d.sun[1]);
        glow = Add(sunStage, "glow", "sun_glow", lightMat); Native(glow, 0.5f, 0.5f); At(glow.rt, d.sun[0], d.sun[1]);
        var disk = Add(sunStage, "disk", "sun_disk", null); Native(disk, 0.5f, 0.5f); At(disk.rt, d.sun[0], d.sun[1]);
        for (int i = 0; i < d.clouds.Length; i++) { var c = Add(sunStage, "cloud" + i, "cloud" + i, null); Native(c, 0f, 0f); clouds.Add(c); }
        var sea = Add(bg, "sea", "sea", null); Stretch(sea.rt, 0f, 0.5f); sea.rt.offsetMax = new Vector2(0, StageH / 2 - hz);
        var seaStage = Node("Sea", bg, false);
        reflect = Add(seaStage, "reflect", "sun_reflect", seaMat); Native(reflect, 0.5f, 0.5f); At(reflect.rt, d.sun[0], hz + 140f);
        var haze = Add(seaStage, "haze", "haze", lightMat); Box(haze.rt, 8000f, 96f, 4000f, 48f); At(haze.rt, StageW / 2, hz);
        for (int i = 0; i < d.glitter.Length; i++)
        {
            var g = d.glitter[i]; float w = g.w * 1.15f;
            var e = Add(seaStage, "glitter" + i, "glitter", seaMat); Box(e.rt, w, 14f * g.thick, 0f, 0f); At(e.rt, d.sun[0] + g.dx - w / 2, d.horizon + g.dy - 2f); glitter.Add(e);
        }
        foreach (var g in d.glints) { var e = Add(seaStage, "glint", "glint", seaMat); Box(e.rt, g.w, 12f, 0f, 0f); At(e.rt, g.x, g.y); glints.Add(e); }

        black = Add(root, "FromBlack", null, null); Stretch(black.rt);

        logoLayer = Node("LogoLayer", root, false);
        var logo = Node("Logo", logoLayer, false);
        logo.anchorMin = logo.anchorMax = logo.pivot = new Vector2(0, 1);
        logo.sizeDelta = new Vector2(d.logoSize[0], d.logoSize[1]);
        logo.anchoredPosition = new Vector2(d.logoPos[0], -d.logoPos[1]);
        logo.localScale = new Vector3(d.logoScale, d.logoScale, 1);
        foreach (var r in Ripples) { var e = Add(logo, "ripple", "ripple", lightMat); Native(e, 0.5f, 0.5f); At(e.rt, d.waterCenter[0], d.waterCenter[1]); ripples.Add(e); }
        exitLogo = Add(logo, "logo_exit", "logo_exit", null); Box(exitLogo.rt, d.exitRect[2], d.exitRect[3], 0f, 0f); At(exitLogo.rt, d.exitRect[0], d.exitRect[1]);
        foreach (var p in d.parts)
        {
            bool wave = p.name == "flag" || p.name == "flag_back";
            var e = Add(logo, p.name, p.name, wave ? Mat(baseMat, "_WAVE", 1f) : null); e.part = p;
            Box(e.rt, p.rect[2], p.rect[3], p.pivot[0] - p.rect[0], p.pivot[1] - p.rect[1]);
            if (wave) e.mat.SetVector(RectId, new Vector4(p.rect[0], p.rect[1], p.rect[2], p.rect[3]));
            parts.Add(e);
            if (p.name == "islet") { islet = e; shadow = Add(logo, "shadow", "cshadow", shadowMat); Native(shadow, 0.5f, 0.5f); }
            if (p.name == "hut")
                for (int i = 0; i < 4; i++) { var f = Add(logo, "puff", "puff", null); Native(f, 0.5f, 22f / 40f); puffs.Add(f); }
            if (p.name == "p7_face")
            {
                sweep = Add(logo, "shine", "word_mask", Mat(baseMat, "_SWEEP", LightAlphaPow));
                Box(sweep.rt, d.word[2], d.word[3], 0f, 0f); At(sweep.rt, d.word[0], d.word[1]);
                sweep.mat.SetVector(RectId, new Vector4(d.word[0], d.word[1], d.word[2], d.word[3]));
            }
        }
        glass = Add(logo, "window_glint", "glass_mask", Mat(baseMat, "_GLINT", LightAlphaPow));
        Box(glass.rt, d.glass[2], d.glass[3], 0f, 0f); At(glass.rt, d.glass[0], d.glass[1]);
        glass.mat.SetVector(RectId, new Vector4(0, 0, d.glass[2], d.glass[3]));
        foreach (var s in Sparkles)
        {
            var e = Add(logoLayer, "sparkle", "sparkle", lightMat); Native(e, 0.5f, 0.5f);
            At(e.rt, d.logoPos[0] + s.x * d.logoSize[0] * d.logoScale, d.logoPos[1] + s.y * d.logoSize[1] * d.logoScale); sparkles.Add(e);
        }
    }

    private Material Mat(Material baseMat, string keyword, float alphaPow)
    {
        var m = new Material(baseMat) { name = "GameIntro " + (keyword ?? "p" + alphaPow.ToString(System.Globalization.CultureInfo.InvariantCulture)) };
        if (keyword != null) m.EnableKeyword(keyword);
        m.SetFloat(AlphaPowId, alphaPow);
        materials.Add(m);
        return m;
    }

    private static RectTransform Node(string name, Transform parent, bool stretch)
    {
        var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rt.SetParent(parent, false);
        if (stretch) Stretch(rt);
        else { rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(StageW, StageH); }
        return rt;
    }

    private El Add(Transform parent, string name, string sprite, Material mat)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.raycastTarget = false;
        if (sprite != null)
        {
            if (!sprites.TryGetValue(sprite, out var s)) Debug.LogError("GameIntro: missing sprite " + sprite);
            img.sprite = s;
        }
        else img.color = Color.black;
        if (mat != null) img.material = mat;
        return new El { rt = rt, img = img, mat = mat };
    }

    private static void Stretch(RectTransform rt, float yMin = 0f, float yMax = 1f)
    {
        rt.anchorMin = new Vector2(0, yMin); rt.anchorMax = new Vector2(1, yMax);
        rt.offsetMin = rt.offsetMax = Vector2.zero; rt.pivot = new Vector2(0.5f, 0.5f);
    }

    // size in px of the parent's space, pivot in px from the box's top-left (y down); positions are then the pivot's
    private static void Box(RectTransform rt, float w, float h, float px, float py)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.sizeDelta = new Vector2(w, h);
        rt.pivot = new Vector2(w > 0 ? px / w : 0.5f, h > 0 ? 1f - py / h : 0.5f);
    }

    private static void Native(El e, float fx, float fy)
    {
        // size in source px: a texture shrunk by its import Max Size keeps its world size through a lower pixelsPerUnit (the art is 100)
        var r = e.img.sprite != null ? e.img.sprite.rect.size * (100f / e.img.sprite.pixelsPerUnit) : Vector2.one;
        Box(e.rt, r.x, r.y, fx * r.x, fy * r.y);
    }

    private static void At(RectTransform rt, float x, float y) => rt.anchoredPosition = new Vector2(x, -y);

    private static void Show(El e, float alpha)
    {
        bool on = alpha > 0f;
        if (e.img.enabled != on) e.img.enabled = on;
        if (on) e.img.color = new Color(1, 1, 1, Mathf.Min(alpha, 1f));
    }

    // ---------------------------------------------------------------- timeline

    private void Apply()
    {
        float a = ambientT, t = logoT, ex = d.exitTime;
        float rise = Eoc(a / 1.3f);                                         // sunrise with the light from black

        float pushT = pushFrozenAt >= 0f ? Mathf.Min(pushFrozenAt, ex) : Mathf.Min(a, ex);
        bg.localScale = Vector3.one * (1f + 0.03f * Eios(pushT / ex));     // slow push-in on the background, the logo stays: depth
        rays.rt.localEulerAngles = new Vector3(0, 0, -4f * a);
        Show(rays, 0.2f + 0.8f * Eoc((a - 0.1f) / 1.3f));
        float gs = (0.80f + 0.20f * rise) * (1f + 0.04f * Mathf.Sin(2f * Mathf.PI * a / 4f));
        glow.rt.localScale = new Vector3(gs, gs, 1);
        Show(glow, 0.5f + 0.5f * rise);
        for (int i = 0; i < clouds.Count; i++)
        {
            var c = d.clouds[i];
            At(clouds[i].rt, c.x - 6f * c.k + d.cloudSpeed * c.k * a, c.y - 10f * c.k);   // bigger = nearer = faster
        }
        float sh = Mathf.Sin(2f * Mathf.PI * a / 1.7f);
        reflect.rt.localScale = new Vector3(1f + 0.06f * sh, 1f, 1f);
        Show(reflect, (0.925f + 0.075f * Mathf.Sin(2f * Mathf.PI * a / 1.7f + 1.1f)) * (0.6f + 0.4f * rise));
        for (int i = 0; i < glitter.Count; i++)
            Show(glitter[i], (0.30f + 0.40f * Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * 0.9f * a + 1.7f * i))) * (0.5f + 0.5f * rise));
        for (int i = 0; i < glints.Count; i++)
            Show(glints[i], 0.35f + 0.35f * Mathf.Sin(2f * Mathf.PI * 0.6f * a + d.glints[i].phase));
        // soft open from the launch black (gamma-space fade: displayed = e * picture)
        float open = a < FromBlack ? 1f - Mathf.Pow(Eoc(a / FromBlack), 2.2f) : 0f;
        black.img.enabled = open > 0f;
        black.img.color = new Color(0, 0, 0, open);

        // exit: the logo leaves first as one image (part by part the contours would show through the faces), then the background.
        // The image is the pre-rendered logo at rest, or after a tap the logo as it looked then: posed at skipAt, see Capture.
        bool exiting = t >= ex, skipped = skipAt >= 0f, live = !exiting || skipped;
        float pose = skipped ? skipAt : t;                                  // the logo's own time, frozen by a tap
        float la = exiting ? 1f - Eios((t - ex) / LogoOut) : 1f, fade = Mathf.Pow(la, DarkFadePow);
        logoLayer.localScale = Vector3.one * (exiting ? 1f + 0.06f * Eoc((t - ex) / LogoOut) : 1f);
        group.alpha = exiting ? 1f - Eios((t - ex - BgOutDelay) / BgOut) : 1f;
        Show(exitLogo, exiting && !skipped ? fade : 0f);
        if (snap != null) { snap.color = new Color(1f, 1f, 1f, fade); snap.rectTransform.localScale = logoLayer.localScale; }

        for (int i = 0; i < Ripples.Length; i++)
        {
            var r = Ripples[i]; float u = (pose - r.t0) / r.dur;
            bool on = u >= 0f && u <= 1f;
            if (on) ripples[i].rt.localScale = Vector3.one * (r.s0 + (r.s1 - r.s0) * Eoc(u));
            Show(ripples[i], !on ? 0f : la * (r.ambient ? 0.30f * Mathf.Sin(Mathf.PI * Mathf.Min(u / 0.25f, 1f) / 2f) * Mathf.Pow(1f - u, 1.5f) : 0.85f * (1f - u) * (1f - u)));
        }

        foreach (var e in parts)
        {
            if (!live) { Show(e, 0f); continue; }
            State(e.part, pose, out float sx, out float sy, out float rot, out float dx, out float dy, out float al);
            if (Mathf.Min(sx, sy) <= 0.001f) al = 0f;
            al *= la;                                                       // below 1 only in the fallback (no snapshot)
            Show(e, e.part.group == "pback" || e.part.group == "eback" ? Mathf.Pow(al, DarkFadePow) : al);
            if (al <= 0f) continue;
            e.rt.anchoredPosition = new Vector2(e.part.pivot[0] + dx, -(e.part.pivot[1] + dy));
            e.rt.localScale = new Vector3(sx, sy, 1f);
            e.rt.localEulerAngles = new Vector3(0, 0, -rot);
            if (e.mat != null) e.mat.SetVector(FxId, new Vector4(e.part.pivot[0], d.flagLength, d.flagWave, pose));
        }

        // the falling hut's shadow grows on the grass and melts into the art after the landing
        if (live && pose >= 0.40f && pose <= 0.92f)
        {
            State(islet.part, pose, out float isx, out float isy, out _, out _, out float idy, out _);
            float u = Clamp01((pose - 0.40f) / 0.24f), g = 0.70f + 0.30f * u * u;
            Show(shadow, la * 0.34f * (0.30f + 0.70f * u * u) * Clamp01((pose - 0.40f) / 0.04f) * (1f - Eios((pose - 0.64f) / 0.28f)));
            At(shadow.rt, d.isletPivot[0] + (d.hutBase[0] - d.isletPivot[0]) * isx, d.isletPivot[1] + (d.hutBase[1] - d.isletPivot[1]) * isy + idy);
            shadow.rt.localScale = new Vector3(g * isx, g * isy, 1f);
        }
        else Show(shadow, 0f);

        // two sand puffs per side where the walls touch down
        for (int i = 0; i < puffs.Count; i++)
        {
            int side = i < 2 ? -1 : 1, j = i % 2;
            float u = (pose - 0.64f - 0.035f * j) / 0.48f;
            if (!live || u < 0f || u > 1f) { Show(puffs[i], 0f); continue; }
            float v = Clamp01((u - 0.2f) / 0.8f), e = Eoc(u), s = (0.75f + 0.70f * e) * (1f - 0.28f * j);
            Show(puffs[i], la * 0.95f * (1f - v * v * (3f - 2f * v)) * (1f - 0.2f * j));
            At(puffs[i].rt, d.hutBase[0] + side * (84f + (46f + 26f * j) * e), d.hutBase[1] + 2f - (10f + 10f * j) * e);
            puffs[i].rt.localScale = new Vector3(side * s, s, 1f);
        }

        // one light sweep across PARADISE (the band's centre height is the word's top + half its height, unscaled, as designed)
        float su = (pose - 2.25f) / 0.7f;
        if (live && su >= 0f && su <= 1f)
        {
            float x0 = d.logoPos[0] + d.word[0] * d.logoScale - 120f, x1 = x0 + d.word[2] * d.logoScale + 240f;
            float cx = x0 + (x1 - x0) * Eios(su), cy = d.logoPos[1] + d.word[1] + d.word[3] / 2f;
            sweep.mat.SetVector(FxId, new Vector4((cx - d.logoPos[0]) / d.logoScale, (cy - d.logoPos[1]) / d.logoScale, 130f / d.logoScale, 0f));
            Show(sweep, la);
        }
        else Show(sweep, 0f);

        // a glint slides across the hut's round window
        float wu = (pose - 3.00f) / 0.48f;
        if (live && wu >= 0f && wu <= 1f)
        {
            glass.mat.SetVector(FxId, new Vector4((-0.15f + 1.3f * Eios(wu)) * (d.glass[2] + d.glass[3]) * 0.70710678f, 0, 0, 0));
            Show(glass, la);
        }
        else Show(glass, 0f);

        for (int i = 0; i < Sparkles.Length; i++)
        {
            float u = (pose - Sparkles[i].t0) / 0.45f;
            bool on = live && u >= 0f && u <= 1f;
            if (on) { float s = Mathf.Sin(Mathf.PI * u) * 0.75f; sparkles[i].rt.localScale = new Vector3(s, s, 1f); sparkles[i].rt.localEulerAngles = new Vector3(0, 0, -90f * u); }
            Show(sparkles[i], on ? la : 0f);
        }
    }

    // (scale x, scale y, rotation clockwise in degrees, dx, dy in logo px, alpha) of a logo part at time t
    private static void State(Part p, float t, out float sx, out float sy, out float rot, out float dx, out float dy, out float al)
    {
        sx = sy = 1f; rot = dx = dy = 0f; al = 1f;
        if (p.group == "pback" || p.group == "pface")    // letters pop left to right with an alternating tilt that settles
        {
            float t0 = 1.00f + p.index * 0.06f, u = (t - t0) / 0.5f;
            sx = sy = 0.2f + 0.8f * Eob(u, 2.0f);
            rot = Spring(t - t0, p.index % 2 == 1 ? 6f : -6f, 1.5f, 5.0f);
            dy = 0.22f * 240f * (1f - Eoc(u));
            al = Clamp01((t - t0) / 0.04f);
            return;
        }
        switch (p.part)
        {
            case "water":
                sx = sy = 0.35f + 0.65f * Eoc((t - 0.10f) / 0.55f); al = Clamp01((t - 0.10f) / 0.25f); break;
            case "islet":                                 // surfaces from the ring: grows flat-first, rises a little, jelly settle
            {
                float g = Eoc((t - 0.18f) / 0.40f), q = Squash(t - 0.42f, 0.08f, 2.4f, 7.0f);
                sx = g * (1f + q); sy = g * (0.55f + 0.45f * g) * (1f - q); dy = 22f * (1f - g); al = Clamp01((t - 0.18f) / 0.10f); break;
            }
            case "hut":
            case "pole":                                  // drops onto the islet (gravity), lands with a squash on its base
            {
                float u = Clamp01((t - 0.40f) / 0.24f);
                if (t >= 0.64f) { float q = Squash(t - 0.64f, 0.13f, 2.6f, 8.0f); sx = 1f + q; sy = 1f - q; }
                else { sx = 0.95f; sy = 1.06f; }
                dy = -110f * (1f - u * u); al = Clamp01((t - 0.40f) / 0.04f); break;
            }
            case "flag":                                  // unfurls from the pole; the cloth waves in the shader and breathes in width
            {
                float u = (t - 0.80f) / 0.35f;
                sx = Eob(u, 2.0f) * (1f + 0.035f * Mathf.Sin(2f * Mathf.PI * 0.7f * t)); sy = 0.6f + 0.4f * Eoc(u); al = Clamp01((t - 0.80f) / 0.03f); break;
            }
            case "palm":                                  // springs up from its base, height leads, width follows
            {
                float g = Eob((t - 0.52f) / 0.45f, 1.5f);
                rot = Spring(t - 0.52f, -16f, 1.4f, 3.2f) + 1.2f * Mathf.Sin(2f * Mathf.PI * t / 3.2f);
                sx = g * (0.72f + 0.28f * Eoc((t - 0.58f) / 0.40f)); sy = g; al = Clamp01((t - 0.52f) / 0.04f); break;
            }
            case "bushL":
            case "bushR":
            {
                float t0 = p.part == "bushL" ? 0.78f : 0.86f;
                sx = sy = Eob((t - t0) / 0.35f, 2.2f); al = Clamp01((t - t0) / 0.04f); break;
            }
            case "plank":                                 // swings in under the word
            {
                float u = (t - 1.62f) / 0.6f;
                sx = sy = 0.9f + 0.1f * Eoc(u); rot = Spring(t - 1.62f, -7f, 1.3f, 3.0f);
                dy = -50f * (1f - Eob(u, 1.4f)); al = Clamp01((t - 1.62f) / 0.03f); break;
            }
        }
    }

    private static float Clamp01(float t) => t < 0f ? 0f : t > 1f ? 1f : t;
    private static float Eoc(float t) { t = 1f - Clamp01(t); return 1f - t * t * t; }
    private static float Eob(float t, float s) { t = Clamp01(t) - 1f; return 1f + (s + 1f) * t * t * t + s * t * t; }
    private static float Eios(float t) => -(Mathf.Cos(Mathf.PI * Clamp01(t)) - 1f) / 2f;
    private static float Spring(float t, float amp, float freq, float damp) => t <= 0f ? 0f : amp * Mathf.Exp(-damp * t) * Mathf.Cos(2f * Mathf.PI * freq * t);
    private static float Squash(float t, float amp, float freq, float damp) => Spring(t, amp, freq, damp);
}
