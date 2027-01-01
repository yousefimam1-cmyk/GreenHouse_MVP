// "Go to nearest town": both maps, on foot and in a vehicle with its trailer; arrives on free ground.
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

static class TownTravelTests
{
    public static void Run()
    {
        Console.WriteLine("Nearest town");
        var events = EventDirector.RandomEventsEnabled; EventDirector.RandomEventsEnabled = false;
        foreach (var region in new[] { "najd", "nile_delta" }) Map(region);
        Companions(); NoMoney(); Button(); Guest();
        // the Egypt map has its own prices, units and mission chain: later sections expect the home map
        Home("najd");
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
        Home(region); int e0 = FakeEngine.Errors.Count;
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

    static void Home(string region)
    {
        PlaythroughTests.Boot(); PlaythroughTests.NewFarm(region, Career.Start.NewFarmer, 3);
        var intro = UnityEngine.Object.FindAnyObjectByType<StoryIntro>();
        if (intro != null) typeof(StoryIntro).GetMethod("Close", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(intro, null);
        FakeEngine.Run(3f, 0.1f); Loc.SetLanguage(Language.English);
    }

    static Transform Player => UnityEngine.Object.FindAnyObjectByType<StarterAssets.StarterAssetsInputs>().transform;

    static void Companions()
    {
        Home("najd"); int e0 = FakeEngine.Errors.Count;
        var map = WorldMap.Instance; var player = Player; EconomyManager.Instance.AddMoney(100000);
        var horse = UnityEngine.Object.FindObjectsByType<Actor>(FindObjectsSortMode.None).FirstOrDefault(a => a.Body != null && a.Body.Species.id == "horse");
        if (player.GetComponent<StarterAssets.FirstPersonController>() == null) player.gameObject.AddComponent<StarterAssets.FirstPersonController>();
        var pets = new[] { Actor.Spawn("dog", 0.9f, false, ActorMode.FollowPlayer, player.position + Vector3.right * 2f), Actor.Spawn("cat", 0.55f, false, ActorMode.FollowPlayer, player.position - Vector3.right * 2f) };
        bool up = horse != null && AnimalRide.Mount(horse); FakeEngine.Run(0.6f, 0.05f);
        T.Check("Town on a horse: mounted, with two pets following", up && AnimalRide.Riding);
        var to = map.NearestTown(player.position);
        bool went = map.GoToTown(); FakeEngine.Run(1.5f, 0.05f);
        T.Check("Town on a horse: rider and horse arrive together", went && AnimalRide.Riding && Flat(player.position, to.arrival) < 40f && Flat(horse.transform.position, player.position) < 1f, went + " " + Flat(player.position, to.arrival) + " horse " + (horse != null ? Flat(horse.transform.position, player.position) : -1f));
        T.Check("Town with pets: both pets come along", pets.All(a => Flat(a.transform.position, player.position) < 8f), string.Join(", ", pets.Select(a => Flat(a.transform.position, player.position).ToString("F1"))));
        AnimalRide.Instance.Dismount(); FakeEngine.Run(1f, 0.05f);
        T.Check("Town on a horse: no errors", FakeEngine.Errors.Count == e0, string.Join(" | ", FakeEngine.Errors.Skip(e0).Take(3)));
    }

    static void NoMoney()
    {
        Home("najd"); var map = WorldMap.Instance; var player = Player; var eco = EconomyManager.Instance;
        var to = map.NearestTown(player.position);
        eco.AddMoney(map.Fee(to, player.position) - 1 - eco.Money); int m0 = eco.Money;
        T.Check("Town without the fee: the button says it costs nothing", map.TownLine().EndsWith(" - 0 " + Loc.Raw("SAR")), map.TownLine());
        bool went = map.GoToTown(); FakeEngine.Run(1f, 0.05f);
        T.Check("Town without the fee: goes for free, money untouched", went && eco.Money == m0 && Flat(player.position, to.arrival) < 40f, went + " " + m0 + " -> " + eco.Money);
        eco.AddMoney(-eco.Money); to = map.NearestTown(player.position);
        went = map.GoToTown(); FakeEngine.Run(1f, 0.05f);
        T.Check("Town with no money at all: still goes", went && eco.Money == 0 && Flat(player.position, to.arrival) < 40f, went + " " + eco.Money);
    }

    // the phone: the full map's bottom bar button and the pause menu row, both tapped
    static void Button()
    {
        Home("najd"); var map = WorldMap.Instance; var player = Player; EconomyManager.Instance.AddMoney(100000);
        var to = map.NearestTown(player.position);
        Minimap.Instance.SetFull(true); FakeEngine.Run(0.6f, 0.1f);
        var bar = UnityEngine.Object.FindObjectsByType<MenuClick>(FindObjectsSortMode.None).FirstOrDefault(c => c.gameObject.activeInHierarchy && c.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true).Any(t => t.text.Contains("Nearest town")));
        T.Check("Town button: on the full map's bar, naming the town", bar != null && bar.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true).Any(t => t.text.Contains(to.nameEn)));
        bar?.OnPointerClick(new UnityEngine.EventSystems.PointerEventData()); FakeEngine.Run(1f, 0.05f);
        T.Check("Town button: a tap travels and closes the map", bar != null && !Minimap.Instance.FullOpen && Flat(player.position, to.arrival) < 40f, Flat(player.position, to.arrival) + "");

        // a phone has no key bar: the map has its own button, beside fast travel
        var old = TouchControls.Instance; int w = Screen.width, h = Screen.height; float dpi = Screen.dpi; var kb = Keyboard.current;
        TouchInput.Begin(true); Screen.width = 2400; Screen.height = 1080; Screen.dpi = 420; Screen.FakeSafe = new Rect(96f, 48f, 2304f, 1032f); TouchControls.ForceShow = true;
        var tc = new GameObject("TownTouch").AddComponent<TouchControls>(); tc.TestFingers = new List<Finger>();
        Action<Finger[]> frame = f => { tc.TestFingers.AddRange(f); InputSystem.FakeUpdate(TouchKeys.Device); FakeEngine.Tick(0.02f); };
        try
        {
            to = map.NearestTown(player.position);
            Minimap.Instance.SetFull(true); for (int i = 0; i < 40; i++) frame(new Finger[0]);
            bool there = tc.Mode == TouchMode.Map && tc.Layout.Buttons.Contains(TouchButton.Town);
            T.Check("Town touch button: on the phone's full map", there, tc.Mode + "");
            if (there)
            {
                var c = tc.Layout.Get(TouchButton.Town).Center;
                frame(new[] { new Finger(901, c, FingerPhase.Down) }); frame(new Finger[0]); frame(new[] { new Finger(901, c, FingerPhase.Up) });
                for (int i = 0; i < 60; i++) frame(new Finger[0]);
                T.Check("Town touch button: one tap travels", !Minimap.Instance.FullOpen && Flat(player.position, to.arrival) < 40f, Flat(player.position, to.arrival) + "");
            }
        }
        finally
        {
            TouchControls.ForceShow = false; UnityEngine.Object.Destroy(tc.gameObject); TouchInput.Begin(false);
            Screen.width = w; Screen.height = h; Screen.dpi = dpi; Screen.FakeSafe = null; Keyboard.current = kb;
            typeof(TouchControls).GetProperty("Instance").SetValue(null, old); SettingsApplier.ApplyNow(); FakeEngine.Tick(0.02f);
        }
    }

    // a co-op guest: only this player (and what he drives) moves, and the farm's money is the host's
    static void Guest()
    {
        Home("najd"); var map = WorldMap.Instance; var eco = EconomyManager.Instance; eco.AddMoney(100000);
        Vehicle truck = FarmTruck.Instance, other = Tractor.Instance;
        var net = new TestBackend { mode = NetMode.Client, localId = 20 }; NetSession.Register(net);
        try
        {
            int e0 = FakeEngine.Errors.Count, m0 = eco.Money;
            truck.Interact(); FakeEngine.Run(0.3f, 0.05f);
            Vector3 stays = other.transform.position; var to = map.NearestTown(truck.transform.position);
            bool went = map.GoToTown(); FakeEngine.Run(1f, 0.05f);
            var pose = MultiplayerManager.Instance.LocalPose();
            T.Check("Town as a guest: the guest and their vehicle move", went && Vehicle.Current == truck && truck.IsDriving && !truck.RemoteDriven && Flat(pose.position, to.arrival) < 45f && pose.vehicle == NetIds.Of(truck), went + " " + Flat(pose.position, to.arrival));
            T.Check("Town as a guest: nothing else moves, no money changes, nothing is asked of the host to move", Flat(other.transform.position, stays) < 0.5f && eco.Money == m0 && !net.Sent.Any(x => x.msg.StartsWith(NetProtocol.Action)));
            truck.Exit();
            T.Check("Town as a guest: no errors", FakeEngine.Errors.Count == e0, string.Join(" | ", FakeEngine.Errors.Skip(e0).Take(3)));
        }
        finally { NetSession.Register(null); }
        // and on the host's machine, the truck a guest drives jumps to where the guest is
        Vector3 far = truck.transform.position + new Vector3(300f, 0f, 200f);
        truck.SetRemoteDriven(true); truck.ApplyRemotePose(far, 90f, 0f);
        T.Check("Town as a guest: the host's copy of the vehicle follows the jump", Flat(truck.transform.position, far) < 1f, Flat(truck.transform.position, far) + "");
        truck.SetRemoteDriven(false);
    }

    static GameObject Both(Vehicle v, VehicleTrailer t) { t.transform.SetParent(v.transform, true); return v.gameObject; }
}
