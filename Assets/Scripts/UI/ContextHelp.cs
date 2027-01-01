using System.Collections.Generic;
using System.Text;

/// <summary>
/// Farming-Simulator-style context help box (top-left of the HUD): the keys that matter right now, for the device in
/// use - on foot, in the truck, or in the tractor with its implement (attach / lower / fold, with the implement in reach
/// named). Lines are translated and already carry the device's button labels (Glyphs). Settings > Game > Help hints hides it.
/// </summary>
public static class ContextHelp
{
    public enum Context { OnFoot, Truck, Tractor }

    public static Context Current => Vehicle.Current is Tractor ? Context.Tractor : Vehicle.Current != null ? Context.Truck : Context.OnFoot;

    /// <summary>Title of the box for the current context (translated).</summary>
    public static string Title()
    {
        switch (Current)
        {
            case Context.Tractor: return UiText.T("Tractor");
            case Context.Truck: return UiText.T("Farm truck");
            default: return UiText.T("On foot");
        }
    }

    public static List<string> Lines()
    {
        var lines = new List<string>();
        bool pad = GameInput.UsingGamepad;
        var v = Vehicle.Current;
        if (v is Tractor t)
        {
            if (t.ActiveImplement == Implement.None)
            {
                var near = ParkedImplement.Nearest(t.HitchPoint, Tractor.AttachRange);
                if (near != null) lines.Add(Hi(G(pad ? "Hold [Q] Attach" : "[Q] Attach") + ": " + Loc.Display(Tractor.ImplementName(near.kind))));
                else lines.Add(G("Reverse up to an implement in the yard to attach it"));
            }
            else
            {
                string name = Loc.Display(Tractor.ImplementName(t.ActiveImplement));
                lines.Add((t.ImplementLowered ? G("[V] Raise") : Hi(G("[V] Lower"))) + ": " + name);
                if (!pad) lines.Add(G(t.ImplementFolded ? "Hold [V] Unfold" : "Hold [V] Fold"));
                lines.Add(G(pad ? "Hold [Q] Detach" : "[Q] Detach"));
                if (!pad) lines.Add(G("Hold [X] Look back at the tool"));
            }
            if (DriverHint(t)) lines.Add(Hi(G("[J] Hired driver goes on here")));
            AddDriving(lines, pad);
        }
        else if (v != null)
        {
            lines.Add(G("[Space] Brake"));
            AddDriving(lines, pad);
        }
        else
        {
            lines.Add(G("[E] Interact / get in"));
            if (!pad) lines.Add(G("[Tab] Get into the nearest vehicle"));
            lines.Add(G("[N] Map   [P] Menu"));
            lines.Add(G("[I] Inventory   [O] Stats   [V] View"));
            lines.Add(G("[H] Help   [L] Arabic   [T] Training"));
        }
        return lines;
    }

    private static void AddDriving(List<string> lines, bool pad)
    {
        var v = Vehicle.Current;
        if (v != null && !v.Drive.EngineOn) lines.Add(Hi(G("[F] Start engine")));
        lines.Add(G("[Y] Cruise   [Plus] / [Minus] Speed"));
        lines.Add(G("[Z] 4WD / diff lock   [Slash] GPS line"));
        if (!pad) lines.Add(G("[Tab] Switch vehicle"));
        lines.Add(G("[C] Camera   [H] Horn   [L] Lights"));
        if (v != null && (v.Trailer != null || (v.CanTow && UnityEngine.Mathf.Abs(v.Speed) < 1.5f && VehicleTrailer.Nearest(v.TowPoint, Vehicle.HitchRange) != null))) lines.Add(Hi(G(v.Trailer != null ? "[B] Leave trailer" : "[B] Hitch trailer")));
        lines.Add(G("[E] Get out   [R] Reset"));
        if (v != null && v.AtWorkshop && v.NeedsRepair) lines.Add(Hi(G("[R] Repair")));
    }

    // ---------------------------------------------------------------- the short list on the HUD

    public const int MostRows = 4;
    public struct Line { public string key, text; }
    private static readonly List<Line> now = new List<Line>();

    /// <summary>A key and one or two words. Not when the prompt at the bottom already names this key.</summary>
    private static void Key(string token, string text, string prompt)
    {
        string k = Glyphs.Apply(token);
        if (now.Count < MostRows && (prompt == null || prompt.IndexOf(k, System.StringComparison.Ordinal) < 0)) now.Add(new Line { key = k, text = UiText.T(text) });
    }

    /// <summary>The keys that do something right now, the most useful first. prompt = the button prompt on the screen (or null).</summary>
    public static List<Line> Now(string prompt)
    {
        now.Clear();
        bool pad = GameInput.UsingGamepad;
        var v = Vehicle.Current;
        if (v is Tractor t)
        {
            if (!t.Drive.EngineOn) Key("[F]", "Start engine", prompt);
            if (t.ActiveImplement != Implement.None)
            {
                if (!pad) Key("[V]", t.ImplementLowered ? "Raise tool" : "Lower tool", prompt); else Key("[Q]", t.ImplementLowered ? "Raise tool" : "Lower tool", prompt);
                if (DriverHint(t)) Key("[J]", "Hire driver", prompt);
                if (!pad && UnityEngine.Mathf.Abs(v.Speed) < 1.5f) Key("[Q]", "Detach tool", prompt);
            }
            else if (ParkedImplement.Nearest(t.HitchPoint, Tractor.AttachRange) != null) Key("[Q]", "Attach tool", prompt);
        }
        else if (v != null)
        {
            if (!v.Drive.EngineOn) Key("[F]", "Start engine", prompt);
            if (!pad && v.Trailer != null && UnityEngine.Mathf.Abs(v.Speed) < 1.5f) Key("[B]", "Leave trailer", prompt);
        }
        if (v != null)
        {
            if (UnityEngine.Mathf.Abs(v.Speed) > 3f) Key("[Y]", "Cruise", prompt);
            else Key("[E]", "Get out", prompt);
            return now;
        }
        var life = PlayerLife.Instance;
        if (life != null && life.Tool != HandTool.Hands) Key("[Z]", "Use tool", prompt);
        Key("[N]", "Map", prompt);
        Key("[P]", "Menu", prompt);
        if (!pad) Key("[Alt]", "Details", prompt); else Key("[D-pad left]", "Details", prompt);
        return now;
    }

    private static string G(string key) => Glyphs.Apply(UiText.T(key));
    private static string Hi(string s) => "<color=#FFC24D>" + s + "</color>";

    /// <summary>
    /// The one short prompt for the vehicle you are in, or null: engine off, repair at the workshop, an implement in reach.
    /// On foot the prompt is the interactable under the crosshair (InteractionController.CurrentPrompt); without one: getting off, or the tree you look at.
    /// </summary>
    public static string Prompt()
    {
        var v = Vehicle.Current;
        if (v == null) return AnimalRide.Prompt ?? BorrowedCar.Prompt ?? TreeNames.Line;
        if (v.Fuel <= 0.01f) return G("[R] Tow to the loading bay");
        if (!v.Drive.EngineOn) return G("[F] Start engine");
        if (v.AtWorkshop && v.NeedsRepair) return G("[R] Repair");
        if (v.Trailer == null && v.CanTow && UnityEngine.Mathf.Abs(v.Speed) < 1.5f && VehicleTrailer.Nearest(v.TowPoint, Vehicle.HitchRange) != null) return G("[B] Hitch trailer");
        if (v is Tractor t && t.ActiveImplement == Implement.None)
        {
            var near = ParkedImplement.Nearest(t.HitchPoint, Tractor.AttachRange);
            if (near != null) return G(GameInput.UsingGamepad ? "Hold [Q] Attach" : "[Q] Attach") + ": " + Loc.Display(Tractor.ImplementName(near.kind));
        }
        if (v is Tractor t2 && UnityEngine.Mathf.Abs(v.Speed) < 0.5f && DriverHint(t2)) return G("[J] Hired driver goes on here");
        return FuelGuide.Active ? FuelGuide.Hint : null;
    }

    private static float hintAt = -10f; private static bool hint;
    /// <summary>A field with work left is under the tractor (asked every frame, looked up once a second).</summary>
    private static bool DriverHint(Tractor t)
    {
        float now = UnityEngine.Time.unscaledTime;
        if (now - hintAt < 1f && now >= hintAt) return hint;
        hintAt = now;
        FarmField f;
        return hint = FieldDriver.Offer(t, out f) != FieldTool.None && f != null;
    }

    /// <summary>The full controls list text (no longer on the HUD).</summary>
    public static string Text()
    {
        var sb = new StringBuilder();
        sb.Append("<color=#8CD95A><b>").Append(Title()).Append("</b></color>");
        foreach (var l in Lines()) sb.Append('\n').Append(l);
        return sb.ToString();
    }
}
