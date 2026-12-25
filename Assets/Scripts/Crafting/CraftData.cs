using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>One input of a recipe or a building cost: 'any' lists alternatives that count together (reeds or fronds), n = amount.</summary>
[Serializable] public class CraftCost { public string[] any; public float n; public CraftCost() { } public CraftCost(string id, float n) { any = new[] { id }; this.n = n; } }
/// <summary>Known after doing something: type "gather" or "craft", id (a|b counts both together), count.</summary>
[Serializable] public class CraftUnlock { public string type, id; public int count; }
[Serializable]
public class CraftItem
{
    public string id, nameEn, nameAr, nameEg, kind, sourceEn, sourceAr, good;
    public int price;
    // tools
    public string tool; public int tier, uses; public float power = 1f, yieldBonus;
    // food
    public float energy, hydration, cool, buffSeconds; public string buff;
    public bool IsTool => kind == "tool";
    public bool IsFood => kind == "food";
}
[Serializable] public class CraftItemFile { public CraftItem[] items; }
[Serializable]
public class CraftRecipe
{
    public string id, output, station; public int amount = 1; public CraftCost[] inputs; public float seconds; public CraftUnlock unlock; public string[] regions;
    public bool ByHand => station == "hand";
}
[Serializable] public class CraftStationDef { public string id, nameEn, nameAr, nameEg; public CraftCost[] cost; public CraftUnlock unlock; }
[Serializable] public class CraftBuff { public string id, nameEn, nameAr, textEn; }
[Serializable] public class CraftRecipeFile { public CraftStationDef[] stations; public CraftRecipe[] recipes; public CraftBuff[] buffs; }
[Serializable] public class NodeYield { public string item; public int min, max; public float chance = 1f; }
[Serializable]
public class GatherNodeDef
{
    public string id, nameEn, nameAr, nameEg, tool, fx, where; public int minTier; public float health = 1f, perCell = 1f, regrowDays = 3f, r = 0.5f, g = 0.4f, b = 0.3f;
    public bool bare; public NodeYield[] yields; public string[] regions, seasons;
    /// <summary>Stone, sand and scrap surface somewhere else; plants grow back where they stood.</summary>
    public bool Moves => fx == "stone" || fx == "metal" || id == "sand_drift";
    public Color Color => new Color(r, g, b);
}
[Serializable] public class GatherNodeFile { public GatherNodeDef[] nodes; }

/// <summary>Items, recipes, stations and gathering spots from Resources/Data/Crafting (read once).</summary>
public static class CraftData
{
    private static CraftItem[] items; private static CraftRecipeFile recipes; private static GatherNodeDef[] nodes;
    private static readonly Dictionary<string, CraftItem> byId = new Dictionary<string, CraftItem>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { items = null; recipes = null; nodes = null; byId.Clear(); }

    private static T Read<T>(string name) where T : class, new()
    {
        var t = Resources.Load<TextAsset>("Data/Crafting/" + name);
        try { if (t != null) return JsonUtility.FromJson<T>(t.text) ?? new T(); }
        catch (Exception e) { Debug.LogError("[Crafting] Invalid " + name + ".json: " + e.Message); }
        return new T();
    }

    public static CraftItem[] Items
    {
        get
        {
            if (items != null) return items;
            items = Read<CraftItemFile>("items").items ?? new CraftItem[0];
            byId.Clear();
            foreach (var i in items) byId[i.id] = i;
            Prices.Bind("craft", items, i => i.price, (i, v) => i.price = Mathf.RoundToInt(v), i => string.IsNullOrEmpty(i.good) ? null : "good." + i.good);
            return items;
        }
    }
    private static CraftRecipeFile File
    {
        get
        {
            if (recipes != null) return recipes;
            recipes = Read<CraftRecipeFile>("recipes");
            if (recipes.recipes == null) recipes.recipes = new CraftRecipe[0];
            if (recipes.stations == null) recipes.stations = new CraftStationDef[0];
            if (recipes.buffs == null) recipes.buffs = new CraftBuff[0];
            // JsonUtility fills a missing object with an empty one: "no unlock" is an unlock without a type
            foreach (var r in recipes.recipes) if (r.unlock != null && string.IsNullOrEmpty(r.unlock.type)) r.unlock = null;
            foreach (var s in recipes.stations) if (s.unlock != null && string.IsNullOrEmpty(s.unlock.type)) s.unlock = null;
            return recipes;
        }
    }
    public static CraftRecipe[] Recipes => File.recipes;
    public static CraftStationDef[] Stations => File.stations;
    public static CraftBuff[] Buffs => File.buffs;
    public static GatherNodeDef[] Nodes => nodes ?? (nodes = Read<GatherNodeFile>("nodes").nodes ?? new GatherNodeDef[0]);

    public static CraftItem Item(string id) { var _ = Items; return id != null && byId.TryGetValue(id, out var i) ? i : null; }
    public static CraftRecipe Recipe(string id) => Array.Find(Recipes, r => r.id == id);
    public static CraftStationDef Station(string id) => Array.Find(Stations, s => s.id == id);
    public static CraftBuff Buff(string id) => Array.Find(Buffs, b => b.id == id);

    /// <summary>Unshaped name in the player's language and the map's dialect (use inside Loc.Display).</summary>
    public static string Pick(string en, string ar, string eg) => !Loc.IsArabic ? en : Regions.IsEgypt && !string.IsNullOrEmpty(eg) ? eg : string.IsNullOrEmpty(ar) ? en : ar;
    /// <summary>Unshaped name of a craft item or a farm storage good.</summary>
    public static string Name(string id)
    {
        var i = Item(id);
        if (i != null) return Pick(i.nameEn, i.nameAr, i.nameEg);
        var g = EconomyManager.Instance != null ? EconomyManager.Instance.Good(id) : null;
        return g != null ? EconomyManager.GoodName(g) : id;
    }
}
