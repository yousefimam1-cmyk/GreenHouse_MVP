using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>What one row card shows. Texts are translated and shaped by the caller.</summary>
public class RowCard
{
    public string icon = "", title = "", sub = "", value = "", note = "";
    public Color? valueColor;
    public float bar = -1f;              // 0..1 = a progress bar under the text, below 0 = none
    public bool dim;
    public int trend;                    // +1 / -1 = arrow beside the value
    public bool[] left, right;           // cells (calendar): amber "right" and green "left" halves per column
}

/// <summary>
/// The list used by the tablet pages and the map: rows with a picture, a name, one short line, a value on the far side and
/// if wanted a bar or calendar cells. It shows a window of rows round the selected one, with a thin scroll bar, mirrors
/// itself in Arabic and keeps its objects, so a refresh only writes texts.
/// </summary>
public class RowCards
{
    private class Row
    {
        public RectTransform rt, barRt, barFill;
        public Image bg, tile, icon, arrow;
        public TextMeshProUGUI title, sub, value, note;
        public Image[] cells; public TextMeshProUGUI[] cellText;
    }

    public readonly RectTransform root;
    public readonly LayoutElement layout;
    public Action<int> onClick;          // index of the clicked row
    public int Shown { get; private set; }
    public int First { get; private set; }

    private float width; private readonly float rowH;
    /// <summary>The list gets another width (the frame knows it only when it is laid out).</summary>
    public void SetWidth(float w) { width = w; }
    public float RowHeight => rowH;
    private readonly List<Row> rows = new List<Row>();
    private readonly TextMeshProUGUI[] heads = new TextMeshProUGUI[4];
    private readonly RectTransform track, thumb;
    private const float Gap = 4f, Side = 14f, HeadH = 34f, CellsMost = 760f;
    private float CellsW => Mathf.Min(CellsMost, width * 0.6f);
    private static readonly Color SowColor = new Color(0.33f, 0.55f, 0.27f), HarvestColor = new Color(0.72f, 0.50f, 0.12f), EmptyCell = new Color(0.957f, 0.937f, 0.894f, 0.05f);

    public RowCards(Transform parent, string name, float width, float rowHeight)
    {
        this.width = width; rowH = rowHeight;
        root = MenuKit.Rect(name, parent, typeof(LayoutElement));
        root.sizeDelta = new Vector2(width, 0f);
        layout = root.GetComponent<LayoutElement>();
        track = MenuKit.Rect("Scroll", root, typeof(Image));
        track.GetComponent<Image>().color = UiTheme.Track; track.GetComponent<Image>().raycastTarget = false;
        thumb = MenuKit.Rect("Thumb", track, typeof(Image));
        thumb.GetComponent<Image>().color = UiTheme.TextMuted; thumb.GetComponent<Image>().raycastTarget = false;
        thumb.anchorMin = Vector2.zero; thumb.anchorMax = Vector2.one; thumb.offsetMin = thumb.offsetMax = Vector2.zero;
    }

    /// <summary>Height of n rows in this many columns.</summary>
    public float HeightOf(int n, int columns = 1) { int lines = (n + columns - 1) / columns; return lines <= 0 ? 0f : lines * (rowH + Gap) - Gap; }

    /// <summary>First row of the window, so that the selected one is in it (pure, tests).</summary>
    public static int Window(int selected, int count, int most) => count <= most ? 0 : Mathf.Clamp(selected - most / 2, 0, count - most);

    public void Hide() { Shown = 0; if (root.gameObject.activeSelf) root.gameObject.SetActive(false); }

    /// <summary>selected -1 = nothing to choose. columnNames (four) = calendar cells with this heading, nowColumn lit.</summary>
    public void Show(List<RowCard> list, int selected, int most, int columns = 1, string[] columnNames = null, int nowColumn = -1)
    {
        if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
        bool rtl = Loc.IsArabic;
        First = Window(selected, list.Count, most);
        Shown = Mathf.Min(list.Count, most);
        bool scroll = list.Count > most;
        float inner = width - (scroll ? 14f : 0f), top = columnNames != null ? HeadH : 0f, w = (inner - (columns - 1) * Gap * 2f) / columns;
        layout.preferredHeight = layout.minHeight = top + HeightOf(Shown, columns);
        root.sizeDelta = new Vector2(width, layout.preferredHeight);
        for (int i = rows.Count; i < Shown; i++) rows.Add(Build(i));
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            bool on = i < Shown;
            if (r.rt.gameObject.activeSelf != on) r.rt.gameObject.SetActive(on);
            if (!on) continue;
            int col = i % columns; if (rtl) col = columns - 1 - col;
            r.rt.sizeDelta = new Vector2(w, rowH);
            r.rt.anchoredPosition = new Vector2(col * (w + Gap * 2f) + (scroll && rtl ? 14f : 0f), -top - (i / columns) * (rowH + Gap));
            Fill(r, list[First + i], First + i == selected, w, rtl, columnNames != null, nowColumn);
        }
        for (int c = 0; c < 4; c++)
        {
            if (columnNames == null) { if (heads[c] != null) heads[c].gameObject.SetActive(false); continue; }
            if (heads[c] == null) { heads[c] = MenuKit.Text(root, UiTheme.Small, UiTheme.TextDim, "Head " + c); heads[c].alignment = TextAlignmentOptions.Center; heads[c].textWrappingMode = TextWrappingModes.NoWrap; TopLeft(heads[c].rectTransform); }
            Loc.ApplyFont(heads[c]);
            heads[c].gameObject.SetActive(true);
            heads[c].text = columnNames[c]; heads[c].color = c == nowColumn ? UiTheme.Accent : UiTheme.TextMuted;
            float cw = CellsW / 4f, x = rtl ? (scroll ? 14f : 0f) + (3 - c) * cw : inner - CellsW + c * cw;
            heads[c].rectTransform.sizeDelta = new Vector2(cw, HeadH - 4f); heads[c].rectTransform.anchoredPosition = new Vector2(x, 0f);
        }
        if (track.gameObject.activeSelf != scroll) track.gameObject.SetActive(scroll);
        if (scroll)
        {   // on the far side of the reading direction
            track.anchorMin = new Vector2(rtl ? 0f : 1f, 0f); track.anchorMax = new Vector2(rtl ? 0f : 1f, 1f); track.pivot = new Vector2(rtl ? 0f : 1f, 0.5f);
            track.sizeDelta = new Vector2(5f, -top); track.anchoredPosition = new Vector2(0f, -top * 0.5f);
            thumb.anchorMax = new Vector2(1f, 1f - First / (float)list.Count); thumb.anchorMin = new Vector2(0f, 1f - (First + Shown) / (float)list.Count);
        }
    }

    private static void TopLeft(RectTransform rt) { rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f); }

    private static TextMeshProUGUI Line(Transform p, string name, float size, Color c)
    {
        var t = MenuKit.Text(p, size, c, name);
        TopLeft(t.rectTransform);
        t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Ellipsis;
        t.enableAutoSizing = true; t.fontSizeMax = size; t.fontSizeMin = UiTheme.Caption - 0.5f;
        return t;
    }

    private Row Build(int slot)
    {
        var r = new Row();
        var b = MenuKit.Button(root, "Card " + slot, () => { if (onClick != null) onClick(First + slot); }, out r.bg);
        r.rt = (RectTransform)b.transform; TopLeft(r.rt);
        var tile = MenuKit.Rect("Tile", r.rt, typeof(Image)); r.tile = tile.GetComponent<Image>(); r.tile.raycastTarget = false;
        r.tile.color = UiTheme.None; TopLeft(tile);
        r.icon = UiKit.IconImage(tile, "", rowH - 30f, UiTheme.AccentHi);
        r.title = Line(r.rt, "Title", rowH > 70f ? UiTheme.Lead : UiTheme.Body, UiTheme.Text);
        r.title.enableAutoSizing = true; r.title.fontSizeMax = r.title.fontSize; r.title.fontSizeMin = UiTheme.Caption - 0.5f;   // long place names shrink instead of ending in dots
        r.sub = Line(r.rt, "Sub", UiTheme.Small, UiTheme.TextDim);
        r.value = Line(r.rt, "Value", rowH > 70f ? UiTheme.Lead : UiTheme.Small, UiTheme.AccentHi);
        r.note = Line(r.rt, "Note", UiTheme.Caption, UiTheme.TextDim);
        r.arrow = UiKit.IconImage(r.rt, "", 22f, UiTheme.Good, "Trend"); TopLeft(r.arrow.rectTransform);
        r.barFill = UiKit.Bar(r.rt, "Bar", new Vector2(100f, UiTheme.BarH), "bar_fill_white", out Image tr, out Image fill);
        fill.color = UiTheme.Good; r.barRt = tr.rectTransform; TopLeft(r.barRt);
        return r;
    }

    private void Fill(Row r, RowCard d, bool sel, float w, bool rtl, bool cells, int now)
    {
        bool hc = GameSettings.HighContrast; MenuKit.RowStyle(r.bg, sel, hc);
        Color ink = hc && sel ? Color.black : d.dim && !sel ? UiTheme.TextMuted : UiTheme.Text;
        float tileS = rowH - 14f, x0 = 7f + tileS + Side;
        Place(r.tile.rectTransform, 7f, 7f, tileS, tileS, w, rtl);
        UiKit.SetIcon(r.icon, d.icon, sel && !hc ? UiTheme.Text : d.dim ? UiTheme.TextMuted : UiTheme.TextDim);
        float farW = cells ? CellsW : string.IsNullOrEmpty(d.value) && string.IsNullOrEmpty(d.note) ? 0f : Mathf.Min(w * 0.36f, 300f);
        float textW = w - x0 - farW - Side;
        bool one = string.IsNullOrEmpty(d.sub) && d.bar < 0f;
        Set(r.title, d.title, ink, rtl, x0, one ? 0f : 5f, textW, one ? rowH : rowH * 0.5f, w);
        float subH = d.bar >= 0f ? rowH * 0.30f : rowH * 0.40f;
        Set(r.sub, d.sub, hc && sel ? Color.black : UiTheme.TextDim, rtl, x0, rowH * 0.5f, textW, subH, w);
        bool bar = d.bar >= 0f;
        if (r.barRt.gameObject.activeSelf != bar) r.barRt.gameObject.SetActive(bar);
        if (bar) { Place(r.barRt, x0, rowH - 15f, Mathf.Min(textW, 420f), UiTheme.BarH, w, rtl); UiKit.SetBar(r.barFill, d.bar); }
        bool alone = string.IsNullOrEmpty(d.note);
        float arrowW = d.trend != 0 ? 28f : 0f, farX = w - farW - Side + 6f;
        Set(r.value, cells ? "" : d.value, hc && sel ? Color.black : d.valueColor ?? UiTheme.TextDim, !rtl, farX, alone ? 0f : 5f, farW - arrowW, alone ? rowH : rowH * 0.5f, w, rtl);
        Set(r.note, cells ? "" : d.note, hc && sel ? Color.black : UiTheme.TextDim, !rtl, farX, rowH * 0.5f, farW, rowH * 0.40f, w, rtl);
        bool ar = d.trend != 0 && !cells;
        if (r.arrow.gameObject.activeSelf != ar) r.arrow.gameObject.SetActive(ar);
        if (ar)
        {
            UiKit.SetIcon(r.arrow, d.trend > 0 ? "arrow_up" : "arrow_down", hc && sel ? Color.black : d.trend > 0 ? UiTheme.Good : UiTheme.Bad);
            Place(r.arrow.rectTransform, w - Side - 18f, (alone ? rowH : rowH * 0.5f + 8f) * 0.5f - 11f, 22f, 22f, w, rtl);
        }
        if (cells && r.cells == null)
        {
            r.cells = new Image[8]; r.cellText = new TextMeshProUGUI[8];
            for (int i = 0; i < 8; i++)
            {
                var c = MenuKit.Rect("Cell " + i, r.rt, typeof(Image)); TopLeft(c);
                r.cells[i] = c.GetComponent<Image>(); r.cells[i].raycastTarget = false;
                r.cellText[i] = Line(c, "Text", UiTheme.Caption, Color.white); MenuKit.Stretch(r.cellText[i].rectTransform, 3f);
                r.cellText[i].alignment = TextAlignmentOptions.Center;
            }
        }
        if (r.cells == null) return;
        float cw = CellsW / 4f;
        for (int i = 0; i < 8; i++)
        {   // every season: sowing on the reading side, harvest beside it; one alone takes the whole cell
            int s = i / 2; bool second = i % 2 == 1;
            bool sow = cells && d.left[s], cut = cells && d.right[s], on = cells && (second ? cut : sow || !cut);
            if (r.cells[i].gameObject.activeSelf != on) r.cells[i].gameObject.SetActive(on);
            if (!on) continue;
            bool both = sow && cut;
            float cx = w - CellsW + s * cw + 3f + (both && second ? cw * 0.5f - 2f : 0f);
            Place(r.cells[i].rectTransform, cx, 10f, both ? cw * 0.5f - 5f : cw - 6f, rowH - 20f, w, rtl);
            var c = second ? HarvestColor : sow ? SowColor : EmptyCell;
            if (s == now && !sow && !cut) c.a = 0.14f;
            r.cells[i].color = c;
            Loc.ApplyFont(r.cellText[i]);
            r.cellText[i].text = second ? UiText.T("Harvest") : sow ? UiText.T("Sow") : "";
        }
    }

    private static void Set(TextMeshProUGUI t, string s, Color c, bool right, float x, float y, float w, float h, float rowW, bool? mirror = null)
    {
        bool on = !string.IsNullOrEmpty(s) && w > 10f;
        if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
        if (!on) return;
        Loc.ApplyFont(t);
        t.alignment = right ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft;
        if (t.text != s) t.text = s;
        t.color = c;
        Place(t.rectTransform, x, y, w, h, rowW, mirror ?? right);
    }

    private static void Place(RectTransform rt, float x, float y, float w, float h, float rowW, bool mirror)
    {
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = new Vector2(mirror ? rowW - x - w : x, -y);
    }
}
