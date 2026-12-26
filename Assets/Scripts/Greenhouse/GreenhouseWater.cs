using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The water of one greenhouse: keeps its WaterSim on the farm's clock, does what the player asks (Do: the same call from the
/// panel, from the taps and tank you walk up to, and from a co-op guest) and saves it. GreenhouseWaterView shows it.
/// Saved as "mazraa.gh.&lt;name&gt;.water". A save from before this system: a tuned house gets the timer kit, running, so it needs
/// no more work than it did; an untuned one starts dry.
/// </summary>
public class GreenhouseWater : MonoBehaviour
{
    public static readonly List<GreenhouseWater> All = new List<GreenhouseWater>();
    public const string Action = "greenhouse.water";
    public WaterSim Sim { get; private set; }
    public GreenhouseManager House { get; private set; }
    /// <summary>Something was turned, filled, bought (panel and view draw again).</summary>
    public event System.Action Changed;

    private float last = -1f, timer, saveTimer; private bool alive; private string saved;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { All.Clear(); }

    private string Key => "mazraa.gh." + name + ".water";
    private const string GuideKey = "mazraa.gh.waterGuide";
    /// <summary>The short first-use guide of the panel is behind the player.</summary>
    public static bool GuideDone { get => SaveData.GetInt(GuideKey, 0) == 1; set { SaveData.SetInt(GuideKey, value ? 1 : 0); SaveData.Save(); } }

    public static int TimerPrice => Prices.Cost(900);
    public static int SensorPrice => Prices.Cost(2600);
    public static int MistPrice => Prices.Cost(1600);
    public static int FeedPrice => Prices.Cost(45);
    public static float Room(WaterSim s) => Mathf.Max(0f, WaterSim.TankM3 - s.tank);
    public int TruckPrice => Mathf.CeilToInt(Room(Sim) * UtilityModel.TankerPrice);

    public void Setup(GreenhouseManager g, int beds)
    {
        House = g; Sim = new WaterSim(beds); if (!All.Contains(this)) All.Add(this);
        NetActions.Register(Action, NetPermission.Helper, ForGuest);
    }

    private void OnDestroy() { All.Remove(this); }

    // ------------------------------------------------------------------ save

    /// <summary>tuned: the house works from the start. was: the save knows this house from before (keep it running by itself).</summary>
    public void Restore(bool healthy, bool tuned)
    {
        string t = SaveData.GetString(Key, "");
        if (!Sim.Read(t))
        {
            bool before = tuned || HasCrop();
            Fresh(healthy || tuned);
            if ((healthy || tuned) && before) { Sim.kit = WaterKit.Timer; Sim.mode = WaterMode.Timer; Sim.tank = WaterSim.TankM3; }
            Store();
        }
        saved = Sim.Write(); alive = Sim.AllAlive; last = -1f;
    }

    private bool HasCrop() { foreach (var b in House.Cropbeds) if (b != null && SaveData.HasKey("mazraa.bed." + b.ProfileKey)) return true; return false; }

    private void Fresh(bool healthy)
    {
        Sim = new WaterSim(House.Cropbeds.Count);
        if (healthy) { Sim.Ready(); Sim.tank = 3f; }
    }
    public void NewFarm(bool healthy) { Fresh(healthy); GuideDone = false; Store(); alive = Sim.AllAlive; Changed?.Invoke(); }
    public void Store() { saved = Sim.Write(); SaveData.SetString(Key, saved); }

    // ------------------------------------------------------------------ the clock

    private static float Now()
    {
        var c = WorldClock.Instance; return c != null ? (c.Day - 1 + c.DayProgress) * 24f : -1f;
    }

    public static WaterWorld World()
    {
        var c = WorldClock.Instance; var w = new WaterWorld { hour = 12f, dry = 1f, powerRatio = 1f, well = true };
        if (c != null)
        {
            w.hour = (6f + c.DayProgress * 24f) % 24f;
            w.dry = UtilityModel.WaterSeason(c.Season) * (c.Weather == Weather.Heatwave ? 1.3f : c.Weather == Weather.Rain ? 0.75f : c.Weather == Weather.Cloudy ? 0.9f : 1f);
        }
        var g = UtilityGrid.Instance; if (g != null) { w.powerRatio = UtilityHooks.PowerRatio; w.diesel = g.Model.DieselL; }
        bool banned = FarmModifiers.IrrigationBanned; bool any = false; w.well = false;
        foreach (var x in FindObjectsByType<WellController>(FindObjectsSortMode.None)) { any = true; if (x.IsRunning) w.well = true; }
        if (!any) w.well = true; w.well &= !banned && UtilityHooks.WaterRatio > 0.3f; w.canal = HasCanal && IrrigationSystem.CanalOpen();
        return w;
    }
    public static bool HasCanal => FcData.CurrentRegion != null && FcData.CurrentRegion.canal;

    private void Update()
    {
        if (Sim == null || House == null) return;
        timer += Time.deltaTime; if (timer < 0.25f) return; float real = timer; timer = 0f;
        float now = Now(), hours = now < 0f ? real / 60f : last < 0f ? 0f : now - last; last = now;
        if (hours < 0f || hours > 72f) hours = 0f;   // another save or day set by hand
        if (hours > 0f) Advance(hours, World());
        saveTimer -= real; if (saveTimer <= 0f) { saveTimer = 5f; if (!NetSession.IsClient && Sim.Write() != saved) Store(); }
    }

    /// <summary>Let some game hours pass (Update, tests).</summary>
    public void Advance(float hours, WaterWorld w)
    {
        Sim.Step(hours, w);
        if (!NetSession.IsClient)
        {
            var g = UtilityGrid.Instance; if (g != null && Sim.DieselL > 0f) g.Model.DieselL = Mathf.Max(0f, g.Model.DieselL - Sim.DieselL);
            UtilityHooks.GreenhouseWellM3 += Sim.WellM3; float kw = 0f; foreach (var x in All) if (x != null && x.Sim != null && x.Sim.Power == PumpPower.Grid) kw += x.Sim.KwNow; UtilityHooks.GreenhousePumpKw = kw;
        }
        Sim.DieselL = 0f; Sim.WellM3 = 0f;
        foreach (var n in Sim.News) Say(n.Key, n.Value); Sim.News.Clear();
        CheckBeds();
    }

    private void CheckBeds()
    {
        bool ok = true, moved = false; for (int i = 0; i < Sim.beds.Length; i++) { if (!Sim.beds[i].alive) ok = false; if (i < House.Cropbeds.Count && House.Cropbeds[i] != null && House.Cropbeds[i].Watered != Sim.beds[i].alive) moved = true; }
        if (!moved && ok == alive) return;
        bool first = ok && !alive; alive = ok; House.WaterChanged(first);
    }

    public int IndexOf(Cropbed bed) { for (int i = 0; i < House.Cropbeds.Count; i++) if (House.Cropbeds[i] == bed) return i; return -1; }
    public string BedName(int i) { var b = i >= 0 && i < House.Cropbeds.Count ? House.Cropbeds[i] : null; return b != null && b.Crop != null ? Loc.CropName(b.Crop) : Loc.Raw("Bed") + " " + (i + 1); }

    private float quiet;
    private void Say(WaterNews n, int bed)
    {
        var ui = UIManager.Instance; if (ui == null || !Near(n == WaterNews.TankEmpty || n == WaterNews.FilterDirty || n == WaterNews.NoPower || n == WaterNews.Drying ? 400f : 25f)) return;
        if (n == WaterNews.Drying) { if (Time.time < quiet) return; quiet = Time.time + 60f; }
        string s = n == WaterNews.BedReady ? string.Format(Loc.Raw("{0}: enough water, close the valve"), BedName(bed)) : n == WaterNews.TooWet ? string.Format(Loc.Raw("{0}: too much water!"), BedName(bed))
            : n == WaterNews.TankEmpty ? Loc.Raw("The greenhouse tank is empty") : n == WaterNews.TankFull ? Loc.Raw("The greenhouse tank is full") : n == WaterNews.FilterDirty ? Loc.Raw("The water filter is clogged, clean it")
            : n == WaterNews.NoPower ? Loc.Raw("The water pump has no power") : string.Format(Loc.Raw("{0} is drying out"), BedName(bed));
        ui.ShowAlertMessage(Loc.Display(s));
    }
    private bool Near(float r) { var p = CozyFx.Player; return p == null || (p.position - transform.position).sqrMagnitude < r * r; }

    // ------------------------------------------------------------------ what the player does

    /// <summary>One turn of a tap: null = done (or on its way to the host), else why not (an English key).</summary>
    public string Do(string what, int arg = 0)
    {
        if (NetSession.IsClient) { NetActions.Do(Action, name, what, arg.ToString()); return null; }
        string why = Act(what, arg); if (why == null) { Store(); Changed?.Invoke(); } return why;
    }

    private static string ForGuest(NetActor who, string[] a)
    {
        if (a == null || a.Length < 3) return "Not possible here";
        var w = All.Find(x => x != null && x.name == a[0]); if (w == null) return "Not possible here";
        if (!who.IsLocal && (who.Position - w.transform.position).sqrMagnitude > 30f * 30f) return "Too far away";
        string why = w.Act(a[1], NetText.PI(a[2])); if (why == null) { w.Store(); w.Changed?.Invoke(); } return why;
    }

    private string Act(string what, int n)
    {
        var s = Sim; var eco = EconomyManager.Instance; System.Func<int, bool> pay = sum => eco == null || eco.Spend(sum); const string poor = "Not enough money";
        switch (what)
        {
            case "source":
                if (n < 0 || n > 2 || n == 1 && !HasCanal) return "Not possible here"; s.source = (WaterSource)n; s.filling = s.truckLeft > 0f; return null;
            case "fill":
                if (s.filling && s.source != WaterSource.Truck) { s.filling = false; return null; }
                if (Room(s) < 0.05f) return "The greenhouse tank is full";
                if (s.source == WaterSource.Truck) { if (s.truckLeft > 0f) return null; float m3 = Room(s); if (!pay(TruckPrice)) return poor; s.truckLeft = m3; s.filling = true; return null; }
                if (!s.SourceReady(World())) return FarmModifiers.IrrigationBanned ? "Water restriction today" : s.source == WaterSource.Canal ? "The canal is closed today" : "Start the well first to get water";
                s.filling = true; return null;
            case "valve":
                if (n < 0 || n >= s.beds.Length) return "Not possible here";
                if (s.mode != WaterMode.Manual) s.mode = WaterMode.Manual;   // a hand on the tap takes over from the clock
                s.beds[n].open = !s.beds[n].open; s.beds[n].timer = 0f; return s.beds[n].open && s.tank < 0.02f && !s.filling ? OpenButDry(n) : null;
            case "all": bool open = !s.AnyOpen; s.mode = WaterMode.Manual; foreach (var b in s.beds) { b.open = open && b.moist < WaterSim.Target; b.timer = 0f; } return null;
            case "mode": if (n < 0 || n > (int)s.kit) return "Not possible here"; s.mode = (WaterMode)n; foreach (var b in s.beds) { b.open = false; b.timer = 0f; } return null;
            case "am": s.runAm = !s.runAm; return null;
            case "pm": s.runPm = !s.runPm; return null;
            case "clean": if (s.clog < 0.02f) return "The filter is clean"; s.clog = 0f; return null;
            case "feed": if (s.feed > 1.05f) return "The fertiliser tank is full"; if (!pay(FeedPrice)) return poor; s.feed += 1f; return null;
            case "mist":
                if (s.hasMist) { s.mistOn = !s.mistOn; return null; }
                if (!pay(MistPrice)) return poor; s.hasMist = s.mistOn = true; return null;
            case "kit":
                if (s.kit == WaterKit.Sensor) return "Not possible here"; if (!pay(s.kit == WaterKit.Drip ? TimerPrice : SensorPrice)) return poor;
                s.kit++; s.mode = (WaterMode)(int)s.kit; foreach (var b in s.beds) { b.open = false; b.timer = 0f; } GameEvents.RaiseCustom("greenhouseWaterKit", 1f); return null;
        }
        return "Not possible here";
    }
    private string OpenButDry(int n) { Sim.beds[n].open = false; return "The greenhouse tank is empty"; }

    /// <summary>One step of a hired greenhouse worker: closes full beds, washes the filter, fills the tank from the well, opens dry beds. True when something was done.</summary>
    public bool Tend()
    {
        var s = Sim; if (s.mode != WaterMode.Manual || NetSession.IsClient) { if (s.clog > 0.6f && !NetSession.IsClient) return Do("clean") == null; return false; }
        for (int i = 0; i < s.beds.Length; i++) if (s.beds[i].open && s.beds[i].moist >= WaterSim.Target) return Do("valve", i) == null;
        if (s.clog > 0.5f) return Do("clean") == null;
        if (s.tank < 1.5f && !s.filling && s.source != WaterSource.Truck && Do("fill") == null) return true;
        for (int i = 0; i < s.beds.Length; i++) if (!s.beds[i].open && s.beds[i].moist < 0.45f && s.tank > 0.3f) return Do("valve", i) == null;
        return false;
    }

    /// <summary>Training and robot: everything watered at once / everything broken.</summary>
    public void MakeReady() { Sim.Ready(); Store(); alive = Sim.AllAlive; Changed?.Invoke(); House.WaterChanged(false); }
    public void Fail() { Sim.Fail(); Store(); alive = false; Changed?.Invoke(); House.WaterChanged(false); }

    public string Capture() => Sim.Write();
    public void Apply(string text) { if (text == Sim.Write() || !Sim.Read(text)) return; Changed?.Invoke(); CheckBeds(); }
}
