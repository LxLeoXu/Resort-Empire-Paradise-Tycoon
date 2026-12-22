using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Prvé číslo v texte sa dopočíta k novej hodnote. Text píše ďalej jeho majiteľ, na konci tu ostane presne ten jeho.
[RequireComponent(typeof(TMP_Text), typeof(LayoutElement))]
public sealed class RollingNumber : MonoBehaviour
{
    private const float CountSeconds = 0.5f;
    private const float BumpSeconds = 0.24f;
    private const float Bump = 0.1f;

    private TMP_Text label;
    private LayoutElement layout;
    private string target;
    private string written;
    private int digitsAt;
    private int digitsLength;
    private int from;
    private int to;
    private int shown;
    private bool known;
    private bool running;
    private float clock;

    private void Awake()
    {
        label = GetComponent<TMP_Text>();
        layout = GetComponent<LayoutElement>();
        // Medzihodnota môže byť o pixel širšia než obe krajné, nesmie sa zalomiť.
        label.textWrappingMode = TextWrappingModes.NoWrap;
    }

    public void CountFromZero(float delay)
    {
        shown = 0;
        known = true;
        Take(label.text, delay);
    }

    private void LateUpdate() => Advance(Mathf.Min(Time.unscaledDeltaTime, 0.05f));

    private void OnDisable()
    {
        if (running) Finish();
    }

    private void Advance(float delta)
    {
        if (label.text != written)
            Take(label.text, 0f);

        if (!running) return;

        clock += delta;
        if (clock < CountSeconds)
        {
            Write(Mathf.RoundToInt(Mathf.Lerp(from, to, UiEase.OutCubic(clock / CountSeconds))));
            return;
        }

        if (written != target) Write(to);

        float landed = (clock - CountSeconds) / BumpSeconds;
        if (landed >= 1f || to < from)
            Finish();
        else
            transform.localScale = Vector3.one * (1f + Bump * Mathf.Sin(landed * Mathf.PI));
    }

    private void Take(string text, float delay)
    {
        target = written = text;
        running = FindNumber(text, out to) && known && to != shown;
        known = true;
        if (!running)
        {
            shown = to;
            layout.preferredWidth = -1f;
            transform.localScale = Vector3.one;
            return;
        }

        from = shown;
        clock = -delay;
        Write(from);
        // Číslice nie sú rovnako široké, bez pevnej šírky by sa susedia triasli.
        layout.preferredWidth = Mathf.Max(label.GetPreferredValues(written).x, label.GetPreferredValues(target).x);
    }

    private void Finish()
    {
        running = false;
        shown = to;
        label.text = written = target;
        layout.preferredWidth = -1f;
        transform.localScale = Vector3.one;
    }

    private void Write(int value)
    {
        shown = value;
        string digits = value.ToString(target.IndexOf(',', digitsAt, digitsLength) >= 0 ? "N0" : "0", CultureInfo.InvariantCulture);
        written = value == to ? target : target.Substring(0, digitsAt) + digits + target.Substring(digitsAt + digitsLength);
        label.text = written;
    }

    // Číslo smie mať čiarky medzi tisícmi: "1,250", "8/10", "85%", "Resort Value: 700".
    private bool FindNumber(string text, out int value)
    {
        value = 0;
        digitsAt = 0;
        while (digitsAt < text.Length && !char.IsDigit(text[digitsAt])) digitsAt++;

        int end = digitsAt;
        while (end < text.Length && (char.IsDigit(text[end]) || text[end] == ',')) end++;
        digitsLength = end - digitsAt;

        return int.TryParse(text.Substring(digitsAt, digitsLength), NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out value);
    }
}
