// "Go to nearest town": both maps, on foot and in a vehicle with its trailer; arrives on free ground.
using System;
using System.Linq;
using UnityEngine;

static class TownTravelTests
{
    public static void Run()
    {
        Console.WriteLine("Nearest town");
        var events = EventDirector.RandomEventsEnabled; EventDirector.RandomEventsEnabled = false;
        foreach (var region in new[] { "nile_delta", "najd" }) Map(region);   // najd last: later sections expect the home map
        PlaythroughTests.Boot(); PlaythroughTests.NewFarm("najd", Career.Start.NewFarmer, 3); FakeEngine.Run(3f, 0.1f);
        EventDirector.RandomEventsEnabled = events;
    }

    static float Flat(Vector3 a, Vector3 b) { var d = a - b; d.y = 0f; return d.magnitude; }

    static bool Free(Vector3 at, float radius, GameObject own)
    {
        var mine = own.GetComponentsInChildren<Collider>().Where(c => c.enabled).ToArray();
        foreach (var c in mine) c.enabled = false;
        bool free = StuckRescue.Clear(at, radius);
        foreach (var c in mine) c.enabled = true;
        return free;
    }

    static void Map(string region)
    {
        PlaythroughTests.Boot(); PlaythroughTests.NewFarm(region, Career.Start.NewFarmer, 3);
        var intro = UnityEngine.Object.FindAnyObjectByType<StoryIntro>();
        if (intro != null) typeof(StoryIntro).GetMethod("Close", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(intro, null);
        FakeEngine.Run(3f, 0.1f); Loc.SetLanguage(Language.English); int e0 = FakeEngine.Errors.Count;
        var N = "Town (" + region + ")";
        var map = WorldMap.Instance; var w = OpenWorld.Instance; var eco = EconomyManager.Instance; eco.AddMoney(100000);
        var player = UnityEngine.Object.FindAnyObjectByType<StarterAssets.StarterAssetsInputs>().transform;

        var first = map.NearestTown(player.position);
        string line = map.TownLine();
        T.Check(N + ": names the town, distance and fee", first != null && WorldMap.IsTown(first) && line.Contains(first.nameEn) && line.Contains("m - ") && (line.Contains("SAR") || line.Contains("EGP")), line);
        if (first == null) return;
        var mark = map.Entries.First(p => !WorldMap.IsTown(p));
        map.SetWaypoint(mark.pos, mark);
        int m0 = eco.Money, fee = map.Fee(first, player.position);  
        bool went = map.GoToTown(); FakeEngine.Run(1.5f, 0.05f);
        T.Check(N + ": on foot it arrives at the town, unvisited or not", went && Flat(player.position, first.arrival) < 40f && eco.Money <= m0 - fee + 100000, went + " " + Flat(player.position, first.arrival));
        T.Check(N + ": on foot on the ground, not inside anything", Mathf.Abs(player.position.y - w.GroundY(player.position)) < 0.6f && Free(player.position, 0.35f, player.gameObject), player.position.y + " / " + w.GroundY(player.position));
        T.Check(N + ": the mission marker stays", map.WaypointPoi == mark);
        var next = map.NearestTown(player.position);
        T.Check(N + ": already in town, the next one is offered", next != null && next != first, next?.nameEn);

        // in the truck, a trailer behind it
        Vehicle v = FarmTruck.Instance != null && FarmTruck.Instance.CanTow ? (Vehicle)FarmTruck.Instance : Tractor.Instance;
        var def = VehicleCatalogue.All.FirstOrDefault(d => d.IsTrailer);
        v.Interact(); FakeEngine.Run(0.5f, 0.05f);
        VehicleTrailer trailer = null;
        T.Check(N + ": there is a vehicle and trailer to try", v.CanTow && def != null);
        if (v.CanTow && def != null) { trailer = VehicleTrailer.Create(def, "town_test", v.TowPoint, v.Yaw); trailer.PlaceBehind(v.TowPoint, v.Yaw); v.ToggleTrailer(); T.Check(N + ": trailer hitched", v.Trailer == trailer); }
        v.Cargo["wheat"] = 50f;
        var to = map.NearestTown(v.transform.position);
        went = to != null && map.GoToTown(); FakeEngine.Run(2f, 0.05f);
        T.Check(N + ": in a vehicle it comes along with its load", went && Vehicle.Current == v && Flat(v.transform.position, to.arrival) < 45f && v.Cargo["wheat"] == 50f, went + " " + (to == null ? "-" : Flat(v.transform.position, to.arrival).ToString()));
        // outside the home map the stand-in engine has no tile colliders, so the height it can judge is the vehicle's own ground ray
        float above = v.transform.position.y - Build.GroundY(v.transform.position);
        T.Check(N + ": the vehicle stands on the ground, upright, clear of things", above > -0.2f && above < 2f && v.transform.up.y > 0.9f && Free(w.OnGround(v.transform.position), 1.2f, trailer != null ? Both(v, trailer) : v.gameObject), above + " up " + v.transform.up.y);
        if (trailer != null) T.Check(N + ": the trailer is behind it", v.Trailer == trailer && Flat(trailer.transform.position, v.transform.position) < 10f, Flat(trailer.transform.position, v.transform.position) + "");

        var story = StoryManager.Instance;
        T.Set(story, "<TimeLeft>k__BackingField", 60f);
        T.Check(N + ": blocked during a timed mission, with the reason", !map.GoToTown() && map.FastTravelBlock(map.NearestTown(v.transform.position), false) == "Finish the timed task first");
        T.Set(story, "<TimeLeft>k__BackingField", -1f);
        v.Exit();
        T.Check(N + ": no errors", FakeEngine.Errors.Count == e0, string.Join(" | ", FakeEngine.Errors.Skip(e0).Take(3)));
    }

    static GameObject Both(Vehicle v, VehicleTrailer t) { t.transform.SetParent(v.transform, true); return v.gameObject; }
}
