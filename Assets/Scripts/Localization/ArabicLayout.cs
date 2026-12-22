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
