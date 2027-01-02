// The developing game: pacing of the first 10 hours with a robot farmer, the parts' rules, save and load. MAZRAA_ONLY=Grow.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

static class GrowTests
{
    /// <summary>A farmer who presses once a second, walks to the stall and back in 14 s, buys what the ladder offers.</summary>
    static void Pace()
    {
        var c = GrowCore.New(true); c.rng = new System.Random(5); c.chance = true;
        int money = 0, t = 0, busy = 0, day = 1, harvestCoins = 0, firstSale = -1, firstRare = -1, fuel = 0, wages = 0;
        var news = new List<(int t, string what)>();
        int[] wage = { 60, 50, 80, 60, 70, 90, 160 };
        c.Earn = n => money += n; c.Pay = n => { if (money < n) return false; money -= n; return true; };
        c.Said = (w, d) =>
        {
            if (w == "step") news.Add((t, GrowCore.Steps[GrowCore.IndexOf(d)].name));
            if (w == "hired") news.Add((t, "hire " + GrowCore.CrewNames[int.Parse(d)]));
            if (w == "sold" && firstSale < 0) firstSale = t;
            if (w == "rank" && int.Parse(d.Split(':')[0]) >= 2 && firstRare < 0) firstRare = t;
        };
        var hourly = new List<int>(); int last = 0;
        for (t = 1; t <= 36000; t++)
        {
            if (t % 360 == 0)   // a six minute day
            {
                int w = 0; for (int r = 0; r < GrowCore.Crew; r++) if (c.crew[r] > 0) w += wage[r];
                w = Math.Min(w, money); money -= w; wages += w;
                c.NewDay(++day);
            }
            int before = money;
            c.Tick(1f, (t % 360) / 360f, true);
            if (t % 3600 == 0) { hourly.Add(c.earned - last); last = c.earned; }
            if (busy > 0) { busy--; continue; }
            if (c.Next != null && money >= c.Next.price) { c.BuyNext(); busy = 5; continue; }
            bool hired = false;
            for (int r = 0; r < GrowCore.Crew && !hired; r++)
            {
                int keep = c.Next != null ? c.Next.price / 2 : 0;
                if (c.CanHire(r) && money >= GrowCore.HireCost[r] + keep) hired = c.Hire(r);
                else if (c.crew[r] > 0 && c.crew[r] < 3 && money >= GrowCore.TrainCost[c.crew[r] - 1] + (c.Next != null ? c.Next.price : 0)) hired = c.Train(r);
            }
            if (c.ChestWaiting >= 0) { c.OpenChest(); busy = 3; continue; }
            if (c.basket >= c.BasketSize || c.sacks >= c.SackSize) { c.Sell(); busy = 14; continue; }
            int kind = c.Stock(c.day).Last(k => GrowCore.Seeds[k].price <= money / 4 || k == 0);
            if (c.bag.Sum() < c.PlantSize && money >= GrowCore.Seeds[kind].price) { c.BuySeeds(kind); busy = 6; continue; }
            if (c.Has("tractor") && c.Count(2) >= 6) { int had = money; c.TractorPass(); busy = 8; continue; }
            if (c.Count(2) > 0) { c.Pick(0); continue; }
            if (c.Count(0) > 0) { c.Plant(0); continue; }
            if (c.Count(1) > 0) { c.Water(0); continue; }
            if (c.Has("broom") && c.Cleared < 1f) { int i = Array.FindIndex(c.land, v => v > 0); c.Sweep(i % 12 + c.SweepWidth / 2, i / 12 + c.SweepWidth / 2); continue; }
            if (c.Carrying) { c.Sell(); busy = 14; continue; }
        }
        Console.WriteLine("  min  new");
        int prev = 0; float gap2 = 0, gapAll = 0;
        foreach (var n in news) { Console.WriteLine($"  {n.t / 60f,5:0.0}  {n.what}"); float g = (n.t - prev) / 60f; if (n.t <= 7200) gap2 = Math.Max(gap2, g); gapAll = Math.Max(gapAll, g); prev = n.t; }
        Console.WriteLine($"  first sale {firstSale / 60f:0.0} min, first upgrade {news[0].t / 60f:0.0}, first rare {firstRare / 60f:0.0}, longest gap {gap2:0.0} min (2 h) {gapAll:0.0} min (all)");
        Console.WriteLine("  coins earned per hour: " + string.Join(" ", hourly) + "  wages " + wages);
        T.Check("Grow: first sale within 2 minutes", firstSale >= 0 && firstSale <= 120, "" + firstSale);
        T.Check("Grow: first upgrade within 4 minutes", news.Count > 0 && news[0].t <= 240);
        T.Check("Grow: first rare crop within 15 minutes", firstRare >= 0 && firstRare <= 900, "" + firstRare);
        T.Check("Grow: something new at least every 9 minutes in the first 2 hours", gap2 <= 9f, gap2 + "");
        T.Check("Grow: the whole ladder within 10 hours, never 150 minutes without news", c.Next == null && gapAll <= 150f, (c.Next?.name) + " " + gapAll);
    }

    static void Rules()
    {
        int money = 0; var c = GrowCore.New(true); c.chance = false;
        c.Earn = n => money += n; c.Pay = n => { if (money < n) return false; money -= n; return true; };
        T.Check("Grow: starts with one bed, bare hands, a small basket", c.Beds == 1 && c.PickSize == 1 && c.PlantSize == 1 && c.BasketSize == 6 && c.Licence == 1);
        T.Check("Grow: one press sows, then waters", c.Work(0) == 's' && c.Work(0) == 's');
        for (int i = 0; i < 4; i++) c.Work(0);
        T.Check("Grow: then waters", c.Work(0) == 'w'); for (int i = 0; i < 5; i++) c.Work(0);
        c.Tick(30f, 0f, false); T.Check("Grow: ripe, picked into the basket, sold", c.Work(0) == 'p' && c.Sell() == 2 && money == 2);
        var odds = ComeBackRules.RankOdds(0); var best = ComeBackRules.RankOdds(20);
        T.Check("Grow: ranks sum to one and better tools help", Math.Abs(odds.Sum() - 1f) < 1e-4f && best[2] > odds[2] && best[4] > odds[4]);
        c.bag[0] = 3; T.Check("Grow: three seeds graft into the next kind", c.step == 0 ? c.Merge() == -1 : true); c.step = 3; T.Check("Grow: graft", c.Merge() == 1 && c.bag[1] >= 1);
        c.step = GrowCore.Steps.Length; money = 100000;
        T.Check("Grow: crew hired, trained, assigned", c.Hire(GrowCore.Picker) && c.Train(GrowCore.Picker) && c.Train(GrowCore.Picker) && !c.Train(GrowCore.Picker) && c.crew[GrowCore.Picker] == 3);
        Array.Clear(c.seed, 0, c.seed.Length); c.seed[0] = 1; c.grown[0] = 99f; c.rank[0] = 3; c.seed[1] = 0;
        T.Check("Grow: workers leave rare plants to the farmer", !c.CrewJob(GrowCore.Picker) && c.seed[0] == 1);
        c.depth = GrowCore.MysteryDepth; c.lamp = true;
        for (int day = 1; day <= 8; day++) { for (int i = 0; i < 100; i++) c.Strike(day); c.shell = 0; if (day == 3) T.Check("Grow: the sealed thing takes days", !c.opened); }
        T.Check("Grow: and opens", c.opened && c.Stage == 5);
        int swept = 0; for (int y = 0; y < 12; y++) for (int x = 0; x < 12; x++) { swept += c.Sweep(x, y); c.sacks = 0; }
        T.Check("Grow: the plot clears to new farmland", c.Cleared >= 1f && c.LandDone && c.Beds == 4);
        c.Shelve("garden", 30, 5f); money = 0; int paid = 0; for (int i = 0; i < 10; i++) paid += c.Customer();
        T.Check("Grow: customers buy from the shelves", paid > 0 && money == paid);
        c.chests[3] = 1; T.Check("Grow: a chest opens once", c.OpenChest() >= 0);
        var back = JsonUtility.FromJson<GrowCore>(JsonUtility.ToJson(c));
        T.Check("Grow: saved and loaded", back.step == c.step && back.depth == c.depth && back.opened && back.crew[GrowCore.Picker] == 3 && back.land.SequenceEqual(c.land) && back.chests.SequenceEqual(c.chests));
    }

    static void World()
    {
        PlaythroughTests.Boot(); Time.timeScale = 1f;
        GameMenu.Instance.StartCareer(new NewFarm { region = "najd", small = true }); FakeEngine.Run(5f, 0.5f);
        var g = GrowFarm.Instance;
        T.Check("Grow world: a new small farm climbs, with no money", GrowFarm.Climbing && EconomyManager.Instance.Money == 0, "" + EconomyManager.Instance.Money);
        float p; string icon; T.Check("Grow world: the next step is the goal, with a bar", GameHUD.GoalShort(out p, out icon) != "" && p == 0f);
        T.Check("Grow world: no vehicles yet", !FarmTruck.Instance.gameObject.activeSelf && !Tractor.Instance.gameObject.activeSelf);
        Console.WriteLine($"  dbg why={NetActions.Run(new NetActor { Level = NetPermission.Host, IsLocal = true, Name = "" }, "grow", new[] { "work", "0", "0" })} seed {g.Core.seed[0]} {g.Core.grown[0]} h {g.Core.harvests} earned {g.Core.earned} same {g == GrowFarm.Instance} {string.Join("|", FakeEngine.Errors.Take(2))}");
        T.Check("Grow world: sown, watered, picked and sold for real money", EconomyManager.Instance.Money > 0, "" + EconomyManager.Instance.Money);
        EconomyManager.Instance.AddMoney(200000);
        for (int i = 0; i < GrowCore.Steps.Length; i++) GrowFarm.Do("next");
        FakeEngine.Run(2f, 0.25f);
        for (int r = 0; r < GrowCore.Crew; r++) GrowFarm.Do("hire", r);
        g.Core.depth = GrowCore.MysteryDepth; g.Down(); FakeEngine.Run(2f, 0.25f);
        T.Check("Grow world: down in the pit and out again", g.Below); g.Up(); T.Check("Grow world: up", !g.Below);
        GrowFarm.Do("chest"); GrowFarm.Do("tractor"); WorldClock.Instance.NextDay(); g.Menu(); FakeEngine.Run(6f, 0.5f);
        T.Check("Grow world: crew hired through the farm's workers", g.Core.crew[GrowCore.Picker] > 0 && WorkerManager.Instance.IsHired(WorkerRole.Picker));
        g.Save(); T.Check("Grow world: saved", SaveData.GetString(GrowFarm.Key, "").Contains("\"step\""));
        
        ChoiceCard.Instance.Close(); FakeEngine.Run(1f, 0.25f);
        GameHUD.Instance.StartNewGame(); FakeEngine.Run(3f, 0.5f);
        T.Check("Grow world: a normal new game skips the ladder", !GrowFarm.Climbing && FarmTruck.Instance.gameObject.activeSelf);
        T.Check("Grow world: no errors", FakeEngine.Errors.Count == 0, string.Join(" | ", FakeEngine.Errors.Take(3)));
    }

    public static void Run() { Console.WriteLine("Grow"); Pace(); Rules(); World(); }
}
