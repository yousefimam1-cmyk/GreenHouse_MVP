using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The one full-screen frame of every menu page (farm pages, map, farm life, pause menu, shop, new farm): page icons along
/// the top with money and clock at the far end, the page name with its sub pages beside it, a free area for the content,
/// and a bar of buttons at the bottom: every key hint is a button for the mouse too. Behind it the blurred world.
/// The owner puts its content into Content and says what the strip shows. Mirrors itself in Arabic; on a phone it leaves
/// the column of the touch buttons free. Order of the pages: plan MENU_MAP.md.
/// </summary>
public class MenuFrame
{
    /// <summary>The pages of the game's menu, in reading order.</summary>
    public enum Tab { Map, Calendar, Prices, Vehicles, Finances, Animals, Contracts, Production, Life, Book, Settings }
    public static readonly string[] TabIcons = { "map", "calendar", "sort", "vehicle_tractor", "money", "animal_cow", "contract", "poi_workshop", "poi_home", "journal", "settings" };
    public static readonly string[] TabNames = { "Map", "Calendar", "Prices", "Vehicles", "Finances", "Animals", "Contracts", "Production", "Farm life", "Farm book", "Menu" };
    public const int TabCount = 11;

    /// <summary>Goes to a page of the strip. The map is Minimap's, farm life FarmLifeScreen's, the menu GameMenu's, all others
    /// FarmInfoScreen's. last = its last sub page (coming from behind).</summary>
    public static void Go(Tab t, bool last = false)
    {
        var info = FarmInfoScreen.Instance; var menu = GameMenu.Instance; var map = Minimap.Instance; var life = FarmLifeScreen.Instance;
        bool wantsMap = t == Tab.Map && !last && map != null, wantsLife = t == Tab.Life && life != null, wantsMenu = t == Tab.Settings && !last;
        if (!wantsMap && map != null && map.FullOpen) map.SetFull(false);
        if (!wantsLife && life != null && life.IsOpen) life.Close();
        if (!wantsMenu && menu != null && GameMenu.IsOpen) menu.Close();
        if ((wantsMap || wantsLife || wantsMenu) && info != null && info.Open != FarmInfoScreen.Page.None) info.Close();
        if (wantsMap) map.SetFull(true);
        else if (wantsLife) life.Show(last ? FarmLifeScreen.Tab.Unlocks : FarmLifeScreen.Tab.Overview);
        else if (wantsMenu) { if (menu != null) menu.OpenPauseRoot(); }
        else if (info != null) info.Show(last ? FarmInfoScreen.LastPageOf(t) : FarmInfoScreen.FirstPage(t));
    }

    /// <summary>The next (1) or previous (-1) page of the strip, round and round.</summary>
    public static void Turn(Tab from, int dir)
    {
        var to = (Tab)(((int)from + dir + TabCount) % TabCount);
        if (to == Tab.Book && dir < 0 && GameMenu.Instance != null) { GameMenu.Instance.OpenBookEnd(); return; }   // achievements and the story are the menu's
        Go(to, dir < 0);
    }

    /// <summary>+1 / -1 when a key for the next or previous page was pressed (Q E, LB RB).</summary>
    public static int TurnPressed()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (MenuNav.PageNext() || (kb != null && kb.eKey != null && kb.eKey.wasPressedThisFrame)) return 1;
        return MenuNav.PagePrev() || (kb != null && kb.qKey != null && kb.qKey.wasPressedThisFrame) ? -1 : 0;
    }

    public readonly RectTransform root, content;
    private readonly GameObject shade;
    private readonly WorldBlur world;
    /// <summary>A picture of its own behind the page instead of the blurred world.</summary>
    public void Behind(Texture photo) { if (world.photo == photo) return; world.photo = photo; world.Refresh(); }
    /// <summary>Show or hide the frame with its shade.</summary>
    public void SetActive(bool on) { if (world.gameObject.activeSelf != on) world.gameObject.SetActive(on); if (shade.activeSelf != on) shade.SetActive(on); if (root.gameObject.activeSelf != on) root.gameObject.SetActive(on); }
    private readonly RectTransform strip, line, hair;
    private readonly Image[] tabBg = new Image[TabCount], tabIcon = new Image[TabCount];
    private readonly TextMeshProUGUI title, wallet, clock, prevKey, nextKey;
    private readonly Image coin;
    private readonly List<Image> subBg = new List<Image>();
    private readonly List<TextMeshProUGUI> subText = new List<TextMeshProUGUI>();
    private readonly List<Action> subClick = new List<Action>();
    private readonly RectTransform subLine;
    // the buttons of the bottom bar
    private readonly List<Image> keyBg = new List<Image>(); private readonly List<TextMeshProUGUI> keyText = new List<TextMeshProUGUI>(); private readonly List<string> keyName = new List<string>();
    /// <summary>A button of the bottom bar was clicked: the key it names ("Enter", "Esc", "F", ...).</summary>
    public Action<string> onKey;

    /// <summary>Width and height of the content area in canvas units (known after Layout).</summary>
    public float Width { get; private set; }
    public float Height { get; private set; }
    private const float StripH = 84f, HeadH = 80f, FootH = 72f;

    public MenuFrame(Transform canvas, string name)
    {
        var back = MenuKit.Backdrop(canvas, 1f); back.name = "Backdrop Frame"; shade = back.gameObject;
        world = WorldBlur.Add(canvas, back);
        root = MenuKit.Rect(name, canvas); MenuKit.Stretch(root, 0.5f);   // (half a unit: a phone's safe area moves it, the shade behind it stays full)
        strip = MenuKit.Rect("Tabs", root);
        for (int i = 0; i < TabCount; i++)
        {
            int n = i;
            var b = MenuKit.Button(strip, "Tab " + TabNames[i], () => { UiSounds.Play("ui_click"); Go((Tab)n); }, out tabBg[i]);
            tabIcon[i] = UiKit.IconImage(b.transform, TabIcons[i], 40f, UiTheme.TextDim);
        }
        line = Line("Lit", strip, UiTheme.Accent); hair = Line("Hairline", root, UiTheme.Stroke);
        prevKey = Label("Prev", UiTheme.Small, UiTheme.TextMuted); nextKey = Label("Next", UiTheme.Small, UiTheme.TextMuted);
        clock = Label("Clock", UiTheme.Body, UiTheme.TextDim); wallet = Label("Wallet", UiTheme.Lead, UiTheme.Accent); wallet.fontStyle = FontStyles.Bold;
        coin = UiKit.IconImage(strip, "coins", 26f, UiTheme.Accent, "Coin");
        title = MenuKit.Text(root, UiTheme.Display, UiTheme.Text, "Page title"); title.textWrappingMode = TextWrappingModes.NoWrap; title.fontStyle = FontStyles.Bold;
        subLine = Line("Sub lit", root, UiTheme.Accent);
        content = MenuKit.Rect("Content", root);
    }

    private static RectTransform Line(string name, Transform parent, Color c)
    {
        var rt = MenuKit.Rect(name, parent, typeof(Image)); var i = rt.GetComponent<Image>(); i.color = c; i.raycastTarget = false;
        return rt;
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

    /// <summary>A frame of its own without page icons (shop, new farm).</summary>
    public bool plain;

    /// <summary>Everything in its place for the reading direction and the screen. on = the lit page.</summary>
    public void Layout(Tab on, string pageName, string keys, IList<string> subs = null, int sub = -1, IList<Action> clicks = null, bool money = true)
    {
        bool rtl = Loc.IsArabic, phone = TouchInput.Available;
        var size = ScreenUnits();
        // on a phone the close and page buttons keep the far corner: nothing of ours under them
        float gap = phone ? TouchUi.Units(TouchUi.Info, TouchLayout.Gap, GameSettings.UiScale) : 0f, thumb = phone ? TouchUi.Units(TouchUi.Info, TouchLayout.MinTarget, GameSettings.UiScale) : 0f;
        float side = phone ? Mathf.Max(20f, gap) : Mathf.Max(24f, Mathf.Min(UiTheme.PageSide, size.x * 0.05f)), stripH = phone ? thumb + gap : plain ? 28f : StripH, headH = phone ? 54f : HeadH, footH = phone ? 12f : FootH;
        float corner = phone ? 3f * thumb + 4f * gap : 0f, pads = phone && plain ? corner : 0f; if (phone && plain) { stripH = 0f; headH = thumb + gap; }
        float near = rtl ? 1f : 0f, dir = rtl ? -1f : 1f;
        // page icons
        Box(strip, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, stripH));
        float keyW = phone ? 0f : 52f, tabW = Mathf.Min(phone ? 76f : 92f, (size.x - 2f * side - corner - 2f * keyW - (phone ? 0f : 400f)) / TabCount), x = side + keyW;
        for (int i = 0; i < TabCount; i++)
        {
            bool lit = i == (int)on;
            var rt = tabBg[i].rectTransform;
            if (rt.gameObject.activeSelf == plain) rt.gameObject.SetActive(!plain);
            if (plain) continue;
            Box(rt, new Vector2(near, 0f), new Vector2(near, 1f), new Vector2(near, 0.5f), new Vector2(dir * x, 0f), new Vector2(tabW, 0f));
            UiKit.Plate(tabBg[i], UiTheme.None);
            tabIcon[i].color = lit ? UiTheme.Text : UiTheme.TextMuted;
            float s = Mathf.Min(40f, tabW * 0.62f); tabIcon[i].rectTransform.sizeDelta = new Vector2(s, s);
            if (lit) Box(line, new Vector2(near, 0f), new Vector2(near, 0f), new Vector2(near, 0f), new Vector2(dir * (x + tabW * 0.15f), 0f), new Vector2(tabW * 0.7f, 3f));
            x += tabW;
        }
        bool showKeys = !phone && !plain; if (line.gameObject.activeSelf == plain) line.gameObject.SetActive(!plain);
        hair.gameObject.SetActive(!plain); if (!plain) Box(hair, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -stripH), new Vector2(-2f * side, UiTheme.Hair));
        prevKey.gameObject.SetActive(showKeys); nextKey.gameObject.SetActive(showKeys);
        if (showKeys)
        {
            bool pad = GameInput.UsingGamepad;
            Say(prevKey, UiKit.Keycaps(pad ? "[" + Glyphs.PadLabel(Glyphs.Pad.LB) + "]" : "[Q]"), TextAlignmentOptions.Center); Say(nextKey, UiKit.Keycaps(pad ? "[" + Glyphs.PadLabel(Glyphs.Pad.RB) + "]" : "[E]"), TextAlignmentOptions.Center);
            Box(prevKey.rectTransform, new Vector2(near, 0.5f), new Vector2(near, 0.5f), new Vector2(near, 0.5f), new Vector2(dir * side, 0f), new Vector2(keyW, 40f));
            Box(nextKey.rectTransform, new Vector2(near, 0.5f), new Vector2(near, 0.5f), new Vector2(near, 0.5f), new Vector2(dir * x, 0f), new Vector2(keyW, 40f));
        }
        // money and clock at the far end (on a phone: beside the page name)
        var eco = EconomyManager.Instance; var wc = WorldClock.Instance;
        wallet.gameObject.SetActive(money); coin.gameObject.SetActive(money);
        Say(wallet, eco != null ? Loc.Display(eco.Money.ToString("N0") + " " + Loc.Raw("SAR")) : "", rtl ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.MidlineRight);
        Say(clock, money && !phone && wc != null ? wc.TimeText() : "", rtl ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.MidlineRight);
        float ww = Mathf.Ceil(wallet.GetPreferredValues(wallet.text).x) + 4f, wy = plain ? -(stripH * 0.5f + headH * 0.5f) : phone ? -(stripH * 0.5f + headH * 0.5f) : 0f, wx = side + pads;
        var far = new Vector2(1f - near, 0.5f);
        Box(wallet.rectTransform, far, far, far, new Vector2(-dir * wx, wy), new Vector2(ww, 44f));
        Box(coin.rectTransform, far, far, far, new Vector2(-dir * (wx + ww + 10f), wy), new Vector2(26f, 26f));
        Box(clock.rectTransform, far, far, far, new Vector2(-dir * (wx + ww + 64f), wy), new Vector2(110f, 44f));
        // page name and its sub pages: words with a gold line under the open one
        Say(title, pageName, rtl ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft);
        title.fontSize = phone ? UiTheme.Heading : UiTheme.Display;
        float tw = Mathf.Ceil(title.GetPreferredValues(title.text).x) + 8f, head = -(stripH + (phone ? 0f : 8f));
        var top = new Vector2(near, 1f);
        Box(title.rectTransform, top, top, top, new Vector2(dir * side, head), new Vector2(tw, headH));
        int n = subs != null ? subs.Count : 0; float sx = side + tw + (phone ? 24f : UiTheme.S7);
        float need = 0f; for (int i = 0; i < n; i++) { while (i >= subText.Count) AddSub(subText.Count); Say(subText[i], subs[i], TextAlignmentOptions.Center); subText[i].fontSize = UiTheme.Body; need += Mathf.Ceil(subText[i].GetPreferredValues(subText[i].text).x) + (phone ? 24f : 40f); }
        float free = size.x - sx - side - (plain ? pads : 0f) - ((plain || phone) && money ? ww + 50f : 0f), squeeze = need > free && need > 1f ? Mathf.Max(0.5f, free / need) : 1f;
        if (phone && squeeze < 1f && money) { wallet.gameObject.SetActive(false); coin.gameObject.SetActive(false); free += ww + 50f; squeeze = Mathf.Min(1f, free / need); }
        // words that still do not fit on a phone: first the page name goes (the lit word says the same), then the words get a line of their own (the new farm: always, so nothing jumps from step to step)
        bool named = true; float subLineH = 0f;
        if (phone && squeeze < 1f)
        {
            if (!plain && sub >= 0 && sub < n && subs[sub] == pageName && need <= free + sx - side) { named = false; free += sx - side; sx = side; }
            else { subLineH = 52f; sx = side; free = size.x - 2f * side; }
            squeeze = need > free ? Mathf.Max(0.5f, free / need) : 1f;
        }
        if (title.gameObject.activeSelf != named) title.gameObject.SetActive(named);
        float subHead = subLineH > 0f ? head - headH : head, subH = subLineH > 0f ? subLineH : headH;
        subLine.gameObject.SetActive(sub >= 0 && sub < n);
        for (int i = 0; i < subText.Count; i++)
        {
            bool show = i < n;
            if (subBg[i].gameObject.activeSelf != show) subBg[i].gameObject.SetActive(show);
            if (!show) continue;
            subClick[i] = clicks != null && i < clicks.Count ? clicks[i] : null;
            bool lit = i == sub;
            subText[i].color = lit ? UiTheme.Text : UiTheme.TextMuted; subText[i].fontStyle = FontStyles.Bold;
            UiKit.Plate(subBg[i], UiTheme.None);
            float word = Mathf.Ceil(subText[i].GetPreferredValues(subText[i].text).x), w = (word + (phone ? 24f : 40f)) * squeeze, h = phone ? Mathf.Max(40f, subH - 8f) : 56f;
            Box(subBg[i].rectTransform, top, top, top, new Vector2(dir * sx, subHead - (subH - h) * 0.5f), new Vector2(w, h)); subText[i].rectTransform.sizeDelta = new Vector2(-14f, 0f);   // air between the words, also when they are squeezed
            float room = squeeze < 1f ? w - 26f : w - 14f; if (word > room) subText[i].fontSize = UiTheme.Body * Mathf.Max(0.66f, room / word);   // little room: smaller words with air between them, never one long word
            word = Mathf.Min(word, w - 8f);
            if (lit) Box(subLine, top, top, top, new Vector2(dir * (sx + (w - word) * 0.5f), subHead - (subH - h) * 0.5f - h + 3f), new Vector2(word, 3f));
            sx += w;
        }
        // content and the bar of buttons
        Width = size.x - 2f * side; Height = size.y - stripH - headH - subLineH - footH - (phone ? 10f : 28f);
        Box(content, top, top, top, new Vector2(dir * side, -(size.y - footH - Height)), new Vector2(Width, Height));
        Bar(phone ? "" : keys, side, near, dir, rtl);
    }

    // "[Enter] Choose   [Esc] Back": every piece is a button. Arabic pieces come in the order they stand on the screen,
    // so the last one belongs to the reading side.
    private void Bar(string keys, float side, float near, float dir, bool rtl)
    {
        var parts = string.IsNullOrEmpty(keys) ? new string[0] : keys.Split(new[] { "   " }, StringSplitOptions.RemoveEmptyEntries);
        if (rtl) Array.Reverse(parts);
        float x = side - 12f;
        for (int i = 0; i < Mathf.Max(parts.Length, keyText.Count); i++)
        {
            if (i >= keyText.Count)
            {
                int k = i; keyName.Add(""); Image bg;
                var b = MenuKit.Button(root, "Key " + i, () => { if (onKey != null && keyName[k] != "") onKey(keyName[k]); }, out bg); keyBg.Add(bg); UiKit.Plate(bg, UiTheme.None);
                b.onHover = () => { };
                var t = MenuKit.Text(b.transform, UiTheme.Small, UiTheme.TextDim, "Name"); t.textWrappingMode = TextWrappingModes.NoWrap; MenuKit.Stretch(t.rectTransform); keyText.Add(t);
            }
            bool on = i < parts.Length; if (keyBg[i].gameObject.activeSelf != on) keyBg[i].gameObject.SetActive(on);
            if (!on) continue;
            keyName[i] = KeyOf(parts[i]);
            Say(keyText[i], UiKit.Keycaps(Glyphs.Apply(parts[i].Trim())), TextAlignmentOptions.Center);
            float w = Mathf.Ceil(keyText[i].GetPreferredValues(keyText[i].text).x) + 24f;
            Box(keyBg[i].rectTransform, new Vector2(near, 0f), new Vector2(near, 0f), new Vector2(near, 0f), new Vector2(dir * x, 12f), new Vector2(w, 48f));
            x += w + 12f;
        }
    }

    /// <summary>The key a hint names: "[Enter] Choose" or, shaped, "...]Enter[" gives "Enter".</summary>
    public static string KeyOf(string hint)
    {
        int a = hint.IndexOfAny(new[] { '[', ']' }); if (a < 0) return "";
        int b = hint.IndexOfAny(new[] { '[', ']' }, a + 1);
        return b > a + 1 ? hint.Substring(a + 1, b - a - 1).Trim() : "";
    }

    private void AddSub(int i)
    {
        subClick.Add(null);
        Image bg; var b = MenuKit.Button(root, "Sub " + i, () => { var c = subClick[i]; if (c != null) { UiSounds.Play("ui_click"); c(); } }, out bg);
        subBg.Add(bg);
        var t = MenuKit.Text(b.transform, UiTheme.Body, UiTheme.Text, "Name"); t.textWrappingMode = TextWrappingModes.NoWrap; MenuKit.Stretch(t.rectTransform);
        t.enableAutoSizing = true; t.fontSizeMin = UiTheme.Caption; t.fontSizeMax = UiTheme.Body;
        subText.Add(t);
    }

    private static void Say(TextMeshProUGUI t, string s, TextAlignmentOptions al) { Loc.ApplyFont(t); t.alignment = al; if (t.text != s) t.text = s; }

    internal static void Box(RectTransform rt, Vector2 min, Vector2 max, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = min; rt.anchorMax = max; rt.pivot = pivot; rt.anchoredPosition = pos; rt.sizeDelta = size;
    }
}
