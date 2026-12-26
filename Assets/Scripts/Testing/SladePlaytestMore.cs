#if UNITY_5_3_OR_NEWER
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Scenarios load_save, vehicles, tour, storm, night, and the 60 fps clips of them.</summary>
public partial class SladePlaytest
{
    // ------------------------------------------------------------------ load and save

    private Color32[] Thumb() { var tex = ScreenCapture.CaptureScreenshotAsTexture(); var o = new Color32[32 * 18]; for (int y = 0; y < 18; y++) for (int x = 0; x < 32; x++) o[y * 32 + x] = tex.GetPixelBilinear((x + 0.5f) / 32f, (y + 0.5f) / 18f); Destroy(tex); return o; }

    /// <summary>Saves outside, looking over the farm, changes things, loads, and compares everything a player would miss, the picture too. Then once more from the main menu.</summary>
    private IEnumerator LoadSaveBody()
    {
        yield return CloseAll(); Vector3 at = FarmFields.Instance.GridCenter; yield return Walk(at, 14f, 40f); Vector3 look = at + Vector3.up * 1.5f; yield return Aim(() => look, 2f, 60);
        var well = Nearest<WellController>(Body.position); bool wellOn = well != null && well.IsRunning; string goal = GoalId(); float store = EconomyManager.Instance.StorageWeight, yaw = Camera.main.transform.eulerAngles.y; string time = WorldClock.Instance.TimeText(); var weather = WorldClock.Instance.Weather;
        yield return SaveBody(); yield return Shot("before_load", 8); yield return new WaitForEndOfFrame(); var a = Thumb();
        yield return LoadBody(); yield return new WaitForEndOfFrame(); var b = Thumb();
        Compare(a, b, "after loading"); well = Nearest<WellController>(Body.position);
        Expect((well != null && well.IsRunning) == wellOn, "the well " + (wellOn ? "stopped" : "runs") + " after loading"); Expect(GoalId() == goal, "goal " + goal + " became " + GoalId() + " after loading");
        Expect(Mathf.Abs(EconomyManager.Instance.StorageWeight - store) < 0.5f, "storage " + store + " became " + EconomyManager.Instance.StorageWeight + " kg after loading");
        Expect(Mathf.Abs(Mathf.DeltaAngle(yaw, Camera.main.transform.eulerAngles.y)) < 10f, "the player looks " + Mathf.Abs(Mathf.DeltaAngle(yaw, Camera.main.transform.eulerAngles.y)).ToString("F0") + " degrees elsewhere after loading");
        Expect(WorldClock.Instance.Weather == weather, "weather " + weather + " became " + WorldClock.Instance.Weather); Note("clock " + time + " -> " + WorldClock.Instance.TimeText());
        for (int i = 1; i <= 3; i++) { Vector3 dir = Quaternion.Euler(0f, 90f, 0f) * Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up).normalized; Vector3 p = Camera.main.transform.position + dir * 20f; yield return Aim(() => p, 3f, 50); yield return Shot("loaded_turn_" + i * 90); }
        yield return LoadBody(); yield return Shot("loaded_twice", 8);
        Vector3 s = Body.position; Hold(Key.W, true); yield return Game(1.5f); Hold(Key.W, false); Expect(Flat(s, Body.position) > 0.5f, "W does not move the player after loading");
    }
    private void Compare(Color32[] a, Color32[] b, string when)
    {
        double d = 0; for (int i = 0; i < a.Length; i++) d += Math.Abs(a[i].r - b[i].r) + Math.Abs(a[i].g - b[i].g) + Math.Abs(a[i].b - b[i].b);
        d /= a.Length * 3; Note("picture " + when + " differs by " + d.ToString("F0") + " of 255"); Expect(d < 45, "the picture " + when + " is very different (" + d.ToString("F0") + " of 255) from before");
    }

    // ------------------------------------------------------------------ vehicles

    private IEnumerator Vehicles(bool clips)
    {
        var all = new List<Vehicle>(FindObjectsByType<Vehicle>(FindObjectsSortMode.None)); all.Sort((x, y) => string.CompareOrdinal(x.name, y.name));
        foreach (var v in all) { var w = v; yield return Step("vehicle_" + Clean(v.name), 420f, VehicleBody(w)); }
        if (all.Count == 0) AddIssue("rig", "no vehicle on the map");
    }
    private static string Clean(string s) => System.Text.RegularExpressions.Regex.Replace(s.ToLowerInvariant(), "[^a-z0-9]+", "_").Trim('_');

    private IEnumerator VehicleBody(Vehicle v)
    {
        string n = Clean(v.name); yield return CloseAll(); if (Vehicle.Current != null) yield return OnFoot();
        Vector3 c = v.transform.position + Vector3.up; float r = Mathf.Max(4.5f, v.BodyHalfExtents.z * 2.6f);
        yield return Tour(n + "_front", c + v.transform.rotation * new Vector3(r * 0.7f, 0.7f, r), c); yield return Tour(n + "_side", c + v.transform.rotation * new Vector3(r * 1.15f, 0.2f, 0f), c); yield return Tour(n + "_back", c + v.transform.rotation * new Vector3(-r * 0.7f, 1.2f, -r), c);
        yield return Use(v, n); yield return Until(() => Vehicle.Current == v, 10f, "sitting in the " + n); if (CutsceneDirector.Busy) yield return Film("vehicle_" + n);
        yield return Game(1f); yield return Shot(n + "_seat");
        Pace(0.02f, 20); Vector3 p0 = v.transform.position; float top = 0f, tilt = 0f, jump = 0f, last = v.transform.position.y; int hits = v.ImpactCount;
        Hold(Key.W, true); float t0 = Time.time, half = -1f;
        while (Time.time - t0 < 8f) { yield return null; if (half < 0f && v.Speed > 5f) half = Time.time - t0; top = Mathf.Max(top, v.Speed); tilt = Mathf.Max(tilt, Vector3.Angle(v.transform.up, Vector3.up)); jump = Mathf.Max(jump, Mathf.Abs(v.transform.position.y - last)); last = v.transform.position.y; Hold(Key.D, Time.time - t0 > 3f && Time.time - t0 < 4.5f); Hold(Key.A, Time.time - t0 > 5f && Time.time - t0 < 6.5f); }
        ReleaseAll(); float gone = Flat(p0, v.transform.position); CheckWheels(v, n);
        Hold(Key.Space, true); float vb = v.Speed; t0 = Time.time; while (Mathf.Abs(v.Speed) > 0.3f && Time.time - t0 < 6f) yield return null; ReleaseAll(); float brake = Time.time - t0; yield return Shot(n + "_driving", 3);
        p0 = v.transform.position; Hold(Key.S, true); yield return Game(3f); ReleaseAll(); float back = Flat(p0, v.transform.position); Hold(Key.Space, true); yield return Game(1.5f); ReleaseAll();
        Note(n + ": " + gone.ToString("F0") + " m in 8 s, top " + (top * 3.6f).ToString("F0") + " km/h, 18 km/h after " + half.ToString("F1") + " s, brakes from " + (vb * 3.6f).ToString("F0") + " in " + brake.ToString("F1") + " s, reverse " + back.ToString("F1") + " m, most tilt " + tilt.ToString("F0") + " deg, biggest height step " + (jump * 100f).ToString("F0") + " cm, impacts " + (v.ImpactCount - hits));
        if (v.ImpactCount > hits) Note(n + " bumped into " + (v.LastObstacle != null ? NetIds.Path(v.LastObstacle.transform) + " at " + v.LastObstacle.bounds.center : "?") + ", stands at " + v.transform.position); Expect(gone > 8f, "W moved the " + n + " only " + gone.ToString("F1") + " m in 8 s"); Expect(back > 1f, "S does not reverse the " + n); Expect(tilt < 40f, n + " tilted " + tilt.ToString("F0") + " degrees"); Expect(jump < 0.3f, n + " jumped " + (jump * 100f).ToString("F0") + " cm in one frame");
        yield return Press(Key.E); yield return Game(1f); Expect(Vehicle.Current == null, "E does not leave the " + n);
    }
    /// <summary>Wheels must touch the ground: neither hang nor be sunk.</summary>
    private void CheckWheels(Vehicle v, string n)
    {
        if (v.wheels == null) return;
        foreach (var w in v.wheels)
        {
            if (w == null) continue; var r = w.GetComponentInChildren<Renderer>(); if (r == null) continue; RaycastHit h; float ground = float.MinValue;
            foreach (var x in Physics.RaycastAll(r.bounds.center + Vector3.up * 2f, Vector3.down, 6f, Build.GroundMask, QueryTriggerInteraction.Ignore)) if (!x.transform.IsChildOf(v.transform) && x.point.y > ground) { ground = x.point.y; h = x; }
            var mf = r.GetComponent<MeshFilter>(); float half = mf != null && mf.sharedMesh != null ? Mathf.Max(mf.sharedMesh.bounds.extents.y, mf.sharedMesh.bounds.extents.z) * w.lossyScale.y : r.bounds.extents.y;   // a turned wheel's box is bigger than the wheel
            float gap = r.bounds.center.y - half - ground; if (ground > float.MinValue && (gap > 0.12f || gap < -0.18f)) AddIssue("wheel", n + ": " + w.name + (gap > 0 ? " hangs " : " is sunk ") + Mathf.Abs(gap).ToString("F2") + " m");
        }
    }

    // ------------------------------------------------------------------ all places like a visitor

    private IEnumerator TourAll()
    {
        yield return Step("greenhouse_look", 400f, GreenhouseLookBody());
        yield return Step("tour_places_from_above", 1500f, PlacesBody());
        var ow = OpenWorld.Instance; if (ow == null || !ow.IsBuilt) yield break;
        foreach (var p in ow.Layout.Pois) { var q = p; if (q.kind == PoiKind.Farm) continue; yield return Step("visit_" + q.id, 200f, VisitBody(q)); }
    }
    /// <summary>The greenhouses outside and inside, the control cabinet and the beds, at noon and at dusk.</summary>
    private IEnumerator GreenhouseLookBody()
    {
        var clock = WorldClock.Instance; clock.ApplyRemote(clock.Day, 0.25f, Weather.Sunny); yield return Game(2f);
        foreach (var g in FindObjectsByType<GreenhouseManager>(FindObjectsSortMode.None))
        {
            var t = GreenhouseHouse.Of(g); Need(t != null, g.name + " has no house"); string n = "gh_" + g.name + "_";
            yield return Tour(n + "outside", t.TransformPoint(new Vector3(-12f, 5f, -17f)), t.TransformPoint(new Vector3(0f, 2f, 0f)));
            yield return Tour(n + "door", t.TransformPoint(new Vector3(0.6f, 1.75f, -14f)), t.TransformPoint(new Vector3(0f, 2f, 0f)));
            yield return Tour(n + "inside", t.TransformPoint(new Vector3(-0.1f, 1.75f, -8f)), t.TransformPoint(new Vector3(0f, 1.3f, 6f)));
            yield return Tour(n + "inside_back", t.TransformPoint(new Vector3(-0.1f, 1.75f, 8f)), t.TransformPoint(new Vector3(0f, 1.3f, -6f)));
            yield return Tour(n + "beds", t.TransformPoint(new Vector3(-0.1f, 1.9f, -1f)), t.TransformPoint(new Vector3(2.2f, 0.4f, 2.5f)));
            var s = g.GetComponentInChildren<ControllStation>(); Vector3 at = s.transform.position;
            yield return Tour(n + "station", at + t.right * 1.9f + t.forward * 0.5f + Vector3.up * 1f, at + Vector3.up * 0.2f);
        }
        // every bed ripe, close up: the plants must be the crop of its prompt
        foreach (var g in FindObjectsByType<GreenhouseManager>(FindObjectsSortMode.None)) foreach (ModuleType m in System.Enum.GetValues(typeof(ModuleType))) g.OptimizeModule(m);
        yield return Game(1f); foreach (var b in FindObjectsByType<Cropbed>(FindObjectsSortMode.None)) b.SetRemoteGrowth(1f); yield return Game(1.5f);
        var looks = FindAnyObjectByType<CropbedVisuals>();
        foreach (var g in FindObjectsByType<GreenhouseManager>(FindObjectsSortMode.None))
        {
            var t = GreenhouseHouse.Of(g);
            foreach (var b in g.Cropbeds)
            {
                string on = looks.CropOn(b, out int n), its = b.Crop != null ? b.Crop.id : null; Note(g.name + "/" + b.name + ": " + n + " x " + on + ", stage " + looks.StageOf(b)); Expect(on == its, b.name + " shows " + on + " but grows " + its);
                Vector3 c = b.transform.position; float side = Vector3.Dot(c - t.position, t.right) > 0f ? -1f : 1f;
                yield return Tour("bed_" + g.name + "_" + its, c + t.right * side * 1.3f - t.forward * 1.4f + Vector3.up * 1.75f, c + t.forward * 0.6f + Vector3.up * 0.35f);
            }
            yield return Tour("gh_" + g.name + "_ripe", t.TransformPoint(new Vector3(-0.1f, 1.9f, -4f)), t.TransformPoint(new Vector3(0f, 0.7f, 4f)));
        }
        clock.ApplyRemote(clock.Day, 0.5f, Weather.Sunny); yield return Game(2f);
        foreach (var g in FindObjectsByType<GreenhouseManager>(FindObjectsSortMode.None)) { var t = GreenhouseHouse.Of(g); yield return Tour("gh_" + g.name + "_dusk", t.TransformPoint(new Vector3(11f, 3f, -15f)), t.TransformPoint(new Vector3(0f, 2f, 0f))); }
    }
    private IEnumerator LookLevel() { Vector3 q = Camera.main.transform.position + Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up).normalized * 30f; yield return Aim(() => q, 2f, 40); }
    /// <summary>What a player sees who arrives by the road, and what is there to do.</summary>
    private IEnumerator VisitBody(WorldPoi p)
    {
        var ow = OpenWorld.Instance; Vector3 a = ow.OnGround(p.arrival), c = ow.OnGround(p.pos); yield return Teleport(a, 0.5f, p.id + " (arrival)"); step.helped = false;   // travelling is not what is judged here
        yield return Game(2f); Vector3 l = c + Vector3.up * 2f; yield return Aim(() => l, 2f, 60); yield return Shot("arrive_" + p.id, 6);
        yield return Walk(c, 4f, 60f); if (!wayExists) Note("the middle of " + p.id + " cannot be reached on foot: " + Flat(Body.position, c).ToString("F0") + " m away"); yield return LookLevel(); yield return Shot("at_" + p.id, 6);
        int things = 0; var names = new List<string>(); foreach (var i in FindObjectsByType<Interactable>(FindObjectsSortMode.None)) if (!(i is Vehicle) && !(i.InteractionPrompt ?? "").Contains(UiText.T("Pet")) && Flat(i.transform.position, c) < p.radius + 10f) { things++; string s = Snip(i.InteractionPrompt); if (names.Count < 8 && !names.Contains(s)) names.Add(s); }
        int people = 0; foreach (var an in FindObjectsByType<Animator>(FindObjectsSortMode.None)) if (Flat(an.transform.position, c) < p.radius + 15f) people++;
        Note(p.id + ": " + things + " things to use (" + string.Join(", ", names.ToArray()) + "), " + people + " people or animals"); if (things == 0) AddIssue("empty-place", p.id + " has nothing to use");
    }

    // ------------------------------------------------------------------ storm, night

    private IEnumerator StormWalk()
    {
        string storm = null; foreach (var e in EventDirector.Instance.AllEvents) if (e.type == "haboob") storm = e.id;
        if (storm != null) EventDirector.Instance.StartNow(storm); yield return WalkLook();
    }
    private IEnumerator StormBody()
    {
        Fast(); Vector3 l = Body.position + new Vector3(0f, 2f, 30f); yield return Aim(() => l, 3f, 40); yield return Shot("storm_before", 6);
        string storm = null; foreach (var e in EventDirector.Instance.AllEvents) if (e.type == "haboob") storm = e.id; Need(storm != null, "no dust storm on this map"); Need(EventDirector.Instance.StartNow(storm), "the storm did not start");
        yield return Film("sandstorm"); foreach (float t in new[] { 2f, 6f, 12f, 20f }) { yield return Game(t); yield return Shot("storm_" + t, 6); }
        EventDirector.Instance.EndActive(); yield return Game(6f); yield return Shot("storm_after", 6);
        var c = WorldClock.Instance; c.ApplyRemote(c.Day, 0.3f, Weather.Rain); yield return Game(8f); yield return Shot("rain", 6); c.ApplyRemote(c.Day, 0.3f, Weather.Sunny); yield return Game(8f); yield return Shot("after_rain", 6);
    }
    private IEnumerator NightWalkBody()
    {
        var c = WorldClock.Instance; Fast(); Vector3 at = FarmFields.Instance.GridCenter;
        foreach (float h in new[] { 0.48f, 0.55f, 0.75f, 0.97f })
        {
            c.ApplyRemote(c.Day, h, Weather.Sunny); yield return Game(4f); Vector3 l = at + Vector3.up; yield return Aim(() => l, 3f, 40); yield return Shot("night_" + c.TimeText().Replace(':', '_'), 8); Note(c.TimeText() + ": brightness " + lastBrightness.ToString("F0") + " of 255");
            if (h == 0.75f) { Expect(lastBrightness > 14f, "night is too dark to play: brightness " + lastBrightness.ToString("F0")); Expect(lastBrightness < 80f, "night is nearly as bright as day (noon is about 118): " + lastBrightness.ToString("F0")); yield return Walk(at, 6f, 30f); yield return Shot("night_field", 8); }
        }
    }
}
#endif
