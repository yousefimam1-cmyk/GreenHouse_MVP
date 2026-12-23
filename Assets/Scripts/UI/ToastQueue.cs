using System.Collections.Generic;
using System.Text;

/// <summary>
/// The short queue behind the alert line: up to Max messages on screen at once, oldest on top, each with its own
/// time. A message that is already showing is not added twice (its time is renewed and it moves to the bottom).
/// When a fourth one arrives the oldest leaves early. Pure logic (no Unity types) so the headless tests cover it.
/// </summary>
public class ToastQueue
{
    public const int Max = 3;
    private struct Entry { public string text; public float until; }
    private readonly List<Entry> entries = new List<Entry>();

    public int Count => entries.Count;

    /// <summary>Add a message at time now, to stay hold seconds.</summary>
    public void Add(string text, float now, float hold)
    {
        if (string.IsNullOrEmpty(text)) return;
        for (int i = entries.Count - 1; i >= 0; i--) if (entries[i].text == text) entries.RemoveAt(i);
        while (entries.Count >= Max) entries.RemoveAt(0);
        entries.Add(new Entry { text = text, until = now + hold });
    }

    /// <summary>Drop the messages whose time is over. True when something left.</summary>
    public bool Tick(float now)
    {
        bool changed = false;
        for (int i = entries.Count - 1; i >= 0; i--)
            if (now >= entries[i].until) { entries.RemoveAt(i); changed = true; }
        return changed;
    }

    public void Clear() => entries.Clear();

    /// <summary>The messages, oldest first, one per line.</summary>
    public string Text()
    {
        if (entries.Count == 1) return entries[0].text;
        var sb = new StringBuilder();
        for (int i = 0; i < entries.Count; i++) { if (i > 0) sb.Append('\n'); sb.Append(entries[i].text); }
        return sb.ToString();
    }
}
