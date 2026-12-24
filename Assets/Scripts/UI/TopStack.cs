using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Everything that drops in at the top centre (day summary, celebration card, messages) in one column, so two of them
/// at once stand under each other instead of on each other. UIManager calls Layout once a frame.
/// </summary>
public static class TopStack
{
    private struct Entry { public RectTransform rt; public int order; }
    private static readonly List<Entry> entries = new List<Entry>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => entries.Clear();

    /// <summary>Lower order = higher on the screen.</summary>
    public static void Add(RectTransform rt, int order)
    {
        for (int i = entries.Count - 1; i >= 0; i--) if (entries[i].rt == null || entries[i].rt == rt) entries.RemoveAt(i);   // cards of the scene before a reload
        int at = 0;
        while (at < entries.Count && entries[at].order <= order) at++;
        entries.Insert(at, new Entry { rt = rt, order = order });
    }

    public static void Layout()
    {
        float y = -GameHUD.Edge;
        for (int i = 0; i < entries.Count; i++)
        {
            var rt = entries[i].rt;
            if (rt == null || !rt.gameObject.activeInHierarchy) continue;
            if (Mathf.Abs(rt.anchoredPosition.y - y) > 0.5f) rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
            y -= rt.rect.height - 2f * UiTheme.ShadowInset + UiTheme.S3;
        }
    }
}
