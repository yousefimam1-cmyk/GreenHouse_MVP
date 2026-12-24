using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>One thing the player can do now: the key token of the prompt and its words.</summary>
public struct TouchAction { public string token, label; }

/// <summary>
/// Reads the game's own prompts ("[E] Harvest   [Q] Fields") so the touch buttons always offer exactly what the keys do.
/// A new feature that writes such a prompt needs no touch work: hand it to TouchPrompt.Add, or show it in a panel.
/// </summary>
public static class TouchPrompt
{
    // More prompts beside the thing under the crosshair (building, crafting, minigames). The first one with text leads.
    private static readonly List<Func<string>> sources = new List<Func<string>>();
    /// <summary>
    /// A mode's prompt while it is active, null or "" otherwise, translated, keys in brackets, most important first:
    /// "[E] Place   [R] Rotate   [Q] Next piece   [Esc] Stop". The first becomes the big button, the next four small ones.
    /// </summary>
    public static void Add(Func<string> prompt) { if (prompt != null && !sources.Contains(prompt)) sources.Add(prompt); }
    public static void Remove(Func<string> prompt) => sources.Remove(prompt);
    public static string FromSources()
    {
        for (int i = 0; i < sources.Count; i++) { string s = sources[i](); if (!string.IsNullOrEmpty(s)) return s; }
        return null;
    }

    /// <summary>While true Glyphs.Apply leaves the key tokens in (the touch layer reads them itself).</summary>
    public static bool KeepKeys;

    // key legends of the open panel ("[R] Sell   [Q] Call the vet"): not shown on touch, turned into buttons instead
    private static readonly List<TouchAction> legend = new List<TouchAction>();
    public static IReadOnlyList<TouchAction> Legend => legend;
    public static int LegendVersion { get; private set; }
    public static void ClearLegend() { if (legend.Count == 0) return; legend.Clear(); LegendVersion++; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { sources.Clear(); legend.Clear(); KeepKeys = false; LegendVersion = 0; }

    private struct Span { public int open, close; }
    private static readonly List<Span> spans = new List<Span>();

    private static void Tokens(string line)
    {
        spans.Clear();
        for (int i = 0; i < line.Length; i++)
        {
            if (line[i] != '[') continue;
            int c = line.IndexOf(']', i + 1);
            if (c <= i + 1 || c - i > 12) continue;
            if (line.IndexOf('[', i + 1, c - i - 1) >= 0) continue;
            spans.Add(new Span { open = i, close = c });
            i = c;
        }
    }

    /// <summary>Actions in a prompt. rtl: shaped Arabic is stored in screen order, so the words stand before their key.</summary>
    public static void Parse(string text, bool rtl, List<TouchAction> into)
    {
        into.Clear();
        if (string.IsNullOrEmpty(text)) return;
        foreach (var line in text.Split('\n'))
        {
            Tokens(line);
            int n = spans.Count, first = into.Count;
            for (int i = 0; i < n; i++)
            {
                int from = rtl ? (i == 0 ? 0 : spans[i - 1].close + 1) : spans[i].close + 1;
                int to = rtl ? spans[i].open : i + 1 < n ? spans[i + 1].open : line.Length;
                string label = Near(line.Substring(from, to - from), rtl);
                string token = line.Substring(spans[i].open + 1, spans[i].close - spans[i].open - 1);
                if (TouchKeys.Parse(token) == UnityEngine.InputSystem.Key.None) continue;
                bool dup = false;
                for (int k = 0; k < into.Count; k++) if (into[k].token == token) dup = true;
                if (!dup) into.Add(new TouchAction { token = token, label = label });
            }
            if (rtl && into.Count - first > 1) into.Reverse(first, into.Count - first);   // reading order: rightmost first
        }
    }

    // The words next to the key: pieces are set apart by three spaces; tags and joining words go.
    private static string Near(string s, bool rtl)
    {
        s = KeyPrompt.Plain(s).Trim('\r', '\n');
        string t = s.Trim();
        int cut = rtl ? t.LastIndexOf("   ", StringComparison.Ordinal) : t.IndexOf("   ", StringComparison.Ordinal);
        if (cut >= 0) t = rtl ? t.Substring(cut + 3) : t.Substring(0, cut);
        return t.Trim(' ', '\u00A0', ':', '-', '/', ',', '.');
    }

    /// <summary>
    /// A text for a screen without keys: the key in front of a prompt goes ("[E] Harvest" -> "Harvest"), a line that only
    /// lists keys goes, a key inside a sentence becomes the name of its touch button.
    /// </summary>
    public static string Strip(string text)
    {
        if (string.IsNullOrEmpty(text) || text.IndexOf('[') < 0) return text;
        bool rtl = Loc.IsArabic;
        var sb = new StringBuilder(text.Length);
        string[] lines = text.Split('\n');
        bool any = false;
        foreach (var line in lines)
        {
            Tokens(line);
            int keys = 0;
            for (int i = 0; i < spans.Count; i++) if (IsKey(line, spans[i])) keys++;
            string o;
            if (keys >= 2) { Note(line, rtl); continue; }
            if (keys == 0) o = line;
            else
            {
                Span s = default(Span);
                foreach (var x in spans) if (IsKey(line, x)) s = x;
                string before = line.Substring(0, s.open), after = line.Substring(s.close + 1);
                bool lead = KeyPrompt.Plain(rtl ? after : before).Trim().Length == 0;
                string token = line.Substring(s.open + 1, s.close - s.open - 1);
                if (lead) { Note(line, rtl); o = rtl ? before.TrimEnd() + after.Trim() : before + after.TrimStart(); }
                else o = before + Name(token) + after;
            }
            if (any) sb.Append('\n');
            sb.Append(o); any = true;
        }
        return sb.ToString();
    }

    private static bool IsKey(string line, Span s) => TouchKeys.Parse(line.Substring(s.open + 1, s.close - s.open - 1)) != UnityEngine.InputSystem.Key.None || line[s.open + 1] == '<' || line.Substring(s.open + 1, s.close - s.open - 1).IndexOf('/') > 0 || line.Substring(s.open + 1, s.close - s.open - 1).IndexOf('-') > 0
        || line.Substring(s.open + 1, 2) == "LB" || line.Substring(s.open + 1, 2) == "RB";

    private static readonly List<TouchAction> tmp = new List<TouchAction>();
    // Keys of an open panel that the pad (arrows, OK, close, pages) does not cover.
    private static void Note(string line, bool rtl)
    {
        if (UIManager.Instance == null || !UIManager.Instance.IsUIOpened) return;
        Parse(line, rtl, tmp);
        foreach (var a in tmp)
        {
            if (Covered(a.token) || a.label.Length == 0) continue;
            int at = -1;
            for (int i = 0; i < legend.Count; i++) if (legend[i].token == a.token) at = i;
            if (at >= 0) { if (legend[at].label != a.label) { legend[at] = a; LegendVersion++; } }
            else if (legend.Count < 4) { legend.Add(a); LegendVersion++; }
        }
    }
    private static bool Covered(string t) => t == "Esc" || t == "Enter" || t == "Tab" || t == "W" || t == "S" || t == "A" || t == "D" || t == "I" || t == "O" || t == "N" || t == "P" || t == "Y";

    /// <summary>What a key's touch button is called in a sentence ("press Lower to lower it").</summary>
    public static string Name(string token)
    {
        bool driving = Vehicle.Current != null;
        string n;
        switch (token)
        {
            case "E": n = driving ? "Get out" : "the big button"; break;
            case "R": n = "Reset"; break;
            case "Q": n = "Attach"; break;
            case "V": n = driving ? "Lower" : "Camera"; break;
            case "F": n = driving ? "Engine" : "Pick up"; break;
            case "Enter": n = "OK"; break;
            case "Esc": n = "Close"; break;
            case "N": n = "Map"; break;
            case "P": n = "Menu"; break;
            default: return "[" + token + "]";
        }
        return "<b>" + Loc.T(n) + "</b>";
    }
}
