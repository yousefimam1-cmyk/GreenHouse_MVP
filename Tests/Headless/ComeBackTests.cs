// Reasons to come back: time-away maths, rare crop odds and income cap, old saves, trader cycle, the away card and book.
// MAZRAA_ONLY=ComeBack builds its own world.
using System;
using System.Linq;
using System.Reflection;
using UnityEngine;

static class ComeBackTests
{
    public static void Run()
    {
        Console.WriteLine("Come back (away growth, rare crops, trader, next up)");
        double n;
        T.Check("Away: an old save (no time stamp) gives nothing", ComeBackRules.Away(0, 1000, false, out n) == 0 && n == 1000);
        T.Check("Away: 3 hours count", ComeBackRules.Away(1000, 1000 + 3 * 3600, false, out n) == 3 * 3600);
        T.Check("Away: capped at 8 hours", ComeBackRules.Away(1000, 1000 + 90 * 3600, false, out n) == ComeBackRules.AwayCap);
        T.Check("Away: a clock set back gives nothing and keeps the latest time", ComeBackRules.Away(100000, 50000, false, out n) == 0 && n == 100000);
        T.Check("Away: forward then back gives nothing until real time catches up", ComeBackRules.Away(n, 99000, false, out n) == 0);
        T.Check("Away: online time forgets a time in the future", ComeBackRules.Away(1e9, 5000, true, out n) == 0 && n == 5000);

        T.Check("Away: offline the highest time seen is kept", ComeBackRules.Away(1e9, 5000, false, out n) == 0 && n == 1e9);
        T.Check("Fruit: only fruit cells of the atlas change", FruitLook.BedFruit(0.3f, 0.1f) && !FruitLook.BedFruit(0.1f, 0.9f) && FruitLook.BedFruit(0.3f, 0.28f) && !FruitLook.BedFruit(0.3f, 0.45f));
        var rnd = new System.Random(7);
        double worst = 0;
        for (int farm = 0; farm < 20; farm++)
        {
            double plain = 0, extra = 0;
            for (int day = 0; day < 30; day++) for (int h = 0; h < 8 * 3; h++)
            {
                plain += 100;
                int k = ComeBackRules.Roll(rnd.NextDouble(), rnd.NextDouble(), 1f, true, h % 2 == 0, true);
                if (k >= 0) extra += 100 * (ComeBackRules.RareMult[k] - 1f);
            }
            worst = Math.Max(worst, extra / plain);
        }
        double expected = ComeBackRules.RareMax * (ComeBackRules.RareMult.Max() - 1f);
        T.Check("Rare: best care and weather add at most 10% income (30 days x 20 farms)", expected <= 0.10 && worst <= 0.12 && worst > 0.02, expected + " " + worst);
        T.Check("Rare: care raises the chance", ComeBackRules.RareChance(1f, false) > ComeBackRules.RareChance(0f, false));
        T.Check("Rare: moonlit only at night, storm only after weather", Enumerable.Range(0, 100).All(i => { int k = ComeBackRules.Roll(0, i / 100.0, 1f, false, false, false); return k >= 0 && k < 3; }));

        T.Check("Trader: every 2 game days", !ComeBackRules.TraderDay(1) && ComeBackRules.TraderDay(2) && !ComeBackRules.TraderDay(3) && ComeBackRules.TraderDay(4));
        for (int slot = 0; slot < 4; slot++)
            T.Check("Trader: slot " + slot + " comes round to every thing", Enumerable.Range(1, 9).Select(v => ComeBackRules.Stock(v, slot, 9)).Distinct().Count() == 9);

        if (GameManager.Instance == null)
        {
            var build = typeof(Program).GetMethod("BuildWorld", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            build.Invoke(null, build.GetParameters().Select(p => p.DefaultValue).ToArray());
            FakeEngine.Run(3f);
        }
        var errs = FakeEngine.Errors.Count;
        var bed = GameManager.Instance.Greenhouses.SelectMany(g => g.Cropbeds).First();
        bed.data.state = CropState.Active; bed.ResetGrowth();
        double now = 5e8; AwayGrowth.Clock = () => now;
        SaveData.SetString(AwayGrowth.SeenKey, (now - 8 * 3600).ToString("0"));
        AwayGrowth.Instance.Arrive();
        T.Check("Away: beds are ripe on return and the card says so", !bed.IsActive || bed.IsReadyToHarvest, bed.Growth.ToString());
        T.Check("Away: card shown", ChoiceCard.Instance != null && ChoiceCard.Instance.IsOpen, "text=" + (ChoiceCard.Instance != null ? ChoiceCard.Instance.Text : "") + " n=" + (ChoiceCard.Instance != null ? ChoiceCard.Instance.Choices : -1) + " open=" + (ChoiceCard.Instance != null && ChoiceCard.Instance.IsOpen) + " seen=" + SaveData.GetString(AwayGrowth.SeenKey) + " " + string.Join("|", FakeEngine.Errors.Skip(errs)));
        ChoiceCard.Instance.Pick(0);
        T.Check("Away: the button closes the card", !ChoiceCard.Instance.IsOpen);

        int beforeAway = bed.Growth >= 1f ? 1 : 0; bed.ResetGrowth(); SaveData.SetString(AwayGrowth.SeenKey, (now - 3600).ToString("0")); AwayGrowth.Instance.Arrive();
        T.Check("Away: offline it counts only once per run", bed.Growth < 0.01f && !ChoiceCard.Instance.IsOpen, beforeAway + " " + bed.Growth);
        bed.Skip(1e6f);
        var rare = RareCrops.Instance; var eco = EconomyManager.Instance;
        var field = FarmFields.Instance.Fields.First(f => !f.IsJob);
        for (int i = 0; i < field.ground.Length; i++) { field.ground[i] = (byte)Ground.Sown; field.crop[i] = FcData.CropIndex("tomato"); field.Set(FieldLayer.Growth, i, 0.8f); }
        field.plantedCrop = "tomato"; rare.Force(field, 3); rare.ShowField(field);
        T.Check("Fields: a rare planting shows before harvest", rare.Kind(field) == 3 && GameObject.Find("Rare moonlit") != null);
        rare.Force(bed, 0); FakeEngine.Run(1.5f);
        T.Check("Rare: kept in the save", SaveData.GetString(RareCrops.SaveKey, "").Contains(bed.ProfileKey));
        rare.Reload();
        T.Check("Rare: loads again", rare.Kind(bed) == 0, "" + rare.Kind(bed));
        int money = eco.Money;
        GameEvents.RaiseHarvested(bed, 20f);
        T.Check("Rare: harvest pays a bonus, enters the book and is used up", eco.Money > money && CollectionBook.Instance.Has("rare", "golden") && rare.Kind(bed) < 0, (eco.Money - money).ToString());

        T.Set(WorldClock.Instance, "<DayProgress>k__BackingField", 0.25f);   // morning: earlier sections may leave it evening, when the trader has gone
        var trader = TravellingTrader.Instance;
        int guard = 0; while (!trader.Here && guard++ < 4) WorldClock.Instance.NextDay();
        FakeEngine.Run(1.5f);
        var stock = trader.Stock(ComeBackRules.Visit(WorldClock.Instance.Day));
        T.Check("Trader: at the gate with 4 goods", trader.Here && trader.Person != null && stock.Count == 4, "" + stock.Count);
        eco.AddMoney(100000); money = eco.Money;
        NetActions.Do("trader.buy", "2");
        T.Check("Trader: buying costs once", TravellingTrader.Sold(2) && eco.Money == money - stock[2].price);
        NetActions.Do("trader.buy", "2");
        T.Check("Trader: not twice", eco.Money == money - stock[2].price);
        trader.Open(); T.Check("Trader: page opens", ChoiceCard.Instance.IsOpen && ChoiceCard.Instance.Choices == 5); ChoiceCard.Instance.Pick(4);

        string icon; float pr;
        T.Check("Next up: always something", NextUp.Line(out icon, out pr).Length > 3);
        rare.Surprise();
        T.Check("Come back: no errors", FakeEngine.Errors.Count == errs, string.Join(" | ", FakeEngine.Errors.Skip(errs).Take(3)));
        AwayGrowth.Clock = () => DateTime.UtcNow.Subtract(new DateTime(2020, 1, 1)).TotalSeconds;
    }
}
