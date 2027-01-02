// Borrowing an NPC's car: ask, drive, park, save / load, bring back or leave, co-op, traffic stops, no leaks.
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

static class BorrowTests
{
    static float Flat(Vector3 a, Vector3 b) { var d = a - b; d.y = 0f; return d.magnitude; }
    static int Cars => UnityEngine.Object.FindObjectsByType<CatalogueVehicle>(FindObjectsSortMode.None).Count(c => c.Uid == BorrowedCar.Uid);
    static Transform Player => UnityEngine.Object.FindAnyObjectByType<StarterAssets.StarterAssetsInputs>().transform;
    static void Step(float s = 0.6f) => FakeEngine.Run(s, 0.05f);

    static TrafficVehicle Parked(string id, Vector3 at)
    {
        var holder = new GameObject("street");
        var t = TrafficVehicle.Create(holder.transform, VehicleCatalogue.Find(id), new Color(0.5f, 0.12f, 0.08f));
        t.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 40f, 0f));
        return t;
    }

    // the neighbours' cars: one near the start, the places and every station; borrowed once, never doubled
    static void Neighbours(BorrowedCar b, OpenWorld w, Transform player, string name)
    {
        if (name == "Delta") { PlaythroughTests.NewFarm("nile_delta", Career.Start.NewFarmer, 3); Step(2f); if (!w.IsBuilt || !w.Layout.Delta) { w.BuildWorld(); Step(1f); } player = Player; }
        var nb = NeighbourCars.Instance; nb.Plan(w); var L = w.Layout;
        var missing = L.Fuels.Select(f => f.id).Concat(L.Pois.Where(p => p.kind != PoiKind.Farm && p.kind != PoiKind.Dealer).Select(p => p.id)).Where(id => !nb.Spots.Any(s => s.at == id)).ToList();
        var farm = nb.Spots.FirstOrDefault(s => s.at == "farm");
        Vector3 gate = L.Pois[L.FarmPoi].pos;
        T.Check($"Borrow {name}: a car near the start, the places and every station", farm != null && Flat(farm.tries[0].p, gate) < 300f && missing.Count <= 2, (farm == null ? "none" : Flat(farm.tries[0].p, gate) + " m") + " missing " + string.Join(",", missing));
        if (farm == null) return;
        player.position = w.OnGround(farm.tries[0].p + new Vector3(15f, 0f, 0f)); nb.Keep();
        var t = farm.car == null ? null : farm.car.GetComponent<TrafficVehicle>();
        T.Check($"Borrow {name}: it stands there with its owner", t != null && farm.car.transform.Find("Neighbour") != null);
        if (t == null) return;
        player.position = farm.p + t.transform.right * (t.Def.width * 0.5f + 1.2f); b.Look(player); b.Ask(); if (!b.Lent) { b.Look(player); b.Ask(); } Step();
        nb.Keep();
        T.Check($"Borrow {name}: borrowed from the neighbour, not doubled", b.Lent && Cars == 1 && farm.car == null, b.Lent + " " + Cars);
        b.End(false); player.position = w.OnGround(farm.p + new Vector3(15f, 0f, 0f)); Step(0.1f); nb.Keep();
        T.Check($"Borrow {name}: and it is the neighbour's again afterwards", Cars == 0 && farm.car != null);
        // how often the traffic itself passes at midday (information)
        Pass(L, name, "gate", gate); Pass(L, name, "town", L.Poi("town").arrival); Pass(L, name, "station", L.Fuels[0].pos); Pass(L, name, "station2", L.Fuels[3].pos);
        Console.WriteLine($"  METRIC {name}: {nb.Spots.Count} parked spots");
    }

    static void Pass(WorldLayout L, string name, string at, Vector3 p)
    {
        var sim = new TrafficSim(L, 5); int want = Mathf.RoundToInt(12 * TrafficSim.Density(13.5f)), gap = 0, worst = 0, seconds = 0;
        for (int i = 0; i < 900; i++) { sim.Populate(p, want); for (int k = 0; k < 20; k++) sim.Step(0.05f, p); bool near = sim.Cars.Any(c => Flat(c.pos, p) < 60f); if (near) { seconds++; gap = 0; } else worst = Math.Max(worst, ++gap); }
        Console.WriteLine($"  METRIC {name} {at}: a car within 60 m {seconds} of 900 s, longest gap {worst} s ({want} cars)");
    }

    public static void Run()
    {
        Console.WriteLine("Borrowed car");
        var events = EventDirector.RandomEventsEnabled; EventDirector.RandomEventsEnabled = false;
        PlaythroughTests.Boot(); PlaythroughTests.NewFarm("najd", Career.Start.NewFarmer, 3);
        var intro = UnityEngine.Object.FindAnyObjectByType<StoryIntro>();
        if (intro != null) typeof(StoryIntro).GetMethod("Close", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(intro, null);
        Step(3f); Loc.SetLanguage(Language.English);
        int e0 = FakeEngine.Errors.Count;
        var w = OpenWorld.Instance; if (!w.IsBuilt) { w.BuildWorld(); Step(1f); }
        var b = BorrowedCar.Instance; var eco = EconomyManager.Instance; eco.AddMoney(5000);
        T.Check("Borrow: ready in the world", b != null && w.IsBuilt);
        if (b == null) return;
        var player = Player; var home = player.position;
        var spot = w.OnGround(home + new Vector3(30f, 0f, 30f));

        var src = Parked("sedan_family", spot);
        player.position = spot + src.transform.right * (src.Def.width * 0.5f + 1.2f);
        b.Look(player);
        T.Check("Borrow: the button shows beside a standing car", BorrowedCar.Prompt != null && BorrowedCar.Prompt.Contains("Borrow the car"), BorrowedCar.Prompt);
        T.Check("Borrow: buses and the microbus are not lent", !BorrowedCar.Borrowable(VehicleCatalogue.Find("school_bus")) && !BorrowedCar.Borrowable(VehicleCatalogue.Find("microbus")));
        b.Ask(); Step();
        var car = b.Car;
        T.Check("Borrow: the same model stands there, drivable, little fuel", car != null && car.Def.id == "sedan_family" && Cars == 1 && Flat(car.transform.position, spot) < 1f && car.Fuel > 1f && car.Fuel < car.fuelCapacity * 0.5f, car == null ? "none" : car.Fuel + "");
        T.Check("Borrow: the lender's drawn car is put away, not doubled", src == null || !src.gameObject.activeInHierarchy);
        T.Check("Borrow: the owner stands aside", b.Owner != null && Flat(b.Owner.position, spot) > 1.5f && Flat(b.Owner.position, spot) < 12f);
        T.Check("Borrow: not in the garage, so never sold or leased", !VehicleGarage.Instance.StateString().Contains(BorrowedCar.Uid));
        T.Check("Borrow: one at a time, a second asker is told", b.Lend(b.Record) == "A borrowed car is already out" && Cars == 1);

        car.Interact(); Step();
        T.Check("Borrow: it is driven like any vehicle", Vehicle.Current == car);
        car.RescueTo(w.OnGround(spot + new Vector3(90f, 0f, 0f)), 90f); Step();
        b.Keep(0.5f);
        var at = car.transform.position;
        T.Check("Borrow: the saved line follows the car", SaveData.GetString(BorrowedCar.Key, "").Split('|')[9] == "1");
        var day = typeof(BorrowedCar).GetMethod("OnDay", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        day.Invoke(b, new object[] { 2 });
        T.Check("Borrow: sleeping does not take it from under the driver", b.Car == car && Vehicle.Current == car);

        // a reload: the world's objects go, the saved line stays
        car.Exit(); Step(0.1f);
        car.gameObject.SetActive(false); UnityEngine.Object.Destroy(car.gameObject); Step(0.1f);
        b.Sync(); b.Sync(); Step();
        T.Check("Borrow: after a load it is back once, where it was left", Cars == 1 && b.Car != null && Flat(b.Car.transform.position, at) < 1.5f, Cars + "");
        T.Check("Borrow: the player is not stuck in it", Vehicle.Current == null && player.gameObject.activeSelf);
        car = b.Car;
        car.Interact(); Step(0.2f);
        var town = WorldMap.Instance.NearestTown(car.transform.position);
        bool went = town != null && WorldMap.Instance.GoToTown(); Step(2f);
        T.Check("Borrow: fast travel to town brings it along", went && Vehicle.Current == car && Flat(car.transform.position, town.arrival) < 45f);

        // bring it back
        int money = eco.Money;
        car.RescueTo(w.OnGround(spot), 40f); Step(0.2f); car.Exit(); Step(1.2f);
        T.Check("Borrow: brought back, thanked and gone", !b.Lent && Cars == 0 && b.Owner == null && eco.Money == money + BorrowedCar.Thanks && SaveData.GetInt(BorrowedCar.ThanksKey, 0) == 1, eco.Money - money + " " + Cars);
        T.Check("Borrow: the fee is small and never below zero money", BorrowedCar.Fee(100, 1f, 10) == 10 && BorrowedCar.Fee(0, 0f, 500) == 0 && BorrowedCar.Fee(3, 0.01f, 0) == 0 && BorrowedCar.Fee(1000, 1f, 99999) == BorrowedCar.FeeMost);

        // leave it far away
        var line = BorrowedCar.Line(w.BuiltRegion, VehicleCatalogue.Find("pickup_double"), null, spot, 0f);
        b.Lend(line); Step();
        player.position = w.OnGround(spot + new Vector3(0f, 0f, 400f));
        b.Keep(BorrowedCar.AwaySeconds - 1f); bool still = b.Lent;
        b.Keep(2f);
        T.Check("Borrow: left out of sight, the owner fetches it after a while", still && !b.Lent && Cars == 0);
        b.Lend(line); Step(); day.Invoke(b, new object[] { 3 });
        T.Check("Borrow: a car left overnight is fetched", !b.Lent && Cars == 0);

        // a few say no, never twice running, never to somebody low on fuel
        var last = typeof(BorrowedCar).GetField("refusedLast", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        SaveData.SetInt(BorrowedCar.ThanksKey, 0);
        bool was = false, twice = false; int no = 0;
        for (int i = 1; i <= 40; i++) { bool r = b.Refuses(i); twice |= r && was; was = r; if (r) no++; last.SetValue(b, r); }
        T.Check("Borrow: some are in a hurry, never two in a row", no > 0 && no < 12 && !twice, no + "");
        last.SetValue(b, false);
        float fuel = FarmTruck.Instance.Fuel; T.SetProp(FarmTruck.Instance, "Fuel", 1f);
        T.Check("Borrow: nobody says no to someone low on fuel", !b.Refuses(3));
        T.SetProp(FarmTruck.Instance, "Fuel", fuel);

        // co-op: a guest draws what the host says and saves nothing
        NetSession.Holding = true;
        var section = new BorrowSection();
        section.Apply(line); section.Apply(line); Step(0.2f);
        T.Check("Borrow: a guest sees the host's borrowed car once", Cars == 1 && SaveData.GetString(BorrowedCar.Key, "") == "");
        section.Apply(""); Step(0.2f);
        T.Check("Borrow: and it leaves the guest's world with it", Cars == 0);
        NetSession.Holding = false;

        // traffic: a moving car stops for somebody beside it, then goes on
        player.position = home; Step(6f);
        var traffic = WorldTraffic.Instance; var sim = traffic.Sim;
        var moving = sim.Cars.FirstOrDefault(c => c.speed > 1f);
        if (moving != null)
        {
            moving.hold = 8f; for (int i = 0; i < 130; i++) sim.Step(0.05f, moving.pos);
            T.Check("Borrow: a car of the traffic stops when asked to", moving.speed < 0.1f, moving.speed + "");
            for (int i = 0; i < 160; i++) sim.Step(0.05f, moving.pos);
            T.Check("Borrow: and drives on if nobody asks", moving.speed > 0.3f, moving.speed + "");
            int n = sim.Cars.Count; traffic.Take(moving);
            for (int i = 0; i < 20 && sim.Cars.Count < n; i++) sim.Populate(home, n);
            T.Check("Borrow: the traffic fills up again", sim.Cars.Count >= n && !sim.Cars.Contains(moving), sim.Cars.Count + " / " + n);
        }
        else T.Check("Borrow: there is traffic to try", false, sim.Cars.Count + "");

        // a hundred times over
        Step(1f);
        int vehicles = UnityEngine.Object.FindObjectsByType<Vehicle>(FindObjectsSortMode.None).Length;
        int owners = UnityEngine.Object.FindObjectsByType<BorrowedCar>(FindObjectsSortMode.None).Length;
        for (int i = 0; i < 100; i++) { b.Lend(line); FakeEngine.Tick(0.05f); b.End(false); FakeEngine.Tick(0.05f); }
        T.Check("Borrow: 100 borrow and return cycles leave nothing behind", Cars == 0 && b.Owner == null && b.Car == null && owners == 1 && UnityEngine.Object.FindObjectsByType<Vehicle>(FindObjectsSortMode.None).Length == vehicles && b.transform.Find("Car owner") == null, vehicles + "");

        // waving and the horn stop a car on its way
        var coming = sim.Cars.FirstOrDefault(c => c.speed > 3f && !c.waited);
        if (coming != null)
        {
            player.position = w.OnGround(coming.pos + Quaternion.Euler(0f, coming.yaw, 0f) * new Vector3(2f, 0f, 25f));
            b.Look(player);
            bool shown = BorrowedCar.Prompt != null && BorrowedCar.Prompt.Contains("Wave");
            b.Wave();
            T.Check("Borrow: a wave stops a car on its way", shown && coming.hold > 10f, BorrowedCar.Prompt + " " + coming.hold);
        }
        else T.Check("Borrow: a car to wave at", false, sim.Cars.Count + "");
        var honked = sim.Cars.FirstOrDefault(c => c.speed > 3f && !c.waited);
        if (honked != null)
        {
            var truck = FarmTruck.Instance; truck.RescueTo(w.OnGround(honked.pos + Quaternion.Euler(0f, honked.yaw, 0f) * new Vector3(4f, 0f, 20f)), honked.yaw);
            truck.Interact(); Step(0.1f); truck.SetHorn(true); truck.SetHorn(false);
            T.Check("Borrow: so does the horn", sim.Cars.Any(c => c.waited && c.hold > 10f && Flat(c.pos, truck.transform.position) < 40f));
            truck.Exit(); Step(0.1f);
        }

        Neighbours(b, w, player, "Najd");
        Neighbours(b, w, player, "Delta");
        PlaythroughTests.NewFarm("najd", Career.Start.NewFarmer, 3); Step(1f); player = Player;

        b.Lend(line); Step(); GameEvents.RaiseNewGameStarted(); Step();
        T.Check("Borrow: a new game starts without it", !b.Lent && Cars == 0);
        T.Check("Borrow: no errors", FakeEngine.Errors.Count == e0, string.Join(" | ", FakeEngine.Errors.Skip(e0).Take(3)));
        EventDirector.RandomEventsEnabled = events;
    }
}
