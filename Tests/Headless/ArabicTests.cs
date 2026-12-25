// Arabic in two dialects: the right wording per map and per choice, number and noun, and no English left on any page.
// MAZRAA_ONLY=Arabic runs it alone.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;

static class ArabicTests
{
    // Latin that may stay in Arabic mode: key names, units, chemistry, file and licence names on the credits page
    static readonly HashSet<string> Allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "WASD", "W", "A", "S", "D", "E", "Q", "R", "F", "G", "H", "I", "J", "K", "L", "M", "N", "O", "P", "T", "U", "V", "X", "Y", "Z", "B", "C",
        "Esc", "Enter", "Space", "Tab", "Shift", "Ctrl", "Alt", "Delete", "Backspace", "Page", "Up", "Down", "PgUp", "PgDn", "PageUp", "PageDown", "Plus", "Minus", "Slash", "Comma", "Period", "Home", "End",
        "LB", "RB", "LT", "RT", "L3", "R3", "D-pad", "Dpad", "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9", "F10", "F11", "F12",
        "EC", "pH", "NPK", "mm", "GPS", "CVT", "FPS", "IP", "LAN", "UDP", "VSync", "Netcode", "Documentation", "txt", "x", "dS", "ha", "kg", "km", "m",
        "Kenney", "nl", "CC0", "Quaternius", "CDmir", "opengameart", "org", "SIL", "Unity", "English", "HDRP", "Omar", "Latif", "v0", "v1",
        "AA", "SMAA", "TAA", "FXAA", "MSAA", "LOD", "HDR", "DLSS", "FSR",
    };

    static readonly HashSet<string> left = new HashSet<string>();
    static int seen;

    static void Scan(string page)
    {
        foreach (var t in UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (string.IsNullOrEmpty(t.text) || !t.gameObject.activeInHierarchy) continue;
            seen++;
            string s = Regex.Replace(t.text, "<[^>]*>", " ");
            foreach (Match m in Regex.Matches(s, @"[A-Za-z][A-Za-z0-9\-]*"))
                if (!Allowed.Contains(m.Value)) { left.Add(page + ": " + m.Value + " in \"" + s.Replace('\n', ' ').Substring(0, Math.Min(60, s.Length)) + "\" (" + t.name + ")"); break; }
        }
    }

    static string U(string s) => string.Concat(s.Select(c => c < 128 ? c.ToString() : "\\u" + ((int)c).ToString("x4")).ToArray());

    static void CloseIt(object o) => o.GetType().GetMethod("Close", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null).Invoke(o, null);

    static void Pages()
    {
        var info = FarmInfoScreen.Instance;
        foreach (FarmInfoScreen.Page p in Enum.GetValues(typeof(FarmInfoScreen.Page))) { if (p == FarmInfoScreen.Page.None) continue; info.Show(p); FakeEngine.Tick(0.05f); Scan("tablet " + p); }
        CloseIt(info); FakeEngine.Tick(0.05f);
        var shop = ShopUI.Instance; shop.Open(); FakeEngine.Tick(0.05f);
        for (int i = 0; i < shop.PageCount; i++) { Scan("shop " + shop.CurrentCategory); shop.TurnPage(1); FakeEngine.Tick(0.05f); }
        CloseIt(shop); FakeEngine.Tick(0.05f);
        foreach (GameMenu.SettingsTab tab in Enum.GetValues(typeof(GameMenu.SettingsTab))) { GameMenu.Instance.OpenSettings(tab); FakeEngine.Tick(0.05f); Scan("settings " + tab); }
        GameMenu.Instance.Close(); FakeEngine.Tick(0.05f);
        // everything else that opens by itself: journal, learn, book, quests, look, planner, friend ...
        foreach (var c in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
        {
            if (c == null || c is ShopUI || c is FarmInfoScreen) continue;
            var open = c.GetType().GetMethod("Open", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
            var close = c.GetType().GetMethod("Close", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
            if (open == null || close == null) continue;
            try { open.Invoke(c, null); FakeEngine.Tick(0.05f); Scan(c.GetType().Name); close.Invoke(c, null); FakeEngine.Tick(0.05f); } catch (TargetInvocationException) { }
        }
        Scan("hud");
    }

    /// <summary>40 name labels in front of the camera: LateUpdate must not make garbage.</summary>
    static void LabelCost()
    {
        var cam = Camera.main.transform; var late = typeof(Billboard).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic); var labels = new List<Action>(); var gos = new List<GameObject>();
        for (int i = 0; i < 40; i++)
        {
            var go = new GameObject("label"); gos.Add(go); go.transform.position = cam.position + cam.forward * (3f + i * 0.5f); go.AddComponent<TMPro.TextMeshPro>().text = "x";
            labels.Add((Action)Delegate.CreateDelegate(typeof(Action), go.AddComponent<Billboard>(), late));
        }
        FakeEngine.Run(0.5f);
        foreach (var l in labels) l();
        long a = GC.GetAllocatedBytesForCurrentThread(); for (int k = 0; k < 100; k++) foreach (var l in labels) l(); long b = GC.GetAllocatedBytesForCurrentThread() - a;
        foreach (var g in gos) UnityEngine.Object.Destroy(g);
        T.Check("Name labels: no garbage per frame", b < 4000, b / 4000f + " bytes per label and frame");
    }

    public static void Rules()
    {
        Func<string, string> F = ArabicCount.Fix;
        T.Check("Count: 1, 2, 3 to 10, 11 and more", F("باقي 1 يوم") == "باقي يوم واحد" && F("2 يوم") == "يومين" && F("3 يوم") == "3 أيام" && F("10 يوم") == "10 أيام" && F("11 أيام") == "11 يوم" && F("103 يوم") == "103 أيام" && F("1 ساعة") == "ساعة واحدة");
        T.Check("Count: currency, clock, decimals, signs and other words stay", F("5 ريال") == "5 ريال" && F("18:00 يوم") == "18:00 يوم" && F("2.5 يوم") == "2.5 يوم" && F("+2 يوم") == "+2 يوم" && F("اليوم 6") == "اليوم 6" && F("1,250 جنيه") == "1,250 جنيه" && F("") == "" && F(null) == null);
        T.Check("Count: two numbers in one line", F("{x} 5 غيط راح 2 محصول") == "{x} 5 غيطان راح محصولين");
        T.Check("One line too long: the end of the sentence is cut, not its first words", ArabicAutoWrap.CutLeft("ddd cc bb a", s => s.Length, 7f) == "…bb a" && ArabicAutoWrap.CutLeft("bb a", s => s.Length, 7f) == "bb a");
        var was = Loc.Current; var dialect = Loc.DialectChoice;
        Loc.SetDialect(ArabicDialect.Egyptian); string eg = Loc.Raw("No feed"), egPair = Loc.Pick("Cucumber", "حظيرة نظيفة") ; string egStory = Loc.Raw("STORY_BODY");
        Loc.SetDialect(ArabicDialect.Saudi); string sa = Loc.Raw("No feed"), saStory = Loc.Raw("STORY_BODY");
        T.Check("Dialect: Egyptian and Saudi chosen by hand", eg == "مفيش علف" && sa == "ما فيه علف" && egStory.Contains("الصوب") && saStory.Contains("الحلال") && egPair == "حظيرة نظيفة", U(eg) + " / " + U(sa) + " / " + U(egStory.Substring(0, 12)) + " / " + U(saStory.Substring(0, 12)));
        Loc.SetDialect(ArabicDialect.FollowMap);
        T.Check("Dialect: follows the map", Loc.Egyptian == Regions.IsEgypt && Loc.Raw("No feed") == (Regions.IsEgypt ? eg : sa) && Loc.Voice == (Regions.IsEgypt ? 2 : 1));
        var names = new List<string>();
        for (int i = 0; i < 4; i++) { names.Add(Loc.ChoiceName); Loc.Cycle(1); }
        T.Check("Settings: four choices one after the other and back", names.Distinct().Count() == 4 && names.Contains("English") && Loc.ChoiceName == names[0], string.Join(" ", names));
        T.Check("English is untouched", ((Func<bool>)(() => { Loc.SetLanguage(Language.English); return Loc.Raw("No feed") == "No feed" && Loc.Pick("a", "ب", "ج") == "a" && Loc.Voice == 0; }))());
        SaveData.DeleteKey("mazraa.language"); Loc.LoadSaved();
        T.Check("First start is Arabic", Loc.IsArabic);
        Loc.SetDialect(dialect); Loc.SetLanguage(was);
    }

    static void Farm(string region)
    {
        Program.RebuildWorld(() => { SaveData.SetInt("mazraa.language", 1); Dlc.Provider = id => true; SaveData.SetString((string)typeof(Regions).GetField("Key", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public).GetValue(null), region); });
        FakeEngine.Run(3f);
        for (int i = 0; i < 400 && LoadingScreen.Visible; i++) FakeEngine.Tick(0.1f);
        var intro = UnityEngine.Object.FindAnyObjectByType<StoryIntro>();
        if (intro != null) typeof(StoryIntro).GetMethod("Close", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(intro, null);
        EconomyManager.Instance.AddMoney(5000); EconomyManager.Instance.AddGood("tomato", 40f);
    }

    public static void Run()
    {
        Farm("nile_delta");
        Console.WriteLine("Arabic: every page on the Delta");
        T.Check("The Delta speaks Egyptian by itself", Regions.IsEgypt && Loc.Voice == 2 && Loc.Raw("SAR") == "جنيه");
        FakeEngine.Run(0.5f); Pages();
        Farm("najd");
        int e0 = FakeEngine.Errors.Count;
        Console.WriteLine("Arabic: rules");
        Rules();
        Console.WriteLine("Arabic: every page in both dialects");
        foreach (var d in new[] { ArabicDialect.Saudi, ArabicDialect.Egyptian }) { Loc.SetDialect(d); FakeEngine.Run(0.5f); Pages(); }
        LabelCost();
        if (Environment.GetEnvironmentVariable("MAZRAA_DUMP") != null) System.IO.File.WriteAllLines(Environment.GetEnvironmentVariable("MAZRAA_DUMP"), left);
        T.Check("No English left on any page (" + seen + " texts)", seen > 500 && left.Count == 0, left.Count + ": " + string.Join(" | ", left.Take(12)));
        T.Check("Every key asked for on the pages is in the table", Loc.Missing.Count == 0, string.Join(" | ", Loc.Missing.Take(40)));
        T.Check("Arabic: no errors", FakeEngine.Errors.Count == e0, string.Join(" | ", FakeEngine.Errors.Skip(e0).Take(3)));
        Loc.SetDialect(ArabicDialect.FollowMap); Loc.SetLanguage(Language.English);
    }
}
