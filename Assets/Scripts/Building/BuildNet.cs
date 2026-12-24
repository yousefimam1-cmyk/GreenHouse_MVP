using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Co-op for building. The host owns the parts: every change is one call of Act(who, action, args), run on the host (or
/// offline); a guest only sends it ("BE"). The host answers with small events ("BS" +, -, ~) and the whole state ("BS" s)
/// for late joiners and when a guest's count or checksum differs. Capture / Apply / OnEvent / Act have the shape NET.md
/// asks for, so the co-op layer can take over the transport.
/// </summary>
public static class BuildNet
{
    public const string Edit = "BE", State = "BS";
    private static readonly List<int> gone = new List<int>();
    private static readonly HashSet<int> changed = new HashSet<int>();
    private static float check;
    /// <summary>Host: something without a part changed (a camp was claimed): send an event at the next chance.</summary>
    public static bool HostMessagesSoon;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { gone.Clear(); changed.Clear(); check = 0f; HostMessagesSoon = false; LastReply = ""; }

    /// <summary>English Loc key of the host's last refusal ("" = none), shown by the build panel on a guest.</summary>
    public static string LastReply = "";

    public static string F(float v) => NetProtocol.F(v);
    private static string A(string[] a, int i) => a != null && i < a.Length ? a[i] ?? "" : "";
    private static float N(string[] a, int i) => NetProtocol.PF(A(a, i));
    private static int I(string[] a, int i) => NetProtocol.PI(A(a, i));

    /// <summary>From input code, the same offline, on the host and on a guest. Null = done (or sent), else an English Loc key.</summary>
    public static string Do(string action, params string[] args)
    {
        if (NetSession.IsClient)
        {
            var f = new List<string> { action }; f.AddRange(args);
            NetSession.Backend.SendToHost(NetProtocol.Make(Edit, f.ToArray()), true);
            return null;
        }
        return Act("", action, args);
    }

    /// <summary>The one place where the farm's buildings change. who = "" for the farm's owner, else the guest. Never trusts the arguments.</summary>
    public static string Act(string who, string action, string[] a)
    {
        var b = Buildings.Instance;
        if (b == null) return "Not possible here";
        var s = b.Site;
        int n;
        if (who.Length > 0 && (action == "remove" || action == "move") && !Owns(s, I(a, 0), who, action == "remove")) return "Only its builder or the farm's owner can do that";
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

    public static string Capture() => Buildings.Instance == null ? "" : BuildCodec.Encode(Buildings.Instance.Site.Pieces.Values) + "|" + Buildings.Instance.CampsOwned();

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

    /// <summary>Host: messages to send now. force = somebody joined.</summary>
    public static List<string> HostMessages(float dt, bool force)
    {
        var l = new List<string>(); var b = Buildings.Instance;
        if (b == null) return l;
        if (force) { gone.Clear(); changed.Clear(); l.Add(NetProtocol.Make(State, "s", Capture())); return l; }
        if (gone.Count > 0 || changed.Count > 0 || HostMessagesSoon)
        {
            var parts = new List<BuildPiece>(); foreach (var u in changed) if (b.Site.Pieces.TryGetValue(u, out var p)) parts.Add(p);
            l.Add(NetProtocol.Make(State, "e", string.Join(",", gone.ConvertAll(x => NetProtocol.I(x)).ToArray()), BuildCodec.Encode(parts), b.CampsOwned()));
            gone.Clear(); changed.Clear(); HostMessagesSoon = false;
        }
        check -= dt;
        if (check <= 0f) { check = 5f; l.Add(NetProtocol.Make(State, "c", NetProtocol.I(Checksum(b.Site)))); }
        return l;
    }

    /// <summary>Host: a guest's message. True when it was for building. reply = what to tell that guest (English Loc key, detail) or null.</summary>
    public static bool HostReceive(string who, string[] p, out string reply)
    {
        reply = null;
        if (p[0] != Edit) return false;
        string action = NetProtocol.Field(p, 1);
        if (action == "sync") { reply = NetProtocol.Make(State, "s", Capture()); return true; }
        var args = new string[Mathf.Max(0, p.Length - 2)];
        System.Array.Copy(p, 2, args, 0, args.Length);
        string why = Act(string.IsNullOrEmpty(who) ? "guest" : who, action, args);
        if (why != null) reply = NetProtocol.Make(State, "r", why, Buildings.Instance != null ? Buildings.Instance.Site.LastDetail ?? "" : "");
        return true;
    }

    /// <summary>Guest: a message from the host. True when it was for building.</summary>
    public static bool ClientReceive(string[] p)
    {
        if (p[0] != State) return false;
        var b = Buildings.Instance;
        if (b == null) return true;
        string kind = NetProtocol.Field(p, 1);
        if (kind == "s") Apply(NetProtocol.Field(p, 2));
        else if (kind == "e") OnEvent(NetProtocol.Field(p, 2), NetProtocol.Field(p, 3), NetProtocol.Field(p, 4));
        else if (kind == "c") { if (NetProtocol.PI(NetProtocol.Field(p, 2)) != Checksum(b.Site)) NetSession.Backend.SendToHost(NetProtocol.Make(Edit, "sync"), true); }
        else if (kind == "r") { LastReply = BuildText.Reason(NetProtocol.Field(p, 2), NetProtocol.Field(p, 3)); BuildText.Say(LastReply); }
        return true;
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
