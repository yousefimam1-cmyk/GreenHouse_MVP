#if UNITY_5_3_OR_NEWER
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Scenarios "homes" (Najd) and "homes_delta": knock at a door, take a family's mission from the page, do it with the keys, get thanked.
/// The long ways between the places are robot help (noted); the last metres, every [E], the ride, the drive, the camera and the fox are played.</summary>
public partial class SladePlaytest
{
    private static HomeMissions Hm => HomeMissions.Instance;
    private static StoryManager St => StoryManager.Instance;
    private static string HomeNear(Vector3 p) => OpenWorld.Instance.Homes.OrderBy(h => Flat(h.door, p)).First().id;

    /// <summary>These families ask now: the ones before them count as helped (robot help).</summary>
    private void OpenHomes(params string[] ids)
    {
        string k = "mazraa.homes." + Regions.CurrentId + "."; foreach (var h in Hm.File.homes) { SaveData.SetInt(k + "done." + h.id, ids.Contains(h.id) ? 0 : 1); SaveData.SetInt(k + "rep." + h.id, ids.Contains(h.id) ? 0 : 2); }
        Hm.SendMessage("Load"); Note("robot help: the families before " + string.Join(", ", ids) + " count as helped");
    }

    private IEnumerator TakeHome(string id, string shot)
    {
        OpenWorld.Home h; Need(HomeMissions.Find(id, out h), "no house " + id); int n = Hm.Open.Count;
        yield return Teleport(h.Step(5f), 1f, "the house of " + HomeMissions.NameOf(id)); yield return Until(() => Hm.DoorsNear.ContainsKey(id) && Hm.Marks.ContainsKey(id), 20f, "door and mark of " + id);
        var door = Hm.DoorsNear[id].GetComponent<CozyProp>(); yield return GoTo(door, "door " + id); if (!canUse) Fail("no [E] prompt at the door " + id); yield return Shot(shot + "_door"); Note("prompt: " + Snip(InteractionController.CurrentPrompt)); yield return Press(Key.E); yield return Real(0.8f);
        Need(Hm.Panel.IsOpen && Hm.Panel.LastText.Contains("[1]"), "knocking at " + id + " offers nothing: " + Hm.Panel.LastText); yield return Shot(shot + "_asks");
        yield return Tap(Key.Digit1); yield return Game(1f); Need(Hm.EntryOf(id) != null && Hm.Open.Count == n + 1, id + " not taken"); Hm.Track(id); yield return Game(1f); Note("HUD: " + St.WhoWaits());
    }

    private IEnumerator TalkOut(string shot)
    {
        yield return Until(() => St.Talking, 10f, "the talk"); yield return Real(0.5f); yield return Shot(shot);
        for (int i = 0; i < 8 && St.Talking; i++) yield return Tap(Key.Enter, 0.5f); Need(!St.Talking, "the talk does not end");
    }

    private IEnumerator Thanked(string id, string shot, int money)
    {
        if (Hm.EntryOf(id) != null && !St.Talking)
        {
            OpenWorld.Home h; HomeMissions.Find(id, out h); if (Flat(Body.position, h.door) > 40f) yield return Teleport(h.Step(5f), 1f, "back to " + HomeMissions.NameOf(id));
            yield return Until(() => St.Things.Count > 0 && St.Things[0] != null, 20f, "somebody at the door"); yield return Use(St.Things[0].GetComponent<CozyProp>(), "the one who waits at " + id);
        }
        yield return TalkOut(shot + "_thanks"); yield return Game(0.6f); yield return Shot(shot + "_done");
        Expect(Hm.EntryOf(id) == null && HomeMissions.Helped(id), id + " is not finished"); Expect(Money > money, "no pay from " + id); Note(id + " done: +" + (Money - money) + ", reputation " + HomeMissions.Rep(id));
    }

    private IEnumerator UseThings(string name, string shot)
    {
        var s = St.Step; int guard = 0; bool first = true;
        while (St.Step == s && guard++ < 14)
        {
            yield return Until(() => St.Step != s || (St.Things.Count > 0 && St.Things[0] != null), 15f, name); if (St.Step != s) break; var t = St.Things[0].GetComponent<CozyProp>();
            yield return GoTo(t, name); if (!canUse) Fail("no [E] prompt at " + name); if (first) { yield return Shot(shot); Note("prompt: " + Snip(InteractionController.CurrentPrompt)); first = false; }
            yield return Press(Key.E); yield return Game(0.5f);
        }
        Need(St.Step != s, name + " does not end");
    }

    private IEnumerator HomeStart() { yield return CloseAll(); EventDirector.RandomEventsEnabled = false; var c = WorldClock.Instance; c.ApplyRemote(c.Day, 0.3f, Weather.Sunny); yield return Until(() => Hm != null && OpenWorld.Instance.IsBuilt && OpenWorld.Instance.Homes.Count > 0, 60f, "the houses"); Note(OpenWorld.Instance.Homes.Count + " houses, " + Hm.File.homes.Length + " families"); }

    private IEnumerator HomeListBody()
    {
        yield return Tap(Key.P, 0.8f); Need(GameMenu.IsOpen, "no pause menu"); GameMenu.Instance.OpenFarmActions(); yield return Real(0.8f); yield return Pick("Neighbours"); yield return Real(0.8f);
        Need(Hm.Panel.IsOpen, "the list page did not open"); yield return Shot("neighbours_list"); yield return Tap(Key.Escape); yield return CloseAll();
        yield return Tap(Key.N, 1.5f); yield return Shot("map_with_marks", 4, false); yield return Tap(Key.N, 0.6f); yield return CloseAll();
    }

    private IEnumerator HomeBring(string id, string good, float amount)
    { int m = Money; yield return TakeHome(id, "bring"); EconomyManager.Instance.AddGood(good, amount); Note("robot help: " + amount + " " + good + " in the store"); yield return Until(() => St.Things.Count > 0, 15f, "the one who waits"); yield return Use(St.Things[0].GetComponent<CozyProp>(), "give at " + id); yield return Thanked(id, "bring", m); }
    private IEnumerator HomeWork(string id, string shot)
    { int m = Money; yield return TakeHome(id, shot); yield return UseThings(shot + " at " + id, shot + "_work"); yield return Shot(shot + "_finished_work"); yield return Thanked(id, shot, m); }
    private IEnumerator HomeAnimal(string id)
    {
        int m = Money; yield return TakeHome(id, "animal"); yield return Until(() => St.Things.Count > 0, 20f, "the lost animal"); yield return Use(St.Things[0].GetComponent<CozyProp>(), "lost animal"); yield return Game(2f); Need(St.AnimalFollows, "it does not follow"); yield return Shot("animal_follows");
        OpenWorld.Home h; HomeMissions.Find(id, out h); yield return Teleport(h.Step(24f), 2f, "24 m from " + id); yield return Walk(h.Step(2f), 3f, 40f); yield return Shot("animal_home"); yield return Until(() => St.Step != null && St.Step.kind == "talk", 15f, "the talk step"); yield return Thanked(id, "animal", m);
    }
    private IEnumerator HomeRace(string id)
    {
        int m = Money; yield return TakeHome(id, "race"); var horse = FindObjectsByType<Actor>(FindObjectsSortMode.None).FirstOrDefault(x => x.Body != null && x.Body.Species.id == "horse"); Need(horse != null, "no horse"); yield return Use(horse.GetComponent<CozyProp>(), "horse"); yield return Game(1f); Need(AnimalRide.Riding, "not riding"); yield return Shot("race_mounted");
        OpenWorld.Home h; HomeMissions.Find(id, out h); yield return Teleport(h.Step(9f), 2f, "the start at " + id); yield return Until(() => St.TimeLeft > 0f, 15f, "the race clock"); float all = St.TimeLeft; Note("race: " + Flat(Body.position, St.Target).ToString("F0") + " m in " + all.ToString("F0") + " s"); yield return Shot("race_start");
        for (int leg = 0; leg < 2; leg++) { var s = St.Step; float t0 = Time.time; yield return Gallop(St.Target, 12f, 150f); yield return Until(() => St.Step != s, 5f, "the end of leg " + leg); Expect(St.Step != null && (leg == 0 ? St.Step.back == 2 : St.Step.kind == "talk"), "the race was lost on leg " + leg); Note("leg " + leg + ": " + (Time.time - t0).ToString("F0") + " s"); yield return Shot("race_leg" + leg); }
        AnimalRide.Instance.Dismount(); yield return Game(1.2f); yield return Thanked(id, "race", m);
    }
    /// <summary>Straight on with W and Shift, the mouse on the light; round a tree when it does not go on.</summary>
    private IEnumerator Gallop(Vector3 to, float reach, float seconds)
    {
        Pace(0.04f, 15); float t0 = Time.time, moved = t0, said = t0; Vector3 last = Body.position; int side = 1;
        while (Time.time - t0 < seconds && Flat(Body.position, to) > reach)
        {
            var cam = Camera.main; Vector2 e = AimError(cam, new Vector3(to.x, cam.transform.position.y - 0.4f, to.z)); MouseMove(new Vector2(Mathf.Clamp(e.x * 0.3f / gainYaw, -150f, 150f), Mathf.Clamp(e.y * 0.2f / gainPitch, -60f, 60f)));
            Hold(Key.W, Mathf.Abs(e.x) < 60f); Hold(Key.LeftShift, Mathf.Abs(e.x) < 40f);
            if (Flat(Body.position, last) > 0.8f) { last = Body.position; moved = Time.time; } else if (Time.time - moved > 1.2f) { Key k = side > 0 ? Key.D : Key.A; side = -side; Hold(k, true); yield return Game(1.3f); Hold(k, false); moved = Time.time; }
            if (Time.time - said > 15f) { said = Time.time; Note("on the way: " + Flat(Body.position, to).ToString("F0") + " m left at " + V(Body.position)); }
            yield return null;
        }
        ReleaseAll(); yield return Frames(3);
    }
    private IEnumerator HomePhoto(string id)
    {
        int m = Money; yield return TakeHome(id, "photo"); yield return Teleport(St.Target, 4f, "the view"); yield return Tap(Key.F9, 1f); yield return Shot("photo_mode", 4, false); yield return Tap(Key.F12, 1f); yield return Tap(Key.F9, 1f); yield return Until(() => St.Step != null && St.Step.kind == "talk", 10f, "the photo to count"); yield return Thanked(id, "photo", m);
    }
    private IEnumerator HomeFetch(string id)
    {
        int m = Money; yield return TakeHome(id, "fetch"); yield return UseThings("the load", "fetch_load"); var truck = FarmTruck.Instance; OpenWorld.Home h; HomeMissions.Find(id, out h); Vector3 near = OpenWorld.Instance.Layout.Poi(h.place).arrival, dir = near - h.Step(); dir.y = 0f; dir.Normalize();
        truck.transform.SetPositionAndRotation(Build.OnGround(near + dir * 10f) + Vector3.up * truck.rideHeight, Quaternion.LookRotation(-dir)); Physics.SyncTransforms(); Note("robot help: the truck stands at the village gate"); yield return Teleport(truck.transform.position - truck.transform.right * 2.6f, 0.3f, "truck"); yield return Use(truck, "truck"); yield return Game(1f); Need(Vehicle.Current == truck, "not in the truck");
        var s = St.Step; yield return Drive(h.Step(5f), 11f, 60f, 5f); yield return Shot("fetch_arrives"); Expect(St.Step != s, "the load did not count, " + Flat(truck.transform.position, h.door).ToString("F0") + " m from the door"); yield return LeaveBody(); yield return Thanked(id, "fetch", m);
    }
    private IEnumerator HomeGuard(string id)
    {
        int m = Money; yield return TakeHome(id, "guard"); var c = WorldClock.Instance; c.ApplyRemote(c.Day, 0.56f, Weather.Sunny); Note("robot help: it is evening now"); var s = St.Step; yield return Game(1.5f); yield return Walk(St.Target, 2.5f, 20f); yield return Shot("guard_coop"); bool seen = false;
        for (int i = 0; i < 240 && St.Step == s; i++) { if (St.Fox != null) { if (!seen && Flat(St.Fox.transform.position, Body.position) < 12f) { seen = true; var f = St.Fox; yield return Aim(() => f != null ? f.transform.position + Vector3.up * 0.3f : St.Target, 4f, 30); yield return Shot("guard_fox"); } } yield return Game(0.4f); }
        Need(St.Step != s, "the foxes never came"); Expect(seen, "no fox was seen"); c.ApplyRemote(c.Day, 0.3f, Weather.Sunny); yield return Game(1f); yield return Thanked(id, "guard", m);
    }

    private IEnumerator Homes(bool delta)
    {
        yield return Step("homes_ready", 200f, HomeStart());
        if (!delta)
        {
            yield return Step("homes_list", 200f, HomeListBody());
            OpenHomes("old_village.0", "oasis.0", "n_alharbi.0", "n_abufahd.0", "old_village.6");
            yield return Step("home_bring", 500f, HomeBring("old_village.0", "eggs", 12f)); yield return Step("home_teach", 600f, HomeWork("old_village.6", "teach")); yield return Step("home_plant", 600f, HomeWork("oasis.0", "plant"));
            yield return Step("home_animal", 600f, HomeAnimal("n_alharbi.0")); yield return Step("home_race", 1200f, HomeRace("n_abufahd.0"));
        }
        else
        {
            OpenHomes("village.4", "village.5", "village.2", "barrage.0", "ezba.0");
            yield return Step("homes_list", 200f, HomeListBody());
            yield return Step("home_fix", 500f, HomeWork("village.4", "fix")); yield return Step("home_guard", 700f, HomeGuard("village.5")); yield return Step("home_photo", 500f, HomePhoto("barrage.0")); yield return Step("home_fetch", 800f, HomeFetch("village.2"));
        }
    }
}
#endif
