using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One cell of a table: a text, a number, a bar or a picture. Texts are translated and shaped by the caller.</summary>
public class TableCell
{
    public string text = "", icon = "";
    public Color? color;
    public float bar = -1f;      // 0..1 = a bar instead of a text
    public int trend;            // +1 / -1 = arrow beside the text
    public static implicit operator TableCell(string s) => new TableCell { text = s ?? "" };
}

public class TableRow
{
    public string item = "", icon = "";      // picture of this item (ItemCard.Picture) or a kit icon
    public TableCell[] cells;
    public bool dim, strong;                  // not owned yet / a line of totals
}

/// <summary>A picture, a name and at most five facts about the chosen row, and what can be done with it.</summary>
public class TableDetail
{
    public struct Fact { public string icon, text; public float bar; public Color? color; }
    public string item = "", icon = "", title = "";
    public Texture picture;                   // instead of the item's picture (the map)
    public Texture photo;                     // a wide picture (the farm, a map card), cut to fit
    public string eyebrow = "", words = "";   // shaped: a small line above the name, a text to read under the facts
    public struct Shown { public string item, icon; public bool have; }
    public List<Shown> gallery;               // small pictures: what is collected and what is missing
    public readonly List<Fact> facts = new List<Fact>();
    public string[] actions;                  // shaped; null = nothing to do
    public int action;
    public bool turn;                         // one action shown at a time, with arrows (a setting)
    public void Add(string icon, string text, Color? color = null) { if (!string.IsNullOrEmpty(text)) facts.Add(new Fact { icon = icon, text = text, bar = -1f, color = color }); }
    public void Bar(string icon, float value, Color? color = null) => facts.Add(new Fact { icon = icon, text = "", bar = Mathf.Clamp01(value), color = color });
}

/// <summary>What one page of the menu shows: a table and beside it the chosen row.</summary>
public class TablePage
{
    public string[] heads;                    // shaped; the first column has the picture and the name
    public float[] widths;                    // shares of the table's width, same length
    public readonly List<TableRow> rows = new List<TableRow>();
    public TableDetail detail;
    public string empty = "";                 // instead of rows
}

/// <summary>
/// Draws a TablePage into the content area of the MenuFrame: big rows with a picture, few columns, the chosen row lit, a
/// thin scroll bar, and the picture card of the chosen row on the far side (on a narrow phone only its action line).
/// Keeps its objects: a refresh only writes texts. A click picks a row, a click on the picked row or on an action acts.
/// </summary>
public class MenuTable
{
    private class CellUi { public TextMeshProUGUI text; public RectTransform track, fill; public Image fillImg, arrow; }
    private class RowUi { public RectTransform rt; public Image bg, art, icon; public readonly List<CellUi> cells = new List<CellUi>(); }

    public Action<int> onRow, onAction;
    public Action<int> onTurn;                // the arrows beside a single shown action
    public int Shown { get; private set; }
    public int First { get; private set; }

    public readonly RectTransform root;
    private readonly RectTransform list, track, thumb;
    private readonly DetailCard card;
    private readonly List<RowUi> rows = new List<RowUi>();
    private readonly List<TextMeshProUGUI> heads = new List<TextMeshProUGUI>();
    private readonly TextMeshProUGUI empty;
    private readonly List<Image> actBg = new List<Image>(); private readonly List<TextMeshProUGUI> actText = new List<TextMeshProUGUI>();
    private readonly RectTransform turnL, turnR;
    public const float HeadH = 40f, Gap = 4f, CardW = 560f;

    public MenuTable(Transform parent)
    {
        root = MenuKit.Rect("Table", parent); MenuKit.Stretch(root);
        list = MenuKit.Rect("List", root); card = new DetailCard(root);
        track = MenuKit.Rect("Scroll", list, typeof(Image)); track.GetComponent<Image>().color = UiTheme.Track; track.GetComponent<Image>().raycastTarget = false;
        thumb = MenuKit.Rect("Thumb", track, typeof(Image)); thumb.GetComponent<Image>().color = UiTheme.TextMuted; thumb.GetComponent<Image>().raycastTarget = false;
        empty = MenuKit.Text(list, UiTheme.Lead, UiTheme.TextDim, "Empty"); empty.alignment = TextAlignmentOptions.Center; MenuKit.Stretch(empty.rectTransform);
        turnL = Turn("<", "chevron_left", -1); turnR = Turn(">", "chevron_right", 1);
    }

    private RectTransform Turn(string n, string icon, int dir)
    {
        Image bg; var b = MenuKit.Button(root, "Turn " + n, () => { if (onTurn != null) onTurn(dir); }, out bg);
        UiKit.IconImage(b.transform, icon, 26f, UiTheme.Text);
        return (RectTransform)b.transform;
    }

    private static void Shrink(TextMeshProUGUI t, float size) { t.textWrappingMode = TextWrappingModes.NoWrap; t.enableAutoSizing = true; t.fontSizeMax = size; t.fontSizeMin = UiTheme.Caption; t.overflowMode = TextOverflowModes.Ellipsis; }

    public void Hide() { Shown = 0; if (root.gameObject.activeSelf) root.gameObject.SetActive(false); }

    /// <summary>Row height for this screen: 64 units, at least a finger on a phone.</summary>
    public static float RowH => TouchUi.RowHeight(64f);

    /// <summary>Draw the page; selected -1 = nothing to choose.</summary>
    public void Show(TablePage p, int selected, float width, float height)
    {
        if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
        bool rtl = Loc.IsArabic, side = p.detail != null && width >= 1150f, acts = p.detail != null && p.detail.actions != null && p.detail.actions.Length > 0;
        float below = acts && !side ? RowH + 8f : 0f, w = side ? width - CardW - UiTheme.S6 : width, h = height - below, rowH = RowH;
        Place(list, 0f, 0f, w, h, width, rtl);
        bool head = p.heads != null && p.rows.Count > 0;
        float top = head ? HeadH : 0f;
        int most = Mathf.Max(1, Mathf.FloorToInt((h - top + Gap) / (rowH + Gap)));
        First = RowCards.Window(Mathf.Max(0, selected), p.rows.Count, most); Shown = Mathf.Min(p.rows.Count, most);
        bool scroll = p.rows.Count > most; float inner = w - (scroll ? 16f : 0f);
        int cols = p.widths != null ? p.widths.Length : 1; float sum = 0f; for (int c = 0; c < cols; c++) sum += p.widths != null ? p.widths[c] : 1f;
        for (int c = 0; c < Mathf.Max(cols, heads.Count); c++)
        {
            if (c >= heads.Count) { heads.Add(MenuKit.Text(list, UiTheme.Small, UiTheme.TextMuted, "Head " + c)); Shrink(heads[c], UiTheme.Small); }
            bool on = head && c < cols; if (heads[c].gameObject.activeSelf != on) heads[c].gameObject.SetActive(on);
        }
        for (int i = 0; i < Mathf.Max(Shown, rows.Count); i++)
        {
            if (i >= rows.Count) rows.Add(Build(i));
            var r = rows[i]; bool on = i < Shown;
            if (r.rt.gameObject.activeSelf != on) r.rt.gameObject.SetActive(on);
            if (!on) continue;
            Place(r.rt, 0f, top + i * (rowH + Gap), inner, rowH, w, rtl);
            Fill(r, p.rows[First + i], First + i == selected, cols);
        }
        // columns: head and cells in one go
        float x = 0f;
        for (int c = 0; c < cols; c++)
        {
            float cw = inner * p.widths[c] / sum, pad = c == 0 ? rowH + 18f : 8f;
            bool first = c == 0;
            if (head) { Loc.ApplyFont(heads[c]); heads[c].text = p.heads[c]; heads[c].alignment = first ? (rtl ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft) : TextAlignmentOptions.Center; Place(heads[c].rectTransform, x + (first ? 14f : 4f), 0f, cw - 8f, HeadH - 6f, w, rtl); }
            for (int i = 0; i < Shown; i++) PlaceCell(rows[i].cells[c], x + pad, cw - pad - 8f, rowH, inner, rtl, first);
            x += cw;
        }
        if (track.gameObject.activeSelf != scroll) track.gameObject.SetActive(scroll);
        if (scroll) { Place(track, w - 6f, top, 6f, h - top, w, rtl); thumb.anchorMin = new Vector2(0f, 1f - (First + Shown) / (float)p.rows.Count); thumb.anchorMax = new Vector2(1f, 1f - First / (float)p.rows.Count); thumb.offsetMin = thumb.offsetMax = Vector2.zero; }
        bool none = p.rows.Count == 0 && p.empty != "";
        if (empty.gameObject.activeSelf != none) empty.gameObject.SetActive(none);
        if (none) { Loc.ApplyFont(empty); empty.text = p.empty; }
        int buttons = !acts ? 0 : p.detail.turn || p.detail.actions.Length > 3 ? 1 : p.detail.actions.Length;
        if (side) card.Show(p.detail, width - CardW, CardW, height, width, buttons > 0 ? buttons * (UiTheme.ButtonH + 8f) + UiTheme.S5 : 0f, rtl); else card.Hide();
        ShowActions(p.detail, acts, side, width, height, rtl);
    }

    private RowUi Build(int slot)
    {
        var r = new RowUi(); Image bg;
        var b = MenuKit.Button(list, "Card " + slot, () => { if (onRow != null) onRow(First + slot); }, out bg);
        r.bg = bg; r.rt = (RectTransform)b.transform;
        r.art = ItemCard.ArtImage(r.rt, "Picture"); r.icon = UiKit.IconImage(r.rt, "", 32f, UiTheme.TextDim);
        return r;
    }

    private void Fill(RowUi r, TableRow d, bool sel, int cols)
    {
        bool hc = GameSettings.HighContrast, rtl = Loc.IsArabic;
        MenuKit.RowStyle(r.bg, sel, hc); if (d.strong && !sel) UiKit.Plate(r.bg, UiTheme.RowHover);
        Color ink = hc && sel ? Color.black : d.dim && !sel ? UiTheme.TextMuted : UiTheme.Text;
        float h = RowH, near = rtl ? 1f : 0f, dir = rtl ? -1f : 1f;
        ItemCard.Picture(r.art, r.icon, d.item, d.icon, MenuKit.OnRow(sel, d.dim ? UiTheme.TextMuted : UiTheme.TextDim), d.dim);
        MenuFrame.Box(r.art.rectTransform, new Vector2(near, 0.5f), new Vector2(near, 0.5f), new Vector2(near, 0.5f), new Vector2(dir * 4f, 0f), new Vector2(h + 6f, h - 6f));
        MenuFrame.Box(r.icon.rectTransform, new Vector2(near, 0.5f), new Vector2(near, 0.5f), new Vector2(near, 0.5f), new Vector2(dir * 20f, 0f), new Vector2(Mathf.Min(34f, h - 28f), Mathf.Min(34f, h - 28f)));
        for (int c = 0; c < Mathf.Max(cols, r.cells.Count); c++)
        {
            if (c >= r.cells.Count) r.cells.Add(NewCell(r.rt, c));
            var ui = r.cells[c]; var cell = c < cols && c < d.cells.Length ? d.cells[c] : null;
            bool text = cell != null && cell.text != "", bar = cell != null && cell.bar >= 0f, arrow = cell != null && (cell.trend != 0 || cell.icon != "");
            if (ui.text.gameObject.activeSelf != text) ui.text.gameObject.SetActive(text);
            if (ui.track.gameObject.activeSelf != bar) ui.track.gameObject.SetActive(bar);
            if (ui.arrow.gameObject.activeSelf != arrow) ui.arrow.gameObject.SetActive(arrow);
            if (text) { Loc.ApplyFont(ui.text); if (ui.text.text != cell.text) ui.text.text = cell.text; ui.text.color = hc && sel ? ink : cell.color ?? (c == 0 || sel ? ink : d.dim ? UiTheme.TextMuted : UiTheme.TextDim); ui.text.fontStyle = c == 0 || d.strong ? FontStyles.Bold : FontStyles.Normal; }
            if (bar) { UiKit.SetBar(ui.fill, cell.bar); ui.fillImg.color = cell.color ?? (cell.bar < 0.2f ? UiTheme.Bad : cell.bar < 0.45f ? UiTheme.Warn : UiTheme.Good); }
            if (arrow) UiKit.SetIcon(ui.arrow, cell.icon != "" ? cell.icon : cell.trend > 0 ? "arrow_up" : "arrow_down", hc && sel ? Color.black : cell.icon != "" ? cell.color ?? UiTheme.TextDim : cell.trend > 0 ? UiTheme.Good : UiTheme.Bad);
        }
    }

    private static CellUi NewCell(RectTransform row, int c)
    {
        var u = new CellUi { text = MenuKit.Text(row, UiTheme.Lead, UiTheme.Text, "Cell " + c) };
        Shrink(u.text, UiTheme.Lead);
        u.fill = UiKit.Bar(row, "Bar " + c, new Vector2(100f, UiTheme.BarH), "bar_fill_white", out Image tr, out u.fillImg); u.track = tr.rectTransform;
        u.arrow = UiKit.IconImage(row, "", 26f, UiTheme.Good, "Mark " + c);
        return u;
    }

    private static void PlaceCell(CellUi u, float x, float w, float rowH, float rowW, bool rtl, bool first)
    {
        bool mark = u.arrow.gameObject.activeSelf, text = u.text.gameObject.activeSelf;
        if (text)
        {
            Place(u.text.rectTransform, x, 0f, w - (mark ? 34f : 0f), rowH, rowW, rtl);
            u.text.alignment = first ? (rtl ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft) : TextAlignmentOptions.Center;
        }
        if (mark) Place(u.arrow.rectTransform, text ? x + w - 32f : x + (w - 34f) * 0.5f, (rowH - (text ? 26f : 34f)) * 0.5f, text ? 26f : 34f, text ? 26f : 34f, rowW, rtl);
        if (u.track.gameObject.activeSelf) { float bw = Mathf.Min(w - 12f, 190f); Place(u.track, x + (w - bw) * 0.5f, (rowH - UiTheme.BarH) * 0.5f, bw, UiTheme.BarH, rowW, rtl); }
    }

    /// <summary>Facts as lines of a picture and a few words, or a picture and a bar (shop and menu).</summary>
    public static void Facts(List<TableDetail.Fact> facts, RectTransform box, float w, float lineH, bool rtl, List<Image> icons, List<TextMeshProUGUI> texts, List<RectTransform> tracks, List<RectTransform> fills, float room = 9999f)
    {
        int most = Mathf.Min(facts.Count, Mathf.FloorToInt(Mathf.Max(0f, room) / lineH));   // only what fits above the buttons
        for (int i = 0; i < Mathf.Max(facts.Count, icons.Count); i++)
        {
            if (i >= icons.Count)
            {
                icons.Add(UiKit.IconImage(box, "", 28f, UiTheme.TextDim, "Fact icon " + i));
                var t = MenuKit.Text(box, UiTheme.Body, UiTheme.Text, "Fact " + i); Shrink(t, UiTheme.Body); texts.Add(t);
                fills.Add(UiKit.Bar(box, "Fact bar " + i, new Vector2(100f, UiTheme.BarH), "bar_fill_white", out Image tr, out Image fl)); tracks.Add(tr.rectTransform);
            }
            bool on = i < most, bar = on && facts[i].bar >= 0f;
            icons[i].gameObject.SetActive(on); texts[i].gameObject.SetActive(on && !bar); tracks[i].gameObject.SetActive(bar);
            if (!on) continue;
            var f = facts[i]; float y = i * lineH;
            UiKit.SetIcon(icons[i], f.icon, f.color ?? UiTheme.TextDim); Place(icons[i].rectTransform, 0f, y + (lineH - 28f) * 0.5f, 28f, 28f, w, rtl);
            if (bar) { UiKit.SetBar(fills[i], f.bar); fills[i].GetComponent<Image>().color = f.color ?? (f.bar < 0.2f ? UiTheme.Bad : f.bar < 0.45f ? UiTheme.Warn : UiTheme.Good); Place(tracks[i], 46f, y + (lineH - UiTheme.BarH) * 0.5f, w - 46f, UiTheme.BarH, w, rtl); }
            else { Loc.ApplyFont(texts[i]); texts[i].text = f.text; texts[i].color = f.color ?? UiTheme.Text; texts[i].alignment = rtl ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft; Place(texts[i].rectTransform, 46f, y, w - 46f, lineH, w, rtl); }
        }
    }

    // up to three actions as buttons; more of them as one button with arrows
    private void ShowActions(TableDetail d, bool acts, bool side, float width, float height, bool rtl)
    {
        int n = acts ? d.actions.Length : 0; bool one = n > 3 || (n > 0 && d.turn); int show = one ? 1 : n;
        float h = side ? UiTheme.ButtonH : RowH, gap = UiTheme.S2, x0 = side ? width - CardW + UiTheme.S6 : 0f, room = side ? CardW - 2f * UiTheme.S6 : width, y = side ? 0f : height - h;
        for (int i = 0; i < Mathf.Max(show, actBg.Count); i++)
        {
            if (i >= actBg.Count)
            {
                int k = i; Image bg; var b = MenuKit.Button(root, "Action " + i, () => { if (onAction != null) onAction(k); }, out bg); actBg.Add(bg);
                var t = MenuKit.Text(b.transform, UiTheme.Body, UiTheme.Text, "Label"); Shrink(t, UiTheme.Body); t.alignment = TextAlignmentOptions.Center; MenuKit.Stretch(t.rectTransform, 8f); actText.Add(t);
            }
            bool on = i < show; if (actBg[i].gameObject.activeSelf != on) actBg[i].gameObject.SetActive(on);
            if (!on) continue;
            int a = one ? Mathf.Clamp(d.action, 0, n - 1) : i; bool lit = a == d.action;
            Loc.ApplyFont(actText[i]); actText[i].text = d.actions[a];
            MenuKit.ButtonStyle(actBg[i], actText[i], lit); actText[i].fontStyle = FontStyles.Bold;
            if (one) Place(actBg[i].rectTransform, x0 + h + gap, side ? height - h - UiTheme.S5 : y, room - 2f * (h + gap), h, width, rtl);
            else if (side) Place(actBg[i].rectTransform, x0, height - (show - i) * (h + gap) - UiTheme.S4, room, h, width, rtl);
            else { float bw = (room - gap * (show - 1)) / show; Place(actBg[i].rectTransform, x0 + i * (bw + gap), y, bw, h, width, rtl); }
        }
        turnL.gameObject.SetActive(one); turnR.gameObject.SetActive(one);
        if (one) { float ty = side ? height - h - UiTheme.S5 : y; Place(rtl ? turnR : turnL, x0, ty, h, h, width, rtl); Place(rtl ? turnL : turnR, x0 + room - h, ty, h, h, width, rtl); }
    }

    /// <summary>Put a box at x, y (from the top corner of the reading side) of a parent of width rowW.</summary>
    internal static void Place(RectTransform rt, float x, float y, float w, float h, float rowW, bool mirror)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = new Vector2(mirror ? rowW - x - w : x, -y);
    }
}
