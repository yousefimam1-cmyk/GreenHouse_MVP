#if UNITY_5_3_OR_NEWER
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Scenario "ride_play": riding with real keys and mouse (nothing posed): getting on from each side, gaits, turns, backing up, walls, slopes,
/// lanes, vehicles and people, getting off in tight places. Every stretch is measured each frame and written as a note.</summary>
public partial class SladePlaytest
{
    private class RideLog
    {
        public float gap, sink, rise, yawRate, drift, inside, camJump, side, top; public int frames; public Vector3 from; public float seconds;
        public override string ToString() => "saddle gap " + gap.ToString("F2") + " m, feet under/over ground " + sink.ToString("F2") + "/" + rise.ToString("F2") + " m, turn " + yawRate.ToString("F0") + " deg/s, sideways " + (side * 100f).ToString("F0") + "%, nose or rump in a wall " + (inside * 100f).ToString("F0") + "%, camera jump " + camJump.ToString("F2") + " m, top " + top.ToString("F1") + " m/s, went " + drift.ToString("F2") + " m in " + seconds.ToString("F1") + " s";
    }
    private RideLog ride;
    private const int RideWalls = ~((1 << 8) | (1 << 7) | (1 << 6) | (1 << 4));
    private static bool InWall(Vector3 p) { foreach (var c in Physics.OverlapSphere(p, 0.12f, RideWalls, QueryTriggerInteraction.Ignore)) if (!(c is TerrainCollider) && c.bounds.max.y > p.y + 0.1f && !(c is CharacterController)) return true; return false; }

    /// <summary>Ride for some game seconds with whatever keys are down and measure.</summary>
    private IEnumerator RideFor(Transform m, float seconds, string what, float mouseX = 0f)
    {
        var b = Body; ride = new RideLog { from = b.position, seconds = seconds }; Pace(1f / 30f, 1000); float t0 = Time.time, sideways = 0f, moved = 0f; bool third = ThirdPersonView.Instance.IsThirdPerson; Need(Camera.main != null, "no camera while riding"); Vector3 lp = b.position, rel = Camera.main.transform.position - lp; int seen = 0; float ly = m.eulerAngles.y; var sp = m.GetComponent<global::AnimalBody>().Species;
        while (Time.time - t0 < seconds)
        {
            if (mouseX != 0f) MouseMove(new Vector2(mouseX, 0f));
            yield return null; if (m == null || Camera.main == null) Fail("horse or camera gone: " + what);
            // now: the player has moved this frame, the animal and the third person camera (LateUpdate) still stand where he was a frame ago
            float dt = Mathf.Max(0.001f, Time.deltaTime); Vector3 p = b.position, f = m.forward, c = Camera.main.transform.position - (third ? lp : p);
            ride.frames++; ride.gap = Mathf.Max(ride.gap, Flat(m.position + f * sp.rideBack, lp)); float g = Build.GroundNear(p, 1.0f, 3f).y - p.y; ride.sink = Mathf.Max(ride.sink, g); ride.rise = Mathf.Max(ride.rise, -g);
            ride.yawRate = Mathf.Max(ride.yawRate, Mathf.Abs(Mathf.DeltaAngle(ly, m.eulerAngles.y)) / dt); Vector3 pd = p - lp; pd.y = 0f; float s = Mathf.Abs(Vector3.Dot(pd, m.right)); sideways += s; moved += pd.magnitude; ride.top = Mathf.Max(ride.top, pd.magnitude / dt);
            if (seen++ > 1) ride.camJump = Mathf.Max(ride.camJump, (c - rel).magnitude); Vector3 up = Vector3.up * (sp.rideHeight * 0.75f); float nose = sp.halfLength * 0.95f; if (InWall(m.position + f * nose + up) || InWall(m.position - f * nose * 0.9f + up)) ride.inside += 1f;
            lp = p; rel = c; ly = m.eulerAngles.y;
        }
        ride.inside /= Mathf.Max(1, ride.frames); ride.side = moved > 0.3f ? sideways / moved : 0f; ride.drift = Flat(ride.from, b.position); Note(what + ": " + ride);
    }
    private IEnumerator RideKeys(Transform m, float seconds, string what, params Key[] keys) { foreach (var k in keys) Hold(k, true); yield return RideFor(m, seconds, what); foreach (var k in keys) Hold(k, false); }

    /// <summary>The nearest upright wall (or something whose name fits) around the player: a point in front of it and the way to it.</summary>
    private bool FindWall(Vector3 from, float reach, string name, out Vector3 at, out Vector3 toWall)
    {
        at = toWall = Vector3.zero; float best = 1e9f; RaycastHit h;
        for (float ring = 0f; ring < reach; ring += 9f) for (int i = 0; i < 24; i++) for (int j = 0; j < (ring == 0f ? 1 : 8); j++)
        {
            Vector3 o = from + Quaternion.Euler(0f, j * 45f, 0f) * Vector3.forward * ring; o = Build.OnGround(o) + Vector3.up * (name == null ? 1.4f : 0.7f); Vector3 d = Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward;
            if (!Physics.Raycast(o, d, out h, 9f, RideWalls, QueryTriggerInteraction.Ignore) || h.collider is TerrainCollider || (name == null && h.collider.bounds.size.x < 2f && h.collider.bounds.size.z < 2f) || Mathf.Abs(h.normal.y) > 0.2f || h.distance < 3f) continue;
            if (name != null && h.collider.name.IndexOf(name, StringComparison.OrdinalIgnoreCase) < 0 && (h.collider.transform.parent == null || h.collider.transform.parent.name.IndexOf(name, StringComparison.OrdinalIgnoreCase) < 0)) continue;
            Vector3 n = h.normal; n.y = 0f; n.Normalize(); Vector3 q = Build.OnGround(h.point + n * 4.5f); if (!StuckRescue.Clear(q, 0.6f) || Mathf.Abs(q.y - (h.point.y - (name == null ? 1.4f : 0.7f))) > 0.8f) continue;
            float s = Flat(from, h.point); if (s < best) { best = s; at = q; toWall = -n; }
        }
        return best < 1e8f;
    }
    private IEnumerator PutRider(Vector3 p, Vector3 look, string why)
    {
        var b = Body; var cc = b.GetComponent<CharacterController>(); cc.enabled = false; b.position = Build.OnGround(p) + Vector3.up * 0.1f; b.rotation = Quaternion.LookRotation(new Vector3(look.x, 0f, look.z)); Physics.SyncTransforms(); cc.enabled = true; Note("robot help: moved to " + why); yield return Game(1f);
    }
    private IEnumerator DayShot(string name) { var c = WorldClock.Instance; c.ApplyRemote(c.Day, 0.42f, Weather.Sunny); yield return Shot(name); }
    private bool rideOn;
    /// <summary>Gets on from any side a person can really stand on: the flanks, the tail, the head (not inside or behind a wall).</summary>
    private IEnumerator GetOnFree(Component a, string what)
    {
        rideOn = false; Transform m = a.transform;
        foreach (var s in new[] { new Vector3(-1.7f, 0f, 0f), new Vector3(1.7f, 0f, 0f), new Vector3(0f, 0f, -2.3f), new Vector3(0f, 0f, 2.5f) })
        {
            Vector3 q = Build.OnGround(m.position + m.rotation * s);
            if (Physics.CheckCapsule(q + Vector3.up * 0.6f, q + Vector3.up * 1.5f, 0.3f, RideWalls, QueryTriggerInteraction.Ignore) || Physics.Linecast(m.position + Vector3.up * 1.2f, q + Vector3.up * 1.2f, RideWalls, QueryTriggerInteraction.Ignore)) continue;
            yield return GetOn(a, s, what, false); if (rideOn) break;
        }
        Expect(rideOn, "[E] does not get on " + what);
    }
    private IEnumerator GetOn(Component a, Vector3 side, string what, bool must = true)
    {
        rideOn = false; Transform m = a.transform; if (a is Actor act) act.enabled = false; Vector3 c = m.position + Vector3.up * 0.9f; yield return PutRider(m.position + m.rotation * side, -(m.rotation * side), "beside the " + what);
        for (int i = 0; i < 6 && !rideOn; i++) { Vector3 q = c + m.forward * (i - 2) * 0.25f; yield return Aim(() => q, 1.5f, 40); yield return Frames(3); if (InteractionController.HasTarget && InteractionController.CurrentPrompt != null) { if (i == 0) Note("prompt: " + Snip(InteractionController.CurrentPrompt)); yield return Press(Key.E); yield return Frames(3); } rideOn = AnimalRide.Riding; }
        if (!rideOn) Note("not on: prompt " + (InteractionController.CurrentPrompt ?? "none") + ", " + Flat(Body.position, m.position).ToString("F1") + " m away, vehicle " + (Vehicle.Current != null));
        if (must) Expect(rideOn, "[E] does not get on " + what); yield return Game(1.2f);
    }
    private IEnumerator GetOff(string what)
    {
        yield return Press(Key.LeftCtrl); yield return Game(2.2f); Expect(!AnimalRide.Riding, "Ctrl does not get off: " + what); Vector3 p = Body.position;
        bool stuck = Physics.CheckCapsule(p + Vector3.up * 0.6f, p + Vector3.up * 1.5f, 0.25f, ~((1 << 8) | (1 << 6)), QueryTriggerInteraction.Ignore); float g = p.y - Build.GroundNear(p, 1f, 3f).y;
        Note("got off " + what + ": inside something " + stuck + ", " + g.ToString("F2") + " m over the ground"); Expect(!stuck && Mathf.Abs(g) < 0.5f, "got off into something or in the air: " + what);
    }

    private IEnumerator RidePlayBody()
    {
        yield return CloseAll(); EventDirector.RandomEventsEnabled = false; var clock = WorldClock.Instance; clock.ApplyRemote(clock.Day, 0.42f, Weather.Sunny); var pets = PetSystem.Instance; if (pets != null) { if (pets.Saluki != null) pets.Saluki.SetActive(false); if (pets.Cat != null) pets.Cat.SetActive(false); }
        var horse = FindObjectsByType<Actor>(FindObjectsSortMode.None).FirstOrDefault(x => x.Body != null && x.Body.Species.id == "horse"); Need(horse != null, "no horse"); Transform h = horse.transform;
        foreach (var s in new[] { new Vector3(-1.7f, 0f, 0f), new Vector3(1.7f, 0f, 0f), new Vector3(0f, 0f, -2.2f), new Vector3(0f, 0f, 2.4f) })
        {
            string side = s.x < 0f ? "left" : s.x > 0f ? "right" : s.z < 0f ? "behind" : "front"; yield return GetOn(horse, s, "horse from " + side); if (!rideOn) continue;
            yield return RideFor(h, 3f, "standing, got on from " + side); Expect(ride.drift < 0.15f && ride.rise < 0.3f, "the horse creeps or floats while nobody presses a key (" + side + ")"); yield return GetOff("from " + side);
        }
        Transform place; OpenWorld.Instance.Places.TryGetValue("red_dunes", out place); Vector3 dunes = place != null ? place.TransformPoint(new Vector3(34f, 0f, 60f)) : h.position;
        string[] kinds = { "horse", "camel", "donkey" };
        foreach (string kind in kinds)
        {
            Actor a = horse;
            if (kind != "horse") { a = Actor.Spawn(kind, 2.3f, false, ActorMode.Wander, Build.OnGround(horse.home + new Vector3(kind == "camel" ? 6f : 9f, 0f, 3f))); Need(a != null && a.Body != null, "no " + kind); var act = a; var p = CozyFx.MakeInteractable(a.gameObject, new Vector3(0f, 0.9f, 0f), new Vector3(0.7f, 1.6f, 1.9f), () => "[E] Ride " + kind, () => AnimalRide.Mount(act)); p.available = () => !AnimalRide.IsMount(act.transform); yield return Game(1f); }
            Transform m = a.transform; yield return GetOn(a, new Vector3(-1.7f, 0f, 0f), kind); if (!rideOn) continue;
            yield return PutRider(dunes, Vector3.right, "open sand"); yield return Game(4f); yield return RideFor(m, 2f, kind + " standing"); Expect(ride.drift < 0.15f, kind + " creeps while standing");
            yield return RideKeys(m, 4f, kind + " W", Key.W); Expect(ride.drift > 8f && ride.gap < 0.25f, kind + " does not go forward well"); yield return DayShot(kind + "_first_person");
            yield return RideFor(m, 2f, kind + " let go"); yield return RideKeys(m, 5f, kind + " W+Shift", Key.W, Key.LeftShift); yield return RideKeys(m, 3f, kind + " gallop, sharp left", Key.W, Key.LeftShift, Key.A); yield return RideKeys(m, 3f, kind + " gallop, sharp right", Key.W, Key.LeftShift, Key.D);
            yield return RideKeys(m, 2f, kind + " A only", Key.A); yield return RideKeys(m, 3f, kind + " back (S)", Key.S); Expect(ride.yawRate < 200f, kind + " spins round when backing up");
            Hold(Key.W, true); yield return RideFor(m, 3f, kind + " W and mouse to the right", 25f); Hold(Key.W, false);
            ThirdPersonView.SetMode(true); yield return Game(1f); yield return DayShot(kind + "_third_person"); yield return RideKeys(m, 4f, kind + " third person W+Shift", Key.W, Key.LeftShift); yield return DayShot(kind + "_after_gallop");
            // the steepest ground around
            Vector3 low = Body.position, up = Vector3.forward; float steep = 0f; for (int i = 0; i < 400; i++) { Vector3 q = dunes + Quaternion.Euler(0f, i * 47f, 0f) * Vector3.forward * (5f + i * 0.35f); for (int k = 0; k < 8; k++) { Vector3 d = Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward; float s = (Build.GroundY(q + d * 4f) - Build.GroundY(q)) / 4f; if (s > steep && s < 0.6f) { steep = s; low = q; up = d; } } }
            yield return PutRider(low - up * 2f, up, "a slope of " + (Mathf.Atan(steep) * Mathf.Rad2Deg).ToString("F0") + " degrees"); yield return Game(1f); yield return RideFor(m, 3f, kind + " standing on the slope"); Expect(ride.drift < 0.2f, kind + " slides on a slope"); yield return RideKeys(m, 2.5f, kind + " uphill", Key.W); yield return DayShot(kind + "_uphill"); yield return RideKeys(m, 2f, kind + " across", Key.W, Key.D); yield return DayShot(kind + "_slope"); yield return GetOff(kind + " on a slope"); yield return DayShot(kind + "_off_slope");
            yield return GetOn(a, new Vector3(-1.7f, 0f, 0f), kind + " on the slope"); if (!rideOn) continue;
            // walls and fences
            foreach (string wall in new[] { null, "fence" })
            {
                Vector3 at, to; string w = wall ?? "wall"; Vector3 home = FarmYard.Instance != null ? FarmYard.Instance.View : horse.home; if (!FindWall(home, 130f, wall, out at, out to) && !FindWall(OpenWorld.Instance.Places["old_village"].position, 60f, wall, out at, out to)) { Note("no " + w + " found"); continue; }
                yield return PutRider(at, to, "a " + w); yield return RideKeys(m, 3f, kind + " into the " + w, Key.W); Expect(ride.inside < 0.05f, kind + " goes into the " + w + " with its head"); yield return DayShot(kind + "_" + w); yield return RideKeys(m, 2f, kind + " along the " + w, Key.W, Key.D); yield return RideKeys(m, 2f, kind + " turning at the " + w, Key.A); Expect(ride.inside < 0.1f, kind + " turns into the " + w); yield return RideKeys(m, 2f, kind + " back from the " + w, Key.S); Expect(ride.drift > 0.5f, kind + " cannot back off from the " + w);
                yield return PutRider(at + to * 2.6f, Vector3.Cross(Vector3.up, to), "beside the " + w); yield return RideKeys(m, 1f, kind + " beside the " + w, Key.W); yield return GetOff(kind + " beside the " + w); yield return DayShot(kind + "_off_at_" + w); yield return GetOnFree(a, kind + " at the " + w); if (!rideOn) break;
            }
            if (rideOn && kind == "horse")
            {
                var truck = FarmTruck.Instance; if (truck != null) { Vector3 t = truck.transform.position; yield return PutRider(t + truck.transform.right * 5f, -truck.transform.right, "the truck"); yield return RideKeys(m, 3f, "horse into the truck", Key.W, Key.LeftShift); yield return DayShot("horse_truck"); yield return RideKeys(m, 2f, "horse back from the truck", Key.S); }
                Transform v; if (OpenWorld.Instance.Places.TryGetValue("old_village", out v) && v != null) { yield return PutRider(v.position + v.forward * 12f, -v.forward, "the old village"); yield return Game(6f); for (int i = 0; i < 4; i++) { yield return RideKeys(m, 3f, "horse in the lanes " + i, Key.W); yield return DayShot("horse_lane_" + i); yield return RideKeys(m, 1.2f, "horse turns in the lane " + i, i % 2 == 0 ? Key.D : Key.A); } }
                yield return RideKeys(m, 2f, "horse gallop, then off", Key.W, Key.LeftShift);
            }
            if (AnimalRide.Riding) yield return GetOff(kind + " at the end"); ThirdPersonView.SetMode(false); yield return Game(0.5f); if (kind != "horse") Destroy(a.gameObject);
        }
    }

    /// <summary>The animal vanishes under the rider; then up on the horse again for saving.</summary>
    private IEnumerator RideLostBody()
    {
        var fpc = Body.GetComponent<StarterAssets.FirstPersonController>(); var h = FindObjectsByType<Actor>(FindObjectsSortMode.None).FirstOrDefault(x => x.Body != null && x.Body.Species.id == "horse"); Need(h != null, "no horse"); yield return PutRider(h.transform.position + Vector3.right * 6f, Vector3.right, "the horses"); float eye = Camera.main.transform.position.y - Body.position.y;
        var d = Actor.Spawn("donkey", 2.3f, false, ActorMode.Wander, Build.OnGround(Body.position + Vector3.forward * 3f)); Need(AnimalRide.Mount(d), "cannot mount the donkey"); yield return Game(1.5f); Destroy(d.gameObject); yield return Game(2f);
        float now = Camera.main.transform.position.y - Body.position.y; Note("donkey gone under the rider: eye " + eye.ToString("F2") + " -> " + now.ToString("F2") + " m"); Expect(!AnimalRide.Riding && Mathf.Abs(now - eye) < 0.1f && !PlayerLife.Crouching, "still up in the air without the donkey");
        yield return GetOn(h, new Vector3(-1.7f, 0f, 0f), "horse before saving"); yield return RideKeys(h.transform, 2f, "riding before saving", Key.W);
    }
    private IEnumerator RideLoadedBody()
    {
        yield return CloseAll(); yield return Game(2f); var b = Body; float up = b.position.y - Build.GroundNear(b.position, 1f, 3f).y; Vector3 a = b.position; Note("after loading: riding " + AnimalRide.Riding + ", " + up.ToString("F2") + " m over the ground"); Expect(!AnimalRide.Riding && Mathf.Abs(up) < 0.4f, "loading a save made in the saddle goes wrong");
        Hold(Key.W, true); yield return Game(1.5f); Hold(Key.W, false); Note("walks " + Flat(a, b.position).ToString("F1") + " m"); yield return DayShot("after_load");
    }

    // ---------------------------------------------------------------- "unstuck" and the names of trees, with keys and mouse
    private IEnumerator UnstuckTry(string what, Transform t, Vector3 from)
    {
        yield return Game(5.5f); int money = Money; from = t.position; yield return Press(Key.F7); yield return Game(1f); float d = Flat(from, t.position);
        bool inside = Physics.CheckCapsule(t.position + Vector3.up * 0.7f, t.position + Vector3.up * 1.5f, 0.25f, RideWalls, QueryTriggerInteraction.Ignore) && Vehicle.Current == null; RaycastHit h; bool roof = Vehicle.Current == null && Physics.Raycast(t.position + Vector3.up * 2.6f, Vector3.up, out h, 30f, RideWalls, QueryTriggerInteraction.Ignore);
        float up = t.position.y - Build.GroundNear(t.position, 1f, 3f).y; Note("unstuck " + what + ": moved " + d.ToString("F1") + " m, inside " + inside + ", roof " + roof + ", over ground " + up.ToString("F2") + " m, tilt " + Vector3.Angle(t.up, Vector3.up).ToString("F0") + ", money " + (Money - money));
        Expect(d > 1f && d < 60f && !inside && !roof && Money >= money && Vector3.Angle(t.up, Vector3.up) < 25f && up < 1.5f, "unstuck did not work: " + what); yield return DayShot("unstuck_" + what);
    }
    private IEnumerator UnstuckBody()
    {
        yield return CloseAll(); EventDirector.RandomEventsEnabled = false; var sr = StuckRescue.Instance; Vector3 at, to; Vector3 home = FarmYard.Instance != null ? FarmYard.Instance.View : Body.position; var cc = Body.GetComponent<CharacterController>(); Transform b = Body;
        bool wall = FindWall(home, 130f, null, out at, out to) || FindWall(OpenWorld.Instance.Places["old_village"].position, 60f, null, out at, out to);
        if (wall) { yield return PutRider(at, to, "a wall"); Hold(Key.W, true); yield return Game(5f); Hold(Key.W, false); Note("hint after pushing at a wall: " + (Snip(StuckRescue.Prompt ?? "none"))); Expect(StuckRescue.Prompt != null, "no Stuck? hint after 5 s against a wall"); yield return DayShot("stuck_hint"); yield return UnstuckTry("at_wall", b, at); cc.enabled = false; b.position = at + to * 4.6f + Vector3.up * 0.2f; cc.enabled = true; yield return UnstuckTry("in_wall", b, at); cc.enabled = false; b.position = at + to * 7f + Vector3.up * 0.2f; cc.enabled = true; yield return UnstuckTry("behind_wall", b, at); }
        else Note("no wall found");
        cc.enabled = false; b.position = Build.OnGround(home) + Vector3.down * 8f; cc.enabled = true; yield return Game(2.5f); Note("fell under the farm: now " + (b.position.y - Build.GroundY(b.position)).ToString("F2") + " m over the ground"); Expect(b.position.y > Build.GroundY(b.position) - 0.5f, "nobody brings you back from under the ground");
        yield return Game(5.5f); yield return Tap(Key.P, 0.5f); yield return Pick("Unstuck", false); yield return Shot("pause_unstuck"); int n = sr.Unstucks; yield return Pick("Unstuck"); yield return Game(1f); Expect(sr.Unstucks == n + 1 && !GameMenu.IsOpen, "the pause menu button does nothing");
        var horse = FindObjectsByType<Actor>(FindObjectsSortMode.None).FirstOrDefault(x => x.Body != null && x.Body.Species.id == "horse"); if (horse != null) { yield return GetOn(horse, new Vector3(-1.7f, 0f, 0f), "horse"); if (rideOn) { if (wall) { yield return PutRider(at + to * 3.2f, to, "close to a wall"); } yield return UnstuckTry("horse", b, at); Expect(AnimalRide.Riding && Flat(horse.transform.position, b.position) < 0.3f, "the horse did not come along"); yield return GetOff("after unstuck"); } }
        var truck = FarmTruck.Instance; yield return Use(truck, "truck"); yield return Until(() => Vehicle.Current == truck, 10f, "sitting in the pickup"); yield return Game(0.5f); if (CutsceneDirector.Busy) yield return Film("first_drive"); if (UiOpen) yield return CloseAll(); if (wall) truck.RescueTo(at + to * 3.5f, truck.Yaw); yield return Game(1f); yield return UnstuckTry("truck", truck.transform, at); Hold(Key.W, true); yield return Game(2f); Hold(Key.W, false); Hold(Key.Space, true); yield return Game(3f); Hold(Key.Space, false); yield return Press(Key.E); yield return Game(2f); if (Vehicle.Current != null) { Note("robot help: got out by script"); Vehicle.Current.Exit(); yield return Game(1f); }
    }
    private IEnumerator TreeBody(bool delta)
    {
        yield return CloseAll(); var kinds = new HashSet<string>(); Vector3 c = Body.position; yield return Game(1f);
        for (int round = 0; round < 8; round++)
        {
            if (round > 0) { var L = OpenWorld.Instance.Layout; int k = 0; foreach (var p in OpenWorld.Instance.Places) if (k++ == round * 3) { yield return PutRider(p.Value.position + Vector3.forward * 12f, Vector3.forward, p.Key); yield return Game(5f); break; } }
            foreach (var t in TreeMark.All.Where(x => x != null && !kinds.Contains(x.species)).GroupBy(x => x.species).Select(g => g.OrderBy(x => Flat(x.transform.position, Body.position)).First()).ToList())
            {
                Vector3 s = t.transform.position; float h = t.Size.y; Vector3 stand = s + (Flat(Body.position, s) > 1f ? (Body.position - s) : Vector3.forward).normalized * Mathf.Clamp(h + 2.5f, 4f, 9f); stand.y = s.y; yield return PutRider(stand, s - stand, t.species + ", " + t.name); if (t == null) continue;
                float hy = t.Size.x < 2.6f ? t.Size.x * 0.5f : 1.4f; yield return Aim(() => s + Vector3.up * hy, 1f, 60); yield return Game(0.5f); string line = TreeNames.Line; bool ok = TreeNames.Instance.Seen == t.species; Note("tree " + t.species + " (" + t.Size.x.ToString("F1") + " m): " + Snip(line ?? "none") + (InteractionController.CurrentPrompt != null ? " [prompt first]" : "")); if (ok) kinds.Add(t.species); if (ok) yield return DayShot("tree_" + t.species.ToLowerInvariant());
            }
        }
        Note("kinds named: " + string.Join(", ", kinds.ToArray())); Expect(kinds.Count >= (delta ? 5 : 4), "only " + kinds.Count + " kinds of tree answered");
        if (!delta && GroundCover.Instance != null)
        {   // the small bushes that are only drawn
            Vector3 q = OpenWorld.Instance.Places["red_dunes"].TransformPoint(new Vector3(60f, 0f, 90f)); yield return PutRider(q, Vector3.forward, "bushes"); yield return Game(5f); GroundCover.Refresh(Body.position); string bush = null; var cam = Camera.main;
            for (int i = 0; i < 24 && bush == null; i++) { for (int j = 0; j < 10 && bush == null; j++) { Vector3 g = Body.position + Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward * (3f + j); g.y = Build.GroundY(g) + 0.25f; float d; bush = GroundCover.Instance.Bush(new Ray(cam.transform.position, (g - cam.transform.position).normalized), TreeNames.Reach, out d); if (bush != null) { yield return Aim(() => g, 0.7f, 60); yield return Game(0.5f); Note("bush: " + Snip(TreeNames.Line ?? "none")); yield return DayShot("bush"); } } }
        }
    }
}
#endif
