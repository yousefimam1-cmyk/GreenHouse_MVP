using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>Why an online step failed (shown to the player as a clear message, see OnlineErrors.Message).</summary>
public enum OnlineError { None, NotSetUp, NoInternet, SignInFailed, WrongCode, Full, RateLimited, ServiceError }

/// <summary>Who can find and join an online farm.</summary>
public enum OnlineVisibility
{
    /// <summary>Not listed; friends type the join code, and only players on your friends list get in.</summary>
    FriendsOnly,
    /// <summary>Not listed; anyone with the join code can come in.</summary>
    CodeOnly,
    /// <summary>Listed under "Browse public games" (farm name, map, players), and joinable with the code.</summary>
    Public,
}

/// <summary>A public farm in the online games list.</summary>
public class LobbyInfo
{
    public string id = "", farmName = "", map = "", code = "", version = "";
    public int players = 1, maxPlayers = 4;
}

/// <summary>
/// Unity Gaming Services as seen by the game: anonymous sign-in, Relay (join codes) and Lobby (public games list).
/// The real implementation (UgsOnlineServices.cs) is only compiled with MAZRAA_ONLINE, so the project builds without
/// the services package; tests use a fake. Every call finishes through its callback on the main thread.
/// </summary>
public interface IOnlineServices
{
    /// <summary>False when the Unity Gaming Services package isn't compiled in (online play hidden).</summary>
    bool Available { get; }
    /// <summary>Anonymous Unity player id once signed in ("" before). No name, e-mail or account.</summary>
    string PlayerId { get; }
    void SignIn(Action<OnlineError> done);
    /// <summary>Host: reserve a Relay server for maxPlayers (host included), set the network transport to it and
    /// return the join code friends type.</summary>
    void CreateRelay(int maxPlayers, Action<OnlineError, string> done);
    /// <summary>Client: find the Relay server of a join code and set the network transport to it.</summary>
    void JoinRelay(string code, Action<OnlineError> done);
    /// <summary>Host of a public farm: list it in the online games list.</summary>
    void PublishLobby(LobbyInfo info, Action<OnlineError> done);
    /// <summary>Host: new player count for the public list (ignored when not listed).</summary>
    void UpdateLobby(int players);
    /// <summary>Host: remove the farm from the public list (stopped hosting).</summary>
    void CloseLobby();
    /// <summary>Public farms of this game version that still have room.</summary>
    void QueryLobbies(string version, Action<OnlineError, List<LobbyInfo>> done);
    /// <summary>Called every frame (keeps a listed farm alive with heartbeats).</summary>
    void Tick(float unscaledDeltaTime);
}

/// <summary>No services in this build: online play is unavailable (LAN still works with Netcode).</summary>
public class OfflineServices : IOnlineServices
{
    public bool Available => false;
    public string PlayerId => "";
    public void SignIn(Action<OnlineError> done) => done?.Invoke(OnlineError.NotSetUp);
    public void CreateRelay(int maxPlayers, Action<OnlineError, string> done) => done?.Invoke(OnlineError.NotSetUp, "");
    public void JoinRelay(string code, Action<OnlineError> done) => done?.Invoke(OnlineError.NotSetUp);
    public void PublishLobby(LobbyInfo info, Action<OnlineError> done) => done?.Invoke(OnlineError.NotSetUp);
    public void UpdateLobby(int players) { }
    public void CloseLobby() { }
    public void QueryLobbies(string version, Action<OnlineError, List<LobbyInfo>> done) => done?.Invoke(OnlineError.NotSetUp, new List<LobbyInfo>());
    public void Tick(float unscaledDeltaTime) { }
}

/// <summary>Player-facing texts for online errors (English Loc keys, Arabic in Data/Loc/99_online.json).</summary>
public static class OnlineErrors
{
    public static string Message(OnlineError e)
    {
        switch (e)
        {
            case OnlineError.NotSetUp: return "Online play is not available in this version";
            case OnlineError.NoInternet: return "No internet connection - check your network and try again";
            case OnlineError.SignInFailed: return "Could not reach the game servers - try again in a moment";
            case OnlineError.WrongCode: return "That code didn't work - check the 6 letters with your friend";
            case OnlineError.Full: return "That farm is full";
            case OnlineError.RateLimited: return "Too many tries - wait a few seconds";
            case OnlineError.ServiceError: return "The game servers had a problem - try again in a moment";
            default: return "";
        }
    }
}

/// <summary>Join codes (Unity Relay): 6 letters / digits, typed with a character picker (no keyboard needed).</summary>
public static class JoinCodes
{
    public const int Length = 6;
    public const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

    /// <summary>Upper case, spaces and dashes removed.</summary>
    public static string Normalize(string code)
    {
        if (string.IsNullOrEmpty(code)) return "";
        var sb = new StringBuilder(code.Length);
        foreach (char ch in code.Trim().ToUpperInvariant()) if (ch != ' ' && ch != '-') sb.Append(ch);
        return sb.ToString();
    }

    public static bool IsValid(string code)
    {
        code = Normalize(code);
        if (code.Length != Length) return false;
        foreach (char c in code) if (Alphabet.IndexOf(c) < 0) return false;
        return true;
    }

    /// <summary>Character picker: the next / previous character of the alphabet.</summary>
    public static char Step(char c, int d)
    {
        int i = Alphabet.IndexOf(char.ToUpperInvariant(c));
        if (i < 0) i = 0;
        int n = Alphabet.Length;
        return Alphabet[((i + d) % n + n) % n];
    }

    /// <summary>"ABC DEF": easier to read out loud.</summary>
    public static string Pretty(string code)
    {
        code = Normalize(code);
        return code.Length == Length ? code.Substring(0, 3) + " " + code.Substring(3) : code;
    }
}

/// <summary>
/// Six-character codes for the same Wi-Fi / network, without any online service: the code is the host's private address.
/// They start with Z, which Unity Relay never uses, so one "Join with a code" page takes both.
/// </summary>
public static class LanCodes
{
    /// <summary>"192.168.1.7" -> "Z....."; "" for an address outside the private ranges.</summary>
    public static string Encode(string address)
    {
        var p = (address ?? "").Split('.');
        if (p.Length != 4) return "";
        var b = new int[4];
        for (int i = 0; i < 4; i++) if (!int.TryParse(p[i], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out b[i]) || b[i] > 255) return "";
        long n;
        if (b[0] == 10) n = (b[1] << 16) | (b[2] << 8) | b[3];
        else if (b[0] == 172 && b[1] >= 16 && b[1] < 32) n = 0x1000000L + (((b[1] - 16) << 16) | (b[2] << 8) | b[3]);
        else if (b[0] == 192 && b[1] == 168) n = 0x1100000L + ((b[2] << 8) | b[3]);
        else if (b[0] == 127 && b[1] == 0) n = 0x1110000L + ((b[2] << 8) | b[3]);
        else return "";
        n = n * 3 + (2 - n % 3);   // a typing mistake is noticed two times out of three
        var c = new char[6];
        for (int i = 5; i > 0; i--) { c[i] = JoinCodes.Alphabet[(int)(n % 36)]; n /= 36; }
        c[0] = 'Z';
        return new string(c);
    }

    /// <summary>The address of a code, or "" when it is not one of ours.</summary>
    public static string Decode(string code)
    {
        code = JoinCodes.Normalize(code);
        if (!JoinCodes.IsValid(code) || code[0] != 'Z') return "";
        long n = 0;
        for (int i = 1; i < 6; i++) n = n * 36 + JoinCodes.Alphabet.IndexOf(code[i]);
        long check = n % 3; n /= 3;
        if (check != 2 - n % 3) return "";
        if (n < 0x1000000L) return "10." + (n >> 16) + "." + ((n >> 8) & 255) + "." + (n & 255);
        n -= 0x1000000L;
        if (n < 0x100000L) return "172." + (16 + (n >> 16)) + "." + ((n >> 8) & 255) + "." + (n & 255);
        n -= 0x100000L;
        if (n < 0x10000L) return "192.168." + (n >> 8) + "." + (n & 255);
        n -= 0x10000L;
        return n < 0x10000L ? "127.0." + (n >> 8) + "." + (n & 255) : "";
    }
}

/// <summary>
/// Connection handshake: the joining player sends "mazraa|version|player id|name|protocol|install token" with the connection request; the
/// host accepts or answers with a reason code (version mismatch, full, banned, friends only, blocked, kicked) that
/// the joining player sees as a clear message.
/// </summary>
public static class NetHandshake
{
    public const string Magic = "mazraa";
    public const string Prefix = "mz:";
    public const string Version = "mz:version", Full = "mz:full", Banned = "mz:banned", FriendsOnly = "mz:friends", Blocked = "mz:blocked",
                        Kicked = "mz:kicked", BadName = "mz:name", Closed = "mz:closed";

    /// <summary>Game version sent in the handshake (Player Settings version; tests can override it).</summary>
    public static string GameVersion
    {
        get => versionOverride ?? Application.version;
        set => versionOverride = value;
    }
    private static string versionOverride;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { versionOverride = null; }

    public struct Request { public bool ok; public string version, playerId, name, token; public int protocol; }

    private const string TokenKey = "mazraa.mp.token";
    /// <summary>Random id of this installation, so a host recognises a player who dropped out on a local network (no account, no device id).</summary>
    public static string Token
    {
        get
        {
            string t = PlayerPrefs.GetString(TokenKey, "");
            if (t.Length == 0) { t = Guid.NewGuid().ToString("N"); PlayerPrefs.SetString(TokenKey, t); PlayerPrefs.Save(); }
            return t;
        }
    }

    /// <summary>Same protocol and same major.minor version: a phone build and a PC build of one release play together.</summary>
    public static bool Compatible(Request r) => r.ok && r.protocol == NetWire.Protocol && MajorMinor(r.version) == MajorMinor(GameVersion);

    public static string MajorMinor(string v)
    {
        var p = (v ?? "").Split('.');
        return p.Length >= 2 ? p[0] + "." + p[1] : v ?? "";
    }

    /// <summary>Below 0 when a is older than b.</summary>
    public static int CompareVersions(string a, string b)
    {
        var x = (a ?? "").Split('.'); var y = (b ?? "").Split('.');
        for (int i = 0; i < Mathf.Max(x.Length, y.Length); i++)
        {
            int c = NetProtocol.PI(NetProtocol.Field(x, i)).CompareTo(NetProtocol.PI(NetProtocol.Field(y, i)));
            if (c != 0) return c;
        }
        return 0;
    }

    /// <summary>The refusal a host sends to a different version: its own version and protocol.</summary>
    public static string VersionReason() => Version + ":" + GameVersion + ":" + NetProtocol.I(NetWire.Protocol);

    private static string VersionMessage(string reason)
    {
        var p = reason.Substring(Version.Length).Split(':');
        string host = NetProtocol.Field(p, 1);
        int c = CompareVersions(MajorMinor(GameVersion), MajorMinor(host));
        if (c == 0) c = NetWire.Protocol.CompareTo(NetProtocol.PI(NetProtocol.Field(p, 2)));
        return c < 0 ? "Different game version - your game is older, update Mazraa to join this farm"
             : c > 0 ? "Different game version - your friend's game is older, ask them to update Mazraa"
             : "Different game version - update Mazraa so you both have the same version";
    }


    public static string Encode(string version, string playerId, string name) => Encode(version, playerId, name, NetWire.Protocol, "");
    public static string Encode(string version, string playerId, string name, int protocol, string token)
        => string.Join("|", new[] { Magic, Clean(version, 24), Clean(playerId, 64), Clean(name, 24), NetProtocol.I(protocol), Clean(token, 40) });

    public static Request Decode(string payload)
    {
        var r = new Request { version = "", playerId = "", name = "", token = "" };
        if (string.IsNullOrEmpty(payload)) return r;
        var p = payload.Split('|');
        if (p.Length < 4 || p[0] != Magic) return r;
        r.ok = true;
        r.version = Clean(p[1], 24);
        r.playerId = Clean(p[2], 64);
        r.name = NetProtocol.Clean(p[3], 24);
        r.protocol = NetProtocol.PI(NetProtocol.Field(p, 4));   // builds from before crossplay send none: refused as older
        r.token = Clean(NetProtocol.Field(p, 5), 40);
        return r;
    }

    private static string Clean(string s, int max) => NetProtocol.Clean((s ?? "").Replace("|", ""), max);

    /// <summary>The message a joining player sees for a reason code from the host ("" = not one of ours).</summary>
    public static string ReasonMessage(string reason)
    {
        if (string.IsNullOrEmpty(reason) || !reason.StartsWith(Prefix)) return "";
        if (reason.StartsWith(Version)) return VersionMessage(reason);
        switch (reason)
        {
            case Full: return "That farm is full";
            case Banned: return "The host removed you from this farm";
            case Kicked: return "The host removed you from the farm";
            case FriendsOnly: return "Only the host's friends can join this farm";
            case Blocked: return "You can't join this farm";
            case BadName: return "Pick a player name from the list to play online";
            case Closed: return "The host left the game";
        }
        return "";
    }
}

/// <summary>
/// Players a host banned for this session (they can't come back until the host stops hosting). Matched by the
/// anonymous Unity player id when there is one, otherwise by name (LAN).
/// </summary>
public class SessionBans
{
    private readonly HashSet<string> ids = new HashSet<string>();
    private readonly HashSet<string> names = new HashSet<string>();

    public int Count => ids.Count + names.Count;
    public void Clear() { ids.Clear(); names.Clear(); }

    public void Add(string playerId, string name)
    {
        if (!string.IsNullOrEmpty(playerId)) ids.Add(playerId);
        else if (!string.IsNullOrEmpty(name)) names.Add(name.Trim().ToLowerInvariant());
    }

    public bool IsBanned(string playerId, string name)
    {
        if (!string.IsNullOrEmpty(playerId)) return ids.Contains(playerId);
        return !string.IsNullOrEmpty(name) && names.Contains(name.Trim().ToLowerInvariant());
    }
}
