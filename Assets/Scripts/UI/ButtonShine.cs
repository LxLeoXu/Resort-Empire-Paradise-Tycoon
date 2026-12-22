using UnityEngine;
using UnityEngine.UI;

// Odlesk občas prejde po tlačidle, ktoré čaká na ťuknutie, rovnako ako v S9. Tlačidlo ho oreže cez Mask.
public sealed class ButtonShine : MonoBehaviour
{
    private const float Every = 3.2f;
    private const float SweepSeconds = 0.55f;
    private const float Outside = 60f;

    [SerializeField] private Image shine;
    [Tooltip("Kedy po otvorení okna prejde prvý raz.")]
    [SerializeField] private float delay = 1.6f;

    private float clock;

    private void OnEnable()
    {
        clock = 0f;
        shine.enabled = false;
    }

    private void LateUpdate() => Advance(Time.unscaledDeltaTime);

    private void Advance(float delta)
    {
        clock += delta;
        float sweep = clock < delay ? 1f : (clock - delay) % Every / SweepSeconds;
        shine.enabled = sweep < 1f;
        if (!shine.enabled) return;

        float edge = ((RectTransform)transform.parent).rect.width / 2f + Outside;
        shine.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-edge, edge, UiEase.Smooth(sweep)), 0f);
    }
}
