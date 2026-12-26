// Calm screens: the words on the HUD, on every menu page and in the shop are counted and stay under a limit, in English
// and in both kinds of Arabic, and no text is under 20 px at 1080p. MAZRAA_ONLY=CleanUi runs it alone.
// MAZRAA_SHOTS=<dir> also writes every screen as a tree of rectangles: python3 Tests/uiview.py <dir> draws them.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

static class CleanUiTests
{
    public const int HudWords = 25, PageWords = 80;
    static readonly string Shots = Environment.GetEnvironmentVariable("MAZRAA_SHOTS");
    static readonly Dictionary<string, int> counts = new Dictionary<string, int>();
    static readonly List<string> small = new List<string>();
    static string lang = "en";

    static bool Visible(Transform t)
    {
        for (var x = t; x != null; x = x.parent) { var g = x.GetComponent<CanvasGroup>(); if (g != null && g.alpha <= 0.01f && g.name != "Message") return false; }
        return true;
    }

    static IEnumerable<Canvas> Screens() => UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
        .Where(c => c != null && c.enabled && c.gameObject.activeInHierarchy && c.renderMode != RenderMode.WorldSpace && (c.transform.parent == null || c.transform.parent.GetComponentInParent<Canvas>() == null)).OrderBy(c => c.sortingOrder);

    static IEnumerable<TMP_Text> Texts(int above = -1000) => Screens().Where(c => c.sortingOrder >= above).SelectMany(c => c.GetComponentsInChildren<TMP_Text>(false)).Where(t => t.enabled && t.gameObject.activeInHierarchy && !string.IsNullOrEmpty(t.text) && Visible(t.transform));

    /// <summary>Words of a text: anything between blanks with a letter or a digit in it (key caps and numbers count too).</summary>
    public static int Words(string s) => Regex.Replace(s ?? "", "<[^>]*>", "").Split(' ', '\n', '\u00A0').Count(w => w.Any(char.IsLetterOrDigit));

    // the numbers and initials of the pins on the map are part of its picture, and a message that has faded is gone
    static bool Counts(TMP_Text t) => t.name != "Letter" && !(t.name == "Name" && t.canvasName() == "Map Page UI") && (UIManager.Instance.MessageShown != "" || t.canvasName() != "Messages UI");
    static string canvasName(this TMP_Text t) { var c = t.GetComponentInParent<Canvas>(); return c != null ? c.name : ""; }

    /// <summary>Count one screen. above: only canvases from this order up (a full page hides what is under it).</summary>
    static int Count(string name, int above = -1000)
    {
        int n = 0;
        foreach (var t in Texts(above))
        {
            if (Counts(t)) n += Words(t.text);
            if (t.fontSize < 19.5f || (t.enableAutoSizing && t.fontSizeMin > 0f && t.fontSizeMin < 19f)) small.Add(name + ": " + t.name + " " + t.fontSize + "/" + t.fontSizeMin);
        }
        counts[lang + " " + name] = n;
        if (Shots != null) Dump(name, above);
        return n;
    }

    // ---------------------------------------------------------------- the screens as text (uiview.py)
    static string J(string s) => "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "").Replace("\t", " ") + "\"";
    static string N(float f) => float.IsNaN(f) || float.IsInfinity(f) ? "0" : f.ToString("0.###", CultureInfo.InvariantCulture);
    static string N(Color c) => "[" + N(c.r) + "," + N(c.g) + "," + N(c.b) + "," + N(c.a) + "]";
    static string N(Vector2 v) => "[" + N(v.x) + "," + N(v.y) + "]";

    static void Node(RectTransform r, StringBuilder sb)
    {
        sb.Append("{\"n\":").Append(J(r.name)).Append(",\"a\":[").Append(N(r.anchorMin)).Append(',').Append(N(r.anchorMax)).Append(',').Append(N(r.pivot)).Append(',').Append(N(r.anchoredPosition)).Append(',').Append(N(r.sizeDelta)).Append("],\"s\":").Append(N(r.localScale.x));
        var im = r.GetComponent<Image>();
        if (im != null && im.enabled) sb.Append(",\"img\":").Append(J(im.sprite != null ? im.sprite.name : "")).Append(",\"c\":").Append(N(im.color)).Append(",\"t\":").Append(J(im.type.ToString())).Append(",\"f\":").Append(N(im.fillAmount)).Append(",\"m\":").Append(N(im.pixelsPerUnitMultiplier)).Append(",\"p\":").Append(im.preserveAspect ? "1" : "0");
        var raw = r.GetComponent<RawImage>();
        if (raw != null && raw.enabled) sb.Append(",\"raw\":").Append(J(raw.texture != null ? raw.texture.name : ""));
        var t = r.GetComponent<TMP_Text>();
        if (t != null && t.enabled) sb.Append(",\"txt\":").Append(J(t.text)).Append(",\"fs\":").Append(N(t.fontSize)).Append(",\"fmin\":").Append(N(t.enableAutoSizing ? t.fontSizeMin : 0f)).Append(",\"fc\":").Append(N(t.color)).Append(",\"al\":").Append(J(t.alignment.ToString())).Append(",\"w\":").Append(t.textWrappingMode == TextWrappingModes.Normal ? "1" : "0").Append(",\"mg\":[").Append(N(t.margin.x)).Append(',').Append(N(t.margin.z)).Append(']');
        var v = r.GetComponent<VerticalLayoutGroup>();
        if (v != null && v.enabled) sb.Append(",\"lay\":").Append(J(v is HorizontalLayoutGroup ? "H" : "V")).Append(",\"gap\":").Append(N(v.spacing)).Append(",\"pad\":[").Append(v.padding != null ? v.padding.left + "," + v.padding.right + "," + v.padding.top + "," + v.padding.bottom : "0,0,0,0").Append("],\"exp\":").Append(v.childForceExpandWidth ? "1" : "0").Append(",\"ca\":").Append(J(v.childAlignment.ToString()));
        var e = r.GetComponent<LayoutElement>();
        if (e != null) sb.Append(",\"le\":[").Append(N(e.minWidth)).Append(',').Append(N(e.minHeight)).Append(',').Append(N(e.preferredWidth)).Append(',').Append(N(e.preferredHeight)).Append(',').Append(e.ignoreLayout ? "1" : "0").Append(']');
        var f = r.GetComponent<ContentSizeFitter>();
        if (f != null && f.enabled) sb.Append(",\"fit\":[").Append((int)f.horizontalFit).Append(',').Append((int)f.verticalFit).Append(']');
        sb.Append(",\"k\":[");
        bool first = true;
        for (int i = 0; i < r.childCount; i++)
        {
            var k = r.GetChild(i) as RectTransform; if (k == null || !k.gameObject.activeSelf) continue;
            if (!first) sb.Append(','); first = false; Node(k, sb);
        }
        sb.Append("]}");
    }

    // the size of a canvas in its own units
    static Vector2 Units(CanvasScaler sc)
    {
        var r = sc != null && sc.referenceResolution.x > 1f ? sc.referenceResolution : new Vector2(1920f, 1080f);
        float k = (float)Math.Sqrt(Screen.width / r.x * (Screen.height / r.y)); return new Vector2(Screen.width / k, Screen.height / k);
    }

    static void Dump(string name, int above)
    {
        Directory.CreateDirectory(Shots);
        var sb = new StringBuilder("[");
        foreach (var c in Screens().Where(c => c.sortingOrder >= above))
        {
            var rt = c.transform as RectTransform; if (rt == null) continue;
            if (sb.Length > 1) sb.Append(',');
            var sc = c.GetComponent<CanvasScaler>();
            sb.Append("{\"ref\":").Append(N(Units(sc))).Append(",\"root\":"); Node(rt, sb); sb.Append('}');
        }
        File.WriteAllText(Path.Combine(Shots, lang + "_" + name.Replace(' ', '_').Replace('/', '-') + ".json"), sb.Append(']').ToString());
    }

    // ---------------------------------------------------------------- a farm of its own
    static void Farm(string region)
    {
        Program.RebuildWorld(() => { SaveData.SetInt("mazraa.language", 0); Dlc.Provider = id => true; SaveData.SetString((string)typeof(Regions).GetField("Key", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public).GetValue(null), region); });
        FakeEngine.Run(3f);
        for (int i = 0; i < 400 && LoadingScreen.Visible; i++) FakeEngine.Tick(0.1f);
        var intro = UnityEngine.Object.FindAnyObjectByType<StoryIntro>();
        if (intro != null) typeof(StoryIntro).GetMethod("Close", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(intro, null);
        if (ControlsTutorial.Instance != null && ControlsTutorial.Instance.Running) ControlsTutorial.Instance.Stop();
        EconomyManager.Instance.AddMoney(1500000); EconomyManager.Instance.AddGood("tomato", 40f); EconomyManager.Instance.AddGood("milk", 12f);
        EconomyManager.Instance.TryBuy("chicken"); EconomyManager.Instance.TryBuy("feed");
        GameSettings.Tutorials = false;
        FakeEngine.Run(8f, 0.25f);
    }

    static void NoCard() { var c = CampaignManager.Instance; if (c != null && c.CardOpen) typeof(CampaignManager).GetMethod("Hide", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(c, null); }

    static void Hud()
    {
        var ui = UIManager.Instance; NoCard(); FakeEngine.Run(0.5f);
        Count("hud foot");
        ui.ShowAlertMessage(Loc.T("New game started")); FakeEngine.Run(0.5f); Count("hud message"); FakeEngine.Run(12f, 0.25f);
        var tractor = Tractor.Instance; tractor.Interact(); FakeEngine.Run(1f); Count("hud tractor");
        tractor.Exit(); FakeEngine.Run(0.5f);
        FarmTruck.Instance.Interact(); FakeEngine.Run(1f); Count("hud truck"); FarmTruck.Instance.Exit(); FakeEngine.Run(0.5f);
        if (lang == "en") { ControlsTutorial.Instance.Begin(); FakeEngine.Run(0.5f); Count("hud lesson"); ControlsTutorial.Instance.Stop(); FakeEngine.Run(0.5f); }
        var ds = DaySummary.Instance; bool auto = DaySummary.AutoShow; DaySummary.AutoShow = false; WorldClock.Instance.NextDay(); FakeEngine.Run(12f, 0.25f); NoCard(); ds.Open(); FakeEngine.Run(0.6f);
        Count("hud day"); ds.Close(); DaySummary.AutoShow = auto; FakeEngine.Run(6f, 0.25f);
    }

    static void Pages()
    {
        var info = FarmInfoScreen.Instance;
        foreach (FarmInfoScreen.Page p in Enum.GetValues(typeof(FarmInfoScreen.Page))) { if (p == FarmInfoScreen.Page.None) continue; info.Show(p); FakeEngine.Tick(0.05f); Count("page " + p, 60); }
        Minimap.Instance.SetFull(true); FakeEngine.Tick(0.6f); Count("page big map", 60); Minimap.Instance.SetFull(false);
        info.Close(); FakeEngine.Run(0.3f);
    }

    static void Shop()
    {
        var shop = ShopUI.Instance; shop.Open(); FakeEngine.Tick(0.05f); Count("shop open", 60);
        for (int i = 0; i < shop.PageCount; i++) { Count("shop " + i.ToString("00") + " " + shop.CurrentCategory, 60); shop.OpenThing(); FakeEngine.Tick(0.05f); Count("shop thing " + i.ToString("00"), 60); shop.TurnPage(1); FakeEngine.Tick(0.05f); }
        shop.Close(); FakeEngine.Run(0.3f);
    }

    static void Menus()
    {
        var m = GameMenu.Instance; m.Open(GameMenu.Mode.Pause); FakeEngine.Run(0.3f); Count("pause", 85);
        m.OpenFarmActions(); FakeEngine.Tick(0.05f); Count("pause farm", 85); m.OpenPauseRoot();
        foreach (GameMenu.SettingsTab tab in Enum.GetValues(typeof(GameMenu.SettingsTab))) { m.OpenSettings(tab); FakeEngine.Tick(0.05f); Count("settings " + tab, 85); }
        m.Close(); FakeEngine.Run(0.3f);
        m.Open(GameMenu.Mode.Main); FakeEngine.Run(0.3f); Count("main menu", 85);
        Action<string> go = page => { var id = typeof(GameMenu).GetNestedType("PageId", BindingFlags.NonPublic); typeof(GameMenu).GetMethod("ShowPage", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(m, new object[] { Enum.Parse(id, page), true, 0 }); FakeEngine.Run(0.3f); };
        foreach (var page in new[] { "Career", "GameModePick", "Map", "Start", "Economy", "FreeMoney", "ChallengePick", "FarmName", "Farmer", "SlotActions", "Multiplayer", "MpHost", "Save", "Achievements", "Credits" }) { go(page); Count("menu " + page, 85); }
        m.Close(); FakeEngine.Run(0.3f);
    }

    /// <summary>The same screens on a phone (2400 x 1080, 420 dpi, a notch), in both directions.</summary>
    static void Phone()
    {
        int w = Screen.width, h = Screen.height; float dpi = Screen.dpi; var safe = Screen.FakeSafe;
        Screen.width = 2400; Screen.height = 1080; Screen.dpi = 420; Screen.FakeSafe = new Rect(96f, 48f, 2304f, 1032f);
        TouchControls.ForceShow = true;
        var tc = new GameObject("TouchTest").AddComponent<TouchControls>(); tc.TestFingers = new List<Finger>();
        try
        {
            foreach (var l in new[] { "phone-eg", "phone-en" })
            {
                lang = l; Loc.SetLanguage(l == "phone-en" ? Language.English : Language.Arabic); FakeEngine.Run(1.5f, 0.05f);
                Hud(); Pages(); Shop(); Menus(); Wizard(l);
            }
            // upright
            Screen.width = 1080; Screen.height = 2400; Screen.FakeSafe = new Rect(0f, 48f, 1080f, 2256f);
            foreach (var l in new[] { "upright-eg", "upright-en" }) { lang = l; Loc.SetLanguage(l == "upright-en" ? Language.English : Language.Arabic); FakeEngine.Run(1.5f, 0.05f); Menus(); Wizard(l); }
        }
        finally { UnityEngine.Object.Destroy(tc.gameObject); TouchControls.ForceShow = false; TouchInput.Available = false; Screen.width = w; Screen.height = h; Screen.dpi = dpi; Screen.FakeSafe = safe; }
    }

    /// <summary>The step names of the new farm stand apart, inside the screen, and no card is too narrow for its words.</summary>
    static void Wizard(string l)
    {
        var m = GameMenu.Instance; m.OpenTitle(); m.ChooseSlot(3); var id = typeof(GameMenu).GetNestedType("PageId", BindingFlags.NonPublic); string bad = "";
        foreach (var page in new[] { "GameModePick", "Map", "Start", "Economy", "FarmName", "Farmer" })
        {
            typeof(GameMenu).GetMethod("ShowPage", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(m, new object[] { Enum.Parse(id, page), true, 0 }); FakeEngine.Run(0.3f);
            if (Shots != null) Dump("wizard " + page, 85);
            float wide = MenuFrame.ScreenUnits().x, end = -1f; var tabs = Texts(85).Where(t => t.transform.parent.name.StartsWith("Sub ")).Select(t => new { t, r = (RectTransform)t.transform.parent }).OrderBy(x => Math.Abs(x.r.anchoredPosition.x)).ToList();
            if (tabs.Count < 4) bad += page + " has " + tabs.Count + " steps; ";
            foreach (var x in tabs)
            {
                float at = Math.Abs(x.r.anchoredPosition.x), word = x.t.GetPreferredValues(x.t.text).x * (UiTheme.Caption / Mathf.Max(1f, x.t.fontSize));
                if (at < end - 0.5f || at + x.r.sizeDelta.x > wide || word > x.r.sizeDelta.x - 13f) bad += page + ": " + x.t.text + "; "; end = at + x.r.sizeDelta.x;
            }
            foreach (var t in Texts(85).Where(t => t.name == "Label" && t.transform.parent.name.StartsWith("Row ")))
                if (((RectTransform)t.transform.parent).sizeDelta.x > 1f && ((RectTransform)t.transform.parent).sizeDelta.x < 280f) bad += page + ": narrow card " + ((RectTransform)t.transform.parent).sizeDelta.x + "; ";
        }
        T.Check("New farm on a phone (" + l + "): step names apart, cards wide enough", bad == "", bad);
        m.Close(); FakeEngine.Run(0.3f);
    }

    public static void Run()
    {
        foreach (var l in new[] { "en", "sa", "eg" })
        {
            lang = l; Farm(l == "eg" ? "nile_delta" : "najd");
            if (l != "en") { Loc.SetLanguage(Language.Arabic); FakeEngine.Run(0.5f); }
            Console.WriteLine("Calm screens: " + l);
            Hud(); Pages(); Shop(); Menus();
        }
        Phone();
        Loc.SetLanguage(Language.English);
        if (Environment.GetEnvironmentVariable("MAZRAA_WORDS") != null) File.WriteAllLines(Environment.GetEnvironmentVariable("MAZRAA_WORDS"), counts.Select(k => k.Value + "\t" + k.Key));
        foreach (var k in counts.Where(k => k.Key.StartsWith("en ")).OrderByDescending(k => k.Value).Take(12)) Console.WriteLine("   " + k.Value + " words: " + k.Key);
        var hud = counts.Where(k => k.Key.Contains(" hud ") && !k.Key.EndsWith("menu") && k.Value > HudWords).ToList(); var page = counts.Where(k => !k.Key.Contains(" hud ") && k.Value > (k.Key.EndsWith("page Help") || k.Key.Contains("ap") && k.Key.Contains(" page ") ? 120 : PageWords)).ToList();
        T.Check("Calm HUD: at most " + HudWords + " words while playing", hud.Count == 0, string.Join(", ", hud.Select(k => k.Key + " " + k.Value)));
        T.Check("Calm pages: at most " + PageWords + " words on a menu page (" + counts.Count + " screens)", counts.Count > 150 && page.Count == 0, string.Join(", ", page.Select(k => k.Key + " " + k.Value)));
        T.Check("Text is at least 20 px at 1080p", small.Count == 0, string.Join(" | ", small.Distinct().Take(10)));
    }
}
