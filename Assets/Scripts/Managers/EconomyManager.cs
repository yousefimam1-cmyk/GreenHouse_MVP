using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable] public class GoodDef { public string id, nameEn, nameAr, unitEn, unitAr; public float price; public float weight = 1f; /* made by hand (Crafting): a steady price, no rival farmers */ public bool handmade; }
[Serializable] public class AnimalDef { public string id, nameEn, nameAr, product; public int price, max = 6; public float amount = 1f, interval = 60f, feedPerCycle = 1f; /* maps where it is sold (empty = all) */ public string[] regions; }
[Serializable] public class FeedDef { public string nameEn, nameAr; public int price = 200; public float units = 10f; }
[Serializable] public class FieldCropDef
{
    public string id, nameEn, nameAr; public int seedPrice = 100; public string[] seasons; public float growSeconds = 200f, yieldKg = 60f, r = 0.5f, g = 0.7f, b = 0.3f;
    /// <summary>Maps where the seed is sold (empty = every map), e.g. ["nile_delta"] for the Egypt DLC crops.</summary>
    public string[] regions;
    /// <summary>Crop whose stage models are used when this crop has none of its own (placeholder look), e.g. "wheat" for rice.</summary>
    public string model;
}
[Serializable] public class EconomyFile { public GoodDef[] goods; public AnimalDef[] animals; public FeedDef feed; public FieldCropDef[] fieldCrops; }

/// <summary>
/// Money, farm storage (all goods), feed, animals owned and upgrades. Data from Resources/Data/economy.json.
/// Harvests and animal products go into storage; the truck loads storage at the loading bay and
/// sells it at the market. Saved in SaveData.
/// </summary>
public class EconomyManager : MonoBehaviour
{
    public static EconomyManager Instance;

    private static readonly float[] CapacityLevels = { 1500f, 3000f, 5000f };
    private static readonly int[] CapacityCosts = { 6500, 14000 };
    private static readonly float[] GrowthLevels = { 1f, 1.35f, 1.7f, 2.1f };
    private static readonly int[] GrowthCosts = { 4500, 12000, 28000 };

    public EconomyFile Data { get; private set; }
    public int Money { get; private set; }
    public float Feed { get; private set; }
    public int CapacityLevel { get; private set; }
    public int GrowthLevel { get; private set; }

    private readonly Dictionary<string, float> storage = new Dictionary<string, float>();
    private readonly Dictionary<string, int> animalsOwned = new Dictionary<string, int>();
    private readonly Dictionary<string, int> seeds = new Dictionary<string, int>();

    public float TruckCapacity => CapacityLevels[Mathf.Clamp(CapacityLevel, 0, CapacityLevels.Length - 1)] + (StoryManager.Skill("bigload") ? 300f : 0f);
    public static float GrowthSpeed => Instance == null ? 1f : GrowthLevels[Mathf.Clamp(Instance.GrowthLevel, 0, GrowthLevels.Length - 1)];
    public int NextCapacityCost => CapacityLevel < CapacityCosts.Length ? Prices.Int("truck." + CapacityLevel, CapacityCosts[CapacityLevel]) : -1;
    public int NextGrowthCost => GrowthLevel < GrowthCosts.Length ? Prices.Int("grow." + GrowthLevel, GrowthCosts[GrowthLevel]) : -1;

    private void Awake()
    {
        Instance = this;
        LoadData();
        Prices.Refresh();
        Money = SaveData.GetInt("mazraa.money", Prices.Money.startNew);
        Feed = SaveData.GetFloat("mazraa.feed", 5f);
        CapacityLevel = SaveData.GetInt("mazraa.capLevel", 0);
        GrowthLevel = SaveData.GetInt("mazraa.growLevel", 0);
        foreach (var g in Data.goods) storage[g.id] = SaveData.GetFloat("mazraa.store." + g.id, 0f);
        foreach (var a in Data.animals) animalsOwned[a.id] = SaveData.GetInt("mazraa.animal." + a.id, 0);
        foreach (var c in Data.fieldCrops) seeds[c.id] = SaveData.GetInt("mazraa.seed." + c.id, c.id == "wheat" ? 2 : 0);
    }

    private void LoadData()
    {
        TextAsset json = Resources.Load<TextAsset>("Data/economy");
        try { if (json != null) Data = JsonUtility.FromJson<EconomyFile>(json.text); }
        catch (Exception e) { Debug.LogError("[Economy] Invalid economy.json: " + e.Message); }
        if (Data == null) Data = new EconomyFile();
        if (Data.goods == null || Data.goods.Length == 0)
            Data.goods = new[] { new GoodDef { id = "crops", nameEn = "Vegetables", nameAr = "خضروات", unitEn = "kg", unitAr = "كجم", price = 10 } };
        if (Data.animals == null) Data.animals = new AnimalDef[0];
        if (Data.fieldCrops == null) Data.fieldCrops = new FieldCropDef[0];
        if (Data.feed == null) Data.feed = new FeedDef { nameEn = "Animal feed x10", nameAr = "علف ×10" };
        // Feature packs (Resources/Data/Economy/*.json) add or replace goods, animals and field crops by id.
        foreach (var pack in DataPacks.LoadAs<EconomyFile>("Economy"))
        {
            Data.goods = Merge(Data.goods, pack.goods, g => g.id);
            Data.animals = Merge(Data.animals, pack.animals, a => a.id);
            Data.fieldCrops = Merge(Data.fieldCrops, pack.fieldCrops, c => c.id);
        }
        BindPrices();
    }

    /// <summary>Real prices and names of this map (Data/Realism/prices.json).</summary>
    private void BindPrices()
    {
        Prices.Bind("goods", Data.goods, g => g.price, (g, v) => g.price = v, g => "good." + g.id);
        Prices.Bind("animals", Data.animals, a => a.price, (a, v) => a.price = Mathf.RoundToInt(v), a => "animal." + a.id);
        Prices.Bind("seeds", Data.fieldCrops, c => c.seedPrice, (c, v) => c.seedPrice = Mathf.RoundToInt(v), c => "seed." + c.id);
        Prices.Bind("feed", new[] { Data.feed }, f => f.price, (f, v) => f.price = Mathf.RoundToInt(v), f => "feed");
        var goods = Data.goods; var animals = Data.animals; var crops = Data.fieldCrops;
        var gEn = Array.ConvertAll(goods, g => g.nameEn); var gAr = Array.ConvertAll(goods, g => g.nameAr);
        var aEn = Array.ConvertAll(animals, a => a.nameEn); var aAr = Array.ConvertAll(animals, a => a.nameAr);
        var cAr = Array.ConvertAll(crops, c => c.nameAr);
        Prices.Bind("names", () =>
        {
            for (int i = 0; i < goods.Length; i++) { goods[i].nameEn = Prices.Name("good." + goods[i].id, false, gEn[i]); goods[i].nameAr = Prices.Name("good." + goods[i].id, true, gAr[i]); }
            for (int i = 0; i < animals.Length; i++) { animals[i].nameEn = Prices.Name("animal." + animals[i].id, false, aEn[i]); animals[i].nameAr = Prices.Name("animal." + animals[i].id, true, aAr[i]); }
            for (int i = 0; i < crops.Length; i++) crops[i].nameAr = Prices.Name("good." + crops[i].id, true, cAr[i]);
        });
    }

    private static T[] Merge<T>(T[] baseArr, T[] add, Func<T, string> id)
    {
        if (add == null || add.Length == 0) return baseArr;
        var list = new List<T>(baseArr ?? new T[0]);
        foreach (var x in add) { int i = list.FindIndex(y => id(y) == id(x)); if (i >= 0) list[i] = x; else list.Add(x); }
        return list.ToArray();
    }

    private void OnEnable() { GameEvents.Harvested += OnHarvested; GameEvents.RegionChanged += OnRegion; }
    private void OnDisable() { GameEvents.Harvested -= OnHarvested; GameEvents.RegionChanged -= OnRegion; }

    // A new career on a map: its starting seed bags (Egypt: berseem for the first chapter).
    private void OnRegion(string regionId)
    {
        var r = Regions.Find(regionId);
        if (r == null || r.startSeeds == null) return;
        foreach (var id in r.startSeeds) if (FieldCrop(id) != null) seeds[id] = Seeds(id) + 1;
        Save();
    }

    /// <summary>True when the crop's seed is sold on the current map (Egypt DLC crops only in the Nile Delta).</summary>
    public static bool Available(FieldCropDef c) => c != null && Regions.Allows(c.regions);

    /// <summary>Field crops whose seed is sold on the current map, in data order.</summary>
    public List<FieldCropDef> AvailableFieldCrops()
    {
        var list = new List<FieldCropDef>();
        foreach (var c in Data.fieldCrops) if (Available(c)) list.Add(c);
        return list;
    }

    /// <summary>False for goods this map does not have (contracts and quests skip them).</summary>
    public bool GoodAvailable(string goodId) { var c = FieldCrop(goodId); return (c == null || Available(c)) && Prices.Sold("good." + goodId); }
    private void OnDestroy() { if (Instance == this) Instance = null; }

    // Greenhouse beds give "crops"; field plots add their own crop good themselves (bed == null).
    private void OnHarvested(Cropbed bed, float kg) { if (bed != null) AddGood("crops", kg); }

    // ---------------- goods ----------------

    public GoodDef Good(string id) => Array.Find(Data.goods, g => g.id == id);
    public AnimalDef Animal(string id) => Array.Find(Data.animals, a => a.id == id);
    public FieldCropDef FieldCrop(string id) => Array.Find(Data.fieldCrops, c => c.id == id);
    public int Seeds(string cropId) => seeds.TryGetValue(cropId, out var v) ? v : 0;
    public bool UseSeed(string cropId)
    {
        if (Seeds(cropId) <= 0) return false;
        seeds[cropId]--;
        Save();
        return true;
    }
    public float Stored(string id) => storage.TryGetValue(id, out var v) ? v : 0f;
    public int Owned(string animalId) => animalsOwned.TryGetValue(animalId, out var v) ? v : 0;

    public float StorageWeight
    {
        get { float w = 0f; foreach (var g in Data.goods) w += Stored(g.id) * FarmProjects.RoomOf(g.id, g.weight); return w; }
    }

    public void AddGood(string id, float amount)
    {
        if (amount <= 0f || Good(id) == null) return;
        storage[id] = Stored(id) + amount;
        Save();
    }

    /// <summary>Move goods from storage into a cargo dictionary, up to maxWeight. Returns weight moved.</summary>
    /// <summary>Straw that stays at home for mud bricks and thatch when the truck is loaded.</summary>
    public const float StrawKept = 60f;

    public float LoadInto(Dictionary<string, float> cargo, float maxWeight)
    {
        float moved = 0f;
        foreach (var g in Data.goods)
        {
            float have = Stored(g.id) - (g.id == "straw" ? StrawKept : 0f);
            if (have <= 0f || moved >= maxWeight) continue;
            float w = Mathf.Max(0.0001f, FarmProjects.RoomOf(g.id, g.weight));
            float take = Mathf.Min(have, (maxWeight - moved) / w);
            if (take <= 0f) continue;
            storage[g.id] = Stored(g.id) - take;
            cargo[g.id] = (cargo.TryGetValue(g.id, out var c) ? c : 0f) + take;
            moved += take * w;
        }
        Save();
        return moved;
    }

    /// <summary>Sell every good in the cargo. Returns money earned.</summary>
    public int SellAll(Dictionary<string, float> cargo) => SellAll(cargo, new List<string>());

    /// <summary>Sell every good in the cargo at today's market prices (contracts first). Returns money earned.</summary>
    public int SellAll(Dictionary<string, float> cargo, List<string> messages)
    {
        // Co-op client: the host sells from the shared farm storage; returns an estimate.
        if (NetSession.IsClient) { int estimate = NetSession.RequestSell(cargo); cargo.Clear(); return estimate; }
        float total = 0f, weight = 0f;
        foreach (var kv in cargo)
        {
            var g = Good(kv.Key);
            if (g == null) continue;
            total += kv.Value * g.price;
            weight += kv.Value * g.weight;
        }
        if (MarketManager.Instance != null) total = MarketManager.Instance.Sell(cargo, messages);
        cargo.Clear();
        // Career economy difficulty and the region's market (both 1.0 on Normal in Najd).
        float mul = Career.SellMultiplier * (Regions.Current != null && Regions.Current.market > 0f ? Regions.Current.market : 1f);
        int earned = Mathf.RoundToInt(total * mul);
        // Farm accounts: contract deliveries are booked as contracts, the rest as sales.
        int fromContracts = MarketManager.Instance != null ? Mathf.Clamp(Mathf.RoundToInt(MarketManager.Instance.LastContractEarnings * mul), 0, earned) : 0;
        using (Ledger.As(Ledger.Contracts)) AddMoney(fromContracts);
        using (Ledger.As(Ledger.Sales)) AddMoney(earned - fromContracts);
        GameEvents.RaiseDelivered(weight, earned);
        return earned;
    }

    public void AddMoney(int amount)
    {
        if (amount == 0 || NetSession.IsClient) return;   // co-op guest: the farm's money only changes on the host
        int before = Money;
        Money = Mathf.Max(0, Money + amount);
        Ledger.Money(Money - before, Ledger.Other);
        Save();
        GameEvents.RaiseMoneyChanged(Money);
    }

    // ---------------- feed & animals ----------------

    /// <summary>Add one animal without paying (births).</summary>
    public void AddAnimal(string id)
    {
        var a = Animal(id);
        if (a == null || Owned(id) >= a.max + HerdManager.NurseryRoom) return;   // the shop stops at max; a birth may add one more
        animalsOwned[id] = Owned(id) + 1;
        Save();
    }

    /// <summary>Remove one animal (sold or died).</summary>
    public void RemoveAnimal(string id)
    {
        if (Owned(id) <= 0) return;
        animalsOwned[id] = Owned(id) - 1;
        Save();
    }

    public bool ConsumeFeed(float units)
    {
        if (Feed < units) return false;
        if (NetSession.IsClient) return true;   // co-op guest: the host's animals eat, not this copy
        Feed -= units;
        Save();
        return true;
    }

    // ---------------- shop ----------------

    /// <summary>Buy something by shop id: "feed", "capacity", "growth" or an animal id.</summary>
    /// <summary>Pay money if there is enough. Used by features that sell things outside the shop.</summary>
    public bool Spend(int amount)
    {
        if (amount < 0 || Money < amount || amount > NetSession.SpendCap || NetSession.GuestBlocked()) return false;
        Money -= amount; Save();
        Ledger.Money(-amount, Ledger.Purchases);
        GameEvents.RaiseMoneyChanged(Money);
        return true;
    }

    /// <summary>Remove goods from farm storage; returns false (and takes nothing) if there isn't enough.</summary>
    public bool TakeGood(string id, float amount)
    {
        if (amount <= 0f || Stored(id) + 1e-4f < amount) return false;
        storage[id] = Mathf.Max(0f, Stored(id) - amount); Save();
        return true;
    }

    public void AddFeed(float units) { if (units <= 0f) return; Feed += units; Save(); }
    /// <summary>Add free seeds (gifts, sponsor packs).</summary>
    public void AddSeeds(string cropId, int count) { if (count <= 0 || FieldCrop(cropId) == null) return; seeds[cropId] = Seeds(cropId) + count; Save(); }

    public bool TryBuy(string id)
    {
        if (NetSession.IsClient)
        {   // co-op client: the host buys with the shared farm money (synced back every second)
            int p = PriceOf(id);
            if (p < 0 || Money < p) return false;
            NetSession.RequestBuy(id);
            return true;
        }
        var extra = ShopCatalog.Find(id);
        if (extra != null && Animal(id) == null && id != "feed" && id != "capacity" && id != "growth" && !id.StartsWith("seed_"))
        {
            int p = extra.price != null ? extra.price() : -1;
            if (p < 0 || Money < p || (extra.blockReason != null && !string.IsNullOrEmpty(extra.blockReason()))) return false;
            Money -= p; Save();
            Ledger.Money(-p, extra.category == "Bank" ? Ledger.Skip : Ledger.Purchases);   // bank repayments are booked by BankManager (principal only)
            GameEvents.RaiseMoneyChanged(Money);
            extra.onBought?.Invoke();
            GameEvents.RaiseUpgradeBought(id);
            return true;
        }
        int cost = PriceOf(id);
        if (cost < 0 || Money < cost) return false;
        var animal = Animal(id);
        if (animal != null && Owned(id) >= animal.max) return false;

        Money -= cost;
        Ledger.Money(-cost, Ledger.Purchases);
        if (id == "feed") Feed += Data.feed.units;
        else if (id == "capacity") CapacityLevel++;
        else if (id == "growth") GrowthLevel++;
        else if (animal != null) animalsOwned[id] = Owned(id) + 1;
        else if (id.StartsWith("seed_")) seeds[id.Substring(5)] = Seeds(id.Substring(5)) + 1;
        Save();
        GameEvents.RaiseMoneyChanged(Money);
        LastRebate = 0; LastBuyFinal = false;
        GameEvents.RaiseUpgradeBought(id);
        return true;
    }

    // Buy + undo must leave no trace: the shopkeeper's cash back is kept out of the refund, and every system that reacts to
    // UpgradeBought takes its own step back on PurchaseUndone (XP, achievements, collection book, learn cards, herd record,
    // preferred seed). A step that cannot be taken back (level up, achievement unlocked) calls KeepBuy: no undo is offered.
    /// <summary>Cash back the last purchase earned (Villagers).</summary>
    public int LastRebate { get; private set; }
    /// <summary>The last purchase gave a reward that cannot be taken back, so the purchase cannot be either.</summary>
    public bool LastBuyFinal { get; private set; }
    public void KeepBuy() => LastBuyFinal = true;
    public void AddRebate(int amount) { if (amount <= 0) return; LastRebate += amount; AddMoney(amount); }

    /// <summary>The shop can take this purchase back (animals, feed, seeds). Upgrades and feature items cannot be undone.</summary>
    public bool CanUndoBuy(string id)
    {
        if (string.IsNullOrEmpty(id) || NetSession.IsClient) return false;
        if (id == "feed") return Feed >= Data.feed.units;
        if (id.StartsWith("seed_")) return FieldCrop(id.Substring(5)) != null && Seeds(id.Substring(5)) >= 1;
        return Animal(id) != null && Owned(id) >= 1;
    }

    /// <summary>Take back a purchase made a moment ago: the item goes, the price paid comes back. False when it is no longer there.</summary>
    public bool UndoBuy(string id, int paid)
    {
        if (paid < 0 || !CanUndoBuy(id)) return false;
        if (id == "feed") Feed -= Data.feed.units;
        else if (id.StartsWith("seed_")) seeds[id.Substring(5)] = Seeds(id.Substring(5)) - 1;
        else animalsOwned[id] = Owned(id) - 1;
        Money += paid;
        Ledger.Money(paid, Ledger.Purchases);
        Save();
        GameEvents.RaiseMoneyChanged(Money);
        GameEvents.RaisePurchaseUndone(id, paid);
        return true;
    }

    /// <summary>What one animal earns a minute at base prices (0 for other items).</summary>
    public float EarnsPerMinute(string animalId)
    {
        var a = Animal(animalId);
        if (a == null || a.interval <= 0f) return 0f;
        var g = Good(a.product);
        return g != null ? a.amount * g.price / (a.interval * WorldClock.DayScale) * 60f : 0f;
    }

    public int PriceOf(string id)
    {
        var extra = ShopCatalog.Find(id);
        if (extra != null && Animal(id) == null && !id.StartsWith("seed_") && id != "feed" && id != "capacity" && id != "growth")
            return extra.price != null ? extra.price() : -1;
        if (id == "feed") return Data.feed.price;
        if (id == "capacity") return NextCapacityCost;
        if (id == "growth") return NextGrowthCost;
        if (id.StartsWith("seed_")) { var fc = FieldCrop(id.Substring(5)); return fc != null && Available(fc) ? fc.seedPrice : -1; }
        var a = Animal(id);
        return a != null && Regions.Allows(a.regions) && Prices.Sold("animal." + id) ? a.price : -1;
    }

    /// <summary>Co-op client: show the host's money and storage (not saved; the client's own save is untouched).</summary>
    public void ApplyRemote(int money, Dictionary<string, float> goods)
    {
        foreach (var g in Data.goods) storage[g.id] = goods != null && goods.TryGetValue(g.id, out var v) ? Mathf.Max(0f, v) : 0f;
        if (Money != money) { Money = Mathf.Max(0, money); GameEvents.RaiseMoneyChanged(Money); }
    }

    /// <summary>Co-op guest: the host's feed, upgrades, animals and seeds (also puts your own back after leaving).</summary>
    public void ApplyRemoteFarm(float feed, int capacity, int growth, Dictionary<string, float> animals, Dictionary<string, float> seedBags)
    {
        float v;
        Feed = Mathf.Max(0f, feed);
        CapacityLevel = Mathf.Clamp(capacity, 0, CapacityLevels.Length - 1);
        GrowthLevel = Mathf.Clamp(growth, 0, GrowthLevels.Length - 1);
        foreach (var a in Data.animals) animalsOwned[a.id] = animals != null && animals.TryGetValue(a.id, out v) ? Mathf.RoundToInt(v) : 0;
        foreach (var c in Data.fieldCrops) seeds[c.id] = seedBags != null && seedBags.TryGetValue(c.id, out v) ? Mathf.RoundToInt(v) : 0;
    }

    public void ResetAll()
    {
        Money = Prices.Money.startNew; Feed = 5f; CapacityLevel = 0; GrowthLevel = 0;
        foreach (var g in Data.goods) storage[g.id] = 0f;
        foreach (var a in Data.animals) animalsOwned[a.id] = 0;
        foreach (var c in Data.fieldCrops) seeds[c.id] = c.id == "wheat" ? 2 : 0;
        Save();
        GameEvents.RaiseMoneyChanged(Money);
    }

    // Save runs on every sale, harvest and feeding: the ~100 key names are built once.
    private readonly Dictionary<string, string> storeKeys = new Dictionary<string, string>(), animalKeys = new Dictionary<string, string>(), seedKeys = new Dictionary<string, string>();
    private static string SaveKey(Dictionary<string, string> cache, string prefix, string id) { if (!cache.TryGetValue(id, out var k)) cache[id] = k = prefix + id; return k; }

    private void Save()
    {
        SaveData.SetInt("mazraa.money", Money);
        SaveData.SetFloat("mazraa.feed", Feed);
        SaveData.SetInt("mazraa.capLevel", CapacityLevel);
        SaveData.SetInt("mazraa.growLevel", GrowthLevel);
        foreach (var kv in storage) SaveData.SetFloat(SaveKey(storeKeys, "mazraa.store.", kv.Key), kv.Value);
        foreach (var kv in animalsOwned) SaveData.SetInt(SaveKey(animalKeys, "mazraa.animal.", kv.Key), kv.Value);
        foreach (var kv in seeds) SaveData.SetInt(SaveKey(seedKeys, "mazraa.seed.", kv.Key), kv.Value);
        SaveData.Save();
    }

    public static string GoodName(GoodDef g) => g == null ? "" : (Loc.IsArabic && !string.IsNullOrEmpty(g.nameAr) ? g.nameAr : g.nameEn);
    public static string Unit(GoodDef g) => g == null ? "" : (Loc.IsArabic && !string.IsNullOrEmpty(g.unitAr) ? g.unitAr : g.unitEn);
    public static string AnimalName(AnimalDef a) => a == null ? "" : (Loc.IsArabic && !string.IsNullOrEmpty(a.nameAr) ? a.nameAr : a.nameEn);
}

public static class FieldCropText
{
    public static string Name(FieldCropDef c) => c == null ? "" : (Loc.IsArabic && !string.IsNullOrEmpty(c.nameAr) ? c.nameAr : c.nameEn);
}
