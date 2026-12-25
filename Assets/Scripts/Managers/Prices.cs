using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Real prices per map (Resources/Data/Realism/prices.json, made by Tools/realism/make_prices.py; sources in the plan's
/// REALISM.md): riyal in Najd, pounds in the Nile Delta. A row with no price for a map means the thing is not sold there.
/// Data tables (goods, animals, seeds, vehicles...) are bound once and stamped again when the map changes; amounts
/// without a row (gifts, mission rewards, small things) go through Reward and Cost.
/// </summary>
public static class Prices
{
    [Serializable] public class Row { public string id, src, najdEn, najdAr, deltaEn, deltaAr; public float[] najd, delta; }
    [Serializable] public class MoneyDef
    {
        public string id; public float reward = 1f, cost = 1f, interest, landRent = 0.02f;
        public int startNew = 500, startManager = 25000, startScratch = 150, loanFloor = 5000;
        public int[] loans;
    }
    [Serializable] public class FileData { public float landScale = 1f; public MoneyDef[] money; public Row[] items; }

    private static FileData file;
    private static readonly Dictionary<string, Row> byId = new Dictionary<string, Row>();
    private static readonly SortedDictionary<string, Action> bound = new SortedDictionary<string, Action>(StringComparer.Ordinal);
    private static string stamped;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { file = null; byId.Clear(); bound.Clear(); stamped = null; }

    public static FileData File
    {
        get
        {
            if (file != null) return file;
            var ta = Resources.Load<TextAsset>("Data/Realism/prices");
            try { if (ta != null) file = JsonUtility.FromJson<FileData>(ta.text); }
            catch (Exception e) { Debug.LogError("[Prices] Invalid prices.json: " + e.Message); }
            if (file == null) file = new FileData();
            if (file.items == null) file.items = new Row[0];
            if (file.money == null || file.money.Length == 0) file.money = new[] { new MoneyDef { id = Regions.DefaultId } };
            byId.Clear();
            foreach (var r in file.items) byId[r.id] = r;
            return file;
        }
    }

    public static bool IsDelta => Regions.CurrentId == "nile_delta";

    /// <summary>One square metre of field stands for so many real ones: seed, fertiliser, water, harvest and pay all count them.</summary>
    public static float LandScale => Mathf.Max(1f, File.landScale);

    public static MoneyDef Money => MoneyOf(Regions.CurrentId);
    public static MoneyDef MoneyOf(string id) { foreach (var m in File.money) if (m.id == id) return m; return File.money[0]; }

    public static Row Find(string id) { var f = File; return f != null && id != null && byId.TryGetValue(id, out var r) ? r : null; }
    /// <summary>[price, lowest, highest] of a row on a map; empty = not sold there.</summary>
    public static float[] On(Row r, bool delta) => r == null ? new float[0] : (delta ? r.delta : r.najd) ?? new float[0];

    /// <summary>False only when the table knows the thing and says it does not exist on this map.</summary>
    public static bool Sold(string id) { var r = Find(id); return r == null || On(r, IsDelta).Length > 0; }

    /// <summary>Price on this map, or the old riyal amount at this map's price level when the table has no row.</summary>
    public static float Of(string id, float fallback)
    {
        var p = On(Find(id), IsDelta);
        return p.Length > 0 ? p[0] : Cost(Mathf.RoundToInt(fallback));
    }

    public static int Int(string id, int fallback) => Mathf.RoundToInt(Of(id, fallback));

    /// <summary>A purchase written in the riyals of the first version, at this map's price level.</summary>
    public static int Cost(int sar) => Nice(sar * Money.cost);
    /// <summary>A reward written in the riyals of the first version, at this map's price level.</summary>
    public static int Reward(int sar) => Nice(sar * Money.reward);

    /// <summary>Round to a number people say: 1, 5, 10, 50, 100...</summary>
    public static int Nice(float v)
    {
        float a = Mathf.Abs(v);
        if (a < 20f) return Mathf.RoundToInt(v);
        float step = a < 100f ? 5f : a < 1000f ? 10f : a < 10000f ? 50f : a < 100000f ? 500f : 5000f;
        return Mathf.RoundToInt(Mathf.Round(v / step) * step);
    }

    /// <summary>Name of a thing on this map (Najdi or Rahmani sheep), or its own name.</summary>
    public static string Name(string id, bool arabic, string own)
    {
        var r = Find(id);
        string n = r == null ? null : IsDelta ? (arabic ? Loc.Of(r.deltaAr) : r.deltaEn) : (arabic ? Loc.Of(r.najdAr) : r.najdEn);
        return string.IsNullOrEmpty(n) ? own : n;
    }

    // ------------------------------------------------------------------ tables

    /// <summary>Keep a loaded table at this map's prices: set is called now and again after every change of map.</summary>
    public static void Bind<T>(string name, T[] list, Func<T, float> get, Action<T, float> set, Func<T, string> key, bool reward = false) where T : class
    {
        if (list == null) return;
        var old = new float[list.Length];
        for (int i = 0; i < list.Length; i++) if (list[i] != null) old[i] = get(list[i]);
        Action stamp = () =>
        {
            for (int i = 0; i < list.Length; i++)
            {
                if (list[i] == null) continue;
                string id = key != null ? key(list[i]) : null;
                set(list[i], id != null && On(Find(id), IsDelta).Length > 0 ? On(Find(id), IsDelta)[0] : reward ? Reward(Mathf.RoundToInt(old[i])) : Cost(Mathf.RoundToInt(old[i])));
            }
        };
        bound[name] = stamp;
        stamp();
    }

    /// <summary>Any other table that depends on the map (names, amounts).</summary>
    public static void Bind(string name, Action stamp) { bound[name] = stamp; stamp(); }

    /// <summary>After the map changed: every bound table gets the prices of the new one.</summary>
    public static void Refresh()
    {
        if (stamped == Regions.CurrentId) return;
        stamped = Regions.CurrentId;
        foreach (var a in new List<Action>(bound.Values)) a();
    }
}
