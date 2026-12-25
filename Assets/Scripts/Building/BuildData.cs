using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>How a part joins the others (decides sockets and what may hold it up).</summary>
public enum PartClass { Foundation, Steps, Column, Stairs, Wall, Parapet, Gable, Slab, Roof, Fence, Tower, Prop, WallProp }

[Serializable] public class BuildItemDef { public string id, nameEn, nameAr; public float price; }
[Serializable] public class CampDef { public string id, region, nameEn, nameAr; public float x, z, radius = 22f; public int price; }

/// <summary>One building part (Resources/Data/Building/building.json). cost has one entry per material tier, or one entry for furniture.</summary>
[Serializable]
public class PartDef
{
    public string id, cat, cls, nameEn, nameAr, tag, station, use;
    public float w = 1f, h = 1f, d = 1f, light;
    public string[] cost;
    public int comfort;
    public bool flat;
    [NonSerialized] public PartClass type;
    [NonSerialized] public int index;
    [NonSerialized] public List<KeyValuePair<string, int>>[] costs;
    public bool Tiered => costs != null && costs.Length > 1;
    public string Name => Loc.IsArabic && !string.IsNullOrEmpty(nameAr) ? nameAr : nameEn;
}

[Serializable]
public class BuildFile
{
    public int maxParts = 4000;
    public int[] span;
    public float[] wear;
    public string[] tiersEn, tiersAr;
    public BuildItemDef[] items;
    public CampDef[] camps;
    public PartDef[] parts;
}

/// <summary>Catalogue of building parts, materials and camp spots.</summary>
public static class BuildData
{
    public const int Tiers = 4, Kits = 2;
    public const float Cell = 3f;                 // one module: 3 m wide, 3 m high
    public static readonly string[] Categories = { "Base", "Walls", "Roofs", "Yard", "Home" };
    public static readonly string[] KitNames = { "Najd style", "Delta style" };
    private static BuildFile file;
    private static Dictionary<string, PartDef> byId;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { file = null; byId = null; }

    public static BuildFile File { get { Load(); return file; } }
    public static PartDef[] Parts { get { Load(); return file.parts; } }

    private static void Load()
    {
        if (file != null) return;
        var ta = Resources.Load<TextAsset>("Data/Building/building");
        BuildFile f = null;
        try { if (ta != null) f = JsonUtility.FromJson<BuildFile>(ta.text); }
        catch (Exception e) { Debug.LogError("[Building] Invalid building.json: " + e.Message); }
        if (f == null) f = new BuildFile();
        if (f.parts == null) f.parts = new PartDef[0];
        if (f.items == null) f.items = new BuildItemDef[0];
        if (f.camps == null) f.camps = new CampDef[0];
        Prices.Bind("mat", f.items, i => i.price, (i, v) => i.price = v, i => "mat." + i.id);
        Prices.Bind("camps", f.camps, c => c.price, (c, v) => c.price = Mathf.RoundToInt(v), null);
        if (f.span == null || f.span.Length < Tiers) f.span = new[] { 1, 1, 2, 2 };
        if (f.wear == null || f.wear.Length < Tiers) f.wear = new[] { 4f, 2f, 0.5f, 0f };
        var ids = new Dictionary<string, PartDef>();
        for (int i = 0; i < f.parts.Length; i++)
        {
            var p = f.parts[i];
            p.index = i;
            if (!Enum.TryParse(p.cls, out p.type)) { Debug.LogError("[Building] Unknown part class " + p.cls); p.type = PartClass.Prop; }
            var c = p.cost ?? new string[0];
            p.costs = new List<KeyValuePair<string, int>>[Mathf.Max(1, c.Length)];
            for (int t = 0; t < p.costs.Length; t++) p.costs[t] = t < c.Length ? ParseCost(c[t]) : new List<KeyValuePair<string, int>>();
            ids[p.id] = p;
        }
        file = f; byId = ids;
    }

    public static List<KeyValuePair<string, int>> ParseCost(string s)
    {
        var l = new List<KeyValuePair<string, int>>();
        foreach (var one in (s ?? "").Split(','))
        {
            int c = one.IndexOf(':');
            if (c > 0) l.Add(new KeyValuePair<string, int>(one.Substring(0, c).Trim(), NetProtocol.PI(one.Substring(c + 1))));
        }
        return l;
    }

    public static PartDef Find(string id) { Load(); return id != null && byId.TryGetValue(id, out var p) ? p : null; }
    public static List<KeyValuePair<string, int>> Cost(PartDef d, int tier) => d.costs[Mathf.Clamp(tier, 0, d.costs.Length - 1)];
    public static BuildItemDef Item(string id) { foreach (var i in File.items) if (i.id == id) return i; return null; }
    public static string ItemName(string id) { var i = Item(id); return i == null ? id : Loc.IsArabic && !string.IsNullOrEmpty(i.nameAr) ? i.nameAr : i.nameEn; }
    public static string TierName(int t) { var n = Loc.IsArabic ? File.tiersAr : File.tiersEn; return n != null && t >= 0 && t < n.Length ? n[t] : ""; }
    public static int MaxSpan(int tier) => File.span[Mathf.Clamp(tier, 0, Tiers - 1)];

    /// <summary>What a list of materials costs in riyals when there is no crafting storage to take them from.</summary>
    public static int Riyals(Dictionary<string, int> bill)
    {
        float sum = 0;
        foreach (var kv in bill) { var i = Item(kv.Key); sum += (i != null ? i.price : 5) * kv.Value; }
        return Mathf.RoundToInt(sum);
    }
}

/// <summary>
/// Where building materials come from. The crafting system sets the three hooks at startup (item ids: plan/ITEMS.md);
/// while they are null the bill is paid in riyals at the price list, so building works without crafting.
/// </summary>
public static class BuildWallet
{
    public static Func<string, int> Count;
    public static Func<string, int, bool> Take;
    public static Action<string, int> Give;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Count = null; Take = null; Give = null; }

    public static bool UsesItems => Count != null && Take != null && Give != null;
    public static bool Free => GameModes.UnlimitedMoney;

    /// <summary>Null when the bill can be paid, else the translated missing material ("Clay 2/4").</summary>
    public static string Missing(Dictionary<string, int> bill)
    {
        if (Free || bill.Count == 0) return null;
        if (UsesItems)
        {
            foreach (var kv in bill) { int have = Count(kv.Key); if (have < kv.Value) return BuildData.ItemName(kv.Key) + " " + have + "/" + kv.Value; }
            return null;
        }
        var eco = EconomyManager.Instance;
        int price = BuildData.Riyals(bill), money = eco != null ? eco.Money : 0;
        return money >= price ? null : Loc.Raw("SAR") + " " + money + "/" + price;
    }

    /// <summary>The item id Missing() talks about, or null (paid, free, riyals).</summary>
    public static string MissingItem(Dictionary<string, int> bill)
    {
        if (Free || !UsesItems) return null;
        foreach (var kv in bill) if (Count(kv.Key) < kv.Value) return kv.Key;
        return null;
    }

    public static bool Pay(Dictionary<string, int> bill)
    {
        if (Missing(bill) != null) return false;
        if (Free || bill.Count == 0) return true;
        if (!UsesItems) { using (Ledger.As(Ledger.Purchases)) EconomyManager.Instance.AddMoney(-BuildData.Riyals(bill)); return true; }
        var done = new List<KeyValuePair<string, int>>();
        foreach (var kv in bill)
        {
            if (Take(kv.Key, kv.Value)) { done.Add(kv); continue; }
            foreach (var d in done) Give(d.Key, d.Value);   // all or nothing
            return false;
        }
        return true;
    }

    /// <summary>Give back a share of a bill (whole units, rounded down; the full bill at share 1).</summary>
    public static void Refund(Dictionary<string, int> bill, float share)
    {
        if (Free) return;
        if (!UsesItems)
        {
            var eco = EconomyManager.Instance;
            int r = Mathf.FloorToInt(BuildData.Riyals(bill) * share + 0.001f);
            if (eco != null && r > 0) using (Ledger.As(Ledger.Purchases)) eco.AddMoney(r);
            return;
        }
        foreach (var kv in bill) { int n = Mathf.FloorToInt(kv.Value * share + 0.001f); if (n > 0) Give(kv.Key, n); }
    }
}
