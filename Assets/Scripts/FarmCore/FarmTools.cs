using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What a tractor implement does to the ground. The vehicle side (attaching, lowering, switching implements, HUD) belongs to
/// Tractor / the vehicle code; FarmCore owns the field effect: Tractor.Work calls TractorWork every frame and the implement paints
/// the cells under its working width along the path the hitch travelled (FieldWork). Implement mass, draft and work speed come
/// from Data/FarmCore tools. Lowered is the hook for the hitch's attach / lower / fold state (default: TractorHitch InWorkPose).
/// </summary>
public static class FarmTools
{
    /// <summary>Is the implement on this tractor lowered into the ground? Set by the vehicle code (attach / lower state).</summary>
    public static Func<Tractor, bool> Lowered = DefaultLowered;
    /// <summary>The hitch (TractorHitch): an implement attached, unfolded and all the way down (it takes a second).</summary>
    public static bool DefaultLowered(Tractor t) => t != null && t.ActiveImplement != Implement.None && t.ToolDown;

    /// <summary>Number of Implement values (Tractor cycles through them).</summary>
    public static int ImplementCount => Enum.GetValues(typeof(Implement)).Length;

    private static readonly Dictionary<int, Vector3> lastDir = new Dictionary<int, Vector3>();
    private static readonly WorkContext pass = new WorkContext();   // one stroke after another, no garbage
    /// <summary>The implement also takes cells it covers by a little more than a third: small steering errors leave no gaps.</summary>
    public const float EdgeAssist = 0.15f;
    private static readonly Dictionary<int, Vector3> lastHitch = new Dictionary<int, Vector3>();
    private static readonly HashSet<int> visualsBuilt = new HashSet<int>();
    private static float lastBlockedAlert = -10f;
    public static string LastBlocked { get; private set; }
    public static int CellsWorked { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Lowered = DefaultLowered; lastHitch.Clear(); lastDir.Clear(); visualsBuilt.Clear(); lastBlockedAlert = -10f; LastBlocked = null; CellsWorked = 0; }

    public static FieldTool ToolOf(Implement i)
    {
        switch (i)
        {
            case Implement.Plow: return FieldTool.Plough;
            case Implement.Seeder: return FieldTool.Seeder;
            case Implement.Harvester: return FieldTool.Harvester;
            case Implement.Cultivator: return FieldTool.Cultivator;
            case Implement.Spreader: return FieldTool.Spreader;
            case Implement.Sprayer: return FieldTool.Sprayer;
            case Implement.Roller: return FieldTool.Roller;
            case Implement.Mulcher: return FieldTool.Mulcher;
            case Implement.Mower: return FieldTool.Mower;
            case Implement.Baler: return FieldTool.Baler;
            default: return FieldTool.None;
        }
    }

    public static Implement ImplementOf(FieldTool t)
    {
        if (t == FieldTool.None) return Implement.None;
        foreach (Implement i in Enum.GetValues(typeof(Implement))) if (i != Implement.None && ToolOf(i) == t) return i;
        return Implement.None;
    }

    public static float Width(Implement i) => i == Implement.None ? 0f : FcData.Tool(ToolOf(i)).width;
    public static float Mass(Implement i) => i == Implement.None ? 0f : i == Implement.Forks ? 250f : FcData.Tool(ToolOf(i)).mass;
    /// <summary>Pull needed while the implement works the soil (N).</summary>
    public static float Draft(Implement i) => i == Implement.None ? 0f : FcData.Tool(ToolOf(i)).draft;
    /// <summary>Highest working speed (m/s).</summary>
    public static float MaxSpeed(Implement i) => i == Implement.None || i == Implement.Forks ? 99f : FcData.Tool(ToolOf(i)).speedKmh / 3.6f;

    /// <summary>One frame of a tractor pass: paint the strip the hitch moved over since the last frame. Returns cells changed.</summary>
    public static int TractorWork(Tractor t, Implement imp, Vector3 hitch, float speed)
    {
        if (t == null) return 0;
        return Stroke(t, ToolOf(imp), hitch, imp == Implement.None ? 0f : imp == t.ActiveImplement ? t.WorkingWidth : Width(imp), speed, imp != Implement.None && Lowered(t));   // hitch: 0 when folded
    }

    /// <summary>The same for any machine (the combine's header): what lies under the tool between its last point and this one.</summary>
    public static int Stroke(Vehicle t, FieldTool tool, Vector3 hitch, float width, float speed, bool down)
    {
        var ff = FarmFields.Instance;
        if (t == null || ff == null) return 0;
        int key = t.GetInstanceID();
        if (!down) { lastHitch.Remove(key); lastDir.Remove(key); return 0; }
        if (Mathf.Abs(speed) < 0.4f) return 0;           // standing: the pass goes on from the same point (forgetting it left a row across the field at every stop)
        Vector3 last;
        if (!lastHitch.TryGetValue(key, out last)) { lastHitch[key] = hitch; return 0; }
        Vector3 step = hitch - last; step.y = 0f;
        if (step.magnitude < 0.25f) return 0;            // paint in ~25 cm steps
        lastHitch[key] = hitch;
        if (step.magnitude > 8f) { lastDir.Remove(key); return 0; }   // teleported (reset, fast travel)
        Vector3 before;
        if (!lastDir.TryGetValue(key, out before)) before = Vector3.zero;
        lastDir[key] = step;
        if (width <= 0f) return 0;
        if (ff.FieldAt(hitch, width) == null && ff.FieldAt(last, width) == null) return 0;
        ff.Prepare(pass, tool, false);
        pass.prevDir = before; pass.tidy = tool == FieldTool.Harvester || tool == FieldTool.Mower;
        Vector3 from = last, to = hitch;                  // let down just inside the edge, or lifted just before it: the strip still runs to the edge
        var on = ff.FieldAt(hitch, width);
        if (on != null)
        {
            Vector3 run = step.normalized * Mathf.Max(0.9f, on.cellSize * 0.75f);
            if (before == Vector3.zero && on.Contains(last) && !on.Contains(last - run)) from = last - run;
            if (on.Contains(hitch) && !on.Contains(hitch + run)) to = hitch + run;
        }
        var ctx = ff.Work(tool, from, to, width + EdgeAssist * 2f, false, true, pass);
        FieldPass.Worked(t, ctx); if (ctx.cells > 0) { FarmFx.Working(t, tool, hitch, width); if (TyreMarks.Instance != null && Tills(tool)) TyreMarks.Instance.Wipe(last, hitch, width); }
        CellsWorked += ctx.cells;
        LastBlocked = ctx.blocked;
        if (ctx.blocked != null && ctx.cells == 0 && Time.time - lastBlockedAlert > 4f)
        {
            lastBlockedAlert = Time.time;
            FcText.Say(FcText.R(ctx.blocked));
        }
        return ctx.cells;
    }

    private static bool Tills(FieldTool t) => t == FieldTool.Plough || t == FieldTool.Cultivator || t == FieldTool.Seeder || t == FieldTool.Roller;

    /// <summary>Forget the tractor's last hitch point (implement switched, vehicle reset).</summary>
    public static void ResetPass(Vehicle t) { if (t == null) return; lastHitch.Remove(t.GetInstanceID()); lastDir.Remove(t.GetInstanceID()); }

    /// <summary>Is the tractor's hitch over a field?</summary>
    public static bool OverField(Vector3 hitch) => FarmFields.Instance != null && FarmFields.Instance.OnField(hitch);

    // ------------------------------------------------------------------ visuals of the FarmCore implements

    /// <summary>Simple models for the implements the vehicle spawner doesn't build (cultivator, spreader, sprayer, roller, mulcher, mower, baler).</summary>
    public static void EnsureVisuals(Tractor t)
    {
        if (t == null || t.hitch == null || !visualsBuilt.Add(t.GetInstanceID())) return;
        var steel = Build.Mat(new Color(0.55f, 0.56f, 0.58f), 0.6f, 0.6f);
        var paint = Build.Mat(new Color(0.85f, 0.18f, 0.12f), 0.45f);

        float cw = Width(Implement.Cultivator), mw = Width(Implement.Mower);   // what you see is what it works
        var cult = Root(t, "Cultivator");
        Build.Part(PrimitiveType.Cube, cult, new Vector3(0, -0.15f, 0.3f), new Vector3(cw, 0.12f, 0.12f), paint, "Frame");
        Build.Part(PrimitiveType.Cube, cult, new Vector3(0, -0.15f, -0.3f), new Vector3(cw, 0.12f, 0.12f), paint, "Frame");
        for (int i = 0, n = Mathf.Max(5, Mathf.RoundToInt(cw / 0.45f)); i < n; i++) Build.Part(PrimitiveType.Cube, cult, new Vector3(-cw * 0.5f + (i + 0.5f) * cw / n, -0.45f, (i % 2) * 0.6f - 0.3f), new Vector3(0.05f, 0.5f, 0.08f), steel, "Tine");
        var spread = Root(t, "Spreader");
        FarmImplements.Spreader(spread);
        var spray = Root(t, "Sprayer"); FarmImplements.Sprayer(spray, 12f);
        var roll = Root(t, "Roller"); FarmImplements.Roller(roll, Mathf.Clamp(Width(Implement.Roller), 1.6f, 3.4f));
        var mulch = Root(t, "Mulcher"); FarmImplements.Mulcher(mulch, Mathf.Clamp(Width(Implement.Mulcher), 1.6f, 3.2f));
        var mow = Root(t, "Mower"); FarmImplements.Mower(mow, Mathf.Clamp(mw, 1.4f, 3.4f));
        var baler = Root(t, "Baler"); FarmImplements.Baler(baler);
        var forks = Root(t, "Forks"); FarmImplements.Forks(forks);
        foreach (var r in t.hitch.GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = 7;
        t.RegisterVisual(Implement.Cultivator, cult.gameObject);
        t.RegisterVisual(Implement.Spreader, spread.gameObject);
        t.RegisterVisual(Implement.Sprayer, spray.gameObject);
        t.RegisterVisual(Implement.Roller, roll.gameObject);
        t.RegisterVisual(Implement.Mulcher, mulch.gameObject);
        t.RegisterVisual(Implement.Mower, mow.gameObject);
        t.RegisterVisual(Implement.Baler, baler.gameObject);
        t.RegisterVisual(Implement.Forks, forks.gameObject);
    }

    private static Transform Root(Tractor t, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(t.hitch, false);
        return go.transform;
    }
}
