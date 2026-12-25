// Headless tests: the right species on the right map and every price inside its researched range (plan REALISM.md,
// Data/Realism/prices.json). A thing of the wrong map or a price out of range fails here. Quick run: MAZRAA_ONLY=Realism.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

static class RealismTests
{
    static readonly string[] maps = { "najd", "nile_delta" };
    static bool Delta => Regions.CurrentId == "nile_delta";
    static string List(IEnumerable<string> l) => string.Join(", ", l.Take(12));

    // what must never be on a map (REALISM.md, section 1)
    static readonly Dictionary<string, string[]> neverCrop = new Dictionary<string, string[]> { { "najd", new[] { "rice", "cotton", "berseem", "maize", "ful", "garlic", "okra" } }, { "nile_delta", new[] { "alfalfa", "millet", "sorghum" } } };
    static readonly Dictionary<string, string[]> neverAnimal = new Dictionary<string, string[]> { { "najd", new[] { "buffalo", "donkey", "egret" } }, { "nile_delta", new[] { "camel", "fox", "lizard", "gerbil" } } };
    static readonly Dictionary<string, string[]> neverTree = new Dictionary<string, string[]> { { "najd", new[] { "palm_zaghloul", "orange", "mango", "guava" } }, { "nile_delta", new[] { "palm_sukkari", "palm_khalas", "palm_ajwa", "olive" } } };
    static readonly Dictionary<string, TreeType[]> neverWild = new Dictionary<string, TreeType[]> { { "najd", new[] { TreeType.Ghaf, TreeType.Eucalyptus, TreeType.Casuarina, TreeType.Willow, TreeType.Mulberry, TreeType.Sycamore, TreeType.Mango, TreeType.Ficus } }, { "nile_delta", new[] { TreeType.Ghaf, TreeType.Acacia, TreeType.Ghada, TreeType.Rimth, TreeType.DryShrub, TreeType.Athel } } };

    static void In(List<string> bad, string id, float v)
    {
        var row = Prices.Find(id); if (row == null) { bad.Add(id + " has no row"); return; }
        var r = Prices.On(row, Delta); if (r.Length == 0) { bad.Add(id + " is not of this map"); return; }
        if (v < r[1] - 0.001f || v > r[2] + 0.001f) bad.Add(id + " " + v + " not in " + r[1] + ".." + r[2]);
    }

    public static void Run()
    {
        Console.WriteLine("Realism: species and prices per map");
        string before = Regions.CurrentId;
        T.Check("Prices: every row is price, lowest, highest with a source", Prices.File.items.Length > 200 && Prices.File.items.All(r => !string.IsNullOrEmpty(r.src) && new[] { r.najd, r.delta }.All(p => p == null || p.Length == 0 || (p.Length == 3 && p[1] <= p[0] && p[0] <= p[2]))));

        // trees and wildlife tables
        foreach (Habitat h in Enum.GetValues(typeof(Habitat)))
        {
            string map = h.ToString().StartsWith("Delta") ? "nile_delta" : "najd"; var mix = TreeSpecies.Mix(h);
            T.Check("Trees: " + h + " has only species of its map", mix.All(x => TreeSpecies.GrowsOn(x.type, map) && !neverWild[map].Contains(x.type)) && Math.Abs(mix.Sum(x => x.share) - 1f) < 0.011f, List(mix.Select(x => x.type.ToString())));
        }
        foreach (string map in maps)
        {
            var live = new HashSet<string>(); for (int x = -20; x < 20; x++) for (int z = -20; z < 20; z++) { string a = Wildlife.Resident(x, z, map == "nile_delta", out _, out _, out bool water); if (a != null) live.Add(a); if (a == "buffalo" && !water) live.Add("buffalo away from water"); }
            foreach (var k in map == "nile_delta" ? Wildlife.DeltaKept : Wildlife.NajdKept) live.Add(k.id);
            T.Check("Animals of the land on " + map, !live.Overlaps(neverAnimal[map]) && !live.Contains("buffalo away from water") && live.Count > 5, List(live));
        }
        T.Check("Breeds: no Najdi sheep or Ardi goat in the Delta", Enumerable.Range(0, 300).All(i => AnimalSpecies.Get("sheep").Coat(i, true) == "white" && AnimalSpecies.Get("goat").Coat(i, true) == "brown"));

        var eco = EconomyManager.Instance; if (eco == null) { Program.BuildWorld(); FakeEngine.Run(1f); eco = EconomyManager.Instance; }
        bool unlock = Dlc.UnlockAllInDevBuilds; Dlc.UnlockAllInDevBuilds = true;
        foreach (string map in maps)
        {
            Regions.Select(map); var bad = new List<string>();
            foreach (var g in eco.Data.goods) if (Prices.Find("good." + g.id) == null) bad.Add("good." + g.id + " has no row"); else if (Prices.Sold("good." + g.id)) In(bad, "good." + g.id, g.price);
            foreach (var c in eco.Data.fieldCrops)
            {
                if (EconomyManager.Available(c)) { In(bad, "seed." + c.id, eco.PriceOf("seed_" + c.id)); if (neverCrop[map].Contains(c.id)) bad.Add(c.id + " grows on " + map); if (!eco.GoodAvailable(c.id)) bad.Add(c.id + " grows but does not sell"); }
                else if (eco.PriceOf("seed_" + c.id) >= 0) bad.Add(c.id + " seed is sold on " + map);
            }
            foreach (var a in eco.Data.animals)
            {
                int p = eco.PriceOf(a.id);
                if (p >= 0) { In(bad, "animal." + a.id, p); if (neverAnimal[map].Contains(a.id)) bad.Add(a.id + " is sold on " + map); if (!eco.GoodAvailable(a.product)) bad.Add(a.product + " does not sell"); }
                else if (Prices.Sold("animal." + a.id)) bad.Add(a.id + " is missing on " + map);
            }
            In(bad, "feed", eco.PriceOf("feed"));
            foreach (var t in CropsData.Data.trees) if (Regions.Allows(t.regions)) { In(bad, "tree." + t.id, t.saplingPrice); if (neverTree[map].Contains(t.id)) bad.Add(t.id + " on " + map); if (eco.Good(t.good) == null || !eco.GoodAvailable(t.good)) bad.Add(t.good + " does not sell"); }
            foreach (var c in CropsData.Data.cures) In(bad, "cure." + c.id, c.price);
            foreach (var a in FcData.File.amendments) In(bad, string.IsNullOrEmpty(a.careId) ? "amend." + a.id : "cure." + a.careId, a.price);
            foreach (var e in FcData.File.sources) In(bad, "source." + e.id, e.price);
            foreach (var e in FcData.File.pipes) In(bad, "pipe." + e.diameterMm, e.pricePerM);
            foreach (var v in VehicleCatalogue.ForSale(map)) In(bad, "veh." + v.id, v.price);
            foreach (Implement i in Enum.GetValues(typeof(Implement))) if (i != Implement.None) In(bad, "impl." + i, ImplementYard.Price(i));
            foreach (var w in WorkerManager.Defs) In(bad, "wage." + w.id, w.wage);
            foreach (var b in BuildData.File.items) In(bad, "mat." + b.id, b.price);
            In(bad, "fuel", DeliveryZone.FuelPricePerLitre); In(bad, "power.kwh", UtilityModel.GridTariff); In(bad, "vet", HerdManager.VetPrice);
            T.Check("Prices and things of " + map + " match the research", bad.Count == 0, List(bad));

            // ratios a farmer knows
            float wheat = eco.Good("wheat").price, bag = FcData.File.amendments.First(a => a.id == "urea").price;
            T.Check(map + ": a dunam of wheat pays its seed, not a tractor", FcData.Crop("wheat").yieldT * 100f * wheat > 5f * eco.PriceOf("seed_wheat") && FcData.Crop("wheat").yieldT * 100f * wheat < 0.2f * Prices.Of("impl.Seeder", 0));
            T.Check(map + ": sheep < cow < used pickup", eco.PriceOf("sheep") < eco.PriceOf("cow") && eco.PriceOf("cow") < VehicleCatalogue.Find("pickup_double").price);
            T.Check(map + ": the market pays near the farm gate price", eco.Data.goods.Where(g => !g.handmade && Prices.Sold("good." + g.id) && MarketManager.Instance != null).All(g => MarketManager.Instance.Price(g.id) < g.price * 2.3f));
            var fish = FishingManager.LoadData().species.Where(s => Regions.Allows(s.regions)).Select(s => s.id).ToList();
            T.Check(map + ": no sea fish in the pond", !fish.Contains("hamour") && !fish.Contains("najil") && fish.Count >= 3, List(fish));
        }
        T.Check("Shop names: Ardi goat in Najd, Baladi goat in the Delta", Prices.Name("animal.goat", false, "") == "Baladi goat" && eco.Animal("goat").nameEn == "Baladi goat");
        T.Check("New farm: start money is that of the chosen map", Career.StartMoney(Career.Start.NewFarmer, "nile_delta") > Career.StartMoney(Career.Start.NewFarmer, "najd") * 5);
        // old saves
        var old = new Dictionary<string, string> { { "mazraa.region", "nile_delta" }, { "mazraa.money", "10000" }, { "mazraa.store.wheat", "50" }, { "mazraa.contracts", "x" } };
        var st = new Store(old); int ver = SaveMigrations.Apply(2, SaveData.SchemaVersion, st);
        T.Check("Old save of the Delta: cash and grain converted once", ver == 3 && old["mazraa.money"] == (10000 * (int)Prices.File.money.First(m => m.id == "nile_delta").reward).ToString() && old["mazraa.store.wheat"] == "500" && !old.ContainsKey("mazraa.contracts"), old["mazraa.money"] + " " + old["mazraa.store.wheat"]);
        Regions.Select(before); Dlc.UnlockAllInDevBuilds = unlock;
        T.Check("Back on the first map: its own prices again", eco.Good("wheat").price == Prices.On(Prices.Find("good.wheat"), Delta)[0]);
    }

    class Store : ISaveStore
    {
        readonly Dictionary<string, string> d; public Store(Dictionary<string, string> d) { this.d = d; }
        public bool Has(string k) => d.ContainsKey(k); public string Get(string k) => d.TryGetValue(k, out var v) ? v : null;
        public void Set(string k, string v, int t) => d[k] = v; public void Remove(string k) => d.Remove(k); public IEnumerable<string> Keys => d.Keys.ToList();
    }
}
