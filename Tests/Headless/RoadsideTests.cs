// Something to do everywhere: every road stretch, settlement and landmark of both maps has something within Roadside.Gap,
// and every kind of roadside thing can be done and pays once a day. MAZRAA_ONLY=Roadside.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

static class RoadsideTests
{
    static Roadside R => Roadside.Instance;
    static EconomyManager Eco => EconomyManager.Instance;
    static readonly System.Reflection.PropertyInfo Cur = typeof(Vehicle).GetProperty("Current");

    static void Map(string region)
    {
        StoryTests.Farm(region);
        var w = OpenWorld.Instance;
        R.enabled = true; R.Plan();
        var samples = Roadside.Samples(w);
        int before = samples.Count(s => !Roadside.Covered(s.pos, R.Sources, Roadside.Gap * 1.25f));
        var all = R.Sources.Concat(R.Spots.Select(s => s.pos)).ToList();
        var dead = samples.Where(s => !Roadside.Covered(s.pos, all, Roadside.Gap * 1.25f)).ToList();
        Console.WriteLine($"  {region}: {samples.Count} places judged, things before {R.Sources.Count}, dead {before} -> {dead.Count}; spots {R.Spots.Count}: " + string.Join(", ", R.Spots.GroupBy(s => s.kind).Select(g => g.Key + " " + g.Count())));
        T.Check($"Roadside {region}: nothing is dead within {Roadside.Gap * 1.25f} m (was {before})", dead.Count == 0, dead.Count + ": " + string.Join(" ", dead.Take(6).Select(d => d.pos.x.ToString("0") + "," + d.pos.z.ToString("0"))));
        T.Check($"Roadside {region}: every kind is on the map", Roadside.Kinds.All(k => R.Spots.Any(s => s.kind == k)), string.Join(",", Roadside.Kinds.Where(k => !R.Spots.Any(s => s.kind == k))));
        T.Check($"Roadside {region}: no spot on a road", R.Spots.All(s => !w.RoadNear(s.pos, 1f)), "");
        var again = R.Spots.Select(s => s.kind + s.pos.ToString()).ToList(); R.Plan();
        T.Check($"Roadside {region}: the same map gives the same spots", again.SequenceEqual(R.Spots.Select(s => s.kind + s.pos.ToString())));
        string bad = ""; Eco.AddMoney(1000);
        foreach (var kind in Roadside.Kinds)
        {
            var s = R.Spots.FirstOrDefault(x => x.kind == kind); if (s == null) continue;
            if (Vehicle.Current != null) Cur.SetValue(null, null);
            CozyFx.Player.position = s.pos; FakeEngine.Run(3f, 0.25f);
            if (s.go == null) { bad += kind + " not built; "; continue; }
            var prop = s.go.GetComponent<CozyProp>();
            if (!s.go.GetComponentsInChildren<BoxCollider>().Any(c => !c.isTrigger) && kind != "cat") bad += kind + " can be walked through; ";
            if (s.person == null) bad += kind + " nobody there; ";
            if (string.IsNullOrEmpty(prop.InteractionPrompt)) bad += kind + " no prompt; ";
            int money = Eco.Money;
            for (int i = 0; i < 3 && !Roadside.UsedToday(s.index) && !R.Asking && Roadside.Lift == ""; i++) prop.Interact();
            if (R.Asking) R.Choose(1);
            if (kind == "lift")
            {
                if (Roadside.Lift == "") { bad += "lift not taken; "; continue; }
                SaveData.Flush(true); SaveData.Reload(); FakeEngine.Run(1f, 0.25f);
                if (Roadside.Lift == "" || GameObject.Find("Lift beacon") == null) bad += "lift lost on load or unmarked; ";
                var to = w.Layout.Pois.Find(p => p.id == Roadside.Lift.Split('|')[2]);
                var truck = UnityEngine.Object.FindAnyObjectByType<FarmTruck>(); Cur.SetValue(null, truck); truck.transform.position = to.arrival; FakeEngine.Run(1.5f, 0.25f); Cur.SetValue(null, null);
                if (Roadside.Lift != "") bad += "lift does not end; ";
            }
            if (!Roadside.UsedToday(s.index)) bad += kind + " not done; ";
            int pay = Roadside.Pay(kind, kind == "lift" ? 2 : 1);
            if (Eco.Money != money + pay) bad += kind + " paid " + (Eco.Money - money) + " of " + pay + "; ";
            money = Eco.Money; prop.Interact(); if (R.Asking) R.Choose(1);
            if (Eco.Money != money) bad += kind + " pays twice; ";
        }
        T.Check($"Roadside {region}: every kind can be done, pays once a day and survives a load", bad == "", bad);
        var lines = JsonUtility.FromJson<LineFile>(Resources.Load<TextAsset>("Data/Voices/roadside").text).lines;
        T.Check($"Roadside {region}: a line for every kind, both languages", Roadside.Kinds.All(k => new[] { "", "_done" }.All(x => lines.Any(l => l.cat == "road_" + k + x && l.region == (region == "najd" ? "sa" : "eg") && ArabicShaper.HasArabic(l.ar) && !ArabicShaper.HasArabic(l.en) && l.voice == Roadside.VoiceFor(k)))), "");
        T.Check($"Roadside {region}: no errors", FakeEngine.Errors.Count == 0, FakeEngine.Errors.FirstOrDefault());
    }
    [Serializable] class Line { public string region, cat, voice, ar, en; }
    [Serializable] class LineFile { public Line[] lines; }

    public static void Run()
    {
        Console.WriteLine("Roadside (something to do everywhere)");
        FakeEngine.Errors.Clear(); PlaythroughTests.Boot(); Map("najd"); Map("nile_delta");
    }
}
