using System;
using System.Globalization;
using UnityEngine;

/// <summary>
/// The one door for every change to crafting and gathering (co-op contract NET.md). Do() runs the change here offline and on
/// the host; on a guest it goes to the host through Send. State goes back with Crafting.Capture / Apply ("craft") and
/// GatherNodes.Capture / Apply ("gather"); text only, invariant numbers.
/// Hooking up feat/coop (NetActions / NetWorld): see docs/CRAFTING.md, about ten lines, no change in here.
/// </summary>
public static class CraftNet
{
    public static readonly string[] Actions = { "craft.start", "craft.cancel", "craft.station", "craft.sell", "craft.sharpen", "craft.water", "craft.use", "gather.hit" };
    /// <summary>Guest: sends an action to the host (action, args). Null = this co-op build cannot craft as a guest yet; nothing changes.</summary>
    public static Func<string, string[], bool> Send;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Send = null; }

    public static string I(int n) => n.ToString(CultureInfo.InvariantCulture);
    public static int PI(string[] a, int i, int d = 0) => i < a.Length && int.TryParse(a[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : d;
    public static string Arg(string[] a, int i) => a != null && i < a.Length && a[i] != null ? a[i] : "";

    /// <summary>Ask for a change. True = done, or sent to the host. A refusal shows its reason.</summary>
    public static bool Do(string action, params string[] args)
    {
        if (NetSession.IsClient)
        {
            if (Send != null && Send(action, args)) return true;
            Say("Only the farm owner can do this here");
            return false;
        }
        var p = CozyFx.Player;
        string why = Handle(p != null ? p.position : CozyFx.FarmStart, action, args);
        if (why != null) Say(why);
        return why == null;
    }

    /// <summary>Host / offline: do it for a player standing at 'from'. Null = done, else an English Loc key. Never trusts the arguments.</summary>
    public static string Handle(Vector3 from, string action, string[] a)
    {
        var c = Crafting.Instance; var g = GatherNodes.Instance;
        if (a == null) a = new string[0];
        if (action == "gather.hit") return g == null ? "Not available" : g.HandleHit(from, Arg(a, 0), Arg(a, 1) == "1");
        if (c == null) return "Not available";
        switch (action)
        {
            case "craft.start": return c.HandleStart(from, Arg(a, 0), Mathf.Clamp(PI(a, 1, 1), 1, 20));
            case "craft.cancel": return c.HandleCancel(Arg(a, 0));
            case "craft.station": return c.HandleBuild(from, Arg(a, 0));
            case "craft.sell": return c.HandleSell(Arg(a, 0), Mathf.Clamp(PI(a, 1, 1), 1, 999));
            case "craft.sharpen": return c.HandleSharpen(from, Arg(a, 0));
            case "craft.water": return c.HandleWater(from);
            case "craft.use": { int n = PI(a, 1, 1); return CraftData.Item(Arg(a, 0)) != null && n > 0 && CraftStore.Take(Arg(a, 0), n) ? null : "Not enough materials"; }
        }
        return "Not available";
    }

    public static void Say(string key) { if (!string.IsNullOrEmpty(key)) CozyFx.Alert(Loc.T(key)); }
}
