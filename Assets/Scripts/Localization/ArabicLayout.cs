using System;
using System.Collections.Generic;
using System.Text;

/// <summary>
/// Line wrapping for shaped Arabic. ArabicShaper.Shape turns a logical line into a visual (left-to-right) one, so when
/// TextMeshPro wraps that string by itself the END of the sentence lands on the first line and the paragraph reads
/// bottom-up. Here the text is wrapped while it is still in logical order (measuring each candidate line shaped), and
/// each finished line is shaped on its own, so the first words stay on the first line.
/// Plain text only: rich-text tags go around the result, never inside the text passed in.
/// </summary>
public static class ArabicLayout
{
    /// <summary>Split logical text into lines no wider than maxWidth. measure gets a shaped candidate line.</summary>
    public static List<string> WrapLogical(string logical, float maxWidth, Func<string, float> measure)
    {
        var lines = new List<string>();
        if (logical == null) return lines;
        foreach (string para in logical.Split('\n'))
        {
            if (maxWidth <= 0f || measure == null) { lines.Add(para); continue; }
            string[] words = para.Split(' ');
            var line = new StringBuilder();
            foreach (string w in words)
            {
                if (line.Length == 0) { line.Append(w); continue; }
                string candidate = line + " " + w;
                if (measure(ArabicShaper.Shape(candidate)) <= maxWidth) line.Append(' ').Append(w);
                else { lines.Add(line.ToString()); line.Length = 0; line.Append(w); }   // a single over-long word keeps its own line
            }
            lines.Add(line.ToString());
        }
        return lines;
    }

    /// <summary>Wrap in logical order, then shape every line. Text without Arabic is returned unchanged (TMP wraps it).</summary>
    public static string ShapeWrapped(string logical, float maxWidth, Func<string, float> measure)
    {
        if (!ArabicShaper.HasArabic(logical)) return logical;
        var lines = WrapLogical(logical, maxWidth, measure);
        var sb = new StringBuilder(logical.Length + lines.Count);
        for (int i = 0; i < lines.Count; i++)
        {
            if (i > 0) sb.Append('\n');
            sb.Append(ArabicShaper.Shape(lines[i]));
        }
        return sb.ToString();
    }

    /// <summary>Words in a caption (for reading-time rules).</summary>
    public static int WordCount(string s)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        int n = 0; bool inWord = false;
        foreach (char c in s)
        {
            bool space = c == ' ' || c == '\n' || c == '\t';
            if (!space && !inWord) n++;
            inWord = !space;
        }
        return n;
    }
}

/// <summary>
/// Wrapping for text that is ALREADY shaped (visual order), which is what every screen hands to TextMeshPro. A shaped
/// line runs left to right with the END of the sentence on the left, so the first line on screen must take the words
/// from the RIGHT end. The words keep their order inside a line; only the lines are filled from the right.
/// Rich-text tags are kept whole and re-opened / closed around every line.
/// </summary>
public static class ArabicVisualWrap
{
    private static readonly HashSet<string> Paired = new HashSet<string> { "b", "i", "u", "s", "color", "size", "mark", "font", "link", "align", "nobr", "sup", "sub", "cspace", "voffset", "indent", "line-height" };

    /// <summary>Arabic letters, base range or presentation forms (shaped text is mostly the latter).</summary>
    public static bool HasArabicGlyphs(string s)
    {
        if (string.IsNullOrEmpty(s)) return false;
        foreach (char c in s) if ((c >= '\u0600' && c <= '\u06FF') || (c >= '\uFB50' && c <= '\uFDFF') || (c >= '\uFE70' && c <= '\uFEFF')) return true;
        return false;
    }

    private static int TagEnd(string s, int i)
    {
        if (s[i] != '<') return -1;
        int close = s.IndexOf('>', i + 1);
        if (close < 0 || close - i > 40) return -1;
        for (int k = i + 1; k < close; k++) if (s[k] == '<' || s[k] == '\n') return -1;
        return close;
    }

    // Apply the tag at s[i..close] to the open-tag stack.
    private static void Track(string s, int i, int close, List<string> stack)
    {
        bool closing = s[i + 1] == '/';
        int n0 = i + (closing ? 2 : 1), n1 = n0;
        while (n1 < close && s[n1] != '=' && s[n1] != ' ') n1++;
        string name = s.Substring(n0, n1 - n0).ToLowerInvariant();
        if (!Paired.Contains(name)) return;
        if (!closing) { stack.Add(s.Substring(i, close - i + 1)); return; }
        for (int k = stack.Count - 1; k >= 0; k--)
            if (NameOf(stack[k]) == name) { stack.RemoveAt(k); break; }
    }

    private static string NameOf(string openTag)
    {
        int n1 = 1;
        while (n1 < openTag.Length - 1 && openTag[n1] != '=' && openTag[n1] != ' ') n1++;
        return openTag.Substring(1, n1 - 1).ToLowerInvariant();
    }

    private static void AppendOpens(StringBuilder sb, List<string> stack) { foreach (var t in stack) sb.Append(t); }
    private static void AppendCloses(StringBuilder sb, List<string> stack) { for (int k = stack.Count - 1; k >= 0; k--) sb.Append("</").Append(NameOf(stack[k])).Append('>'); }

    /// <summary>Wrap shaped text to maxWidth. measure gets a candidate line (with its tags). Lines that fit, and lines without Arabic, are untouched.</summary>
    public static string Wrap(string shaped, float maxWidth, Func<string, float> measure)
    {
        if (maxWidth <= 0f || measure == null || !HasArabicGlyphs(shaped)) return shaped;
        var stack = new List<string>();
        var sb = new StringBuilder(shaped.Length + 32);
        int lineStart = 0;
        bool changed = false;
        while (lineStart <= shaped.Length)
        {
            int nl = shaped.IndexOf('\n', lineStart);
            int lineEnd = nl < 0 ? shaped.Length : nl;
            string line = shaped.Substring(lineStart, lineEnd - lineStart);
            var atStart = new List<string>(stack);
            // word boundaries (spaces outside tags) and the tag stack at every boundary
            var cuts = new List<int> { 0 };
            var stacks = new List<List<string>> { new List<string>(stack) };
            for (int i = 0; i < line.Length; i++)
            {
                int te = TagEnd(line, i);
                if (te > 0) { Track(line, i, te, stack); i = te; continue; }
                if (line[i] == ' ') { cuts.Add(i + 1); stacks.Add(new List<string>(stack)); }
            }
            cuts.Add(line.Length + 1); stacks.Add(new List<string>(stack));   // (+1: every word "ends" one past its trailing space)
            bool wrap = cuts.Count > 2 && HasArabicGlyphs(line) && measure(Piece(line, 0, line.Length, atStart, stack)) > maxWidth;
            if (!wrap) sb.Append(line);
            else
            {
                changed = true;
                int hi = cuts.Count - 1;   // words [lo, hi) form the current line, filled from the right end
                bool first = true;
                while (hi > 0)
                {
                    int lo = hi - 1;
                    while (lo > 0 && measure(Piece(line, cuts[lo - 1], cuts[hi] - 1, stacks[lo - 1], stacks[hi])) <= maxWidth) lo--;
                    if (!first) sb.Append('\n');
                    first = false;
                    sb.Append(Piece(line, cuts[lo], cuts[hi] - 1, stacks[lo], stacks[hi]));
                    hi = lo;
                }
                AppendOpens(sb, stack);   // what was open at the end of the line stays open for the lines after it
            }
            if (nl < 0) break;
            sb.Append('\n');
            lineStart = nl + 1;
        }
        return changed ? sb.ToString() : shaped;
    }

    // line[a..b) with the tags that are open at a re-opened in front and everything open at b closed behind
    private static string Piece(string line, int a, int b, List<string> openAtA, List<string> openAtB)
    {
        b = Math.Min(b, line.Length);
        var sb = new StringBuilder(b - a + 24);
        AppendOpens(sb, openAtA);
        sb.Append(line, a, Math.Max(0, b - a));
        AppendCloses(sb, openAtB);
        return sb.ToString();
    }
}
