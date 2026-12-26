using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Co-op for building. The host owns the parts: every change is one call of Act(who, action, args), run on the host (or
/// offline); a guest asks through NetActions "build.&lt;action&gt;" (CoopMaking registers them with the level each one needs).
/// The result goes to everyone as section "build": small events at once, the whole state for late joiners.
/// </summary>
public static class BuildNet
{
    public static readonly string[] Actions = { "place", "move", "remove", "upgrade", "repair", "door", "undo", "redo", "plan", "camp" };
    private static readonly List<int> gone = new List<int>();
    private static readonly HashSet<int> changed = new HashSet<int>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { gone.Clear(); changed.Clear(); campsChanged = false; captured = null; }

    private static bool campsChanged;
    /// <summary>A camp was claimed: tell the guests.</summary>
    public static void NoteCamps() => campsChanged = true;

    public static string F(float v) => NetProtocol.F(v);
    private static string A(string[] a, int i) => a != null && i < a.Length ? a[i] ?? "" : "";
    private static float N(string[] a, int i) => NetProtocol.PF(A(a, i));
    private static int I(string[] a, int i) => NetProtocol.PI(A(a, i));

    /// <summary>From input code, the same offline, on the host and on a guest. Null = done (or sent), else an English Loc key.</summary>
    public static string Do(string action, params string[] args)
    {
        if (NetSession.IsClient) { NetActions.Do("build." + action, args); return null; }   // the host answers with the section or a reason
        return Act("", action, args);
    }

    public const float GuestReach = 40f;

    /// <summary>Host: a guest's action (also the local player's through NetActions). Partners may change what others built.</summary>
    public static string ForGuest(NetActor who, string action, string[] a)
    {
        var b = Buildings.Instance;
        if (b == null) return "Not possible here";
        if (who.IsLocal) return Act("", action, a);
        // no building across the map: where the part goes (or stands) must be near the guest
        Vector3 at = who.Position; int first = action == "place" ? 3 : action == "move" || action == "plan" ? 1 : -1;
        if (first >= 0) at = new Vector3(N(a, first), who.Position.y, N(a, first + 2));
        else if (action != "undo" && action != "redo" && action != "camp" && b.Site.Pieces.TryGetValue(I(a, 0), out var p)) at = new Vector3(p.pos.x, who.Position.y, p.pos.z);
        if (!((at - who.Position).sqrMagnitude < GuestReach * GuestReach)) return "Too far away";
        string name = string.IsNullOrEmpty(who.Name) ? "guest" : who.Name;
        string why = Act(name, action, a, who.Level >= NetPermission.Partner);
        if (why == null || !why.Contains("{0}")) return why;
        return why.StartsWith("Not enough") ? "Not enough materials" : "Not possible here";   // the guest's own preview already showed the number
    }

    /// <summary>The one place where the farm's buildings change. who = "" for the farm's owner, else the guest. Never trusts the arguments.</summary>
    public static string Act(string who, string action, string[] a, bool any = false)
    {
        var b = Buildings.Instance;
        if (b == null) return "Not possible here";
        var s = b.Site;
        int n;
        if (who.Length > 0 && !any && (action == "remove" || action == "move") && !Owns(s, I(a, 0), who, action == "remove")) return "Only its builder or the farm's owner can do that";
        switch (action)
        {
            case "place":   // part, style, material, x, y, z, yaw
            {
                var p = Read(a); if (p == null) return "Not possible here";
                s.Fit(p);
                return s.Place(p, who);
            }
            case "move":    // uid, x, y, z, yaw
            {
                if (!s.Pieces.TryGetValue(I(a, 0), out var old)) return "Aim at something you built";
                var p = old.Copy(); p.pos = new Vector3(N(a, 1), N(a, 2), N(a, 3)); p.yaw = Mathf.Repeat(N(a, 4), 360f);
                s.Fit(p);
                return s.Move(old.uid, p, who);
            }
            case "remove": return s.Remove(I(a, 0), who, out n);
            case "upgrade": return s.Upgrade(I(a, 0), A(a, 1) == "all", who, out n);
            case "repair": return s.Repair(I(a, 0), A(a, 1) == "all", out n);
            case "door": s.Toggle(I(a, 0)); return null;
            case "undo": return s.Undo(who);
            case "redo": return s.Redo(who);
            case "plan":    // code, x, y, z, yaw, lift
            {
                var plan = BuildCodec.FromCode(A(a, 0));
                if (plan == null) return "This blueprint code is not valid";
                return s.PlacePlan(s.Lay(plan, new Vector3(N(a, 1), N(a, 2), N(a, 3)), Mathf.Repeat(N(a, 4), 360f), Mathf.Clamp(N(a, 5), -2f, 3f)), who);
            }
            case "camp": return b.ClaimCamp(A(a, 0));
            default: return "Not possible here";
        }
    }

    /// <summary>A guest may take down or move only what they built (and only when nothing of others falls with it).</summary>
    private static bool Owns(BuildSite s, int uid, string who, bool falling)
    {
        if (!s.Pieces.TryGetValue(uid, out var p)) return true;   // answered below
        if (p.owner != who) return false;
        if (falling) foreach (var f in s.WouldFall(uid)) if (f.owner != who) return false;
        return true;
    }

    private static BuildPiece Read(string[] a)
    {
        var d = BuildData.Find(A(a, 0));
        if (d == null) return null;
        return new BuildPiece { def = d, kit = I(a, 1) & 1, tier = d.Tiered ? Mathf.Clamp(I(a, 2), 0, BuildData.Tiers - 1) : 1, pos = new Vector3(N(a, 3), N(a, 4), N(a, 5)), yaw = Mathf.Repeat(N(a, 6), 360f) };
    }

    // ------------------------------------------------------------------ state: whole, and small changes

    private static string captured; private static int capturedVersion; private static string capturedCamps;
    public static string Capture()
    {
        var b = Buildings.Instance;
        if (b == null) return "";
        string camps = b.CampsOwned();
        if (captured != null && capturedVersion == b.Site.Version && capturedCamps == camps && b.Site == capturedSite) return captured;   // asked every 2 seconds: only made when something changed
        capturedVersion = b.Site.Version; capturedCamps = camps; capturedSite = b.Site;
        return captured = BuildCodec.Encode(b.Site.Ordered()) + "|" + camps;
    }
    private static BuildSite capturedSite;

    /// <summary>Make the buildings equal to a captured state; the same state twice changes nothing.</summary>
    public static bool Apply(string data)
    {
        var b = Buildings.Instance;
        if (b == null || data == null) return false;
        int bar = data.IndexOf('|');
        var l = BuildCodec.Decode(bar >= 0 ? data.Substring(0, bar) : data);
        if (l == null) return false;
        var s = b.Site; var keep = new HashSet<int>();
        foreach (var p in l)
        {
            keep.Add(p.uid);
            if (!s.Pieces.TryGetValue(p.uid, out var o) || !Same(o, p)) s.Put(p);
        }
        foreach (var uid in new List<int>(s.Pieces.Keys)) if (!keep.Contains(uid)) s.Drop(uid);
        s.Resolve(null);
        if (bar >= 0) b.SetCampsOwned(data.Substring(bar + 1));
        return true;
    }

    private static bool Same(BuildPiece a, BuildPiece b) => a.def == b.def && a.kit == b.kit && a.tier == b.tier && a.open == b.open && a.grounded == b.grounded && Mathf.Abs(a.hp - b.hp) < 1.01f && (a.pos - b.pos).sqrMagnitude < 1e-5f && Mathf.Abs(Mathf.DeltaAngle(a.yaw, b.yaw)) < 0.06f && Mathf.Abs(a.ext - b.ext) < 0.006f;

    /// <summary>Host: remember a change for the next send (called by Buildings).</summary>
    public static void Note(BuildPiece p, bool? added)
    {
        if (!NetSession.IsHost) { gone.Clear(); changed.Clear(); return; }
        if (added == false) { gone.Add(p.uid); changed.Remove(p.uid); } else { changed.Add(p.uid); gone.Remove(p.uid); }
    }

    /// <summary>The same on every machine for the same parts.</summary>
    public static int Checksum(BuildSite s)
    {
        int h = s.Pieces.Count;
        foreach (var p in s.Pieces.Values) unchecked { h += (p.uid * 397) ^ (p.def.index * 31 + p.tier * 7 + p.kit * 3 + (p.open ? 1 : 0)) ^ (Mathf.RoundToInt(p.pos.x * 10f) * 73856093) ^ (Mathf.RoundToInt(p.pos.z * 10f) * 19349663); }
        return h;
    }

    /// <summary>Host, every frame: send what changed as one small event.</summary>
    public static void Flush()
    {
        var b = Buildings.Instance;
        if (b == null || !NetSession.IsHost || (gone.Count == 0 && changed.Count == 0 && !campsChanged)) return;
        NetWorld.Event("build", TakeEvent());
        NetWorld.Settled("build");
    }

    /// <summary>"removed ids|changed parts|camps" and forget them.</summary>
    public static string TakeEvent()
    {
        var b = Buildings.Instance; var parts = new List<BuildPiece>();
        foreach (var u in changed) if (b.Site.Pieces.TryGetValue(u, out var p)) parts.Add(p);
        string e = string.Join(",", gone.ConvertAll(x => NetProtocol.I(x)).ToArray()) + "|" + BuildCodec.Encode(parts) + "|" + b.CampsOwned();
        gone.Clear(); changed.Clear(); campsChanged = false;
        return e;
    }

    public static void OnEvent(string removed, string parts, string camps)
    {
        var b = Buildings.Instance;
        foreach (var u in (removed ?? "").Split(',')) if (u.Length > 0) b.Site.Drop(NetProtocol.PI(u));
        var l = BuildCodec.Decode(parts);
        if (l != null) foreach (var p in l) b.Site.Put(p);
        b.Site.Resolve(null);
        b.SetCampsOwned(camps);
    }
}

/// <summary>Texts of building: English keys, Arabic in Resources/Data/Loc/89b_building.json.</summary>
public static class BuildText
{
    public static string R(string en) => Loc.Raw(en);
    /// <summary>A refusal with its number or material, translated (not shaped).</summary>
    public static string Reason(string key, string detail)
    {
        string t = Loc.Raw(key);
        return t.Contains("{0}") ? t.Replace("{0}", detail ?? "") : t;
    }
    public static void Say(string translated) { if (!string.IsNullOrEmpty(translated) && UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(Loc.Display(translated)); }
    public static string Bill(Dictionary<string, int> bill)
    {
        if (BuildWallet.Free) return Loc.Raw("Free");
        if (!BuildWallet.UsesItems) return BuildData.Riyals(bill).ToString("N0") + " " + Loc.Raw("SAR");
        var sb = new System.Text.StringBuilder();
        foreach (var kv in bill)
        {
            int have = BuildWallet.Count(kv.Key);
            if (sb.Length > 0) sb.Append(" · ");
            if (have < kv.Value) sb.Append("<color=#E8684A>");
            sb.Append(BuildData.ItemName(kv.Key)).Append(' ').Append(have).Append('/').Append(kv.Value);
            if (have < kv.Value) sb.Append("</color>");
        }
        return sb.ToString();
    }
}
