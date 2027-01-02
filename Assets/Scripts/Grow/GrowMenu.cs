using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>The counter's little cards (mouse, touch, keys 1-5, gamepad).</summary>
public partial class GrowFarm
{
    private readonly List<string> labels = new List<string>();
    private readonly List<Action> acts = new List<Action>();

    private void Add(string label, Action a) { labels.Add(label); acts.Add(a); }
    private static string R(string s) => Loc.Raw(s);

    /// <summary>Up to three rows a page, then More and Close.</summary>
    private void Card(string title, string body, Action again)
    {
        var all = new List<string>(labels); var run = new List<Action>(acts); labels.Clear(); acts.Clear();
        int pages = Mathf.Max(1, (all.Count + 2) / 3), p = page % pages;
        for (int i = p * 3; i < all.Count && i < p * 3 + 3; i++) { Add(all[i], run[i]); }
        if (pages > 1) Add(R("More") + " " + (p + 1) + "/" + pages, () => { page = p + 1; again(); });
        Add(R("Close"), () => { });
        ChoiceCard.Get().Show(title, body, labels.ToArray(), acts.ToArray());
        labels.Clear(); acts.Clear();
    }

    private void Act(string verb, int a, Action again) { Do(verb, a); if (again != null) again(); }
    private void To(Action menu) { page = 0; menu(); }

    public void Menu()
    {
        var c = Core; var eco = EconomyManager.Instance; int money = eco != null ? eco.Money : 0;
        if (c.Carrying) Add(R("Sell what you carry"), () => Do("sell"));
        if (c.Climbing) Add(R("Buy") + " " + R(c.Next.name) + "  " + c.Next.price, () => Do("next"));
        if (c.small) Add(R("Seeds"), () => To(SeedMenu));
        if (c.Has("shop") || !c.small) Add(R("Farm shop"), () => To(ShopMenu));
        if (c.Has("shop") && c.small) Add(R("Workers"), () => To(CrewMenu));
        if (c.Has("tractor") && c.small) Add(R("Tractor pass"), () => Do("tractor"));
        if (c.ChestWaiting >= 0) Add(R("Chest chances"), ChestMenu);
        if (!c.small || c.Has("broom")) Add(R("Buy an egg") + "  " + GrowCore.EggPrice, () => Do("egg"));
        string body = R("Money") + ": " + money + (c.wishLeft > 0 && c.wishKind >= 0 && c.small ? "\n" + R("A regular asks for") + ": " + R(GrowCore.Seeds[c.wishKind].name) + " × " + c.wishLeft : "");
        Card(R("Your farm counter"), body, Menu);
    }

    private void SeedMenu()
    {
        var c = Core; var have = new List<string>();
        for (int i = 0; i < c.bag.Length; i++) if (c.bag[i] > 0) have.Add(R(GrowCore.Seeds[i].name) + " " + c.bag[i]);
        foreach (int k in c.Stock(c.day)) { int at = k; Add(R(GrowCore.Seeds[k].name) + " × " + GrowCore.Pack + "  " + GrowCore.Seeds[k].price, () => Act("seed", at, SeedMenu)); }
        if (c.bestRank > 0) Add(R("Save seeds from your best plant"), () => Act("save", 0, SeedMenu));
        if (c.CanMerge() >= 0) Add(R("Graft three seeds into a better one") + ": " + R(GrowCore.Seeds[c.CanMerge()].name), () => Act("merge", 0, SeedMenu));
        var o = ComeBackRules.RankOdds(c.Points(Mathf.Max(0, c.NextSeed()), true));
        string odds = ""; for (int i = 1; i < 5; i++) odds += R(ComeBackRules.Ranks[i]) + " " + (o[i] * 100f).ToString("0.#") + "%  ";
        Card(R("Seeds"), R("You have") + ": " + string.Join(", ", have.ToArray()) + "\n" + R("Chance by hand") + ": " + odds, SeedMenu);
    }

    private void ShopMenu()
    {
        var c = Core;
        Add(R("Fill the shelves"), () => Act("stock", 0, ShopMenu));
        Add(R("Price") + ": " + R(GrowCore.PriceName[c.price]), () => Act("price", 0, ShopMenu));
        if (c.shelfLevel < 3) Add(R("More shelves") + "  " + GrowCore.ShelfCost[c.shelfLevel], () => Act("shop", 0, ShopMenu));
        if (!c.cooler) Add(R("Cooler") + "  " + GrowCore.CoolerCost, () => Act("shop", 1, ShopMenu));
        if (!c.sign) Add(R("Shop sign") + "  " + GrowCore.SignCost, () => Act("shop", 2, ShopMenu));
        if (!c.cashier) Add(R("Cash box") + "  " + GrowCore.CashierCost, () => Act("shop", 3, ShopMenu));
        var on = new List<string>();
        foreach (var s in c.shelves) on.Add((s.good == "garden" ? R("Garden basket") : FarmLife.GoodName(s.good)) + " " + Mathf.CeilToInt(s.amount));
        Card(R("Farm shop"), R("Shelves") + " " + c.shelves.Count + "/" + c.ShelfCount + ": " + string.Join(", ", on.ToArray()), ShopMenu);
    }

    private void CrewMenu()
    {
        var c = Core;
        for (int i = 0; i < GrowCore.Crew; i++)
        {
            int r = i; string name = R(GrowCore.CrewNames[i]);
            if (c.crew[i] == 0) { if (c.CanHire(i)) Add(R("Hire") + " " + name + " (" + R(GrowCore.Traits[i]) + ")  " + GrowCore.HireCost[i], () => Act("hire", r, CrewMenu)); continue; }
            if (c.crew[i] < 3) Add(R("Train") + " " + name + " " + c.crew[i] + "/3  " + GrowCore.TrainCost[c.crew[i] - 1], () => Act("train", r, CrewMenu));
            if (i <= GrowCore.Picker) Add(name + ": " + (c.crewAt[i] < 0 ? R("All beds") : R("Bed") + " " + (c.crewAt[i] + 1)), () => Act("assign", r, CrewMenu));
        }
        Card(R("Workers"), R("Wages a day") + ": " + (WorkerManager.Instance != null ? WorkerManager.Instance.DailyWages : 0), CrewMenu);
    }

    private void ChestMenu()
    {
        string s = "";
        for (int t = 0; t < 4; t++) s += R(GrowCore.Chests[t]) + ": " + GrowCore.ChestCoins[t] + " " + R("SAR") + ", " + GrowCore.ChestSeeds[t] + " " + R("Seeds") + ", " + R("Rare find") + " " + Mathf.RoundToInt(GrowCore.ChestRare[t] * 100) + "%\n";
        Card(R("Chests are earned, never sold"), s, ChestMenu);
    }

    private void PitMenu()
    {
        var c = Core;
        if (c.shovel < 3) Add(R(c.shovel == 2 ? "Small digger" : "Better shovel") + "  " + GrowCore.ShovelCost[c.shovel], () => Act("pit", 0, PitMenu));
        if (c.bagLevel < 3) Add(R("Bigger bag") + "  " + GrowCore.BagCost[c.bagLevel], () => Act("pit", 1, PitMenu));
        if (!c.lamp) Add(R("Lamp") + "  " + GrowCore.LampCost, () => Act("pit", 2, PitMenu));
        if (!c.lift) Add(R("Rope lift") + "  " + GrowCore.LiftCost, () => Act("pit", 3, PitMenu));
        Card(R("Digging tools"), R("Depth") + ": " + c.depth + " m", PitMenu);
    }
}
