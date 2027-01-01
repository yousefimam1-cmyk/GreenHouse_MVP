using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Low on fuel (15 %, again at 5 %): the map marker and the GPS line go to the nearest station by road, with its name and
/// distance. It ends on filling up or when dismissed, and gives the player's own marker back. Local to each player.
/// </summary>
public static class FuelGuide
{
    public const float Low = 0.15f, VeryLow = 0.05f;

    public struct Spot { public Vector3 pos; public string nameEn, nameAr; }

    public static bool Active { get; private set; }
    public static Spot Target { get; private set; }
    public static float Metres { get; private set; }

    private static Vehicle vehicle;
    private static int warned;              // 1 = told at 15 %, 2 = at 5 %
    private static Vector3? kept; private static WorldPoi keptPoi;
    private static Vector3 mark;
    private static float next;
    private static WorldLayout layout;
    private static FuelStations.Map map;
    private static readonly List<Spot> spots = new List<Spot>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Active = false; vehicle = null; warned = 0; kept = null; keptPoi = null; layout = null; map = null; spots.Clear(); HudLines.Status.Remove(Line); }

    /// <summary>Every place that sells fuel at the pumps: the highway station, the roadside ones and the town's.</summary>
    public static List<Spot> Spots()
    {
        var w = OpenWorld.Instance;
        if (w == null || w.Layout == null) { spots.Clear(); layout = null; map = null; return spots; }
        if (w.Layout == layout) return spots;
        layout = w.Layout; spots.Clear(); Active = false; kept = null; keptPoi = null; warned = 0;
        var f = layout.Poi("fuel");
        if (f != null) spots.Add(new Spot { pos = f.pos, nameEn = f.nameEn, nameAr = f.nameAr });
        foreach (var s in layout.Fuels) spots.Add(new Spot { pos = s.pos, nameEn = s.nameEn, nameAr = s.nameAr });
        if (w.Town != null && w.Town.fuel != null) spots.Add(new Spot { pos = w.Town.fuel.position, nameEn = "Town fuel station", nameAr = "محطة البلدة" });
        var at = new List<Vector3>(); foreach (var s in spots) at.Add(s.pos);
        map = new FuelStations.Map(layout, at);
        return spots;
    }

    /// <summary>Index of the nearest station by road from p (-1 = none).</summary>
    public static int Nearest(Vector3 p, out float metres)
    {
        metres = float.MaxValue;
        return Spots().Count == 0 ? -1 : map.Nearest(p, out metres);
    }

    public static void Tick(Vehicle v)
    {
        if (v == null || Spots().Count == 0) return;
        float part = v.Fuel / Mathf.Max(1f, v.fuelCapacity);
        int level = part <= VeryLow ? 2 : part <= Low ? 1 : 0;
        if (v != vehicle) { Stop(); vehicle = v; warned = 0; }
        if (level == 0) { Stop(); warned = 0; return; }
        var wm = WorldMap.Instance;
        if (level > warned)
        {
            warned = level;
            Start(v);
            string msg = level == 2 ? Loc.T("Fuel almost empty - refill now") : Loc.T("Fuel low - time to refill");
            if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(msg + "\n" + Loc.T("The nearest fuel is marked on the map"));
        }
        if (!Active) return;
        // the player placed or removed a marker: theirs stands (arriving removes ours, that is not a choice)
        if (wm != null && wm.Waypoint.HasValue && Flat(wm.Waypoint.Value - mark).sqrMagnitude > 1f) { Active = false; return; }
        bool gone = wm != null && !wm.Waypoint.HasValue;
        if (gone && Flat(v.transform.position - mark).magnitude > WorldMap.ReachedRadius * 5f) { wm.SetWaypoint(mark); gone = false; }
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + 0.5f;
        int i = Nearest(v.transform.position, out float m);
        if (i < 0) return;
        // another station only when it is clearly nearer: the marker must not hop
        if (Flat(spots[i].pos - Target.pos).sqrMagnitude > 1f)
        {
            float now = RoadTo(v.transform.position, Target.pos);
            if (m < now - 150f) Point(spots[i]); else m = now;
        }
        Metres = m;
    }

    private static float RoadTo(Vector3 from, Vector3 to) => new FuelStations.Map(layout, new List<Vector3> { to }).Nearest(from, out float d) < 0 ? float.MaxValue : d;

    private static void Start(Vehicle v)
    {
        int i = Nearest(v.transform.position, out float m);
        if (i < 0) return;
        var wm = WorldMap.Instance;
        if (!Active && wm != null) { kept = wm.Waypoint; keptPoi = wm.WaypointPoi; }
        if (!Active) { Active = true; HudLines.Status.Remove(Line); HudLines.Status.Add(Line); HudLines.Now(Line, 45); }
        Metres = m; next = 0f;
        Point(spots[i]);
    }

    private static void Point(Spot s)
    {
        Target = s; mark = s.pos;
        if (WorldMap.Instance != null) WorldMap.Instance.SetWaypoint(s.pos);
    }

    public static void Dismiss() => Stop();

    /// <summary>End the guidance and put the player's own marker back.</summary>
    private static void Stop()
    {
        if (!Active) return;
        Active = false;
        HudLines.Status.Remove(Line);
        var wm = WorldMap.Instance;
        bool ours = wm != null && (!wm.Waypoint.HasValue || Flat(wm.Waypoint.Value - mark).sqrMagnitude <= 1f);
        if (ours) { if (kept.HasValue) wm.SetWaypoint(kept.Value, keptPoi); else wm.ClearWaypoint(); }
        kept = null; keptPoi = null;
    }

    /// <summary>Backspace (a button on the phone) or B on a pad puts the guidance away; true = the press is used up.</summary>
    public static bool TryDismiss()
    {
        if (!Active) return false;
        var kb = Keyboard.current; var pad = Gamepad.current;
        if (!(kb != null && kb.backspaceKey.wasPressedThisFrame || pad != null && pad.buttonEast.wasPressedThisFrame)) return false;
        Dismiss();
        return true;
    }

    private static string Line()
    {
        if (!Active) return null;
        return "<color=#FF6B5B>" + Loc.Display(Loc.Pick(Loc.Raw(Target.nameEn), Target.nameAr) + ": " + WorldMap.Metres(Metres)) + "</color>";
    }

    /// <summary>The button that puts the guidance away.</summary>
    public static string Hint => Glyphs.Apply(Loc.T(GameInput.UsingGamepad ? "[Esc] Hide fuel guide" : "[Backspace] Hide fuel guide"));

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
}
