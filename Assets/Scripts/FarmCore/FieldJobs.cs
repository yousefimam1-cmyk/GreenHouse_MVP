using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Field work for the neighbours: three offers every morning on the land around (parcels nobody bought yet). The neighbour gives
/// seed, fertiliser and a trailer for the crop; his own machine can be borrowed too (it stands at the edge of the field, for a
/// fifth of the pay). Paid by what is really done: from 95% the job counts, 98% and a day to spare earns a bonus, and every job
/// well done makes the next offers better. One job at a time; it is saved and waits as you left it.
/// </summary>
public static class FieldJobs
{
    public const int FieldId = 900;
    public const float MinDone = 0.95f, BorrowShare = 0.8f, TravelPay = 120f;
    private const string P = "mazraa.fc.job.";

    public class Job
    {
        public string parcel = "", crop = "", product = "";
        public FieldTool tool;
        public int pay, due;
        public float m2;
        public bool borrow, wasSold;
        public float kg;             // the neighbour's crop, into his trailer
    }

    public static Job Active { get; private set; }
    public static readonly List<Job> Offers = new List<Job>();
    public static int DoneCount { get; private set; }
    private static float timer;
    private static bool registered;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Active = null; Offers.Clear(); DoneCount = 0; timer = 0f; registered = false; }

    /// <summary>Pay per m2 for the work (SAR), before travel.</summary>
    public static float Rate(FieldTool t)
    {
        switch (t)
        {
            case FieldTool.Harvester: return 0.9f;
            case FieldTool.Plough: return 0.75f;
            case FieldTool.Seeder: return 0.65f;
            case FieldTool.Mower: case FieldTool.Baler: return 0.6f;
            case FieldTool.Cultivator: case FieldTool.Mulcher: return 0.5f;
            default: return 0.35f;      // 12 m wide: quick work
        }
    }

    // ------------------------------------------------------------------ offers

    private static readonly FieldTool[] tools = { FieldTool.Plough, FieldTool.Seeder, FieldTool.Harvester, FieldTool.Mower, FieldTool.Baler, FieldTool.Sprayer, FieldTool.Spreader };

    private static List<LandParcel> Land()
    {
        var list = new List<LandParcel>();
        var w = OpenWorld.Instance;
        if (w != null && w.Layout != null && WorldLand.Instance != null)
            foreach (var p in w.Layout.Parcels) if (!WorldLand.Instance.Owned(p) && !FieldLeases.LandLeased(p)) list.Add(p);
        return list;
    }

    public static Vector2 Size(LandParcel p) => new Vector2(p.cols * (p.plotSize + p.gap) - p.gap, p.rows * (p.plotSize + p.gap) - p.gap);

    public static void MakeOffers(int day)
    {
        Offers.Clear();
        var land = Land();
        var eco = EconomyManager.Instance;
        if (land.Count == 0 || eco == null) return;
        string region = Regions.Current != null ? Regions.Current.id : Regions.DefaultId;
        int seed = day * 7919; foreach (char c in region) seed = seed * 31 + c;
        var rnd = new System.Random(seed);
        Season season = WorldClock.Instance != null ? WorldClock.Instance.Season : Season.Spring;
        var grain = new List<string>(); var forage = new List<string>();
        foreach (var c in eco.AvailableFieldCrops())
        {
            var d = FcData.Crop(c.id);
            if (d == null) continue;
            if (d.forage) forage.Add(c.id); else grain.Add(c.id);
        }
        int from = rnd.Next(tools.Length);
        for (int k = 0; k < 3; k++)
        {
            var tool = tools[(from + k * 2) % tools.Length];     // three different kinds of work
            bool green = tool == FieldTool.Mower || tool == FieldTool.Baler;
            var from2 = green ? forage : grain;
            if (from2.Count == 0) continue;
            var inSeason = tool == FieldTool.Seeder ? from2.FindAll(x => FcData.InSowingWindow(x, season)) : from2;
            if (inSeason.Count == 0) inSeason = from2;
            var p = land[(k + rnd.Next(land.Count)) % land.Count];
            Vector2 s = Size(p);
            var j = new Job { parcel = p.id, tool = tool, crop = inSeason[rnd.Next(inSeason.Count)], m2 = s.x * s.y, due = day + 2 };
            j.product = tool == FieldTool.Sprayer ? "herbicide" : tool == FieldTool.Spreader ? "urea" : "";
            j.pay = Mathf.RoundToInt((TravelPay + Rate(tool) * j.m2) * (1f + 0.02f * Mathf.Min(15, DoneCount)) / 5f) * 5;
            Offers.Add(j);
        }
    }

    public static int PayOf(Job j, bool borrow) => borrow ? Mathf.RoundToInt(j.pay * BorrowShare / 5f) * 5 : j.pay;

    // ------------------------------------------------------------------ the job

    public static FarmField Field => FarmFields.Instance != null ? FarmFields.Instance.Find(FieldId) : null;
    public static FieldTool ToolFor(FarmField f) => Active != null && f != null && f.IsJob ? Active.tool : FieldTool.None;
    public static string ProductOf(FarmField f) => Active != null ? Active.product : "";

    /// <summary>Accept an offer. Null when it is on, else the reason (English key).</summary>
    public static string Accept(int i, bool borrow)
    {
        var ff = FarmFields.Instance;
        if (NetSession.IsClient) return "Only the host can take field jobs";
        if (Active != null) return "Finish the job you have first";
        if (ff == null || i < 0 || i >= Offers.Count) return "Nothing to do here";
        var j = Offers[i];
        var p = Land().Find(x => x.id == j.parcel);
        if (p == null) return "Nothing to do here";
        var imp = FarmTools.ImplementOf(j.tool);
        if (!borrow && ImplementYard.IsSold(imp)) return "You don't have this machine - borrow the neighbour's";
        Offers.RemoveAt(i);
        j.pay = PayOf(j, borrow); j.borrow = borrow; j.wasSold = ImplementYard.IsSold(imp); j.kg = 0f;
        Active = j;
        SaveData.DeleteKey(FarmFields.P + "f." + FieldId); SaveData.DeleteKey(FarmFields.P + "m." + FieldId);
        var f = Place(p);
        Ready(f, j);
        ff.SaveField(f);
        if (borrow) Lend(imp, f);
        Save();
        GameEvents.RaiseCustom("fieldJobTaken", 1f);
        FcText.Say(FcText.R("Job taken") + ": " + Describe(j) + " · " + j.pay + " " + FcText.R("SAR"));
        return null;
    }

    private static FarmField Place(LandParcel p)
    {
        Vector2 s = Size(p);
        var w = OpenWorld.Instance;
        return FarmFields.Instance.CreateField(FieldId, "Field job", w != null ? w.OnGround(p.center) : p.center, p.rot, s.x, s.y, "job");
    }

    /// <summary>The field as the neighbour left it, ready for this work.</summary>
    public static void Ready(FarmField f, Job j)
    {
        byte crop = FcData.CropIndex(j.crop);
        for (int i = 0; i < f.Cells; i++)
        {
            f.stones[i] = 0; f.flags[i] = 0; f.crop[i] = 0;
            f.Set(FieldLayer.Weeds, i, 0.05f); f.Set(FieldLayer.Moisture, i, 0.55f); f.Set(FieldLayer.Yield, i, 0.8f + 0.15f * f.Hash01(i, 41));
            Ground g = Ground.Stubble; float growth = 0f;
            switch (j.tool)
            {
                case FieldTool.Plough: break;
                case FieldTool.Seeder: g = Ground.Cultivated; break;
                case FieldTool.Harvester: case FieldTool.Mower: g = Ground.Sown; growth = 1f; break;
                case FieldTool.Baler: f.SetFlag(i, CellFlags.Swath, true); break;
                case FieldTool.Sprayer: g = Ground.Sown; growth = 0.35f; f.Set(FieldLayer.Weeds, i, 0.5f + 0.4f * f.Hash01(i, 43)); break;
                case FieldTool.Spreader: g = Ground.Sown; growth = 0.3f; break;
            }
            f.ground[i] = (byte)g;
            if (g == Ground.Sown) f.crop[i] = crop;
            f.Set(FieldLayer.Growth, i, growth);
        }
        if (j.tool == FieldTool.Baler) { f.swathCrop = j.crop; var c = FcData.Crop(j.crop); f.swathKg = (c != null ? c.yieldT * 1000f * f.Hectares : 100f) * 0.8f; f.swathDry = 1f; }
        f.density = 1;
        f.TouchAll();
    }

    private static void Lend(Implement imp, FarmField f)
    {
        var t = Tractor.Instance;
        if (t == null) return;
        if (t.ActiveImplement == imp) return;                 // you already pull one: use it
        if (ImplementYard.IsSold(imp)) ImplementYard.SetSold(imp, false, t.Visual(imp));
        ImplementYard.Park(imp, t.Visual(imp), global::Build.OnGround(f.center + f.Rotation * new Vector3(0f, 0f, -f.depth * 0.5f - 4f), t.rideHeight), f.yaw);
    }

    private static void GiveBack(Job j)
    {
        var t = Tractor.Instance;
        if (!j.borrow || t == null) return;
        var imp = FarmTools.ImplementOf(j.tool);
        if (j.wasSold && !FieldLeases.Leased(imp)) t.HandBack(imp);
        else if (t.ActiveImplement != imp) { ImplementYard.ClearPose(imp); ImplementYard.Restore(imp, t.Visual(imp)); }
    }

    /// <summary>On the neighbour's field his supplies are used and there is always room for the crop.</summary>
    public static void Supply(FarmField f, WorkContext ctx, Func<string, float, bool> free)
    {
        if (Active == null) return;
        ctx.takeSeed = free; ctx.takeProduct = free;
        if (ctx.tool == FieldTool.Seeder) ctx.crop = Active.crop;
        if (ctx.tool == FieldTool.Sprayer || ctx.tool == FieldTool.Spreader) ctx.product = Active.product;
        if (ctx.tool != Active.tool) { ctx.maxCells = 0; ctx.blocked = "This is not the work the neighbour asked for"; }
    }

    public static void Delivered(FarmField f, string crop, float kg) { if (Active != null) Active.kg += kg; }

    public static float Progress() { int left; return Active == null || Field == null ? 0f : FieldWork.Done(Field, Active.tool, FcData.Amendment(Active.product), out left); }

    /// <summary>Once a second: finished, or good enough and the tractor has left the field.</summary>
    public static void Tick(FarmFields ff)
    {
        if (!registered) { registered = true; Register(); if (Offers.Count == 0) MakeOffers(WorldClock.Instance != null ? WorldClock.Instance.Day : 1); }
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = 1f;
        JobBoard.Ensure();
        if (Offers.Count == 0 && Active == null) MakeOffers(WorldClock.Instance != null ? WorldClock.Instance.Day : 1);   // the world was not built yet
        if (Active == null) return;
        var f = Field;
        if (f == null)
        {   // loaded, or the world was rebuilt
            var p = OpenWorld.Instance != null && OpenWorld.Instance.Layout != null ? OpenWorld.Instance.Layout.Parcels.Find(x => x.id == Active.parcel) : null;
            if (p != null) Place(p);
            return;
        }
        if (FieldDriver.Instance != null && FieldDriver.Instance.Active && FieldDriver.Instance.Field == f) return;
        float done = Progress();
        var t = Tractor.Instance;
        bool gone = t == null || !f.Contains(t.transform.position, 8f);
        if (done >= 0.995f || (done >= MinDone && gone)) End(done);
    }

    public static void End(float done)
    {
        var j = Active; var ff = FarmFields.Instance;
        if (j == null || ff == null) return;
        int day = WorldClock.Instance != null ? WorldClock.Instance.Day : 0;
        bool good = done >= MinDone;
        float pay = good ? j.pay * done : done >= 0.5f ? j.pay * done * 0.5f : 0f;
        bool bonus = done >= 0.98f && day < j.due;
        if (bonus) pay *= 1.1f;
        Active = null;
        if (good) DoneCount++;
        var f = ff.Find(FieldId);
        if (f != null) ff.RemoveField(f, true);
        GiveBack(j);
        int sar = Mathf.RoundToInt(pay);
        if (sar > 0 && EconomyManager.Instance != null) using (Ledger.As(Ledger.Sales)) EconomyManager.Instance.AddMoney(sar);
        Save();
        if (good) GameEvents.RaiseCustom("fieldJobDone", 1f);
        string crop = j.kg > 1f ? " · " + j.kg.ToString("F0") + " " + FcText.R("kg") + " " + FcText.CropName(j.crop) : "";
        FcText.Say(FcText.R(good ? "The neighbour is happy with the work" : "The job ran out of time") + ": " + sar + " " + FcText.R("SAR") + (bonus ? " (" + FcText.R("with bonus") + ")" : "") + crop);
    }

    public static void OnDay(int day)
    {
        MakeOffers(day);
        if (Active != null && day > Active.due) End(Progress());
    }

    // ------------------------------------------------------------------ texts, shop page

    public static string Describe(Job j)
    {
        string s = Tractor.ImplementName(FarmTools.ImplementOf(j.tool));
        if (j.tool != FieldTool.Plough) s += " - " + FcText.CropName(j.crop);
        return s + " · " + FcText.Area(j.m2) + " · " + PlaceName(j.parcel);
    }

    private static string PlaceName(string parcel) => FcText.R(parcel == "land_west" ? "west land" : parcel == "land_east" ? "east land" : "north land");

    public const string Category = "Field jobs";

    private static void Register()
    {
        for (int k = 0; k < 6; k++)
        {
            int i = k / 2; bool borrow = k % 2 == 1;
            ShopCatalog.Register(new ShopEntry
            {
                id = "fieldjob_" + i + (borrow ? "b" : ""), category = Category,
                name = () => i < Offers.Count ? Describe(Offers[i]) : FcText.R("No job left today"),
                detail = () => i < Offers.Count ? "(" + PayOf(Offers[i], borrow) + " " + FcText.R("SAR") + ", " + FcText.R(borrow ? "his machine" : "your machine") + ")" : "",
                price = () => 0,
                blockReason = () => Active != null ? "Finish the job you have first" : i >= Offers.Count ? "No job left today" : !borrow && ImplementYard.IsSold(FarmTools.ImplementOf(Offers[i].tool)) ? "You don't have this machine - borrow the neighbour's" : null,
                onBought = () => { if (EconomyManager.Instance != null) EconomyManager.Instance.KeepBuy(); string why = Accept(i, borrow); if (why != null) FcText.Say(FcText.R(why)); },
            });
        }
        FieldLeases.Register();
    }

    /// <summary>One line for the board and the Fields page.</summary>
    public static string Line()
    {
        if (Active == null) return FcText.R("Field jobs") + ": " + Offers.Count + " " + FcText.R("offers today");
        int day = WorldClock.Instance != null ? WorldClock.Instance.Day : 0;
        return FcText.R("Job") + ": " + Describe(Active) + " · " + FcText.Pct(Progress()) + " · " + FcText.R("days left") + " " + Mathf.Max(0, Active.due - day + 1);
    }

    // ------------------------------------------------------------------ save

    private static void Save()
    {
        SaveData.SetInt(P + "done", DoneCount);
        var j = Active;
        SaveData.SetString(P + "active", j == null ? "" : string.Join("|", new[] { j.parcel, ((int)j.tool).ToString(), j.crop, j.product, j.pay.ToString(), j.due.ToString(), j.m2.ToString("0.#", CultureInfo.InvariantCulture),
            j.borrow ? "1" : "0", j.wasSold ? "1" : "0", j.kg.ToString("0.#", CultureInfo.InvariantCulture) }));
        SaveData.Save();
    }

    public static void Load()
    {
        Active = null;
        DoneCount = SaveData.GetInt(P + "done", 0);
        var p = SaveData.GetString(P + "active", "").Split('|');
        if (p.Length < 10) return;
        int tool; if (!int.TryParse(p[1], out tool)) return;
        var j = new Job { parcel = p[0], tool = (FieldTool)Mathf.Clamp(tool, 0, (int)FieldTool.Baler), crop = p[2], product = p[3], borrow = p[7] == "1", wasSold = p[8] == "1" };
        int.TryParse(p[4], out j.pay); int.TryParse(p[5], out j.due);
        float.TryParse(p[6], NumberStyles.Float, CultureInfo.InvariantCulture, out j.m2);
        float.TryParse(p[9], NumberStyles.Float, CultureInfo.InvariantCulture, out j.kg);
        Active = j;
    }

    public static void Clear()
    {
        Active = null; Offers.Clear(); DoneCount = 0;
        SaveData.DeleteKey(P + "active"); SaveData.DeleteKey(P + "done");
    }
}

/// <summary>The board at the loading bay: today's field jobs, and machines and land for lease (opens that shop page).</summary>
public class JobBoard : Interactable
{
    private static JobBoard one;

    public static void Ensure()
    {
        if (one != null || DeliveryZone.LoadingBay == null) return;
        var bay = DeliveryZone.LoadingBay.transform;
        var go = new GameObject("Job board");
        go.layer = 7;
        go.transform.SetPositionAndRotation(global::Build.OnGround(bay.position + bay.right * (DeliveryZone.LoadingBay.radius + 2.2f)), bay.rotation);
        var wood = global::Build.Mat(new Color(0.42f, 0.29f, 0.17f), 0.1f); var paper = global::Build.Mat(new Color(0.9f, 0.86f, 0.74f), 0.05f);
        global::Build.Part(PrimitiveType.Cube, go.transform, new Vector3(-0.75f, 0.9f, 0f), new Vector3(0.09f, 1.8f, 0.09f), wood, "Post");
        global::Build.Part(PrimitiveType.Cube, go.transform, new Vector3(0.75f, 0.9f, 0f), new Vector3(0.09f, 1.8f, 0.09f), wood, "Post");
        global::Build.Part(PrimitiveType.Cube, go.transform, new Vector3(0f, 1.35f, 0f), new Vector3(1.6f, 0.95f, 0.05f), wood, "Panel");
        for (int i = 0; i < 3; i++) global::Build.Part(PrimitiveType.Cube, go.transform, new Vector3(-0.48f + i * 0.48f, 1.35f, 0f), new Vector3(0.38f, 0.55f, 0.07f), paper, "Note");
        foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = 7;
        var box = go.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 1f, 0f); box.size = new Vector3(1.7f, 2f, 0.3f);
        one = go.AddComponent<JobBoard>();
    }

    protected virtual void OnDestroy() { if (one == this) one = null; }

    public override string InteractionPrompt => Loc.Display(FcText.R("[E] Job board") + "\n" + FieldJobs.Line());

    public override void Interact()
    {
        base.Interact();
        if (ShopUI.Instance == null) return;
        ShopUI.Instance.Open();
        ShopUI.Instance.OpenCategory(FieldJobs.Category);
    }
}

/// <summary>
/// Leasing: a machine you sold or never had for a small fee now and a little every morning, and a neighbour's parcel for a season
/// instead of buying it. No money in the morning: the machine goes back, the land goes back when its season ends.
/// </summary>
public static class FieldLeases
{
    public const float MachineStart = 0.05f, MachineDay = 0.02f, LandSeason = 0.06f;
    private const string P = "mazraa.fc.lease.";
    private static readonly Dictionary<Implement, bool> machines = new Dictionary<Implement, bool>();
    private static readonly Dictionary<string, int> land = new Dictionary<string, int>();   // "region.parcel" -> last day

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { machines.Clear(); land.Clear(); timer = 0f; }

    public static bool Leased(Implement i) => machines.ContainsKey(i);
    public static int StartFee(Implement i) => Mathf.Max(50, Mathf.RoundToInt(ImplementYard.Price(i) * MachineStart));
    public static int DayFee(Implement i) => Mathf.Max(20, Mathf.RoundToInt(ImplementYard.Price(i) * MachineDay));
    public static int LandFee(LandParcel p) => Mathf.Max(100, Mathf.RoundToInt(p.price * LandSeason / 10f) * 10);

    private static string LandKey(LandParcel p) => (OpenWorld.Instance != null ? OpenWorld.Instance.BuiltRegion : "") + "." + p.id;
    public static bool LandLeased(LandParcel p) => p != null && land.ContainsKey(LandKey(p));
    public static int LandUntil(LandParcel p) { int d; return p != null && land.TryGetValue(LandKey(p), out d) ? d : -1; }

    public static void TakeMachine(Implement i)
    {
        if (!ImplementYard.IsSold(i) || Leased(i) || Tractor.Instance == null) return;
        Tractor.Instance.BuyBackImplement(i);
        machines[i] = true;
        Save();
        GameEvents.RaiseCustom("leaseMachine", 1f);
    }

    public static void ReturnMachine(Implement i)
    {
        if (!machines.Remove(i)) return;
        if (FieldDriver.Instance != null && FieldDriver.Instance.Active && FarmTools.ImplementOf(FieldDriver.Instance.Tool) == i) FieldDriver.Dismiss(null);
        if (Tractor.Instance != null) Tractor.Instance.HandBack(i);
        Save();
    }

    public static void TakeLand(LandParcel p)
    {
        if (p == null || LandLeased(p) || FarmFields.Instance == null || OpenWorld.Instance == null) return;
        var c = WorldClock.Instance;
        land[LandKey(p)] = (c != null ? c.Day : 1) + Mathf.Max(3, c != null ? c.daysPerSeason : 5) - 1;
        FarmFields.Instance.AddWorldField(p, OpenWorld.Instance.OnGround(p.center));
        Save();
        GameEvents.RaiseCustom("leaseLand", 1f);
        FcText.Say(FcText.R("Land leased for a season") + ": " + FcText.Area(FieldJobs.Size(p).x * FieldJobs.Size(p).y));
    }

    public static void ReturnLand(LandParcel p)
    {
        if (p == null || !land.Remove(LandKey(p))) return;
        var ff = FarmFields.Instance;
        var f = ff != null ? ff.Find(p.indexBase) : null;
        if (f != null && (WorldLand.Instance == null || !WorldLand.Instance.Owned(p))) ff.RemoveField(f, true);
        Save();
    }

    private static float timer;

    /// <summary>Every 2 seconds: leased land has its field (also after loading), bought land needs no lease.</summary>
    public static void Tick(FarmFields ff)
    {
        if (land.Count == 0) return;
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = 2f;
        var w = OpenWorld.Instance;
        if (w == null || w.Layout == null || WorldLand.Instance == null) return;
        foreach (var p in w.Layout.Parcels)
        {
            if (!LandLeased(p)) continue;
            if (WorldLand.Instance.Owned(p)) { land.Remove(LandKey(p)); Save(); return; }
            if (ff.Find(p.indexBase) == null) { ff.AddWorldField(p, w.OnGround(p.center)); return; }
        }
    }

    public static void OnDay(FarmFields ff, int day)
    {
        var eco = EconomyManager.Instance;
        if (eco == null) return;
        foreach (var i in new List<Implement>(machines.Keys))
        {
            bool ok; using (Ledger.As(Ledger.Purchases)) ok = eco.Spend(DayFee(i));
            if (ok) continue;
            ReturnMachine(i);
            FcText.Say(Tractor.ImplementName(i) + ": " + FcText.R("the lease was not paid, the machine went back"));
        }
        var w = OpenWorld.Instance;
        if (w == null || w.Layout == null) return;
        foreach (var p in w.Layout.Parcels)
        {
            int until = LandUntil(p);
            if (until < 0) continue;
            if (day == until) FcText.Say(FcText.R("The land lease ends tomorrow - bring the harvest in or have the money ready"));
            if (day <= until) continue;
            bool ok; using (Ledger.As(Ledger.Purchases)) ok = eco.Spend(LandFee(p));
            if (ok) { land[LandKey(p)] = day + Mathf.Max(3, WorldClock.Instance != null ? WorldClock.Instance.daysPerSeason : 5) - 1; Save(); FcText.Say(FcText.R("Land lease renewed for a season")); }
            else { ReturnLand(p); FcText.Say(FcText.R("The land lease ended, the parcel went back")); }
        }
    }

    public static void Register()
    {
        foreach (Implement k in Enum.GetValues(typeof(Implement)))
        {
            if (k == Implement.None) continue;
            var i = k;
            ShopCatalog.Register(new ShopEntry
            {
                id = "lease_" + i, category = "Leasing",
                name = () => FcText.R(Leased(i) ? "Give back" : "Lease") + ": " + Tractor.ImplementName(i),
                detail = () => "(+" + DayFee(i) + " " + FcText.R("SAR") + "/" + FcText.R("day") + ")",
                price = () => Leased(i) ? 0 : StartFee(i),
                blockReason = () => Leased(i) || ImplementYard.IsSold(i) ? null : "You own this machine",
                onBought = () => { if (EconomyManager.Instance != null) EconomyManager.Instance.KeepBuy(); if (Leased(i)) ReturnMachine(i); else TakeMachine(i); },
            });
        }
        foreach (var l in WorldLayout.LandDefs)
        {
            string id = l.id;
            Func<LandParcel> parcel = () => OpenWorld.Instance != null && OpenWorld.Instance.Layout != null ? OpenWorld.Instance.Layout.Parcels.Find(x => x.id == id) : null;
            ShopCatalog.Register(new ShopEntry
            {
                id = "leaseland_" + id, category = "Leasing",
                name = () => FcText.R(LandLeased(parcel()) ? "Give back" : "Lease") + ": " + FcText.R(id == "land_west" ? "west land" : id == "land_east" ? "east land" : "north land"),
                detail = () => { var p = parcel(); return p == null ? "" : "(" + FcText.Area(FieldJobs.Size(p).x * FieldJobs.Size(p).y) + ", " + FcText.R("a season") + ")"; },
                price = () => { var p = parcel(); return p == null ? -1 : LandLeased(p) ? 0 : LandFee(p); },
                blockReason = () => { var p = parcel(); return p == null ? "Nothing to do here" : WorldLand.Instance != null && WorldLand.Instance.Owned(p) ? "You already own this land" : FieldJobs.Active != null && FieldJobs.Active.parcel == id ? "Finish the job you have first" : null; },
                onBought = () => { if (EconomyManager.Instance != null) EconomyManager.Instance.KeepBuy(); var p = parcel(); if (LandLeased(p)) ReturnLand(p); else TakeLand(p); },
            });
        }
    }

    private static void Save()
    {
        var m = new List<string>(); foreach (var i in machines.Keys) m.Add(((int)i).ToString());
        var l = new List<string>(); foreach (var kv in land) l.Add(kv.Key + "=" + kv.Value);
        SaveData.SetString(P + "machines", string.Join(",", m.ToArray()));
        SaveData.SetString(P + "land", string.Join(",", l.ToArray()));
        SaveData.Save();
    }

    public static void Load()
    {
        machines.Clear(); land.Clear();
        foreach (var s in SaveData.GetString(P + "machines", "").Split(',')) { int i; if (int.TryParse(s, out i) && i > 0 && i < FarmTools.ImplementCount) machines[(Implement)i] = true; }
        foreach (var s in SaveData.GetString(P + "land", "").Split(',')) { int eq = s.IndexOf('='), d; if (eq > 0 && int.TryParse(s.Substring(eq + 1), out d)) land[s.Substring(0, eq)] = d; }
    }

    public static void Clear() { machines.Clear(); land.Clear(); SaveData.DeleteKey(P + "machines"); SaveData.DeleteKey(P + "land"); }
}
