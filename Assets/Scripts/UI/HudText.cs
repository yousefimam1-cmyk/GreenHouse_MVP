using System.Collections.Generic;
using System.Text;

/// <summary>
/// Few words on the screen: counts the words of a shown text and shortens a message to its first clause. The texts are
/// already shaped, so in Arabic the first words of a line stand at its END (screen order). Pure logic (tests).
/// </summary>
public static class HudText
{
    /// <summary>Most words on the screen while playing, in one message, and in one line about the field or the weather.</summary>
    public const int HudWords = 25, MessageWords = 8, LineWords = 8, GoalWords = 6;

    /// <summary>Words of a text: anything between blanks that has a letter or a digit.</summary>
    public static int Words(string s)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        int n = 0, depth = 0; bool inWord = false;
        foreach (char c in s)
        {
            if (c == '<') { depth++; continue; }
            if (c == '>' && depth > 0) { depth--; continue; }
            if (depth > 0) continue;
            if (char.IsWhiteSpace(c) || c == '\u00A0') { inWord = false; continue; }
            if (!inWord && char.IsLetterOrDigit(c)) { inWord = true; n++; }
        }
        return n;
    }

    private static bool Shaped(string s) { foreach (char c in s) if (c >= '\uFB50' && c <= '\uFEFC') return true; return false; }

    // where a sentence may end; the longer ones first
    private static readonly string[] Breaks = { "  ·  ", " · ", " - ", ". ", "! ", "\u061F ", "\u061B ", "\u060C ", ", ", ": " };

    /// <summary>The first clause of a shown line, never more than max words. The whole text comes back when it is short enough.</summary>
    public static string Short(string s, int max)
    {
        if (string.IsNullOrEmpty(s)) return "";
        int nl = s.IndexOf('\n');
        if (nl > 0) s = s.Substring(0, nl);
        if (Words(s) <= max) return s;
        bool end = Shaped(s);          // Arabic: the sentence starts at the right end
        string p = KeyPrompt.Plain(s);
        foreach (string b in Breaks)
        {
            // as many clauses as fit; a break inside shaped text is mirrored (" ،" before the blank)
            string br = end ? Mirror(b) : b;
            int at = end ? p.IndexOf(br, System.StringComparison.Ordinal) : p.LastIndexOf(br, System.StringComparison.Ordinal);
            while (at >= 0)
            {
                string part = (end ? p.Substring(at + br.Length) : p.Substring(0, at)).Trim();
                int w = Words(part);
                if (w <= max) { if (w >= 2) return part; break; }
                at = end ? p.IndexOf(br, at + 1, System.StringComparison.Ordinal) : at > 0 ? p.LastIndexOf(br, at - 1, System.StringComparison.Ordinal) : -1;
            }
        }
        var words = new List<string>(p.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries));
        while (words.Count > 0 && Words(string.Join(" ", words.ToArray())) > max) words.RemoveAt(end ? 0 : words.Count - 1);
        if (words.Count > 2) { string last = words[end ? 0 : words.Count - 1]; bool num = true; foreach (char c in last) if (!char.IsDigit(c) && c != ',' && c != '.') num = false; if (num) words.RemoveAt(end ? 0 : words.Count - 1); }   // a number without its unit says nothing
        return string.Join(" ", words.ToArray()).Trim(' ', ',', '\u060C', ':', '-', '·');
    }

    private static string Mirror(string b) { var sb = new StringBuilder(); for (int i = b.Length - 1; i >= 0; i--) sb.Append(b[i]); return sb.ToString(); }
}
