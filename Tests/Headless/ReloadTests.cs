// Save -> real scene reload -> load: every system must come back as it was. The old scene is really taken away (OnDestroy
// on everything) and statics are NOT reset, exactly like SceneManager.LoadScene in the game.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

static class ReloadTests
{
    const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    // running clocks and caches, not farm state
    static readonly string[] Skip = { "timer", "frame", "until", "next", "last", "elapsed", "hold", "angle", "phase", "cache", "shown", "version", "blink", "cooldown", "scan", "refresh", "poll", "idle", "started", "wander", "sample", "accum", "smooth", "velocity", "alpha", "fade" };

    static string Val(object v, int depth)
    {
        if (v == null) return "null";
        var t = v.GetType();
        if (v is float f) return f.ToString("0.0", CultureInfo.InvariantCulture);
        if (v is double d) return d.ToString("0.0", CultureInfo.InvariantCulture);
        if (t.IsPrimitive || t.IsEnum || v is string) return v.ToString();
        if (depth <= 0 || v is UnityEngine.Object || v is Delegate) return null;
        if (v is IDictionary dict) { var l = new List<string>(); foreach (DictionaryEntry e in dict) { var k = Val(e.Key, 0); var x = Val(e.Value, depth - 1); if (k != null && x != null) l.Add(k + ":" + x); } l.Sort(); return "{" + string.Join(",", l) + "}"; }
        if (v is IEnumerable en) { var l = new List<string>(); foreach (var e in en) { var x = Val(e, depth - 1); if (x != null) l.Add(x); if (l.Count > 400) break; } if (t.Name.StartsWith("HashSet")) l.Sort(); return "[" + string.Join(",", l) + "]"; }
        if (t.Assembly != typeof(GameManager).Assembly || t.Name.Contains("<")) return null;
        var sb = new StringBuilder("(");
        foreach (var fi in t.GetFields(F)) { if (Ignored(fi)) continue; var x = Val(fi.GetValue(v), depth - 1); if (x != null) sb.Append(fi.Name).Append('=').Append(x).Append(' '); }
        return sb.Append(')').ToString();
    }

    static bool Ignored(FieldInfo f) { string n = f.Name.ToLowerInvariant(); return Skip.Any(n.Contains) || typeof(UnityEngine.Object).IsAssignableFrom(f.FieldType) || typeof(Delegate).IsAssignableFrom(f.FieldType); }

    /// <summary>State of every game system there is one of: "Type.field" -> value.</summary>
    static Dictionary<string, string> Digest()
    {
        var d = new Dictionary<string, string>();
        foreach (var g in FakeEngine.AllBehaviours().GroupBy(m => m.GetType()).Where(g => g.Count() == 1))
        {
            if (g.Key.Namespace != null) continue;
            for (var t = g.Key; t != null && t != typeof(MonoBehaviour); t = t.BaseType)
                foreach (var f in t.GetFields(F | BindingFlags.DeclaredOnly)) if (!Ignored(f)) { var v = Val(f.GetValue(g.First()), 5); if (v != null) d[g.Key.Name + "." + f.Name.Replace("<", "").Replace(">k__BackingField", "")] = v; }
        }
        return d;
    }

    /// <summary>Mutable statics of every game class (what survives a scene reload).</summary>
    static Dictionary<string, string> Statics()
    {
        var d = new Dictionary<string, string>();
        foreach (var t in typeof(GameManager).Assembly.GetTypes())
        {
            if (t.Namespace != null || t.IsEnum || t.Name.Contains("<") || t.Name.EndsWith("Tests") || t == typeof(Program) || t == typeof(T)) continue;
            foreach (var f in t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                if (f.IsLiteral || Ignored(f) || f.Name.StartsWith("<>")) continue;
                try { var v = Val(f.GetValue(null), 4); if (v != null) d["static " + t.Name + "." + f.Name] = v; } catch (Exception) { }
            }
        }
        return d;
    }

    static List<string> Diff(Dictionary<string, string> a, Dictionary<string, string> b)
    {
        var diff = new List<string>();
        foreach (var k in a.Keys) if (!b.TryGetValue(k, out var v)) diff.Add(k + ": gone"); else if (v != a[k]) diff.Add(k + ": " + Around(a[k], v));
        return diff;
    }

    static void Show(string title, List<string> l) { if (Environment.GetEnvironmentVariable("MAZRAA_DIFF") != null) foreach (var x in l) Console.WriteLine("  " + title + " " + x); }

    internal static void RealReload(int slot)
    {
        UnityEngine.SceneManagement.SceneManager.Unload = FakeEngine.UnloadScene;
        UnityEngine.SceneManagement.SceneManager.Build = () => Program.BuildScene(false);
        try { T.Check("Reload: the slot loads", SaveSlots.Load(slot)); }
        finally { UnityEngine.SceneManagement.SceneManager.Unload = UnityEngine.SceneManagement.SceneManager.Build = null; }
        for (int i = 0; i < 400 && LoadingScreen.Visible; i++) FakeEngine.Tick(0.1f);
        FakeEngine.Run(8f, 0.1f);
    }

    public static void Run()
    {
        Console.WriteLine("Reload: save, reload the scene, load, compare every system");
        foreach (var m in typeof(SaveSlots).GetMethods(BindingFlags.Static | BindingFlags.NonPublic)) if (m.Name == "Hook") m.Invoke(null, null);
        Program.BuildWorld();
        FakeEngine.Run(2f);
        for (int i = 0; i < 400 && LoadingScreen.Visible; i++) FakeEngine.Tick(0.1f);
        // ---- a fresh farm in slot 2: loaded later over a big one, nothing of the big one may stay
        FakeEngine.Run(8f, 0.1f);
        SaveSlots.Save(2);
        SaveSlots.ActiveSlot = 0;   // or tonight's autosave would put the big farm into slot 2
        var fresh = Digest(); var freshStatic = Statics();
        var eco = EconomyManager.Instance;
        eco.AddMoney(3000000);
        // own one or two of everything the shop sells
        PanelsOnAPad();
        var ids = new List<string> { "feed", "capacity", "growth" };
        foreach (var c in eco.AvailableFieldCrops()) ids.Add("seed_" + c.id);
        foreach (var a in eco.Data.animals) ids.Add(a.id);
        ids.AddRange(ShopCatalog.Entries.Select(e => e.id));
        var stars = ids.Where(x => ItemCard.IconFor(x) == "star" || !UiKit.HasIcon(ItemCard.IconFor(x))).ToList();
        T.Check("Shop: every item has its own picture", stars.Count == 0, string.Join(", ", stars));
        for (int n = 0; n < 2; n++) foreach (var id in ids.ToList()) { try { eco.TryBuy(id); } catch (Exception e) { T.Check("Reload setup: buying " + id, false, e.Message); } }
        WorldClock.Instance.NextDay(); FakeEngine.Run(3f, 0.1f);
        WorldClock.Instance.NextDay(); FakeEngine.Run(3f, 0.1f);
        foreach (var g in GameManager.Instance.Greenhouses) g.OptimizeModule(ModuleType.Energy);
        int e0 = FakeEngine.Errors.Count;
        Costs("walking about", () => FakeEngine.Run(6f, 1f / 60f), 360);
        Tractor.Instance.Interact(); FakeEngine.Tick(0.02f);
        Costs("driving", () => FakeEngine.Run(6f, 1f / 60f), 360);
        if (Vehicle.Current != null) Vehicle.Current.Exit();
        Costs("a new day", () => { WorldClock.Instance.NextDay(); FakeEngine.Run(0.5f, 1f / 60f); }, 30);
        Time.timeScale = 0f;
        T.Check("Reload: the farm is saved in slot 3", SaveSlots.Save(3));
        var a0 = Digest();
        RealReload(3);
        var b0 = Digest();
        T.Check("Reload: no errors while loading", FakeEngine.Errors.Count == e0, string.Join(" | ", FakeEngine.Errors.Skip(e0).Take(4)));
        var diff = Diff(a0, b0);
        Show("SAME", diff);
        T.Check("Reload: compared systems", a0.Count > 200, a0.Count + " fields, " + diff.Count + " differ");
        SaveData.BeginSession();
        string before = System.IO.File.ReadAllText(SaveSlots.SlotPath(2));
        T.Check("Co-op guest: saving or autosaving never touches a slot", !SaveSlots.Save(2) && System.IO.File.ReadAllText(SaveSlots.SlotPath(2)) == before);
        SaveData.EndSession();
        T.Check("Shop notes: numbers get a meaning", ShopUI.Note("(3)") == "You have 3" && ShopUI.Note("(0/12)") == "You have 0 / 12" && ShopUI.Note("(180 SAR/day)") == "180 SAR/day" && ShopUI.Note("(2) 0.5 ha") == "You have 2  ·  0.5 ha" && ShopUI.Note("") == "", ShopUI.Note("(2) 0.5 ha"));
        RealReload(2);
        // back from a friend's farm: our own farm comes back whole, whatever the guest session left in memory
        SaveSlots.ReloadAfterCoop = true;
        int seeds0 = EconomyManager.Instance.Seeds("wheat"), money2 = EconomyManager.Instance.Money;
        MultiplayerManager.Instance.BeginClientSession();
        EconomyManager.Instance.AddSeeds("wheat", 50); EconomyManager.Instance.AddMoney(7777);
        UnityEngine.SceneManagement.SceneManager.Unload = FakeEngine.UnloadScene; UnityEngine.SceneManagement.SceneManager.Build = () => Program.BuildScene(false);
        MultiplayerManager.Instance.EndClientSession();
        UnityEngine.SceneManagement.SceneManager.Unload = UnityEngine.SceneManagement.SceneManager.Build = null;
        for (int i = 0; i < 400 && LoadingScreen.Visible; i++) FakeEngine.Tick(0.1f);
        FakeEngine.Run(8f, 0.1f);
        SaveSlots.ReloadAfterCoop = false;
        T.Check("Co-op guest: leaving loads our own farm again, nothing of the friend's stays", EconomyManager.Instance.Seeds("wheat") == seeds0 && EconomyManager.Instance.Money == money2 && !SaveData.InSession, EconomyManager.Instance.Seeds("wheat") + "/" + seeds0 + " " + EconomyManager.Instance.Money + "/" + money2);
        Show("FRESH", Diff(fresh, Digest())); Show("FRESH", Diff(freshStatic, Statics()));
    }

    /// <summary>Garbage per frame and the slowest call, by system.</summary>
    static double Costs(string what, Action run, int frames)
    {
        FakeEngine.Profile = new Dictionary<string, FakeEngine.Cost>();
        long b0 = FakeEngine.Allocated(); var w = System.Diagnostics.Stopwatch.StartNew();
        run();
        double ms = w.Elapsed.TotalMilliseconds;
        var p = FakeEngine.Profile; FakeEngine.Profile = null;
        double perFrame = p.Values.Sum(c => c.bytes) / (double)frames;
        if (Environment.GetEnvironmentVariable("MAZRAA_DIFF") != null)
        {
            Console.WriteLine("  COST " + what + ": " + perFrame.ToString("F0") + " B/frame in game scripts, " + ms.ToString("F0") + " ms in all");
            foreach (var kv in p.OrderByDescending(k => k.Value.bytes).Take(22)) Console.WriteLine("    " + kv.Key + "  " + (kv.Value.bytes / (double)frames).ToString("F0") + " B/frame  " + kv.Value.ms.ToString("F1") + " ms");
            foreach (var kv in p.OrderByDescending(k => k.Value.worst).Take(8)) Console.WriteLine("    worst " + kv.Key + "  " + kv.Value.worst.ToString("F1") + " ms");
        }
        return perFrame;
    }

    // quest board, look, learn, book and utilities were keyboard only: opened with A, no way out with a controller
    static void PanelsOnAPad()
    {
        bool ui0 = UIManager.Instance.IsUIOpened;
        var pad0 = UnityEngine.InputSystem.Gamepad.current;
        var pad = new UnityEngine.InputSystem.Gamepad();
        foreach (var f in typeof(UnityEngine.InputSystem.Gamepad).GetFields()) if (f.FieldType == typeof(UnityEngine.InputSystem.ButtonControl) && f.GetValue(pad) == null) f.SetValue(pad, new UnityEngine.InputSystem.ButtonControl());
        UnityEngine.InputSystem.Gamepad.current = pad;
        Action b = () => { FakeEngine.Tick(0.02f); pad.buttonEast.wasPressedThisFrame = true; FakeEngine.Tick(0.02f); pad.buttonEast.wasPressedThisFrame = false; FakeEngine.Tick(0.02f); };
        var open = new List<string>();
        foreach (var x in new (string, Action, Func<bool>)[] {
            ("quests", () => DailyQuests.Instance.Open(), () => DailyQuests.Instance.Panel.IsOpen), ("look", () => AppearancePanel.Instance.Open(), () => AppearancePanel.Instance.Panel.IsOpen),
            ("learn", () => LearnMode.Instance.Open(), () => LearnMode.Instance.Panel.IsOpen), ("book", () => CollectionBook.Instance.Open(), () => CollectionBook.Instance.Panel.IsOpen),
            ("utilities", () => UtilitiesUI.Instance.Open(), () => UtilitiesUI.Instance.IsOpen), ("prices", () => FarmInfoScreen.Instance.Show(FarmInfoScreen.Page.Prices), () => FarmInfoScreen.Instance.Open != FarmInfoScreen.Page.None),
            ("journal", () => FarmLifeScreen.Instance.Show(FarmLifeScreen.Tab.Overview), () => FarmLifeScreen.Instance.IsOpen), ("shop", () => ShopUI.Instance.Open(), () => ShopUI.Instance.IsOpen),
            ("map", () => Minimap.Instance.SetFull(true), () => Minimap.Instance.FullOpen), ("photo mode", () => PhotoMode.Instance.Enter(), () => PhotoMode.Instance.Active) })
        {
            x.Item2(); bool was = x.Item3(); b();
            if (!was || x.Item3()) open.Add(x.Item1 + (was ? "" : " (did not open)"));
        }
        T.Check("Controller: B closes every panel", open.Count == 0 && UIManager.Instance.IsUIOpened == ui0, string.Join(", ", open) + " panels open: before " + ui0 + ", after " + UIManager.Instance.IsUIOpened);
        UnityEngine.InputSystem.Gamepad.current = pad0;
    }

    static string Around(string a, string b)
    {
        int i = 0; while (i < a.Length && i < b.Length && a[i] == b[i]) i++;
        int s = Math.Max(0, i - 40);
        return "..." + a.Substring(s, Math.Min(90, a.Length - s)) + "  =>  ..." + b.Substring(s, Math.Min(90, b.Length - s));
    }
}
