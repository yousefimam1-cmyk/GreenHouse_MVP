using TMPro;
using UnityEngine;

/// <summary>
/// Put this on a TMP text that shows a wrapped Arabic paragraph (story cards, captions, tooltips): it keeps the logical
/// string, wraps it to the text's real width in logical order (ArabicLayout) and re-wraps when the width, the language
/// or the text changes. English goes through untouched (TMP wraps it). prefix / suffix carry rich-text tags or lines
/// that must not be wrapped with the paragraph (a title above, a key hint below).
/// </summary>
public class ArabicWrapText : MonoBehaviour
{
    private TMP_Text text;
    private string logical = "", prefix = "", suffix = "";
    private float lastWidth = -1f;
    private bool dirty;

    /// <summary>The unshaped text this component shows.</summary>
    public string Logical => logical;

    /// <summary>Show logical (already translated, not shaped) on t, wrapped correctly in Arabic.</summary>
    public static ArabicWrapText Set(TMP_Text t, string logical, string prefix = "", string suffix = "")
    {
        if (t == null) return null;
        var w = t.GetComponent<ArabicWrapText>();
        if (w == null) w = t.gameObject.AddComponent<ArabicWrapText>();
        w.text = t;
        w.logical = logical ?? ""; w.prefix = prefix ?? ""; w.suffix = suffix ?? "";
        w.Apply(w.Width());
        return w;
    }

    private void OnEnable() => Loc.OnLanguageChanged += MarkDirty;
    private void OnDisable() => Loc.OnLanguageChanged -= MarkDirty;
    private void MarkDirty() => dirty = true;

    private float Width()
    {
        var rt = text != null ? text.transform as RectTransform : null;
        return rt != null ? rt.rect.width : 0f;
    }

    // The rect of a freshly built panel is only known after the first layout pass, so the wrap is retried here.
    private void LateUpdate()
    {
        if (text == null) return;
        float w = Width();
        if (dirty || Mathf.Abs(w - lastWidth) > 0.5f) Apply(w);
    }

    private float Measure(string shaped) => text.GetPreferredValues(shaped).x;

    private void Apply(float width)
    {
        if (text == null) return;
        dirty = false; lastWidth = width;
        Loc.ApplyFont(text);
        if (!Loc.IsArabic || !ArabicShaper.HasArabic(logical)) { text.text = prefix + logical + suffix; return; }
        // 2% slack: TMP must never wrap one of our lines again (that would bring the reversed order back)
        text.text = prefix + (width > 1f ? ArabicLayout.ShapeWrapped(logical, width * 0.98f, Measure) : ArabicShaper.Shape(logical)) + suffix;
    }
}
