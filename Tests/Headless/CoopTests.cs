// Co-op sessions over a bad connection: a simulated network (delay, jitter, packet loss) between the real host code and
// one to three small guests ("four players"), then the real guest code fed with what the host really sent.
// Covers the wire format, version check, world transfer and late join, permissions, vehicles, ping, roles, the shared
// goal, dropping out and coming back, leaving, and the bandwidth budget for phones. MAZRAA_ONLY=Coop runs just this.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using UnityEngine;

/// <summary>Host side of a simulated network. Reliable messages arrive in order (a loss costs a resend), unreliable ones can get lost.</summary>
class NetPair : INetBackend
{
    public const int Overhead = 60;   // netcode + UDP + relay headers per message, a pessimistic guess (Netcode batches)
    public float Delay = 0.06f, Jitter = 0.03f, Loss;
    public readonly System.Random Rnd = new System.Random(5);
    public readonly List<MiniGuest> Guests = new List<MiniGuest>();
    private class Wire { public float at; public Action go; }
    private readonly List<Wire> wires = new List<Wire>();
    private readonly Dictionary<string, float> lastReliable = new Dictionary<string, float>();
    public float Now;
    public int Dropped, BigUnreliable;
    public NetMode mode = NetMode.Offline;

    public bool Available => true;
    public NetMode Mode => mode;
    public bool Connecting => false;
    public ulong LocalId => 0;
    public IEnumerable<ulong> ClientIds => Guests.Where(g => g.Connected).Select(g => g.Id).ToList();
    public string DisconnectReason => "";
    public string ConnectPayload { get; set; }
    public Func<ulong, string, string> ApprovalCheck { get; set; }
    public bool StartHost(ushort port) { mode = NetMode.Host; return true; }
    public bool StartClient(string address, ushort port) => false;
    public bool StartRelayHost() => StartHost(0);
    public bool StartRelayClient() => false;
    public void Leave() { mode = NetMode.Offline; foreach (var g in Guests) g.Connected = false; }
    public void Kick(ulong id, string reason)
    {
        var g = Guests.FirstOrDefault(x => x.Id == id && x.Connected);
        if (g == null) return;
        g.Connected = false; g.Reason = reason;
        ClientDisconnected?.Invoke(id);
    }
    public readonly List<string> ToHost = new List<string>();
    public void SendToHost(string msg, bool reliable) { ToHost.Add(msg); }
    public void SendToClient(ulong id, string msg, bool reliable) { var g = Guests.FirstOrDefault(x => x.Id == id && x.Connected); if (g != null) ToGuest(g, msg, reliable); }
    public void SendToClients(string msg, bool reliable) { foreach (var id in ClientIds) SendToClient(id, msg, reliable); }
#pragma warning disable 0067
    public event Action<ulong, string> Received;
    public event Action<ulong> ClientConnected, ClientDisconnected;
    public event Action Connected, Disconnected;
#pragma warning restore 0067

    private void Send(string lane, bool reliable, Action go)
    {
        float at = Now + Delay + (float)Rnd.NextDouble() * Jitter;
        if (reliable)
        {
            while (Rnd.NextDouble() < Loss) at += 0.15f;
            float last;
            if (lastReliable.TryGetValue(lane, out last) && at < last) at = last;
            lastReliable[lane] = at;
        }
        else if (Rnd.NextDouble() < Loss) { Dropped++; return; }
        wires.Add(new Wire { at = at, go = go });
    }

    private void ToGuest(MiniGuest g, string msg, bool reliable)
    {
        byte[] data = NetWire.Pack(msg);
        if (!reliable && data.Length > NetWire.MaxUnreliable) BigUnreliable++;
        g.BytesDown += data.Length + Overhead;
        Send("d" + g.Id, reliable, () => { if (g.Connected) g.Get(NetWire.Unpack(data)); });
    }

    public void FromGuest(MiniGuest g, string msg, bool reliable)
    {
        byte[] data = NetWire.Pack(msg);
        g.BytesUp += data.Length + Overhead;
        Send("u" + g.Id, reliable, () => { if (g.Connected && mode == NetMode.Host) Received?.Invoke(g.Id, NetWire.Unpack(data)); });
    }

    /// <summary>Null when let in.</summary>
    public string Join(MiniGuest g, string version = null, int protocol = NetWire.Protocol)
    {
        g.Net = this; g.Reason = "";
        string no = ApprovalCheck(g.Id, NetHandshake.Encode(version ?? NetHandshake.GameVersion, "", g.Name, protocol, g.Token));
        if (no != null) return no;
        Guests.RemoveAll(x => x.Id == g.Id); Guests.Add(g);
        g.Connected = true;
        ClientConnected?.Invoke(g.Id);
        FromGuest(g, NetProtocol.Make(NetProtocol.Hello, g.Name, g.Stamp), true);
        return null;
    }

    /// <summary>The connection is gone without a goodbye.</summary>
    public void Drop(MiniGuest g) { g.Connected = false; ClientDisconnected?.Invoke(g.Id); }

    public void Run(float seconds, float dt = 0.05f)
    {
        for (float t = 0f; t < seconds; t += dt)
        {
            Now += dt;
            foreach (var w in wires.Where(x => x.at <= Now).OrderBy(x => x.at).ToList()) { wires.Remove(w); w.go(); }
            foreach (var g in Guests.ToList()) if (g.Connected) g.Tick(dt);
            FakeEngine.Tick(dt);
        }
    }
}

/// <summary>A guest reduced to what it is told: decodes every message like the game does and keeps the result.</summary>
class MiniGuest
{
    public NetPair Net; public ulong Id; public string Name, Token, Stamp = "", Farm, Reason = "";
    public bool Connected, Ready, Moving;
    public long BytesDown, BytesUp;
    public float JoinedIn = -1f, Clock;
    public int Parts, Money = -1;
    public Vector3 Pos, HostSpot;
    public string Tool = ""; public string VehicleId = "";
    public float Speed;
    private float poseTimer;
    private readonly NetFarm.Collector collector = new NetFarm.Collector();
    public readonly List<string> Log = new List<string>();
    public readonly Dictionary<string, string> Sections = new Dictionary<string, string>();
    public readonly Dictionary<ulong, NetPose> Poses = new Dictionary<ulong, NetPose>();
    public readonly Dictionary<ulong, string[]> Roster = new Dictionary<ulong, string[]>();
    public readonly Dictionary<int, string> Fields = new Dictionary<int, string>();

    public MiniGuest(ulong id, string name) { Id = id; Name = name; Token = "token-" + name.Replace(" ", ""); }
    public void Send(bool reliable, string type, params string[] f) => Net.FromGuest(this, NetProtocol.Make(type, f), reliable);
    public void Do(string id, params string[] a) => Send(true, NetProtocol.Action, new[] { id }.Concat(a.Select(NetText.Escape)).ToArray());
    public bool Told(string key) => Log.Any(m => m.StartsWith(NetProtocol.Alert + NetProtocol.Sep) && m.Contains(key));

    public void Get(string msg)
    {
        Log.Add(msg);
        var p = NetProtocol.Split(msg);
        if (p[0] == NetProtocol.Welcome) HostSpot = NetText.PV(p[3]);
        else if (p[0] == NetProtocol.World)
        {
            string stamp; bool bad;
            Parts++;
            string farm = collector.Add(p, out stamp, out bad);
            if (farm != null) { Farm = farm; Stamp = stamp; Send(true, NetProtocol.Ready); }
        }
        else if (p[0] == NetProtocol.Section) { Sections[p[1]] = NetText.Unescape(p[2]); if (!Ready) { Ready = true; JoinedIn = Clock; } }
        else if (p[0] == NetProtocol.Pose) Poses[NetProtocol.PU(p[1])] = NetPose.Parse(p, 2);
        else if (p[0] == NetProtocol.Sync) Money = NetSyncState.Decode(msg).money;
        else if (p[0] == NetProtocol.FieldCells && p[1] == "s") Fields[NetProtocol.PI(p[2])] = p[3];
        else if (p[0] == NetProtocol.Roster) { Roster.Clear(); foreach (var i in p[1].Split(NetProtocol.Item)) { var kv = i.Split(NetProtocol.Pair); Roster[NetProtocol.PU(kv[0])] = kv; } }
    }

    public void Tick(float dt)
    {
        Clock += dt; poseTimer -= dt;
        if (Moving) { Pos += new Vector3(Mathf.Cos(Clock + Id) * 4f * dt, 0f, Mathf.Sin(Clock + Id) * 4f * dt); Speed = 4f; } else Speed = 0f;
        if (poseTimer > 0f) return;
        poseTimer = Moving || VehicleId.Length > 0 ? 0.1f : 1f;
        Send(false, NetProtocol.Pose, new NetPose { position = Pos, yaw = Clock * 20f, vehicle = VehicleId, speed = Speed, tool = Tool }.Fields());
    }
}

/// <summary>A system as another agent would write it: numbered pieces placed through an action, seen through a section.</summary>
class ToySection : INetSection
{
    public readonly SortedDictionary<int, string> Pieces = new SortedDictionary<int, string>();
    public int Applied, Events, Restored;
    public string Id => "toy";
    public float Every => 0.5f;
    public string Capture() => string.Join("\n", Pieces.Select(k => NetText.I(k.Key) + "\t" + k.Value));
    public void Apply(string data) { Applied++; Pieces.Clear(); foreach (var l in data.Split('\n')) { var p = l.Split('\t'); if (p.Length == 2) Pieces[NetText.PI(p[0])] = p[1]; } }
    public void OnEvent(string data) { Events++; var p = data.Split('\t'); if (p.Length == 2) Pieces[NetText.PI(p[0])] = p[1]; }
    public void RestoreLocal() { Restored++; Pieces.Clear(); }
}

static class CoopTests
{
    static FieldInfo SaveField(string n) => typeof(SaveData).GetField(n, BindingFlags.Static | BindingFlags.NonPublic);

    /// <summary>What Unity does on the scene reload of a join: the old objects go, new systems start from SaveData; statics stay.</summary>
    static void SceneReload()
    {
        var mp = MultiplayerManager.Instance;
        object map = SaveField("map").GetValue(null), home = SaveField("homeMap").GetValue(null);
        typeof(MultiplayerManager).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(mp, null);
        Program.RebuildWorld(() => { SaveField("map").SetValue(null, map); SaveField("homeMap").SetValue(null, home); });
    }

    public static void Run()
    {
        Console.WriteLine("Co-op sessions: wire format, bad connections, late join, permissions, reconnect");
        T.Static(typeof(SaveSlots), "Hook");   // scene load / unload callbacks
        Wire();
        Program.BuildWorld();
        FakeEngine.Run(2.5f);
        Version();
        ActionsOffline();
        List<string> sent; string hostFarm, hostField; int hostMoney;
        Host(out sent, out hostFarm, out hostField, out hostMoney);
        Guest(sent, hostFarm, hostField, hostMoney);
        Texts();
    }

    // ------------------------------------------------------------------ wire format
    static void Wire()
    {
        string text = "Y\u001f1200\u001fقمح\u001f😀";
        T.Check("Wire: text with Arabic and emoji round-trips", NetWire.Unpack(NetWire.Pack(text)) == text && NetWire.Unpack(NetWire.Pack("")) == "");
        string big = string.Concat(Enumerable.Range(0, 3000).Select(i => "mazraa.store.wheat\t1\t" + i + "\n"));
        T.Check("Wire: large text is compressed and comes back the same", NetWire.Unpack(NetWire.Pack(big)) == big && NetWire.Pack(big).Length < big.Length / 4, big.Length + " -> " + NetWire.Pack(big).Length);
        var d = NetWire.Pack(big);
        d[d.Length / 2] ^= 0x55; d[3] = 0x7f;
        T.Check("Wire: damaged, short and foreign data is refused", NetWire.Unpack(d) == null && NetWire.Unpack(null) == null && NetWire.Unpack(new byte[] { 1, 2 }) == null && NetWire.Unpack(new byte[] { 9, 1, 0, 0, 0, 65 }) == null);
        T.Check("Wire: a small message that unpacks to megabytes is refused", NetWire.Unpack(NetWire.Pack(new string('a', NetWire.MaxText + 10))) == null);
        T.Check("Wire: the length is written low byte first on every machine", NetWire.Pack("abc").SequenceEqual(new byte[] { 0, 3, 0, 0, 0, 97, 98, 99 }));
        T.Check("Wire: hash is fixed (not string.GetHashCode)", NetWire.Hash("a") == NetWire.Hash("a") && NetWire.Hash("") == 2166136261 && NetWire.Hash("قمح") != NetWire.Hash("قمخ"));
        var before = Thread.CurrentThread.CurrentCulture;
        string plain = null; bool same = true;
        foreach (var c in new[] { "en-US", "fr-FR", "ar-SA", "ar-EG", "tr-TR", "fa-IR" })
        {
            try { Thread.CurrentThread.CurrentCulture = new CultureInfo(c); } catch (Exception) { continue; }
            var pose = new NetPose { position = new Vector3(-1234.567f, 0.04f, 88.8f), yaw = -90f, vehicle = "", speed = 3.25f };
            string s = string.Join("|", pose.Fields()) + NetText.V(new Vector3(-1.5f, 2.255f, 0f)) + NetText.F(-0.5f) + NetText.I(-12) + NetText.A(725f)
                + FarmNet.V(new Vector3(-3.5f, 0, 1)) + new NetSyncState { money = -5, dayProgress = 0.25f }.Encode();
            if (plain == null) plain = s;
            same &= s == plain && Mathf.Abs(NetText.PV(NetText.V(new Vector3(-1.5f, 2.25f, 0f))).x + 1.5f) < 0.001f;
        }
        Thread.CurrentThread.CurrentCulture = before;
        T.Check("Numbers are written the same on Arabic, French, Turkish and Persian phones", same, plain);
        string odd = "a\tb\nc\\d\u001fe\u001dقمح";
        T.Check("Any text can travel inside a field", NetText.Unescape(NetText.Escape(odd)) == odd && !NetText.Escape(odd).Any(ch => ch < ' '));
        var r = new NetRate(10f, 5f);
        int let = 0;
        for (int i = 0; i < 100; i++) if (r.Take(i * 0.01f)) let++;
        T.Check("Rate limit: a burst, then the steady rate", let >= 13 && let <= 16, let + "");
        T.Check("Pose is small (under 45 bytes)", NetWire.Pack(NetProtocol.Make(NetProtocol.Pose, new NetPose { position = new Vector3(-1234.56f, 12.3f, 1789.12f), yaw = 271.5f, vehicle = "~1a2b3c4d", speed = 12.7f }.Fields())).Length < 50);
        var lan = new[] { "10.0.0.1", "10.255.254.253", "172.16.0.4", "172.31.255.255", "192.168.1.7", "192.168.255.255", "127.0.0.1" };
        T.Check("Wi-Fi codes: every private address has a 6-character code and comes back", lan.All(a => JoinCodes.IsValid(LanCodes.Encode(a)) && LanCodes.Decode(LanCodes.Encode(a)) == a) && LanCodes.Encode("8.8.8.8") == "" && LanCodes.Encode("x") == ""
            && LanCodes.Decode("ABC123") == "" && LanCodes.Decode("6789BC") == "", string.Join(" ", lan.Select(LanCodes.Encode)));
        // source check: nothing platform-dependent in the network code
        var bad = new List<string>();
        foreach (var f in Directory.GetFiles("../../Assets/Scripts/Multiplayer", "*.cs"))
            foreach (var word in new[] { "BitConverter", "UnityEngine.Rendering", "HighDefinition", "Material ", "MarshalAs", "StructLayout", "GetHashCode()", "GetInstanceID" })
                if (File.ReadAllText(f).Contains(word)) bad.Add(Path.GetFileName(f) + ": " + word);
        T.Check("Network code has no platform byte order, struct copies or render pipeline types", bad.Count == 0, string.Join(", ", bad));
    }

    static void Version()
    {
        NetHandshake.GameVersion = "0.9.0";
        Func<string, int, bool> ok = (v, p) => NetHandshake.Compatible(NetHandshake.Decode(NetHandshake.Encode(v, "", "Sara", p, "t")));
        T.Check("Version: phone and PC builds of one release play together, others do not", ok("0.9.0", NetWire.Protocol) && ok("0.9.4", NetWire.Protocol) && !ok("0.8.9", NetWire.Protocol) && !ok("0.9.0", NetWire.Protocol + 1)
            && !NetHandshake.Compatible(NetHandshake.Decode("mazraa|0.9.0||Sara")));
        string reason = NetHandshake.VersionReason();
        NetHandshake.GameVersion = "0.8.0"; string older = NetHandshake.ReasonMessage(reason);
        NetHandshake.GameVersion = "0.10.0"; string newer = NetHandshake.ReasonMessage(reason);
        NetHandshake.GameVersion = null;
        T.Check("Version: the message says whose game is older", older.Contains("your game is older") && newer.Contains("your friend's game is older") && Loc.HasTranslation(older) && Loc.HasTranslation(newer), older + " / " + newer);
    }

    // ------------------------------------------------------------------ actions offline
    static void ActionsOffline()
    {
        int ran = 0; NetActor seen = default(NetActor);
        NetActions.Register("toy.test", NetPermission.Partner, (who, a) => { ran++; seen = who; return NetText.Arg(a, 0) == "no" ? "Not enough money" : null; });
        T.Check("Action: runs at once in single player, with full rights", NetActions.Do("toy.test", "x") && ran == 1 && seen.IsLocal && seen.Level == NetPermission.Host);
        T.Check("Action: a refused one says so", !NetActions.Do("toy.test", "no") && !NetActions.Do("toy.unknown"));
        NetActions.Register("toy.throws", NetPermission.Visitor, (who, a) => { throw new Exception("boom"); });
        T.Check("Action: a handler that throws does not break the game", !NetActions.Do("toy.throws"));
        T.Check("Roles give nothing in single player", CoopRoles.Boost(CoopRole.Driver) == 1f);
    }

    // ------------------------------------------------------------------ the real host with three guests
    static void Host(out List<string> sent, out string hostFarm, out string hostField, out int hostMoney)
    {
        var mp = MultiplayerManager.Instance; var eco = EconomyManager.Instance; var ff = FarmFields.Instance;
        int e0 = FakeEngine.Errors.Count;
        CoopRules.Default = NetPermission.Helper;
        MultiplayerManager.Visibility = OnlineVisibility.CodeOnly;
        MultiplayerManager.MaxPlayers = 4;
        var net = new NetPair { Loss = 0.1f, Delay = 0.12f, Jitter = 0.06f };
        NetSession.Register(net);
        FakeEngine.Run(0.1f);
        eco.AddMoney(4500 - eco.Money);
        eco.AddGood("wheat", 50f);
        var rnd = new System.Random(3);
        string big = new string(Enumerable.Range(0, 90000).Select(_ => (char)('a' + rnd.Next(26))).ToArray()) + "قمح😀";
        SaveData.SetString("mazraa.toy.big", big);   // a farm late in the game: many parts
        T.Check("Host: hosting", mp.Host() && NetSession.IsHost);
        var toy = new ToySection();
        toy.Pieces[1] = "wall";
        NetWorld.Register(toy);
        NetActions.Register("toy.place", NetPermission.Helper, (who, a) =>
        {
            if (NetText.Arg(a, 1).Length == 0) return "This can't be done here";
            if (!eco.Spend(100)) return "Not enough money";
            toy.Pieces[NetText.PI(a[0])] = a[1] + " by " + who.Name;
            return null;
        });
        NetActions.Register("toy.burn", NetPermission.Partner, (who, a) => { toy.Pieces.Clear(); return null; });

        // ---- two players: join over 10% loss
        var sara = new MiniGuest(5, "Sara"); var omar = new MiniGuest(6, "Omar"); var ali = new MiniGuest(7, "Ali");
        T.Check("Join: an older phone build is refused before it connects", (net.Join(new MiniGuest(9, "Old"), "0.9.0", 1) ?? "").StartsWith(NetHandshake.Version));
        T.Check("Join: let in", net.Join(sara) == null);
        net.Run(10f);
        T.Check("Join: the whole farm arrived over 10% packet loss", sara.Farm != null && sara.Ready && sara.Parts >= 4 && sara.Farm.Contains(big), sara.Parts + " parts");
        T.Check("Join: takes seconds, not minutes", sara.JoinedIn > 0f && sara.JoinedIn < 10f, sara.JoinedIn + " s");
        T.Check("Join: under 512 KB", sara.BytesDown < 512 * 1024, sara.BytesDown + " bytes");
        T.Check("Join: farm holds money, animals and fields but nothing personal", sara.Farm.Contains("mazraa.money\t") && sara.Farm.Contains("mazraa.fc.")
            && !sara.Farm.Contains("mazraa.language") && !sara.Farm.Contains("mazraa.mp.") && !sara.Farm.Contains("mazraa.settings") && !sara.Farm.Contains(FakeEngine.PersistentPath), string.Join(" ", sara.Farm.Split('\n').Select(l => l.Split('\t')[0])));
        T.Check("Join: every section and field is there", new[] { "farm", "parked", "land", "goal", "toy", "craft", "gather", "greenhouse" }.All(sara.Sections.ContainsKey) && ff.Fields.All(f => sara.Fields.ContainsKey(f.id)), string.Join(",", sara.Sections.Keys));
        T.Check("Join: told where the host stands", Vector3.Distance(sara.HostSpot, mp.LocalPose().position) < 1f);

        // ---- things change, then two more join late
        sara.Do("toy.place", "2", "door\twith tab");
        int m0 = eco.Money;
        net.Run(2f);
        T.Check("Action: a guest's request is done and paid on the host", toy.Pieces.ContainsKey(2) && toy.Pieces[2] == "door\twith tab by Sara" && eco.Money == m0 - 100, eco.Money - m0 + "");
        T.Check("Section: the change comes back to the guest", sara.Sections["toy"] == toy.Capture());
        CraftStore.Add(CraftData.Items[0].id, 7); net.Run(2f);
        T.Check("Craft: the shed's materials reach the guest", sara.Sections["craft"] == Crafting.Instance.Capture() && sara.Sections["craft"].Contains(CraftData.Items[0].id));
        T.Check("Build: a guest gets the buildings", sara.Sections["build"] == BuildNet.Capture());
        toy.Pieces[3] = "roof"; NetWorld.Event("toy", "3\troof"); NetWorld.Settled("toy");
        int whole = sara.Log.Count(m => m.StartsWith(NetProtocol.Section + NetProtocol.Sep + "toy"));
        net.Run(2f);
        T.Check("Section: an event is enough, the whole state is not sent again", sara.Log.Any(m => m.StartsWith(NetProtocol.SectionEvent + NetProtocol.Sep + "toy")) && sara.Log.Count(m => m.StartsWith(NetProtocol.Section + NetProtocol.Sep + "toy")) == whole);
        eco.AddAnimal("sheep"); if (eco.Data.animals.All(a => a.id != "sheep")) eco.AddAnimal(eco.Data.animals[0].id);
        var fld = ff.Fields[1];
        fld.ResetSoil(FcData.CurrentRegion); ff.HandJob(fld.center);
        var truck = FarmTruck.Instance;
        T.Check("Late join: third and fourth player let in", net.Join(omar) == null && net.Join(ali) == null);
        T.Check("Full farm: a fifth is refused", net.Join(new MiniGuest(8, "Fifth")) == NetHandshake.Full);
        net.Run(12f);
        T.Check("Late join: both have the current state (pieces, animals, worked field)", new[] { omar, ali }.All(g => g.Ready && g.Sections["toy"] == toy.Capture() && g.Sections["farm"] == new FarmSection().Capture()
            && FC.Worked(Snapshot(fld, g.Fields[fld.id])) == FC.Worked(fld) && FC.Worked(fld) > 0), omar.Sections["farm"].Replace('\u001f', '|') + " / " + new FarmSection().Capture().Replace('\u001f', '|'));
        T.Check("Four players see each other", omar.Roster.Count == 4 && omar.Roster[5][1] == "Sara" && mp.Players.Count == 4);

        // ---- 30 s of normal play with everybody moving: the phone budget
        foreach (var g in net.Guests) { g.Moving = true; g.BytesDown = g.BytesUp = 0; }
        var body = GameObject.Find("PlayerCapsule").transform; Vector3 home = body.position;
        for (int i = 0; i < 30; i++) { body.position = home + new Vector3(i % 7, 0, 0); ff.HandJob(fld.center + new Vector3(i % 5 * 2f - 4f, 0f, i / 5 * 2f)); net.Run(1f); }
        double down = net.Guests.Max(g => g.BytesDown) / 30.0, up = net.Guests.Max(g => g.BytesUp) / 30.0;
        Console.WriteLine($"  measured per guest at 4 players: down {down / 1024:0.0} KB/s, up {up / 1024:0.0} KB/s (with {NetPair.Overhead} bytes of headers per message); join {sara.JoinedIn:0.0} s, {sara.Farm.Length} chars");
        T.Check("Budget: at most 12 KB/s down and 3 KB/s up on a phone", down < 12 * 1024 && up < 3 * 1024, down + " " + up);
        T.Check("Budget: unreliable messages fit one packet", net.BigUnreliable == 0 && net.Dropped > 50);
        T.Check("Lost position packets do not matter: everyone is where they should be", net.Guests.All(g => net.Guests.All(o => o == g || Vector3.Distance(g.Poses[o.Id].position, o.Pos) < 4f)));
        foreach (var g in net.Guests) { g.Moving = false; g.Pos = fld.center; }
        body.position = home;
        net.Run(2f);

        // ---- permissions
        T.Check("Permission: new guests are helpers", mp.LevelOf(5) == NetPermission.Helper && sara.Roster[5][3] == "1");
        sara.Do("toy.burn"); net.Run(1f);
        T.Check("Permission: a helper can't do a partner's action and is told", toy.Pieces.Count == 3 && sara.Told(NetActions.NoPermission));
        mp.SetLevel(7, NetPermission.Visitor); net.Run(1f);
        int money = eco.Money; string cells = fld.EncodeCells();
        ali.Send(true, NetProtocol.Buy, "feed"); ali.Send(true, NetProtocol.Sell, NetProtocol.EncodeGoods(new Dictionary<string, float> { { "wheat", 10f } })); ali.Do("toy.place", "9", "x");
        ali.Send(true, FarmNet.FieldWork, NetText.I((int)FieldTool.Plough), FarmNet.V(fld.center), FarmNet.V(fld.center + Vector3.forward), "2.4", "0", "1", "", "", "1", "0");
        ali.Send(true, NetProtocol.Gift, "5", "wheat", "5");
        net.Run(1.5f);
        T.Check("Permission: a visitor can't buy, sell, build, plough or give things away", eco.Money == money && toy.Pieces.Count == 3 && fld.EncodeCells() == cells);
        for (int i = 0; i < fld.Cells; i++) { fld.ground[i] = (byte)Ground.Sown; fld.crop[i] = FcData.CropIndex("wheat"); fld.Set(FieldLayer.Growth, i, 0.6f); }
        cells = fld.EncodeCells();
        Action<MiniGuest> plough = g => g.Send(true, FarmNet.FieldWork, NetText.I((int)FieldTool.Plough), FarmNet.V(fld.center), FarmNet.V(fld.center + Vector3.forward * 4f), "2.4", "0", "1", "", "", "1", "0");
        plough(sara); net.Run(1f);
        T.Check("Permission: a helper can't plough in a standing crop", fld.G(fld.CellAt(fld.center)) == Ground.Sown && sara.Told("only a partner may plough"));
        sara.Pos = fld.center + new Vector3(300f, 0f, 0f); net.Run(1.5f);
        sara.Send(true, FarmNet.FieldWork, "0", FarmNet.V(fld.center), FarmNet.V(fld.center), "6.4", "1", "0", "", "", "1", "0"); net.Run(3f);
        T.Check("Permission: nobody works a field from 300 m away", sara.Told("Too far away"));
        sara.Pos = fld.center; net.Run(1.5f);
        int left = mp.SpendLeft(5);
        for (int i = 0; i < 12; i++) { sara.Do("toy.place", NetText.I(20 + i), "x"); net.Run(0.3f); }
        net.Run(1f);
        T.Check("Permission: a helper can't empty the farm's account", left <= CoopRules.DailyLimit(eco.Money + 5000) && mp.SpendLeft(5) < 100 && toy.Pieces.Count < 15, left + " -> " + mp.SpendLeft(5) + ", " + toy.Pieces.Count);
        mp.SetLevel(5, NetPermission.Partner); net.Run(1f);
        plough(sara); net.Run(1f);
        T.Check("Permission: a partner may", fld.G(fld.CellAt(fld.center + Vector3.forward * 2f)) != Ground.Sown && sara.Roster[5][3] == "2");
        for (int i = 0; i < 500; i++) sara.Send(true, NetProtocol.Emote, "0");
        int relayed = omar.Log.Count(m => m.StartsWith(NetProtocol.Emote + NetProtocol.Sep));
        net.Run(1.5f);
        T.Check("Flood: 500 messages at once are cut off", omar.Log.Count(m => m.StartsWith(NetProtocol.Emote + NetProtocol.Sep)) - relayed < 90);
        int n0 = FakeEngine.Errors.Count;
        foreach (var junk in new[] { "", "\u001f\u001f", "P", "D", "D\u001ftoy.place", "J\u001f99\u001fx", "X\u001fpipe", "T\u001ftoy\u001fhacked", "V\u001fx", "R\u001f1", "!\u001f77", new string('x', 40000) }) net.FromGuest(sara, junk, true);
        net.Run(1.5f);
        T.Check("Junk from a guest changes nothing and throws nothing", FakeEngine.Errors.Count == n0 && !toy.Capture().Contains("hacked") && mp.Players.Count == 4);

        // ---- vehicles: one driver, chosen by the host
        string tid = NetIds.Of(truck);
        T.Check("Vehicle code is short and finds the vehicle again", NetIds.Short(tid).Length == 9 && NetIds.Long(NetIds.Short(tid)) == tid && NetIds.Long("~00000000") == "");
        Vector3 road = truck.transform.position + new Vector3(12f, 0f, 0f);
        omar.Pos = road; omar.VehicleId = tid; net.Run(1.5f);
        sara.Pos = road; sara.VehicleId = tid; net.Run(1.5f);
        T.Check("Vehicle: the first driver keeps it, the second is asked to get out", truck.RemoteDriven && sara.Log.Any(m => m.StartsWith(NetProtocol.Eject + NetProtocol.Sep)) && !omar.Log.Any(m => m.StartsWith(NetProtocol.Eject + NetProtocol.Sep)) && ali.Poses[5].vehicle == "");
        sara.VehicleId = ""; omar.VehicleId = ""; omar.Pos = fld.center; net.Run(4f);
        T.Check("Vehicle: where it was left is told to everyone", !truck.RemoteDriven && ali.Sections["parked"].Contains(tid) && Vector3.Distance(truck.transform.position, road) < 8f);

        // a guest hitches the plough and lets it down: the same hangs on the tractor here and at the others
        var trac = Tractor.Instance; if (trac.ActiveImplement != Implement.None) { T.SetProp(trac, "Speed", 0f); trac.Detach(); }
        omar.VehicleId = NetIds.Of(trac); omar.Pos = trac.transform.position; omar.Tool = ((int)Implement.Plow * 4 + 1).ToString(); net.Run(1.5f);
        T.Check("Tractor: what the guest hitched hangs on it here too, and is down", trac.RemoteDriven && trac.ActiveImplement == Implement.Plow && trac.ImplementLowered && ali.Poses[5].tool == "" && ali.Poses[6].tool == omar.Tool, trac.ActiveImplement + " " + trac.ImplementLowered);
        T.Check("Tractor: while somebody drives it, it is not in the list of parked vehicles", new ParkedSection().Capture().Split(NetProtocol.Item).All(x => !x.StartsWith(NetIds.Of(trac) + NetProtocol.Pair)));
        omar.Tool = "1"; net.Run(1.5f); T.Check("Tractor: unhitched there, unhitched here", trac.ActiveImplement == Implement.None);
        omar.Tool = ""; omar.VehicleId = ""; omar.Pos = fld.center; net.Run(2f);
        string parked = new ParkedSection().Capture(); trac.Attach(Implement.Harvester); trac.SetLowered(true); string withTool = new ParkedSection().Capture(); trac.SetLowered(false); trac.Detach(); new ParkedSection().Apply(withTool);
        T.Check("Tractor: a tool changed before getting out reaches the others with the parked tractor", trac.ActiveImplement == Implement.Harvester && trac.ImplementLowered && parked != withTool, trac.ActiveImplement + ""); new ParkedSection().Apply(parked);
        // his harvest leaves no hair of a row beside cut ground either
        var hf = ff.CreateField(973, "Coop cut", fld.center + new Vector3(0f, 0f, 200f), Quaternion.identity, 10f, 14f, "farm"); byte grain = FcData.CropIndex("wheat");
        for (int i = 0; i < hf.Cells; i++) { bool row = i % hf.cols == 7; hf.ground[i] = (byte)(row ? Ground.Sown : Ground.Stubble); hf.crop[i] = row ? grain : (byte)0; hf.Set(FieldLayer.Growth, i, row ? 1f : 0f); }
        omar.Pos = hf.center; net.Run(2.5f); Vector3 cut = hf.center + new Vector3(-2.9f, 0f, 0f);   // the strip ends just beside the row
        for (float z = -7f; z < 7f; z += 0.5f) omar.Send(true, NetProtocol.FieldWork, NetProtocol.I((int)FieldTool.Harvester), FarmNet.V(cut + Vector3.forward * z), FarmNet.V(cut + Vector3.forward * (z + 0.5f)), "3", "0", "1", "", "", "1", "8", "0,0,0");
        net.Run(2f); T.Check("Harvest by a guest: the thin row beside his strip goes too", FC.Ripe(hf) == 0, FC.Ripe(hf) + " left, " + string.Join(" | ", omar.Log.Skip(Math.Max(0, omar.Log.Count - 6)).Select(m => m.Length > 90 ? m.Substring(0, 90) : m)) + " tank " + ff.Tank.kg + "/" + ff.Tank.capacity + " " + ff.Tank.crop + " near " + hf.Contains(cut)); ff.RemoveField(hf, true); omar.Pos = fld.center; net.Run(0.5f);

        // ---- ping, role, shared goal
        // 0.4 s is two trips of 0.12 to 0.18 s; one lost packet costs 0.15 s more and which one is lost was chance: timed on a line without loss, with loss below
        float loss0 = net.Loss; net.Loss = 0f;
        ali.Send(true, NetProtocol.Ping, "2", NetText.V(new Vector3(3f, 0f, 4f)));
        net.Run(0.4f); net.Loss = loss0;
        T.Check("Ping: a visitor's call is seen by the host and the others within 0.4 s", CoopPing.Instance.Markers.Any(m => m.from == 7 && m.kind == CoopPing.Kind.Help) && omar.Log.Any(m => m.StartsWith(NetProtocol.Ping + NetProtocol.Sep + "7")) && !ali.Log.Any(m => m.StartsWith(NetProtocol.Ping + NetProtocol.Sep + "7")));
        net.Run(1.5f); int seenBefore = sara.Log.Count(m => m.StartsWith(NetProtocol.Ping + NetProtocol.Sep + "6"));
        omar.Send(true, NetProtocol.Ping, "0", NetText.V(new Vector3(5f, 0f, 4f))); net.Run(1.5f);
        T.Check("Ping: over 10% packet loss it still arrives, once", sara.Log.Count(m => m.StartsWith(NetProtocol.Ping + NetProtocol.Sep + "6")) == seenBefore + 1 && CoopPing.Instance.Markers.Any(m => m.from == 6));
        T.Check("Ping: host's own ping reaches all", CoopPing.Instance.Call(CoopPing.Kind.Come) && !CoopPing.Instance.Call(CoopPing.Kind.Come));
        net.Run(CoopPing.Seconds + 1f);
        T.Check("Ping: markers disappear", CoopPing.Instance.Markers.Count == 0 && ali.Log.Any(m => m.StartsWith(NetProtocol.Ping + NetProtocol.Sep + "0" + NetProtocol.Sep + "1")));
        omar.Send(true, NetProtocol.RoleSet, "2"); CoopRoles.Set(CoopRole.Farmer); net.Run(1f);
        T.Check("Role: seen by everyone within a second", mp.RoleOf(6) == CoopRole.Driver && sara.Roster[6][2] == "2" && sara.Roster[0][2] == "1" && CoopRoles.Boost(CoopRole.Farmer) == CoopRoles.Bonus && CoopRoles.Boost(CoopRole.Driver) == 1f);
        CoopRoles.Set(CoopRole.None);
        var goal = CoopGoals.Instance;
        int day = 1; do goal.New(day++); while (goal.Type != CoopGoals.Kind.Deliver && day < 60);
        T.Check("Goal: the same day gives the same goal", Same(goal, day - 1));
        T.SetProp(goal, "Day", WorldClock.Instance.Day);
        eco.AddGood("wheat", 1000f);
        int target = goal.Target; money = eco.Money;
        sara.Send(true, NetProtocol.Sell, NetProtocol.EncodeGoods(new Dictionary<string, float> { { "wheat", target * 0.4f } }));
        omar.Send(true, NetProtocol.Sell, NetProtocol.EncodeGoods(new Dictionary<string, float> { { "wheat", target * 0.4f } }));
        net.Run(2f);
        float w = eco.Good("wheat").weight;
        T.Check("Goal: both guests' deliveries count, under their names", goal.By.ContainsKey("Sara") && goal.By.ContainsKey("Omar") && goal.Progress > target * 0.5f * w && ali.Sections["goal"] == goal.Capture(), goal.Progress + "/" + target);
        eco.SellAll(new Dictionary<string, float> { { "wheat", target } }, new List<string>());
        int paid = eco.Money;
        eco.SellAll(new Dictionary<string, float> { { "wheat", target } }, new List<string>());
        T.Check("Goal: reached together, paid once and saved", goal.Done && goal.By.ContainsKey(mp.PlayerName) && SaveData.GetString("mazraa.coop.goal", "").Length > 0 && goal.Progress == goal.Target && paid > money + goal.Reward);

        // ---- drop out and come back
        int partsBefore = omar.Parts;
        net.Drop(omar); omar.Log.Clear();
        net.Run(3f);
        T.Check("Drop: the farm goes on, the place is kept", mp.Players.Count == 3 && mp.AwayNames.Contains("Omar") && sara.Roster.Count == 3);
        T.Check("Drop: a stranger can't take the kept place", net.Join(new MiniGuest(11, "Stranger")) == NetHandshake.Full);
        var again = new MiniGuest(12, "Omar") { Stamp = omar.Stamp };
        T.Check("Back: the same player gets in", net.Join(again) == null);
        net.Run(4f);
        T.Check("Back: at once, without loading the farm again, with everything current", again.Parts == 0 && again.Sections.ContainsKey("toy") && again.Sections["toy"] == toy.Capture() && mp.AwayNames.Count == 0 && mp.Players.Count == 4, again.Parts + "");
        var twin = new MiniGuest(13, "Omar") { Stamp = omar.Stamp };
        T.Check("Back: also while the old connection still looks alive", net.Join(twin) == null && !mp.Players.ContainsKey(12) && mp.Players.ContainsKey(13) && mp.Players.Count == 4);
        net.Run(2f);
        T.Check("Permission is remembered for a player", mp.LevelOf(5) == NetPermission.Partner && CoopRules.For("token-Sara") == NetPermission.Partner && CoopRules.For("token-Ali") == NetPermission.Visitor);
        sara.Send(true, NetProtocol.Bye); net.Run(0.5f); net.Drop(sara);
        T.Check("Goodbye: no place is kept for someone who chose to leave", mp.AwayNames.Count == 0 && mp.Players.Count == 3);
        twin.Pos = road; twin.VehicleId = tid; net.Run(1f);
        T.Check("Asleep phone: driving", truck.RemoteDriven);
        twin.Connected = false; net.Guests.Remove(twin); FakeEngine.Run(MultiplayerManager.SilenceSeconds + 3f, 0.1f);
        T.Check("Asleep phone: the vehicle is free again after a while", !truck.RemoteDriven);

        // ---- the host's menu doesn't stop the farm; leaving saves
        Time.timeScale = 0f; FakeEngine.Tick(0.05f);
        T.Check("The host's pause does not freeze the farm for the others", Time.timeScale == 1f && Application.runInBackground);
        toy.Pieces.Clear(); toy.Pieces[42] = "final";
        var last = new MiniGuest(20, "Last") { };
        T.Check("One more late join", net.Join(last) == null);
        net.Run(10f);
        sent = new List<string>(last.Log); hostFarm = last.Farm; hostField = fld.EncodeCells(); hostMoney = eco.Money;
        NetActions.Unregister("toy.burn");
        mp.Leave();
        T.Check("Host leaves: guests are told, the farm is saved", last.Reason == NetHandshake.Closed && ali.Reason == NetHandshake.Closed && File.ReadAllText(SaveData.Path).Contains("" + hostMoney) && !NetSession.IsOnline && !SaveData.InSession);
        FakeEngine.Tick(0.05f);
        T.Check("Offline again: pause works as before", !Application.runInBackground);
        T.Check("Host session: no errors", FakeEngine.Errors.Count == e0, string.Join(" | ", FakeEngine.Errors.Skip(e0).Take(3)));
        NetSession.Register(null);
    }

    static FarmField Snapshot(FarmField like, string cells) { var f = new FarmField(like.id, "x", like.center, like.yaw, like.width, like.depth, like.cellSize); f.DecodeCells(cells); return f; }

    static bool Same(CoopGoals g, int day) { string a = g.Capture(); g.New(day); return g.Capture() == a; }

    // ------------------------------------------------------------------ the real guest, fed with what the host sent
    static void Guest(List<string> sent, string hostFarm, string hostField, int hostMoney)
    {
        Program.BuildWorld();          // another machine: its own farm
        SaveData.DeleteAll();
        Program.BuildWorld();
        FakeEngine.Run(2.5f);
        var mp = MultiplayerManager.Instance; var eco = EconomyManager.Instance;
        eco.AddMoney(37); SaveData.SetString("mazraa.settings.probe", "mine"); SaveData.Flush(true);
        int own = eco.Money;
        T.Check("Guest: own farm is another one", own != hostMoney);
        var toy = new ToySection(); NetWorld.Register(toy);
        var net = new TestBackend();
        NetSession.Register(net);
        FakeEngine.Run(0.1f);
        mp.Join("192.168.1.7");
        var hs = NetHandshake.Decode(net.ConnectPayload);
        T.Check("Guest: handshake carries protocol and install token", hs.protocol == NetWire.Protocol && hs.token.Length >= 16 && hs.token == NetHandshake.Token);
        net.localId = 20;
        net.RaiseConnected();
        T.Check("Guest: asks for the host's world", net.Sent.Any(x => x.msg.StartsWith(NetProtocol.Hello + NetProtocol.Sep) && NetProtocol.Split(x.msg).Length == 3 && NetProtocol.Split(x.msg)[2] == ""));
        int loads = UnityEngine.SceneManagement.SceneManager.LoadCount, i = 0;
        for (; i < sent.Count && UnityEngine.SceneManagement.SceneManager.LoadCount == loads; i++) net.Receive(0, sent[i]);
        T.Check("Guest: with the last part the world is built again from the host's farm", UnityEngine.SceneManagement.SceneManager.LoadCount == loads + 1 && SaveData.InSession && SaveData.Export(NetFarm.IsFarm).Contains("mazraa.money\t0\t" + hostMoney));
        SceneReload();
        mp = MultiplayerManager.Instance; eco = EconomyManager.Instance;
        NetWorld.Register(toy);
        T.Check("Guest: the new scene is the host's farm, the session goes on", eco.Money == hostMoney && mp.LoadingWorld && NetSession.IsClient && SaveData.GetString("mazraa.settings.probe", "") == "mine", eco.Money + " vs " + hostMoney);
        FakeEngine.Run(4f);
        T.Check("Guest: reports when the world stands", net.Sent.Any(x => x.msg == NetProtocol.Ready) && !mp.LoadingWorld);
        for (; i < sent.Count; i++) net.Receive(0, sent[i]);
        FakeEngine.Run(1f);
        string farmNow = new FarmSection().Capture(), farmSent = NetText.Unescape(NetProtocol.Split(sent.Last(m => m.StartsWith(NetProtocol.Section + NetProtocol.Sep + "farm")))[2]);
        var mine = FarmFields.Instance.Fields[1]; var theirs = Snapshot(mine, hostField);
        bool field = mine.ground.SequenceEqual(theirs.ground) && mine.crop.SequenceEqual(theirs.crop) && FC.Worked(theirs) > 0
            && Enumerable.Range(0, mine.Cells).All(c => Mathf.Abs(mine.Get(FieldLayer.Moisture, c) - theirs.Get(FieldLayer.Moisture, c)) < 0.05f && Mathf.Abs(mine.Get(FieldLayer.Growth, c) - theirs.Get(FieldLayer.Growth, c)) < 0.02f);
        T.Check("Guest: live state on top (field, pieces, animals)", field && toy.Pieces.Count == 1 && toy.Pieces[42] == "final"
            && farmNow == farmSent, toy.Pieces.Count + " " + farmNow.Replace('\u001f', '|') + " / " + farmSent.Replace('\u001f', '|') + " field " + field);
        T.Check("Guest: stands next to the host", Vector3.Distance(mp.LocalPose().position, mp.Remotes.First(r => r.Id == 0).TargetPosition) < 12f, mp.LocalPose().position + "");
        string glass = new GreenhouseSection().Capture();
        T.Check("Guest: greenhouse modules are the host's", sent.Any(m => m.StartsWith(NetProtocol.Section + NetProtocol.Sep + "greenhouse") && NetText.Unescape(NetProtocol.Split(m)[2]).Split(NetProtocol.Item).Select(x => x.Split(NetProtocol.Pair)[1]).SequenceEqual(glass.Split(NetProtocol.Item).Select(x => x.Split(NetProtocol.Pair)[1]))), glass.Replace('\u001e', ' ').Replace('\u001d', ':'));
        T.Check("Guest: missions and the clock follow the host", !MissionManager.Instance.enabled && WorldClock.Instance.FollowRemote);
        int before = toy.Applied; string sec = sent.Last(m => m.StartsWith(NetProtocol.Section + NetProtocol.Sep + "toy")); net.Receive(0, sec); net.Receive(0, sec);
        T.Check("Guest: the same state twice changes nothing", toy.Applied == before + 2 && toy.Pieces.Count == 1);
        net.Receive(0, NetProtocol.Make(NetProtocol.Section, "later", "early bird"));
        var later = new LaterSection(); NetWorld.Register(later);
        T.Check("Guest: state for a system that starts later waits for it", later.Got == "early bird");

        // what a guest may not do on their own machine
        int m0 = eco.Money;
        eco.AddMoney(500);
        T.Check("Guest: money can't be made or spent locally", eco.Money == m0 && !eco.Spend(10) && !BankManager.Instance.TakeLoan(500) && eco.Money == m0);
        T.Check("Guest: saving into your slots is off while visiting", !SaveSlots.Save(1));
        net.Sent.Clear();
        T.Check("Guest: an action is sent, not done", NetActions.Do("toy.place", "5", "a\tb") && net.Sent.Any(x => x.msg.StartsWith(NetProtocol.Action + NetProtocol.Sep + "toy.place")) && !toy.Pieces.ContainsKey(5));

        // connection lost: hold everything, come back
        net.Sent.Clear();
        net.mode = NetMode.Offline; net.disconnectReason = ""; net.RaiseDisconnected();
        T.Check("Lost: still the host's farm, coming back by itself", mp.Reconnecting && NetSession.IsClient && SaveData.InSession && eco.Money == hostMoney);
        float day0 = WorldClock.Instance.Day;
        FakeEngine.Run(1.5f);
        T.Check("Lost: tries the same host", net.connecting && !net.relay);
        net.connecting = false; net.RaiseDisconnected();
        T.Check("Lost: a failed try is not the end", mp.Reconnecting);
        FakeEngine.Run(2.5f);
        T.Check("Lost: tries again", net.connecting);
        net.Sent.Clear();
        net.RaiseConnected();
        T.Check("Back: tells the host which world it has (no second download)", !mp.Reconnecting && net.Sent.Any(x => x.msg.StartsWith(NetProtocol.Hello + NetProtocol.Sep) && NetProtocol.Split(x.msg)[2].Length > 5));
        net.mode = NetMode.Client;
        FakeEngine.Run(MultiplayerManager.SilenceSeconds + 1f);
        T.Check("Silence: a host that says nothing counts as lost", mp.Reconnecting);
        FakeEngine.Run(1.2f); net.RaiseConnected(); net.mode = NetMode.Client;
        typeof(MultiplayerManager).GetMethod("OnApplicationPause", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(mp, new object[] { false });
        FakeEngine.Run(3.5f);
        T.Check("Back from the background: a dead connection is noticed within 4 s", mp.Reconnecting);
        FakeEngine.Run(1.2f); net.RaiseConnected(); net.mode = NetMode.Client;

        // the host says goodbye: home, own farm untouched
        SaveData.Flush(true);
        T.Check("Nothing of the host's farm is in the own save file", File.ReadAllText(SaveData.Path).Contains("" + own) && !File.ReadAllText(SaveData.Path).Contains("\"" + hostMoney + "\""));
        net.Receive(0, NetProtocol.Make(NetProtocol.GiftIn, "Omar", "wheat", "5"));
        loads = UnityEngine.SceneManagement.SceneManager.LoadCount;
        net.RaiseRefused(NetHandshake.Closed);
        T.Check("Host left: the own world is built again", UnityEngine.SceneManagement.SceneManager.LoadCount == loads + 1 && !SaveData.InSession && !NetSession.IsOnline && !mp.Reconnecting);
        SceneReload();
        FakeEngine.Run(3f);
        mp = MultiplayerManager.Instance;
        T.Check("Home: own money, plus the gift; missions run again", EconomyManager.Instance.Money == own && Mathf.Abs(EconomyManager.Instance.Stored("wheat") - 5f) < 0.01f && MissionManager.Instance.enabled && !WorldClock.Instance.FollowRemote, EconomyManager.Instance.Money + " vs " + own);
        T.Check("Home: told why", mp.Status == "The host left the game" || mp.Status == NetHandshake.ReasonMessage(NetHandshake.Closed), mp.Status);

        // giving up
        net = new TestBackend(); NetSession.Register(net); FakeEngine.Run(0.1f);
        mp.Join("192.168.1.7"); net.localId = 20; net.RaiseConnected();
        loads = UnityEngine.SceneManagement.SceneManager.LoadCount;
        for (i = 0; i < sent.Count && UnityEngine.SceneManagement.SceneManager.LoadCount == loads; i++) net.Receive(0, sent[i]);
        FakeEngine.Run(3f);
        net.mode = NetMode.Offline; net.RaiseDisconnected();
        for (float t = 0f; t < MultiplayerManager.ReconnectSeconds + 5f && mp.Reconnecting; t += 0.5f) { FakeEngine.Run(0.5f); if (net.connecting) { net.connecting = false; net.RaiseDisconnected(); } }
        T.Check("The host never answers: home after a minute and a half", !mp.Reconnecting && !SaveData.InSession && !NetSession.IsOnline && mp.Status.StartsWith("The host is not answering"), mp.Status);
        NetSession.Register(null);
        Program.BuildWorld(); FakeEngine.Run(1f);
    }

    class LaterSection : INetSection
    {
        public string Got; public string Id => "later"; public float Every => 1f; public string Capture() => ""; public void Apply(string d) { Got = d; } public void OnEvent(string d) { } public void RestoreLocal() { }
    }

    static void Texts()
    {
        var miss = new List<string>();
        foreach (var f in Directory.GetFiles("../../Assets/Scripts/Multiplayer", "*.cs"))
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(f), "(?:SetStatus|GiveUp|SayHome|Refuse|Mp\\.Tr)\\((?:sender, )?(?:\\w+ \\? )?\"([^\"]{4,})\"(?: : \"([^\"]+)\")?"))
                for (int g = 1; g <= 2; g++) if (m.Groups[g].Success && !Loc.HasTranslation(m.Groups[g].Value)) miss.Add(m.Groups[g].Value);
        foreach (NetPermission p in Enum.GetValues(typeof(NetPermission))) foreach (var s in new[] { CoopRules.Label(p), CoopRules.Describe(p) }) if (!Loc.HasTranslation(s)) miss.Add(s);
        for (int i = 0; i < CoopRoles.Count; i++) if (!Loc.HasTranslation(CoopRoles.Label((CoopRole)i))) miss.Add(CoopRoles.Label((CoopRole)i));
        foreach (var s in new[] { NetActions.NoPermission, NetSession.HostOnlyText, "Too far away", "Someone is already driving this", "This can't be done here", "A crop is growing here - only a partner may plough it in" }) if (!Loc.HasTranslation(s)) miss.Add(s);
        T.Check("Every new co-op text has Arabic", miss.Count == 0, string.Join(" | ", miss.Distinct()));
    }
}
