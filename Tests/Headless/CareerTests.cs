// Long careers with sleep and projects (about 10 minutes): not in the full suite, run with MAZRAA_ONLY=Career.
using System;
using System.IO;
using System.Linq;
using UnityEngine;

static class CareerTests
{
    public static void Run()
    {
        foreach (var region in new[] { "najd", "nile_delta" })
        {
            var bot = PlaythroughTests.Play(region, Career.Start.NewFarmer, "builder", 60, 7, false, new StringWriter());
            int gap = 0, last = 4; foreach (var d in bot.BigDays.Where(d => d >= 4).Concat(new[] { 60 })) { gap = Math.Max(gap, d - last); last = d; }
            int left = FarmProjects.Instance.Data.projects.Where(p => Regions.Allows(p.regions)).Sum(p => p.stages.Skip(FarmProjects.Instance.Paid(p.id)).Sum(s => FarmProjects.Instance.PriceOf(s)));
            Console.WriteLine("CAREER " + region + " money " + string.Join(" ", bot.NetByDay.Select((m, i) => (i + 2) % 5 == 1 || i < 5 ? (i + 2) + ":" + m : null).Where(x => x != null)));
            Console.WriteLine("CAREER " + region + " level " + FarmLevel.Instance.Level + ", hours " + (bot.Minutes / 60f).ToString("F1") + ", trips " + bot.Trips + ", idle " + (100f * bot.IdleMin / bot.Minutes).ToString("F0") + "%, longest gap " + gap + " days, still to build " + left);
            Console.WriteLine("CAREER " + region + " bought " + string.Join("; ", bot.Bought.Select((b, i) => "d" + bot.BoughtDay[i] + " " + b)));
            Console.WriteLine("CAREER " + region + " income " + string.Join(", ", bot.Income.OrderByDescending(x => x.Value).Take(8).Select(x => x.Key + " " + x.Value.ToString("F0"))));
            T.Check("Career " + region + ": only projects of this map were offered", bot.Bought.All(b => !b.StartsWith(region == "najd" ? "project_d_" : "project_n_")));
            Console.WriteLine("CAREER " + region + " goals " + MissionManager.Instance.DoneCount + "/" + MissionManager.Instance.Missions.Length + ", new ones left: " + string.Join(",", MissionManager.Instance.Missions.Where(m => !string.IsNullOrEmpty(m.after) && MissionManager.Instance.Open.Contains(m)).Select(m => m.id)));
            Console.WriteLine("CAREER " + region + " progress " + string.Join("; ", bot.Progress));
            T.Check("Career " + region + ": the purse is never idle: no more than a middle loan too much on any morning", bot.NetByDay.All(m => m < Prices.Reward(40000)), bot.NetByDay.Max() + "");
            T.Check("Career " + region + ": something to build at least every 20 days (real prices: a year is 20 days)", gap <= 20, gap + "");
            T.Check("Career " + region + ": first project by day 6, and there is still something to want on day 60", bot.BoughtDay.Count > 0 && bot.BoughtDay[0] <= 6 && left > 0, (bot.BoughtDay.Count > 0 ? bot.BoughtDay[0] : 0) + " " + left);
        }
    }
}

// Money loops: nothing can be bought and sold, or made and sold, for a gain out of proportion (part of the full suite).
static class LoopTests
{
    public static void Run()
    {
        PlaythroughTests.Boot(); GameMenu.Instance.StartCareer("najd", Career.Start.FarmManager, Career.Economy.Normal); FakeEngine.Run(3f, 0.25f);
        var eco = EconomyManager.Instance; string bad = "";
        foreach (var p in ProcessingYard.Instance.Plants)
            foreach (var r in p.def.recipes)
            {
                float a = r.inputs.Select(i => eco.Good(i)).Where(g => g != null).Select(g => (float)g.price).DefaultIfEmpty(0f).Min() * r.inputAmount, b = eco.Good(r.output) != null ? eco.Good(r.output).price * r.outputAmount : 0f;
                if (a > 0f && b > a * 2.8f) bad += p.def.id + " x" + (b / a).ToString("F1") + "; ";
            }
        T.Check("Processing adds value, not a printing press (at most 2.8 x)", bad == "", bad); bad = "";
        var yard = VehicleGarage.Instance; eco.AddMoney(2000000); if (FarmLevel.Instance != null) FarmLevel.Instance.AddXp(50000f); int m0 = eco.Money;
        bool ok = yard.Buy("sedan_old"); FakeEngine.Run(2f, 0.25f); int back = yard.OwnedList.Count > 0 ? yard.SellValue(yard.OwnedList[0]) : 0; T.Check("A vehicle sells for less than it cost", ok && back > 0 && back <= (m0 - eco.Money) * 0.7f, (m0 - eco.Money) + " -> " + back);
        int offers = 0, most = 0; for (int d = 5; d < 35; d++) { FieldJobs.MakeOffers(d); offers = Math.Max(offers, FieldJobs.Offers.Count); foreach (var j in FieldJobs.Offers) { most = Math.Max(most, j.pay); if (FieldJobs.PayOf(j, true) >= j.pay) bad += "borrow pays as much; "; } }
        T.Check("Field jobs: a few a day, paid like an hour's work", offers > 0 && offers <= 6 && most < Prices.Reward(4000) && bad == "", offers + " " + most + " " + bad);
        foreach (var i in new[] { Implement.Seeder, Implement.Harvester }) if (FieldLeases.DayFee(i) * 40 < ImplementYard.Price(i) * 0.5f) bad += i + " lease too cheap; ";
        T.Check("Leasing for a long time costs more than half of buying", bad == "", bad);
        var w = WorkerManager.Instance; int wages = 0; foreach (WorkerRole r in Enum.GetValues(typeof(WorkerRole))) { w.Hire(r); wages += WorkerManager.Def(r).wage; } int before = eco.Money; WorldClock.Instance.NextDay(); T.Check("Wages are paid every morning", wages > 0 && before - eco.Money >= wages * 0.9f, wages + " " + (before - eco.Money));
    }
}
