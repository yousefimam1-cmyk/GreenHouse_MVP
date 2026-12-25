using System;
using System.Collections.Generic;
using StarterAssets;
using UnityEngine;

/// <summary>
/// The session part of MultiplayerManager: loading the host's world when joining, coming back after a lost connection,
/// who may do what, and keeping the farm running while a menu is open. Everything that must outlive the scene reload of a
/// join sits in State.
/// </summary>
public partial class MultiplayerManager
{
    /// <summary>Guest: seconds without a word from the host before the connection counts as lost.</summary>
    public const float SilenceSeconds = 12f;
    /// <summary>Guest: how long to keep trying to get back in.</summary>
    public const float ReconnectSeconds = 90f;
    /// <summary>Host: how long the place of a player who dropped out is kept.</summary>
    public const float KeepPlaceSeconds = 120f;
    private static readonly float[] RetryAfter = { 1f, 2f, 3f, 5f, 8f, 10f };

    private class Away { public string name; public float until; }
    private class Spent { public int day, amount, limit; }

    private class State
    {
        public readonly SortedDictionary<ulong, string> players = new SortedDictionary<ulong, string>();
        public readonly Dictionary<ulong, string> playerIds = new Dictionary<ulong, string>();
        public readonly Dictionary<ulong, string> keys = new Dictionary<ulong, string>();       // host: anonymous id or install token
        public readonly Dictionary<ulong, CoopRole> roles = new Dictionary<ulong, CoopRole>();
        public readonly Dictionary<ulong, NetPermission> levels = new Dictionary<ulong, NetPermission>();
        public readonly Dictionary<string, Away> away = new Dictionary<string, Away>();
        public readonly Dictionary<string, Spent> spent = new Dictionary<string, Spent>();
        public readonly List<ChatLine> chat = new List<ChatLine>();
        public readonly Dictionary<string, float> gifts = new Dictionary<string, float>();
        public string status = "", joinCode = "", codeUsed = "", say = "";
        public bool online, client;
        // guest: the host's world
        public string stamp = "", wanted = "";
        public bool swapped, loading, placed;
        public float readyIn = -1f, loadingFor;
        public Vector3 hostSpot;
        // guest: coming back
        public bool reconnecting, trying;
        public int attempt, wrongCode, ticket;
        public float retryIn, givingUpIn, silence;

        public void ClearPeople() { players.Clear(); playerIds.Clear(); keys.Clear(); roles.Clear(); levels.Clear(); away.Clear(); spent.Clear(); }
        public void ClearWorld() { stamp = wanted = ""; swapped = loading = placed = reconnecting = trying = false; readyIn = -1f; attempt = wrongCode = 0; silence = 0f; loadingFor = 0f; }
    }

    private static State carry;   // the session while the scene is being rebuilt
    private State S = new State();
    private int reloadFrame = -100;   // this instance asked for a scene reload in this frame (OnDestroy hands S over)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCarry() { carry = null; }

    private readonly NetFarm.Collector collector = new NetFarm.Collector();
    private readonly Dictionary<ulong, Queue<string>> worldOut = new Dictionary<ulong, Queue<string>>();   // host: farm parts still to send
    private readonly Dictionary<ulong, float> quiet = new Dictionary<ulong, float>();                     // host: seconds since a guest was heard
    private readonly HashSet<ulong> leaving = new HashSet<ulong>();                                       // host: said goodbye or was removed
    private readonly Dictionary<ulong, Dictionary<string, NetRate>> rates = new Dictionary<ulong, Dictionary<string, NetRate>>();
    private readonly Dictionary<ulong, float> lastRefusal = new Dictionary<ulong, float>();
    private float worldTimer;
    private static bool backgroundBefore, backgroundSet;

    public bool Reconnecting => S.reconnecting;
    /// <summary>Guest: the host's farm is still being received or built.</summary>
    public bool LoadingWorld => S.loading;
    /// <summary>Host: names of players who dropped out and whose place is kept.</summary>
    public List<string> AwayNames { get { var l = new List<string>(); foreach (var a in S.away.Values) if (a.until > Time.unscaledTime) l.Add(a.name); return l; } }

    /// <summary>This hosting session; a guest who already built this world is not sent it again.</summary>
    public string WorldStamp { get { if (!S.client && S.stamp.Length == 0) S.stamp = Guid.NewGuid().ToString("N").Substring(0, 12); return S.stamp; } }

    // ------------------------------------------------------------ people: roles and permissions

    public CoopRole RoleOf(ulong id)
    {
        if (backend != null && id == backend.LocalId) return CoopRoles.Mine;
        CoopRole r;
        return S.roles.TryGetValue(id, out r) ? r : CoopRole.None;
    }

    public NetPermission LevelOf(ulong id)
    {
        if (NetSession.IsHost && backend != null && id == backend.LocalId) return NetPermission.Host;
        NetPermission p;
        return S.levels.TryGetValue(id, out p) ? p : CoopRules.Default;
    }

    /// <summary>What the local player may do here.</summary>
    public NetPermission MyLevel => NetSession.IsClient && backend != null ? (S.levels.ContainsKey(backend.LocalId) ? S.levels[backend.LocalId] : NetPermission.Helper) : NetPermission.Host;

    /// <summary>Host: change what a player may do; remembered for next time.</summary>
    public void SetLevel(ulong id, NetPermission level)
    {
        if (!NetSession.IsHost || id == backend.LocalId || !Players.ContainsKey(id)) return;
        if (level > NetPermission.Partner) level = NetPermission.Partner;
        S.levels[id] = level;
        string key;
        if (S.keys.TryGetValue(id, out key)) CoopRules.Remember(key, level);
        BroadcastRoster();
        Reply(id, level == NetPermission.Partner ? "The host made you a partner: you can do everything on this farm" : level == NetPermission.Helper ? "The host made you a helper: you can work the farm" : "The host made you a visitor: you can look around");
        Changed();
    }

    public void RoleChanged()
    {
        if (backend == null || !NetSession.IsOnline) return;
        if (NetSession.IsHost) BroadcastRoster();
        else backend.SendToHost(NetProtocol.Make(NetProtocol.RoleSet, NetProtocol.I((int)CoopRoles.Mine)), true);
        Changed();
    }

    public NetActor LocalActor() => new NetActor { Id = backend != null ? backend.LocalId : 0UL, Name = PlayerName, Level = MyLevel, Position = LocalPose().position, IsLocal = true };

    private NetActor ActorOf(ulong id)
    {
        RemotePlayer r;
        return new NetActor { Id = id, Name = Players.ContainsKey(id) ? Players[id] : "Player " + id, Level = LevelOf(id), Position = remotes.TryGetValue(id, out r) && r != null ? r.TargetPosition : Vector3.zero };
    }

    /// <summary>Who the current change belongs to: the guest whose request is running, else the local player.</summary>
    public string ActingName()
    {
        string n;
        return NetSession.Acting.HasValue && Players.TryGetValue(NetSession.Acting.Value, out n) ? n : PlayerName;
    }

    /// <summary>Host: may this guest do this? Tells them (not too often) when not.</summary>
    private bool Allowed(ulong sender, NetPermission need)
    {
        if (LevelOf(sender) >= need) return true;
        Refuse(sender, NetActions.NoPermission);
        return false;
    }

    private void Refuse(ulong sender, string key, params string[] args)
    {
        float last;
        if (lastRefusal.TryGetValue(sender, out last) && Time.unscaledTime - last < 2f) return;
        lastRefusal[sender] = Time.unscaledTime;
        Reply(sender, key, args);
    }

    private string KeyOf(ulong id) { string k; return S.keys.TryGetValue(id, out k) && k.Length > 0 ? k : "#" + id; }

    /// <summary>Host: money this guest may still spend today.</summary>
    public int SpendLeft(ulong id)
    {
        if (LevelOf(id) >= NetPermission.Partner) return int.MaxValue;
        if (LevelOf(id) < NetPermission.Helper) return 0;
        var s = SpentBy(id);
        return Mathf.Max(0, s.limit - s.amount);
    }

    private Spent SpentBy(ulong id)
    {
        int day = WorldClock.Instance != null ? WorldClock.Instance.Day : 1;
        Spent s;
        string k = KeyOf(id);
        if (!S.spent.TryGetValue(k, out s) || s.day != day) S.spent[k] = s = new Spent { day = day, limit = CoopRules.DailyLimit(EconomyManager.Instance != null ? EconomyManager.Instance.Money : 0) };
        return s;
    }

    /// <summary>Host: run a guest's request with their spending limit; events raised meanwhile are credited to them.</summary>
    private void AsGuest(ulong sender, Action run)
    {
        var eco = EconomyManager.Instance;
        int before = eco != null ? eco.Money : 0;
        NetSession.Acting = sender;
        NetSession.SpendCap = SpendLeft(sender);
        try { run(); }
        finally { NetSession.Acting = null; NetSession.SpendCap = int.MaxValue; }
        if (eco != null && eco.Money < before) SpentBy(sender).amount += before - eco.Money;
    }

    /// <summary>Host: too many messages of one kind are dropped.</summary>
    private bool InRate(ulong sender, string kind, float perSecond, float burst)
    {
        Dictionary<string, NetRate> mine;
        if (!rates.TryGetValue(sender, out mine)) rates[sender] = mine = new Dictionary<string, NetRate>();
        NetRate r;
        if (!mine.TryGetValue(kind, out r)) mine[kind] = r = new NetRate(perSecond, burst);
        return r.Take(Time.unscaledTime);
    }

    /// <summary>Why a guest's field work is refused (Loc key), or null.</summary>
    private string FieldBlock(ulong sender, string[] p)
    {
        if (LevelOf(sender) < NetPermission.Helper) return NetActions.NoPermission;
        Vector3 a = FarmNet.PV(NetProtocol.Field(p, 2)), b = FarmNet.PV(NetProtocol.Field(p, 3));
        RemotePlayer r;
        if (remotes.TryGetValue(sender, out r) && r != null) { Vector3 d = a - r.TargetPosition; d.y = 0f; if (d.magnitude > CoopRules.Reach) return "Too far away"; }
        var tool = (FieldTool)NetProtocol.PI(NetProtocol.Field(p, 1));
        if (LevelOf(sender) < NetPermission.Partner && (tool == FieldTool.Plough || tool == FieldTool.Cultivator || tool == FieldTool.Mulcher) && CropAt(a, b)) return "A crop is growing here - only a partner may plough it in";
        return null;
    }

    private static bool CropAt(Vector3 a, Vector3 b)
    {
        var ff = FarmFields.Instance;
        if (ff == null) return false;
        for (int i = 0; i <= 4; i++)
        {
            Vector3 q = Vector3.Lerp(a, b, i / 4f);
            var f = ff.FieldAt(q, 0f);
            int c = f != null ? f.CellAt(q) : -1;
            if (c >= 0 && f.G(c) == Ground.Sown && f.crop[c] != 0 && !f.Has(c, CellFlags.Withered)) return true;
        }
        return false;
    }

    // ------------------------------------------------------------ host: sending the world

    /// <summary>Host: a guest said which world they already have.</summary>
    private void WorldFor(ulong id, string have)
    {
        if (have == WorldStamp) { worldOut.Remove(id); SendEverything(id); return; }
        worldOut[id] = new Queue<string>(NetFarm.Parts(NetFarm.Capture(), WorldStamp));
    }

    private void SendWorldParts(float dt)
    {
        if (worldOut.Count == 0) return;
        worldTimer -= dt;
        if (worldTimer > 0f) return;
        worldTimer = NetFarm.PartChars / NetFarm.CharsPerSecond;
        foreach (var id in new List<ulong>(worldOut.Keys))
        {
            var q = worldOut[id];
            if (q.Count > 0) backend.SendToClient(id, q.Dequeue(), true);
            if (q.Count == 0) worldOut.Remove(id);
        }
    }

    /// <summary>Host: the live state on top of the world, for one player.</summary>
    private void SendEverything(ulong id)
    {
        backend.SendToClient(id, NetSyncState.Capture().Encode(), true);
        if (MarketManager.Instance != null) backend.SendToClient(id, MarketManager.Instance.EncodeSync(), true);
        backend.SendToClient(id, NetProtocol.Make(BuildNet.State, "s", BuildNet.Capture()), true);
        foreach (var m in NetWorld.FullState()) backend.SendToClient(id, m, true);
        FieldsForce = true;
        BroadcastRoster();
        lastSent = default(NetPose); poseAge = 99f;   // and where the host is, now
    }

    // ------------------------------------------------------------ guest: building the host's world

    private void OnWorldPart(string[] p)
    {
        string stamp; bool bad;
        S.loading = true;
        string farm = collector.Add(p, out stamp, out bad);
        if (bad) { backend.SendToHost(NetProtocol.Make(NetProtocol.Hello, PlayerName, ""), true); return; }
        if (farm == null) { SetStatus("Getting your friend's farm..."); return; }
        S.stamp = stamp;
        S.swapped = true;
        S.placed = false;
        SetStatus("Building your friend's farm...");
        S.readyIn = 1.2f; S.loadingFor = 0f;
        foreach (var id in new List<ulong>(remotes.Keys)) RemoveRemote(id);
        reloadFrame = Time.frameCount;
        SaveSlots.ReloadWorld(() =>
        {
            SaveData.Import(farm, NetFarm.IsFarm);
            SaveData.SetInt("mazraa.introSeen", 1);
            SaveData.SetInt("mazraa.firstday.done", 1);
        });
    }

    private void TickLoading(float dt)
    {
        if (S.readyIn < 0f) return;
        S.loadingFor += dt;
        S.readyIn -= Mathf.Min(dt, 0.1f);   // counted in frames that really ran
        if (S.readyIn > 0f) return;
        if (OpenWorld.Instance != null && !OpenWorld.Instance.IsBuilt && S.loadingFor < 30f) return;
        S.readyIn = -1f;
        S.loading = false;
        if (!backend.Connecting && !S.reconnecting) backend.SendToHost(NetProtocol.Make(NetProtocol.Ready), true);
        if (!S.placed) { S.placed = true; PlaceBeside(S.hostSpot); }
        SetStatus("Connected - you are on the host's farm");
        Say(Mp.Tr(Status));
    }

    /// <summary>Stand next to the host: the first free spot on rings around them.</summary>
    public Vector3 PlaceBeside(Vector3 host)
    {
        RemotePlayer h;
        if (remotes.TryGetValue(HostId, out h) && h != null) host = h.TargetPosition;
        Vector3 spot = Build.OnGround(host + new Vector3(2f, 0f, 0f), 0.1f);
        bool found = false;
        for (float r = 2f; r <= 8f && !found; r += 2f)
            for (int k = 0; k < 8 && !found; k++)
            {
                Vector3 q = Build.OnGround(host + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * r, 0f);
                if (Mathf.Abs(q.y - host.y) > 2.5f || !StuckRescue.Clear(q, 0.5f)) continue;
                spot = q + Vector3.up * 0.1f; found = true;
            }
        var t = PlayerTransform();
        if (t == null) return spot;
        var cc = t.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        Vector3 look = host - spot; look.y = 0f;
        t.SetPositionAndRotation(spot, look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look.normalized) : t.rotation);
        if (cc != null) cc.enabled = true;
        return spot;
    }

    /// <summary>The host's save values must keep driving these on a guest, also after the scene was rebuilt.</summary>
    private void HoldLocalSim()
    {
        if (!S.client) return;
        if (MissionManager.Instance != null && MissionManager.Instance.enabled) MissionManager.Instance.enabled = false;
        if (WorldClock.Instance != null && !WorldClock.Instance.FollowRemote) WorldClock.Instance.FollowRemote = true;
    }

    // ------------------------------------------------------------ guest: coming back after a drop

    private void BeginReconnect()
    {
        if (S.reconnecting) return;
        S.reconnecting = true; S.trying = false;
        S.attempt = 0; S.wrongCode = 0; S.retryIn = RetryAfter[0]; S.givingUpIn = ReconnectSeconds;
        NetSession.Holding = true;
        foreach (var id in new List<ulong>(remotes.Keys)) RemoveRemote(id);
        SetStatus("Connection lost - getting you back in...");
        Say(Mp.Tr(Status));
    }

    private void RetryLater()
    {
        S.trying = false; S.ticket++;
        S.retryIn = RetryAfter[Mathf.Min(++S.attempt, RetryAfter.Length - 1)];
    }

    private void TickReconnect(float dt)
    {
        S.givingUpIn -= dt;
        if (S.givingUpIn <= 0f) { GiveUp("The host is not answering - you are back on your own farm"); return; }
        S.retryIn -= dt;
        if (S.retryIn > 0f) return;
        if (S.trying) { if (S.retryIn < -15f) { backend.Leave(); RetryLater(); } return; }   // one try takes at most 15 s
        if (backend.Mode != NetMode.Offline || backend.Connecting) { backend.Leave(); S.retryIn = 0.5f; return; }
        S.trying = true;
        int ticket = ++S.ticket;
        if (!S.online)
        {
            backend.ConnectPayload = HandshakePayload();
            if (!backend.StartClient(LastAddress, NetSession.DefaultPort)) RetryLater();
            return;
        }
        NetSession.Online.JoinRelay(S.codeUsed, err =>
        {
            if (!S.reconnecting || ticket != S.ticket) return;
            if (err == OnlineError.WrongCode && ++S.wrongCode >= 3) { GiveUp("The host left the game"); return; }   // the farm's server is gone
            if (err != OnlineError.None) { RetryLater(); return; }
            backend.ConnectPayload = HandshakePayload();
            if (!backend.StartRelayClient()) RetryLater();
        });
    }

    private void GiveUp(string status)
    {
        S.reconnecting = S.trying = false; S.ticket++;
        NetSession.Holding = false;
        if (backend != null) backend.Leave();
        CleanupSession();
        SetStatus(status);
        SayHome(status);
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) { SaveData.Flush(true); return; }
        if (S.client && !S.reconnecting) S.silence = Mathf.Max(S.silence, SilenceSeconds - 3f);   // back from the background: find out within 3 s whether the host still hears us
    }

    // ------------------------------------------------------------ going home

    /// <summary>Your own farm's save values are back, with the gifts in storage. Nothing of the host's farm is kept.</summary>
    private void SettleHome()
    {
        SaveData.EndSession();
        foreach (var kv in S.gifts) if (kv.Value > 0f) SaveData.SetFloat("mazraa.store." + kv.Key, SaveData.GetFloat("mazraa.store." + kv.Key, 0f) + kv.Value);
        if (S.gifts.Count > 0) { SaveData.SetInt(GiftsKey, SaveData.GetInt(GiftsKey, 0) + S.gifts.Count); S.say = "Gifts from your friends are in your farm storage"; }
        S.gifts.Clear();
        SaveData.Save();
        SaveData.Flush(true);
    }

    /// <summary>A message that must still be seen after the own farm was rebuilt.</summary>
    private void SayHome(string key) { if (reloadFrame == Time.frameCount) S.say = key; else Say(Mp.Tr(key)); }

    private void SetStatus(string key) { if (Status == key) return; Status = key; Changed(); }

    // ------------------------------------------------------------ the farm runs on while a menu is open

    private void LateUpdate()
    {
        bool shared = NetSession.IsOnline && (NetSession.IsClient || Players.Count > 1);
        bool menu = shared && GameMenu.IsOpen;
        if (shared && NetSession.IsHost && Time.timeScale == 0f) Time.timeScale = 1f;   // the pause menu must not freeze the farm for the others
        NetSession.MenuHold = menu;
        if (NetSession.IsOnline != backgroundSet)
        {
            backgroundSet = NetSession.IsOnline;
            if (backgroundSet) { backgroundBefore = Application.runInBackground; Application.runInBackground = true; }   // alt-tab must not drop everybody
            else Application.runInBackground = backgroundBefore;
        }
    }

    // ------------------------------------------------------------ smooth remote vehicles

    /// <summary>Two last poses with their arrival times: drawn a moment late so 10 poses a second look smooth and one lost packet does not show.</summary>
    private class Track
    {
        public Vehicle vehicle; public NetPose a, b; public float ta, tb;
        public const float Delay = 0.12f;
        public void Add(NetPose p, float now) { a = b; ta = tb; b = p; tb = now; if (ta <= 0f || tb - ta > 1.5f) { a = p; ta = now - 0.1f; } }
        public void Draw(float now)
        {
            if (vehicle == null || tb <= 0f) return;
            float k = Mathf.Clamp((now - Delay - ta) / Mathf.Max(0.02f, tb - ta), 0f, 1.5f);   // a little past the last pose, then wait
            if (Mathf.Abs(b.speed) < 0.2f) k = Mathf.Min(k, 1f);
            vehicle.ApplyRemotePose(a.position + (b.position - a.position) * k, Mathf.LerpAngle(a.yaw, b.yaw, Mathf.Min(k, 1f)), b.speed);
        }
    }

    private readonly Dictionary<ulong, Track> tracks = new Dictionary<ulong, Track>();

    // ------------------------------------------------------------ ping

    public void SendPing(CoopPing.Kind kind, Vector3 at)
    {
        if (!NetSession.IsOnline || backend == null) return;
        if (NetSession.IsHost) backend.SendToClients(NetProtocol.Make(NetProtocol.Ping, NetProtocol.I((long)backend.LocalId), NetProtocol.I((int)kind), NetText.V(at)), true);
        else backend.SendToHost(NetProtocol.Make(NetProtocol.Ping, NetProtocol.I((int)kind), NetText.V(at)), true);
    }

    private void ShowPing(ulong from, string kind, string at)
    {
        int k = NetProtocol.PI(kind);
        if (k < 0 || k > 2 || (Players.ContainsKey(from) && ChatSafety.IsBlocked(Players[from]))) return;
        if (CoopPing.Instance != null) CoopPing.Instance.Show(from, (CoopPing.Kind)k, NetText.PV(at));
    }
}
