using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Makes the PC screens usable on a phone or tablet without a second set of screens: text at least 14 sp, rows and
/// arrows at least 48 dp, everything inside the safe area, the HUD moved out from under the thumbs, and pages that are
/// larger than the screen readable by dragging and pinching. All of it does nothing on a PC (TouchInput.Available false).
/// </summary>
public static class TouchUi
{
    public const float MinTextSp = 14f;
    /// <summary>Smallest canvas a menu is laid out for, in canvas units.</summary>
    public const float MinCanvasW = 880f, MinCanvasH = 500f;

    /// <summary>Tests put another screen here.</summary>
    public static TouchScreenInfo? Override;
    public static TouchScreenInfo Info => Override ?? TouchScreenInfo.Now();
    private static bool On => TouchInput.Available;

    // ---------------------------------------------------------------- scale (pure)

    /// <summary>Pixels per canvas unit of a 1920x1080 "scale with screen" canvas (match 0.5).</summary>
    public static float Unit(TouchScreenInfo i) => Mathf.Sqrt(i.width / 1920f * (i.height / 1080f));

    /// <summary>How much bigger than on a PC everything is drawn, so the smallest text (UiTheme.Caption) is 14 sp. Never smaller than 1.</summary>
    public static float ScaleFor(TouchScreenInfo i, int userPercent)
    {
        float u = Unit(i), k = Mathf.Max(1f, MinTextSp * i.Density / (UiTheme.Caption * u)) * Mathf.Max(1f, userPercent / 100f);
        float most = Mathf.Min(i.safe.w / (u * MinCanvasW), i.safe.h / (u * MinCanvasH));
        return Mathf.Max(1f, Mathf.Min(k, most));
    }

    /// <summary>Size in sp of a text of this many canvas units.</summary>
    public static float Sp(TouchScreenInfo i, float units, int userPercent = 100) => units * Unit(i) * ScaleFor(i, userPercent) / i.Density;
    /// <summary>Canvas units of a length in dp.</summary>
    public static float Units(TouchScreenInfo i, float dp, int userPercent = 100) => dp * i.Density / (Unit(i) * ScaleFor(i, userPercent));
    /// <summary>Safe area in canvas units.</summary>
    public static Vector2 CanvasSize(TouchScreenInfo i, int userPercent = 100) { float s = Unit(i) * ScaleFor(i, userPercent); return new Vector2(i.safe.w / s, i.safe.h / s); }

    public static float RowHeightFor(TouchScreenInfo i, float h, int userPercent = 100) => Mathf.Max(h, Units(i, TouchLayout.MinTarget, userPercent));
    /// <summary>List rows that fit: the panel's title, footer and padding take about 190 units.</summary>
    public static int MenuRowsFor(TouchScreenInfo i, int most, int userPercent = 100)
        => Mathf.Clamp((int)((CanvasSize(i, userPercent).y - 190f) / (RowHeightFor(i, 66f, userPercent) + 6f)), 3, most);

    // ---------------------------------------------------------------- hooks (one line each in the PC screens)

    /// <summary>SettingsApplier: reference size of a canvas. The map keeps its size (it fills the height already).</summary>
    public static Vector2 Reference(string canvas, Vector2 pc)
    {
        if (!On) return pc;
        if (canvas == "Minimap UI") return SettingsApplier.BaseReference;
        return SettingsApplier.BaseReference * (1f / ScaleFor(Info, GameSettings.UiScale));
    }
    public static int MenuRows(int most) => On ? MenuRowsFor(Info, most, GameSettings.UiScale) : most;
    public static float RowHeight(float h) => On ? RowHeightFor(Info, h, GameSettings.UiScale) : h;
    /// <summary>Make the touch area of a small button 48 dp without changing how it looks.</summary>
    public static void Grow(Image img, float w, float h)
    {
        if (!On || img == null) return;
        float min = Units(Info, TouchLayout.MinTarget, GameSettings.UiScale);
        float px = Mathf.Max(0f, (min - w) * 0.5f), py = Mathf.Max(0f, (min - h) * 0.5f);
        img.raycastPadding = new Vector4(-px, -py, -px, -py);
    }
    /// <summary>The menu column on a phone: as wide as fits, in the middle of the height (no room for the logo above).</summary>
    public static void MenuPanel(RectTransform p)
    {
        if (!On) return;
        var c = CanvasSize(Info, GameSettings.UiScale);
        float left = Mathf.Min(48f, c.x * 0.03f);
        p.anchoredPosition = new Vector2(left, 0f);
        // the close and page buttons (3 x 48 dp) keep the right edge
        p.sizeDelta = new Vector2(Mathf.Min(700f, c.x - left - Units(Info, 3f * TouchLayout.MinTarget + 4f * TouchLayout.Gap, GameSettings.UiScale)), p.sizeDelta.y);
    }
    /// <summary>No room for the cards beside the menu column.</summary>
    public static bool Narrow => On && CanvasSize(Info, GameSettings.UiScale).x < 1360f;
    /// <summary>IMGUI (co-op menu) scale.</summary>
    public static float ImGui => On ? Mathf.Clamp(MinTextSp * Info.Density / (17f * Mathf.Max(0.6f, Screen.height / 1080f)), 1f, 1.6f) : 1f;

    // ---------------------------------------------------------------- safe area

    /// <summary>Move a canvas's content into the safe area. Full-screen shades stay behind the notch.</summary>
    public static bool FitSafe(Canvas c, TouchScreenInfo i)
    {
        if (c == null) return false;
        var root = c.transform;
        var safe = root.Find("Safe Area") as RectTransform;
        bool inset = i.safe.x > 0.5f || i.safe.y > 0.5f || i.safe.Right < i.width - 0.5f || i.safe.Top < i.height - 0.5f;
        if (safe == null)
        {
            if (!inset) return false;
            safe = MenuKit.Rect("Safe Area", root);
        }
        safe.anchorMin = new Vector2(i.safe.x / i.width, i.safe.y / i.height);
        safe.anchorMax = new Vector2(i.safe.Right / i.width, i.safe.Top / i.height);
        safe.offsetMin = safe.offsetMax = Vector2.zero;
        moving.Clear();
        for (int k = 0; k < root.childCount; k++) { var t = root.GetChild(k); if (t != safe && !Shade(t.name) && !Bleeds(t as RectTransform)) moving.Add(t); }
        foreach (var t in moving) t.SetParent(safe, false);
        if (moving.Count > 0) safe.SetAsLastSibling();
        return true;
    }
    // a full-screen picture or fade
    private static bool Bleeds(RectTransform r) => r != null && r.anchorMin.x == 0f && r.anchorMin.y == 0f && r.anchorMax.x == 1f && r.anchorMax.y == 1f
        && r.offsetMin.x == 0f && r.offsetMin.y == 0f && r.offsetMax.x == 0f && r.offsetMax.y == 0f;
    private static readonly List<Transform> moving = new List<Transform>();
    private static bool Shade(string n) => n.StartsWith("Backdrop") || n.EndsWith("Shade") || n == "Bottom Bar" || n == "Full Map" || n == "Fade";

    // ---------------------------------------------------------------- HUD out from under the thumbs

    private struct Place { public Vector2 min, max, pivot, pos, size; public Vector3 scale; }
    private static readonly Dictionary<RectTransform, Place> before = new Dictionary<RectTransform, Place>();

    private static void Set(RectTransform rt, Vector2 anchor, Vector2 pos, float scale)
    {
        if (rt == null) return;
        if (!before.ContainsKey(rt)) before[rt] = new Place { min = rt.anchorMin, max = rt.anchorMax, pivot = rt.pivot, pos = rt.anchoredPosition, size = rt.sizeDelta, scale = rt.localScale };
        if (rt.anchorMin.x != anchor.x || rt.anchorMin.y != anchor.y || rt.pivot.x != anchor.x || rt.pivot.y != anchor.y) rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        if (rt.anchoredPosition.x != pos.x || rt.anchoredPosition.y != pos.y) rt.anchoredPosition = pos;   // compared first: no layout work on a still HUD
        if (rt.localScale.x != scale) rt.localScale = Vector3.one * scale;
    }

    /// <summary>A controller or mouse took over: everything back where the PC layout had it.</summary>
    public static void RestoreHud()
    {
        foreach (var kv in before)
        {
            var rt = kv.Key; if (rt == null) continue;
            rt.anchorMin = kv.Value.min; rt.anchorMax = kv.Value.max; rt.pivot = kv.Value.pivot;
            rt.anchoredPosition = kv.Value.pos; rt.sizeDelta = kv.Value.size; rt.localScale = kv.Value.scale;
        }
        before.Clear();
        if (GameHUD.Instance != null) ShowBars(GameHUD.Instance.GaugePanel, true);
    }

    private static void ShowBars(RectTransform gauges, bool on)
    {
        if (gauges == null) return;
        var row = gauges.Find("Dial row"); var bars = row != null ? row.Find("Bars") : null; var text = gauges.Find("Text");
        if (bars != null && bars.gameObject.activeSelf != on) bars.gameObject.SetActive(on);
        if (text != null && text.gameObject.activeSelf != on) text.gameObject.SetActive(on);
    }

    /// <summary>Every frame while touch leads (cheap: writes only what differs).</summary>
    public static void PlaceHud(TouchLayout l, bool detailLines)
    {
        var i = l.Info;
        float u = Unit(i), s = u * ScaleFor(i, GameSettings.UiScale);
        var mm = Minimap.Instance;
        if (mm != null && mm.MiniRoot != null)
        {
            float x = l.Prefs.rtl ? 1f : 0f, g = i.Density * TouchLayout.Gap / u;
            Set(mm.MiniRoot, new Vector2(x, 1f), new Vector2(l.Prefs.rtl ? -g : g, -g), i.Density * TouchLayout.MiniDp / (Mathf.Max(1f, mm.miniSize) * u));
        }
        var hud = GameHUD.Instance;
        if (hud == null) return;
        float from, width;
        if (l.Mode == TouchMode.Drive && hud.GaugePanel != null)
        {
            l.DialGap(out from, out width);
            bool full = width / s >= 440f;
            float w = full ? 440f : 224f;
            ShowBars(hud.GaugePanel, full);
            Set(hud.GaugePanel, new Vector2(0.5f, 0f), new Vector2((from + width * 0.5f - (i.safe.x + i.safe.w * 0.5f)) / s, GameHUD.Edge), Mathf.Min(1f, width / s / w));
            if (hud.GaugePanel.sizeDelta.x != w) hud.GaugePanel.sizeDelta = new Vector2(w, hud.GaugePanel.sizeDelta.y);
        }
        if (l.Mode == TouchMode.Walk && hud.ContextPanel != null)
        {
            // the button already says what it does: the panel only comes for a second line (growth, price, need)
            l.PromptGap(out from, out width);
            bool show = detailLines && width > l.Dp(110f);
            Set(hud.ContextPanel, new Vector2(0.5f, 0f), show ? new Vector2((from + width * 0.5f - (i.safe.x + i.safe.w * 0.5f)) / s, GameHUD.Edge) : new Vector2(0f, -5000f), 1f);
        }
        else if (hud.ContextPanel != null) Set(hud.ContextPanel, new Vector2(0.5f, 0f), new Vector2(0f, -5000f), 1f);
        if (BuildMode.IsOpen && BuildMode.Instance.Panel != null)
        {
            // the card stands under the top strip, between the minimap and the clock column
            float m = l.Dp(TouchLayout.MiniDp + 2f * TouchLayout.Gap), col = GameHUD.ColumnWidth * s, w = i.safe.w - m - col;
            float mid = i.safe.x + (l.Prefs.rtl ? col : m) + w * 0.5f;
            Set(BuildMode.Instance.Panel, new Vector2(0.5f, 1f), new Vector2((mid - (i.safe.x + i.safe.w * 0.5f)) / s, -(TouchLayout.MinTarget + TouchLayout.Gap) * i.Density / s), 1f);
            float units = Mathf.Min(760f, w / s);
            if (BuildMode.Instance.Panel.sizeDelta.x != units) BuildMode.Instance.Panel.sizeDelta = new Vector2(units, BuildMode.Instance.Panel.sizeDelta.y);
        }
        var life = PlayerLife.Instance;
        if (life != null && life.Hud != null && life.Hud.Panel != null)
            Set(life.Hud.Panel, new Vector2(0.5f, 1f), new Vector2(0f, -(TouchLayout.MinTarget + 2f * TouchLayout.Gap) * i.Density / s), 1f);
    }

    /// <summary>Full map beside the list of places, with the thumb column free.</summary>
    public static void PlaceMap(TouchLayout l)
    {
        var mm = Minimap.Instance;
        if (mm == null || mm.FullMapRect == null || mm.FullMapRect.parent == null) return;
        var frame = mm.FullMapRect.parent.parent as RectTransform;
        if (frame == null) return;
        float u = Unit(l.Info), right = l.Dp(TouchLayout.MinTarget + 2f * TouchLayout.Gap) + (l.Info.width - l.Info.safe.Right);
        Set(frame, new Vector2(1f, 0.5f), new Vector2(-right / u, 0f), Mathf.Min(1f, l.Info.safe.h / u / 920f));
        var legend = frame.parent != null ? frame.parent.Find("Legend") : null;
        if (legend != null && legend.gameObject.activeSelf) legend.gameObject.SetActive(false);
    }

    /// <summary>World map list: height and number of places that fit.</summary>
    public static float MapListHeight(float pc) => On ? Mathf.Min(pc, CanvasSize(Info, GameSettings.UiScale).y - 24f) : pc;
    public static int MapListRows(int pc) => On ? Mathf.Clamp((int)((MapListHeight(860f) - 180f) / 44f), 3, pc) : pc;

    // ---------------------------------------------------------------- the open page

    /// <summary>The panel of the topmost open screen (null for lists and small cards).</summary>
    public static RectTransform TopPanel(IList<Canvas> canvases)
    {
        Canvas top = null;
        for (int i = 0; i < canvases.Count; i++)
        {
            var c = canvases[i];
            if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) continue;
            if (c.sortingOrder <= 45 || c.sortingOrder >= 90 || c.sortingOrder == 70) continue;   // HUD, tutorials, menus, messages
            if (top == null || c.sortingOrder > top.sortingOrder) top = c;
        }
        if (top == null) return null;
        Transform root = top.transform.Find("Safe Area");
        if (root == null || root.childCount == 0) root = top.transform;
        RectTransform best = null; float area = 0f;
        for (int k = 0; k < root.childCount; k++)
        {
            var rt = root.GetChild(k) as RectTransform;
            if (rt == null || !rt.gameObject.activeSelf || Shade(rt.name)) continue;
            if (rt.anchorMin.x != 0.5f || rt.anchorMax.x != 0.5f || rt.anchorMin.y != 0.5f || rt.anchorMax.y != 0.5f) continue;
            float a = rt.rect.width * rt.rect.height;
            if (a > area) { area = a; best = rt; }
        }
        return best;
    }
}
