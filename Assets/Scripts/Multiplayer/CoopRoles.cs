using System;
using UnityEngine;

/// <summary>What a player concentrates on. No effect on what they are allowed to do (NetPermission).</summary>
public enum CoopRole { None = 0, Farmer = 1, Driver = 2, Herder = 3, Shopkeeper = 4, Engineer = 5 }

/// <summary>
/// Co-op roles: every player picks one, everyone sees it. Boost(role) is 1.1 for a player with that role on a shared farm
/// and 1 otherwise; the system that owns the job multiplies its speed by it.
/// </summary>
public static class CoopRoles
{
    public const int Count = 6;
    public const float Bonus = 1.1f;
    private const string Key = "mazraa.mp.role";

    /// <summary>The local player's role changed (HUD focus).</summary>
    public static event Action<CoopRole> Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Changed = null; }

    public static CoopRole Mine => Parse(PlayerPrefs.GetInt(Key, 0));

    public static CoopRole Parse(int i) => i > 0 && i < Count ? (CoopRole)i : CoopRole.None;

    /// <summary>English Loc key.</summary>
    public static string Label(CoopRole r)
    {
        switch (r)
        {
            case CoopRole.Farmer: return "Farmer";
            case CoopRole.Driver: return "Driver";
            case CoopRole.Herder: return "Herder";
            case CoopRole.Shopkeeper: return "Shopkeeper";
            case CoopRole.Engineer: return "Engineer";
            default: return "No role";
        }
    }

    public static void Set(CoopRole r)
    {
        r = Parse((int)r);
        if (r == Mine) return;
        PlayerPrefs.SetInt(Key, (int)r); PlayerPrefs.Save();
        if (MultiplayerManager.Instance != null) MultiplayerManager.Instance.RoleChanged();
        if (Changed != null) Changed(r);
    }

    public static void Next() => Set((CoopRole)(((int)Mine + 1) % Count));

    /// <summary>Speed factor for a job of this role. On the host, while a guest's request runs, it is that guest's role.</summary>
    public static float Boost(CoopRole job)
    {
        if (!NetSession.IsOnline || job == CoopRole.None) return 1f;
        var mp = MultiplayerManager.Instance;
        CoopRole r = NetSession.Acting.HasValue && mp != null ? mp.RoleOf(NetSession.Acting.Value) : Mine;
        return r == job ? Bonus : 1f;
    }
}

/// <summary>Permission names and the limits that keep a guest from ruining a farm.</summary>
public static class CoopRules
{
    private const string DefaultKey = "mazraa.mp.guestLevel", PlayerKey = "mazraa.mp.level.";
    /// <summary>A Helper may spend this much of the farm's money per in-game day, or a tenth of it if that is more.</summary>
    public const int HelperDaily = 500;
    /// <summary>Guests work where they stand: farther strokes are refused (m).</summary>
    public const float Reach = 40f;

    public static string Label(NetPermission p) => p == NetPermission.Host ? "Host" : p == NetPermission.Partner ? "Partner" : p == NetPermission.Helper ? "Helper" : "Visitor";
    public static string Describe(NetPermission p) => p == NetPermission.Partner ? "Can do everything except saving and removing players"
        : p == NetPermission.Helper ? "Can work the farm, sell for it and buy small things" : "Can look around, chat and point";

    /// <summary>Host: what new guests may do. Strangers on a public farm start as visitors.</summary>
    public static NetPermission Default
    {
        get => MultiplayerManager.Visibility == OnlineVisibility.Public ? NetPermission.Visitor : Clamp(PlayerPrefs.GetInt(DefaultKey, (int)NetPermission.Helper));
        set { PlayerPrefs.SetInt(DefaultKey, (int)Clamp((int)value)); PlayerPrefs.Save(); }
    }

    private static NetPermission Clamp(int v) => (NetPermission)Mathf.Clamp(v, 0, (int)NetPermission.Partner);

    /// <summary>Host: remembered per player (by anonymous id).</summary>
    public static NetPermission For(string playerKey)
        => string.IsNullOrEmpty(playerKey) ? Default : PlayerPrefs.HasKey(PlayerKey + Hash(playerKey)) ? Clamp(PlayerPrefs.GetInt(PlayerKey + Hash(playerKey), 0)) : Default;

    public static void Remember(string playerKey, NetPermission level)
    {
        if (string.IsNullOrEmpty(playerKey)) return;
        PlayerPrefs.SetInt(PlayerKey + Hash(playerKey), (int)Clamp((int)level)); PlayerPrefs.Save();
    }

    private static string Hash(string s) => NetWire.Hash(s).ToString("x8", System.Globalization.CultureInfo.InvariantCulture);

    public static int DailyLimit(int money) => Mathf.Max(HelperDaily, money / 10);
}
