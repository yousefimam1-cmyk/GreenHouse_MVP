using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The one full-screen frame of every menu page (farm pages and pause menu): a strip of picture tabs along the top, money
/// and clock at its far end, the page name with the tab's sub-pages beside it, a free area for ONE table or picture, and a
/// line of keys. The owner puts its content into Content and says what the strip shows. Mirrors itself in Arabic; on a
/// phone it leaves the column of the touch buttons free.
/// </summary>
public class MenuFrame
{
    /// <summary>The tabs of the game's menu, in reading order.</summary>
    public enum Tab { Map, Fields, Animals, Prices, Contracts, Finances, Vehicles, Settings }
    public static readonly string[] TabIcons = { "map", "poi_field", "animal_cow", "coins", "contract", "money", "vehicle_tractor", "settings" };
    public static readonly string[] TabNames = { "Map", "Fields", "Animals", "Prices", "Contracts", "Finances", "Vehicles", "Menu" };
    public const int TabCount = 8;

    /// <summary>Goes to a tab: the farm pages are FarmInfoScreen's, the last tab is the pause menu.</summary>
    public static void Go(Tab t)
    {
        var info = FarmInfoScreen.Instance; var menu = GameMenu.Instance;
        if (t == Tab.Settings)
        {
            if (info != null && info.Open != FarmInfoScreen.Page.None) info.Close();
            if (menu != null && !GameMenu.IsOpen) menu.Open(GameMenu.Mode.Pause);
            return;
        }
        if (GameMenu.IsOpen && menu != null) menu.Close();
        if (info != null) info.Show(FarmInfoScreen.FirstPage(t));
    }

    public readonly RectTransform root, content;
    private readonly GameObject shade;
    /// <summary>Show or hide the frame with its shade.</summary>
    public void SetActive(bool on) { if (shade.activeSelf != on) shade.SetActive(on); if (root.gameObject.activeSelf != on) root.gameObject.SetActive(on); }
    private readonly RectTransform strip, line;
    private readonly Image[] tabBg = new Image[TabCount], tabIcon = new Image[TabCount];
    private readonly TextMeshProUGUI title, footer, wallet, clock, prevKey, nextKey;
    private readonly Image coin;
    private readonly List<Image> subBg = new List<Image>();
    private readonly List<TextMeshProUGUI> subText = new List<TextMeshProUGUI>();
    private readonly List<Action> subClick = new List<Action>();

    /// <summary>Width and height of the content area in canvas units (known after Layout).</summary>
    public float Width { get; private set; }
    public float Height { get; private set; }
    private const float Side = 72f, StripH = 92f, HeadH = 76f, FootH = 56f;

    public MenuFrame(Transform canvas, string name)
    {
        var back = MenuKit.Backdrop(canvas, 1f); back.name = "Backdrop Frame"; shade = back.gameObject; back.color = new Color(0.118f, 0.086f, 0.059f, 0.985f);
        root = MenuKit.Rect(name, canvas); MenuKit.Stretch(root, 0.5f);   // (half a unit: a phone's safe area moves it, the shade behind it stays full)
        strip = MenuKit.Rect("Tabs", root, typeof(Image));
        strip.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.28f); strip.GetComponent<Image>().raycastTarget = false;
        for (int i = 0; i < TabCount; i++)
        {
            int n = i;
            var b = MenuKit.Button(strip, "Tab " + TabNames[i], () => { UiSounds.Play("ui_click"); Go((Tab)n); }, out tabBg[i]);
            tabBg[i].sprite = null;
            tabIcon[i] = UiKit.IconImage(b.transform, TabIcons[i], 44f, UiTheme.TextDim);
        }
        line = MenuKit.Rect("Lit", strip, typeof(Image)); line.GetComponent<Image>().color = UiTheme.Accent; line.GetComponent<Image>().raycastTarget = false;
        prevKey = Label("Prev", UiTheme.Small, UiTheme.TextDim); nextKey = Label("Next", UiTheme.Small, UiTheme.TextDim);
        clock = Label("Clock", UiTheme.Lead, UiTheme.TextDim); wallet = Label("Wallet", UiTheme.Heading - 2f, UiTheme.AccentHi);
        coin = UiKit.IconImage(strip, "coins", 30f, UiTheme.Accent, "Coin");
        title = MenuKit.Text(root, UiTheme.Display, UiTheme.Text, "Page title"); title.textWrappingMode = TextWrappingModes.NoWrap; title.fontStyle = FontStyles.Bold;
        content = MenuKit.Rect("Content", root);
        footer = MenuKit.Text(root, UiTheme.Small, UiTheme.TextDim, "Footer"); footer.textWrappingMode = TextWrappingModes.NoWrap;
    }

    private TextMeshProUGUI Label(string name, float size, Color c)
    {
        var t = MenuKit.Text(strip, size, c, name);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    /// <summary>Canvas units of the screen a "scale with screen size" canvas of this reference has (the safe part on a phone).</summary>
    public static Vector2 ScreenUnits()
    {
        if (TouchInput.Available) return TouchUi.CanvasSize(TouchUi.Info, GameSettings.UiScale);
        Vector2 r = SettingsApplier.UiReference;
        float w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height), s = Mathf.Sqrt(w / r.x * (h / r.y));
        return new Vector2(w / s, h / s);
    }

    /// <summary>A frame of its own without tabs (the shop).</summary>
    public bool plain;

    /// <summary>Everything in its place for the reading direction and the screen. on = the lit tab.</summary>
    public void Layout(Tab on, string pageName, string keys, IList<string> subs = null, int sub = -1, IList<Action> clicks = null)
    {
        bool rtl = Loc.IsArabic, phone = TouchInput.Available;
        var size = ScreenUnits();
        // on a phone the close and page buttons keep the far corner: nothing of ours under them
        float gap = phone ? TouchUi.Units(TouchUi.Info, TouchLayout.Gap, GameSettings.UiScale) : 0f, thumb = phone ? TouchUi.Units(TouchUi.Info, TouchLayout.MinTarget, GameSettings.UiScale) : 0f;
        float side = phone ? Mathf.Max(20f, gap) : Mathf.Max(24f, Mathf.Min(Side, size.x * 0.0375f)), stripH = phone ? thumb + gap : plain ? 0f : StripH, headH = phone ? 54f : HeadH, footH = phone ? 12f : FootH;
        float corner = phone ? 3f * thumb + 4f * gap : 0f, pads = phone && plain ? corner : 0f; if (phone && plain) { stripH = 0f; headH = thumb + gap; }
        float near = rtl ? 1f : 0f, dir = rtl ? -1f : 1f;
        // strip
        Box(strip, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, stripH));
        float keyW = phone ? 0f : 64f, tabW = Mathf.Min(phone ? 76f : 104f, (size.x - 2f * side - corner - 2f * keyW - (phone ? 0f : 420f)) / TabCount), x = side + keyW;
        for (int i = 0; i < TabCount; i++)
        {
            bool lit = i == (int)on;
            var rt = tabBg[i].rectTransform;
            if (rt.gameObject.activeSelf == plain) rt.gameObject.SetActive(!plain);
            if (plain) continue;
            Box(rt, new Vector2(near, 0f), new Vector2(near, 1f), new Vector2(near, 0.5f), new Vector2(dir * x, 0f), new Vector2(tabW, 0f));
            tabBg[i].sprite = null; tabBg[i].type = Image.Type.Simple; tabBg[i].color = lit ? new Color(UiTheme.Accent.r, UiTheme.Accent.g, UiTheme.Accent.b, 0.16f) : new Color(0f, 0f, 0f, 0f);
            tabIcon[i].color = lit ? UiTheme.Accent : UiTheme.TextMuted;
            float s = Mathf.Min(46f, tabW * 0.62f); tabIcon[i].rectTransform.sizeDelta = new Vector2(s, s);
            if (lit) Box(line, new Vector2(near, 0f), new Vector2(near, 0f), new Vector2(near, 0f), new Vector2(dir * x, 0f), new Vector2(tabW, 5f));
            x += tabW;
        }
        bool showKeys = !phone && !plain; line.gameObject.SetActive(!plain);
        prevKey.gameObject.SetActive(showKeys); nextKey.gameObject.SetActive(showKeys);
        if (showKeys)
        {
            bool pad = GameInput.UsingGamepad;
            Say(prevKey, pad ? UiKit.Keycaps("[" + Glyphs.PadLabel(Glyphs.Pad.LB) + "]") : "<b>Q</b>", TextAlignmentOptions.Center); Say(nextKey, pad ? UiKit.Keycaps("[" + Glyphs.PadLabel(Glyphs.Pad.RB) + "]") : "<b>E</b>", TextAlignmentOptions.Center);
            Box(prevKey.rectTransform, new Vector2(near, 0.5f), new Vector2(near, 0.5f), new Vector2(near, 0.5f), new Vector2(dir * (side - 8f), 0f), new Vector2(keyW, 40f));
            Box(nextKey.rectTransform, new Vector2(near, 0.5f), new Vector2(near, 0.5f), new Vector2(near, 0.5f), new Vector2(dir * (x + 8f), 0f), new Vector2(keyW, 40f));
        }
        // money and clock at the far end (on a phone: beside the page name)
        var eco = EconomyManager.Instance; var wc = WorldClock.Instance;
        wallet.gameObject.SetActive(true); coin.gameObject.SetActive(true);
        Say(wallet, eco != null ? Loc.Display(eco.Money.ToString("N0") + " " + Loc.Raw("SAR")) : "", rtl ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.MidlineRight);
        Say(clock, !phone && wc != null ? wc.TimeText() : "", rtl ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.MidlineRight);
        float ww = Mathf.Ceil(wallet.GetPreferredValues(wallet.text).x) + 4f, wy = plain ? -((phone ? 0f : 18f) + headH * 0.5f) : phone ? -(stripH * 0.5f + headH * 0.5f) : 0f, wx = side + pads;
        var far = new Vector2(1f - near, 0.5f);
        Box(wallet.rectTransform, far, far, far, new Vector2(-dir * wx, wy), new Vector2(ww, 44f));
        Box(coin.rectTransform, far, far, far, new Vector2(-dir * (wx + ww + 10f), wy), new Vector2(30f, 30f));
        Box(clock.rectTransform, far, far, far, new Vector2(-dir * (wx + ww + 64f), wy), new Vector2(110f, 44f));
        // page name and the tab's sub-pages
        Say(title, pageName, rtl ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft);
        title.fontSize = phone ? UiTheme.Heading : UiTheme.Display;
        float tw = Mathf.Ceil(title.GetPreferredValues(title.text).x) + 8f, head = -(stripH + (phone ? 0f : 18f));
        var top = new Vector2(near, 1f);
        Box(title.rectTransform, top, top, top, new Vector2(dir * side, head), new Vector2(tw, headH));
        int n = subs != null ? subs.Count : 0; float sx = side + tw + 40f;
        for (int i = 0; i < Mathf.Max(n, subText.Count); i++)
        {
            if (i >= subText.Count) AddSub(i);
            bool show = i < n;
            if (subBg[i].gameObject.activeSelf != show) subBg[i].gameObject.SetActive(show);
            if (!show) continue;
            subClick[i] = clicks != null && i < clicks.Count ? clicks[i] : null;
            bool lit = i == sub;
            Say(subText[i], subs[i], TextAlignmentOptions.Center);
            subText[i].color = lit ? UiTheme.Ink : UiTheme.TextDim;
            if (!UiKit.Sliced(subBg[i], lit ? "button_selected" : "button")) subBg[i].color = lit ? UiTheme.Accent : UiTheme.Row;
            if (phone && n > 4) { wallet.gameObject.SetActive(false); coin.gameObject.SetActive(false); }
            float w = Mathf.Ceil(subText[i].GetPreferredValues(subText[i].text).x) + (phone ? 28f : 44f), h = phone ? Mathf.Max(40f, headH - 8f) : 48f;
            Box(subBg[i].rectTransform, top, top, top, new Vector2(dir * sx, head - (headH - h) * 0.5f), new Vector2(w, h));
            sx += w + 10f;
        }
        // content and keys
        Width = size.x - 2f * side; Height = size.y - stripH - headH - footH - (phone ? 10f : 42f);
        Box(content, top, top, top, new Vector2(dir * side, -(size.y - footH - Height)), new Vector2(Width, Height));
        bool foot = !phone && !string.IsNullOrEmpty(keys);
        if (footer.gameObject.activeSelf != foot) footer.gameObject.SetActive(foot);
        if (foot)
        {
            Say(footer, UiKit.Keycaps(Glyphs.Apply(keys)), rtl ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft);
            Box(footer.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(-2f * side, FootH - 16f));
        }
    }

    private void AddSub(int i)
    {
        subClick.Add(null);
        Image bg; var b = MenuKit.Button(root, "Sub " + i, () => { var c = subClick[i]; if (c != null) { UiSounds.Play("ui_click"); c(); } }, out bg);
        subBg.Add(bg);
        var t = MenuKit.Text(b.transform, UiTheme.Body, UiTheme.Text, "Name"); t.textWrappingMode = TextWrappingModes.NoWrap; MenuKit.Stretch(t.rectTransform);
        subText.Add(t);
    }

    private static void Say(TextMeshProUGUI t, string s, TextAlignmentOptions al) { Loc.ApplyFont(t); t.alignment = al; if (t.text != s) t.text = s; }

    internal static void Box(RectTransform rt, Vector2 min, Vector2 max, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = min; rt.anchorMax = max; rt.pivot = pivot; rt.anchoredPosition = pos; rt.sizeDelta = size;
    }
}
