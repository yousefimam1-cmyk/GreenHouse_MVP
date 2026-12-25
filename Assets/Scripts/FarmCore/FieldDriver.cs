using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The lines of a field job for one implement width: parallel to the long side, evenly spread so neighbouring passes overlap a
/// little and the outer ones reach the edge. Lines with nothing left to do are left out, so a stopped job goes on where it was.
/// Pure geometry in field space (x across, z along the lines when turned = false).
/// </summary>
public class FieldCourse
{
    public readonly List<float> offsets = new List<float>();   // across the lines, field space
    /// <summary>Lines run along the field's width (x) instead of its depth (z).</summary>
    public bool turned;
    public float half;                                          // half length of a line
    public FarmField field;

    public static FieldCourse Build(FarmField f, float width, System.Func<int, bool> needs)
    {
        var c = new FieldCourse { field = f, turned = f.width > f.depth * 1.05f };
        float across = c.turned ? f.depth : f.width;
        c.half = (c.turned ? f.width : f.depth) * 0.5f;
        float eff = Mathf.Max(0.8f, width - 0.3f);
        int n = Mathf.Max(1, Mathf.CeilToInt(across / eff - 0.02f));
        float x0 = n == 1 ? 0f : -across * 0.5f + width * 0.5f, step = n == 1 ? 1f : (across - width) / (n - 1);
        var wanted = new bool[n];   // every cell with work left belongs to the line nearest to it
        for (int i = 0; i < f.Cells; i++)
        {
            if (needs != null && !needs(i)) continue;
            Vector3 l = f.LocalCellCenter(i);
            wanted[n == 1 ? 0 : Mathf.Clamp(Mathf.RoundToInt(((c.turned ? l.z : l.x) - x0) / step), 0, n - 1)] = true;
        }
        for (int k = 0; k < n; k++) if (wanted[k]) c.offsets.Add(x0 + k * step);
        return c;
    }

    public Vector3 World(float across, float along) => field.center + field.Rotation * (turned ? new Vector3(along, 0f, across) : new Vector3(across, 0f, along));
    /// <summary>Position in course space: x = across, z = along.</summary>
    public Vector3 Local(Vector3 world) { Vector3 l = field.ToLocal(world); return turned ? new Vector3(l.z, 0f, l.x) : l; }
    /// <summary>World yaw when driving the lines in direction +1 / -1.</summary>
    public float YawOf(int dir) => field.yaw + (turned ? 90f : 0f) + (dir < 0 ? 180f : 0f);
}

/// <summary>
/// A driver hired for one field: takes the tractor, fetches the implement, drives every line of a FieldCourse with real steering
/// and pedals (Vehicle.AutoPilot), lowers at the edge, turns, backs up when he is not straight yet, and goes over what was
/// missed. He is paid per m2 really worked, never for turning or waiting. Out of seed, tank full, no money, no fuel: he stops
/// and says why, and goes on by himself when it is solved. Get in and he hands over; hire again and he continues with what is left.
/// "Everything it needs" (next = true) goes on with the next useful job on the field (plough, sow, harvest, bale...).
/// </summary>
public class FieldDriver : MonoBehaviour
{
    public static FieldDriver Instance { get; private set; }
    public const float WagePerM2 = 0.12f;
    public const float LineSpeed = 3.0f, TurnSpeed = 1.9f, BackSpeed = 1.6f;
    private const string Key = "mazraa.fc.driver";

    public enum Step { Approach, Line, Back, Wait, Free }

    public FarmField Field { get; private set; }
    public FieldTool Tool { get; private set; }
    public bool Next { get; private set; }
    public bool Active => Field != null;
    public Step Now { get; private set; }
    /// <summary>Why he waits (English key), or null.</summary>
    public string Waiting { get; private set; }
    public float Paid { get; private set; }
    public int LinesLeft => course == null ? 0 : course.offsets.Count - line;
    public int Rescues { get; private set; }

    private Tractor tractor;
    private FieldCourse course;
    private int line, dir = 1, sweeps, tries;
    private float stuckSoon;
    private float bestGap, gapTime, detourSide; private int detours; private bool detour;   // on the way to a line: no progress = back off, then be put there
    private float owed, stuck, waitTimer, stepTime;
    private bool subscribed;
    private readonly HashSet<FieldTool> did = new HashSet<FieldTool>();   // "everything it needs": each job once, never round and round

    public static FieldDriver Ensure()
    {
        if (Instance != null) return Instance;
        Instance = new GameObject("FarmCore Driver").AddComponent<FieldDriver>();
        return Instance;
    }

    private void Awake()
    {
        Instance = this;
        if (!HudLines.Status.Contains(hud)) HudLines.Status.Add(hud);
        HudLines.Now(hud, 55);
    }

    private void OnDestroy() { Release(); if (Instance == this) Instance = null; }

    // ------------------------------------------------------------------ hiring

    /// <summary>The most useful job on a field now (never touches a growing crop), or None.</summary>
    public static FieldTool BestTool(FarmField f)
    {
        var ff = FarmFields.Instance;
        if (f == null || ff == null) return FieldTool.None;
        if (f.IsJob) return FieldJobs.ToolFor(f);
        int cells = Mathf.Max(1, f.Cells), left;
        foreach (var t in new[] { FieldTool.Harvester, FieldTool.Mower, FieldTool.Baler })
        {
            FieldWork.Done(f, t, null, out left);
            if (left == 0 || ImplementYard.IsSold(FarmTools.ImplementOf(t))) continue;
            if (t == FieldTool.Baler && f.swathKg > 0.5f && f.swathDry < FieldBales.HayDry) continue;   // let the hay dry
            return t;
        }
        int sown = 0, weedy = 0;
        for (int i = 0; i < f.Cells; i++) { if (f.ground[i] == (byte)Ground.Sown && !f.Has(i, CellFlags.Withered)) sown++; if (f.Get(FieldLayer.Weeds, i) > 0.3f) weedy++; }
        if (weedy * 3 > cells && (ff.Bags("herbicide") > 0 || ff.ProductLeft("herbicide") > 1f) && f.weedFreeDays == 0) return FieldTool.Sprayer;
        if (sown * 10 > cells * 9) return FieldTool.None;
        FieldWork.Done(f, FieldTool.Plough, null, out left);
        if (left * 20 > cells) return FieldTool.Plough;
        FieldWork.Done(f, FieldTool.Seeder, null, out left);
        if (left > 0 && ff.HasAnySeed()) return FieldTool.Seeder;
        return FieldTool.None;
    }

    /// <summary>Hire for one job (or, next = true, for everything the field needs). Null when he starts, else the reason (English key).</summary>
    public string Hire(FarmField f, FieldTool tool, bool next = false)
    {
        did.Clear();
        return Begin(f, tool, next);
    }

    private string Begin(FarmField f, FieldTool tool, bool next)
    {
        if (NetSession.IsClient) return "Only the host can hire a driver";
        var t = Tractor.Instance; var eco = EconomyManager.Instance;
        if (f == null || t == null || eco == null) return "Nothing to do here";
        if (t.IsDriving || t.RemoteDriven) return "Get out of the tractor first";
        if (tool == FieldTool.None) tool = BestTool(f);
        var imp = FarmTools.ImplementOf(tool);
        if (imp == Implement.None) return "Nothing to do on this field now";
        if (ImplementYard.IsSold(imp)) return "You don't have this machine - lease it in the shop";
        if (eco.Money < 10) return "Not enough money";
        Release();
        tractor = t; Field = f; Tool = tool; Next = next; sweeps = 0; Waiting = null; Paid = 0f; owed = 0f; Rescues = 0;
        if (tool == FieldTool.Sprayer && !f.IsJob) FarmFields.Instance.SetProduct(true, "herbicide");
        if (!Plan()) { Field = null; return "Nothing to do on this field now"; }
        if (t.ActiveImplement != imp) t.Attach(imp);
        t.SetLowered(false);
        t.Assist.Reset();
        t.AutoPilot = Pilot;
        if (t.Fuel > 0f) t.Drive.StartEngine(true);
        FarmTools.ResetPass(t);
        Save();
        GameEvents.RaiseCustom("hireDriver", 1f);
        FcText.Say(FcText.R("Driver on the way") + ": " + Tractor.ImplementName(imp) + " - " + FarmFields.FieldName(f));
        return null;
    }

    /// <summary>What he would do if you left him the tractor here, or None with the field (null = no field near).</summary>
    public static FieldTool Offer(Tractor t, out FarmField f)
    {
        var ff = FarmFields.Instance;
        f = ff != null && t != null ? ff.FieldAt(t.HitchPoint, 1f) ?? ff.FieldAt(t.transform.position, 14f) : null;
        if (f == null) return FieldTool.None;
        var tool = FarmTools.ToolOf(t.ActiveImplement);
        int left = 0;
        if (tool != FieldTool.None) FieldWork.Done(f, tool, FcData.Amendment(f.IsJob ? FieldJobs.ProductOf(f) : tool == FieldTool.Sprayer ? ff.SprayProduct : tool == FieldTool.Spreader ? ff.SpreadProduct : ""), out left);
        return left > 0 ? tool : BestTool(f);
    }

    /// <summary>J in the tractor: get out, the hired driver goes on with this field.</summary>
    public static bool TakeOver(Tractor t)
    {
        if (Mathf.Abs(t.Speed) > 1.5f) { FcText.Say(FcText.R("Stop first, then hire the driver")); return false; }
        FarmField f;
        var tool = Offer(t, out f);
        if (f == null) { FcText.Say(FcText.R("Drive to a field first, then the driver takes over")); return false; }
        if (tool == FieldTool.None) { FcText.Say(FcText.R("Nothing to do on this field now")); return false; }
        t.Exit();
        string why = Ensure().Hire(f, tool);
        if (why != null) FcText.Say(FcText.R(why));
        return why == null;
    }

    /// <summary>Send him home. why = English key for the message, null = quietly.</summary>
    public static void Dismiss(string why)
    {
        var d = Instance;
        if (d == null || !d.Active) return;
        d.Settle();
        d.Release();
        d.Field = null; d.course = null; d.Waiting = null;
        d.Save();
        if (why != null) FcText.Say(FcText.R("Field driver") + ": " + FcText.R(why));
    }

    private void Release()
    {
        if (tractor == null) return;
        if (tractor.AutoPilot == (System.Func<Vehicle, float, Vehicle.PilotInput>)Pilot) tractor.AutoPilot = null;
        if (!tractor.IsDriving) { tractor.SetLowered(false); tractor.Drive.StopEngine(); }
        tractor = null;
    }

    private FcAmendDef Product => Field != null && Field.IsJob ? FcData.Amendment(FieldJobs.ProductOf(Field)) : FcData.Amendment(Tool == FieldTool.Sprayer ? FarmFields.Instance.SprayProduct : Tool == FieldTool.Spreader ? FarmFields.Instance.SpreadProduct : "");

    private bool Plan()
    {
        var product = Product;
        course = FieldCourse.Build(Field, FarmTools.Width(FarmTools.ImplementOf(Tool)), i => FieldWork.Needs(Field, i, Tool, product));
        line = 0; tries = 0; detours = 0;
        if (course.offsets.Count == 0) return false;
        if (tractor != null)
        {   // begin at the corner next to the tractor
            Vector3 l = course.Local(tractor.transform.position);
            if (Mathf.Abs(l.x - course.offsets[course.offsets.Count - 1]) < Mathf.Abs(l.x - course.offsets[0])) course.offsets.Reverse();
            dir = l.z > 0f ? -1 : 1;
        }
        Go(Step.Approach);
        return true;
    }

    private void Go(Step s) { if (s != Step.Free) detour = false; bestGap = float.MaxValue; gapTime = 0f; Now = s; stepTime = 0f; stuck = 0f; aheadAt = -1f; }

    // ------------------------------------------------------------------ driving (every physics step)

    /// <summary>Wheel and pedals for a target line: e = metres right of it in the driving direction.</summary>
    public static float SteerTo(float yaw, float heading, float e, bool reverse)
    {
        if (reverse) return Mathf.Clamp(-Mathf.DeltaAngle(yaw, heading + Mathf.Clamp(e * 14f, -18f, 18f)) * 0.08f, -1f, 1f);
        return Mathf.Clamp(Mathf.DeltaAngle(yaw, heading - Mathf.Clamp(e * 22f, -80f, 80f)) * 0.06f, -1f, 1f);
    }

    private Vehicle.PilotInput Pilot(Vehicle v, float dt)
    {
        var o = new Vehicle.PilotInput();
        if (!Active || course == null || v != tractor || line >= course.offsets.Count) { o.brake = true; return o; }
        if (Now == Step.Wait) { o.brake = true; return o; }
        stepTime += dt;
        Vector3 at = course.Local(v.transform.position);
        float hitch = Mathf.Max(1f, Vector3.Dot(v.transform.position - tractor.HitchPoint, v.transform.forward));
        float heading = course.YawOf(dir), across = course.offsets[line];
        float right = course.turned ? -1f : 1f;                                 // in a turned course +across lies to the left
        float e = (at.x - across) * dir * right, z = at.z * dir;                // z runs from -half to +half along the pass
        float off = Mathf.Abs(Mathf.DeltaAngle(v.Yaw, heading));
        float edge = -course.half + hitch - 0.6f;                              // here the implement reaches the field
        float want;
        switch (Now)
        {
            case Step.Approach:
            {
                float startZ = edge - 0.5f;
                Vector3 to = new Vector3(across - at.x, 0f, (startZ - 5f) * dir - at.z);
                bool near = Mathf.Abs(e) < 8f && z < 2f && z > -course.half - 16f;
                if (!near)
                {   // drive to a point in front of the line first
                    Vector3 w = course.World(across, (startZ - 5f) * dir) - v.transform.position;
                    float to0 = Mathf.Atan2(w.x, w.z) * Mathf.Rad2Deg;
                    float turn = Mathf.DeltaAngle(v.Yaw, to0);
                    o.steer = Mathf.Clamp(turn * 0.05f, -1f, 1f);
                    want = Mathf.Abs(turn) > 50f ? TurnSpeed : Mathf.Min(4.5f, 1.5f + to.magnitude * 0.3f);
                    if (to.magnitude < bestGap - 0.4f) { bestGap = to.magnitude; gapTime = 0f; }
                    else if ((gapTime += dt) > (Mathf.Abs(turn) > 50f ? 9f : 3f))
                    {   // sliding along a fence or round a post: back off to the free side once or twice, then be put on the line
                        if (detours++ < 2) { detourSide = turn >= 0f ? -1f : 1f; Go(Step.Free); detour = true; }
                        else stuck = 99f;
                    }
                }
                else
                {
                    o.steer = SteerTo(v.Yaw, heading, e, false);
                    want = TurnSpeed;
                    bool straight = Mathf.Abs(e) < 0.22f && off < 5f;
                    if (straight) Go(z > edge ? Step.Back : Step.Line);
                }
                break;
            }
            case Step.Back:   // straight, but already over the field: back out to its edge
                o.steer = SteerTo(v.Yaw, heading, e, true);
                want = -BackSpeed;
                if (z < edge - 0.8f) Go(Step.Line);
                break;
            case Step.Free:   // something was in the way: back off a little and try again
                o.steer = detour ? detourSide : SteerTo(v.Yaw, heading, e, true);
                want = -BackSpeed;
                if (detour && stepTime > 2.4f) { Go(Step.Approach); break; }
                if (stepTime > 2.4f) { stuckSoon = 30f; Go(Step.Line); }
                break;
            default:          // Line
                o.steer = SteerTo(v.Yaw, heading, e, false);
                want = Mathf.Min(LineSpeed, FarmTools.MaxSpeed(tractor.ActiveImplement) * 0.95f);
                bool over = z > edge && z < course.half + hitch + 0.4f;
                bool needed = over && Ahead(v);                 // finished ground is crossed with the tool up, and quicker
                if (over && !needed) want = Mathf.Min(4.5f, want + 1.5f);
                want = Mathf.Min(want, Mathf.Max(1.2f, (course.half + hitch + 0.4f - z) * 0.9f));   // ease off before the turn
                tractor.SetLowered(needed);
                if (needed) Work(v);
                if (z >= course.half + hitch + 0.4f) { tractor.SetLowered(false); FarmTools.ResetPass(tractor); NextLine(); }
                break;
        }
        if (Now == Step.Wait || !Active) { o.steer = 0f; o.brake = true; return o; }
        o.throttle = Mathf.Clamp((want - v.Speed) * 1.4f, -1f, 1f);
        // held by a fence, a car, a steep edge: put it at the start of the line (what a driver does by getting out and looking)
        if (stuck < 90f) stuck = Mathf.Abs(v.Speed) < 0.25f ? stuck + dt : 0f;
        if (stuckSoon > 0f) stuckSoon -= dt;
        if (Now == Step.Line && stuck > 1.5f && stuckSoon <= 0f) { tractor.SetLowered(false); FarmTools.ResetPass(tractor); Go(Step.Free); return o; }
        if (stuck > 4f || (Now != Step.Line && stepTime > 25f) || stepTime > 40f + course.half * 2f)
        {
            Rescues++; tries++;
            tractor.SetLowered(false);
            FarmTools.ResetPass(tractor);
            if (tries > 3) { NextLine(); return o; }             // no way through here: the rest first, the end report says what is left
            // something stands at the end of the line: work it from there, starting inside the field with the implement at the edge
            if (Now == Step.Line && tries != 2) { dir = -dir; heading = course.YawOf(dir); tractor.RescueTo(course.World(across, (edge - 0.2f) * dir), heading); }
            else tractor.RescueTo(course.World(across, (edge - 1f) * dir), heading);
            Go(Step.Line);
        }
        return o;
    }

    private static readonly List<int> strip = new List<int>();
    private float aheadAt; private bool ahead;

    /// <summary>Is there still work under the tool or just before it? (asked five times a second)</summary>
    private bool Ahead(Vehicle v)
    {
        if (stepTime - aheadAt < 0.2f && stepTime >= aheadAt) return ahead;
        aheadAt = stepTime;
        strip.Clear();
        Vector3 at = tractor.HitchPoint, dirNow = v.transform.forward;
        FieldWork.CellsInStrip(Field, at - dirNow * 0.8f, at + dirNow * (1.4f + (tractor.ToolDown ? 0f : Mathf.Max(0f, v.Speed) * Tractor.LowerSeconds)), FarmTools.Width(tractor.ActiveImplement), strip);
        var product = Product;
        for (int i = 0; i < strip.Count; i++) if (FieldWork.Needs(Field, strip[i], Tool, product)) return ahead = true;
        return ahead = strip.Count == 0;
    }

    private void Work(Vehicle v)
    {
        int cells = FarmTools.TractorWork(tractor, tractor.ActiveImplement, tractor.HitchPoint, v.Speed);
        if (!Active) return;                                      // the job board closed the job with this stroke
        if (cells > 0)
        {
            owed += cells * Field.CellArea * WagePerM2 * Prices.Money.reward;
            if (owed >= 5f && !Settle()) { Hold("Not enough money"); return; }
        }
        else if (FarmTools.LastBlocked != null && v.Speed > 0.5f && StillStops()) Hold(FarmTools.LastBlocked);
    }

    /// <summary>The block is about supplies or the tank, not about one odd cell.</summary>
    private bool StillStops()
    {
        var ff = FarmFields.Instance;
        if (Field.IsJob) return false;
        switch (Tool)
        {
            case FieldTool.Seeder: { string c = ff.CropToSow(); return string.IsNullOrEmpty(c) || (EconomyManager.Instance.Seeds(c) <= 0 && ff.SeedLeft(c) < 4f); }
            case FieldTool.Harvester: return ff.Tank.kg > ff.Tank.capacity * 0.9f || (Field.basin && FarmTools.LastBlocked == "Drain the basin before the harvest");
            case FieldTool.Sprayer: return ff.Bags(ff.SprayProduct) <= 0 && ff.ProductLeft(ff.SprayProduct) < 4f;
            case FieldTool.Spreader: return ff.Bags(ff.SpreadProduct) <= 0 && ff.ProductLeft(ff.SpreadProduct) < 4f;
        }
        return false;
    }

    private void Hold(string why)
    {
        Waiting = why; waitTimer = 2f; Now = Step.Wait;
        tractor.SetLowered(false);
        FarmTools.ResetPass(tractor);
        FcText.Say(FcText.R("Field driver") + ": " + FcText.R(why));
    }

    private bool Settle()
    {
        int sar = Mathf.FloorToInt(owed);
        if (sar <= 0) return true;
        var eco = EconomyManager.Instance;
        bool ok; using (Ledger.As(Ledger.Wages)) ok = eco != null && eco.Spend(sar);
        if (ok) { owed -= sar; Paid += sar; }
        return ok;
    }

    private void NextLine()
    {
        line++; dir = -dir; tries = 0; detours = 0;
        if (line < course.offsets.Count) { Go(Step.Approach); return; }
        int left;
        float done = FieldWork.Done(Field, Tool, Product, out left);
        if (done < 0.98f && sweeps < 2) { sweeps++; if (Plan()) return; }
        Finish(done);
    }

    private void Finish(float done)
    {
        Settle();
        var f = Field; did.Add(Tool); bool more = Next; float paid = Paid;
        if (FarmFields.Instance != null) FarmFields.Instance.FlushHarvests(true);
        LastCoverage = done;
        GameEvents.RaiseCustom("driverDone", 1f);
        if (more && !f.IsJob)
        {
            var next = BestTool(f);
            if (next != FieldTool.None && !did.Contains(next)) { string why = Begin(f, next, true); Paid += paid; if (why == null) return; }
        }
        Dismiss(null);
        FcText.Say(FcText.R("Driver finished") + ": " + FarmFields.FieldName(f) + " " + FcText.Pct(done) + " · " + paid.ToString("F0") + " " + FcText.R("SAR"));
    }

    /// <summary>Share of the field done when the last job ended.</summary>
    public float LastCoverage { get; private set; }

    private void Update()
    {
        if (!subscribed) { subscribed = true; Load(); }
        if (!Active) return;
        var ff = FarmFields.Instance;
        if (tractor == null || ff == null || ff.Find(Field.id) != Field) { Dismiss(null); return; }
        if (tractor.IsDriving) { Dismiss("You took the wheel - hire again and he goes on with what is left"); return; }
        if (tractor.Fuel <= 0f) { Dismiss("The tractor is out of fuel"); return; }
        if (Now != Step.Wait) return;
        waitTimer -= Time.deltaTime;
        if (waitTimer > 0f) return;
        waitTimer = 2f;
        bool ok = Waiting == "Not enough money" ? Settle() : !StillStops();
        if (!ok) return;
        Waiting = null;
        Go(Step.Approach);     // round to the start of this line again: worked cells cost nothing
    }

    private void LateUpdate() => FieldPass.Show();

    // ------------------------------------------------------------------ save, HUD

    private void Save()
    {
        SaveData.SetString(Key, Active ? Field.id + "|" + (int)Tool + "|" + (Next ? 1 : 0) : "");
    }

    private void Load()
    {
        var p = SaveData.GetString(Key, "").Split('|');
        int id, tool;
        if (p.Length < 3 || !int.TryParse(p[0], out id) || !int.TryParse(p[1], out tool) || FarmFields.Instance == null) return;
        var f = FarmFields.Instance.Find(id);
        if (f != null && Tractor.Instance != null) Hire(f, (FieldTool)Mathf.Clamp(tool, 0, (int)FieldTool.Baler), p[2] == "1");
    }

    private static readonly System.Func<string> hud = () => Instance != null ? Instance.HudLine() : null;

    private string HudLine()
    {
        if (!Active) return null;
        string s = FcText.R("Field driver") + ": " + Tractor.ImplementName(FarmTools.ImplementOf(Tool)) + " - " + FarmFields.FieldName(Field);
        int left;
        s += Waiting != null ? " · " + FcText.R(Waiting) : " · " + FcText.Pct(FieldWork.Done(Field, Tool, Product, out left));
        return Loc.Display(s);
    }
}

/// <summary>
/// What the player sees of his own pass: a strip on the ground as wide as the implement (white = raised, green = works,
/// orange = nothing to do here), and one line on the HUD with what is done and what stops it.
/// </summary>
public static class FieldPass
{
    private static string blocked;
    private static float lastTime = -10f, lineTime = -10f, shownLeft;
    private static string line;
    private static Transform strip;
    private static MeshRenderer stripLook;
    private static Material raised, works, idle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { blocked = null; lastTime = lineTime = -10f; line = null; strip = null; stripLook = null; raised = works = idle = null; shownLeft = 0f; }

    public static void Worked(Vehicle t, WorkContext ctx)
    {
        blocked = ctx.cells > 0 ? null : ctx.blocked;
        if (ctx.cells > 0) lastTime = Time.time;
    }

    /// <summary>"Field 1: plough 63%, 52 m2 left" while the implement is over a field (rebuilt twice a second).</summary>
    public static string Line()
    {
        var ff = FarmFields.Instance;
        Vector3 at; float width; bool down; FieldTool tool; string name;
        if (ff == null || !ToolNow(out at, out width, out down, out tool, out name)) return null;
        if (Time.time - lineTime < 0.5f && Time.time >= lineTime) return line;
        lineTime = Time.time;
        var f = ff.FieldAt(at, 2f);
        if (f == null) return line = null;
        var product = FcData.Amendment(f.IsJob ? FieldJobs.ProductOf(f) : tool == FieldTool.Sprayer ? ff.SprayProduct : tool == FieldTool.Spreader ? ff.SpreadProduct : "");
        int left;
        float done = FieldWork.Done(f, tool, product, out left);
        shownLeft = left * f.CellArea;
        string s = FarmFields.FieldName(f) + ": " + name + " " + FcText.Pct(done);
        if (left == 0) s += " · " + FcText.R("Nothing left for this machine here");
        else if (!down) s += " · " + FcText.R("Implement is raised - lower it");
        else if (blocked != null) s += " · " + FcText.R(blocked);
        else s += " · " + FcText.R("left") + " " + FcText.Area(shownLeft);
        return line = s;
    }

    /// <summary>The tool behind (or in front of) what you drive.</summary>
    private static bool ToolNow(out Vector3 at, out float width, out bool down, out FieldTool tool, out string name)
    {
        at = Vector3.zero; width = 0f; down = false; tool = FieldTool.None; name = "";
        if (Vehicle.Current is CombineVehicle c) { at = c.CutPoint; width = CombineVehicle.Width; down = c.HeaderDown; tool = FieldTool.Harvester; name = FcText.R("Harvester"); return true; }
        var t = Vehicle.Current as Tractor;
        if (t == null || t.ActiveImplement == Implement.None) return false;
        at = t.HitchPoint; width = t.ImplementFolded ? 0f : Tractor.ImplementWidth(t.ActiveImplement); down = t.ToolDown; tool = FarmTools.ToolOf(t.ActiveImplement); name = Tractor.ImplementName(t.ActiveImplement);
        return true;
    }

    /// <summary>Every frame: the strip under the implement (only while the player drives near a field).</summary>
    public static void Show()
    {
        var ff = FarmFields.Instance;
        Vector3 p; float w; bool down; FieldTool tool; string name;
        bool on = ToolNow(out p, out w, out down, out tool, out name) && ff != null && w > 0.1f && ff.FieldAt(p, 6f) != null;
        if (strip == null)
        {
            if (!on) return;
            raised = Build.Mat(new Color(0.92f, 0.92f, 0.88f), 0.1f); works = Build.Mat(new Color(0.35f, 0.75f, 0.3f), 0.1f); idle = Build.Mat(new Color(0.9f, 0.55f, 0.15f), 0.1f);
            var go = Build.Part(PrimitiveType.Cube, null, Vector3.zero, Vector3.one, raised, "Working width");
            var c = go.GetComponent<Collider>();
            if (c != null) Object.Destroy(c);
            strip = go.transform; stripLook = go.GetComponent<MeshRenderer>();
        }
        if (strip.gameObject.activeSelf != on) strip.gameObject.SetActive(on);
        if (!on) return;
        strip.SetPositionAndRotation(new Vector3(p.x, Build.GroundY(p) + 0.09f, p.z), Quaternion.Euler(0f, Vehicle.Current.Yaw, 0f));
        strip.localScale = new Vector3(w, 0.02f, 0.12f);
        if (stripLook != null) stripLook.sharedMaterial = !down ? raised : Time.time - lastTime < 0.6f ? works : idle;
    }
}
