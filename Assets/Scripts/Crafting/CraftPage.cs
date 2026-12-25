using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Everything a crafting screen shows, as plain data (names already in the player's language, unshaped: put them through
/// Loc.Display). The HUD draws it; CraftPanel is the simple built-in screen until then. To replace it set Opener:
/// CraftPage.Opener = station => { ...open your page...; return true; }. Redraw when CraftPage.Version changes.
/// Every button calls CraftPage.Do..., which works alone, as host and as guest.
/// </summary>
public static class CraftPage
{
    public class Input { public string id, name; public int have, need; public bool ok; }
    public class Entry
    {
        public string id, output, name, station, stationName, block, unlockText;   // block = why not now ("" = go), already translated
        public int makes, have, max; public float seconds; public bool known, can;
        public readonly List<Input> inputs = new List<Input>();
    }
    public class JobView { public string station, name; public int count; public float progress, secondsLeft; }
    public class ItemView { public string id, name, kind, source, buff; public int count, price; public bool canSell, canUse; public float energy, hydration, cool; }
    public class ToolView { public string id, name, tool, cost; public int tier; public float edge; public bool owned, canSharpen; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Opener = null; }

    /// <summary>Set by the HUD to open its own page; gets the station id ("" = by hand).</summary>
    public static Func<string, bool> Opener;
    public static bool IsOpen => Crafting.Instance != null && Crafting.Instance.Panel != null && Crafting.Instance.Panel.IsOpen;
    public static int Version => CraftStore.Version * 31 + (Crafting.Instance != null ? Crafting.Instance.Jobs.Count : 0);

    public static void Open(string station)
    {
        if (Opener != null && Opener(station)) return;
        if (Crafting.Instance != null && Crafting.Instance.Panel != null) Crafting.Instance.Panel.Open(station);
    }

    private static Vector3 At { get { var p = CozyFx.Player; return p != null ? p.position : CozyFx.FarmStart; } }
    public static string StationName(string id) { var s = CraftData.Station(id); return s != null ? CraftData.Pick(s.nameEn, s.nameAr, s.nameEg) : Loc.Raw("By hand"); }

    /// <summary>Recipes of a station ("" or "hand" = by hand, null = all). Known ones first; unknown ones say how to learn them.</summary>
    public static List<Entry> Recipes(string station)
    {
        var list = new List<Entry>(); var c = Crafting.Instance;
        if (c == null) return list;
        if (station == "") station = "hand";
        foreach (var r in CraftData.Recipes)
        {
            if ((station != null && r.station != station) || !Regions.Allows(r.regions)) continue;
            var e = new Entry { id = r.id, output = r.output, name = CraftData.Name(r.output), station = r.station, stationName = StationName(r.station), makes = r.amount, have = CraftStore.Have(r.output), seconds = r.seconds * WorldClock.DayScale, known = c.Known(r) };
            e.max = 20;
            foreach (var i in r.inputs)
            {
                int have = CraftStore.Have(i), need = Mathf.CeilToInt(i.n);
                e.inputs.Add(new Input { id = Crafting.BestOf(i), name = CraftData.Name(Crafting.BestOf(i)), have = have, need = need, ok = have >= need });
                e.max = Mathf.Min(e.max, Mathf.FloorToInt(have / Mathf.Max(0.01f, i.n)));
            }
            var t = CraftData.Item(r.output);
            if (t != null && t.IsTool) e.max = Mathf.Min(1, e.max);
            string why = c.Block(r, 1, At);
            e.can = why == null; e.block = why == null ? "" : Loc.Raw(why);
            e.unlockText = e.known ? "" : UnlockText(r.unlock);
            list.Add(e);
        }
        var order = new Dictionary<Entry, int>(); for (int i = 0; i < list.Count; i++) order[list[i]] = i;
        list.Sort((a, b) => a.known != b.known ? (a.known ? -1 : 1) : order[a].CompareTo(order[b]));
        return list;
    }

    /// <summary>"Gather Clay: 2 / 4".</summary>
    public static string UnlockText(CraftUnlock u) => u == null ? "" : Loc.Raw(u.type == "gather" ? "Gather" : "Make") + " " + CraftData.Name(u.id.Split('|')[0]) + ": " + Mathf.Min(u.count, CraftStore.Done(u.type, u.id)) + " / " + u.count;

    public static List<JobView> Jobs()
    {
        var list = new List<JobView>();
        if (Crafting.Instance != null) foreach (var j in Crafting.Instance.Jobs)
        {
            double left = Math.Max(0.0, j.finish - Crafting.Now); var r = CraftData.Recipe(j.recipe);
            list.Add(new JobView { station = j.station, name = CraftData.Name(r.output), count = j.n * r.amount, progress = j.length > 0.0 ? Mathf.Clamp01(1f - (float)(left / j.length)) : 1f, secondsLeft = (float)(left * 1440.0) * WorldClock.DayScale });
        }
        return list;
    }

    /// <summary>What is in the shed. kind null = all but tools ("raw", "block", "part", "craft", "pantry", "food").</summary>
    public static List<ItemView> Items(string kind)
    {
        var list = new List<ItemView>();
        foreach (var i in CraftData.Items)
        {
            int n = CraftStore.Have(i.id);
            if (n <= 0 || i.IsTool || (kind != null && i.kind != kind)) continue;
            var b = CraftData.Buff(i.buff);
            list.Add(new ItemView { id = i.id, name = CraftData.Name(i.id), kind = i.kind, count = n, price = i.price, source = CraftData.Pick(i.sourceEn, i.sourceAr, ""), canSell = !string.IsNullOrEmpty(i.good), canUse = i.IsFood || i.id == "water", energy = i.energy, hydration = i.id == "water" ? 0.5f : i.hydration, cool = i.cool, buff = b != null ? (Loc.IsArabic ? b.nameAr : b.nameEn) : "" });
        }
        return list;
    }

    public static List<ToolView> Tools()
    {
        var list = new List<ToolView>();
        foreach (var i in CraftData.Items)
            if (i.IsTool && CraftStore.Owns(i.id)) list.Add(new ToolView { id = i.id, name = CraftData.Name(i.id), tool = i.tool, tier = i.tier, owned = true, edge = i.uses > 0 ? CraftStore.UsesLeft(i.id) / i.uses : 1f, canSharpen = i.tool != "rod" && CraftStore.UsesLeft(i.id) < i.uses, cost = Crafting.CostText(Crafting.SharpenCost(i), 1) });
        return list;
    }

    public static bool WaterNear => Crafting.WaterAt(At) && CraftStore.BestTool("bucket") != null;

    public static bool DoCraft(string recipe, int n) => CraftNet.Do("craft.start", recipe, CraftNet.I(n));
    public static bool DoCancel(string station) => CraftNet.Do("craft.cancel", station);
    public static bool DoSell(string id, int n) => CraftNet.Do("craft.sell", id, CraftNet.I(n));
    public static bool DoSharpen(string tool) => CraftNet.Do("craft.sharpen", tool);
    public static bool DoWater() => CraftNet.Do("craft.water");
    public static bool DoUse(string id) => PlayerNeeds.Instance != null && PlayerNeeds.Instance.Consume(id);
}

/// <summary>The simple built-in crafting screen on the game's own menu list: mouse, touch, keys and pad (LB / RB or the first row change the tab).</summary>
public class CraftPanel
{
    private static readonly string[] Tabs = { "Make", "Shed", "Tools" };
    public bool IsOpen { get; private set; }
    public MenuList List { get; private set; }
    public int Tab { get; private set; }
    private readonly Transform host; private Canvas canvas;
    private string station = "hand"; private int openedFrame, version, times = 1; private float refresh;

    public CraftPanel(Transform host) { this.host = host; }

    public void Open(string stationId)
    {
        if (IsOpen) return;
        if (canvas == null)
        {
            canvas = MenuKit.Canvas("Crafting page", host, 62);
            MenuKit.Backdrop(canvas.transform, 0.35f);
            List = new MenuList(canvas.transform, 860f);
        }
        station = string.IsNullOrEmpty(stationId) ? "hand" : stationId;
        UiSounds.Play("ui_open");
        IsOpen = true; openedFrame = Time.frameCount; Tab = 0; times = 1;
        canvas.gameObject.SetActive(true);
        if (UIManager.Instance != null) UIManager.Instance.SetExternalPanel(true);
        Fill(0);
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        UiSounds.Play("ui_back");
        if (canvas != null) canvas.gameObject.SetActive(false);
        if (UIManager.Instance != null) UIManager.Instance.SetExternalPanel(false);
    }

    public void SetTab(int t) { Tab = (t % Tabs.Length + Tabs.Length) % Tabs.Length; Fill(0); }

    public void Tick()
    {
        if (!IsOpen || Time.frameCount == openedFrame) return;
        if (Vehicle.Current != null) { Close(); return; }   // got into a vehicle (a friend's, the switch key): the page never stays over the wheel
        if (MenuNav.BackOrTab()) { Close(); return; }
        if (MenuNav.PageNext()) { SetTab(Tab + 1); return; }
        if (MenuNav.PagePrev()) { SetTab(Tab - 1); return; }
        if (List.HandleInput()) { if (IsOpen && version != CraftPage.Version) Fill(List.Selected); return; }
        refresh -= Time.unscaledDeltaTime;
        if (version != CraftPage.Version) Fill(List.Selected);
        else if (refresh <= 0f) { refresh = 0.5f; List.Refresh(); }
    }

    private void Fill(int select)
    {
        version = CraftPage.Version; refresh = 0.5f;
        var rows = new List<MenuRow> { MenuRow.Setting(() => Loc.T("Page"), () => Loc.T(Tabs[Tab]), d => SetTab(Tab + d)) };
        if (Tab == 0)
        {
            rows.Add(MenuRow.Setting(() => Loc.T("How many"), () => "×" + times, d => times = times == 1 ? (d > 0 ? 5 : 20) : times == 5 ? (d > 0 ? 20 : 1) : d > 0 ? 1 : 5));
            if (CraftPage.WaterNear) rows.Add(MenuRow.Button(() => Loc.Display(Loc.Raw("Fill the bucket") + "  (" + CraftStore.Have("water") + ")"), () => CraftPage.DoWater()));
            foreach (var e in CraftPage.Recipes(station))
            {
                var x = e;
                if (!x.known) { rows.Add(new MenuRow { label = () => Loc.Display(x.name + "\n" + x.unlockText), enabled = () => false }); continue; }
                rows.Add(new MenuRow { label = () => Loc.Display(x.name + (x.makes > 1 ? " ×" + x.makes : "") + "\n" + InputText(x)), value = () => Loc.Display(Loc.Raw("have") + " " + CraftStore.Have(x.output)), confirm = () => CraftPage.DoCraft(x.id, Mathf.Clamp(times, 1, Mathf.Max(1, x.max))) });
            }
        }
        else if (Tab == 1)
        {
            foreach (var i in CraftPage.Items(null))
            {
                var x = i;
                Action go = null; string what = "";
                if (x.canUse) { go = () => CraftPage.DoUse(x.id); what = Loc.Raw(x.id == "water" || x.hydration > x.energy ? "Drink" : "Eat"); }
                else if (x.canSell) { go = () => CraftPage.DoSell(x.id, 1); what = Loc.Raw("To the market store"); }
                rows.Add(new MenuRow { label = () => Loc.Display(x.name + " ×" + CraftStore.Have(x.id)), value = () => Loc.Display(what), confirm = go, enabled = () => go != null });
            }
        }
        else foreach (var t in CraftPage.Tools())
        {
            var x = t;
            rows.Add(new MenuRow { label = () => Loc.Display(x.name + "\n" + (x.canSharpen ? Loc.Raw("Sharpen") + ": " + x.cost : "")), value = () => Mathf.RoundToInt(x.edge * 100f) + "%", confirm = () => CraftPage.DoSharpen(x.id), enabled = () => x.canSharpen });
        }
        List.Show(() => Loc.Display(CraftPage.StationName(station)), rows, Footer, Mathf.Min(select, rows.Count - 1));
    }

    private static string InputText(CraftPage.Entry e)
    {
        var parts = new List<string>();
        foreach (var i in e.inputs) parts.Add(i.need + " " + i.name + " (" + i.have + ")");
        return string.Join(Loc.IsArabic ? "، " : ", ", parts.ToArray());
    }

    private string Footer()
    {
        var jobs = CraftPage.Jobs();
        string s = jobs.Count > 0 ? Loc.Raw("Making") + ": " + jobs[0].name + " ×" + jobs[0].count + " (" + Mathf.CeilToInt(jobs[0].secondsLeft) + " s)" + (jobs.Count > 1 ? " +" + (jobs.Count - 1) : "") + "   " : "";
        return Loc.Display(s + Loc.Raw("[Esc] Close"));
    }
}
