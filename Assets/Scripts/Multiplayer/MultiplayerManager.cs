using System;
using System.Collections.Generic;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Co-op on one farm (host + up to 3 players), over the internet (Unity Relay join code, optional public games list)
/// or LAN / direct IP. Works through NetSession.Backend and NetSession.Online, so it has no Netcode or Unity Gaming
/// Services dependency. Every joining player sends the game version, anonymous player id and name (NetHandshake); the
/// host refuses wrong versions, banned or blocked players, strangers on a friends-only farm and a full farm. The host runs the real farm: it applies the requests clients send (interact, buy, sell, tractor work,
/// gifts), and every second sends the farm state (NetSyncState). Every player sends its own position ~10 times a
/// second; the host relays them. Also: emotes (1-4), quick chat (Enter, see MultiplayerPanel) and gifts.
/// A client's own save file is never touched while connected (SaveData session); gifts are added when leaving.
/// </summary>
[MazraaSystem(70)]
public partial class MultiplayerManager : MonoBehaviour
{
    private static readonly Key[] EmoteKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4 };
    public static MultiplayerManager Instance;

    public const string NameKey = "mazraa.mp.name";
    public const string AddressKey = "mazraa.mp.ip";
    public const string GiftsKey = "mazraa.mp.giftsReceived";
    public const string MaxPlayersKey = "mazraa.mp.maxPlayers", VisibilityKey = "mazraa.mp.visibility";
    public const float GiftRange = 8f;
    public const int GiftAmount = 5;

    private static readonly string[] Emotes = { "Hello!", "Dance time!", "Yalla, well done!", "Thank you!" };
    public static string EmoteText(int i) => Emotes[Mathf.Clamp(i, 0, Emotes.Length - 1)];

    public class ChatLine { public string text, from, message; public float time; }

    public string PlayerName { get; private set; }
    public string LastAddress { get; private set; }
    /// <summary>Last status/error, English Loc key.</summary>
    public string Status { get => S.status; private set => S.status = value ?? ""; }
    /// <summary>Everyone on the farm (including you): id -> name.</summary>
    public SortedDictionary<ulong, string> Players => S.players;
    public List<ChatLine> ChatLog => S.chat;
    /// <summary>Goods given to you as a visitor; added to your own farm when you leave.</summary>
    public Dictionary<string, float> PendingGifts => S.gifts;
    public IEnumerable<RemotePlayer> Remotes => remotes.Values;

    /// <summary>What an online step is waiting for (the menu shows a "please wait" line and a Cancel button).</summary>
    public enum OnlineStep { Idle, Hosting, Joining, Browsing }
    public OnlineStep Busy { get; private set; }
    /// <summary>The current session goes through a Unity Relay server (internet), not LAN.</summary>
    public bool IsOnlineSession { get => S.online; private set => S.online = value; }
    /// <summary>Host of an online farm: the 6-character code friends type ("" otherwise).</summary>
    public string JoinCode { get => S.joinCode; private set => S.joinCode = value; }
    /// <summary>Public farms found by the last BrowsePublic().</summary>
    public readonly List<LobbyInfo> PublicGames = new List<LobbyInfo>();
    public bool BrowsedOnce { get; private set; }
    /// <summary>Changes whenever the multiplayer state changes (menus rebuild their rows).</summary>
    public int StateVersion { get; private set; }
    /// <summary>Host: anonymous Unity player id of each player ("" on LAN).</summary>
    public Dictionary<ulong, string> PlayerIds => S.playerIds;
    /// <summary>Host: players banned until hosting stops.</summary>
    public readonly SessionBans Bans = new SessionBans();

    /// <summary>Farm size when hosting: 2-4 players including the host.</summary>
    public static int MaxPlayers
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(MaxPlayersKey, NetSession.MaxClients + 1), 2, NetSession.MaxClients + 1);
        set { PlayerPrefs.SetInt(MaxPlayersKey, Mathf.Clamp(value, 2, NetSession.MaxClients + 1)); PlayerPrefs.Save(); }
    }

    /// <summary>Who can find / join the farm. Friends only is the same setting as ChatSafety.Join (who can join).</summary>
    public static OnlineVisibility Visibility
    {
        get => ChatSafety.Join == ChatSafety.JoinMode.FriendsOnly ? OnlineVisibility.FriendsOnly
             : PlayerPrefs.GetInt(VisibilityKey, (int)OnlineVisibility.CodeOnly) == (int)OnlineVisibility.Public ? OnlineVisibility.Public : OnlineVisibility.CodeOnly;
        set
        {
            ChatSafety.Join = value == OnlineVisibility.FriendsOnly ? ChatSafety.JoinMode.FriendsOnly : ChatSafety.JoinMode.Anyone;
            if (value != OnlineVisibility.FriendsOnly) { PlayerPrefs.SetInt(VisibilityKey, (int)value); PlayerPrefs.Save(); }
        }
    }

    public static string VisibilityLabel(OnlineVisibility v) => v == OnlineVisibility.Public ? "Public (listed)" : v == OnlineVisibility.CodeOnly ? "Anyone with the code" : "Friends only";

    private readonly Dictionary<ulong, string> approvedNames = new Dictionary<ulong, string>();
    private readonly Dictionary<ulong, string> approvedIds = new Dictionary<ulong, string>();
    private int sessionMaxPlayers = NetSession.MaxClients + 1;
    private float marketTimer;
    private bool marketDirty;

    private readonly Dictionary<ulong, RemotePlayer> remotes = new Dictionary<ulong, RemotePlayer>();
    private readonly Dictionary<ulong, Vehicle> drivenBy = new Dictionary<ulong, Vehicle>();
    private readonly Dictionary<ulong, float> lastGift = new Dictionary<ulong, float>();
    private INetBackend backend;
    private bool inClientSession { get => S.client; set => S.client = value; }
    private NetPose lastSent;
    private float poseAge = 99f, syncAge = 99f;
    private string lastSync = "";
    private readonly Dictionary<ulong, string> approvedKeys = new Dictionary<ulong, string>();
    private float poseTimer, syncTimer, fieldTimer;
    /// <summary>Host: send every FarmCore field in full on the next frame (a player joined).</summary>
    public bool FieldsForce;
    private bool syncDirty;
    private Transform player;
    private Vector3 lastPlayerPos;
    private Transform remotesRoot;

    private void Awake()
    {
        Instance = this;
        if (carry != null) S = carry;   // the scene was rebuilt for a shared farm: the session goes on
        carry = null;
        NetWorld.Register(new FarmSection());
        NetWorld.Register(new ParkedSection());
        NetWorld.Register(new GreenhouseSection());
        NetWorld.Register(new SaveKeysSection("land", 2f, () => { if (WorldLand.Instance != null) WorldLand.Instance.Refresh(); }, "mazraa.world.land."));
        NetWorld.Register(new SaveKeysSection("goals", 1f, () => { if (MissionManager.Instance != null) MissionManager.Instance.ReloadEarly(); }, "mazraa.missionEarly"));
        foreach (var id in CraftNet.Actions)
        {
            string a = id;
            NetActions.Register(a, NetPermission.Helper, (who, args) => CraftNet.Handle(who.Position, a, args));
        }
        CraftNet.Send = (a, args) => { NetActions.Do(a, args); return true; };   // a refusal is shown by NetActions
        NetWorld.Register(new TextSection("craft", 1f, () => Crafting.Instance != null ? Crafting.Instance.Capture() : "", x => { if (Crafting.Instance != null) Crafting.Instance.Apply(x); }, () => { if (Crafting.Instance != null) Crafting.Instance.ReloadLocal(); }));
        NetWorld.Register(new TextSection("gather", 1f, () => GatherNodes.Instance != null ? GatherNodes.Instance.Capture() : "", x => { if (GatherNodes.Instance != null) GatherNodes.Instance.Apply(x); }, () => { if (GatherNodes.Instance != null) GatherNodes.Instance.ReloadLocal(); }));
        NetActions.Register("land.buy", NetPermission.Partner, (who, a) =>
        {
            var land = WorldLand.Instance;
            var parcel = land != null && OpenWorld.Instance != null && OpenWorld.Instance.Layout != null ? OpenWorld.Instance.Layout.Parcels.Find(x => x.id == NetText.Arg(a, 0)) : null;
            string why = land == null ? "Not for sale" : land.BlockReason(parcel);
            if (why != null) return why;
            FieldsForce = true;
            return land.Buy(parcel) ? null : "Not for sale";
        });
        PlayerName = SaveData.GetString(NameKey, "");
        if (string.IsNullOrEmpty(PlayerName)) PlayerName = PlayerNames.Current;   // picked from the list, never typed
        LastAddress = SaveData.GetString(AddressKey, "127.0.0.1");
        remotesRoot = new GameObject("Remote Players").transform;
    }

    private void Start() => Attach();

    private void OnDestroy()
    {
        Detach();
        if (Time.frameCount - reloadFrame < 3) carry = S;
        if (Instance == this) Instance = null;
    }

    private void OnApplicationQuit()
    {
        quitting = true;
        if (NetSession.IsHost && IsOnlineSession) NetSession.Online.CloseLobby();
        if (NetSession.IsHost) foreach (var id in new List<ulong>(backend.ClientIds)) backend.Kick(id, NetHandshake.Closed);
        if (inClientSession) { if (S.swapped) SettleHome(); else EndClientSession(); }
        SaveData.Flush(true);
    }

    // ------------------------------------------------------------ backend wiring

    private void Attach()
    {
        if (backend == NetSession.Backend) return;
        Detach();
        backend = NetSession.Backend;
        backend.ApprovalCheck = Approve;
        backend.Received += OnReceived;
        backend.ClientConnected += OnClientConnected;
        backend.ClientDisconnected += OnClientDisconnected;
        backend.Connected += OnConnected;
        backend.Disconnected += OnDisconnected;
    }

    private void Detach()
    {
        if (backend == null) return;
        backend.ApprovalCheck = null;
        backend.Received -= OnReceived;
        backend.ClientConnected -= OnClientConnected;
        backend.ClientDisconnected -= OnClientDisconnected;
        backend.Connected -= OnConnected;
        backend.Disconnected -= OnDisconnected;
        backend = null;
    }

    // ------------------------------------------------------------ menu actions

    public void SetPlayerName(string playerName)
    {
        playerName = NetProtocol.Clean(playerName, 20);
        if (playerName.Length == 0 || playerName == PlayerName) return;
        PlayerName = playerName;
        if (!SaveData.InSession) { SaveData.SetString(NameKey, PlayerName); SaveData.Save(); }
        if (NetSession.IsClient) backend.SendToHost(NetProtocol.Make(NetProtocol.Hello, PlayerName), true);
        else if (NetSession.IsHost) { Players[backend.LocalId] = PlayerName; BroadcastRoster(); }
    }

    /// <summary>Use the name picked from the list in the settings (PlayerNames.Current). Returns the name.</summary>
    public string UseGeneratedName()
    {
        string n = PlayerNames.Current;
        if (n != PlayerName) SetPlayerName(n);
        return PlayerName;
    }

    /// <summary>LAN / direct IP host on port 7777.</summary>
    public bool Host()
    {
        Attach();
        if (NetSession.IsOnline || Busy != OnlineStep.Idle) return false;
        if (!backend.Available) { Status = "Multiplayer needs the Netcode package (see Documentation.txt)"; Changed(); return false; }
        if (!backend.StartHost(NetSession.DefaultPort)) { Status = "Could not host - is port 7777 already in use?"; Changed(); return false; }
        IsOnlineSession = false;
        BeginHosting();
        JoinCode = LanCodes.Encode(MultiplayerPanel.LanAddress());
        Status = "Hosting on port 7777 - friends join with your IP address";
        if (JoinCode.Length > 0) Say(Mp.Tr("Friends on the same Wi-Fi type the code {0}", JoinCodes.Pretty(JoinCode)));
        Changed();
        return true;
    }

    /// <summary>LAN / direct IP: join a host's address.</summary>
    public bool Join(string address)
    {
        Attach();
        if (NetSession.IsOnline || backend.Connecting || Busy != OnlineStep.Idle) return false;
        address = (address ?? "").Trim();
        if (address.Length == 0) address = "127.0.0.1";
        LastAddress = address;
        SaveData.SetString(AddressKey, address); SaveData.Save();
        if (!backend.Available) { Status = "Multiplayer needs the Netcode package (see Documentation.txt)"; Changed(); return false; }
        IsOnlineSession = false;
        backend.ConnectPayload = HandshakePayload();
        if (!backend.StartClient(address, NetSession.DefaultPort)) { Status = "Could not connect - check the IP address"; Changed(); return false; }
        Status = "Connecting...";
        Changed();
        return true;
    }

    /// <summary>True when internet play (Unity Relay) can be used in this build.</summary>
    public static bool OnlineAvailable => NetSession.Backend.Available && NetSession.Online.Available;

    /// <summary>Internet host: reserve a Relay server, show the join code, list the farm when it is public.
    /// Returns false when it can't even start (the reason is in Status).</summary>
    public bool HostOnline()
    {
        Attach();
        if (NetSession.IsOnline || backend.Connecting || Busy != OnlineStep.Idle) return false;
        if (!OnlineAvailable) { Status = OnlineErrors.Message(OnlineError.NotSetUp); Changed(); return false; }
        EnsureListedName();
        Busy = OnlineStep.Hosting;
        Status = "Starting your online farm...";
        Changed();
        int max = MaxPlayers;
        NetSession.Online.CreateRelay(max, (err, code) =>
        {
            if (Busy != OnlineStep.Hosting) return;   // cancelled meanwhile
            Busy = OnlineStep.Idle;
            if (err != OnlineError.None) { OnlineFailed(err); return; }
            if (!JoinCodes.IsValid(code) || !backend.StartRelayHost()) { OnlineFailed(OnlineError.ServiceError); return; }
            IsOnlineSession = true;
            JoinCode = JoinCodes.Normalize(code);
            BeginHosting();
            sessionMaxPlayers = max;
            Status = "Hosting online - friends join with your code";
            if (Visibility == OnlineVisibility.Public)
                NetSession.Online.PublishLobby(new LobbyInfo
                {
                    farmName = GameModes.CurrentFarmNameRaw, map = Regions.CurrentId, code = JoinCode, version = NetHandshake.GameVersion,
                    players = Players.Count, maxPlayers = max,
                }, e2 =>
                {
                    if (e2 != OnlineError.None && NetSession.IsHost) { Status = "Hosting online - the farm could not be listed, share your code instead"; Changed(); }
                });
            Say(Mp.Tr("Your join code: {0}", JoinCodes.Pretty(JoinCode)));
            Changed();
        });
        return true;
    }

    /// <summary>Internet: join a friend's farm with their join code. Returns false when the code isn't valid.</summary>
    public bool JoinWithCode(string code)
    {
        Attach();
        if (NetSession.IsOnline || backend.Connecting || Busy != OnlineStep.Idle) return false;
        code = JoinCodes.Normalize(code);
        string near = LanCodes.Decode(code);
        if (near.Length > 0) return Join(near);   // a friend on the same network
        if (!OnlineAvailable) { Status = OnlineErrors.Message(OnlineError.NotSetUp); Changed(); return false; }
        if (!JoinCodes.IsValid(code)) { Status = OnlineErrors.Message(OnlineError.WrongCode); Changed(); return false; }
        EnsureListedName();
        Busy = OnlineStep.Joining;
        Status = "Finding your friend's farm...";
        Changed();
        NetSession.Online.JoinRelay(code, err =>
        {
            if (Busy != OnlineStep.Joining) return;
            Busy = OnlineStep.Idle;
            if (err != OnlineError.None) { OnlineFailed(err); return; }
            IsOnlineSession = true;
            S.codeUsed = code;
            backend.ConnectPayload = HandshakePayload();
            if (!backend.StartRelayClient()) { IsOnlineSession = false; OnlineFailed(OnlineError.ServiceError); return; }
            Status = "Connecting...";
            Changed();
        });
        return true;
    }

    /// <summary>Internet: look for public farms (same game version, room left). Results in PublicGames.</summary>
    public bool BrowsePublic()
    {
        Attach();
        if (Busy != OnlineStep.Idle) return false;
        if (!OnlineAvailable) { Status = OnlineErrors.Message(OnlineError.NotSetUp); Changed(); return false; }
        Busy = OnlineStep.Browsing;
        Status = "Looking for public farms...";
        Changed();
        NetSession.Online.QueryLobbies(NetHandshake.GameVersion, (err, list) =>
        {
            if (Busy != OnlineStep.Browsing) return;
            Busy = OnlineStep.Idle;
            BrowsedOnce = true;
            PublicGames.Clear();
            if (err != OnlineError.None) { OnlineFailed(err); return; }
            foreach (var l in list) if (l != null && JoinCodes.IsValid(l.code) && l.version == NetHandshake.GameVersion && l.players < l.maxPlayers) PublicGames.Add(l);
            Status = PublicGames.Count == 0 ? "No public farms right now - host one, or join a friend with a code" : "";
            Changed();
        });
        return true;
    }

    /// <summary>Stop waiting for an online step (results that arrive later are ignored).</summary>
    public void CancelOnline()
    {
        if (Busy == OnlineStep.Idle) return;
        Busy = OnlineStep.Idle;
        Status = "Cancelled";
        Changed();
    }

    private void OnlineFailed(OnlineError err)
    {
        Status = OnlineErrors.Message(err);
        Say(Mp.Tr(Status));
        Changed();
    }

    /// <summary>Online, strangers see your name: it must come from the generated list.</summary>
    private void EnsureListedName()
    {
        if (!PlayerNames.IsGenerated(PlayerName)) PlayerName = PlayerNames.Current;
    }

    private string HandshakePayload() => NetHandshake.Encode(NetHandshake.GameVersion, IsOnlineSession ? NetSession.Online.PlayerId : "", PlayerName, NetWire.Protocol, NetHandshake.Token);

    private void BeginHosting()
    {
        S.ClearPeople(); S.ClearWorld();
        ForgetGuests();
        NetWorld.Restart();
        Bans.Clear();
        sessionMaxPlayers = MaxPlayers;
        Players[backend.LocalId] = PlayerName;
        syncDirty = true;
        marketDirty = true;
    }

    private void Changed() => StateVersion++;

    /// <summary>Leave or stop hosting. ownFarm: a guest's own farm is loaded again (not when another farm is about to load anyway).</summary>
    public void Leave(bool ownFarm = true)
    {
        reloadOwn = ownFarm;
        bool wasClient = inClientSession;
        bool wasHost = NetSession.IsHost;
        if (wasHost && IsOnlineSession) NetSession.Online.CloseLobby();
        Busy = OnlineStep.Idle;
        S.reconnecting = false; NetSession.Holding = false;
        if (wasHost)
        {   // everybody is told why, and this farm is on disk before the connection goes
            foreach (var id in new List<ulong>(backend.ClientIds)) backend.Kick(id, NetHandshake.Closed);
            if (FarmFields.Instance != null) FarmFields.Instance.SaveAll();
            SaveData.Flush(true);
        }
        else if (wasClient && NetSession.IsClient) backend.SendToHost(NetProtocol.Make(NetProtocol.Bye), true);
        if (backend != null) backend.Leave();
        CleanupSession();
        Status = wasClient ? "You left the farm - back on your own farm" : wasHost ? "Stopped hosting" : "";
        if (Status.Length > 0) SayHome(Status);
        Changed();
        reloadOwn = true;
    }

    private bool reloadOwn = true;

    // ------------------------------------------------------------ host tools: approval, kick, ban

    /// <summary>Host: decide on a joining player before they are connected (null = welcome, else a reason code).</summary>
    public string Approve(ulong clientId, string payload)
    {
        var r = NetHandshake.Decode(payload);
        if (!NetHandshake.Compatible(r)) return NetHandshake.VersionReason();
        string n = r.name;
        if (IsOnlineSession && !PlayerNames.IsGenerated(n)) return NetHandshake.BadName;
        if (Bans.IsBanned(r.playerId, n)) return NetHandshake.Banned;
        if (ChatSafety.IsBlocked(n)) return NetHandshake.Blocked;
        if (ChatSafety.Join == ChatSafety.JoinMode.FriendsOnly && !ChatSafety.IsFriend(n)) return NetHandshake.FriendsOnly;
        string key = !string.IsNullOrEmpty(r.playerId) ? r.playerId : r.token ?? "";
        ulong ghost = 0; int kept = 0;
        if (key.Length > 0) foreach (var kv in S.keys) if (kv.Value == key && kv.Key != clientId && Players.ContainsKey(kv.Key)) ghost = kv.Key;
        foreach (var a in S.away) if (a.Key != key && a.Value.until > Time.unscaledTime) kept++;   // places of players who dropped out
        if (Players.Count + approvedNames.Count + kept - (ghost != 0 ? 1 : 0) >= sessionMaxPlayers) return NetHandshake.Full;
        if (ghost != 0)
        {   // the same player is back before their old connection timed out
            backend.Kick(ghost, "");
            if (Players.ContainsKey(ghost)) Forget(ghost, false);
        }
        approvedKeys[clientId] = key;
        approvedNames[clientId] = n.Length > 0 ? n : "Player " + clientId;
        approvedIds[clientId] = r.playerId ?? "";
        return null;
    }

    /// <summary>Host: remove a player from the farm (they may join again).</summary>
    public void Kick(ulong id)
    {
        if (!NetSession.IsHost || id == backend.LocalId) return;
        string n = Players.ContainsKey(id) ? Players[id] : "Player " + id;
        leaving.Add(id);
        backend.Kick(id, NetHandshake.Kicked);
        Say(Mp.Tr("{0} was removed from the farm", Mp.Name(n)));
        Changed();
    }

    /// <summary>Host: remove a player and keep them out until you stop hosting.</summary>
    public void Ban(ulong id)
    {
        if (!NetSession.IsHost || id == backend.LocalId) return;
        string n = Players.ContainsKey(id) ? Players[id] : "Player " + id;
        Bans.Add(PlayerIds.ContainsKey(id) ? PlayerIds[id] : "", n);
        leaving.Add(id);
        backend.Kick(id, NetHandshake.Banned);
        Say(Mp.Tr("{0} is banned from this session", Mp.Name(n)));
        Changed();
    }

    // ------------------------------------------------------------ connection events

    private void OnClientConnected(ulong id)
    {
        if (!NetSession.IsHost) return;
        string n, pid, key;
        approvedKeys.TryGetValue(id, out key);
        approvedKeys.Remove(id);
        approvedNames.TryGetValue(id, out n);
        approvedIds.TryGetValue(id, out pid);
        approvedNames.Remove(id); approvedIds.Remove(id);
        if (Players.Count >= sessionMaxPlayers) { backend.Kick(id, NetHandshake.Full); return; }   // the farm is full
        Players[id] = string.IsNullOrEmpty(n) ? "Player " + id : n;
        PlayerIds[id] = pid ?? "";
        S.keys[id] = key ?? "";
        S.levels[id] = CoopRules.For(key);
        S.roles.Remove(id);
        leaving.Remove(id); quiet[id] = 0f; rates.Remove(id);
        bool back = !string.IsNullOrEmpty(key) && S.away.Remove(key);
        var me = LocalPose();
        backend.SendToClient(id, NetProtocol.Make(NetProtocol.Welcome, NetProtocol.I((long)id), WorldStamp, NetText.V(me.position), NetText.A(me.yaw)), true);
        BroadcastRoster();
        if (!string.IsNullOrEmpty(n)) Say(Mp.Tr(back ? "{0} is back on the farm" : "{0} joined the farm", Mp.Name(n)));
        Signals.Raise(new PlayerPresenceSignal { ClientId = id, Name = Players[id], Joined = true });
        syncDirty = true;
        marketDirty = true;
        FieldsForce = true;   // the new player gets every field and the irrigation network
        LobbyCount();
        Changed();
    }

    private void OnClientDisconnected(ulong id)
    {
        approvedNames.Remove(id); approvedIds.Remove(id); approvedKeys.Remove(id);
        if (!NetSession.IsHost || !Players.ContainsKey(id)) return;
        string key;
        bool lost = !leaving.Remove(id) && S.keys.TryGetValue(id, out key) && key.Length > 0;
        Say(Mp.Tr(lost ? "{0} lost the connection - their place is kept for 2 minutes" : "{0} left the farm", Mp.Name(Players[id])));
        Forget(id, lost);
        LobbyCount();
        Changed();
    }

    /// <summary>Host: a guest is gone; keep their place when the connection was lost.</summary>
    private void Forget(ulong id, bool keepPlace)
    {
        string n, key;
        Players.TryGetValue(id, out n);
        if (keepPlace && S.keys.TryGetValue(id, out key) && !string.IsNullOrEmpty(key)) S.away[key] = new Away { name = n, until = Time.unscaledTime + KeepPlaceSeconds };
        Players.Remove(id); PlayerIds.Remove(id);
        S.keys.Remove(id); S.roles.Remove(id); S.levels.Remove(id);
        worldOut.Remove(id); quiet.Remove(id); rates.Remove(id); lastRefusal.Remove(id); lastGift.Remove(id);
        RemoveRemote(id);
        BroadcastRoster();
        Signals.Raise(new PlayerPresenceSignal { ClientId = id, Name = n ?? "", Joined = false });
    }

    private void ForgetGuests() { approvedNames.Clear(); approvedIds.Clear(); approvedKeys.Clear(); worldOut.Clear(); quiet.Clear(); rates.Clear(); lastRefusal.Clear(); leaving.Clear(); lastGift.Clear(); lastSync = ""; }

    /// <summary>Public online farm: keep the player count in the games list up to date.</summary>
    private void LobbyCount()
    {
        if (IsOnlineSession && NetSession.IsHost && Visibility == OnlineVisibility.Public) NetSession.Online.UpdateLobby(Players.Count);
    }

    private void OnConnected()
    {
        bool back = S.reconnecting;
        S.reconnecting = S.trying = false; S.silence = 0f; S.ticket++;
        NetSession.Holding = false;
        BeginClientSession();
        Status = back ? "You are back on the farm" : "Connected - you are on the host's farm";
        backend.SendToHost(NetProtocol.Make(NetProtocol.Hello, PlayerName, S.stamp), true);   // the world I already have; the host sends it when it is another one
        backend.SendToHost(NetProtocol.Make(NetProtocol.RoleSet, NetProtocol.I((int)CoopRoles.Mine)), true);
        lastSent = default(NetPose); poseAge = 99f;
        Say(Mp.Tr(Status));
        Changed();
    }

    private void OnDisconnected()
    {
        bool was = inClientSession;
        bool online = IsOnlineSession;
        string reason = NetHandshake.ReasonMessage(backend != null ? backend.DisconnectReason : "");
        if (S.reconnecting)
        {   // a try to come back failed; only a clear answer from the host ends it
            if (reason.Length > 0) GiveUp(reason); else RetryLater();
            return;
        }
        if (was && reason.Length == 0 && S.stamp.Length > 0) { BeginReconnect(); return; }
        CleanupSession();
        if (reason.Length > 0) Status = reason;
        else if (was) Status = "The host left the game";
        else Status = online ? "Could not connect to the farm - the host may have left" : "Could not connect - check the IP address and firewall";
        SayHome(Status);
        Changed();
    }

    private void CleanupSession()
    {
        foreach (var id in new List<ulong>(remotes.Keys)) RemoveRemote(id);
        if (inClientSession && S.swapped)
        {   // the scene shows the host's farm: build your own again
            inClientSession = false;
            reloadFrame = Time.frameCount;
            SaveSlots.ReloadWorld(SettleHome);
        }
        else if (inClientSession) { EndClientSession(); NetWorld.RestoreLocal(); }
        S.ClearPeople(); S.ClearWorld();
        ForgetGuests();
        NetSession.MenuHold = false;
        IsOnlineSession = false;
        JoinCode = "";
        Bans.Clear();
    }

    // ------------------------------------------------------------ client session (save isolation)

    /// <summary>Joined someone's farm: stop writing our own save, let the host drive missions and the calendar.</summary>
    public void BeginClientSession()
    {
        if (inClientSession) return;
        inClientSession = true;
        PendingGifts.Clear();
        SaveData.BeginSession();
        if (MissionManager.Instance != null) MissionManager.Instance.enabled = false;   // progress comes from the host
        if (WorldClock.Instance != null) WorldClock.Instance.FollowRemote = true;
    }

    /// <summary>Back to our own farm: reload the synced values from our save (untouched while away) plus gifts.</summary>
    public void EndClientSession()
    {
        if (!inClientSession) return;
        inClientSession = false;
        SaveData.EndSession();
        if (reloadOwn && !quitting && SaveSlots.ReloadAfterCoop)
        {
            // the farm is loaded afresh from our save, so only the gifts have to get into it
            foreach (var g in PendingGifts) if (g.Value > 0f) SaveData.SetFloat("mazraa.store." + g.Key, SaveData.GetFloat("mazraa.store." + g.Key, 0f) + g.Value);
            if (PendingGifts.Count > 0) SaveData.SetInt(GiftsKey, SaveData.GetInt(GiftsKey, 0) + PendingGifts.Count);
            PendingGifts.Clear();
            if (SaveSlots.ReloadOwn()) return;
        }
        var eco = EconomyManager.Instance;
        if (eco != null)
        {
            var goods = new Dictionary<string, float>();
            foreach (var g in eco.Data.goods)
            {
                float v = SaveData.GetFloat("mazraa.store." + g.id, 0f);
                float gift;
                if (PendingGifts.TryGetValue(g.id, out gift) && gift > 0f) { v += gift; SaveData.SetFloat("mazraa.store." + g.id, v); }
                goods[g.id] = v;
            }
            eco.ApplyRemote(SaveData.GetInt("mazraa.money", 500), goods);
        }
        if (PendingGifts.Count > 0)
        {
            SaveData.SetInt(GiftsKey, SaveData.GetInt(GiftsKey, 0) + PendingGifts.Count);
            Say(Mp.Tr("Gifts from your friends are in your farm storage"));
        }
        PendingGifts.Clear();
        SaveData.Save();
        var clock = WorldClock.Instance;
        if (clock != null)
        {
            clock.FollowRemote = false;
            clock.ApplyRemote(Mathf.Max(1, SaveData.GetInt("mazraa.day", 1)), SaveData.GetFloat("mazraa.dayProgress", 0.25f), (Weather)SaveData.GetInt("mazraa.weather", 0));
        }
        var mm = MissionManager.Instance;
        if (mm != null)
        {
            mm.ApplyRemote(SaveData.GetInt("mazraa.mission", 0), SaveData.GetFloat("mazraa.missionProgress", 0f), false);
            mm.enabled = true;
        }
        if (FarmFields.Instance != null) FarmFields.Instance.ReloadLocal();
        if (IrrigationSystem.Instance != null) IrrigationSystem.Instance.Load();
        if (MarketManager.Instance != null) MarketManager.Instance.ReloadLocal();
        SaveData.Flush(true);
    }

    private bool quitting;

    // ------------------------------------------------------------ frame

    private void Update()
    {
        Attach();   // a network backend may register after this system started
        float dt = Time.unscaledDeltaTime;
        NetSession.Online.Tick(dt);
        if (S.say.Length > 0 && !LoadingScreen.Visible) { Say(Mp.Tr(S.say)); S.say = ""; }
        if (!NetSession.IsOnline)
        {
            if (hosting) HostingLost();
            return;
        }
        hosting = NetSession.IsHost;
        HoldLocalSim();
        if (S.reconnecting) { TickReconnect(dt); return; }
        TickLoading(dt);
        if (S.client && S.stamp.Length > 0 && !S.loading && (S.silence += Mathf.Min(dt, 0.25f)) > SilenceSeconds) { backend.Leave(); BeginReconnect(); return; }
        foreach (var t in tracks.Values) t.Draw(Time.unscaledTime);

        poseTimer -= dt; poseAge += dt;
        if (poseTimer <= 0f) { poseTimer = 0.1f; SendPose(); }

        if (NetSession.IsHost)
        {
            SendWorldParts(dt);
            foreach (var id in new List<ulong>(quiet.Keys))
                if ((quiet[id] += Mathf.Min(dt, 0.25f)) > SilenceSeconds && remotes.ContainsKey(id)) RemoveRemote(id);   // phone in the background: free the vehicle they drove
            if (Players.Count > 1) foreach (var m in NetWorld.HostMessages(dt)) backend.SendToClients(m, true);
            syncAge += dt;
            syncTimer -= Time.unscaledDeltaTime;
            fieldTimer -= Time.unscaledDeltaTime;
            if (syncTimer <= 0f || syncDirty)
            {
                var now = NetSyncState.Capture();
                float at = now.dayProgress; now.dayProgress = 0f;
                string same = now.Encode(); now.dayProgress = at;
                if (syncDirty || same != lastSync || syncAge >= 5f) { backend.SendToClients(now.Encode(), true); lastSync = same; syncAge = 0f; }   // the clock runs by itself between two syncs
                syncTimer = 1f; syncDirty = false;
            }
            if (fieldTimer <= 0f || FieldsForce)
            {   // FarmCore cells: deltas 4 times a second while someone works a field, a snapshot of one field every few seconds
                foreach (var m in FarmNet.HostMessages(0.25f, FieldsForce)) backend.SendToClients(m, true);
                foreach (var m in BuildNet.HostMessages(0.25f, FieldsForce)) backend.SendToClients(m, true);   // player-built parts
                fieldTimer = 0.25f; FieldsForce = false;
            }
            marketTimer -= Time.unscaledDeltaTime;
            if ((marketTimer <= 0f || marketDirty) && MarketManager.Instance != null)
            {   // prices, supply, demand events and the contracts board (every 5 s, or right after a change)
                marketTimer = 5f; marketDirty = false;
                backend.SendToClients(MarketManager.Instance.EncodeSync(), true);
            }
        }

        var kb = Keyboard.current;
        bool uiOpen = (UIManager.Instance != null && UIManager.Instance.IsUIOpened) || Time.timeScale == 0f;
        if (kb != null && !uiOpen && !NetSession.Typing && Vehicle.Current == null)
        {
            for (int i = 0; i < EmoteKeys.Length; i++)
                if (kb[EmoteKeys[i]].wasPressedThisFrame) SendEmote(i);
        }
    }

    private Transform PlayerTransform()
    {
        if (player == null)
        {
            var p = FindAnyObjectByType<StarterAssetsInputs>();
            if (p != null) player = p.transform;
        }
        return player;
    }

    /// <summary>Where this player is now (on foot, or the vehicle they drive).</summary>
    public NetPose LocalPose()
    {
        var v = Vehicle.Current;
        if (v != null) return new NetPose { position = v.transform.position, yaw = v.transform.eulerAngles.y, vehicle = NetIds.Of(v), speed = v.Speed };
        var p = PlayerTransform();
        if (p == null) return new NetPose { vehicle = "" };
        return new NetPose { position = p.position, yaw = p.eulerAngles.y, vehicle = "" };
    }

    private bool hosting;

    /// <summary>Hosting stopped without Leave() (network card gone, relay server closed, phone was asleep).</summary>
    private void HostingLost()
    {
        hosting = false;
        if (S.client || Players.Count == 0) return;
        if (FarmFields.Instance != null) FarmFields.Instance.SaveAll();
        SaveData.Flush(true);
        CleanupSession();
        SetStatus("Hosting stopped - the connection was lost. Your farm is saved");
        Say(Mp.Tr(Status));
    }

    private void SendPose()
    {
        var pose = LocalPose();
        if (pose.vehicle.Length == 0)
        {   // walking speed from the last pose (sent every 0.1 s) so others see walk/run animations
            pose.speed = Mathf.Min((pose.position - lastPlayerPos).magnitude / 0.1f, 20f);
            lastPlayerPos = pose.position;
        }
        if (!pose.Moved(lastSent) && poseAge < 1f) return;   // standing still: once a second is enough
        lastSent = pose; poseAge = 0f;
        if (NetSession.IsHost)
        {
            var f = new List<string> { NetProtocol.I((long)backend.LocalId) };
            f.AddRange(pose.Fields());
            backend.SendToClients(NetProtocol.Make(NetProtocol.Pose, f.ToArray()), false);
        }
        else backend.SendToHost(NetProtocol.Make(NetProtocol.Pose, pose.Fields()), false);
    }

    // ------------------------------------------------------------ friendly extras

    public void SendEmote(int index)
    {
        if (!NetSession.IsOnline) return;
        index = Mathf.Clamp(index, 0, Emotes.Length - 1);
        Say(Mp.Tr("You") + ": " + Mp.Tr(EmoteText(index)));
        if (NetSession.IsHost) backend.SendToClients(NetProtocol.Make(NetProtocol.Emote, NetProtocol.I((long)backend.LocalId), NetProtocol.I(index)), true);
        else backend.SendToHost(NetProtocol.Make(NetProtocol.Emote, NetProtocol.I(index)), true);
    }

    public void SendChat(string text)
    {
        text = ChatSafety.Filter(NetProtocol.Clean(text, 80));
        if (!NetSession.IsOnline || text.Length == 0) return;
        if (ChatSafety.Chat == ChatSafety.ChatMode.Off) { Say(Mp.Tr("Chat is off (Co-op menu > Chat)")); return; }
        ChatLog.Add(new ChatLine { text = PlayerName + ": " + text, from = PlayerName, message = text, time = Time.unscaledTime });
        if (ChatLog.Count > 30) ChatLog.RemoveAt(0);
        if (NetSession.IsHost) backend.SendToClients(NetProtocol.Make(NetProtocol.Chat, NetProtocol.I((long)backend.LocalId), text), true);
        else backend.SendToHost(NetProtocol.Make(NetProtocol.Chat, text), true);
    }

    /// <summary>Incoming chat: filtered, and hidden when the sender is blocked or chat is limited (ChatSafety).
    /// Returns the text to show in a bubble, or null.</summary>
    private string AddChat(string from, string text)
    {
        text = ChatSafety.Filter(text);
        if (!recent.ContainsKey(from)) recent[from] = new List<string>();
        recent[from].Add(text);
        if (recent[from].Count > 5) recent[from].RemoveAt(0);
        if (!ChatSafety.ShouldShow(from)) return null;
        ChatLog.Add(new ChatLine { text = from + ": " + text, from = from, message = text, time = Time.unscaledTime });
        if (ChatLog.Count > 30) ChatLog.RemoveAt(0);
        return text;
    }

    private readonly Dictionary<string, List<string>> recent = new Dictionary<string, List<string>>();

    /// <summary>Last few messages a player sent (kept even when hidden, for reports).</summary>
    public List<string> RecentMessages(string name) => recent.ContainsKey(name) ? new List<string>(recent[name]) : new List<string>();

    /// <summary>Block a player: hide their chat; the host also removes them from the farm.</summary>
    public void Block(ulong id, string name)
    {
        ChatSafety.SetBlocked(name, true);
        ChatLog.RemoveAll(c => c.from == name);
        if (NetSession.IsHost && id != backend.LocalId && Players.ContainsKey(id)) { leaving.Add(id); backend.Kick(id, NetHandshake.Blocked); }
        Say(Mp.Tr("{0} is blocked", Mp.Name(name)));
    }

    /// <summary>Report a player: saves the report, blocks them and returns the e-mail link to send it to the Mazraa team.</summary>
    public string Report(ulong id, string name, string reason)
    {
        string url = ChatSafety.Report(name, RecentMessages(name), reason);
        Block(id, name);
        Say(Mp.Tr("Report saved - thank you. {0} is blocked", Mp.Name(name)));
        return url;
    }

    /// <summary>The nearest other player within gift range who is a visitor (gifts go home with them), or null.</summary>
    public RemotePlayer NearestGiftTarget()
    {
        var me = LocalPose();
        RemotePlayer best = null; float bestD = GiftRange;
        foreach (var r in remotes.Values)
        {
            if (r == null || r.VehicleId.Length > 0 || r.Id == HostId) continue;
            float d = Vector3.Distance(r.TargetPosition, me.position);
            if (d <= bestD) { bestD = d; best = r; }
        }
        return best;
    }

    private ulong HostId => 0UL;   // Netcode's server client id

    /// <summary>Give GiftAmount of a good from the farm storage to a visiting player (they take it home).</summary>
    public void SendGift(ulong toId, string goodId)
    {
        if (!NetSession.IsOnline || string.IsNullOrEmpty(goodId)) return;
        string msg = NetProtocol.Make(NetProtocol.Gift, NetProtocol.I((long)toId), goodId, NetProtocol.I(GiftAmount));
        if (NetSession.IsHost) HostGift(backend.LocalId, msg);
        else backend.SendToHost(msg, true);
    }

    // ------------------------------------------------------------ receiving

    private void OnReceived(ulong sender, string msg)
    {
        try
        {
            if (NetSession.IsHost && msg != null && msg.Length > (msg.StartsWith(BuildNet.Edit) ? NetWire.MaxFromGuest * 4 : NetWire.MaxFromGuest)) return;
            var p = NetProtocol.Split(msg);
            S.silence = 0f;
            if (NetSession.IsHost) HostReceive(sender, p, msg);
            else if (NetSession.IsClient) ClientReceive(p, msg);
        }
        catch (Exception e) { Debug.LogWarning("[Multiplayer] Bad message ignored: " + e.Message); }
    }

    private void HostReceive(ulong sender, string[] p, string msg)
    {
        if (sender == backend.LocalId) return;   // the host acts directly, never through messages to itself
        string type = p[0];
        string who = Players.ContainsKey(sender) ? Players[sender] : "Player " + sender;
        quiet[sender] = 0f;
        if (!InRate(sender, type == NetProtocol.Pose ? "pose" : type == NetProtocol.FieldWork ? "field" : type == NetProtocol.Action ? "do." + NetProtocol.Field(p, 1) : "other",
                    type == NetProtocol.Pose ? 20f : type == NetProtocol.FieldWork ? 60f : type == NetProtocol.Action ? Mathf.Max(1f, NetActions.PerSecond(NetProtocol.Field(p, 1))) : 10f, 60f)) return;
        if (type == NetProtocol.Hello)
        {
            if (p.Length >= 3 && Players.ContainsKey(sender)) WorldFor(sender, NetProtocol.Field(p, 2));
            string n = NetProtocol.Clean(NetProtocol.Field(p, 1), 20);
            if (n.Length == 0) n = "Player " + sender;
            if (IsOnlineSession && !PlayerNames.IsGenerated(n)) n = Players.ContainsKey(sender) ? Players[sender] : "Player " + sender;   // strangers: list names only
            if (!ChatSafety.AllowJoin(n))
            {
                backend.Kick(sender, ChatSafety.IsBlocked(n) ? NetHandshake.Blocked : NetHandshake.FriendsOnly);
                Say(Mp.Tr(ChatSafety.IsBlocked(n) ? "{0} is blocked and can't join your farm" : "{0} can't join: only friends can join your farm", Mp.Name(n)));
                return;
            }
            bool first = !Players.ContainsKey(sender) || Players[sender] == "Player " + sender;
            if (!first && Players[sender] == n) return;   // already announced on connect
            Players[sender] = n;
            if (remotes.ContainsKey(sender)) remotes[sender].SetName(n);
            BroadcastRoster();
            if (first) Say(Mp.Tr("{0} joined the farm", Mp.Name(n)));
            Changed();
        }
        else if (type == NetProtocol.Pose)
        {
            var pose = NetPose.Parse(p, 1);
            if (pose.vehicle.Length > 0)
            {   // one driver per vehicle, and the host decides who
                var v = NetIds.Find<Vehicle>(pose.vehicle);
                string why = LevelOf(sender) < NetPermission.Helper ? NetActions.NoPermission : v != null && (v.IsDriving || DrivenByOther(v, sender)) ? "Someone is already driving this" : null;
                if (why != null)
                {
                    if (InRate(sender, "eject", 1f, 1f)) backend.SendToClient(sender, NetProtocol.Make(NetProtocol.Eject, pose.vehicle, why), true);
                    pose.vehicle = "";
                }
            }
            ApplyRemotePose(sender, pose);
            var f = new List<string> { NetProtocol.I((long)sender) };
            f.AddRange(pose.Fields());
            SendToOthers(sender, NetProtocol.Make(NetProtocol.Pose, f.ToArray()), false);
        }
        else if (type == NetProtocol.Interact) { if (Allowed(sender, NetPermission.Helper)) AsGuest(sender, () => HostInteract(sender, NetProtocol.Field(p, 1))); }
        else if (type == NetProtocol.Buy) { if (Allowed(sender, NetPermission.Helper)) AsGuest(sender, () => HostBuy(sender, who, NetProtocol.Field(p, 1))); }
        else if (type == NetProtocol.Sell) { if (Allowed(sender, NetPermission.Helper)) AsGuest(sender, () => HostSell(sender, who, NetProtocol.DecodeGoods(NetProtocol.Field(p, 1)))); }
        else if (type == NetProtocol.Gift) { if (Allowed(sender, NetPermission.Partner)) HostGift(sender, msg); }
        else if (type == NetProtocol.Ready) SendEverything(sender);
        else if (type == NetProtocol.Bye) { leaving.Add(sender); }
        else if (type == NetProtocol.RoleSet) { S.roles[sender] = CoopRoles.Parse(NetProtocol.PI(NetProtocol.Field(p, 1))); BroadcastRoster(); Changed(); }
        else if (type == NetProtocol.Action)
        {
            var args = new string[Mathf.Max(0, p.Length - 2)];
            for (int i = 0; i < args.Length; i++) args[i] = NetText.Unescape(p[i + 2]);
            string why = null;
            AsGuest(sender, () => why = NetActions.Run(ActorOf(sender), NetProtocol.Field(p, 1), args));
            if (why != null) Refuse(sender, why); else syncDirty = true;
        }
        else if (type == NetProtocol.Ping)
        {
            if (!InRate(sender, "ping", 1.5f, 3f)) return;
            ShowPing(sender, NetProtocol.Field(p, 1), NetProtocol.Field(p, 2));
            SendToOthers(sender, NetProtocol.Make(NetProtocol.Ping, NetProtocol.I((long)sender), NetProtocol.Field(p, 1), NetProtocol.Field(p, 2)), true);
        }
        else if (type == NetProtocol.FieldWork || type == NetProtocol.FieldSet || type == NetProtocol.IrrEdit)
        {
            string why = type == NetProtocol.FieldWork ? FieldBlock(sender, p) : null;
            if (why != null) { Refuse(sender, why); return; }
            if (!Allowed(sender, type == NetProtocol.IrrEdit && NetProtocol.Field(p, 1) == "del" ? NetPermission.Partner : NetPermission.Helper)) return;
            AsGuest(sender, () => FarmNet.HostReceive(p));
            syncDirty = true;
        }
        else if (type == BuildNet.Edit)
        {
            // a helper builds, and takes down or moves what they built (BuildNet checks the owner), within their daily money; whole plans are for partners
            string op = NetProtocol.Field(p, 1), buildReply = null;
            if (op != "sync" && !Allowed(sender, op == "plan" || op == "camp" || op == "undo" || op == "redo" || NetProtocol.Field(p, 3) == "all" ? NetPermission.Partner : NetPermission.Helper)) return;
            if (op == "sync") BuildNet.HostReceive(who, p, out buildReply);
            else { AsGuest(sender, () => BuildNet.HostReceive(who, p, out buildReply)); syncDirty = true; }
            if (buildReply != null) backend.SendToClient(sender, buildReply, true);
        }
        else if (type == NetProtocol.ContractAccept)
        {
            if (!Allowed(sender, NetPermission.Partner)) return;
            if (MarketManager.Instance != null && MarketManager.Instance.HostAccept(NetProtocol.Field(p, 1))) { marketDirty = true; Say(Mp.Tr("{0} accepted a contract", Mp.Name(who))); }
            else Reply(sender, "That contract is no longer available");
        }
        else if (type == NetProtocol.Emote)
        {
            int i = NetProtocol.PI(NetProtocol.Field(p, 1));
            if (!ChatSafety.IsBlocked(who)) GetRemote(sender).PlayEmote(i);
            SendToOthers(sender, NetProtocol.Make(NetProtocol.Emote, NetProtocol.I((long)sender), NetProtocol.I(i)), true);
        }
        else if (type == NetProtocol.Chat)
        {
            string text = NetProtocol.Clean(NetProtocol.Field(p, 1), 80);
            if (text.Length == 0) return;
            string shown = AddChat(who, text);
            if (shown != null) GetRemote(sender).Say(shown);
            text = ChatSafety.Filter(text);
            SendToOthers(sender, NetProtocol.Make(NetProtocol.Chat, NetProtocol.I((long)sender), text), true);
        }
        else if (type == NetProtocol.Optimize)
        {
            if (Allowed(sender, NetPermission.Helper) && ApplyOptimize(NetProtocol.Field(p, 1), NetProtocol.Field(p, 2))) SendToOthers(sender, msg, true);
        }
    }

    private void ClientReceive(string[] p, string msg)
    {
        string type = p[0];
        if (type == NetProtocol.Welcome)
        {
            S.hostSpot = NetText.PV(NetProtocol.Field(p, 3));
            string stamp = NetProtocol.Field(p, 2);
            if (stamp.Length > 0 && stamp != S.stamp) S.loading = true;   // the host's world follows
            return;
        }
        if (type == NetProtocol.World) { OnWorldPart(p); return; }
        if (S.loading && type != NetProtocol.Roster && type != NetProtocol.Chat && type != NetProtocol.Alert && type != NetProtocol.Pose && type != NetProtocol.GiftIn) return;   // sent again when the world stands
        if (NetWorld.ClientReceive(p)) return;
        if (type == NetProtocol.Ping) { ulong from = NetProtocol.PU(NetProtocol.Field(p, 1)); if (from != backend.LocalId) ShowPing(from, NetProtocol.Field(p, 2), NetProtocol.Field(p, 3)); return; }
        if (type == NetProtocol.Eject)
        {
            var v = Vehicle.Current;
            if (v != null && NetIds.Of(v) == NetProtocol.Field(p, 1)) { v.Exit(); Say(Mp.Tr(NetProtocol.Field(p, 2))); }
            return;
        }
        if (type == NetProtocol.Sync) { var s = NetSyncState.Decode(msg); if (s != null) s.Apply(); }
        else if (FarmNet.ClientReceive(p)) { }
        else if (BuildNet.ClientReceive(p)) { }
        else if (type == NetProtocol.MarketSync) { if (MarketManager.Instance != null) MarketManager.Instance.ApplySync(p); }
        else if (type == NetProtocol.Pose)
        {
            ulong id = NetProtocol.PU(NetProtocol.Field(p, 1));
            if (id != backend.LocalId) ApplyRemotePose(id, NetPose.Parse(p, 2));
        }
        else if (type == NetProtocol.Roster)
        {
            Players.Clear(); S.roles.Clear(); S.levels.Clear();
            string list = NetProtocol.Field(p, 1);
            if (list.Length > 0)
                foreach (var item in list.Split(NetProtocol.Item))
                {
                    var kv = item.Split(NetProtocol.Pair);
                    if (kv.Length < 2) continue;
                    ulong id = NetProtocol.PU(kv[0]);
                    Players[id] = kv[1];
                    if (kv.Length < 4) continue;
                    S.roles[id] = CoopRoles.Parse(NetProtocol.PI(kv[2]));
                    S.levels[id] = (NetPermission)Mathf.Clamp(NetProtocol.PI(kv[3]), 0, 3);
                }
            foreach (var id in new List<ulong>(remotes.Keys)) if (!Players.ContainsKey(id)) RemoveRemote(id);
            foreach (var kv in Players) if (kv.Key != backend.LocalId) GetRemote(kv.Key).SetName(kv.Value);
            Changed();
        }
        else if (type == NetProtocol.Emote)
        {
            ulong id = NetProtocol.PU(NetProtocol.Field(p, 1));
            if (id != backend.LocalId && !(Players.ContainsKey(id) && ChatSafety.IsBlocked(Players[id]))) GetRemote(id).PlayEmote(NetProtocol.PI(NetProtocol.Field(p, 2)));
        }
        else if (type == NetProtocol.Chat)
        {
            ulong id = NetProtocol.PU(NetProtocol.Field(p, 1));
            string text = NetProtocol.Clean(NetProtocol.Field(p, 2), 80);
            if (id == backend.LocalId || text.Length == 0) return;
            string shown = AddChat(Players.ContainsKey(id) ? Players[id] : "?", text);
            if (shown != null) GetRemote(id).Say(shown);
        }
        else if (type == NetProtocol.Echo) ApplyEcho(NetProtocol.Field(p, 1));
        else if (type == NetProtocol.Optimize) ApplyOptimize(NetProtocol.Field(p, 1), NetProtocol.Field(p, 2));
        else if (type == NetProtocol.Alert)
        {
            var args = new List<object>();
            for (int i = 2; i < p.Length; i++) args.Add(Mp.Name(p[i]));
            Say(Mp.Tr(NetProtocol.Field(p, 1), args.ToArray()));
        }
        else if (type == NetProtocol.GiftIn)
        {
            string good = NetProtocol.Field(p, 2);
            float amount = NetProtocol.PF(NetProtocol.Field(p, 3));
            if (amount <= 0f) return;
            PendingGifts[good] = (PendingGifts.ContainsKey(good) ? PendingGifts[good] : 0f) + amount;
            var g = EconomyManager.Instance != null ? EconomyManager.Instance.Good(good) : null;
            Say(Mp.Tr("{0} gave you {1} {2} to take home", Mp.Name(NetProtocol.Clean(NetProtocol.Field(p, 1), 20)), NetProtocol.F(amount), g != null ? EconomyManager.GoodName(g) : good));
        }
    }

    // ------------------------------------------------------------ host: applying client requests

    /// <summary>Host: tell clients that an object was used (well started, bed harvested) and send the new state soon.</summary>
    public void HostEcho(string objectId)
    {
        if (!NetSession.IsHost || string.IsNullOrEmpty(objectId)) return;
        backend.SendToClients(NetProtocol.Make(NetProtocol.Echo, objectId), true);
        syncDirty = true;
    }

    private void HostInteract(ulong sender, string objectId)
    {
        var c = NetIds.Find(objectId);
        var target = c as IInteractable;
        if (target == null) return;
        if (!NetSession.ForwardsToHost(target) || !target.CanInteract)
        {
            if (c is Cropbed) Reply(sender, "Not ready yet on the host's farm");
            return;
        }
        if (NetSession.Echoes(target)) HostEcho(objectId);
        target.Interact();
        syncDirty = true;
    }

    private void HostBuy(ulong sender, string who, string itemId)
    {
        var eco = EconomyManager.Instance;
        if (eco == null) return;
        int before = eco.Money, price = eco.PriceOf(itemId), left = SpendLeft(sender);
        var entry = ShopCatalog.Find(itemId);
        if (entry != null && entry.category == "Bank" && !Allowed(sender, NetPermission.Partner)) return;   // loans are the partners' business
        if (price > left && eco.Money >= price) { Refuse(sender, "That costs more than you may spend today ({0} SAR left) - ask the host", NetText.I(left)); return; }
        if (eco.TryBuy(itemId))
        {
            Say(Mp.Tr("{0} spent {1} SAR at the shop", Mp.Name(who), (before - eco.Money).ToString("N0")));
            syncDirty = true;
            return;
        }
        var a = eco.Animal(itemId);
        var extra = a == null ? ShopCatalog.Find(itemId) : null;
        string block = extra != null && extra.blockReason != null ? extra.blockReason() : null;
        string why = !string.IsNullOrEmpty(block) ? block : eco.PriceOf(itemId) < 0 ? "Fully upgraded" : (a != null && eco.Owned(itemId) >= a.max) ? "The pen is full for this animal" : "Not enough money";
        Reply(sender, why);
    }

    private void HostSell(ulong sender, string who, Dictionary<string, float> wanted)
    {
        var eco = EconomyManager.Instance;
        if (eco == null) return;
        var cargo = new Dictionary<string, float>();
        foreach (var kv in wanted)
        {
            float take = Mathf.Min(kv.Value, eco.Stored(kv.Key));
            if (take > 0.001f && eco.TakeGood(kv.Key, take)) cargo[kv.Key] = take;
        }
        if (cargo.Count == 0) { Reply(sender, "Farm storage is empty - harvest first"); return; }
        int earned = eco.SellAll(cargo, new List<string>());
        Reply(sender, "Sold the load for {0} SAR", earned.ToString("N0"));
        Say(Mp.Tr("{0} sold goods for {1} SAR", Mp.Name(who), earned.ToString("N0")));
        syncDirty = true;
    }

    /// <summary>Host: send the farm state to clients on the next frame (something changed).</summary>
    public void MarkSyncDirty() => syncDirty = true;

    private void HostGift(ulong sender, string msg)
    {
        var p = NetProtocol.Split(msg);
        ulong to = NetProtocol.PU(NetProtocol.Field(p, 1));
        string good = NetProtocol.Field(p, 2);
        float amount = Mathf.Clamp(NetProtocol.PF(NetProtocol.Field(p, 3)), 0f, GiftAmount);
        var eco = EconomyManager.Instance;
        string fromName = Players.ContainsKey(sender) ? Players[sender] : PlayerName;
        if (eco == null || amount <= 0f || to == backend.LocalId || to == sender || !Players.ContainsKey(to) || eco.Good(good) == null) return;
        float last;
        if (lastGift.TryGetValue(sender, out last) && Time.unscaledTime - last < 3f) { Reply(sender, "Wait a moment before the next gift"); return; }
        Vector3 from = sender == backend.LocalId ? LocalPose().position : (remotes.ContainsKey(sender) ? remotes[sender].TargetPosition : Vector3.zero);
        Vector3 toPos = remotes.ContainsKey(to) ? remotes[to].TargetPosition : new Vector3(1e6f, 0, 0);
        if (Vector3.Distance(from, toPos) > GiftRange + 2f) { Reply(sender, "Stand next to the player to give a gift"); return; }
        if (!eco.TakeGood(good, amount)) { Reply(sender, "Not enough in the farm storage"); return; }
        lastGift[sender] = Time.unscaledTime;
        backend.SendToClient(to, NetProtocol.Make(NetProtocol.GiftIn, fromName, good, NetProtocol.F(amount)), true);
        Reply(sender, "Gift sent to {0}", Players[to]);
        syncDirty = true;
    }

    /// <summary>Show a message to a player (the host shows its own messages directly).</summary>
    private void Reply(ulong to, string englishKey, params string[] args)
    {
        if (to == backend.LocalId)
        {
            var shown = new object[args == null ? 0 : args.Length];
            for (int i = 0; i < shown.Length; i++) shown[i] = Mp.Name(args[i]);
            Say(Mp.Tr(englishKey, shown));
            return;
        }
        var f = new List<string> { englishKey };
        if (args != null) f.AddRange(args);
        backend.SendToClient(to, NetProtocol.Make(NetProtocol.Alert, f.ToArray()), true);
    }

    private void SendToOthers(ulong except, string msg, bool reliable)
    {
        foreach (var id in new List<ulong>(backend.ClientIds)) if (id != except) backend.SendToClient(id, msg, reliable);
    }

    private void BroadcastRoster()
    {
        if (!NetSession.IsHost) return;
        var items = new List<string>();
        foreach (var kv in Players) items.Add(NetProtocol.I((long)kv.Key) + NetProtocol.Pair + NetProtocol.Clean(kv.Value, 20) + NetProtocol.Pair + NetProtocol.I((int)RoleOf(kv.Key)) + NetProtocol.Pair + NetProtocol.I((int)LevelOf(kv.Key)));
        backend.SendToClients(NetProtocol.Make(NetProtocol.Roster, string.Join(NetProtocol.Item.ToString(), items.ToArray())), true);
    }

    // ------------------------------------------------------------ shared helpers

    private static bool ApplyOptimize(string greenhouse, string module)
    {
        ModuleType m;
        if (!Enum.TryParse(module, out m)) return false;
        foreach (var gh in FindObjectsByType<GreenhouseManager>(FindObjectsSortMode.None))
            if (gh.name == greenhouse) { gh.OptimizeModule(m); return true; }
        return false;
    }

    private static void ApplyEcho(string objectId)
    {
        var c = NetIds.Find(objectId);
        var bed = c as Cropbed;
        if (bed != null) { bed.ResetGrowth(); return; }
        var well = c as WellController;
        if (well != null && !well.IsRunning) well.StartWell();
    }

    private RemotePlayer GetRemote(ulong id)
    {
        RemotePlayer r;
        if (remotes.TryGetValue(id, out r) && r != null) return r;
        string n;
        r = RemotePlayer.Create(id, Players.TryGetValue(id, out n) ? n : "", remotesRoot);
        remotes[id] = r;
        return r;
    }

    private void RemoveRemote(ulong id)
    {
        Vehicle v;
        if (drivenBy.TryGetValue(id, out v) && v != null) v.SetRemoteDriven(false);
        drivenBy.Remove(id); tracks.Remove(id);
        RemotePlayer r;
        if (remotes.TryGetValue(id, out r) && r != null) Destroy(r.gameObject);
        remotes.Remove(id);
    }

    private void ApplyRemotePose(ulong id, NetPose pose)
    {
        GetRemote(id).ApplyPose(pose);
        Vehicle prev;
        drivenBy.TryGetValue(id, out prev);
        Vehicle now = pose.vehicle.Length > 0 ? NetIds.Find<Vehicle>(pose.vehicle) : null;
        if (now != null && now.IsDriving) now = null;   // we are driving it here: our copy wins
        if (prev != null && prev != now) prev.SetRemoteDriven(false);
        if (now != null)
        {
            now.SetRemoteDriven(true);
            Track t;
            if (prev != now || !tracks.TryGetValue(id, out t)) { tracks[id] = t = new Track { vehicle = now }; now.ApplyRemotePose(pose.position, pose.yaw, pose.speed); }
            t.Add(pose, Time.unscaledTime);
            drivenBy[id] = now;
        }
        else { drivenBy.Remove(id); tracks.Remove(id); }
    }

    private bool DrivenByOther(Vehicle v, ulong me) { foreach (var kv in drivenBy) if (kv.Key != me && kv.Value == v) return true; return false; }

    private static void Say(string text)
    {
        if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(text);
    }
}
