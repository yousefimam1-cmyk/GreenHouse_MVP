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

    /// <summary>Re-wrap now if the text or the width changed (LateUpdate calls this; tests call it directly).</summary>
    public void Apply()
    {
        if (text == null || !Loc.IsArabic) return;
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
