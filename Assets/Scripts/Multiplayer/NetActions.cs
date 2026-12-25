using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>What a player may do on this farm. The host decides per player; the higher ones include the lower ones.</summary>
public enum NetPermission { Visitor = 0, Helper = 1, Partner = 2, Host = 3 }

/// <summary>Who asked for an action (the local player offline and on the host).</summary>
public struct NetActor
{
    public ulong Id;
    public string Name;
    public NetPermission Level;
    public Vector3 Position;
    public bool IsLocal;
}

/// <summary>
/// Actions that change the farm, by name. Input code calls Do() the same way offline, as host and as guest: the handler
/// runs at once offline and on the host, a guest's call is sent to the host and runs there if their permission allows it.
/// Contract for other systems: docs in plan NET.md. Handlers return null when done, or an English Loc key that is shown
/// to the player who asked.
/// </summary>
public static class NetActions
{
    private class Def { public NetPermission need; public Func<NetActor, string[], string> run; public float perSecond; }
    private static readonly Dictionary<string, Def> all = new Dictionary<string, Def>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => all.Clear();

    public static void Register(string id, NetPermission need, Func<NetActor, string[], string> handler, float perSecond = 10f)
    {
        if (string.IsNullOrEmpty(id) || handler == null) return;
        all[id] = new Def { need = need, run = handler, perSecond = perSecond };
    }

    public static void Unregister(string id) => all.Remove(id ?? "");
    public static bool Known(string id) => all.ContainsKey(id ?? "");
    public static float PerSecond(string id) { Def d; return all.TryGetValue(id ?? "", out d) ? d.perSecond : 0f; }

    /// <summary>Ask for an action. True when it was done here or sent to the host.</summary>
    public static bool Do(string id, params string[] args)
    {
        args = args ?? new string[0];
        var mp = MultiplayerManager.Instance;
        if (NetSession.IsClient)
        {
            Def d;
            if (mp != null && all.TryGetValue(id ?? "", out d) && mp.MyLevel < d.need) { NetSession.Alert(NoPermission); return false; }
            var f = new string[args.Length + 1];
            f[0] = id;
            for (int i = 0; i < args.Length; i++) f[i + 1] = NetText.Escape(args[i]);
            NetSession.Backend.SendToHost(NetProtocol.Make(NetProtocol.Action, f), true);
            return true;
        }
        string why = Run(mp != null ? mp.LocalActor() : new NetActor { Level = NetPermission.Host, IsLocal = true, Name = "" }, id, args);
        if (why != null) NetSession.Alert(why);
        return why == null;
    }

    public const string NoPermission = "The host hasn't allowed you to do that on this farm";

    /// <summary>Host / offline: run an action for someone. Null when done, else the reason.</summary>
    public static string Run(NetActor who, string id, string[] args)
    {
        Def d;
        if (!all.TryGetValue(id ?? "", out d)) return "This can't be done here";
        if (who.Level < d.need) return NoPermission;
        try { return d.run(who, args ?? new string[0]); }
        catch (Exception e) { Debug.LogWarning("[NetActions] " + id + ": " + e.Message); return "This can't be done here"; }
    }
}

/// <summary>State every player on the farm must see (see NetWorld).</summary>
public interface INetSection
{
    /// <summary>Stable and short: "build", "cars".</summary>
    string Id { get; }
    /// <summary>Host: seconds between looks at Capture(); it is sent only when it changed.</summary>
    float Every { get; }
    /// <summary>Host: the whole state as text.</summary>
    string Capture();
    /// <summary>Guest: make the world equal to it. Applying the same text twice changes nothing.</summary>
    void Apply(string data);
    /// <summary>Guest: one small change (NetWorld.Event).</summary>
    void OnEvent(string data);
    /// <summary>Guest left the farm without a world reload: show your own farm's state again (from SaveData).</summary>
    void RestoreLocal();
}

/// <summary>
/// Sends the registered sections from the host to the guests: the whole text to everyone who joins, then only when it
/// changed. Messages for a section that is not registered yet (the world is still loading) wait for it.
/// </summary>
public static class NetWorld
{
    private class Slot { public INetSection s; public string known, full; public float timer, sinceFull; public bool dirty; }
    private static readonly Dictionary<string, Slot> all = new Dictionary<string, Slot>();
    private static readonly Dictionary<string, string> waiting = new Dictionary<string, string>();
    private const float WholeEvery = 30f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { all.Clear(); waiting.Clear(); }

    public static void Register(INetSection section)
    {
        if (section == null || string.IsNullOrEmpty(section.Id)) return;
        all[section.Id] = new Slot { s = section };
        string data;
        if (NetSession.IsClient && waiting.TryGetValue(section.Id, out data)) { waiting.Remove(section.Id); Safe(section, x => x.Apply(data)); }
    }

    public static void Unregister(string id) => all.Remove(id ?? "");
    public static bool Known(string id) => all.ContainsKey(id ?? "");
    public static IEnumerable<string> Ids => new List<string>(all.Keys);

    /// <summary>Host: look at this section on the next frame.</summary>
    public static void MarkDirty(string id) { Slot x; if (all.TryGetValue(id ?? "", out x)) x.dirty = true; }

    /// <summary>Host: tell everyone about one small change now.</summary>
    public static void Event(string id, string data)
    {
        if (NetSession.IsHost) NetSession.Backend.SendToClients(NetProtocol.Make(NetProtocol.SectionEvent, id, NetText.Escape(data)), true);
    }

    /// <summary>Host: the events already carry the current state, don't send the whole text for this change.</summary>
    public static void Settled(string id) { Slot x; if (all.TryGetValue(id ?? "", out x)) x.known = Capture(x.s); }

    /// <summary>Host: messages to send to everyone now.</summary>
    public static List<string> HostMessages(float dt)
    {
        var list = new List<string>();
        foreach (var x in new List<Slot>(all.Values))
        {
            x.timer -= dt; x.sinceFull += dt;
            if (x.timer > 0f && !x.dirty) continue;
            x.timer = Mathf.Max(0.1f, x.s.Every); x.dirty = false;
            string now = Capture(x.s);
            if (now == null || (now == x.known && (now == x.full || x.sinceFull < WholeEvery))) continue;
            x.known = x.full = now; x.sinceFull = 0f;
            list.Add(Message(x.s.Id, now));
        }
        return list;
    }

    /// <summary>Host: every section in full, for one player who just joined.</summary>
    public static List<string> FullState()
    {
        var list = new List<string>();
        foreach (var x in new List<Slot>(all.Values)) { string now = Capture(x.s); if (now != null) list.Add(Message(x.s.Id, now)); }
        return list;
    }

    private static string Message(string id, string data) => NetProtocol.Make(NetProtocol.Section, id, NetText.Escape(data));

    /// <summary>Guest: apply a section or event message. True when it was one.</summary>
    public static bool ClientReceive(string[] p)
    {
        bool whole = p[0] == NetProtocol.Section;
        if (!whole && p[0] != NetProtocol.SectionEvent) return false;
        string id = NetProtocol.Field(p, 1), data = NetText.Unescape(NetProtocol.Field(p, 2));
        Slot x;
        if (!all.TryGetValue(id, out x)) { if (whole && waiting.Count < 64) waiting[id] = data; return true; }
        if (whole) Safe(x.s, s => s.Apply(data)); else Safe(x.s, s => s.OnEvent(data));
        return true;
    }

    /// <summary>Guest left without a world reload.</summary>
    public static void RestoreLocal() { waiting.Clear(); foreach (var x in new List<Slot>(all.Values)) Safe(x.s, s => s.RestoreLocal()); }

    /// <summary>Forget what was sent (a new hosting session).</summary>
    public static void Restart() { waiting.Clear(); foreach (var x in all.Values) { x.known = x.full = null; x.timer = 0f; x.sinceFull = 0f; } }

    private static string Capture(INetSection s)
    {
        try { return s.Capture() ?? ""; }
        catch (Exception e) { Debug.LogWarning("[NetWorld] " + s.Id + " capture: " + e.Message); return null; }
    }

    private static void Safe(INetSection s, Action<INetSection> a)
    {
        try { a(s); }
        catch (Exception e) { Debug.LogWarning("[NetWorld] " + s.Id + ": " + e.Message); }
    }
}

/// <summary>Section made of a system's own capture / apply / reload functions.</summary>
public class TextSection : INetSection
{
    private readonly Func<string> capture; private readonly Action<string> apply; private readonly Action reload;
    public string Id { get; private set; }
    public float Every { get; private set; }
    public TextSection(string id, float every, Func<string> capture, Action<string> apply, Action reload) { Id = id; Every = every; this.capture = capture; this.apply = apply; this.reload = reload; }
    public string Capture() => capture();
    public void Apply(string data) => apply(data);
    public void OnEvent(string data) { }
    public void RestoreLocal() => reload();
}

/// <summary>
/// Ready-made section for a system that keeps its state in SaveData: every key that starts with one of the prefixes is
/// copied to the guests' visiting copy of the save, then reload() is called there.
/// </summary>
public class SaveKeysSection : INetSection
{
    private readonly string[] prefixes;
    private readonly Action reload;
    private string applied;
    public string Id { get; private set; }
    public float Every { get; private set; }

    public SaveKeysSection(string id, float every, Action reload, params string[] prefixes) { Id = id; Every = every; this.reload = reload; this.prefixes = prefixes; }

    private bool Mine(string key) { foreach (var p in prefixes) if (key.StartsWith(p, StringComparison.Ordinal)) return true; return false; }
    public string Capture() => SaveData.Export(Mine);
    public void Apply(string data)
    {
        if (data == applied || !SaveData.InSession) return;   // only ever written into the visiting copy
        applied = data;
        SaveData.Import(data, Mine);
        if (reload != null) reload();
    }
    public void OnEvent(string data) { }
    public void RestoreLocal() { applied = null; if (reload != null) reload(); }
}
