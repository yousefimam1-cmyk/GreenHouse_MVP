using TMPro;
using UnityEngine;

/// <summary>
/// Keeps a wrapped Arabic UI text reading top-down. Loc.ApplyFont adds it to every TextMeshProUGUI that shows Arabic,
/// so no screen has to remember it: whenever the owner sets a new (shaped) text, or the box changes width, long lines
/// are re-wrapped from the right end (ArabicVisualWrap). English, texts that do not wrap and texts handled by
/// ArabicWrapText are left alone. Costs one string compare a frame per Arabic text while Arabic is the language.
/// </summary>
public class ArabicAutoWrap : MonoBehaviour
{
    private TMP_Text text;
    private string source, output;
    private float width = -1f;

    /// <summary>Texts this component re-wrapped since the start (tests).</summary>
    public static int Rewraps { get; private set; }

    public static void Ensure(TMP_Text t)
    {
        if (!(t is TextMeshProUGUI) || t.GetComponent<ArabicAutoWrap>() != null) return;
        t.gameObject.AddComponent<ArabicAutoWrap>().text = t;
    }

    private float Measure(string s) => text.GetPreferredValues(s).x;

    private void LateUpdate() => Apply();

    // One line that is too long also at its smallest size: our Arabic is in screen order, so TextMeshPro's own dots took the
    // FIRST words away. Cut whole words at the end of the sentence (the left) instead.
    private void Shorten()
    {
        var rt = text.transform as RectTransform;
        float w = rt != null ? rt.rect.width - text.margin.x - text.margin.z : 0f;
        string current = text.text;
        if (w <= 1f || string.IsNullOrEmpty(current) || (Mathf.Abs(w - width) < 0.5f && (current == output || current == source && output == source))) return;
        if (current != output) source = current;
        width = w; output = source;
        if (ArabicShaper.HasShaped(source) && source.IndexOf('<') < 0)
        {
            float least = text.enableAutoSizing ? text.fontSizeMin / Mathf.Max(1f, text.fontSizeMax) : 1f;
            output = CutLeft(source, s => Measure(s) * least, w * 0.98f);
        }
        if (text.text != output) text.text = output;
    }

    /// <summary>The longest right part of a shaped line, whole words, that fits (tests).</summary>
    public static string CutLeft(string s, System.Func<string, float> measure, float w)
    {
        if (measure(s) <= w) return s;
        for (int i = s.IndexOf(' '); i >= 0 && i < s.Length - 1; i = s.IndexOf(' ', i + 1))
        {
            string part = "…" + s.Substring(i + 1);
            if (measure(part) <= w) return part;
        }
        return s;
    }

    /// <summary>Re-wrap now if the text or the width changed (LateUpdate calls this; tests call it directly).</summary>
    public void Apply()
    {
        if (text == null || !Loc.IsArabic) return;
        if (text.textWrappingMode == TextWrappingModes.NoWrap && text.overflowMode == TextOverflowModes.Ellipsis) { Shorten(); return; }
        if (text.textWrappingMode == TextWrappingModes.NoWrap || text.GetComponent<ArabicWrapText>() != null) return;
        var rt = text.transform as RectTransform;
        float w = rt != null ? rt.rect.width - text.margin.x - text.margin.z : 0f;
        if (w <= 1f) return;   // not laid out yet
        string current = text.text;
        bool sameWidth = Mathf.Abs(w - width) < 0.5f;
        if (sameWidth && (ReferenceEquals(current, output) || current == output)) return;                       // ours, still right
        if (sameWidth && current == source) { if (output != source) text.text = output; return; }               // the owner set the same text again
        if (current != output) source = current;                                                                // a new text from the owner
        width = w;
        output = ArabicVisualWrap.Wrap(source, w * 0.98f, Measure);
        if (!ReferenceEquals(output, source)) Rewraps++;
        if (text.text != output) text.text = output;   // also when nothing needs wrapping any more: the version wrapped for the first, 100 px wide layout used to stay
    }
}
