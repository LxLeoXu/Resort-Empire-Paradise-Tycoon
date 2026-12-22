using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Bežiace zrýchlenie na karte potreby: odznak s odpočtom a pásiky idúce po ukazovateli.
// Čas berie z budovy, takže sedí s odznakom nad jej strechou.
[DisallowMultipleComponent]
public sealed class NeedCardBoost : MonoBehaviour
{
    [Header("Odznak")]
    [SerializeField] private RectTransform tagRoot;
    [SerializeField] private CanvasGroup tagGroup;
    [Tooltip("Kruh okolo blesku: koľko zrýchlenia ešte ostáva.")]
    [SerializeField] private Image ring;
    [SerializeField] private RectTransform bolt;
    [SerializeField] private TMP_Text label;
    [Tooltip("Iskričky, ktoré raz vyskočia pri zapnutí.")]
    [SerializeField] private Image[] sparks;

    [Header("Karta")]
    [Tooltip("Krátke bliknutie celej karty pri zapnutí.")]
    [SerializeField] private Image flash;
    [Tooltip("Pásiky na ukazovateli. Textúra sa opakuje, posúva sa jej uvRect.")]
    [SerializeField] private RawImage stripes;
    [Tooltip("Podklad ukazovateľa: počas zrýchlenia zmodrie, aby biele pásiky bolo vidno aj na ňom.")]
    [SerializeField] private Image track;
    [SerializeField] private Color trackColor = new Color32(120, 208, 245, 255);
    [SerializeField] private float stripeWidth = 40f;
    [SerializeField] private float stripeSpeed = 70f;

    private const float PopIn = 0.28f;
    private const float FadeOut = 0.25f;
    private const float FlashTime = 0.45f;
    private const float BurstTime = 0.55f;
    private const float LastSeconds = 3f;
    private const float RightMargin = 24f;
    private const float LabelLeft = 72f;
    private const float LabelRight = 22f;

    private bool shown;
    private float time;
    private float ending;
    private float clock;
    private int shownSeconds = -1;
    private bool shownCompact;
    private float stripesAlpha;
    private float flashAlpha;
    private bool captured;

    private void Awake() => Capture();

    private void OnDisable() => Hide();

    // Volá sa každý snímok; building je null, keď zrýchlenie nebeží.
    public void Refresh(BuildingService building, bool compact, float rowY, float deltaTime)
    {
        if (building == null && !shown) return;
        Capture();

        if (building != null)
        {
            if (!shown || ending > 0f) Begin();
            SetLabel(Mathf.CeilToInt(building.BoostRemaining), compact);
            ring.fillAmount = building.BoostFraction;
        }
        else
        {
            ending += deltaTime;
            if (ending >= FadeOut)
            {
                Hide();
                return;
            }
        }

        time += deltaTime;
        clock += deltaTime;
        Apply(building != null ? building.BoostRemaining : 0f, rowY);
    }

    private void Capture()
    {
        if (captured) return;
        captured = true;
        stripesAlpha = stripes.color.a;
        flashAlpha = flash.color.a;
    }

    private void Begin()
    {
        shown = true;
        time = 0f;
        ending = 0f;
        shownSeconds = -1;
        SetActive(true);
    }

    private void Hide()
    {
        shown = false;
        SetActive(false);
    }

    private void SetActive(bool on)
    {
        tagRoot.gameObject.SetActive(on);
        flash.gameObject.SetActive(on);
        stripes.transform.parent.gameObject.SetActive(on);
        if (!on) track.color = Color.white;
    }

    private void SetLabel(int seconds, bool compact)
    {
        if (seconds == shownSeconds && compact == shownCompact) return;
        shownSeconds = seconds;
        shownCompact = compact;
        label.text = compact ? GameText.Get("s2_boost_short", "{0}s", seconds) : GameText.Get("s2_boost", "Boost {0}s", seconds);
        tagRoot.sizeDelta = new Vector2(LabelLeft + Mathf.Ceil(label.preferredWidth) + LabelRight, tagRoot.sizeDelta.y);
    }

    private void Apply(float remaining, float rowY)
    {
        float gone = Smooth(ending / FadeOut);
        tagRoot.anchoredPosition = new Vector2(-RightMargin - tagRoot.sizeDelta.x * 0.5f, rowY);
        tagRoot.localScale = Vector3.one * EaseOutBack(Mathf.Clamp01(time / PopIn));
        tagGroup.alpha = 1f - gone;

        bool last = ending <= 0f && remaining < LastSeconds;
        SetAlpha(ring, last ? 0.5f + 0.5f * Mathf.Abs(Mathf.Sin(clock * Mathf.PI * 3f)) : 1f);
        float beat = Mathf.Sin(clock * Mathf.PI * 2.2f);
        bolt.localScale = Vector3.one * (1f + 0.14f * Mathf.Abs(beat));
        bolt.localRotation = Quaternion.Euler(0f, 0f, beat * 5f);

        SetAlpha(flash, flashAlpha * (1f - Smooth(time / FlashTime)));

        float lit = Smooth(time / PopIn) * (1f - gone);
        track.color = Color.Lerp(Color.white, trackColor, lit);
        SetAlpha(stripes, stripesAlpha * lit);
        float width = stripes.rectTransform.rect.width / stripeWidth;
        stripes.uvRect = new Rect(-Mathf.Repeat(clock * stripeSpeed / stripeWidth, 1f), 0f, width, 1f);

        float burst = Mathf.Clamp01(time / BurstTime);
        for (int i = 0; i < sparks.Length; i++)
        {
            float angle = (i + 0.5f) / sparks.Length * 2f * Mathf.PI;
            RectTransform spark = sparks[i].rectTransform;
            spark.anchoredPosition = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Mathf.Lerp(24f, 54f, 1f - (1f - burst) * (1f - burst));
            spark.localScale = Vector3.one * Mathf.Sin(burst * Mathf.PI);
        }
    }

    private static void SetAlpha(Graphic graphic, float alpha)
    {
        Color color = graphic.color;
        color.a = alpha;
        graphic.color = color;
    }

    private static float Smooth(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }

    private static float EaseOutBack(float t)
    {
        const float overshoot = 1.70158f;
        float u = t - 1f;
        return 1f + (overshoot + 1f) * u * u * u + overshoot * u * u;
    }
}
