using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

[RequireComponent(typeof(CanvasGroup))]
public class NextWavePanel : MonoBehaviour
{
    [Serializable]
    private sealed class NeedCount
    {
        public NeedType type;
        public GameObject root;
        public TMP_Text count;
    }

    [Header("Referencie")]
    [SerializeField] private WaveManager waveManager;
    [Tooltip("Ikona a počet hostí pre každú potrebu, v poradí zľava.")]
    [SerializeField] private NeedCount[] needs;

    [Header("Obnovovanie")]
    [Min(0.1f)] [SerializeField] private float refreshInterval = 0.5f;

    // Najmenšia medzera medzi panelom a tlačidlom Welcome guests.
    private const float ButtonGap = 28f;

    private RectTransform rect;
    private RectTransform welcomeButton;
    private float baseY;
    private CanvasGroup canvasGroup;
    private WaveSession session;
    private float timer;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;

        rect = (RectTransform)transform;
        baseY = rect.anchoredPosition.y;
        var welcome = FindFirstObjectByType<WelcomeGuestsVisibility>(FindObjectsInactive.Include);
        if (welcome != null) welcomeButton = (RectTransform)welcome.transform;

        if (waveManager == null)
            waveManager = FindFirstObjectByType<WaveManager>();

        SetVisible(false);
    }

    private void Start()
    {
        if (waveManager == null || waveManager.Session == null)
        {
            Debug.LogError("NextWavePanel: WaveManager not found.", this);
            enabled = false;
            return;
        }

        session = waveManager.Session;
        session.StateChanged += Refresh;
        Refresh();
    }

    private void OnDestroy()
    {
        if (session != null)
            session.StateChanged -= Refresh;
    }

    private void Update()
    {
        timer += Time.unscaledDeltaTime;
        if (timer < refreshInterval) return;
        timer = 0f;
        Refresh();
    }

    private void Refresh()
    {
        if (session == null) return;

        if (session.State == WaveState.Running)
        {
            SetVisible(false);
            return;
        }

        HashSet<NeedType> built = waveManager.GetBuiltBuildingNeeds();
        WaveDefinition wave = waveManager.GetUpcomingWave(built);
        if (wave == null)
        {
            SetVisible(false);
            return;
        }

        bool any = false;

        foreach (NeedCount need in needs)
        {
            int count = built.Contains(need.type) ? wave.GetCount(need.type) : 0;
            need.root.SetActive(count > 0);
            if (count <= 0) continue;

            need.count.text = count.ToString();
            any = true;
        }

        SetVisible(any);
        FitBesideButton();
    }

    private void OnRectTransformDimensionsChange() => FitBesideButton();

    // Na užších displejoch (16:9, tablet) sa panel zmenší, aby sa nedotkol tlačidla.
    // Panel má pivot vľavo dole a s tlačidlom spoločného rodiča.
    private void FitBesideButton()
    {
        if (welcomeButton == null || rect.rect.width <= 0f) return;

        float buttonLeft = welcomeButton.localPosition.x + welcomeButton.rect.xMin;
        float room = buttonLeft - ButtonGap - rect.localPosition.x;
        float scale = Mathf.Clamp(room / rect.rect.width, 0.5f, 1f);
        if (Mathf.Approximately(scale, rect.localScale.x)) return;

        rect.localScale = new Vector3(scale, scale, 1f);
        rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, baseY + rect.rect.height * (1f - scale) * 0.5f);
    }

    private void SetVisible(bool visible)
    {
        if (canvasGroup != null)
            canvasGroup.alpha = visible ? 1f : 0f;
    }
}
