using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One or more lines of text with real key caps: "[E] Harvest" becomes a light cap with a dark E next to the word.
/// (TextMeshPro draws &lt;mark&gt; over the letters, so an opaque plate made with it hides the key: caps are Images here.)
/// The first line is the action, the lines under it are smaller and quieter. Give it text that already went through
/// Glyphs.Apply; shaped Arabic is in screen order already, so the parts are laid out left to right in both languages.
/// </summary>
public class KeyPrompt : MonoBehaviour
{
    public struct Part { public bool key; public string text; }

    private class Row
    {
        public RectTransform rt;
        public readonly List<TextMeshProUGUI> labels = new List<TextMeshProUGUI>();
        public readonly List<RectTransform> caps = new List<RectTransform>();
        public readonly List<TextMeshProUGUI> capTexts = new List<TextMeshProUGUI>();
    }

    private readonly List<Row> rows = new List<Row>();
    private float size = UiTheme.Lead;
    private string shown;
    /// <summary>Text shown now (tests).</summary>
    public string Shown => shown ?? "";

    /// <summary>Split a line into words and keys ("[E]", "[Enter]"). A bracket that is not a short key stays text.</summary>
    public static List<Part> Parse(string line)
    {
        var parts = new List<Part>();
        if (string.IsNullOrEmpty(line)) return parts;
        int start = 0, i = 0;
        while (i < line.Length)
        {
            if (line[i] == '[')
            {
                int close = line.IndexOf(']', i + 1);
                string token = close > i + 1 ? line.Substring(i + 1, close - i - 1) : null;
                if (token != null && token.IndexOf('[') < 0 && Plain(token).Length <= 12)
                {
                    AddText(parts, line.Substring(start, i - start));
                    parts.Add(new Part { key = true, text = token });
                    i = start = close + 1;
                    continue;
                }
            }
            i++;
        }
        AddText(parts, line.Substring(start));
        return parts;
    }

    private static void AddText(List<Part> parts, string s) { s = s.Trim(); if (Plain(s).Length > 0) parts.Add(new Part { text = s }); }

    /// <summary>Text without rich-text tags.</summary>
    public static string Plain(string s)
    {
        if (string.IsNullOrEmpty(s) || s.IndexOf('<') < 0) return s ?? "";
        var sb = new System.Text.StringBuilder(s.Length);
        int depth = 0;
        foreach (char c in s) { if (c == '<') depth++; else if (c == '>' && depth > 0) depth--; else if (depth == 0) sb.Append(c); }
        return sb.ToString();
    }

    public static KeyPrompt Create(Transform parent, float fontSize, string name = "Keys")
    {
        var rt = MenuKit.Rect(name, parent, typeof(VerticalLayoutGroup), typeof(KeyPrompt));
        var vl = rt.GetComponent<VerticalLayoutGroup>();
        vl.spacing = UiTheme.S1; vl.childControlWidth = vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
        vl.padding = new RectOffset(0, 0, 0, 0);
        var k = rt.GetComponent<KeyPrompt>();
        k.size = fontSize;
        return k;
    }

    public void Set(string text, TextAnchor align = TextAnchor.MiddleCenter)
    {
        text = text ?? "";
        if (text == shown) return;
        shown = text;
        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++) Fill(RowAt(i), Parse(lines[i]), i == 0, align);
        for (int i = 0; i < rows.Count; i++) rows[i].rt.gameObject.SetActive(i < lines.Length);
    }

    private Row RowAt(int i)
    {
        while (rows.Count <= i)
        {
            var rt = MenuKit.Rect("Line " + rows.Count, transform, typeof(HorizontalLayoutGroup));
            var h = rt.GetComponent<HorizontalLayoutGroup>();
            h.spacing = UiTheme.S3; h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
            h.padding = new RectOffset(0, 0, 0, 0);
            rows.Add(new Row { rt = rt });
        }
        return rows[i];
    }

    private void Fill(Row r, List<Part> parts, bool main, TextAnchor align)
    {
        r.rt.GetComponent<HorizontalLayoutGroup>().childAlignment = align;
        int nl = 0, nc = 0;
        for (int i = 0; i < parts.Count; i++)
        {
            RectTransform rt;
            if (parts[i].key)
            {
                if (nc >= r.caps.Count) AddCap(r);
                rt = r.caps[nc];
                var t = r.capTexts[nc++];
                Loc.ApplyFont(t);
                t.fontSize = Mathf.Max(UiTheme.Caption, main ? size * 0.88f : size * 0.72f);
                t.text = Plain(parts[i].text);   // pad labels carry a colour made for dark plates
            }
            else
            {
                if (nl >= r.labels.Count)
                {
                    var n = MenuKit.Text(r.rt, size, UiTheme.Text, "Word");
                    n.textWrappingMode = TextWrappingModes.NoWrap;
                    n.alignment = TextAlignmentOptions.Center;
                    r.labels.Add(n);
                }
                var t = r.labels[nl++];
                Loc.ApplyFont(t);
                t.fontSize = Mathf.Max(UiTheme.Caption, main ? size : size * 0.8f);
                t.color = main ? UiTheme.Text : UiTheme.TextDim;
                t.text = parts[i].text;
                rt = t.rectTransform;
            }
            rt.gameObject.SetActive(true);
            rt.SetSiblingIndex(i);
        }
        for (int i = nl; i < r.labels.Count; i++) r.labels[i].gameObject.SetActive(false);
        for (int i = nc; i < r.caps.Count; i++) r.caps[i].gameObject.SetActive(false);
    }

    private void AddCap(Row r)
    {
        var cap = MenuKit.Rect("Key", r.rt, typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        var img = cap.GetComponent<Image>(); img.raycastTarget = false;
        if (!UiKit.Sliced(img, "button_selected", Color.white)) img.color = UiTheme.Accent;
        img.pixelsPerUnitMultiplier = 2.4f;
        cap.GetComponent<LayoutElement>().minWidth = size * 1.45f;
        cap.GetComponent<LayoutElement>().flexibleWidth = 0f; cap.GetComponent<LayoutElement>().flexibleHeight = 0f;   // as wide as its letter: spare room in the line is not shared out to the caps
        var h = cap.GetComponent<HorizontalLayoutGroup>();
        h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = true;
        h.padding = new RectOffset(12, 12, 3, 3); h.childAlignment = TextAnchor.MiddleCenter;
        var t = MenuKit.Text(cap, Mathf.Max(UiTheme.Caption, size * 0.88f), UiTheme.Ink, "Key name");
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center;
        r.caps.Add(cap); r.capTexts.Add(t);
    }
}
