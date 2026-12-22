using UnityEngine;

// Krivky pohybu pre okná. Vstup sa oreže na 0 až 1.
public static class UiEase
{
    public static float Smooth(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }

    public static float OutCubic(float t)
    {
        t = 1f - Mathf.Clamp01(t);
        return 1f - t * t * t;
    }

    // Tesne pred koncom o kúsok prekmitne.
    public static float OutBack(float t)
    {
        const float overshoot = 1.7f;
        t = Mathf.Clamp01(t) - 1f;
        return 1f + (overshoot + 1f) * t * t * t + overshoot * t * t;
    }
}
