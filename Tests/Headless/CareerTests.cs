// Long careers with sleep and projects (about 10 minutes): not in the full suite, run with MAZRAA_ONLY=Career.
using System;
using System.IO;
using System.Linq;

static class CareerTests
{
    public static void Run()
    {
        foreach (var region in new[] { "najd", "nile_delta" })
        {
            var bot = PlaythroughTests.Play(region, Career.Start.NewFarmer, "builder", 60, 7, false, new StringWriter());
            int gap = 0, last = 4; foreach (var d in bot.BoughtDay.Where(d => d >= 4).Concat(new[] { 60 })) { gap = Math.Max(gap, d - last); last = d; }
            int left = FarmProjects.Instance.Data.projects.Where(p => Regions.Allows(p.regions)).Sum(p => p.stages.Skip(FarmProjects.Instance.Paid(p.id)).Sum(s => FarmProjects.Instance.PriceOf(s)));
            Console.WriteLine("CAREER " + region + " money " + string.Join(" ", bot.NetByDay.Select((m, i) => (i + 2) % 5 == 1 || i < 5 ? (i + 2) + ":" + m : null).Where(x => x != null)));
            Console.WriteLine("CAREER " + region + " level " + FarmLevel.Instance.Level + ", hours " + (bot.Minutes / 60f).ToString("F1") + ", trips " + bot.Trips + ", idle " + (100f * bot.IdleMin / bot.Minutes).ToString("F0") + "%, longest gap " + gap + " days, still to build " + left);
            Console.WriteLine("CAREER " + region + " bought " + string.Join("; ", bot.Bought.Select((b, i) => "d" + bot.BoughtDay[i] + " " + b)));
            Console.WriteLine("CAREER " + region + " income " + string.Join(", ", bot.Income.OrderByDescending(x => x.Value).Take(8).Select(x => x.Key + " " + x.Value.ToString("F0"))));
            T.Check("Career " + region + ": only projects of this map were offered", bot.Bought.All(b => !b.StartsWith(region == "najd" ? "project_d_" : "project_n_")));
            T.Check("Career " + region + ": something to build at least every 12 days", gap <= 12, gap + "");
            T.Check("Career " + region + ": first project by day 6, and there is still something to want on day 60", bot.BoughtDay.Count > 0 && bot.BoughtDay[0] <= 6 && left > 0, (bot.BoughtDay.Count > 0 ? bot.BoughtDay[0] : 0) + " " + left);
        }
    }
}
