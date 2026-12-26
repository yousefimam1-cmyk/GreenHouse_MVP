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
    public static readonly Color RowSelected = UiTheme.Raised;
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
        UiKit.Plate(bg, RowColor);
        bg.raycastTarget = true;
        var click = rt.GetComponent<MenuClick>();
        click.onClick = onClick;
        return click;
    }

    /// <summary>A list row: a faint plate at rest; in focus a raised plate with the gold bar on the reading side.</summary>
    public static bool RowStyle(Image bg, bool selected, bool highContrast)
    {
        if (bg == null) return false;
        UiKit.Plate(bg, highContrast ? (selected ? RowSelectedHighContrast : RowHighContrast) : selected ? UiTheme.Raised : RowColor);
        var f = bg.transform.Find("Focus"); var bar = f != null ? f.GetComponent<Image>() : null;
        if (bar == null && selected) bar = UiKit.FocusBar(bg.transform);
        UiKit.PlaceFocus(bar, selected && !highContrast, Loc.IsArabic);
        return true;
    }

    /// <summary>Text colour of a row: only the yellow high-contrast plate needs black words.</summary>
    public static Color OnRow(bool selected, Color rest) => selected ? (GameSettings.HighContrast ? Color.black : UiTheme.Text) : rest;

    /// <summary>A button of the design: gold for the ONE main thing, a quiet plate for the rest.</summary>
    public static void ButtonStyle(Image bg, TextMeshProUGUI label, bool primary, bool on = true)
    {
        UiKit.Plate(bg, primary && on ? UiTheme.Accent : UiTheme.Row);
        if (label != null) label.color = !on ? UiTheme.TextMuted : primary ? UiTheme.Ink : UiTheme.Text;
    }

    public static string Title(string s) => "<b>" + s + "</b>";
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
    /// <summary>A wide picture on a card (map, farm); cut to fit.</summary>
    public Func<Texture> photo;
    public MenuRow WithPhoto(Func<Texture> p) { photo = p; return this; }
    /// <summary>"Back": inside the frame the bar at the bottom has it, so the row is not drawn and not reached.</summary>
    public bool back;
    public static MenuRow BackRow(Action confirm) => new MenuRow { label = () => UiText.T("Back"), confirm = confirm, back = true };

    public static MenuRow Button(Func<string> label, Action confirm) => new MenuRow { label = label, confirm = confirm };
    public static MenuRow Setting(Func<string> label, Func<string> value, Action<int> adjust) => new MenuRow { label = label, value = value, adjust = adjust, confirm = () => adjust(1) };

    internal RectTransform rt;
    internal Image bg;
    internal TextMeshProUGUI text, valueText;
    internal MenuClick button;
    internal RectTransform minus, plus;
    internal Image accentBar, iconImg, art;
    internal Image minusIcon, plusIcon, ring, plate; internal RawImage photoImg;
    public bool IsEnabled => enabled == null || enabled();
}

/// <summary>How a list inside the frame looks: plain rows, the big words of a main menu, or picture cards side by side.</summary>
public enum MenuStyle { Rows, Entries, Cards }

/// <summary>
/// A navigable list used by the main / pause / settings menus and the small panels.
/// Up / Down (arrows, W S, D-pad, stick) select, Left / Right adjust, Enter / A confirm, number keys pick a row.
/// On its own it draws a panel with title and keys; inside the MenuFrame only the rows, in one of the MenuStyles.
/// </summary>
public class MenuList
{
    public const int MaxVisible = 10;
    /// <summary>Rows shown at once (less when the rows are tall).</summary>
    public int MostRows = MaxVisible;
    private const float ValueWidth = 260f, ValueSide = ValueWidth + 124f, Gap = 4f;
    public RectTransform Panel { get; private set; }
    public int Selected { get; private set; }
    public IReadOnlyList<MenuRow> Rows => rows;

    private readonly TextMeshProUGUI title, footer;
    private readonly RectTransform list;
    private readonly List<MenuRow> rows = new List<MenuRow>();
    private Func<string> titleText, footerText;
    private string shownTitle;
    private bool framed; private float frameW, frameH; private int columns = 1; private MenuStyle style;
    /// <summary>Cards beside each other (1 = lines).</summary>
    public int Columns => Cards ? columns : 1;
    private bool Cards => framed && style == MenuStyle.Cards;
    private bool Entries => framed && style == MenuStyle.Entries;
    /// <summary>After every refresh (the frame around the list writes its name and keys).</summary>
    public Action onRefresh;
    public string TitlePlain => KeyPrompt.Plain(titleText != null ? titleText() : "");
    public string FooterText => footerText != null ? footerText() : "";
    private bool Reach(MenuRow r) => r.IsEnabled && !(framed && r.back);

    /// <summary>Inside the MenuFrame: no plate, name and keys of its own.</summary>
    public bool SetFrame(bool on, float width = 0f, float height = 0f, MenuStyle look = MenuStyle.Rows, int columns = 1)
    {
        bool changed = on != framed || (on && (width != frameW || height != frameH || look != style || Mathf.Max(1, columns) != this.columns));
        framed = on; frameW = width; frameH = height; style = look; this.columns = Mathf.Max(1, columns);
        Panel.GetComponent<Image>().enabled = !on; Panel.GetComponent<VerticalLayoutGroup>().enabled = !on; Panel.GetComponent<ContentSizeFitter>().enabled = !on;
        title.gameObject.SetActive(!on); footer.gameObject.SetActive(!on);
        var ll = list.GetComponent<VerticalLayoutGroup>(); ll.enabled = !Cards; ll.padding = new RectOffset(0, 0, on ? 0 : (int)UiTheme.S3, 0);
        if (changed && on) foreach (var r in rows) if (r.rt != null) r.rt.GetComponent<LayoutElement>().minHeight = HeightOf(r);
        if (!on) return changed;
        bool rtl = Loc.IsArabic; float x = rtl ? 1f : 0f;
        MenuFrame.Box(Panel, new Vector2(x, 1f), new Vector2(x, 1f), new Vector2(x, 1f), Vector2.zero, new Vector2(width, height));
        MenuFrame.Box(list, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, height));
        if (rows.Count > 0 && !Reach(rows[Selected])) Move(1);
        return changed;
    }

    public MenuList(Transform parent, float width)
    {
        Panel = MenuKit.Panel("Menu", parent, width);
        title = MenuKit.Text(Panel, UiTheme.Heading + 4f, UiTheme.Text, "Title");
        title.textWrappingMode = TextWrappingModes.NoWrap;
        list = MenuKit.Rect("Rows", Panel, typeof(VerticalLayoutGroup));
        var ll = list.GetComponent<VerticalLayoutGroup>();
        ll.spacing = Gap; ll.childControlWidth = ll.childControlHeight = true; ll.childForceExpandWidth = true; ll.childForceExpandHeight = false;
        ll.padding = new RectOffset(0, 0, (int)UiTheme.S3, 0);
        footer = MenuKit.Text(Panel, UiTheme.Small, UiTheme.TextMuted, "Footer");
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
        if (rows.Count > 0 && !Reach(rows[Selected])) Move(1);
        Refresh();
        string t = titleText != null ? titleText() : "";
        if (t != shownTitle) UiMotion.Play(Panel, framed ? 0.99f : 0.97f);   // a new screen fades / scales the panel in (not a rebuild of the same one)
        shownTitle = t;
    }

    private static bool TwoLines(MenuRow r) => r.label != null && r.label().Contains("\n");

    /// <summary>Height of a word of the big menu; on a phone just a finger, so the whole menu fits.</summary>
    public static float EntryH(bool two) => TouchInput.Available ? TouchUi.RowHeight(two ? 60f : 44f) : two ? 96f : 68f;

    private float HeightOf(MenuRow r)
    {
        if (Entries) return EntryH(TwoLines(r));
        return TouchUi.RowHeight(r.height > 0f ? r.height : r.item != null ? 120f : TwoLines(r) ? 88f : UiTheme.RowH);
    }

    private void BuildRow(MenuRow r)
    {
        int index = rows.IndexOf(r);
        r.button = MenuKit.Button(list, "Row " + index, () => { Selected = rows.IndexOf(r); if (r.IsEnabled && r.confirm != null) r.confirm(); Refresh(); }, out r.bg);
        r.button.onHover = () => { int i = rows.IndexOf(r); if (PointerMoved() && i >= 0 && i != Selected && Reach(r)) { Selected = i; Refresh(); } };
        r.rt = (RectTransform)r.button.transform;
        r.rt.gameObject.AddComponent<LayoutElement>().minHeight = HeightOf(r);   // two-line rows (map / start choice)
        if (r.photo != null || r.item != null || r.picture)
        {   // the plate a picture stands on: only the cards show it
            r.plate = UiKit.Plate(r.rt, "Plate", UiTheme.Raised);
            if (r.photo != null) { r.photoImg = MenuKit.Rect("Photo", r.rt, typeof(RawImage)).GetComponent<RawImage>(); r.photoImg.raycastTarget = false; }
        }
        if (r.accent != null)
        {
            var bar = MenuKit.Rect("Accent", r.rt, typeof(Image));
            r.accentBar = bar.GetComponent<Image>();
            r.accentBar.raycastTarget = false;
        }
        if (!string.IsNullOrEmpty(r.icon) && UiKit.HasIcon(r.icon)) r.iconImg = UiKit.IconImage(r.rt, r.icon, r.picture ? 48f : 28f, UiTheme.TextDim);
        if (r.item != null) r.art = ItemCard.ArtImage(r.rt, "Picture");
        r.text = MenuKit.Text(r.rt, UiTheme.Body, UiTheme.Text, "Label");
        string first = r.label != null ? r.label() : "";
        bool twoLines = first.Contains("\n");
        if (!twoLines && r.value == null && r.adjust == null && r.text.GetPreferredValues(first).x * (UiTheme.Caption / UiTheme.Body) > (framed ? frameW : Panel.sizeDelta.x) - 120f)
        { twoLines = true; r.height = Mathf.Max(84f, r.height); r.rt.GetComponent<LayoutElement>().minHeight = HeightOf(r); }   // too long even in small letters: wrap
        if (!twoLines) r.text.textWrappingMode = TextWrappingModes.NoWrap;   // one line: a long name gets a little smaller, it never runs into the next row
        r.text.enableAutoSizing = true;
        r.text.fontSizeMin = UiTheme.Caption; r.text.fontSizeMax = UiTheme.Lead;
        r.text.overflowMode = TextOverflowModes.Ellipsis;
        if (r.value != null || r.adjust != null) r.valueText = MenuKit.Text(r.rt, UiTheme.Body, UiTheme.Text, "Value");
        if (r.valueText != null)
        {
            r.valueText.textWrappingMode = TextWrappingModes.NoWrap; r.valueText.enableAutoSizing = true;
            r.valueText.fontSizeMin = UiTheme.Caption; r.valueText.fontSizeMax = UiTheme.Body; r.valueText.overflowMode = TextOverflowModes.Ellipsis;
        }
        if (r.adjust != null)
        {
            r.minus = SmallButton(r.rt, "<", "chevron_left", () => { Selected = rows.IndexOf(r); r.adjust(-1); Refresh(); }, out r.minusIcon);
            r.plus = SmallButton(r.rt, ">", "chevron_right", () => { Selected = rows.IndexOf(r); r.adjust(1); Refresh(); }, out r.plusIcon);
        }
        r.ring = UiKit.Ring(r.rt);
    }

    private static RectTransform SmallButton(RectTransform row, string label, string icon, Action click, out Image ic)
    {
        Image bg;
        var b = MenuKit.Button(row, "Adjust " + label, click, out bg);
        UiKit.Plate(bg, UiTheme.RowHover);
        ic = UiKit.IconImage(b.transform, icon, 22f, UiTheme.Text);
        return (RectTransform)b.transform;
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
        footer.text = footerText != null ? UiKit.Keycaps(Glyphs.Apply(footerText())) : "";
        footer.alignment = title.alignment;
        // Long lists (achievements, controls) show a window of rows around the selection, so they always fit on screen
        // and scroll with the keyboard / D-pad / stick.
        int most = TouchUi.MenuRows(MostRows);
        if (framed)
        {   // as many as the frame has room for
            float used = 0f; most = 0;
            for (int i = 0; i < rows.Count; i++) { if (rows[i].back) continue; float rh = rows[i].rt != null ? rows[i].rt.GetComponent<LayoutElement>().minHeight + Gap : UiTheme.RowH; if (used + rh > frameH + Gap && most > 0) break; used += rh; most++; }
            if (MostRows < MaxVisible) most = Mathf.Min(most, MostRows);
            if (Cards) most = rows.Count;
        }
        int real = 0; foreach (var r in rows) if (!(framed && r.back)) real++;
        int first = real > most ? Mathf.Clamp(Selected - most / 2, 0, real - most) : 0;
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            bool visible = i >= first && i < first + most && !(framed && r.back);
            if (r.rt != null && r.rt.gameObject.activeSelf != visible) r.rt.gameObject.SetActive(visible);
            bool on = r.IsEnabled;
            Loc.ApplyFont(r.text);
            bool sel = i == Selected && on;   // nothing left to choose: no lit plate under grey words
            bool ink = hc && sel;
            string lbl = r.label != null ? r.label() : "";
            r.text.text = ink ? lbl.Replace("<color=#FFFFFFAA>", "<color=#000000>") : lbl.Replace("<color=#FFFFFFAA>", "<color=" + (on ? UiTheme.DimHex : UiTheme.MutedHex) + ">");
            r.text.color = ink ? Color.black : !on ? UiTheme.TextMuted : Entries && !sel ? UiTheme.TextDim : UiTheme.Text;
            r.text.fontSizeMax = Entries ? (TouchInput.Available ? UiTheme.Heading : UiTheme.Entry) : Cards ? UiTheme.Heading : UiTheme.Lead; r.text.fontSize = r.text.fontSizeMax;
            r.text.fontStyle = framed ? FontStyles.Bold : FontStyles.Normal;
            if (Entries) { UiKit.Plate(r.bg, hc ? (sel ? MenuKit.RowSelectedHighContrast : MenuKit.RowHighContrast) : UiTheme.None); EntryFocus(r, sel && !hc, rtl); }
            else if (Cards) { EntryFocus(r, false, rtl); UiKit.Plate(r.bg, hc ? (sel ? MenuKit.RowSelectedHighContrast : MenuKit.RowHighContrast) : sel ? UiTheme.Raised : UiTheme.Row); }
            else MenuKit.RowStyle(r.bg, sel, hc);
            if (r.ring != null && r.ring.gameObject.activeSelf != (Cards && sel)) r.ring.gameObject.SetActive(Cards && sel);
            if (r.valueText != null) r.valueText.color = ink ? Color.black : !on ? UiTheme.TextMuted : r.adjust != null || sel ? UiTheme.Text : UiTheme.TextDim;
            foreach (var at in new[] { r.minusIcon, r.plusIcon }) if (at != null) at.color = ink ? Color.black : sel ? UiTheme.Accent : UiTheme.TextDim;
            foreach (var g in new[] { r.minus, r.plus }) if (g != null && g.gameObject.activeSelf == Cards) g.gameObject.SetActive(!Cards);
            if (r.plate != null && r.plate.gameObject.activeSelf != Cards) r.plate.gameObject.SetActive(Cards);
            if (r.photoImg != null) r.photoImg.gameObject.SetActive(Cards || Rows0(r));
            if (Cards) { Card(r, i, rtl, on); continue; }
            float iconPad = 0f;
            if (r.iconImg != null)
            {
                var irt = r.iconImg.rectTransform; bool show = !Entries;   // the big menu is words only
                r.iconImg.enabled = show && r.iconImg.sprite != null;
                float iside = rtl ? 1f : 0f, s = r.picture ? 48f : 28f;
                irt.sizeDelta = new Vector2(s, s);
                irt.anchorMin = irt.anchorMax = irt.pivot = new Vector2(iside, 0.5f);
                irt.anchoredPosition = new Vector2(rtl ? -20f : 20f, 0f);
                r.iconImg.color = ink ? Color.black : sel ? UiTheme.Text : on ? UiTheme.TextDim : UiTheme.TextMuted;
                iconPad = !show ? 0f : r.picture ? 68f : 48f;
            }
            float ah = r.rt.GetComponent<LayoutElement>().minHeight - 12f;
            if (r.photoImg != null && Rows0(r)) { r.photoImg.texture = r.photo(); Crop(r.photoImg, 1.6f); SideBox(r.photoImg.rectTransform, rtl, ah * 1.6f, ah); iconPad = ah * 1.6f + 8f; }
            if (r.art != null)
            {
                SideBox(r.art.rectTransform, rtl, ah * 1.5f, ah);
                ItemCard.Picture(r.art, r.iconImg, r.item, "", Color.white, !on); iconPad = ah * 1.5f + 14f;
            }
            var lrt = r.text.rectTransform;
            lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
            if (r.accentBar != null) r.accentBar.enabled = false;   // the flag colour stays with the row (tests, map pins); one accent on the screen
            float near = Entries ? (sel ? 32f : 12f) : 20f;
            if (r.valueText == null) { lrt.offsetMin = new Vector2(rtl ? 18f : near + iconPad, 4); lrt.offsetMax = new Vector2(rtl ? -near - iconPad : -18f, -4); }
            else
            {
                // label on the reading side, [<  value  >] on the other side
                string shownValue = r.value != null ? r.value() : "";
                if (!r.valueText.gameObject.activeSelf) r.valueText.gameObject.SetActive(true);
                Loc.ApplyFont(r.valueText);
                float vw = r.adjust != null ? ValueWidth : Mathf.Clamp(r.valueText.GetPreferredValues(shownValue).x + 12f, 90f, 330f);
                float room = r.adjust != null ? ValueSide : vw + 28f;
                lrt.offsetMin = new Vector2(rtl ? room : near + iconPad, 4); lrt.offsetMax = new Vector2(rtl ? -near - iconPad : -room, -4);
                r.valueText.text = shownValue;
                r.valueText.alignment = TextAlignmentOptions.Center;
                var vrt = r.valueText.rectTransform;
                float side = rtl ? 0f : 1f;
                vrt.anchorMin = new Vector2(side, 0); vrt.anchorMax = new Vector2(side, 1); vrt.pivot = new Vector2(side, 0.5f);
                vrt.sizeDelta = new Vector2(vw, 0); vrt.anchoredPosition = new Vector2((r.adjust != null ? 60f : 16f) * (rtl ? 1f : -1f), 0);
                if (r.minus != null) Place(r.minus, side, rtl ? 8 : -(ValueWidth + 64f));
                if (r.plus != null) Place(r.plus, side, rtl ? ValueWidth + 64f : -8);
            }
            r.text.alignment = rtl ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft;
        }
        if (onRefresh != null) onRefresh();
    }

    // a saved farm in a list has its picture too
    private bool Rows0(MenuRow r) => framed && style == MenuStyle.Rows && r.photo != null;

    private static void SideBox(RectTransform rt, bool rtl, float w, float h)
    { float x = rtl ? 1f : 0f; MenuFrame.Box(rt, new Vector2(x, 0.5f), new Vector2(x, 0.5f), new Vector2(x, 0.5f), new Vector2(rtl ? -8f : 8f, 0f), new Vector2(w, h)); }

    // the big words: only a short gold bar beside the one in focus
    private static void EntryFocus(MenuRow r, bool on, bool rtl)
    {
        var f = r.rt.Find("Focus"); var bar = f != null ? f.GetComponent<Image>() : null;
        if (bar == null) { if (!on) return; bar = UiKit.FocusBar(r.rt); }
        UiKit.PlaceFocus(bar, on, rtl);
        var b = bar.rectTransform; float x = rtl ? 1f : 0f;
        b.anchorMin = b.anchorMax = b.pivot = new Vector2(x, 0.5f); b.sizeDelta = new Vector2(UiTheme.FocusW, 44f); b.anchoredPosition = Vector2.zero;
    }

    /// <summary>Cut a texture to this shape (width / height) without stretching it.</summary>
    public static void Crop(RawImage img, float shape)
    {
        var t = img.texture; img.enabled = t != null; if (t == null || t.height < 1) return;
        float have = t.width / (float)t.height;
        img.uvRect = have > shape ? new Rect((1f - shape / have) * 0.5f, 0f, shape / have, 1f) : new Rect(0f, (1f - have / shape) * 0.5f, 1f, have / shape);
    }

    // a picture on top, the name under it, one small line and the value
    private void Card(MenuRow r, int i, bool rtl, bool on)
    {
        int n = 0, at = 0; for (int k = 0; k < rows.Count; k++) if (!rows[k].back) { if (k == i) at = n; n++; }
        int lines = (n + columns - 1) / columns; const float gap = UiTheme.S5;
        float w = (frameW - gap * (columns - 1)) / columns, h = Mathf.Min((frameH - gap * (lines - 1)) / lines, Mathf.Max(w * 1.05f, 360f)), pad = Mathf.Min(UiTheme.S5, w * 0.08f);
        MenuTable.Place(r.rt, at % columns * (w + gap), at / columns * (h + gap), w, h, frameW, rtl);
        bool two = TwoLines(r), val = r.valueText != null && r.value != null && r.value() != "";
        float valueH = val ? 44f : 0f, wordsH = Mathf.Min(two ? 132f : 64f, h * 0.5f), artH = h - wordsH - valueH - (val ? 8f : 0f);
        if (r.plate != null) Top(r.plate.rectTransform, 0f, 0f, w, artH, w);
        if (r.photoImg != null) { r.photoImg.texture = r.photo(); Crop(r.photoImg, w / Mathf.Max(1f, artH)); r.photoImg.color = on ? Color.white : new Color(0.5f, 0.5f, 0.5f, 1f); Top(r.photoImg.rectTransform, 0f, 0f, w, artH, w); }
        if (r.art != null) { ItemCard.Picture(r.art, r.iconImg, r.item, r.icon, UiTheme.TextDim, !on); Top(r.art.rectTransform, pad, pad * 0.5f, w - 2f * pad, artH - pad, w); }
        if (r.iconImg != null && (r.art == null || !r.art.enabled)) { r.iconImg.enabled = r.iconImg.sprite != null; r.iconImg.color = on ? UiTheme.TextDim : UiTheme.TextMuted; float s = Mathf.Min(96f, artH * 0.5f); Top(r.iconImg.rectTransform, (w - s) * 0.5f, (artH - s) * 0.5f, s, s, w); }
        Top(r.text.rectTransform, pad, artH + 4f, w - 2f * pad, wordsH - 8f, w);
        r.text.alignment = rtl ? (two ? TextAlignmentOptions.TopRight : TextAlignmentOptions.MidlineRight) : two ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.MidlineLeft;
        if (r.accentBar != null) r.accentBar.enabled = false;
        if (r.valueText == null) return;
        r.valueText.gameObject.SetActive(val); if (!val) return;
        Loc.ApplyFont(r.valueText); r.valueText.text = r.value(); r.valueText.color = on ? UiTheme.Accent : UiTheme.TextMuted;
        r.valueText.alignment = rtl ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft; Top(r.valueText.rectTransform, pad, artH + wordsH, w - 2f * pad, valueH, w);
    }

    private static void Top(RectTransform rt, float x, float y, float w, float h, float rowW) => MenuTable.Place(rt, x, y, w, h, rowW, false);

    private static void Place(RectTransform b, float side, float x)
    {
        b.anchorMin = new Vector2(side, 0.5f); b.anchorMax = new Vector2(side, 0.5f);
        b.pivot = new Vector2(x > 0 ? 0f : 1f, 0.5f);
        b.sizeDelta = new Vector2(44, 44);
        b.anchoredPosition = new Vector2(x, 0);
        TouchUi.Grow(b.GetComponent<Image>(), 44f, 44f);
    }

    private void Move(int dir)
    {
        restingPointer = Pointer();
        if (rows.Count == 0) return;
        for (int n = 0; n < rows.Count; n++)
        {
            Selected = (Selected + dir + rows.Count) % rows.Count;
            if (Reach(rows[Selected])) return;
        }
    }

    /// <summary>Handle navigation for this frame. Returns true when something changed.</summary>
    public bool HandleInput()
    {
        if (rows.Count == 0) return false;
        int v = MenuNav.Vertical(), h = MenuNav.Horizontal();
        if (Cards && (v != 0 || h != 0))
        {   // cards: all four directions; one line of cards also goes on with up and down
            int n = 0; foreach (var c in rows) if (!c.back) n++;
            int step = v * (n <= columns ? 1 : columns) + h * (Loc.IsArabic ? -1 : 1), to = Selected + step;
            if (to < 0 || to >= n) { if (n > columns) return false; to = (to + n) % n; }
            if (!Reach(rows[to])) return false;
            Selected = to; restingPointer = Pointer(); UiSounds.Play("ui_move"); Refresh(); return true;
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
