using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>One vehicle of the catalogue (Resources/Data/Vehicles/*.json). Sizes in metres, speeds in km/h, mass in kg.</summary>
[Serializable]
public class VehicleDef
{
    public string id;               // stable: saved in owned vehicles
    public string model;            // Resources/Models/Vehicles/<model>/<model>
    public string standIn;          // model id used until that file exists ("Truck", "TownSedan"...)
    public string kind = "car";     // car, pickup, truck, van, bus, bike, tuktuk, trailer
    public string nameEn, nameAr;
    public string nameArEgypt;      // the word used on the Delta map, when it is another one
    public string infoEn, infoAr;
    public int price;
    public int level = 1;           // farm level that unlocks it at the dealer
    public bool sale = true;
    public string[] regions;        // empty = every map
    public float traffic;           // how often it shows up in traffic (0 = never)
    public string[] trafficRegions; // empty = like regions
    public float length = 4.6f, width = 1.8f, height = 1.6f, wheelbase = 2.8f, wheelRadius = 0.36f, ride = 0.4f;
    public float mass = 1500f, payload = 500f;
    public float top = 100f, reverse = 25f, accel = 6f, brake = 11f, turn = 70f, steer = 34f;
    public int gears = 5;
    public float fuel = 55f, burn = 0.12f;
    public float cargo;             // kg of farm goods (the game's kg)
    public int seats = 5;
    public bool tow;                // can pull the farm trailer
    public float road = 1f, loose = 1f;   // tyre grip factors
    public float spring = 12f;      // ride: lower = softer
    public float camera = 7f;
    public string engineSound = "petrol";
    public float horn = 420f;
    public string colour = "#E8E2D2";     // stand-in paint

    /// <summary>Numbers an entry left out: sensible ones, whatever the JSON reader made of them.</summary>
    public void Fill()
    {
        if (string.IsNullOrEmpty(kind)) kind = "car";
        if (string.IsNullOrEmpty(engineSound)) engineSound = "petrol";
        if (string.IsNullOrEmpty(colour)) colour = "#E8E2D2";
        Or(ref length, 4.6f); Or(ref width, 1.8f); Or(ref height, 1.6f); Or(ref wheelbase, length * 0.6f); Or(ref wheelRadius, 0.36f); Or(ref ride, 0.4f);
        Or(ref mass, 1500f); Or(ref payload, 500f); Or(ref top, 100f); Or(ref reverse, 25f); Or(ref accel, 6f); Or(ref brake, 11f); Or(ref turn, 70f); Or(ref steer, 34f);
        Or(ref fuel, 55f); Or(ref burn, 0.12f); Or(ref road, 1f); Or(ref loose, 1f); Or(ref spring, 12f); Or(ref camera, 7f); Or(ref horn, 420f);
        if (gears < 1) gears = 5; if (seats < 1) seats = 2; if (level < 1) level = 1;
        VehicleModel.ApplyManifest(this);
    }
    private static void Or(ref float v, float d) { if (!(v > 0f)) v = d; }

    public bool IsTrailer => kind == "trailer";
    public bool IsBike => kind == "bike";
    public bool Open => kind == "bike" || kind == "tuktuk";
    public string Name => Loc.IsArabic ? (Regions.IsEgypt && !string.IsNullOrEmpty(nameArEgypt) ? nameArEgypt : string.IsNullOrEmpty(nameAr) ? nameEn : nameAr) : nameEn;
    public string Info => Loc.IsArabic && !string.IsNullOrEmpty(infoAr) ? infoAr : infoEn;
    public bool SoldIn(string region) => sale && price > 0 && Lists(regions, region);
    public bool DrivesIn(string region) => traffic > 0f && !IsTrailer && Lists(trafficRegions != null && trafficRegions.Length > 0 ? trafficRegions : regions, region);
    private static bool Lists(string[] list, string region) => list == null || list.Length == 0 || Array.IndexOf(list, region) >= 0;
    /// <summary>Repaint the model in this colour from the start (hex); empty = as it was made.</summary>
    public string paint;
    public Color? Paint { get { Color c; return !string.IsNullOrEmpty(paint) && ColorUtility.TryParseHtmlString(paint, out c) ? c : (Color?)null; } }
    public Color Colour { get { Color c; return ColorUtility.TryParseHtmlString(colour, out c) ? c : new Color(0.9f, 0.88f, 0.82f); } }
}

/// <summary>
/// Every vehicle the game knows, from the JSON files in Resources/Data/Vehicles (file-name order; a later file overrides an
/// entry with the same id). A new model needs one entry here and no code.
/// </summary>
public static class VehicleCatalogue
{
    [Serializable] private class FileData { public VehicleDef[] vehicles; }

    private static List<VehicleDef> all;
    private static Dictionary<string, VehicleDef> byId;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { all = null; byId = null; }

    private static void Ensure()
    {
        if (all != null) return;
        all = new List<VehicleDef>(); byId = new Dictionary<string, VehicleDef>();
        foreach (var f in DataPacks.LoadAs<FileData>("Vehicles"))
        {
            if (f.vehicles == null) continue;
            foreach (var d in f.vehicles)
            {
                if (d == null || string.IsNullOrEmpty(d.id)) continue;
                d.Fill();
                if (byId.TryGetValue(d.id, out var old)) all[all.IndexOf(old)] = d; else all.Add(d);
                byId[d.id] = d;
            }
        }
        Prices.Bind("vehicles", all.ToArray(), d => d.price, (d, v) => d.price = d.sale ? Mathf.RoundToInt(v) : 0, d => "veh." + d.id);
    }

    public static IReadOnlyList<VehicleDef> All { get { Ensure(); return all; } }
    public static VehicleDef Find(string id) { Ensure(); return id != null && byId.TryGetValue(id, out var d) ? d : null; }

    /// <summary>What the dealer sells on a map, cheapest farm level first.</summary>
    public static List<VehicleDef> ForSale(string region)
    {
        var l = new List<VehicleDef>();
        foreach (var d in All) if (d.SoldIn(region)) l.Add(d);
        l.Sort((a, b) => a.level != b.level ? a.level.CompareTo(b.level) : a.price != b.price ? a.price.CompareTo(b.price) : string.CompareOrdinal(a.id, b.id));
        return l;
    }

    /// <summary>A vehicle for traffic slot <paramref name="seed"/> on a map: always the same one for the same seed (co-op, no popping on reload).</summary>
    public static VehicleDef TrafficPick(string region, int seed)
    {
        float sum = 0f;
        foreach (var d in All) if (d.DrivesIn(region)) sum += d.traffic;
        if (sum <= 0f) return null;
        uint h = (uint)seed * 2654435761u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
        float at = h % 10000u / 10000f * sum;
        VehicleDef last = null;
        foreach (var d in All)
        {
            if (!d.DrivesIn(region)) continue;
            last = d;
            at -= d.traffic;
            if (at < 0f) return d;
        }
        return last;
    }
}
