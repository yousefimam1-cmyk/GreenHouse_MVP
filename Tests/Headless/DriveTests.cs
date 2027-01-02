// Headless tests: driving feel (chassis, trailer), cameras, getting in and out, horn / lamps / doors / radio, vehicle
// catalogue, garage (buy, save, paint, refuel, repair, load, sell) and traffic looks. MAZRAA_ONLY=Drive runs just these.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

static class DriveTests
{
    const float Dt = 0.02f;
    static UnityEngine.InputSystem.Keyboard kb;

    static void Place(Vehicle v, Vector3 pos, float yaw) { v.RescueTo(pos, yaw); T.SetProp(v, "Speed", 0f); for (int i = 0; i < 5; i++) FakeEngine.Tick(Dt); }
    static void Tap(UnityEngine.InputSystem.KeyControl k) { k.wasPressedThisFrame = true; k.isPressed = true; FakeEngine.Tick(Dt); k.wasPressedThisFrame = false; k.isPressed = false; }
    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    static GameObject Wall(Vector3 at, Vector3 size) { var g = new GameObject("Test wall"); g.transform.position = at; g.AddComponent<BoxCollider>().size = size; return g; }

    public static void Run()
    {
        Console.WriteLine("Drive: feel, trailer, cameras, getting out, catalogue, garage, traffic");
        Feel();
        TrailerPath();
        Program.BuildWorld();
        FakeEngine.Run(3f);
        for (int i = 0; i < 400 && LoadingScreen.Visible; i++) FakeEngine.Tick(0.1f);
        var intro = UnityEngine.Object.FindAnyObjectByType<StoryIntro>();
        if (intro != null) typeof(StoryIntro).GetMethod("Close", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(intro, null);
        Loc.SetLanguage(Language.English);
        kb = new UnityEngine.InputSystem.Keyboard();
        foreach (var f in typeof(UnityEngine.InputSystem.Keyboard).GetFields())
            if (f.FieldType == typeof(UnityEngine.InputSystem.KeyControl)) f.SetValue(kb, new UnityEngine.InputSystem.KeyControl());
        UnityEngine.InputSystem.Keyboard.current = kb;
        UnityEngine.InputSystem.Gamepad.current = null;
        FakeEngine.Tick(Dt);
        int e0 = FakeEngine.Errors.Count;
        try
        {
            Truck();
            Metrics();
            Camera_();
            Exits();
            Extras();
            Catalogue();
            Garage();
            Grade();
            Machines_();
            Traffic();
        }
        finally { Physics.GroundFn = null; UnityEngine.InputSystem.Keyboard.current = null; UnityEngine.InputSystem.Mouse.current = null; }
        T.Check("Drive: no errors", FakeEngine.Errors.Count == e0, string.Join(" | ", FakeEngine.Errors.Skip(e0).Take(3)));
    }

    // ---------------------------------------------------------------- plain maths, any frame rate
    static float Heading(float dt, DriveSurface s, out float slide)
    {
        var c = new VehicleChassis(); float yaw = 0f; slide = 0f;
        for (float t = 0f; t < 2f - dt * 0.5f; t += dt) { yaw += c.StepTurn(t < 1.2f ? 0.8f : 0f, 12f, s, false, 0f, false, dt); slide = Math.Max(slide, Math.Abs(c.Lateral)); }
        return yaw;
    }

    static float RideOver(float dt, out float top, out float land)
    {   // 12 m/s over a 1 m high, 24 m long dune; returns the lowest clearance
        var c = new VehicleChassis(); float z = 0f, y = c.rideHeight, low = 9f; top = 0f; land = 0f;
        Func<float, float> g = p => p > 20f && p < 44f ? 0.5f - 0.5f * (float)Math.Cos((p - 20f) / 24f * 2f * Math.PI) : 0f;
        for (float t = 0f; t < 6f; t += dt)
        {
            float f = g(z + 1.6f), r = g(z - 1.6f);
            y += c.StepRide(y, f, f, r, r, g(z), 12f, dt) * dt; z += 12f * dt;
            low = Math.Min(low, y - g(z)); top = Math.Max(top, y - g(z)); land = Math.Max(land, c.LandingImpact);
        }
        return low;
    }

    static void Feel()
    {
        float s30, s144, sand, mud, road;
        float a = Heading(1f / 30f, DriveSurface.Asphalt, out s30), b = Heading(1f / 144f, DriveSurface.Asphalt, out s144);
        T.Check("Feel: the same steering turns the same amount at 30 and 144 steps a second", Math.Abs(a - b) < Math.Abs(b) * 0.03f && b > 15f, a + " vs " + b);
        Heading(Dt, DriveSurface.Asphalt, out road); Heading(Dt, DriveSurface.Sand, out sand); Heading(Dt, DriveSurface.WetField, out mud);
        T.Check("Feel: asphalt grips, sand slides, mud slides more", road < sand * 0.75f && sand < mud && mud < 3f, road + " " + sand + " " + mud);
        var c = new VehicleChassis();
        for (int i = 0; i < 100; i++) c.StepTurn(1f, 12f, DriveSurface.Sand, false, 0f, false, Dt);
        float wide = Math.Abs(c.Lateral);
        for (int i = 0; i < 60; i++) c.StepTurn(0f, 12f, DriveSurface.Sand, false, 0f, false, Dt);
        T.Check("Feel: a slide on sand ends by itself when you let go (no spin)", wide > 0.4f && Math.Abs(c.Lateral) < 0.1f && Math.Abs(c.YawRate) < 0.5f, wide + " -> " + c.Lateral);
        c = new VehicleChassis(); c.StepTurn(0.12f, 8f, DriveSurface.Asphalt, false, 0f, false, Dt);
        T.Check("Feel: the vehicle answers on the first step of steering", c.YawRate > 0.3f, c.YawRate + "");
        float top30, l30, top144, l144, low30 = RideOver(1f / 30f, out top30, out l30), low144 = RideOver(1f / 144f, out top144, out l144);
        T.Check("Ride: over a dune the body never touches the ground and never flies off", low144 > 0.15f && top144 < 1.6f && low30 > 0.12f, low30 + " " + low144 + " top " + top144);
        T.Check("Ride: the same at 30 and 144 steps", Math.Abs(low30 - low144) < 0.12f && Math.Abs(top30 - top144) < 0.2f, top30 + " vs " + top144);
        c = new VehicleChassis(); float y = 3f, vmax = 0f, last = 0f, land = 0f;
        for (int i = 0; i < 300; i++) { float v = c.StepRide(y, 0f, 0f, 0f, 0f, 0f, 0f, Dt); if (i > 0 && y < 0.7f) vmax = Math.Max(vmax, Math.Abs(v - last)); last = v; y += v * Dt; land = Math.Max(land, c.LandingImpact); }
        T.Check("Ride: dropped from 2.5 m it lands on its springs and settles at ride height", Math.Abs(y - c.rideHeight) < 0.01f && land > 4f && land < 9f, y + " land " + land);
        var s = new SpringValue(); s.Step(1f, 10f, 0.5f, 5f);
        T.Check("Springs cannot blow up on one very slow frame", Math.Abs(s.x - 1f) < 0.01f, s.x + "");
    }

    static float Pull(float dt, float seconds, Func<float, float> turn, float speed, float steer, float startAngle, out float worst)
    {
        Vector3 tow = Vector3.zero; float yaw = 0f, ty = startAngle, L = 3f; worst = 0f;
        Vector3 axle = tow - Quaternion.Euler(0f, ty, 0f) * Vector3.forward * L;
        for (float t = 0f; t < seconds; t += dt)
        {
            yaw += turn(t) * dt; tow += Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * (speed * dt);
            ty = VehicleTrailer.NextYaw(axle, ty, tow, yaw, L, speed, steer, dt);
            axle = tow - Quaternion.Euler(0f, ty, 0f) * Vector3.forward * L;
            worst = Math.Max(worst, Math.Abs(Mathf.DeltaAngle(yaw, ty)));
        }
        return Mathf.DeltaAngle(yaw, ty);
    }

    static void TrailerPath()
    {
        float w, w2;
        float a = Pull(1f / 30f, 6f, t => t < 3f ? 40f : 0f, 8f, 0f, 0f, out w), b = Pull(1f / 144f, 6f, t => t < 3f ? 40f : 0f, 8f, 0f, 0f, out w2);
        T.Check("Trailer: follows through a bend and comes straight again without swaying", w > 8f && w < 45f && Math.Abs(a) < 1f && Math.Abs(b) < 1f && Math.Abs(w - w2) < 1.5f, w + " " + w2 + " end " + a);
        float c = Pull(Dt, 5f, t => 0f, -1.5f, 0f, 20f, out w);
        T.Check("Trailer: backing up with the wheel straight pulls it straight (no jackknife)", w <= 20.5f && Math.Abs(c) < 2f, w + " " + c);
        float d = Pull(Dt, 6f, t => 0f, -1.5f, 1f, 0f, out w);
        T.Check("Trailer: reversing it goes where you steer, within the limit", d < -20f && w <= VehicleTrailer.MaxAngle, d + "");
    }

    // ---------------------------------------------------------------- the farm truck in the world
    static void Truck()
    {
        var truck = FarmTruck.Instance;
        truck.Interact(); FakeEngine.Tick(Dt);
        Place(truck, new Vector3(600f, 0f, 600f), 0f);
        truck.SurfaceOverride = DriveSurface.Asphalt; truck.RefreshSurface();
        T.SetProp(truck, "Speed", 60f / 3.6f > truck.maxSpeed ? truck.maxSpeed : 60f / 3.6f);
        float d = 0f; int n = 0;
        while (truck.Speed > 0.02f && n++ < 500) { truck.StepDrive(0f, 0f, true, Dt); d += truck.Speed * Dt; }
        T.Check("Truck: stops from 60 km/h in under 30 m, but not on a coin", d < 30f && d > 8f, d + " m");
        Place(truck, new Vector3(600f, 0f, 600f), 0f);
        kb.wKey.isPressed = true;
        for (int i = 0; i < 150; i++) FakeEngine.Tick(Dt);
        float y0 = truck.transform.eulerAngles.y;
        kb.dKey.isPressed = true;
        int frames = 0; while (frames < 10 && Math.Abs(Mathf.DeltaAngle(y0, truck.transform.eulerAngles.y)) < 0.01f) { FakeEngine.Tick(Dt); frames++; }
        T.Check("Truck: steering shows within 3 frames", frames <= 3, frames + "");
        float skid = 0f; for (int i = 0; i < 60; i++) { FakeEngine.Tick(Dt); skid = Math.Max(skid, Math.Abs(truck.Chassis.Lateral)); }
        kb.wKey.isPressed = kb.dKey.isPressed = false;
        T.Check("Truck: stays on its wheels in a hard bend", Math.Abs(truck.transform.position.y - truck.rideHeight) < 0.06f && skid < 1.2f, truck.transform.position.y + " " + skid);

        // reset to road: always, at once, on free ground
        var w1 = Wall(new Vector3(603f, 1f, 600f), new Vector3(0.4f, 3f, 12f)); var w2 = Wall(new Vector3(597f, 1f, 600f), new Vector3(0.4f, 3f, 12f));
        Place(truck, new Vector3(600f, 0f, 600f), 0f); T.SetProp(truck, "Speed", 9f);
        Tap(kb.rKey); for (int i = 0; i < 50; i++) FakeEngine.Tick(Dt);
        T.Check("Reset: R stands it still on free ground within a second", Math.Abs(truck.Speed) < 0.05f && StuckRescue.Clear(Flat(truck.transform.position), 1.2f) && Math.Abs(truck.transform.position.y - truck.rideHeight) < 0.05f, truck.transform.position + "");
        w1.SetActive(false); w2.SetActive(false);
        truck.Exit();
        for (int i = 0; i < 120; i++) FakeEngine.Tick(Dt);
        T.Check("Parked vehicles sleep (no probes, no sweeps) and stay put", truck.Sleeping && Math.Abs(truck.transform.position.y - truck.rideHeight) < 0.05f);
        Physics.GroundFn = (x, z) => float.NaN;
        var before = truck.transform.position; T.Set(truck, "still", 0f); T.SetProp(truck, "Sleeping", false);
        for (int i = 0; i < 30; i++) FakeEngine.Tick(Dt);
        T.Check("A parked vehicle does not fall when the ground under it is not loaded", Vector3.Distance(before, truck.transform.position) < 0.01f);
        Physics.GroundFn = null;
    }

    // ---------------------------------------------------------------- measured feel
    static void Settle(Vehicle v, Vector3 at, float yaw) { kb.wKey.isPressed = kb.sKey.isPressed = kb.aKey.isPressed = kb.dKey.isPressed = false; Place(v, at, yaw); T.SetProp(v, "Fuel", v.fuelCapacity); v.SurfaceOverride = DriveSurface.Asphalt; v.RefreshSurface(); for (int i = 0; i < 20; i++) FakeEngine.Tick(Dt); }
    static void Run_(int n) { for (int i = 0; i < n; i++) FakeEngine.Tick(Dt); }
    static float Radius(Vehicle v, float speed)
    {
        Settle(v, new Vector3(1200f, 0f, 1200f), 0f);
        kb.dKey.isPressed = true; kb.wKey.isPressed = true; float y = 0f, d = 0f;
        for (int i = 0; i < 400; i++) { T.SetProp(v, "Speed", speed); FakeEngine.Tick(Dt); if (i > 150) { y = v.Chassis.YawRate; d = v.Speed; } }
        kb.dKey.isPressed = kb.wKey.isPressed = false;
        return Math.Abs(d / Math.Max(0.01f, y * Mathf.Deg2Rad));
    }
    static void Metrics()
    {
        var v = FarmTruck.Instance; v.Interact(); FakeEngine.Tick(Dt);
        Settle(v, new Vector3(1000f, 0f, 1000f), 0f);
        float to50 = -1f; kb.wKey.isPressed = true;
        for (int i = 0; i < 1000 && to50 < 0f; i++) { FakeEngine.Tick(Dt); if (v.Speed >= 50f / 3.6f) to50 = (i + 1) * Dt; }
        kb.wKey.isPressed = false;
        Vector3 p = v.transform.position; kb.sKey.isPressed = true; int n = 0; while (v.Speed > 0.05f && n++ < 500) FakeEngine.Tick(Dt); float brake = Vector3.Distance(p, v.transform.position);
        Run_(50); float back = v.Speed; kb.sKey.isPressed = false;
        float slow = Radius(v, 10f / 3.6f), fast = Radius(v, 60f / 3.6f);
        // let go of the wheel at 50 km/h
        Settle(v, new Vector3(1400f, 0f, 1400f), 0f); kb.wKey.isPressed = true; Run_(20); T.SetProp(v, "Speed", 50f / 3.6f); kb.dKey.isPressed = true; Run_(100);
        kb.dKey.isPressed = false; float y0 = v.Yaw, over = 0f, settle = -1f;
        for (int i = 0; i < 100; i++) { FakeEngine.Tick(Dt); float r = v.Chassis.YawRate; over = Math.Min(over, r); if (settle < 0f && Math.Abs(r) < 1f) settle = (i + 1) * Dt; }
        float after = Mathf.DeltaAngle(y0, v.Yaw); kb.wKey.isPressed = false;
        // hill: stand on a 12 % slope without touching anything
        Physics.GroundFn = (x, z) => (z - 1600f) * 0.12f;
        Settle(v, new Vector3(1600f, 0f, 1600f), 0f); Run_(40); p = v.transform.position; Run_(250); float drift = Flat(v.transform.position - p).magnitude;
        kb.wKey.isPressed = true; float rolled = 0f; for (int i = 0; i < 150; i++) { FakeEngine.Tick(Dt); rolled = Math.Min(rolled, v.transform.position.z - p.z); } kb.wKey.isPressed = false;
        float climbed = v.transform.position.z - p.z;
        for (int i = 0; i < 400 && Math.Abs(v.Speed) > 0.01f; i++) FakeEngine.Tick(Dt); Vector3 q = v.transform.position; Run_(150); float coast = Flat(v.transform.position - q).magnitude;
        // a 25 cm kerb at 60 km/h
        Physics.GroundFn = (x, z) => z > 1820f ? 0.25f : 0f;
        Settle(v, new Vector3(1800f, 0f, 1800f), 0f); T.SetProp(v, "Speed", 60f / 3.6f); kb.wKey.isPressed = true;
        float high = 0f, jump = 0f, ly = v.transform.position.y; bool nan = false;
        for (int i = 0; i < 150; i++) { FakeEngine.Tick(Dt); var t = v.transform.position; nan |= float.IsNaN(t.x + t.y + t.z + v.Speed); high = Math.Max(high, t.y - v.rideHeight - (t.z > 1820f ? 0.25f : 0f)); jump = Math.Max(jump, Math.Abs(t.y - ly)); ly = t.y; }
        kb.wKey.isPressed = false; Physics.GroundFn = null;
        // scraping along a wall at 10 and 30 degrees, throttle held
        float[] kept = new float[2], gone = new float[2], side = new float[2]; int k = 0;
        foreach (float angle in new[] { 10f, 30f })
        {
            var at = new Vector3(2000f + 100f * k, 0f, 2000f); var wall = Wall(at + new Vector3(4f, 1.5f, 30f), new Vector3(0.5f, 3f, 120f));
            // only the wall is tested: what the world happens to grow there (a fallen palm, after another section's new farm) is put away
            foreach (var c in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsSortMode.None)) { if (c.gameObject == wall || c.GetComponentInParent<Vehicle>() != null) continue; var b = c as BoxCollider; Vector3 m = b != null ? b.transform.TransformPoint(b.center) : c.transform.position; float r = b != null ? new Vector2(b.size.x * b.transform.lossyScale.x, b.size.z * b.transform.lossyScale.z).magnitude * 0.5f : 0f; if (m.x + r > at.x - 20f && m.x - r < at.x + 20f && m.z + r > at.z - 8f && m.z - r < at.z + 70f) c.enabled = false; }   // by where the box is, not its object: a place holds all its walls on one
            Settle(v, at, angle); T.SetProp(v, "Speed", 8f); kb.wKey.isPressed = true; Run_(200);
            kept[k] = v.Speed; gone[k] = v.transform.position.z - at.z; side[k] = v.transform.position.x - at.x; kb.wKey.isPressed = false; wall.SetActive(false); k++;
        }
        Console.WriteLine($"  METRIC 0-50 {to50:F2} s, 50-0 {brake:F1} m, reverse after stop {back:F1} m/s, radius 10 km/h {slow:F1} m, 60 km/h {fast:F1} m");
        Console.WriteLine($"  METRIC release at 50: yaw overshoot {over:F2} deg/s, straight in {settle:F2} s, turned {after:F1} deg more; hill drift {drift:F3} m, roll back on start {-rolled:F2} m, climbed {climbed:F1} m, drift after coasting {coast:F2} m");
        Console.WriteLine($"  METRIC kerb: above ride {high:F2} m, biggest step {jump * 100f:F1} cm, nan {nan}; wall 10 deg: {kept[0] * 3.6f:F0} km/h after 4 s, {gone[0]:F0} m; 30 deg: {kept[1] * 3.6f:F0} km/h, {gone[1]:F0} m; across at the end {side[0]:F1} / {side[1]:F1} (wall face at 3.75)");
        T.Check("Drive metric: 0-50 in 1.5..8 s, 50-0 in 6..25 m", to50 > 1.5f && to50 < 8f && brake > 6f && brake < 25f, to50 + " " + brake);
        T.Check("Drive metric: tight when slow, wide when fast", slow < 9f && fast > slow * 2.5f, slow + " " + fast);
        T.Check("Drive metric: let go of the wheel, straight within 0.6 s, no swing back", over > -1f && settle > 0f && settle < 0.6f, over + " " + settle);
        T.Check("Drive metric: holds on a 12 % hill and starts up it without rolling back", drift < 0.05f && -rolled < 0.1f && climbed > 3f, drift + " " + rolled + " " + climbed);
        T.Check("Drive metric: a kerb does not launch it", !nan && high < 0.5f && jump < 0.1f, high + " " + jump);
        T.Check("Drive metric: a wall at a shallow angle deflects, it does not stick", side[0] < 3.2f && side[1] < 3.2f && kept[0] > 7f && gone[0] > 30f && kept[1] > 5f && gone[1] > 20f, kept[0] + " " + gone[0] + " " + side[0] + " / " + kept[1] + " " + gone[1] + " " + side[1]);
        Inputs(v);
        FuelAndRoad(v);
        v.Exit(); FakeEngine.Tick(Dt);
    }

    // ---------------------------------------------------------------- pad and screen feed the same pedal and wheel as the keys
    static void Inputs(Vehicle v)
    {
        foreach (var source in new[] { "pad", "touch" })
        {
            Settle(v, new Vector3(2400f, 0f, 2400f), 0f);
            var pad = new UnityEngine.InputSystem.Gamepad();
            if (source == "pad") UnityEngine.InputSystem.Gamepad.current = pad;
            Action<float, float> push = (go, turn) => { if (source == "pad") { pad.rightTrigger.value = go; pad.leftStick.value = new Vector2(turn, 0f); } else { T.SetProp(typeof(TouchInput), "Throttle", go, true); T.SetProp(typeof(TouchInput), "Steer", turn, true); } };
            push(1f, 0f); FakeEngine.Tick(Dt); float first = v.ThrottleInput; Run_(30); float full = v.ThrottleInput, fast = v.Speed;
            push(1f, 1f); FakeEngine.Tick(Dt); float wheel = v.SteerInput; Run_(30); float turned = v.SteerInput;
            push(0f, 0f); Run_(20);
            T.Check("Inputs (" + source + "): the pedal goes down over a quarter second and the wheel turns over time, both let go", first > 0f && first < 0.2f && full > 0.99f && fast > 1f && wheel < 0.3f && turned > 0.9f && Math.Abs(v.ThrottleInput) < 0.01f && Math.Abs(v.SteerInput) < 0.01f, first + " " + full + " " + fast + " " + wheel + " " + turned);
            UnityEngine.InputSystem.Gamepad.current = null;
        }
    }

    static void FuelAndRoad(Vehicle v)
    {
        if (OpenWorld.Instance == null || OpenWorld.Instance.Layout == null) { Program.BuildWorld(); FakeEngine.Run(3f); OpenWorld.Instance.BuildWorld(); }
        var map = WorldMap.Instance; var own = new Vector3(5f, 0f, 5f);
        T.SetProp(v, "Fuel", v.fuelCapacity); FakeEngine.Tick(Dt); map.SetWaypoint(own);
        T.Check("Fuel: no guidance with a full tank", !FuelGuide.Active);
        T.SetProp(v, "Fuel", v.fuelCapacity * 0.14f); FakeEngine.Tick(Dt);
        int near = FuelGuide.Nearest(v.transform.position, out float metres);
        T.Check("Fuel: at 15 % the marker goes to the nearest station by road, with its distance", FuelGuide.Active && near >= 0 && Flat(map.Waypoint.Value - FuelGuide.Spots()[near].pos).magnitude < 1f && FuelGuide.Metres > 1f, FuelGuide.Target.nameEn + " " + FuelGuide.Metres);
        GpsRoute.Instance.Compute(v.transform.position, map.Waypoint.Value);
        T.Check("Fuel: the GPS routes there", GpsRoute.Instance.HasRoute && GpsRoute.Instance.RouteLength > 1f, GpsRoute.Instance.RouteLength + "");
        T.Check("Fuel: the gauge blinks", GameHUD.FuelBlinkOn(0.1f) != GameHUD.FuelBlinkOn(0.35f));
        T.Check("Fuel: the dismiss button is offered", FuelGuide.Hint.Length > 0 && !FuelGuide.Hint.Contains("Loc."), FuelGuide.Hint);
        Tap(kb.backspaceKey); FakeEngine.Tick(Dt);
        T.Check("Fuel: dismissed, the player's own marker is back", !FuelGuide.Active && map.Waypoint.HasValue && Flat(map.Waypoint.Value - own).magnitude < 0.1f, map.Waypoint + "");
        FakeEngine.Run(1f); T.Check("Fuel: it stays dismissed", !FuelGuide.Active);
        T.SetProp(v, "Fuel", v.fuelCapacity * 0.04f); FakeEngine.Tick(Dt);
        T.Check("Fuel: at 5 % it warns again", FuelGuide.Active);
        T.SetProp(v, "Fuel", v.fuelCapacity); FakeEngine.Tick(Dt);
        T.Check("Fuel: filling up ends it and restores the marker", !FuelGuide.Active && map.Waypoint.HasValue && Flat(map.Waypoint.Value - own).magnitude < 0.1f, map.Waypoint + "");
        map.ClearWaypoint(); T.SetProp(v, "Fuel", v.fuelCapacity * 0.14f); FakeEngine.Tick(Dt); bool on = FuelGuide.Active;
        T.SetProp(v, "Fuel", v.fuelCapacity); FakeEngine.Tick(Dt);
        T.Check("Fuel: with no marker before, none is left behind", on && !map.Waypoint.HasValue);
        T.SetProp(v, "Fuel", v.fuelCapacity * 0.14f); FakeEngine.Tick(Dt); map.SetWaypoint(own); FakeEngine.Tick(Dt);
        T.SetProp(v, "Fuel", v.fuelCapacity); FakeEngine.Tick(Dt);
        T.Check("Fuel: a marker placed meanwhile is the player's", !FuelGuide.Active && map.Waypoint.HasValue && Flat(map.Waypoint.Value - own).magnitude < 0.1f);
        map.ClearWaypoint();
        T.SetProp(v, "Fuel", 0f); FakeEngine.Tick(Dt); float x = v.transform.position.x;
        T.Check("Fuel: empty is not stranded, the tow is offered", (ContextHelp.Prompt() ?? "").Contains("Tow"), ContextHelp.Prompt());
        Tap(kb.rKey); Run_(30);
        T.Check("Fuel: the tow brings it to the loading bay with fuel", v.Fuel > 1f && Flat(v.transform.position - DeliveryZone.LoadingBay.transform.position).magnitude < 12f, v.Fuel + " " + v.transform.position);
        var tr = Tractor.Instance; tr.SetLowered(true);
        T.SetProp(tr, "Speed", 2f); tr.RescueTo(new Vector3(2600f, 0f, 2600f), 0f); T.SetProp(tr, "Speed", 2f); tr.RoadRaise();
        T.Check("Road: at working speed the tool stays down", tr.ImplementLowered);
        T.SetProp(tr, "Speed", 9f); tr.RoadRaise();
        T.Check("Road: faster than it works, off the field, the tool is lifted", !tr.ImplementLowered);
        T.SetProp(tr, "Speed", 0f); tr.RoadRaise(); T.Check("Road: it stays up until the player lowers it", !tr.ImplementLowered); tr.SetLowered(true);
    }

    // ---------------------------------------------------------------- cameras
    static void Camera_()
    {
        var truck = FarmTruck.Instance;
        PlayerPrefs.SetInt(VehicleCamera.ViewKey, 0);
        var litter = GatherNodes.Instance; var lying = new List<GameObject>();
        if (litter != null) { litter.enabled = false; foreach (Transform g in litter.transform) if (g.name.StartsWith("Gather_") && g.gameObject.activeSelf) { lying.Add(g.gameObject); g.gameObject.SetActive(false); } }   // free ground for the camera: a fallen palm lies on this line since the gather spots came
        truck.RescueTo(new Vector3(640f, 0f, 640f), 0f);
        var player = UnityEngine.Object.FindAnyObjectByType<StarterAssets.StarterAssetsInputs>().transform;
        player.position = new Vector3(637f, 0f, 640f);
        Camera.main.transform.position = player.position + Vector3.up * 1.6f;   // no Cinemachine here to do it
        FakeEngine.Tick(Dt);
        Vector3 eye = Camera.main.transform.position;
        truck.Interact();
        var cam = truck.CameraRig.GetComponent<Camera>();
        T.Check("Camera: getting in starts from the player's eyes (no cut)", Vector3.Distance(cam.transform.position, eye) < 0.05f, Vector3.Distance(cam.transform.position, eye) + "");
        truck.SurfaceOverride = DriveSurface.Asphalt; truck.RefreshSurface();
        kb.wKey.isPressed = true;
        float worst = 0f, worstTurn = 0f; Vector3 p0 = cam.transform.position, v0 = Vector3.zero; float yaw0 = cam.transform.eulerAngles.y, r0 = 0f; bool ok = false; string at = "";
        for (int i = 0; i < 400; i++)
        {
            kb.dKey.isPressed = i > 180 && i < 260; kb.aKey.isPressed = i > 280 && i < 330;
            FakeEngine.Tick(Dt);
            Vector3 v = (cam.transform.position - p0) / Dt; float r = Mathf.DeltaAngle(yaw0, cam.transform.eulerAngles.y) / Dt;
            if (i > 40 && (v - v0).magnitude > worst) at = "frame " + i + " boom " + truck.CameraRig.Boom + " y " + cam.transform.position.y + " truck " + truck.transform.position + " speed " + truck.Speed + " hit " + (truck.LastObstacle != null ? truck.LastObstacle.name : "-") + " step " + (v - v0);
            if (i > 40) { worst = Math.Max(worst, (v - v0).magnitude); worstTurn = Math.Max(worstTurn, Math.Abs(r - r0)); }
            p0 = cam.transform.position; yaw0 = cam.transform.eulerAngles.y; v0 = v; r0 = r;
        }
        kb.wKey.isPressed = kb.dKey.isPressed = kb.aKey.isPressed = false;
        T.Check("Camera: no snaps while accelerating and weaving (speed changes under 1.2 m/s and 14 deg/s per frame)", worst < 1.2f && worstTurn < 14f, worst + " m/s, " + worstTurn + " deg/s, " + at);
        foreach (var g in lying) g.SetActive(true); if (litter != null) litter.enabled = true;
        T.Check("Camera: field of view opens with speed", cam.fieldOfView > VehicleCamera.BaseFov + 1.5f && cam.fieldOfView <= VehicleCamera.FastFov + 0.01f, cam.fieldOfView + "");
        // a wall behind: never on the far side of it
        Place(truck, new Vector3(700f, 0f, 700f), 0f);
        var wall = Wall(new Vector3(700f, 2f, 695.5f), new Vector3(14f, 6f, 0.4f));
        float far = 0f, jump = 0f; Vector3 q = cam.transform.position;
        for (int i = 0; i < 80; i++) { FakeEngine.Tick(Dt); if (i > 0) { ok = true; far = Math.Min(far, cam.transform.position.z - 695.7f); jump = Math.Max(jump, 0f); } }
        T.Check("Camera: a wall behind holds it on this side", ok && far >= -0.01f && cam.transform.position.z > 695.7f, cam.transform.position + "");
        wall.SetActive(false);
        float b0 = truck.CameraRig.Boom, step = 0f;
        for (int i = 0; i < 120; i++) { float b = truck.CameraRig.Boom; FakeEngine.Tick(Dt); step = Math.Max(step, truck.CameraRig.Boom - b); }
        T.Check("Camera: eases back out when the wall is gone (no pop)", truck.CameraRig.Boom > b0 + 1f && step < 0.35f, b0 + " -> " + truck.CameraRig.Boom + ", most per frame " + step);
        var post = Wall(new Vector3(700f, 1.5f, 696f), new Vector3(0.3f, 6f, 0.3f)); float b1 = truck.CameraRig.Boom;
        for (int i = 0; i < 30; i++) FakeEngine.Tick(Dt);
        T.Check("Camera: a lamp post does not make it pump", Math.Abs(truck.CameraRig.Boom - b1) < 0.05f, b1 + " -> " + truck.CameraRig.Boom); post.SetActive(false);
        // looking around and the views
        var mouse = new UnityEngine.InputSystem.Mouse(); UnityEngine.InputSystem.Mouse.current = mouse;
        mouse.delta.value = new Vector2(60f, 0f); for (int i = 0; i < 10; i++) FakeEngine.Tick(Dt); mouse.delta.value = Vector2.zero;
        float looked = truck.CameraRig.LookYaw;
        T.SetProp(truck, "Fuel", truck.fuelCapacity); kb.wKey.isPressed = true; for (int i = 0; i < 260; i++) FakeEngine.Tick(Dt); kb.wKey.isPressed = false;
        T.Check("Camera: the mouse looks around and it swings back while driving", Math.Abs(looked) > 20f && Math.Abs(truck.CameraRig.LookYaw) < 3f, looked + " -> " + truck.CameraRig.LookYaw + ", speed " + truck.Speed + " fuel " + truck.Fuel + " at " + truck.transform.position + " hit " + (truck.LastObstacle != null ? truck.LastObstacle.name + " " + (Time.time - truck.LastObstacleTime) + " s ago" : "-") + " driving " + truck.IsDriving);
        var seen = new List<DriveView>();
        for (int i = 0; i < 4; i++) { Tap(kb.cKey); seen.Add(truck.CameraRig.View); for (int k = 0; k < 40; k++) FakeEngine.Tick(Dt); if (truck.CameraRig.View == DriveView.Cab) { Vector3 l = truck.transform.InverseTransformPoint(cam.transform.position); ok = Math.Abs(l.x) < 1f && Math.Abs(l.z) < 2f; } }
        T.Check("Camera: C goes far, cab, free and back; the cab view sits on the vehicle", seen.SequenceEqual(new[] { DriveView.Far, DriveView.Cab, DriveView.Orbit, DriveView.Chase }) && ok, string.Join(",", seen));
        T.SetProp(truck, "Speed", 0f); FakeEngine.Tick(Dt);
        Vector3 last = cam.transform.position; Vector3 eyes = truck.transform.position + new Vector3(-2.6f, 1f, 0.6f);
        foreach (var c in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) if (c != cam && c.targetTexture == null) c.transform.position = eyes;
        truck.Exit();
        var main = Camera.main; FakeEngine.Tick(Dt);
        bool glide = CameraHandover.Running && Vector3.Distance(main.transform.position, last) < 1.5f;
        for (int i = 0; i < 40; i++) FakeEngine.Tick(Dt);
        T.Check("Camera: getting out glides back to the eyes and lets go", glide && !CameraHandover.Running && Vector3.Distance(main.transform.position, eyes) < 0.01f, glide + " " + Vector3.Distance(main.transform.position, eyes));
        UnityEngine.InputSystem.Mouse.current = null;
    }

    // ---------------------------------------------------------------- never inside geometry
    static void Exits()
    {
        var truck = FarmTruck.Instance;
        var player = UnityEngine.Object.FindAnyObjectByType<StarterAssets.StarterAssetsInputs>().transform;
        int good = 0; string bad = "";
        for (int k = 0; k < 10; k++)
        {
            var at = new Vector3(800f + 40f * k, 0f, 800f); float yaw = k * 37f;
            var walls = new List<GameObject>();
            Func<Vector3, Vector3> W = l => at + Quaternion.Euler(0f, yaw, 0f) * l;
            Action<Vector3, Vector3> add = (l, s) => { var g = Wall(W(l) + Vector3.up * 1.2f, s); g.transform.rotation = Quaternion.Euler(0f, yaw, 0f); walls.Add(g); };
            if (k % 2 == 1) add(new Vector3(-1.7f, 0f, 0f), new Vector3(0.3f, 2.6f, 9f));          // wall along the driver's door
            if (k % 3 == 1) add(new Vector3(1.7f, 0f, 0f), new Vector3(0.3f, 2.6f, 9f));           // and along the other
            if (k % 4 == 3) add(new Vector3(0f, 0f, -3.1f), new Vector3(4f, 2.6f, 0.3f));          // and behind
            if (k == 7) add(new Vector3(0f, 0f, 3.1f), new Vector3(4f, 2.6f, 0.3f));
            if (k == 9) { add(new Vector3(1.7f, 0f, 0f), new Vector3(0.3f, 2.6f, 9f)); add(new Vector3(0f, 0f, -4.4f), new Vector3(4f, 2.6f, 0.3f)); add(new Vector3(0f, 0f, 4.4f), new Vector3(4f, 2.6f, 0.3f)); }   // a garage: closed all round
            truck.RescueTo(at, yaw); FakeEngine.Tick(Dt);
            truck.Interact(); FakeEngine.Tick(Dt); truck.Exit();
            Vector3 p = player.position;
            bool ok = VehicleExits.Free(p) && player.gameObject.activeSelf;
            if (ok) good++; else bad += " #" + k + " " + (p - at);
            FakeEngine.Tick(Dt);
            foreach (var g in walls) g.SetActive(false);
        }
        T.Check("Getting out: 10 tight places, never inside a wall or a vehicle", good == 10, good + "/10" + bad);
        truck.RescueTo(new Vector3(800f, 0f, 760f), 0f); FakeEngine.Tick(Dt); truck.Interact(); FakeEngine.Tick(Dt); truck.Exit();
        Vector3 side = truck.transform.InverseTransformPoint(player.position);
        T.Check("Getting out: in the open it is the driver's side, feet on the ground", side.x < -1f && player.position.y < 0.2f, side + " y " + player.position.y);
    }

    // ---------------------------------------------------------------- horn, lamps, doors, radio
    static void Extras()
    {
        var truck = FarmTruck.Instance;
        int honk = 0, door = 0; var radio = new List<int>();
        Action<Vehicle, bool> h = (v, o) => honk += o ? 1 : 10; Action<Vehicle, int> r = (v, s) => radio.Add(s);
        Vehicle.HornChanged += h; Vehicle.RadioChanged += r;
        truck.Interact(); FakeEngine.Tick(Dt);
        kb.hKey.isPressed = true; FakeEngine.Tick(Dt); FakeEngine.Tick(Dt); bool on = truck.HornOn; kb.hKey.isPressed = false; FakeEngine.Tick(Dt);
        T.Check("Horn: sounds while H is held, one event each way", on && !truck.HornOn && honk == 11, honk + "");
        var clip = VehicleHorn.Clip(330f);
        T.Check("Horn: the loop closes without a click", Math.Abs(clip.data[0] - clip.data[clip.data.Length - 1]) <= 1.05f * Enumerable.Range(1, clip.data.Length - 1).Max(i => Math.Abs(clip.data[i] - clip.data[i - 1])) && clip.data.Max(x => Math.Abs(x)) <= 0.8f, clip.data[0] + " " + clip.data[clip.data.Length - 1]);
        var vis = truck.GetComponent<VehicleVisuals>();
        bool auto = vis.HeadlightsOn; var modes = new List<LightMode>();
        for (int i = 0; i < 3; i++) { Tap(kb.lKey); modes.Add(truck.Lights); }
        FakeEngine.Tick(Dt);
        T.Check("Lamps: L goes low, high, off; off is really off", auto && modes.SequenceEqual(new[] { LightMode.Low, LightMode.High, LightMode.Off }) && !vis.HeadlightsOn);
        T.Check("Lamps: L does not switch the language at the wheel", !Loc.IsArabic);
        Tap(kb.lKey);
        VehicleRadio.Stations = 2; Tap(kb.uKey); Tap(kb.uKey);
        truck.Exit(); FakeEngine.Tick(Dt);
        T.Check("Radio: U steps through the stations, getting out switches it off", radio.SequenceEqual(new[] { 1, 2, 0 }), string.Join(",", radio));
        VehicleRadio.Stations = 0; Vehicle.HornChanged -= h; Vehicle.RadioChanged -= r;
        // doors: a model with a hinge
        var d = new GameObject("Door_FL").transform; d.SetParent(truck.transform, false); d.localPosition = new Vector3(-0.9f, 0.8f, 1f);
        var look = new VehicleModel(); look.doors.Add(d);
        var was = truck.Look; truck.SetLook(look);
        Action<Vehicle, bool> dm = (v, o) => door += o ? 1 : 10; Vehicle.DoorMoved += dm;
        truck.Interact(); float open = 0f; for (int i = 0; i < 60; i++) { FakeEngine.Tick(Dt); open = Math.Max(open, truck.DoorOpen); }
        T.Check("Doors: the driver's door swings open and shuts again", open > 0.95f && truck.DoorOpen == 0f && door == 11 && Quaternion.Angle(d.localRotation, Quaternion.identity) < 0.1f, open + " " + door);
        Vehicle.DoorMoved -= dm; truck.Exit(); truck.SetLook(was); FakeEngine.Tick(Dt);
    }

    // ---------------------------------------------------------------- catalogue
    static void Catalogue()
    {
        var all = VehicleCatalogue.All;
        T.Check("Catalogue: loads, ids unique, names and dealer texts in both languages", all.Count >= 12 && all.Select(d => d.id).Distinct().Count() == all.Count
            && all.All(d => !string.IsNullOrEmpty(d.nameEn) && !string.IsNullOrEmpty(d.nameAr) && (!d.sale || (!string.IsNullOrEmpty(d.infoEn) && !string.IsNullOrEmpty(d.infoAr)))), all.Count + "");
        string[] brands = { "toyota", "hilux", "nissan", "hyundai", "isuzu", "jeep", "ford", "chevrolet", "mitsubishi", "suzuki", "kia", "lada", "fiat", "bajaj", "تويوتا", "هايلكس", "دينا", "جيب", "نيسان", "ددسن", "لادا" };
        T.Check("Catalogue: no real maker or model names", !all.Any(d => brands.Any(b => (d.id + " " + d.model + " " + d.nameEn + " " + d.nameAr + " " + d.nameArEgypt + " " + d.infoEn + " " + d.infoAr).ToLowerInvariant().Contains(b))));
        foreach (var reg in new[] { "najd", "nile_delta" })
        {
            var sale = VehicleCatalogue.ForSale(reg);
            bool order = true; for (int i = 1; i < sale.Count; i++) order &= sale[i].level >= sale[i - 1].level;
            T.Check("Catalogue (" + reg + "): the dealer's list climbs with the farm level, first one is cheap", sale.Count >= 7 && order && sale[0].price <= Prices.Of("veh.pickup_double", 0) * 0.3f && sale.Last().price >= Prices.Of("veh.pickup_double", 0) * 3f, string.Join(",", sale.Select(d => d.id)));
            var picks = Enumerable.Range(0, 400).Select(i => VehicleCatalogue.TrafficPick(reg, i).id).ToList();
            T.Check("Catalogue (" + reg + "): traffic is mixed and the same every time", picks.Distinct().Count() >= 6 && picks[17] == VehicleCatalogue.TrafficPick(reg, 17).id);
        }
        T.Check("Catalogue: tuk-tuks only on the Delta roads", Enumerable.Range(0, 400).All(i => VehicleCatalogue.TrafficPick("najd", i).id != "tuktuk") && Enumerable.Range(0, 400).Any(i => VehicleCatalogue.TrafficPick("nile_delta", i).id == "tuktuk"));
        int built = 0; string bad = "";
        foreach (var d in all)
        {
            var p = new GameObject("fit " + d.id);
            var m = VehicleModel.Build(d, p.transform, -d.ride);
            // FBX files are single objects here: their wheel nodes only exist in Unity
            if (m.root != null && (m.real || !string.IsNullOrEmpty(d.standIn) || m.wheels.Count >= (d.IsBike || d.IsTrailer ? 2 : 3))) built++; else bad += " " + d.id + ":" + m.wheels.Count;
            p.SetActive(false); UnityEngine.Object.Destroy(p);
        }
        var car = new GameObject("Car");
        foreach (var n in new[] { "Body", "Body_L1", "Body_L2", "Tyre_Front_L", "Tyre_Front_L_L1", "Lamp_Head_L", "Col_Body" })
        { var c = new GameObject(n); c.transform.SetParent(car.transform, false); c.AddComponent<MeshRenderer>().sharedMaterials = new[] { new Material(Shader.Find("HDRP/Lit")) { name = n == "Lamp_Head_L" ? "Car-VLampHead" : "Car-VPaint" } }; }
        foreach (var r in car.GetComponentsInChildren<Renderer>()) r.sharedMaterials[0].shader.name = "Standard";   // what the importer really gives
        Build.FixPinkMaterials(car);
        T.Check("Models: replacing the importer's materials keeps their names (else the cars stay white)", car.GetComponentsInChildren<Renderer>().All(x => VehicleSkin.IsOurs(x.sharedMaterials[0].name)), car.GetComponentsInChildren<Renderer>()[0].sharedMaterials[0].name);
        VehicleSkin.Dress(car, "NoSuchCar", true);
        T.Check("Models: a part without a material still gets the right one by its name", VehicleSkin.Guess(car.GetComponentsInChildren<Renderer>().First(x => x.name == "Lamp_Head_L")) == "VLampHead" && VehicleSkin.Guess(car.GetComponentsInChildren<Renderer>().First(x => x.name == "Body")) == "VPaint");
        var lg = car.GetComponent<LODGroup>().GetLODs();
        T.Check("Models: one LOD group for the whole car, collision boxes never drawn", lg.Length == 3 && lg[0].renderers.Length == 3 && lg[1].renderers.Length == 2 && lg[2].renderers.Length == 1 && !car.GetComponentsInChildren<Renderer>().First(x => x.name == "Col_Body").enabled);
        UnityEngine.Object.Destroy(car);
        T.Check("Models: detail levels are told apart by name", VehicleSkin.LodOf("Body") == 0 && VehicleSkin.LodOf("Body_LOD0") == 0 && VehicleSkin.LodOf("Body_LOD2") == 2 && VehicleSkin.LodOf("Tyre_Back_L_L1") == 1 && VehicleSkin.LodOf("Wheel_Front_L") == 0 && VehicleSkin.LodOf("Tyre_Front_L_LOD1") == 1);
        T.Check("Catalogue: every entry shows something with wheels, also without its model file", built == all.Count, bad);
    }

    // ---------------------------------------------------------------- garage
    static void Garage()
    {
        var g = VehicleGarage.Instance; var eco = EconomyManager.Instance;
        for (int i = 0; i < 40 && !g.Loaded; i++) FakeEngine.Tick(0.1f);
        T.Check("Garage: a save from before (no key) loads as an empty yard", g.Loaded && g.OwnedList.Count == 0 && SaveData.GetString(VehicleGarage.OwnedKey, "") == "");
        eco.AddMoney(100000);
        var state = T.Get(FarmLevel.Instance, "state"); var lvl = state.GetType().GetField("level"); int lvl0 = (int)lvl.GetValue(state);
        lvl.SetValue(state, 1);
        int m0 = eco.Money;
        T.Check("Garage: the dealer refuses above your farm level", !g.Buy("pickup_double") && eco.Money == m0);
        lvl.SetValue(state, 12);
        var def = VehicleCatalogue.Find("pickup_double");
        bool bought = g.Buy("pickup_double");
        T.Check("Garage: bought, paid, delivered on free ground", bought && eco.Money == m0 - def.price && g.OwnedList.Count == 1 && StuckRescue.Clear(Flat(g.OwnedList[0].vehicle.transform.position), 1.5f), (m0 - eco.Money) + "");
        T.Check("Garage: the same one cannot be bought twice", !g.Buy("pickup_double"));
        var v = g.OwnedList[0].vehicle;
        T.Check("Garage: it is what the catalogue says", Math.Abs(v.maxSpeed * 3.6f - def.top) < 0.1f && v.CargoCapacity >= def.cargo && v.CanTow && VehicleSwitcher.All().Contains(v) && VehicleSwitcher.VehicleName(v) == "Double-cab pickup");
        for (int i = 0; i < 10; i++) FakeEngine.Tick(Dt);
        T.Check("Garage: stands on its wheels", Math.Abs(v.transform.position.y - v.rideHeight) < 0.03f, v.transform.position.y + "");
        // drive, HUD, load at the bay
        v.Interact(); FakeEngine.Tick(Dt);
        T.Check("Garage: you can drive it", v.IsDriving && Vehicle.Current == v);
        v.SurfaceOverride = DriveSurface.Asphalt; v.RefreshSurface();
        for (int i = 0; i < 500; i++) v.StepDrive(1f, 0f, false, Dt);
        T.Check("Garage: a pickup is faster than the farm truck", v.Speed > FarmTruck.Instance.maxSpeed * 1.6f, v.Speed * 3.6f + " km/h");
        T.SetProp(v, "Speed", 0f); v.SurfaceOverride = null;
        string crop = eco.Data.goods[0].id;
        ((Dictionary<string, float>)T.Get(eco, "storage"))[crop] = 60f;
        var bay = DeliveryZone.LoadingBay.transform.position;
        v.RescueTo(bay, 0f); for (int i = 0; i < 160; i++) FakeEngine.Tick(Dt);
        T.Check("Garage: loads farm goods at the loading bay", v.CargoWeight > 1f && v.CargoWeight <= v.CargoCapacity + 0.5f, v.CargoWeight + "");
        T.Check("Garage: a load makes it heavier", v.TotalMass > def.mass + 1f, v.TotalMass + "");
        // refuel, repair, paint
        T.SetProp(v, "Fuel", 20f); for (int i = 0; i < 100; i++) FakeEngine.Tick(Dt);
        T.Check("Garage: refuels on the bay", v.Fuel > def.fuel - 2f, v.Fuel + "");
        v.Drive.EngineWear = 0.4f; int rep = v.RepairCost, m1 = eco.Money;
        T.Check("Garage: repaired for money at the workshop", v.TryRepair() && v.EngineCondition == 1f && eco.Money == m1 - rep && rep > 0);
        T.Check("Garage: repainted", VehicleConfig.BuyPaint(v, 3) && VehicleConfig.Paint(v.Id) == 3);
        T.Check("Garage: cannot be sold with someone in it", g.SellBlock(v) != null && g.SellBlock(FarmTruck.Instance) != null);
        Vector3 spot = bay + new Vector3(30f, 0f, 30f); v.RescueTo(spot, 90f); for (int i = 0; i < 10; i++) FakeEngine.Tick(Dt);
        v.Exit(); float load = v.CargoWeight, fuel = v.Fuel; string uid = g.OwnedList[0].uid;
        // trailer
        T.Check("Trailer: bought", g.Buy("trailer_flat") && VehicleTrailer.All.Count == 1);
        // save and load
        g.Save(); string saved = SaveData.GetString(VehicleGarage.OwnedKey, "");
        g.ApplyState(""); T.Check("Garage: guest view cleared", g.OwnedList.Count == 0);
        SaveData.SetString(VehicleGarage.OwnedKey, saved + ";77|vehicle_of_the_future|1|2|3|4");
        T.SetProp(g, "Loaded", false); T.Set(g, "wait", 0f); FakeEngine.Tick(Dt); FakeEngine.Tick(Dt);
        var o = g.Find(uid);
        T.Check("Save: position, fuel, load, paint and trailer come back", o != null && o.vehicle != v && Vector3.Distance(Flat(o.vehicle.transform.position), Flat(spot)) < 0.6f && Math.Abs(o.vehicle.Fuel - fuel) < 0.1f
            && Math.Abs(o.vehicle.CargoWeight - load) < 0.1f && VehicleConfig.Paint(o.vehicle.Id) == 3 && VehicleTrailer.All.Count(t => !t.gameObject.destroyed) == 1, o == null ? "gone" : o.vehicle.transform.position + " " + o.vehicle.Fuel + " " + o.vehicle.CargoWeight);
        g.Save();
        T.Check("Save: a vehicle this version does not know is kept in the file", SaveData.GetString(VehicleGarage.OwnedKey, "").Contains("77|vehicle_of_the_future"));
        // co-op: the same text gives the same yard
        string st = g.StateString(); g.ApplyState(st);
        T.Check("Co-op: applying the host's list twice changes nothing", g.StateString() == st && g.OwnedList.Count == 2);
        v = g.Find(uid).vehicle;
        T.Check("Selling: not with goods on board", g.SellBlock(v) == "Unload first");
        v.ClearCargo(); int m2 = eco.Money, val = g.SellValue(g.Of(v));
        T.Check("Selling: pays 60 % for a good one and it is gone", g.Sell(v) == val && val > def.price * 0.55f && val <= def.price * 0.6f && eco.Money == m2 + val && g.Find(uid) == null && !SaveData.GetString(VehicleGarage.OwnedKey, "").Contains("pickup_double"), val + "");
        lvl.SetValue(state, lvl0);
    }

    // ---------------------------------------------------------------- loaded trailer on a 15 % road
    static void Grade()
    {
        Physics.GroundFn = (x, z) => 0.15f * z;
        var tractor = Tractor.Instance; var trailer = VehicleTrailer.All.First(t => !t.gameObject.destroyed);
        T.SetProp(tractor, "ActiveImplement", Implement.None);
        tractor.Interact(); FakeEngine.Tick(Dt);
        tractor.RescueTo(new Vector3(500f, 0.15f * 500f, 500f), 0f);
        tractor.SurfaceOverride = DriveSurface.DirtRoad; tractor.RefreshSurface();
        trailer.PlaceBehind(tractor.TowPoint, 0f); FakeEngine.Tick(Dt);
        Tap(kb.bKey);
        T.Check("Trailer: B hitches it to the tractor", tractor.Trailer == trailer && tractor.CargoCapacity >= trailer.Def.cargo && tractor.TotalMass > tractor.emptyMass + trailer.Def.mass - 1f);
        tractor.Cargo["wheat"] = 200f; tractor.RefreshSurface();
        for (int i = 0; i < 100; i++) FakeEngine.Tick(Dt);
        float hold = tractor.transform.position.z;
        for (int i = 0; i < 100; i++) FakeEngine.Tick(Dt);
        T.Check("Grade: a loaded trailer does not pull the tractor back down 15 %", Math.Abs(tractor.transform.position.z - hold) < 0.1f, tractor.transform.position.z - hold + " m");
        kb.wKey.isPressed = true; float angle = 0f, off = 0f;
        for (int i = 0; i < 500; i++) { kb.dKey.isPressed = i > 200 && i < 260; FakeEngine.Tick(Dt); angle = Math.Max(angle, Math.Abs(trailer.Angle)); var p = trailer.transform.position; off = Math.Max(off, Math.Abs(p.y - 0.15f * p.z)); }
        kb.wKey.isPressed = kb.dKey.isPressed = false;
        T.Check("Grade: it climbs with it, the trailer follows on its wheels", tractor.transform.position.z > hold + 15f && angle < VehicleTrailer.MaxAngle - 1f && off < 0.3f && Vector3.Distance(trailer.Eye, tractor.TowPoint) < 0.7f,
            (tractor.transform.position.z - hold) + " m, angle " + angle + ", height " + off + ", eye " + Vector3.Distance(trailer.Eye, tractor.TowPoint));
        for (int i = 0; i < 200; i++) FakeEngine.Tick(Dt);
        kb.spaceKey.isPressed = true; for (int i = 0; i < 60; i++) tractor.StepDrive(0f, 0f, true, Dt); kb.spaceKey.isPressed = false;
        Tap(kb.bKey);
        T.Check("Trailer: stays hitched while it carries what the tractor cannot", tractor.Trailer == trailer);
        tractor.ClearCargo(); T.SetProp(tractor, "Speed", 0f); Tap(kb.bKey);
        T.Check("Trailer: left where it is when empty", tractor.Trailer == null && trailer.Tow == null);
        T.SetProp(tractor, "Speed", 0f); tractor.Exit(); tractor.SurfaceOverride = null;
        Physics.GroundFn = null;
    }

    // ---------------------------------------------------------------- dirt, implements, combine
    static void Machines_()
    {
        var truck = FarmTruck.Instance; var w = VehicleWear.Of(truck); w.Wash();
        w.Tick(1000f, 60f, DriveSurface.Sand, false, false, false); float dust = w.Dust;
        w.Tick(200f, 30f, DriveSurface.WetField, true, false, false); float mud = w.Mud;
        w.Tick(0f, 60f, DriveSurface.Asphalt, true, true, false); float rained = w.Dust;
        w.Tick(0f, 10f, DriveSurface.Asphalt, false, false, true);
        T.Check("Dirt: sand dusts, wet fields muddy, rain rinses, the workshop washes", dust > 0.3f && dust < 0.6f && mud > 0.3f && rained < dust - 0.4f && w.Dust == 0f && w.Mud == 0f, dust + " " + mud + " " + rained);

        // a plough made of named nodes, as in the model file
        var go = new GameObject("Plow"); go.transform.position = new Vector3(900f, 0.75f, 900f);
        Func<string, Transform, Vector3, Transform> node = (n, p, at) => { var t = new GameObject(n).transform; t.SetParent(p, false); t.localPosition = at; return t; };
        var body = node("Body", go.transform, new Vector3(0f, -0.75f, 0f)); var beam = node("Beam", body, new Vector3(0f, 0.8f, -0.6f)); var disc = node("Coulter_Down", beam, new Vector3(0.7f, -0.5f, -3f));
        var im = go.AddComponent<ImplementModel>(); T.SetProp(im, "Kind", Implement.Plow);
        typeof(ImplementModel).GetMethod("Find", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(im, new object[] { go.transform });
        Action<float, float> run = (sec, v) => { for (float t = 0f; t < sec; t += Dt) { go.transform.position += Vector3.forward * (v * Dt); im.Step(Dt); } };
        run(1f, 2f);
        T.Check("Plough: in the ground its disc rolls with the way driven", im.Lift < 0.01f && im.Spin > 100f && Math.Abs(body.localPosition.y + 0.75f) < 0.01f, im.Lift + " " + im.Spin);
        im.SetState(false, false); run(3f, 0f); float up = im.Lift, spin = im.Spin; run(1f, 2f);
        T.Check("Plough: lifts out and stops rolling", Math.Abs(up - 0.45f) < 0.03f && im.Spin == spin, up + "");
        im.SetState(true, false); float high = 0f; for (int i = 0; i < 400; i++) { im.Step(Dt); high = Math.Max(high, im.Lift); }
        T.Check("Plough: turns over in the air, then goes back in", high > 0.6f && Math.Abs(im.Turn - 180f) < 1f && im.Lift < 0.02f, high + " " + im.Turn + " " + im.Lift);
        UnityEngine.Object.Destroy(go);

        // hitching: it moves onto the pins instead of jumping
        go = new GameObject("Cultivator"); go.transform.position = new Vector3(900f, 0.75f, 900f);
        var model = node("model", go.transform, Vector3.zero); node("Body", model, Vector3.zero);
        im = go.AddComponent<ImplementModel>(); T.SetProp(im, "Kind", Implement.Cultivator);
        typeof(ImplementModel).GetMethod("Find", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(im, new object[] { model });
        Vector3 stood = go.transform.position + new Vector3(0.8f, 0f, -2.4f), was = stood; im.GlideFrom(stood, Quaternion.Euler(0f, 25f, 0f)); float jump = Vector3.Distance(model.position, stood);
        for (int i = 0; i < 60; i++) { im.Step(Dt); jump = Math.Max(jump, Vector3.Distance(model.position, was)); was = model.position; }
        T.Check("Hitching: the implement glides onto the pins (no jump)", jump < 0.12f && !im.Gliding && model.localPosition.magnitude < 1e-4f && Quaternion.Angle(model.localRotation, Quaternion.identity) < 0.1f, jump + "");
        UnityEngine.Object.Destroy(go);

        // hydraulic cylinders keep pointing at each other
        var mach = new GameObject("machine").transform; var frame = node("Body", mach, Vector3.zero); var arm = node("Feeder", frame, new Vector3(0f, 1.5f, 1.4f));
        var barrel = node("Ram_A_Barrel", frame, new Vector3(0f, 0.7f, 1.6f)); var rod = node("Ram_A_Rod", arm, new Vector3(0f, -1f, 1.3f));
        var rams = new MachineRams(mach); Vector3 along = barrel.InverseTransformPoint(rod.position).normalized;
        arm.localRotation = Quaternion.AngleAxis(-20f, Vector3.right); rams.Aim();
        T.Check("Machines: a cylinder follows the part it lifts", rams.Count == 1 && Vector3.Angle(barrel.rotation * along, rod.position - barrel.position) < 0.2f && Vector3.Angle(rod.rotation * -along, barrel.position - rod.position) < 0.2f);
        UnityEngine.Object.Destroy(mach.gameObject);

        // the model files' nested parts are put right from the json
        var js = File.ReadAllText(System.IO.Path.Combine(FakeEngine.ResourcesRoot, "Models/Machines/SeedDrill/SeedDrill.json"));
        var sd = new GameObject("SeedDrill").transform; var b2 = node("Body", sd, Vector3.zero); var op = node("Openers", b2, new Vector3(0f, 1.17f, -0.19f)); op.localRotation = Quaternion.Euler(90f, 0f, 0f);
        var df = node("Discs_Front", op, new Vector3(0f, 0.32f, 0.23f)); var l1 = node("Discs_Front_L1", df, new Vector3(0f, 0.2f, -0.66f)); l1.localRotation = Quaternion.Euler(90f, 0f, 0f);
        VehicleSkin.Straighten(sd, js);
        T.Check("Machines: turned parts stand where the json says", Vector3.Distance(df.position, new Vector3(0f, -0.62f, -0.94f)) < 0.01f && Vector3.Distance(l1.position, df.position) < 0.001f && Quaternion.Angle(l1.rotation, Quaternion.identity) < 0.1f && Vector3.Distance(op.position, new Vector3(0f, -0.19f, -0.42f)) < 0.01f, df.position + " " + op.position);

        // the combine cuts a ripe field
        var def = VehicleCatalogue.Find("combine");
        var c = CatalogueVehicle.Create(def, "test", new Vector3(900f, 0f, 940f), 0f) as CombineVehicle;
        T.Check("Combine: a vehicle of its own that steers with the back wheels", c != null && c.rearSteer);
        c.Interact(); FakeEngine.Tick(Dt); Tap(kb.vKey);
        for (int i = 0; i < 200; i++) FakeEngine.Tick(Dt);
        T.Check("Combine: V lowers the header and starts it", c.HeaderDown && c.Running > 0.95f);
        c.SurfaceOverride = DriveSurface.Field; c.RefreshSurface(); for (int i = 0; i < 600; i++) c.StepDrive(1f, 0f, false, Dt);
        T.Check("Combine: keeps to working speed with the header down", c.Speed <= CombineVehicle.WorkSpeed + 0.05f && c.Speed > 1f, c.Speed * 3.6f + "");
        // a real ripe field: cut a strip, then over the side into the truck
        var ff = FarmFields.Instance; var fld = ff.Fields[0]; ff.Tank.kg = 0f; ff.Tank.crop = "";
        FC.Whole(fld, FieldTool.Plough); FC.Whole(fld, FieldTool.Seeder, true, "wheat"); FC.Ripen(fld);
        int ripe = FC.Ripe(fld); c.SurfaceOverride = null;
        c.RescueTo(fld.center - fld.Rotation * Vector3.forward * (fld.depth * 0.5f - 1f), fld.yaw); T.SetProp(c, "Speed", 1.5f);   // the field may lie right behind the pen: start on it
        if (!c.HeaderDown) c.ToggleHeader();
        kb.wKey.isPressed = true; for (int i = 0; i < 700; i++) FakeEngine.Tick(Dt); kb.wKey.isPressed = false;
        float grain = ff.Tank.kg;
        T.Check("Combine: cuts the ripe wheat under its header into the tank", ripe > 0 && FC.Ripe(fld) < ripe && grain > 5f && ff.Tank.crop == "wheat" && c.CellsCut > 0, ripe + " -> " + FC.Ripe(fld) + ", " + grain + " kg, last hit " + (c.LastObstacle != null ? c.LastObstacle.name : "-"));
        c.ToggleHeader(); c.RescueTo(new Vector3(1200f, 0f, 1200f), 0f); truck.ClearCargo(); truck.RescueTo(c.transform.position + new Vector3(-5f, 0f, 0f), 0f); T.SetProp(c, "Speed", 0f);
        for (int i = 0; i < 600; i++) FakeEngine.Tick(Dt);   // the pipe swings out first
        T.Check("Combine: empties over the side into the truck next to it", ff.Tank.kg < 0.01f && truck.CargoWeight > 5f, ff.Tank.kg + " left, " + truck.CargoWeight + " kg on the truck");
        truck.ClearCargo();
        Machines(ff, fld, c, truck);
        T.SetProp(c, "Speed", 0f); c.Exit(); FakeEngine.Tick(Dt); FakeEngine.Tick(Dt);
        T.Check("Combine: the header comes up when you get out", !c.HeaderDown);
        UnityEngine.Object.Destroy(c.gameObject);

        // J in the tractor: get out and let a hired driver do the field's next job
        var trk = Tractor.Instance; EconomyManager.Instance.AddMoney(500); FC.Whole(fld, FieldTool.Plough);
        trk.RescueTo(new Vector3(1200f, 0f, 1200f), 0f); trk.Interact(); FakeEngine.Tick(Dt); FakeEngine.Tick(Dt); Tap(kb.jKey);
        T.Check("Hire a driver: away from any field you stay in the seat", trk.IsDriving && !FieldDriver.Ensure().Active);
        for (int i = 0; i < fld.Cells; i++) { fld.ground[i] = (byte)Ground.Untilled; fld.crop[i] = 0; }
        trk.RescueTo(fld.center, fld.yaw); FakeEngine.Tick(Dt); Tap(kb.jKey);
        T.Check("Hire a driver: J on a field gets you out and he starts", !trk.IsDriving && FieldDriver.Instance.Active && FieldDriver.Instance.Field == fld, trk.IsDriving + " " + FieldDriver.BestTool(fld));
        FieldDriver.Dismiss(null);
        // colours of the traffic
        var cols = Enumerable.Range(0, 60).Select(i => TrafficVehicle.ColourOf(VehicleCatalogue.Find("sedan_old"), "najd", i)).Distinct().Count();
        T.Check("Traffic: several colours, taxis keep theirs", cols >= 6 && Enumerable.Range(0, 60).All(i => TrafficVehicle.ColourOf(VehicleCatalogue.Find("taxi"), "najd", i) == null), cols + "");
        TrafficVehicle.JoinWorldTraffic();
        var look = WorldTraffic.Factory(new GameObject("street").transform, "nile_delta", 5);
        T.Check("Traffic: the open world gets its cars from the catalogue", look != null && look.length > 1.5f && look.root != null && look.drive != null);
        WorldTraffic.Factory = null;
    }

    static void Machines(FarmFields ff, FarmField fld, CombineVehicle c, FarmTruck truck)
    {
        var eco = EconomyManager.Instance;
        // the tank fits the field: a pass is seen in it
        var tank = new HarvestTank(); tank.Fit(910f);
        float small = tank.capacity; tank.Fit(65000f); float big = tank.capacity; tank.kg = 500f; tank.Fit(910f);
        T.Check("Tank: about one small field, larger on large land, never smaller than what is in it", small >= 910f && small <= 1100f && big == HarvestTank.Large && tank.capacity == big, small + " " + big + " " + tank.capacity);
        tank.Set("wheat", 8000f, 0f); T.Check("Tank: an old save with more in it loses nothing", tank.kg == 8000f && tank.capacity >= 8000f);
        T.Check("Tank: one pass of the combine moves it by 10 % or more", FcData.Crop("wheat").yieldT * 1000f * Prices.LandScale * fld.Hectares * 0.5f * CombineVehicle.Width / fld.width / small > 0.1f);

        // the heap rises with every kilo, first on the truck, then on the trailer
        truck.ClearCargo(); T.SetProp(c, "Speed", 0f); float last = 0f; bool rises = true;
        foreach (float kg in new[] { 60f, 200f, 500f, 900f, 1400f }) { truck.Cargo["wheat"] = kg; for (int i = 0; i < 90; i++) FakeEngine.Tick(Dt); rises &= truck.OwnBed != null && truck.OwnBed.HeapTop > last + 0.03f; last = truck.OwnBed != null ? truck.OwnBed.HeapTop : 0f; }
        T.Check("Load: the heap on the bed rises with the load", rises && last > 0.5f && last < 1f, last + "");
        truck.ClearCargo(); for (int i = 0; i < 90; i++) FakeEngine.Tick(Dt); T.Check("Load: an empty bed shows nothing", truck.OwnBed.HeapTop == 0f);

        // a second to go down
        if (c.HeaderDown) c.ToggleHeader(); for (int i = 0; i < 150; i++) FakeEngine.Tick(Dt);
        c.ToggleHeader(); bool at0 = c.HeaderReady; float t = 0f; while (!c.HeaderReady && t < 4f) { FakeEngine.Tick(Dt); t += Dt; }
        T.Check("Combine: the header needs about a second to come down before it cuts", !at0 && t > 0.6f && t < 1.6f, t + " s");
        var tr = Tractor.Instance; if (tr.ActiveImplement == Implement.None) tr.Attach(Implement.Plow);
        tr.SetLowered(false); for (int i = 0; i < 80; i++) FakeEngine.Tick(Dt); tr.SetLowered(true); at0 = tr.ToolDown; t = 0f; while (!tr.ToolDown && t < 4f) { FakeEngine.Tick(Dt); t += Dt; }
        T.Check("Tractor: so does the implement", !at0 && t > 0.6f && t < 1.3f, t + " s");

        // side by side while driving: into your own truck, and into a friend's
        ff.Tank.Set("wheat", 200f, 1000f); c.RescueTo(new Vector3(1200f, 0f, 1200f), 0f); truck.RescueTo(c.transform.position + new Vector3(-4.5f, 0f, 0f), 0f);
        T.SetProp(c, "Speed", 2f); T.SetProp(truck, "Speed", 2.3f);
        T.Check("Unloading: allowed side by side at the same pace, not when one races past", GrainFlow.Meet(truck, c) && !Racing(truck, c));
        truck.SetRemoteDriven(true); float store = eco.Stored("wheat"), before = ff.Tank.kg;
        for (int i = 0; i < 240; i++) { T.SetProp(c, "Speed", 2f); T.SetProp(truck, "Speed", 2f); truck.transform.position = c.transform.position + new Vector3(-4.5f, 0f, 0f); FakeEngine.Tick(Dt); }
        float gone = before - ff.Tank.kg;
        T.Check("Unloading: the combine pours into a friend's moving pickup, every kilo exists once", gone > 50f && Math.Abs(eco.Stored("wheat") - store - gone) < 0.1f && Math.Abs(truck.SeenKg - gone) < 0.1f && truck.Cargo.Count == 0, gone + " store +" + (eco.Stored("wheat") - store) + " seen " + truck.SeenKg);
        ff.Tank.kg = 0f; truck.SetRemoteDriven(false); FakeEngine.Tick(Dt); T.Check("Unloading: when he gets out nobody can sell it a second time", truck.SeenKg == 0f && truck.CargoWeight == 0f);
        ff.Tank.Set("", 0f, 0f);

        // rows at the width the strip shows, hands not quite steady
        foreach (var kind in new[] { Implement.Plow, Implement.Seeder, Implement.Harvester })
        {
            var tool = FarmTools.ToolOf(kind); float w = FarmTools.Width(kind); var ctx = new WorkContext { tool = tool, crop = "wheat" };
            FC.Whole(fld, FieldTool.Plough); if (kind == Implement.Plow) for (int i = 0; i < fld.Cells; i++) { fld.ground[i] = (byte)Ground.Stubble; fld.crop[i] = 0; }
            if (kind == Implement.Harvester) { FC.Whole(fld, FieldTool.Seeder, true, "wheat"); FC.Ripen(fld); }
            if (kind == Implement.Seeder) fld.ground[7] = (byte)Ground.Untilled;                          // one clod the plough missed
            for (float x = -fld.width * 0.5f + w * 0.5f; x < fld.width * 0.5f + w * 0.4f; x += w)
            {
                Vector3 p = fld.center + fld.Rotation * new Vector3(x, 0f, -fld.depth * 0.5f - 1f); ctx.prevDir = Vector3.zero;
                for (float z = -fld.depth * 0.5f; z < fld.depth * 0.5f + 1.5f; z += 0.3f) { Vector3 q = fld.center + fld.Rotation * new Vector3(x + 0.12f * Mathf.Sin(z), 0f, z); FieldWork.Paint(fld, p, q, w + FarmTools.EdgeAssist * 2f, ctx); ctx.prevDir = q - p; p = q; }
            }
            int left; FieldWork.Done(fld, tool, null, out left);
            T.Check("Rows: " + kind + " driven side by side at its shown width leaves no gaps, also behind an odd cell", left == 0, left + " of " + fld.Cells);
        }

        // the loop on the headland
        var loop = new List<Vector2>(); bool fine = true; string sizes = "";
        foreach (float side in new[] { 2.9f, -4.7f, 8.3f, 12f })
        {
            FieldDriver.HeadlandTurn(side, 1.8f, FieldDriver.TurnRadius, loop); float top = loop.Max(p => p.y), jump = 0f; for (int i = 1; i < loop.Count; i++) jump = Math.Max(jump, Mathf.Abs(loop[i].x - loop[i - 1].x) + Mathf.Abs(loop[i].y - loop[i - 1].y));
            var end = loop[loop.Count - 1]; fine &= Math.Abs(end.x - side) < 0.05f && Math.Abs(end.y + 1.8f) < 0.05f && top < 12f && (jump < 1f || Math.Abs(side) > 2f * FieldDriver.TurnRadius); sizes += " " + side + ":" + top + "/" + jump;
        }
        T.Check("Driver: the turn ends on the next row, one loop within 12 m", fine, sizes);
        T.Check("Cab: the needle sweeps from low left over the top to low right", CabView.Angle(0f) == 120f && CabView.Angle(0.5f) == 0f && CabView.Angle(1f) == -120f && CabView.Angle(9f) == -120f);
    }
    static bool Racing(Vehicle v, Vehicle c) { T.SetProp(v, "Speed", 7f); bool r = GrainFlow.Meet(v, c); T.SetProp(v, "Speed", 2f); return r; }

    // ---------------------------------------------------------------- traffic looks
    static void Traffic()
    {
        var root = new GameObject("Traffic test");
        var t = TrafficVehicle.Create(root.transform, VehicleCatalogue.Find("sedan_family"));
        T.Check("Traffic: only a look (no body, no colliders)", t != null && t.GetComponentsInChildren<Rigidbody>().Length == 0 && t.GetComponentsInChildren<Collider>().Count(c => c.enabled && !c.destroyed) == 0);
        var cam = Camera.main; t.transform.position = cam.transform.position + new Vector3(10f, 0f, 0f);
        t.Drive(5f, 0f, false, 0, 0.1f);
        float want = 5f * 0.1f / t.Def.wheelRadius * Mathf.Rad2Deg;
        T.Check("Traffic: wheels turn as far as it drove", Math.Abs(t.WheelSpin - want) < 0.5f && t.Detailed, t.WheelSpin + " vs " + want);
        for (int i = 0; i < 40; i++) t.Drive(5f, 20f, false, 1, 0.02f);
        T.Check("Traffic: front wheels steer", Math.Abs(t.SteerDeg - 20f) < 1f, t.SteerDeg + "");
        float spin = t.WheelSpin; t.transform.position = cam.transform.position + new Vector3(500f, 0f, 0f); t.Drive(5f, 0f, false, 0, 0.1f);
        T.Check("Traffic: nothing is computed far away", !t.Detailed && t.WheelSpin == spin);
        int honks = 0; Action<TrafficVehicle> hk = x => honks++; TrafficVehicle.Honked += hk; t.Honk(); t.Honk(); TrafficVehicle.Honked -= hk;
        T.Check("Traffic: one honk at a time", honks == 1);
        UnityEngine.Object.Destroy(root);
    }
}
