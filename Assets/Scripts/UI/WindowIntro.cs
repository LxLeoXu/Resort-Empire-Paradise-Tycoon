
using System;
using UnityEngine;

// Otvorenie okna: okno naskočí a jeho časti sa ukážu jedna za druhou. Tlačidlá fungujú od začiatku.
public sealed class WindowIntro : MonoBehaviour
{
    [Serializable]
    private sealed class Group
    {
        [Tooltip("Vypnuté časti sa preskočia, ďalšie na ne nečakajú. S CanvasGroup sa časť aj rozsvieti.")]
        public RectTransform[] parts;
        [Tooltip("Kedy po otvorení príde prvá časť.")]
        public float at;
        [Tooltip("O koľko neskôr príde každá ďalšia.")]
        public float step;
        [Tooltip("Veľkosť, z ktorej časť narastie na 1.")]
        public float fromScale = 0.94f;
    }

    private const float FadeSeconds = 0.12f;
    private const float WindowSeconds = 0.26f;
    private const float WindowFromScale = 0.9f;
    private const float PartSeconds = 0.26f;
    private const float CountAfter = 0.12f;
    private const float ScreenMargin = 24f;

    [Tooltip("Celé okno aj so stmavením pozadia.")]
    [SerializeField] private CanvasGroup content;
    [SerializeField] private RectTransform window;
    [SerializeField] private Group[] groups;

    private static int closedFrame = -10;
    private static bool JustClosed => Time.frameCount - closedFrame <= 1;

    private RectTransform screen;
    private float clock;
    private bool keepDim;

    public bool Playing { get; private set; }

    // Veľkosť okna sa počíta podľa celého root Canvasu,
    // nie podľa vnoreného SafeArea, ktorý môže byť užší než obrazovka.
    private float Fit => Mathf.Min(1f, (screen.rect.width - 2f * ScreenMargin) / window.rect.width);

    private void OnEnable()
    {
        var canvas = window.GetComponentInParent<Canvas>();

        screen = (RectTransform)canvas.rootCanvas.transform;

        clock = 0f;
        Playing = true;
        keepDim = JustClosed;
        content.alpha = keepDim ? 1f : 0f;
        window.localScale = Vector3.zero;
    }

    private void LateUpdate() => Advance(Mathf.Min(Time.unscaledDeltaTime, 0.05f));

    private void OnDisable()
    {
        closedFrame = Time.frameCount;
        Playing = false;
        content.alpha = 1f;
        window.localScale = Vector3.one * Fit;

        foreach (var group in groups)
            foreach (var part in group.parts)
                Put(part, 1f, 1f);
    }

    private void Advance(float delta)
    {
        float before = clock;
        clock += delta;

        if (before == 0f)
            keepDim |= JustClosed;

        Playing = before < WindowSeconds;

        if (Playing)
        {
            content.alpha = keepDim ? 1f : UiEase.Smooth(clock / FadeSeconds);

            window.localScale = Vector3.one *
                (Fit * Mathf.LerpUnclamped(
                    WindowFromScale,
                    1f,
                    UiEase.OutBack(clock / WindowSeconds)));
        }

        foreach (var group in groups)
        {
            float start = group.at;

            foreach (var part in group.parts)
            {
                if (!part.gameObject.activeSelf)
                    continue;

                if (before == 0f)
                {
                    foreach (var number in part.GetComponentsInChildren<RollingNumber>())
                        number.CountFromZero(start + CountAfter);
                }

                if (before < start + PartSeconds)
                {
                    Playing = true;

                    float t = (clock - start) / PartSeconds;

                    Put(
                        part,
                        Mathf.LerpUnclamped(group.fromScale, 1f, UiEase.OutBack(t)),
                        UiEase.Smooth(t));
                }

                start += group.step;
            }
        }
    }

    private static void Put(RectTransform part, float scale, float alpha)
    {
        part.localScale = Vector3.one * scale;

        if (part.TryGetComponent<CanvasGroup>(out var group))
            group.alpha = alpha;
    }
}
