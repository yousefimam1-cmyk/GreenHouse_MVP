using System.Collections.Generic;
using System.Text;

/// <summary>
/// The short messages: ONE on the screen at a time, the others wait their turn. A message that is already showing or
/// waiting is not added twice. With more than Max in the queue the oldest one still waiting is dropped (what is new
/// matters more), and while others wait a message makes room a little earlier. Pure logic (no Unity types).
/// </summary>
public class ToastQueue
{
    public const int Max = 3;
    /// <summary>A message with others behind it stays this part of its time.</summary>
    public const float Hurry = 0.6f;
    private struct Entry { public string text; public float hold; }
    private readonly List<Entry> entries = new List<Entry>();
    private float since;

    /// <summary>The message on the screen and those waiting.</summary>
    public int Count => entries.Count;
    /// <summary>The one message to show now, or "".</summary>
    public string Current => entries.Count > 0 ? entries[0].text : "";

    /// <summary>Add a message at time now, to stay hold seconds.</summary>
    public void Add(string text, float now, float hold)
    {
        if (string.IsNullOrEmpty(text)) return;
        for (int i = 0; i < entries.Count; i++) if (entries[i].text == text) { if (i == 0) since = now; return; }
        if (entries.Count == 0) since = now;
        if (entries.Count >= Max) entries.RemoveAt(1);
        entries.Add(new Entry { text = text, hold = hold });
    }

    /// <summary>Take the message away when its time is over. True when another (or none) is to be shown.</summary>
    public bool Tick(float now)
    {
        if (entries.Count == 0 || now - since < entries[0].hold * (entries.Count > 1 ? Hurry : 1f)) return false;
        entries.RemoveAt(0); since = now;
        return true;
    }

    /// <summary>The message on the screen starts its time again (it had to wait).</summary>
    public void Restart(float now) => since = now;

    public void Clear() => entries.Clear();

    /// <summary>All of them, the one on the screen first, one per line (tests, logs).</summary>
    public string Text()
    {
        if (entries.Count == 1) return entries[0].text;
        var sb = new StringBuilder();
        for (int i = 0; i < entries.Count; i++) { if (i > 0) sb.Append('\n'); sb.Append(entries[i].text); }
        return sb.ToString();
    }
}
