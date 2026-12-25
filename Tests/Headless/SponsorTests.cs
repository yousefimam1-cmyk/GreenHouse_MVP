// Sponsor slots: every slot has a picture and all three names, the places really use them, boards stand clear of the roads, no real brand in the game's texts.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

static class SponsorTests
{
    // Makers and shops people know from cars, tractors, water, fuel, dairy, phones, banks, shops: none may be named in the game's data
    static readonly string[] Real = {
        "toyota", "hilux", "nissan", "hyundai", "isuzu", "jeep", "chevrolet", "mitsubishi", "suzuki", "kia", "lada", "fiat", "bajaj", "mercedes", "bmw", "maserati", "mazda", "daihatsu", "peugeot", "john deere", "massey", "kubota", "claas", "fendt", "caterpillar", "komatsu", "case ih", "new holland", "belarus",
        "aramco", "shell", "exxonmobil", "totalenergies", "adnoc", "wataniya", "chillout", "taqa", "nestle", "nestlé", "aquafina", "dasani", "evian", "nova water", "hayat water", "baraka", "pepsi", "coca", "almarai", "nadec", "alsafi", "danone", "juhayna", "lamar", "domty", "beyti",
        "vodafone", "etisalat", "mobily", "zain", "stc", "samsung", "iphone", "nokia", "huawei", "rajhi", "alinma", "riyad bank", "cib", "banque misr", "panda", "othaim", "carrefour", "tamimi", "lulu", "danube", "seoudi", "kheir zaman", "starbucks", "mcdonald", "dunkin", "barn's", "cilantro", "costa", "sabic", "maaden", "syngenta", "bayer", "pioneer seed",
        "تويوتا", "هايلكس", "نيسان", "هيونداي", "ايسوزو", "شيفروليه", "ميتسوبيشي", "سوزوكي", "مرسيدس", "جون دير", "ماسي", "أرامكو", "ارامكو", "المراعي", "نادك", "جهينة", "بيبسي", "كوكاكولا", "نستله", "فودافون", "اتصالات مصر", "موبايلي", "الراجحي", "كارفور", "العثيم", "بنده", "سابك", "مخبز البركة", "ذلول" };

    public static void Run()
    {
        Console.WriteLine("Sponsors: table, pictures, places, real brands");
        var d = SponsorSlots.Data; string res = FakeEngine.ResourcesRoot;
        T.Check("Slots: a table with rows and categories", d.table.Length > 30 && d.categories.Length == 13, d.table.Length + " / " + d.categories.Length);
        T.Check("Slots: ids are unique, every category exists", d.table.Select(r => r.id).Distinct().Count() == d.table.Length && d.table.All(r => d.categories.Any(c => c.id == r.category)));
        T.Check("Slots: every slot has all three names", d.table.All(r => new[] { r.nameEn, r.nameSa, r.nameEg }.All(n => !string.IsNullOrWhiteSpace(n))), string.Join(" ", d.table.Where(r => string.IsNullOrWhiteSpace(r.nameEn) || string.IsNullOrWhiteSpace(r.nameSa) || string.IsNullOrWhiteSpace(r.nameEg)).Select(r => r.id)));
        T.Check("Slots: Arabic names are Arabic, English ones are not", d.table.All(r => Regex.IsMatch(r.nameSa + r.nameEg, "[\u0600-\u06FF]") && !Regex.IsMatch(r.nameSa + r.nameEg, "[A-Za-z]") && !Regex.IsMatch(r.nameEn, "[\u0600-\u06FF]")));
        var bad = new List<string>();
        foreach (var r in d.table)
        {
            string f = Path.Combine(res, "Sponsors", r.texture + ".png");
            if (!File.Exists(f)) { bad.Add(r.id + ": no " + r.texture); continue; }
            var b = File.ReadAllBytes(f); int w = b[16] << 24 | b[17] << 16 | b[18] << 8 | b[19], h = b[20] << 24 | b[21] << 16 | b[22] << 8 | b[23];
            if ((w & (w - 1)) != 0 || (h & (h - 1)) != 0 || w > 1024 || h > 1024) bad.Add(r.id + ": " + w + "x" + h);
            // sacks are drawn 5:8 and stored 1:2; everything else keeps its shape within 5 %
            float want = r.w / r.h, have = r.id.EndsWith(".sack") ? 0.625f : (float)w / h;
            if (r.w <= 0f || r.h <= 0f || Math.Abs(want / have - 1f) > 0.05f) bad.Add(r.id + ": shape " + want + " for " + have);
            string meta = File.Exists(f + ".meta") ? File.ReadAllText(f + ".meta") : "";
            if (!meta.Contains("enableMipMap: 1") || !meta.Contains("textureCompression: 2")) bad.Add(r.id + ": import");
        }
        T.Check("Slots: every slot has a picture of its shape, power of two, mipmaps, compressed", bad.Count == 0, string.Join(", ", bad));
        T.Check("Badges: slots exist, positions are on a vehicle", d.badges.Length > 25 && d.badges.All(b => SponsorSlots.Row(b.slot) != null && Math.Abs(b.x) < 1.6f && b.y > 0.3f && b.y < 3f && Math.Abs(b.z) < 4f && Math.Abs(new Vector3(b.nx, b.ny, b.nz).magnitude - 1f) < 0.01f));
        foreach (string id in new[] { "PickupClassic", "PickupDouble", "SedanClassic", "TaxiSedan", "SuvLarge", "Microbus", "TruckHalfTon", "TruckTanker", "TukTuk", "Motorbike", "TractorFarm" })
            if (!d.badges.Any(b => b.model == id)) T.Check("Badges: " + id + " has one", false);
        // switching a category off
        var cat = SponsorSlots.Category("water"); cat.on = false;
        T.Check("A category is switched off in one place", !SponsorSlots.On("water.tanker") && SponsorSlots.Name("water.item") == "" && SponsorSlots.On("cars.badge") && !SponsorWorld.Face("water.item", Vector3.zero, 0f));
        cat.on = true;
        T.Check("Shop: seeds, feed and vehicles carry one brand line, animals none", SponsorSlots.ShopBrand("seed_wheat", "Seeds") != "" && SponsorSlots.ShopBrand("feed", "") != "" && SponsorSlots.ShopBrand("x", "Vehicles") != "" && SponsorSlots.ShopBrand("cow", "Animals") == "");

        // ---- the two worlds
        if (OpenWorld.Instance == null) { Program.BuildWorld(); FakeEngine.Run(3f); }
        foreach (var region in new[] { "najd", "nile_delta" })
        {
            GameMenu.Instance.StartCareer(region, Career.Start.NewFarmer, Career.Economy.Normal); FakeEngine.Run(1f, 0.05f);
            string N = region == "najd" ? "Najd" : "Delta"; var ow = OpenWorld.Instance;
            var boards = SponsorWorld.Boards;
            T.Check($"{N}: 2 or 3 roadside boards", boards.Count >= 2 && boards.Count <= 3 && boards.All(b => SponsorSlots.Row(b.slot).map == region), string.Join(" ", boards.Select(b => b.slot + " " + b.pos)));
            string off = "";
            foreach (var b in boards)
            {
                float road = ow.Shape.RoadDistance(b.pos, out _, out float half); Vector3 r = b.go.transform.forward, right = Vector3.Cross(Vector3.up, b.dir);
                if (road < half + 5f || road > half + 12f) off += b.slot + " " + road + " from the road; ";
                foreach (float s in new[] { -3f, 3f }) { Vector3 e = b.pos + b.go.transform.right * s; if (ow.Shape.RoadDistance(e, out _, out float h2) < h2 + 2f) off += b.slot + " end on the road; "; }
                if (Vector3.Dot(r, b.dir) > -0.9f) off += b.slot + " does not face the traffic; ";
                if (Vector3.Dot(b.pos - b.road, right) < 0f) off += b.slot + " on the wrong side; ";
                foreach (var f in FarmFields.Instance.Fields) if (Vector3.Distance(new Vector3(f.center.x, b.pos.y, f.center.z), b.pos) < Mathf.Max(f.width, f.depth) * 0.5f + 3f) off += b.slot + " in a field; ";
                foreach (var t in ow.TreeBases) if (Vector3.Distance(new Vector3(t.x, b.pos.y, t.z), b.pos) < 6f) off += b.slot + " has a tree in front; ";
                for (int i = 0; i < boards.Count; i++) if (boards[i].go != b.go && Vector3.Distance(boards[i].pos, b.pos) < 300f) off += "boards close together; ";
            }
            T.Check($"{N}: boards at the verge, facing the traffic, off roads, fields and trees", off == "", off);
            var need = new[] { "fuel.canopy", "fuel.pole", "fuel.pump", "cars.dealer", "machines.workshop", "seeds.shop", "seeds.sack", "fertiliser.sack", "feed.sack", "feed.shop", "dairy.sign", "dairy.crate", "telecom.shop", "bank.sign", "market.shop", "coffee.shop", "building.shop", "building.sack", "water.cooler", "water.bottle" }.Where(s => !SponsorWorld.Placed.ContainsKey(s)).ToList();
            T.Check($"{N}: every kind of slot is really in the world", need.All(s => region == "nile_delta" && (s == "feed.sack" || s == "feed.shop")), string.Join(" ", need));
        }
        GameMenu.Instance.StartCareer("najd", Career.Start.NewFarmer, Career.Economy.Normal); FakeEngine.Run(0.5f);
        // Arabic by map
        T.Check("Names: Saudi on Najd", Regions.IsEgypt == false && SponsorSlots.Row("fuel.canopy").nameSa != SponsorSlots.Row("fuel.canopy").nameEg);

        // ---- no real brand in the data the player reads
        var hits = new List<string>();
        foreach (var f in Directory.GetFiles(Path.Combine(res, "Data"), "*.json", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(f);
            foreach (Match m in Regex.Matches(text, "\"((?:[^\"\\\\]|\\\\.)*)\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\""))
            {
                string key = m.Groups[1].Value, v = m.Groups[2].Value;
                if (key == "id" || key == "notes" || key == "model") continue;
                foreach (var b in Real) if (Regex.IsMatch(v, "(?<![\\p{L}])" + Regex.Escape(b) + "(?![\\p{L}])", RegexOptions.IgnoreCase)) hits.Add(Path.GetFileName(f) + ": " + b + " in \"" + (v.Length > 50 ? v.Substring(0, 50) : v) + "\"");
            }
        }
        foreach (var f in Directory.GetFiles(Path.Combine(res, "..", "Scripts", "World"), "*.cs"))
            foreach (Match m in Regex.Matches(File.ReadAllText(f), "\"([^\"\\\\\n]{3,60})\"")) foreach (var b in Real) if (Regex.IsMatch(m.Groups[1].Value, "(?<![\\p{L}])" + Regex.Escape(b) + "(?![\\p{L}])", RegexOptions.IgnoreCase)) hits.Add(Path.GetFileName(f) + ": " + b);
        T.Check("No real brand name in the game's texts", hits.Count == 0, string.Join(" | ", hits.Distinct().Take(12)));
    }
}
