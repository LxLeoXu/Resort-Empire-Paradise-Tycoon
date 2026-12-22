using UnityEngine;

// Päť hviezd výsledku (S4, S8): plné ležia na prázdnych a po otvorení okna naskočia jedna za druhou.
// Pri plnom počte nimi na záver ešte raz prejde vlnka.
public sealed class StarRow : MonoBehaviour
{
    private const float FirstAt = 0.25f;
    private const float Delay = 0.12f;
    private const float Seconds = 0.25f;
    private const float WaveAfter = 0.2f;
    private const float WaveDelay = 0.06f;
    private const float WaveSeconds = 0.3f;
    private const float WaveBump = 0.14f;

    [Tooltip("Plné hviezdy, ležia na prázdnych.")]
    [SerializeField] private RectTransform[] filledStars;

    private int shown;
    private float clock;

    public void Show(int rating)
    {
        shown = Mathf.Clamp(rating, 0, filledStars.Length);
        clock = 0f;
        Settle(isActiveAndEnabled ? 0f : 1f);
    }

    private void OnEnable()
    {
        clock = 0f;
        Settle(0f);
    }

    // Vypnuté okno animáciu zahodí, hviezdy musia ostať v cieľovom stave.
    private void OnDisable() => Settle(1f);

    private void LateUpdate() => Advance(Mathf.Min(Time.unscaledDeltaTime, 0.05f));

    private void Advance(float delta)
    {
        float landed = FirstAt + shown * Delay + Seconds;
        float wave = landed + WaveAfter;
        bool full = shown == filledStars.Length;
        if (clock > (full ? wave + shown * WaveDelay + WaveSeconds : landed)) return;

        clock += delta;
        for (int i = 0; i < shown; i++)
        {
            float scale = UiEase.OutBack((clock - FirstAt - i * Delay) / Seconds);
            if (full)
                scale += WaveBump * Mathf.Sin(Mathf.Clamp01((clock - wave - i * WaveDelay) / WaveSeconds) * Mathf.PI);
            filledStars[i].localScale = Vector3.one * scale;
        }
    }

    private void Settle(float scale)
    {
        for (int i = 0; i < filledStars.Length; i++)
            filledStars[i].localScale = i < shown ? Vector3.one * scale : Vector3.zero;
    }
}
