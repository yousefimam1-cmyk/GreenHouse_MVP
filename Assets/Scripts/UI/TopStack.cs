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
        bool page = GameMenu.IsOpen || (UIManager.Instance != null && UIManager.Instance.IsUIOpened);
        float top = !TouchInput.Available ? -GameHUD.Edge : Screen.height > Screen.width ? -236f : -72f, y = page ? -GameHUD.Edge : top;   // a phone is too narrow for the clock and a card side by side; upright: under the map and the lesson
        for (int i = 0; i < entries.Count; i++)
        {
            var rt = entries[i].rt;
            if (rt == null || !rt.gameObject.activeInHierarchy) continue;
            // over an open page a message stands at the bottom: the tabs and the page name are at the top
            float edge = page ? 0f : 1f;
            if (rt.pivot.y != edge) { rt.anchorMin = new Vector2(rt.anchorMin.x, edge); rt.anchorMax = new Vector2(rt.anchorMax.x, edge); rt.pivot = new Vector2(rt.pivot.x, edge); y = page ? (TouchInput.Available ? MenuTable.RowH + 12f : -2f) : top; rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y); }
            if (page) continue;
            if (Mathf.Abs(rt.anchoredPosition.y - y) > 0.5f) rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
            y -= rt.rect.height - 2f * UiTheme.ShadowInset + UiTheme.S3;
        }
    }
}
