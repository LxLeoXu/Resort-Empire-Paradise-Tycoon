using System.Collections;
using UnityEngine;

// Päť hviezd výsledku (S4, S8): plné ležia na prázdnych a po otvorení okna naskočia jedna za druhou.
public sealed class StarRow : MonoBehaviour
{
    private const float Delay = 0.12f;
    private const float Seconds = 0.25f;

    [Tooltip("Plné hviezdy, ležia na prázdnych.")]
    [SerializeField] private RectTransform[] filledStars;

    private int shown;

    public void Show(int rating)
    {
        shown = Mathf.Clamp(rating, 0, filledStars.Length);
        StopAllCoroutines();
        if (isActiveAndEnabled)
            StartCoroutine(PopIn());
        else
            Settle();
    }

    // Vypnuté okno animáciu zahodí, hviezdy musia ostať v cieľovom stave.
    private void OnDisable() => Settle();

    private void Settle()
    {
        for (int i = 0; i < filledStars.Length; i++)
            filledStars[i].localScale = i < shown ? Vector3.one : Vector3.zero;
    }

    private IEnumerator PopIn()
    {
        foreach (var star in filledStars)
            star.localScale = Vector3.zero;

        for (float time = 0f; time < shown * Delay + Seconds; time += Time.unscaledDeltaTime)
        {
            for (int i = 0; i < shown; i++)
                filledStars[i].localScale = Vector3.one * Pop((time - i * Delay) / Seconds);
            yield return null;
        }

        Settle();
    }

    // Od 0 po 1 s malým prekmitom na konci.
    private static float Pop(float t)
    {
        t = Mathf.Clamp01(t) - 1f;
        return 1f + 2.7f * t * t * t + 1.7f * t * t;
    }
}
