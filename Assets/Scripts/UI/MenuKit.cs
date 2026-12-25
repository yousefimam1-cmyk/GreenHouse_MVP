using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Small helpers to build screen-space UI from code (canvas, panels, texts, buttons).</summary>
public static class MenuKit
{
    // Colours come from the design tokens (UiTheme in UiKit.cs)
    public static readonly Color PanelColor = UiTheme.GlassStrong;
    public static readonly Color RowColor = UiTheme.Row;
    public static readonly Color RowSelected = UiTheme.Accent;
    public static readonly Color Orange = UiTheme.Accent;
    // Settings > Accessibility > High-contrast menus
    public static readonly Color PanelHighContrast = new Color(0f, 0f, 0f, 1f);
    public static readonly Color RowHighContrast = new Color(1f, 1f, 1f, 0.16f);
    public static readonly Color RowSelectedHighContrast = new Color(1f, 0.85f, 0f, 1f);

    public static Canvas Canvas(string name, Transform parent, int order)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(parent, false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = SettingsApplier.UiReference;   // Settings > Accessibility > Text and UI size
        scaler.matchWidthOrHeight = 0.5f;
        return canvas;
    }

    public static RectTransform Rect(string name, Transform parent, params Type[] comps)
    {
        var all = new List<Type> { typeof(RectTransform) }; all.AddRange(comps);
        var go = new GameObject(name, all.ToArray());
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    public static void Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
    }

    /// <summary>Full-screen dark backdrop that also blocks clicks to the world behind.</summary>
    public static Image Backdrop(Transform parent, float alpha)
    {
        var rt = Rect("Backdrop", parent, typeof(Image));
        Stretch(rt);
        var img = rt.GetComponent<Image>();
        var c = UiTheme.Scrim; c.a = alpha; img.color = c;
        img.raycastTarget = true;
        return img;
    }

    /// <summary>Centered auto-height panel with a vertical layout.</summary>
    public static RectTransform Panel(string name, Transform parent, float width)
    {
        var rt = Rect(name, parent, typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(width, 0);
        var pimg = rt.GetComponent<Image>();
        if (!UiKit.Sliced(pimg, "panel")) pimg.color = PanelColor;   // kit frame (Resources/UI/Kit) or the flat colour
        var vl = rt.GetComponent<VerticalLayoutGroup>();
        // padding = baked shadow margin (UiTheme.ShadowInset) + 24 px inside the glass
        vl.padding = new RectOffset(38, 38, 34, 34); vl.spacing = UiTheme.S3;
        vl.childControlWidth = vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
        rt.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        return rt;
    }

    public static TextMeshProUGUI Text(Transform parent, float size, Color color, string name = "Text")
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<TextMeshProUGUI>();
        Loc.ApplyFont(t);   // from the first letter: measuring Arabic in the default font gave warnings and wrong widths
        t.fontSize = size; t.color = color; t.richText = true; t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.Normal;
        Loc.ExcludeFromScene(t);
        return t;
    }

    /// <summary>A clickable row (Image + MenuClick).</summary>
    public static MenuClick Button(Transform parent, string name, Action onClick, out Image bg)
    {
        var rt = Rect(name, parent, typeof(Image), typeof(MenuClick));
        bg = rt.GetComponent<Image>();
        if (!UiKit.Sliced(bg, "button")) bg.color = RowColor;
        bg.pixelsPerUnitMultiplier = 1.4f;   // slightly tighter corner radius on the 52 px rows
        bg.raycastTarget = true;
        var click = rt.GetComponent<MenuClick>();
        click.onClick = onClick;
        return click;
    }

    /// <summary>Kit sprite for a menu row (plain / selected / high-contrast). False when the kit is not available.</summary>
    public static bool RowStyle(Image bg, bool selected, bool highContrast)
    {
        if (bg == null || !UiKit.Enabled) return false;
        if (!UiKit.Sliced(bg, highContrast ? (selected ? "button_hc" : "button") : selected ? "button_selected" : "button")) return false;
        if (highContrast && !selected) bg.color = new Color(1f, 1f, 1f, 2f);   // brighter rows under the black panel
        return true;
    }

    public static string Title(string s) => "<color=" + UiTheme.AccentHex + "><b>" + s + "</b></color>";
}

/// <summary>One line of a code-built menu: a button, or a setting changed with left / right.</summary>
public class MenuRow
{
    public Func<string> label;          // already translated
    public Func<string> value;          // optional (shown on the other side), already translated
    public Action confirm;              // Enter / A / click
    public Action<int> adjust;          // Left / Right (-1 / +1); also the < > buttons
    public Func<bool> enabled;          // greyed out and skipped when false
    public Func<Color> accent;          // optional colour bar on the reading side (Career slot cards: the map's flag colour)
    public float height;                // optional row height (0 = automatic: 66, or 96 for two-line rows)
    public string icon;                 // optional UiKit icon on the reading side (main menu entries)

    /// <summary>Give the row an icon (UiKit icon name); returns the row for chaining.</summary>
    public MenuRow WithIcon(string name) { icon = name; return this; }
    /// <summary>A big picture instead of the row number (goods, recipes).</summary>
    public MenuRow WithPicture(string name) { icon = name; picture = true; return this; }
    public bool picture;
    /// <summary>A rendered picture (ItemCard.PictureOf) on the reading side: maps, goods.</summary>
    public string item;
    public MenuRow WithItem(string id) { item = id; return this; }

    public static MenuRow Button(Func<string> label, Action confirm) => new MenuRow { label = label, confirm = confirm };
    public static MenuRow Setting(Func<string> label, Func<string> value, Action<int> adjust) => new MenuRow { label = label, value = value, adjust = adjust, confirm = () => adjust(1) };

    internal RectTransform rt;
    internal Image bg;
    internal TextMeshProUGUI text, valueText;
    internal MenuClick button;
    internal RectTransform minus, plus;
    internal Image accentBar, iconImg, art;
    internal TextMeshProUGUI minusText, plusText;
    public bool IsEnabled => enabled == null || enabled();
}

/// <summary>
/// A navigable list panel (title, rows, footer) used by the main / pause / settings menus.
/// Up / Down (arrows, W S, D-pad, stick) select, Left / Right adjust, Enter / A confirm, number keys pick a row.
/// </summary>
public class MenuList
{
    public const int MaxVisible = 10;
    /// <summary>Rows shown at once (less when the rows are tall).</summary>
    public int MostRows = MaxVisible;
    private const float ValueWidth = 210f, ValueSide = ValueWidth + 110f;
    public RectTransform Panel { get; private set; }
    public int Selected { get; private set; }
    public IReadOnlyList<MenuRow> Rows => rows;

    private readonly TextMeshProUGUI title, footer;
    private readonly Image titleRule;
    private readonly RectTransform list;
    private readonly List<MenuRow> rows = new List<MenuRow>();
    private Func<string> titleText, footerText;
    private string shownTitle;
    private bool framed; private float frameW, frameH; private int columns = 1;
    /// <summary>Tiles beside each other instead of lines (the pause menu); 1 = lines.</summary>
    public int Columns => framed ? columns : 1;
    /// <summary>After every refresh (the frame around the list writes its name and keys).</summary>
    public Action onRefresh;
    public string TitlePlain => KeyPrompt.Plain(titleText != null ? titleText() : "");
    public string FooterText => footerText != null ? footerText() : "";

    /// <summary>Inside the MenuFrame: no plate, name and keys of its own. columns &gt; 1: big tiles with a picture.</summary>
    public bool SetFrame(bool on, float width = 0f, float height = 0f, int columns = 1)
    {
        bool changed = on != framed || (on && (width != frameW || height != frameH || Mathf.Max(1, columns) != this.columns));
        framed = on; frameW = width; frameH = height; this.columns = Mathf.Max(1, columns);
        Panel.GetComponent<Image>().enabled = !on; Panel.GetComponent<VerticalLayoutGroup>().enabled = !on; Panel.GetComponent<ContentSizeFitter>().enabled = !on;
        title.gameObject.SetActive(!on); footer.gameObject.SetActive(!on);
        list.GetComponent<VerticalLayoutGroup>().enabled = Columns == 1;
        if (!on) return changed;
        bool rtl = Loc.IsArabic; float x = rtl ? 1f : 0f;
        MenuFrame.Box(Panel, new Vector2(x, 1f), new Vector2(x, 1f), new Vector2(x, 1f), Vector2.zero, new Vector2(width, height));
        MenuFrame.Box(list, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, height));
        return changed;
    }

    public MenuList(Transform parent, float width)
    {
        Panel = MenuKit.Panel("Menu", parent, width);
        title = MenuKit.Text(Panel, UiTheme.Heading + 4f, UiTheme.Text, "Title");
        title.textWrappingMode = TextWrappingModes.NoWrap;
        titleRule = UiKit.Rule(title.rectTransform);
        list = MenuKit.Rect("Rows", Panel, typeof(VerticalLayoutGroup));
        var ll = list.GetComponent<VerticalLayoutGroup>();
        ll.spacing = UiTheme.S1 + 2f; ll.childControlWidth = ll.childControlHeight = true; ll.childForceExpandWidth = true; ll.childForceExpandHeight = false;
        ll.padding = new RectOffset(0, 0, (int)UiTheme.S3, 0);
        footer = MenuKit.Text(Panel, UiTheme.Small, UiTheme.TextDim, "Footer");
        footer.textWrappingMode = TextWrappingModes.NoWrap;
    }

    /// <summary>A page that opens or scrolls under a mouse nobody touches must not move the choice of a keyboard or controller.</summary>
    private Vector2 restingPointer;
    private static Vector2 Pointer() => UnityEngine.InputSystem.Mouse.current != null ? UnityEngine.InputSystem.Mouse.current.position.ReadValue() : Vector2.zero;
    private bool PointerMoved() { Vector2 p = Pointer(); return Mathf.Abs(p.x - restingPointer.x) + Mathf.Abs(p.y - restingPointer.y) > 2f; }

    public void Show(Func<string> titleText, List<MenuRow> newRows, Func<string> footerText, int select = 0)
    {
        this.titleText = titleText; this.footerText = footerText; restingPointer = Pointer();
        foreach (var r in rows) if (r.rt != null) UnityEngine.Object.Destroy(r.rt.gameObject);
        rows.Clear();
        rows.AddRange(newRows);
        foreach (var r in rows) BuildRow(r);
        Selected = Mathf.Clamp(select, 0, Mathf.Max(0, rows.Count - 1));
        if (rows.Count > 0 && !rows[Selected].IsEnabled) Move(1);
        Refresh();
        string t = title.text;
        if (t != shownTitle) UiMotion.Play(Panel);   // a new screen fades / scales the panel in (not a rebuild of the same one)
        shownTitle = t;
    }

    private void BuildRow(MenuRow r)
    {
        int index = rows.IndexOf(r);
        r.button = MenuKit.Button(list, "Row " + index, () => { Selected = rows.IndexOf(r); if (r.IsEnabled && r.confirm != null) r.confirm(); Refresh(); }, out r.bg);
        r.button.onHover = () => { int i = rows.IndexOf(r); if (PointerMoved() && i >= 0 && i != Selected && r.IsEnabled) { Selected = i; Refresh(); } };
        r.rt = (RectTransform)r.button.transform;
        r.rt.gameObject.AddComponent<LayoutElement>().minHeight = TouchUi.RowHeight(r.height > 0f ? r.height : r.item != null ? 128f : r.label != null && r.label().Contains("\n") ? 96f : 66f);   // two-line rows (map / start choice)
        if (r.accent != null)
        {
            var bar = MenuKit.Rect("Accent", r.rt, typeof(Image));
            r.accentBar = bar.GetComponent<Image>();
            r.accentBar.raycastTarget = false;
        }
        if (!string.IsNullOrEmpty(r.icon) && UiKit.HasIcon(r.icon)) r.iconImg = UiKit.IconImage(r.rt, r.icon, r.picture ? 52f : 34f, UiTheme.TextDim);
        if (r.item != null) r.art = ItemCard.ArtImage(r.rt, "Picture");
        r.text = MenuKit.Text(r.rt, UiTheme.Lead + 2f, UiTheme.Text, "Label");
        string first = r.label != null ? r.label() : "";
        bool twoLines = first.Contains("\n");
        if (!twoLines && r.value == null && r.adjust == null && r.text.GetPreferredValues(first).x * (UiTheme.Caption / UiTheme.Lead) > Panel.sizeDelta.x - 120f)
        { twoLines = true; r.rt.GetComponent<LayoutElement>().minHeight = Mathf.Max(84f, r.height); }   // too long even in small letters: wrap
        if (!twoLines) r.text.textWrappingMode = TextWrappingModes.NoWrap;   // one line: a long name gets a little smaller, it never runs into the next row
        r.text.enableAutoSizing = true;
        r.text.fontSizeMin = UiTheme.Caption; r.text.fontSizeMax = UiTheme.Lead + 2f;
        r.text.overflowMode = TextOverflowModes.Ellipsis;
        if (r.value != null || r.adjust != null) r.valueText = MenuKit.Text(r.rt, UiTheme.Lead, UiTheme.AccentHi, "Value");
        if (r.valueText != null)
        {
            r.valueText.textWrappingMode = TextWrappingModes.NoWrap; r.valueText.enableAutoSizing = true;
            r.valueText.fontSizeMin = UiTheme.Caption; r.valueText.fontSizeMax = UiTheme.Lead; r.valueText.overflowMode = TextOverflowModes.Ellipsis;
        }
        if (r.adjust != null)
        {
            r.minus = SmallButton(r.rt, "<", () => { Selected = rows.IndexOf(r); r.adjust(-1); Refresh(); }, out r.minusText);
            r.plus = SmallButton(r.rt, ">", () => { Selected = rows.IndexOf(r); r.adjust(1); Refresh(); }, out r.plusText);
        }
    }

    private static RectTransform SmallButton(RectTransform row, string label, Action click, out TextMeshProUGUI t)
    {
        Image bg;
        var b = MenuKit.Button(row, "Adjust " + label, click, out bg);
        bg.color = new Color(1f, 1f, 1f, 0.12f);
        var rt = (RectTransform)b.transform;
        t = MenuKit.Text(rt, 24, Color.white);
        MenuKit.Stretch(t.rectTransform);
        t.alignment = TextAlignmentOptions.Center;
        t.text = label;
        return rt;
    }

    /// <summary>Re-translate and lay out (call after a language change or value change).</summary>
    public void Refresh()
    {
        bool rtl = Loc.IsArabic;
        bool hc = GameSettings.HighContrast;   // Settings > Accessibility > High-contrast menus
        var panelImg = Panel.GetComponent<Image>();
        if (panelImg != null) panelImg.color = hc ? MenuKit.PanelHighContrast : UiKit.PanelTint(MenuKit.PanelColor);
        Loc.ApplyFont(title); Loc.ApplyFont(footer);
        title.text = titleText != null ? titleText() : "";
        title.alignment = rtl ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
        UiKit.PlaceRule(titleRule != null ? titleRule.rectTransform : null, rtl);
        footer.text = footerText != null ? UiKit.Keycaps(Glyphs.Apply(footerText())) : "";
        footer.alignment = title.alignment;
        // Long lists (achievements, controls) show a window of rows around the selection, so they always fit on screen
        // and scroll with the keyboard / D-pad / stick.
        int most = TouchUi.MenuRows(MostRows);
        if (framed)
        {   // as many as the frame has room for
            float used = 0f; most = 0;
            for (int i = 0; i < rows.Count; i++) { float rh = rows[i].rt != null ? rows[i].rt.GetComponent<LayoutElement>().minHeight + 6f : 72f; if (used + rh > frameH + 6f && most > 0) break; used += rh; most++; }
            if (Columns > 1) most = rows.Count;
        }
        int first = rows.Count > most ? Mathf.Clamp(Selected - most / 2, 0, rows.Count - most) : 0;
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            bool visible = i >= first && i < first + most;
            if (r.rt != null && r.rt.gameObject.activeSelf != visible) r.rt.gameObject.SetActive(visible);
            bool on = r.IsEnabled;
            Loc.ApplyFont(r.text);
            bool sel = i == Selected && on;   // nothing left to choose: no amber plate under grey words
            // selected row: solid amber plate with dark ink text (focus reads at a glance, also on a TV with a pad)
            bool ink = sel && on && !hc;
            string lbl = r.label != null ? r.label() : "";
            r.text.text = lbl;
            if (ink) r.text.text = r.text.text.Replace("<color=#FFFFFFAA>", "<color=" + UiTheme.InkHex + ">").Replace("<color=" + UiTheme.BadHex + ">", "<color=#7A1408>");   // small print on the amber row: dark, not white on orange
            r.text.color = hc && sel ? Color.black : ink ? UiTheme.Ink : on ? UiTheme.Text : new Color(1f, 1f, 1f, hc ? 0.6f : 0.35f);
            if (!MenuKit.RowStyle(r.bg, sel, hc)) r.bg.color = hc ? (sel ? MenuKit.RowSelectedHighContrast : MenuKit.RowHighContrast) : sel ? MenuKit.RowSelected : MenuKit.RowColor;
            if (r.valueText != null) r.valueText.color = hc ? (sel ? Color.black : Color.white) : ink ? UiTheme.Ink : UiTheme.AccentHi;
            foreach (var at in new[] { r.minusText, r.plusText }) if (at != null) at.color = hc && sel ? Color.black : ink ? UiTheme.Ink : UiTheme.Text;
            float iconPad = 0f;
            if (r.iconImg != null)
            {
                var irt = r.iconImg.rectTransform;
                float iside = rtl ? 1f : 0f;
                irt.anchorMin = irt.anchorMax = irt.pivot = new Vector2(iside, 0.5f);
                irt.anchoredPosition = new Vector2(rtl ? -18f : 18f, 0f);
                r.iconImg.color = hc && sel ? Color.black : ink ? UiTheme.Ink : on ? UiTheme.TextDim : UiTheme.TextMuted;
                iconPad = r.picture ? 70f : 52f;
            }
            if (r.art != null)
            {
                var art = r.art.rectTransform; float aside = rtl ? 1f : 0f, ah = r.rt.GetComponent<LayoutElement>().minHeight - 12f;
                MenuFrame.Box(art, new Vector2(aside, 0.5f), new Vector2(aside, 0.5f), new Vector2(aside, 0.5f), new Vector2(rtl ? -12f : 12f, 0f), new Vector2(ah * 1.5f, ah));
                ItemCard.Picture(r.art, r.iconImg, r.item, "", Color.white, !on); iconPad = ah * 1.5f + 14f;
            }
            var lrt = r.text.rectTransform;
            lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
            if (r.accentBar != null)
            {
                // flag-colour bar on the reading side (left in English, right in Arabic)
                var art = r.accentBar.rectTransform;
                float aside = rtl ? 1f : 0f;
                art.anchorMin = new Vector2(aside, 0f); art.anchorMax = new Vector2(aside, 1f); art.pivot = new Vector2(aside, 0.5f);
                art.sizeDelta = new Vector2(10f, 0f); art.anchoredPosition = Vector2.zero;
                var ac = r.accent(); if (!on) ac.a *= 0.4f;
                r.accentBar.color = ac;
            }
            if (r.valueText == null) { lrt.offsetMin = new Vector2((r.accentBar != null && !rtl ? 30 : 18) + (rtl ? 0f : iconPad), 4); lrt.offsetMax = new Vector2(-(r.accentBar != null && rtl ? 30 : 18) - (rtl ? iconPad : 0f), -4); }
            else
            {
                // label on the reading side, [<  value  >] on the other side
                string shownValue = r.value != null ? r.value() : "";
                Loc.ApplyFont(r.valueText);
                float vw = r.adjust != null ? ValueWidth : Mathf.Clamp(r.valueText.GetPreferredValues(shownValue).x + 12f, 90f, 330f);
                float room = r.adjust != null ? ValueSide : vw + 20f;
                lrt.offsetMin = new Vector2(rtl ? room : 18f + iconPad, 4); lrt.offsetMax = new Vector2(rtl ? -18f - iconPad : -room, -4);
                r.valueText.text = shownValue;
                r.valueText.alignment = TextAlignmentOptions.Center;
                var vrt = r.valueText.rectTransform;
                float side = rtl ? 0f : 1f;
                vrt.anchorMin = new Vector2(side, 0); vrt.anchorMax = new Vector2(side, 1); vrt.pivot = new Vector2(side, 0.5f);
                vrt.sizeDelta = new Vector2(vw, 0); vrt.anchoredPosition = new Vector2((r.adjust != null ? 50f : 8f) * (rtl ? 1f : -1f), 0);
                if (r.minus != null) Place(r.minus, side, rtl ? 6 : -(ValueWidth + 50f));
                if (r.plus != null) Place(r.plus, side, rtl ? ValueWidth + 50f : -6);
            }
            r.text.alignment = rtl ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft;
            if (Columns > 1) Tile(r, i, rtl);
        }
        if (onRefresh != null) onRefresh();
    }

    private void Tile(MenuRow r, int i, bool rtl)
    {
        int lines = (rows.Count + columns - 1) / columns; const float gap = 16f;
        float w = (frameW - gap * (columns - 1)) / columns, h = Mathf.Min((frameH - gap * (lines - 1)) / lines, w * 0.7f);
        MenuTable.Place(r.rt, i % columns * (w + gap), i / columns * (h + gap), w, h, frameW, rtl);
        if (r.iconImg != null) { float s = Mathf.Min(72f, h * 0.42f); MenuFrame.Box(r.iconImg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, h * 0.15f), new Vector2(s, s)); }
        MenuFrame.Box(r.text.rectTransform, Vector2.zero, new Vector2(1f, 0.36f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-16f, 0f));
        r.text.alignment = TextAlignmentOptions.Center;
    }

    private static void Place(RectTransform b, float side, float x)
    {
        b.anchorMin = new Vector2(side, 0.5f); b.anchorMax = new Vector2(side, 0.5f);
        b.pivot = new Vector2(x > 0 ? 0f : 1f, 0.5f);
        b.sizeDelta = new Vector2(44, 40);
        b.anchoredPosition = new Vector2(x, 0);
        TouchUi.Grow(b.GetComponent<Image>(), 44f, 40f);
    }

    private void Move(int dir)
    {
        restingPointer = Pointer();
        if (rows.Count == 0) return;
        for (int n = 0; n < rows.Count; n++)
        {
            Selected = (Selected + dir + rows.Count) % rows.Count;
            if (rows[Selected].IsEnabled) return;
        }
    }

    /// <summary>Handle navigation for this frame. Returns true when something changed.</summary>
    public bool HandleInput()
    {
        if (rows.Count == 0) return false;
        int v = MenuNav.Vertical(), h = MenuNav.Horizontal();
        if (Columns > 1)
        {   // tiles: all four directions
            int to = Selected + v * columns + h * (Loc.IsArabic ? -1 : 1);
            if ((v != 0 || h != 0) && to >= 0 && to < rows.Count && rows[to].IsEnabled) { Selected = to; restingPointer = Pointer(); UiSounds.Play("ui_move"); Refresh(); return true; }
            if (v != 0 || h != 0) return false;
        }
        if (v != 0) { Move(v); UiSounds.Play("ui_move"); Refresh(); return true; }
        var r = rows[Selected];
        if (h != 0 && r.adjust != null && r.IsEnabled) { UiSounds.Play("ui_move"); r.adjust(h); Refresh(); return true; }
        int d = MenuNav.Digit();
        if (d >= 0 && d < rows.Count && d < 9 && rows[d].IsEnabled) { Selected = d; UiSounds.Play("ui_click"); Refresh(); if (rows[d].confirm != null) rows[d].confirm(); Refresh(); return true; }
        if (MenuNav.Confirm() && r.IsEnabled && r.confirm != null) { UiSounds.Play("ui_click"); r.confirm(); Refresh(); return true; }
        return false;
    }

    /// <summary>Move the focus to a row.</summary>
    public void Select(int index)
    {
        if (index < 0 || index >= rows.Count) return;
        if (Selected != index) UiSounds.Play("ui_move");
        Selected = index;
        if (!rows[index].IsEnabled) Move(1);
        Refresh();
    }

    /// <summary>Simulate choosing a row (tests, mouse).</summary>
    public void Choose(int index)
    {
        if (index < 0 || index >= rows.Count) return;
        if (!rows[index].IsEnabled) { UiSounds.Play("ui_error"); return; }
        Selected = index;
        UiSounds.Play("ui_click");
        if (rows[index].confirm != null) rows[index].confirm();
        Refresh();
    }
}
