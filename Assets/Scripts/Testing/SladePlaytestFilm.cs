#if UNITY_5_3_OR_NEWER
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Scenarios film_*: the second trailer. Every shot has one action and a camera that travels with it (low beside machines, ahead of the
/// horse, over the water). Farm work happens on the hectare "land_north", bought like a player buys it. Uses the crew of SladePlaytestTrailer.</summary>
public partial class SladePlaytest
{
    private static readonly Dictionary<string, string> Films = new Dictionary<string, string>
    {
        { "film_ride", "r_hook r_side r_trio" }, { "film_dunes", "r_caravan r_camp r_crest" },
        { "film_soil", "f_plough f_pass f_sow f_grow" }, { "film_harvest", "f_combine f_side" }, { "film_harvest2", "f_straw f_unload" },
        { "film_farm", "f_gate f_glass f_flock f_home" }, { "film_storm", "s_flee s_hit s_farm" },
        { "film_najd", "n_oasis n_town n_show n_lane" }, { "film_delta", "d_canal d_road d_fields d_flock" }, { "film_delta2", "d_barrage d_train d_fair d_village" },
        { "film_ui", "" },
    };

    private IEnumerator FilmBody(string s)
    {
        stillsOnly = Array.IndexOf(Environment.GetCommandLineArgs(), "-mazraa-stills") >= 0; clipCrf = 12;
        bool one = s.StartsWith("shot_"), delta = s.StartsWith("film_delta") || s.StartsWith("shot_d_");   // shot_<id> films one shot: a machine each if (delta) Dlc.Provider = id => true;
        yield return ToMainMenu(false); yield return NewFarm(delta ? "nile_delta" : "najd", false); yield return Step("first_day_card", 120f, CardBody());
        if (s == "film_ui") { yield return Step("menus", 900f, UiFilm()); yield break; }
        yield return Step("rig", 60f, RigBody()); string only = Arg("-mazraa-only");
        foreach (string shot in (one ? s.Substring(5) : Films[s]).Split(' ')) { string id = shot; if (only != null && Array.IndexOf(only.Split('.'), id) < 0) continue; yield return Step("shot_" + id, 7000f, Film2(id)); everyFrame = null; shake = 0f; yield return Step("clear_" + id, 90f, Strike2()); }
    }
    private static string Arg(string key) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, key); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
    private IEnumerator Strike2()
    {
        foreach (var n in rideNpcs) { if (n.rig != null) n.rig.Let(); if (n.body != null) Destroy(n.body.gameObject); } rideNpcs.Clear(); rideSpeed = 0f;
        yield return Strike();
    }

    // ------------------------------------------------------------------ tools

    private static float Ease(float u) { u = Mathf.Clamp01(u); return u * u * (3f - 2f * u); }
    private static Vector3 Right(Vector3 dir) { return Vector3.Cross(Vector3.up, dir); }
    private Vector3 keepOff;   // no runs through the camp
    /// <summary>A clear, even line on the ground of this length near a point, heading as wanted against the sun: for a gallop, a herd, a car in the open.</summary>
    private void Run(Vector3 mid, float reach, float len, float sunDeg, float tol, out Vector3 a, out Vector3 d, float wide = 2f)
    {
        float best = 1e9f; a = mid; d = Sun(sunDeg); var ow = OpenWorld.Instance;
        for (int i = 0; i < 80; i++) for (int k = -2; k <= 2; k++)
        {
            float an = i * 2.39996f, r = reach * Mathf.Sqrt(i / 80f); Vector3 dir = Sun(sunDeg + tol * k * 0.5f), p = mid + new Vector3(Mathf.Cos(an) * r, 0f, Mathf.Sin(an) * r) - dir * len * 0.5f;
            float h0 = Build.GroundY(p), last = h0, bad = 0f, slope0 = 0f; bool hit = false;
            for (int q = 1; q <= 16; q++)
            {
                Vector3 x = p + dir * (len * q / 16f); float h = Build.GroundY(x), slope = (h - last) / (len / 16f); bad += Mathf.Abs(slope) * 2f + Mathf.Abs(slope - slope0) * 5f; slope0 = slope; last = h; x.y = h + wide * 0.5f + 0.35f; if (keepOff != Vector3.zero && Flat(x, keepOff) < 75f) { hit = true; break; }
                if (Physics.CheckSphere(x, wide * 0.5f, ~0, QueryTriggerInteraction.Ignore)) { hit = true; break; }
            }
            if (hit) continue; float score = bad + r / reach * 0.6f + Mathf.Abs(k) * 0.15f; if (score < best) { best = score; a = p; d = dir; }
        }
        Note("run of " + len + " m from " + V(a) + " heading " + Az(d) + ", unevenness " + best.ToString("F2")); if (best > 1e8f) Fail("no open ground");
    }
    /// <summary>The horse under the player at a run along a line; more riders beside it with Also.</summary>
    private IEnumerator Gallop(Vector3 mid, float reach, float len, float sunDeg, float tol, float speed, float runUp)
    {
        var horse = FindObjectsByType<Actor>(FindObjectsSortMode.None).FirstOrDefault(x => x.Body != null && x.Body.Species.id == "horse"); Need(horse != null, "no horse"); if (tourCam != null) tourCam.enabled = false;
        yield return Wait(horse.transform.position + horse.transform.right * 2f, 2f); Need(AnimalRide.Mount(horse), "cannot mount"); yield return Game(0.8f);
        yield return Wait(mid, 6f); Vector3 a, d; Run(mid, reach, len, sunDeg, tol, out a, out d); rideDir = d; rideSpeed = speed; Walker(false); Body.position = RideGround(a, 0.05f); everyFrame = RideStep; float t0 = Time.time; while (Time.time - t0 < runUp) { RideStep(); yield return null; }
        Expect(AnimalRide.Rig != null && AnimalRide.Rig.Rider != null, "no rider in the saddle");
    }
    private global::AnimalBody Beast(string id, Vector3 p, float yaw, int seed)
    {
        var go = new GameObject("Film " + id); go.transform.SetPositionAndRotation(RideGround(p, 0f), Quaternion.Euler(0f, yaw, 0f)); var b = global::AnimalBody.TryAttach(go, id, seed); Need(b != null, "no model " + id); if (b.Pose != null) b.Pose.SetPhase(seed * 0.37f % 1f); FarmFx.AddWalker(go.transform); props.Add(go); return b;
    }
    /// <summary>A flock that goes along a line, each with its own small way of walking.</summary>
    private List<Transform> Flock(string id, int n, Vector3 a, Vector3 d, float wide, float deep, float speed)
    {
        var l = new List<Transform>(); var rnd = new System.Random(5); float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; int per = Mathf.Max(1, Mathf.RoundToInt(wide / 1.15f));
        for (int i = 0; i < n; i++)
        {
            float x = (i % per - (per - 1) * 0.5f) * 1.15f + (float)rnd.NextDouble() * 0.4f, z = -(i / per) * 1.7f - (float)rnd.NextDouble() * 0.6f, ph = (float)rnd.NextDouble() * 6f; var t = Beast(id, a + Right(d) * x + d * z, yaw, i + 3).transform; l.Add(t);
            Vector3 at = a + Right(d) * x + d * z; everyFrame += () => { if (t == null) return; float w = Mathf.Sin(Time.time * 0.7f + ph); at += (d * (speed + 0.08f * w) + Right(d) * 0.07f * w) * Time.deltaTime; t.position = RideGround(at, 0f); t.rotation = Quaternion.Euler(0f, yaw + 4f * w, 0f); };
        }
        return l;
    }
    private void Folk(Vector3 p, float yaw, string clip, int seed, string role, bool woman = false) { var a = Cast(p, yaw, clip, seed, role, woman); if (clip.StartsWith("walk")) Stroll(a, clip); }

    private FarmField hectare;
    private IEnumerator Hectare()
    {
        if (hectare == null)
        {
            var ow = OpenWorld.Instance; var p = ow.Layout.Parcels.Find(q => q.id == "land_north"); EconomyManager.Instance.AddMoney(50000000); yield return Wait(ow.OnGround(p.center) + Vector3.right * 40f, 3f);
            Expect(WorldLand.Instance.Buy(p), "the hectare cannot be bought"); hectare = WorldLand.Instance.FieldOf(p); Need(hectare != null, "no field on the bought land"); yield return Game(2f); if (CutsceneDirector.Busy) yield return Film("land");
            Note("hectare " + hectare.width + " x " + hectare.depth + " at " + V(hectare.center) + " yaw " + hectare.yaw);
        }
        else yield return Wait(hectare.center, 2f);
    }
    /// <summary>What stands on each metre: x and z from the middle of the field -> ground, crop, growth.</summary>
    private void Land(Func<float, float, KeyValuePair<Ground, float>> what, string crop)
    {
        var f = hectare; byte c = FcData.CropIndex(crop);
        for (int i = 0; i < f.Cells; i++)
        {
            float x = (i % f.cols + 0.5f) * f.cellSize - f.width * 0.5f, z = (i / f.cols + 0.5f) * f.cellSize - f.depth * 0.5f; var w = what(x, z); bool grown = w.Value >= 0f;
            f.ground[i] = (byte)w.Key; f.crop[i] = grown ? c : (byte)0; f.Set(FieldLayer.Growth, i, Mathf.Max(0f, w.Value)); f.Set(FieldLayer.Yield, i, 0.9f); f.Set(FieldLayer.Moisture, i, 0.42f); f.Set(FieldLayer.Weeds, i, 0f); f.stones[i] = 0; f.flags[i] = 0; if (w.Key == Ground.Stubble) f.SetFlag(i, CellFlags.Residue, true);
        }
        f.plantedCrop = crop; f.TouchAll();
    }
    private static KeyValuePair<Ground, float> Cell(Ground g, float growth = -1f) { return new KeyValuePair<Ground, float>(g, growth); }
    private Vector3 At(float x, float z, float up) { return G(hectare.center + hectare.Rotation * new Vector3(x, 0f, z), up); }

    private IEnumerator Drive2(Implement tool, float x, float z, float runUp)
    {
        var tr = Tractor.Instance; tr.RescueTo(At(x, z, 0f), hectare.yaw); yield return Game(1f); tr.Attach(tool); yield return Game(1.5f); Put(tr.transform.position + tr.transform.right * 3f); tr.Interact(); yield return Game(1f); Need(Vehicle.Current == tr, "not in the tractor"); if (CutsceneDirector.Busy) yield return Film("tractor");
        tr.SetLowered(true); everyFrame = Straighten(tr, At(x, z, 0f), hectare.Rotation * Vector3.forward); float t0 = Time.time; while (Time.time - t0 < runUp) { everyFrame(); yield return null; }
    }
    /// <summary>Full throttle along a line.</summary>
    private Action Straighten(Vehicle v, Vector3 a, Vector3 dir)
    {
        float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg; Vector3 right = Right(dir);
        return () => { float off = Mathf.DeltaAngle(v.Yaw, yaw) + Mathf.Clamp(-Vector3.Dot(v.transform.position - a, right) * 3f, -8f, 8f); Hold(Key.W, true); Hold(Key.D, off > 1.5f); Hold(Key.A, off < -1.5f); };
    }
    private IEnumerator Combine2(float x, float z, float runUp)
    {
        Tractor.Instance.RescueTo(Core(10f, 34f, 0f), 90f); Vector3 from = At(x, z, 0f); harvester = (CombineVehicle)CatalogueVehicle.Create(VehicleCatalogue.Find("combine"), "film_combine_" + Time.frameCount, from, hectare.yaw); props.Add(harvester.gameObject); yield return Game(1f);
        Put(from + hectare.Rotation * Vector3.right * 4f); harvester.Interact(); yield return Game(1f); Need(Vehicle.Current == harvester, "not in the combine"); if (CutsceneDirector.Busy) yield return Film("combine"); harvester.ToggleHeader(); yield return Game(2f);
        everyFrame = Straighten(harvester, from, hectare.Rotation * Vector3.forward); float t0 = Time.time; while (Time.time - t0 < runUp) { everyFrame(); yield return null; }
    }
    private IEnumerator Car(Vector3 a, Vector3 dir, float runUp)
    {
        var truck = FarmTruck.Instance; float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg; yield return Wait(a + Right(dir) * 4f, 6f); truck.RescueTo(Build.OnGround(a), yaw); yield return Game(1f); Put(truck.transform.position + Right(dir) * 3f); truck.Interact(); yield return Game(1f); Need(Vehicle.Current == truck, "not in the pickup"); if (CutsceneDirector.Busy) yield return Film("first_vehicle");
        everyFrame = Straighten(truck, a, dir); float t0 = Time.time; while (Time.time - t0 < runUp) { everyFrame(); yield return null; } Note("pickup at " + truck.Speed.ToString("F1") + " m/s");
    }
    private IEnumerator StormAt(float metres)
    {
        string storm = null; foreach (var e in EventDirector.Instance.AllEvents) if (e.type == "haboob") storm = e.id; Need(storm != null && EventDirector.Instance.StartNow(storm), "no storm");
        yield return Until(() => HaboobFront.Distance(EventDirector.Instance.StormProgress, EventDirector.Instance.StormSeconds) < metres, 120f, "the wall", false);
    }

    // ------------------------------------------------------------------ the shots

    private IEnumerator Film2(string id)
    {
        var ow = OpenWorld.Instance; Vector3 o = ow.Layout.Center;
        switch (id)
        {
            // ---- the hook: straight at the lens, the sun behind it
            case "r_hook":
            {
                keepOff = Spot("red_dunes").position;                 yield return Hour(0.452f); yield return Gallop(Spot("red_dunes").TransformPoint(new Vector3(60f, 0f, 130f)), 130f, 60f, 140f, 30f, 8.5f, 2.2f); var t = Body; Vector3 d = rideDir, r = Right(d); shake = 0.5f;
                yield return Shoot(id, 2.6f, u => G(t.position + d * (10.5f - u * 8.3f) + r * (1.5f + u * 0.2f), 0.62f + u * 0.25f), u => t.position + d * 0.9f + U(1.25f + u * 0.15f), 38f, 0.3f); break;
            }
            case "r_side":
            {
                keepOff = Spot("red_dunes").position;                 yield return Hour(0.436f); yield return Gallop(Spot("red_dunes").TransformPoint(new Vector3(60f, 0f, 130f)), 130f, 64f, 75f, 30f, 8.5f, 2.2f); var t = Body; Vector3 d = rideDir, r = Right(d); shake = 0.35f;
                yield return Shoot(id, 3f, u => G(t.position - r * (4.3f - u * 0.5f) + d * (-1.8f + u * 4.6f), 0.75f + u * 0.3f), u => t.position + d * (0.5f + u * 0.2f) + U(1.3f), 40f, 0.3f); break;
            }
            case "r_trio": case "r_crest":
            {
                bool crest = id == "r_crest"; keepOff = Spot("red_dunes").position; yield return Hour(0.458f); yield return Gallop(Spot("red_dunes").TransformPoint(new Vector3(60f, 0f, 130f)), 140f, 60f, crest ? 95f : 20f, 20f, 7.5f, 0.1f); var t = Body; Vector3 d = rideDir, r = Right(d);
                RideCast("horse", PersonLook.Regional(false, false, 4, "sheikh"), new Vector3(-2.7f, 0f, -2.6f)); RideCast("horse", PersonLook.Regional(false, false, 12, "elder"), new Vector3(2.5f, 0f, -4.2f)); foreach (var n in rideNpcs) FarmFx.AddWalker(n.body.transform); float t0 = Time.time; while (Time.time - t0 < 2f) { RideStep(); yield return null; }
                if (crest) yield return Shoot(id, 3f, u => G(t.position + r * (13f - u) - d * (3f - u * 5f), 0.6f), u => t.position - d * 1.5f + U(2.1f), 30f, 0.3f);
                else yield return Shoot(id, 3.2f, u => G(t.position - d * (10.5f - u * 2f) + r * (1.2f - u * 1.4f), 0.7f + Ease(u) * 1.9f), u => t.position + d * (1f + u * 3f) + U(1.5f + u * 0.2f), 40f, 0.3f); break;
            }
            // ---- camels in a line against the evening sky
            case "r_caravan":
            {
                keepOff = Spot("red_dunes").position; yield return Hour(0.460f); Vector3 mid = Spot("red_dunes").TransformPoint(new Vector3(60f, 0f, 130f)); yield return Wait(mid, 6f); Vector3 a, d; Run(mid, 140f, 40f, 92f, 24f, out a, out d); Vector3 r = Right(d), at = a + d * 14f; float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; Put(at + r * 30f);
                foreach (var q in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (Flat(q.bounds.center, at) < 200f && Array.IndexOf(q.sharedMaterials, WorldPlaces.SteelGreen) >= 0) { q.enabled = false; Note("out of the picture: " + q.name + " " + V(q.bounds.center) + " " + V(q.bounds.size)); }   // a herders' water tank stood behind them
                var line = new List<Transform>(); for (int i = 0; i < 6; i++) { var b = Beast("camel", at - d * i * 4.4f + r * (i % 2 * 0.5f), yaw, i + 2); line.Add(b.transform); if (i % 3 == 0) { var p = Actor.Spawn("Characters/character-male-a", 1.75f, true, ActorMode.Stand, b.transform.position); p.enabled = false; p.Person.Wear(PersonLook.Regional(false, false, 4 + i, "sheikh")); p.transform.SetParent(b.transform, true); var rig = RideRig.On(b); if (rig != null) rig.Seat(p.Person, true); } }
                everyFrame = () => { foreach (var t in line) if (t != null) t.position = RideGround(t.position + d * 1.5f * Time.deltaTime, 0f); }; float t0 = Time.time; while (Time.time - t0 < 1.5f) { everyFrame(); yield return null; }
                yield return Shoot(id, 3.4f, u => G(line[1].position + r * (15f - u * 1.5f) + d * (6f - u * 7f), 0.55f), u => line[1].position - d * (1f + u * 2f) + U(2.4f), 32f, 0.4f); break;
            }
            case "r_camp":
            {
                var t = Spot("red_dunes"); yield return Hour(0.540f); yield return Wait(t.TransformPoint(new Vector3(6f, 0f, 20f)), 10f);
                yield return Shoot(id, 4f, u => { Vector3 p = t.TransformPoint(Vector3.Lerp(new Vector3(6.5f, 0f, 13f), new Vector3(1.5f, 0f, 7.6f), u)); return G(p, 0.9f + Ease(u) * 1.6f); }, u => t.TransformPoint(new Vector3(0.6f, 1.2f + u * 0.8f, -4f)), 46f); break;
            }
            // ---- soil
            case "f_plough": case "f_pass": case "f_sow":
            {
                yield return Hour(0.075f); yield return Hectare(); bool sow = id == "f_sow"; Land((x, z) => Cell(sow ? x > 1.6f ? Ground.Sown : Ground.Cultivated : x > 1.3f ? Ground.Ploughed : Ground.Stubble), "wheat"); yield return Game(2f);
                yield return Drive2(sow ? Implement.Seeder : Implement.Plow, 0f, -hectare.depth * 0.5f + 8f, 5.5f); var t = Tractor.Instance.transform; Vector3 f = hectare.Rotation * Vector3.forward, r = Right(f); shake = 0.3f; Note("tractor " + Tractor.Instance.Speed.ToString("F1") + " m/s, light from the " + (Lit(t) > 0f ? "right" : "left"));
                if (id == "f_plough") yield return Shoot(id, 3.2f, u => G(t.position - f * (9.6f - u * 2.6f) + r * (3.3f - u * 0.5f), 0.75f - u * 0.1f), u => t.position - f * (4.8f - u * 0.6f) + r * 0.9f + U(0.3f), 46f, 0.3f);
                else if (id == "f_pass") yield return Shoot(id, 3.0f, u => G(t.position + f * (11.5f - u * 10.2f) - r * 2.1f, 0.6f), u => t.position + f * (0.6f - u * 1.4f) + U(1.05f), 44f, 0.3f);
                else yield return Shoot(id, 3.2f, u => G(t.position - f * (9.2f - u * 1.4f) + r * (4.6f - u * 2.6f), 0.7f + Ease(u) * 3.0f), u => t.position - f * (2.2f - u * 0.6f) + U(0.7f), 44f, 0.3f);
                break;
            }
            // ---- a season in two seconds
            case "f_grow":
            {
                yield return Hour(0.09f); yield return Hectare(); Land((x, z) => x > -9f && x < 10f && z > -25f && z < 0f ? Cell(Ground.Sown, 0.02f) : Cell(Ground.Sown), "wheat"); Tractor.Instance.RescueTo(Core(10f, 34f, 0f), 90f); yield return Wait(At(20f, -40f, 0f), 3f); { var w = Actor.Spawn("Characters/character-male-a", 1.75f, true, ActorMode.Stand, At(1.7f, -17.5f, 0f)); w.enabled = false; w.Person.Wear(PersonLook.Regional(false, false, 4, "sheikh")); w.transform.rotation = Quaternion.Euler(0f, hectare.yaw - 14f, 0f); w.Person.Play("idle", 0f); props.Add(w.gameObject); } float g0 = -1f; bool go = false;
                everyFrame = () => { if (!go) return; if (g0 < 0f) g0 = Time.time; float g = Mathf.Clamp01(0.02f + (Time.time - g0) / 2.6f); var ff = hectare; for (int i = 0; i < ff.Cells; i++) if (ff.crop[i] != 0) { ff.Set(FieldLayer.Growth, i, g); ff.Touch(i); } };
                yield return Shoot(id, 3f, u => { go = u > 0.001f; return At(0f, -26f + u * 5f, 0.75f + Ease(u) * 0.7f); }, u => At(1.2f, -8f + u * 5f, 0.75f + u * 0.25f), 42f, 1f); break;
            }
            // ---- harvest
            case "f_combine": case "f_side": case "f_straw": case "f_unload":
            {
                yield return Hour(id == "f_unload" ? 0.42f : 0.37f); yield return Hectare(); Land((x, z) => (id == "f_unload" ? x > -1.5f && x < 8f : x > -8f && x < 1.5f) && z > -40f && z < (id == "f_unload" ? -20f : -6f) ? Cell(Ground.Sown, 1f) : Cell(Ground.Stubble), "wheat");   // the last strip: a whole hectare of ears takes the robot half a minute a picture
                yield return Game(2f);
                yield return Combine2(0f, -46f, 4.5f); var c = harvester.transform; Vector3 f = hectare.Rotation * Vector3.forward, r = Right(f); shake = 0.25f; Note("combine " + harvester.Speed.ToString("F1") + " m/s, light from the " + (Lit(c) > 0f ? "right" : "left"));
                if (id == "f_combine") yield return Shoot(id, 3.2f, u => G(c.position + f * (15f - u * 7.6f) - r * (1.6f - u * 0.7f), 1.28f), u => c.position + f * 3f + U(1.75f), 42f, 0.3f);
                else if (id == "f_side") yield return Shoot(id, 3.2f, u => G(c.position + f * (-1.5f + u * 7.5f) + r * (6.4f - u * 0.6f), 0.7f + u * 0.5f), u => c.position + f * (2.6f + u * 0.7f) + U(1.15f), 44f, 0.3f);
                else if (id == "f_straw") yield return Shoot(id, 3.4f, u => G(c.position - f * (9f - u * 0.5f) + r * (1.9f + u * 3.2f), 0.7f + Ease(u) * 5.4f), u => c.position - f * (1.2f - u * 3f) + U(1.2f), 46f, 0.3f);
                else
                {
                    ReleaseAll(); everyFrame = null; Hold(Key.Space, true); yield return Game(2.5f); ReleaseAll(); harvester.ToggleHeader(); FarmFields.Instance.Tank.kg = 1500f; var truck = FarmTruck.Instance; for (int i = 0; i < hectare.Cells; i++) { } truck.RescueTo(c.position - c.right * 4.4f - c.forward * 1f, harvester.Yaw); yield return Game(4f); var b = truck.transform; shake = 0f;
                    yield return Shoot(id, 3.4f, u => G(b.position - c.right * (4.6f - u * 0.9f) - c.forward * (5.4f - u * 5.2f), 1.9f + Ease(u) * 1.5f), u => b.position + c.right * 0.9f - c.forward * 0.5f + U(1.55f), 48f, 0.3f);
                }
                break;
            }
            // ---- the farm
            case "f_gate":
            {
                yield return Hour(0.446f); yield return Car(Core(0f, 97f, 0f), Vector3.back, 2.6f); var t = FarmTruck.Instance.transform; shake = 0.3f; foreach (var a in FindObjectsByType<Actor>(FindObjectsSortMode.None)) if (!a.IsAnimal && Mathf.Abs(a.transform.position.x) < 6f && a.transform.position.z > 38f && a.transform.position.z < 98f && a.mode != ActorMode.Driver) a.gameObject.SetActive(false);
                yield return Shoot(id, 2.8f, u => Core(-2.7f - u * 0.4f, 47.5f - u * 4f, 0.75f + u * 0.2f), u => t.position + U(0.95f), 40f, 0.05f); break;
            }
            case "f_glass":
            {
                yield return Hour(0.40f); foreach (var b in FindObjectsByType<Cropbed>(FindObjectsSortMode.None)) { b.data.state = CropState.Active; b.Skip(1e6f); } yield return Wait(Core(54f, 25f, 0f), 4f);
                var g = FindObjectsByType<GreenhouseManager>(FindObjectsSortMode.None).OrderByDescending(q => q.transform.position.z).First(); var t = (g.transform.Find("House") ?? g.transform.Find("Shell")); Need(t != null, "no own greenhouse"); foreach (var b in g.GetComponentsInChildren<Cropbed>()) Note("bed at " + V(t.InverseTransformPoint(b.transform.position)) + " " + (b.Crop != null ? b.Crop.id : "?") + " " + b.data.state + " " + b.Growth.ToString("F2"));
                var w = Actor.Spawn("Characters/character-male-a", 1.75f, true, ActorMode.Stand, t.position); w.enabled = false; w.Person.Wear(PersonLook.Regional(false, false, 9, "worker")); w.transform.SetPositionAndRotation(t.TransformPoint(new Vector3(-0.42f, 0.05f, 0.3f)), t.rotation * Quaternion.Euler(0f, -78f, 0f)); w.Person.Play("work-pick", 0f); props.Add(w.gameObject);
                yield return Shoot(id, 3.2f, u => t.TransformPoint(new Vector3(0.35f - u * 0.1f, 1.0f + u * 0.25f, -4.6f + u * 2.6f)), u => t.TransformPoint(new Vector3(-0.85f, 0.85f, 0.5f + u * 0.3f)), 54f, 1f); break;
            }
            // buffalo come home under the pigeon towers
            case "d_towers":
            {
                var t = Spot("ezba"); Vector3 cam = new Vector3(-19f, 0f, -18.5f), look = new Vector3(-39f, 0f, -34f); Vector3 view = t.TransformDirection((look - cam).normalized); yield return Hour(0.07f); float dawn = Vector3.Dot(view, ToSun()); yield return Hour(0.443f); float dusk = Vector3.Dot(view, ToSun()); if (dawn < dusk) yield return Hour(0.052f); Note("sun against the view: dawn " + dawn.ToString("F2") + ", dusk " + dusk.ToString("F2"));
                yield return Wait(t.TransformPoint(cam) - view * 9f, 12f); Vector3 d = Right(view), a = t.TransformPoint(cam) + view * 8.5f; float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; var herd = new List<Transform>();
                for (int i = 0; i < 4; i++) herd.Add(Beast("buffalo", a - d * (0.5f + i * 3.1f) + view * (i % 2 * 0.9f), yaw, i + 3).transform); var don = Beast("donkey", a + d * 2.6f - view * 0.4f, yaw, 7).transform; herd.Add(don);
                everyFrame += () => { foreach (var q in herd) if (q != null) q.position = RideGround(q.position + d * 1.05f * Time.deltaTime, 0f); }; Folk(a - d * 1.6f - view * 1.5f, yaw, "walk", 23, "elder"); Folk(a + d * 4.6f + view * 0.6f, yaw, "walk", 9, "worker");
                yield return Shoot(id, 3.2f, u => G(t.TransformPoint(cam) + d * (-1.6f + u * 3.2f) + view * (0.6f + u * 2.4f), 0.7f + u * 0.3f), u => a + view * 9f + d * (-0.6f + u * 1.6f) + U(3.4f - u * 0.3f), 52f, 0.5f); break;
            }
            case "f_flock": case "d_flock":
            {
                keepOff = Vector3.zero;                 bool delta = id == "d_flock"; yield return Hour(0.445f); Vector3 mid = delta ? Core(0f, 82f, 0f) : Core(-70f, -20f, 0f), a, d; yield return Wait(mid + new Vector3(12f, 0f, 0f), 5f);
                if (delta) { a = Core(0f, 96f, 0f); d = Vector3.back; } else Run(mid, 45f, 26f, 150f, 30f, out a, out d, 3f);
                var l = Flock(delta ? "buffalo" : "sheep", delta ? 5 : 16, a + d * 12f, d, delta ? 2.4f : 4.6f, 8f, delta ? 0.85f : 1.15f); var man = Actor.Spawn("Characters/character-male-a", 1.75f, true, ActorMode.Stand, Build.OnGround(a)); man.enabled = false; man.Person.Wear(PersonLook.Regional(delta, false, delta ? 23 : 41, "elder")); props.Add(man.gameObject); float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; man.transform.SetPositionAndRotation(Build.OnGround(a + d * (delta ? 5.5f : 3.6f) + Right(d) * 1.2f), Quaternion.Euler(0f, yaw, 0f)); man.Person.Play("walk", 0f); man.Person.Pace(delta ? 0.85f : 1.15f);
                everyFrame += () => { if (man != null) man.transform.position = Build.OnGround(man.transform.position + d * (delta ? 0.85f : 1.15f) * Time.deltaTime); }; float t0 = Time.time; while (Time.time - t0 < 1.5f) { everyFrame(); yield return null; }
                yield return Shoot(id, 3.2f, u => G(l[0].position + d * (5.6f - u * 5f) + Right(d) * (delta ? 2.4f : 3.3f), delta ? 0.9f : 0.5f + u * 0.5f), u => l[0].position - d * (1.4f + u * 2.4f) - Right(d) * (delta ? 0.2f : -1.2f) + U(delta ? 1.1f : 0.7f), 42f, 0.3f); break;
            }
            case "f_home":   // the last picture: up over the farm into the evening
            {
                yield return Hour(0.4665f); yield return Wait(Core(4f, 20f, 0f), 3f); Vector3 mid = Core(6f, 20f, 0f), s = Sun(18f);
                yield return Shoot(id, 6f, u => mid - s * (62f - u * 16f) + U(5f + 17f * u * (1.45f - 0.45f * u)), u => mid + s * 60f + U(9f + u * 5f), 48f, 1f); break;
            }
            // ---- storm
            case "s_flee":
            {
                Vector3 wind = new Vector3(0.6f, 0f, 0.8f), mid = Core(-150f, -150f, 0f), a, d; yield return Hour(0.40f); yield return Wait(mid, 6f); float sunTo = Mathf.DeltaAngle(Mathf.Atan2(ToSun().x, ToSun().z) * Mathf.Rad2Deg, Mathf.Atan2(-wind.x, -wind.z) * Mathf.Rad2Deg); Run(mid, 90f, 90f, sunTo, 16f, out a, out d, 3f);
                yield return StormAt(345f); yield return Car(a, d, 3.4f); var t = FarmTruck.Instance.transform; shake = 0.6f; Note("the wall is " + HaboobFront.Distance(EventDirector.Instance.StormProgress, EventDirector.Instance.StormSeconds).ToString("F0") + " m away");
                yield return Shoot(id, 3.2f, u => G(t.position + d * (11.5f - u * 5.6f) + Right(d) * (2.6f - u * 0.4f), 0.8f + u * 0.15f), u => t.position + U(1.9f - u * 0.6f), 46f, 0.1f); break;
            }
            case "s_hit": case "s_farm":
            {
                Vector3 wind = new Vector3(0.6f, 0f, 0.8f); yield return Hour(0.40f);
                if (id == "s_farm")
                {   // over the farm: the wall rolls in behind the palms
                    yield return Wait(Core(-16f, 2f, 0f), 2f); yield return StormAt(215f); for (int i = 0; i < 2; i++) { var w = Actor.Spawn("Characters/character-male-a", 1.75f, true, ActorMode.Stand, G(Core(-13f, 8.5f, 0f) + wind * (25f + i * 3.2f) + Right(wind) * (3.4f + i * 1.7f), 0f)); w.enabled = false; w.Person.Wear(PersonLook.Regional(false, false, 9 + i * 14, "worker")); w.transform.rotation = Quaternion.LookRotation(-wind + Right(wind) * (-0.03f + 0.02f * i)); props.Add(w.gameObject); w.Person.Play("run", 0f); Stroll(w, "run");  } { float t0 = Time.time; while (Time.time - t0 < 0.5f) { if (everyFrame != null) everyFrame(); yield return null; } } shake = 0.4f; yield return Shoot(id, 3.4f, u => G(Core(-13f, 8.5f, 0f) + wind * (u * 5f), 1.4f + Ease(u) * 1.6f), u => Core(-13f, 8.5f, 0f) + wind * 70f + U(13f + u * 5f), 54f, 0.05f); break;
                }
                Vector3 mid = Core(-150f, -150f, 0f), a, d; yield return Wait(mid, 5f); float sunTo = Mathf.DeltaAngle(Mathf.Atan2(ToSun().x, ToSun().z) * Mathf.Rad2Deg, Mathf.Atan2(-wind.x, -wind.z) * Mathf.Rad2Deg); Run(mid, 80f, 30f, sunTo, 16f, out a, out d, 3f); Put(a - Right(d) * 14f);
                yield return StormAt(150f); var man = Actor.Spawn("Characters/character-male-a", 1.75f, true, ActorMode.Stand, Build.OnGround(a)); man.enabled = false; man.Person.Wear(PersonLook.Regional(false, false, 9, "worker")); man.transform.rotation = Quaternion.LookRotation(d); props.Add(man.gameObject); man.Person.Play("run", 0f); float v = Mathf.Max(3.2f, man.Person.GroundSpeed("run")); man.Person.Pace(v);
                everyFrame = () => { if (man != null) man.transform.position = Build.OnGround(man.transform.position + d * v * Time.deltaTime); }; yield return StormAt2(95f); var t = man.transform; shake = 0.8f;
                yield return Shoot(id, 3.4f, u => G(t.position + d * (5.6f - u * 2.2f) + Right(d) * (1.5f - u * 0.5f), 1.0f + u * 0.2f), u => t.position + U(1.25f + (1f - u) * 0.6f), 44f, 0.05f); break;
            }
            // ---- Najd
            case "n_oasis":
            {
                var t = Spot("oasis"); var p0 = ow.Shape.Pools.OrderBy(q => Flat(q.Item1, t.position)).First(); Vector3 pool = G(p0.Item1, 0f); float r = p0.Item2; yield return Hour(0.07f); yield return Wait(pool + Sun(180f) * (r + 9f), 8f); float y = Build.GroundY(pool + Sun(180f) * (r + 6f)); Vector3 s = Sun(24f);
                yield return Shoot(id, 3.4f, u => { Vector3 p = pool - s * (r * 0.85f - u * r * 1.0f); p.y = y + 0.9f + Ease(u) * 6.5f; return p; }, u => { Vector3 p = pool + s * 60f; p.y = y + 3.2f + u * 2f; return p; }, 52f); break;
            }
            case "n_town":
            {
                var poi = ow.Layout.Pois.First(q => q.kind == PoiKind.Town); Vector3 near = ow.OnGround(poi.arrival); yield return Hour(0.41f); if (!FindRoad(near, 90f)) Fail("no straight road"); Vector3 a = roadA, d = roadD; if (Vector3.Dot(d, ow.OnGround(poi.pos) - a) < 0f) { a += d * 90f; d = -d; } a += Right(d) * 1.4f + d * 18f;
                yield return Car(a, d, 3f); var t = FarmTruck.Instance.transform; shake = 0.35f; yield return Shoot(id, 3.2f, u => G(t.position - d * (7.5f - u * 9.5f) + Right(d) * (-3.1f + u * 0.4f), 0.75f + u * 0.3f), u => t.position + d * (1.5f - u * 1.8f) + U(1f + u * 0.1f), 48f, 0.1f); break;
            }
            case "n_show":
            {
                var t = Spot("dealer"); yield return Hour(0.475f); yield return Wait(t.TransformPoint(new Vector3(-6f, 0f, 12f)), 10f);
                yield return Shoot(id, 3.2f, u => G(t.TransformPoint(new Vector3(-15.5f + u * 7f, 0f, -5.6f - u * 0.9f)), 1.35f), u => t.TransformPoint(new Vector3(-10.6f + u * 5.6f, 1.45f, -14.4f)), 52f, 1f); break;
            }
            case "n_lane":
            {
                var t = Spot("old_village"); yield return Hour(0.44f); yield return Wait(t.TransformPoint(new Vector3(0f, 0f, 44f)), 14f); float yaw = Mathf.Atan2(t.forward.x, t.forward.z) * Mathf.Rad2Deg; Vector3 at = t.TransformPoint(new Vector3(0.6f, 0f, 24f)); Folk2(t, new Vector3(1.9f, 0f, 15f), yaw, "walk", 31, "elder"); Folk2(t, new Vector3(2.7f, 0f, 14.4f), yaw, "walk", 44, null); Folk2(t, new Vector3(-2.4f, 0f, 21f), yaw + 180f, "walk", 12, "sheikh");
                var don = Beast("donkey", t.TransformPoint(new Vector3(-0.9f, 0f, 12f)), yaw, 7).transform; everyFrame += () => { if (don != null) don.position = RideGround(don.position + t.forward * 1.05f * Time.deltaTime, 0f); };
                yield return Shoot(id, 3.4f, u => G(t.TransformPoint(new Vector3(0.7f - u * 0.6f, 0f, 27f - u * 8f)), 0.95f + u * 0.8f), u => t.TransformPoint(new Vector3(-0.5f, 1.7f + u, 2f)), 48f, 0.5f); break;
            }
            // ---- Delta
            case "d_canal":
            {
                Vector3 best = Vector3.zero, dir = Vector3.forward; float bd = 1e9f, half = 6f;
                foreach (var l in ow.Shape.Lines) if (l.def.name == "canal") for (int i = 1; i + 1 < l.pts.Count; i++) { float q = Flat(l.pts[i], o); if (q < bd && q > 90f) { bd = q; best = l.pts[i]; dir = l.pts[i + 1] - l.pts[i]; half = l.def.half + l.def.bank; } }
                dir.y = 0f; dir.Normalize(); yield return Hour(0.06f); if (Vector3.Dot(dir, ToSun()) < 0f) dir = -dir; Vector3 side = Right(dir), bank = best + side * half; yield return Wait(bank + dir * 10f, 16f); float y = Build.GroundY(bank);
                yield return Shoot(id, 3.4f, u => { Vector3 p = best + side * (half * 0.3f * (1f - u)) + dir * (-14f + u * 30f); p.y = y + 0.55f + Ease((u - 0.35f) / 0.65f) * 7.5f; return p; }, u => { Vector3 p = best + dir * (60f + u * 20f); p.y = y + 1.2f + u * 2.4f; return p; }, 54f); break;
            }
            case "d_road":
            {
                yield return Hour(0.09f); if (!FindRoad(o + new Vector3(0f, 0f, 160f), 90f)) Fail("no straight road"); yield return Car(roadA + Right(roadD) * 1.4f, roadD, 3f); var c = FarmTruck.Instance.transform; float s = Lit(c); shake = 0.35f;
                yield return Shoot(id, 3.2f, u => G(c.position + roadD * (9f - u * 7.6f) + Right(roadD) * s * (3.2f - u * 0.7f), 0.65f + u * 0.2f), u => c.position + U(0.9f), 44f, 0.1f); break;
            }
            case "d_fields":
            {
                var p = ow.OnGround(ow.Layout.Pois.First(q => q.id == "n_hassan").pos); yield return Hour(0.44f); yield return Wait(p, 8f); Vector3 f = Quaternion.Euler(0f, 45f, 0f) * Vector3.forward;
                yield return Shoot(id, 3.4f, u => G(p - f * (52f - u * 38f), 2.2f + Ease(u) * 9f), u => p + f * (30f + u * 25f) + U(1.5f), 54f); break;
            }
            case "d_barrage":
            {
                yield return Hour(0.452f); Vector3 a = o + new Vector3(-1566f, 0f, 200f), b = o + new Vector3(-1738f, 0f, 200f); yield return Wait(o + new Vector3(-1545f, 0f, 165f), 10f); float y = Build.GroundY(o + new Vector3(-1545f, 0f, 165f)); float s = Vector3.Dot(ToSun(), Vector3.forward) > 0f ? 1f : -1f;
                yield return Shoot(id, 3.2f, u => new Vector3(a.x - 22f - u * 26f, y + 1.7f + Ease(u) * 2.6f, a.z + s * (34f - u * 9f)), u => new Vector3(b.x + 84f - u * 20f, y + 3.6f, b.z), 52f); break;
            }
            case "d_train":
            {
                var tr = WorldTrain.Instance; Need(tr != null, "no train"); yield return Hour(0.43f); Vector3 at = Build.OnGround(new Vector3(tr.transform.position.x, 0f, o.z + 60f)); yield return Wait(at + new Vector3(-14f, 0f, 0f), 10f); tr.Depart(1); typeof(WorldTrain).GetField("z", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(tr, at.z - 210f - tr.transform.position.z); float side = ToSun().x > 0f ? 1f : -1f; yield return Until(() => tr.NoseZ > at.z - 105f, 240f, "the train", false); { var c = WorldClock.Instance; c.ApplyRemote(c.Day, 0.435f, Weather.Sunny); } yield return Until(() => tr.NoseZ > at.z - 58f, 240f, "the train", false); shake = 0.4f;
                yield return Shoot(id, 3.2f, u => G(new Vector3(at.x + side * (4.2f + u * 0.8f), 0f, at.z), 1.1f + u * 0.5f), u => new Vector3(at.x + side * 0.4f, at.y + 2.1f, Mathf.Min(tr.NoseZ, at.z - 7f) - 2f), 44f, 0.05f); break;
            }
            case "d_fair":
            {
                var t = Spot("moulid"); yield return Hour(0.53f); yield return Wait(t.TransformPoint(new Vector3(6f, 0f, 38f)), 14f);
                yield return Shoot(id, 3.4f, u => G(t.TransformPoint(new Vector3(6.5f - u * 5.5f, 0f, 19f - u * 7f)), 1.0f + u * 0.5f), u => t.TransformPoint(new Vector3(-1f, 4.6f - u * 0.4f, -3f)), 58f); break;
            }
            case "d_village":
            {
                var t = Spot("village"); yield return Hour(0.09f); yield return Wait(t.TransformPoint(new Vector3(0f, 0f, 30f)), 14f); float yaw = Mathf.Atan2(t.forward.x, t.forward.z) * Mathf.Rad2Deg; Folk2(t, new Vector3(1.8f, 0f, 9f), yaw, "carry-walk", 9, "worker", true); Folk2(t, new Vector3(3.4f, 0f, 16f), yaw + 180f, "walk", 23, "elder", true); var don = Beast("donkey", t.TransformPoint(new Vector3(0.1f, 0f, 7f)), yaw, 7).transform; everyFrame += () => { if (don != null) don.position = RideGround(don.position + t.forward * 1.05f * Time.deltaTime, 0f); };
                yield return Shoot(id, 3.4f, u => G(t.TransformPoint(new Vector3(4.6f - u * 2.6f, 0f, 19f - u * 6.5f)), 0.9f + u * 0.7f), u => t.TransformPoint(new Vector3(-3f, 1.5f, -2f)), 50f, 0.5f); break;
            }
            default: Fail("no such shot: " + id); break;
        }
    }
    private IEnumerator StormAt2(float metres) { while (HaboobFront.Distance(EventDirector.Instance.StormProgress, EventDirector.Instance.StormSeconds) > metres) { if (everyFrame != null) everyFrame(); yield return null; } }
    private void Folk2(Transform place, Vector3 at, float yaw, string clip, int seed, string role, bool egypt = false)
    {
        var a = Actor.Spawn("Characters/character-male-a", 1.75f, true, ActorMode.Stand, Build.OnGround(place.TransformPoint(at))); a.enabled = false; a.Person.Wear(PersonLook.Regional(egypt, false, seed, role)); a.transform.rotation = Quaternion.Euler(0f, yaw, 0f); a.Person.Play(clip, 0f); props.Add(a.gameObject); Stroll(a, clip);
    }

    /// <summary>The menus in the new look, one clean picture each: shop, a machine's page, the world map, the title.</summary>
    private IEnumerator UiFilm()
    {
        yield return CloseAll(); var eco = EconomyManager.Instance; eco.AddMoney(250000); yield return Hour2(0.43f); var shop = ShopUI.Instance;
        shop.OpenCategory("Vehicles"); yield return Real(1.2f); yield return RawShot("ui_vehicles_0"); for (int i = 1; i < 4; i++) { yield return Tap(Loc.IsArabic ? Key.LeftArrow : Key.RightArrow, 0.7f); yield return RawShot("ui_vehicles_" + i); }
        yield return Tap(Key.Enter, 1f); yield return RawShot("ui_machine"); yield return CloseAll();
        for (int c = 0; c < shop.PageCount && c < 14; c++) { if (c == 0) { shop.Open(); yield return Real(0.8f); yield return RawShot("ui_shop"); yield return Tap(Key.Enter, 0.6f); } if (shop.CurrentCategory == "Vehicles" || shop.CurrentCategory == "Animals" || c < 4) yield return RawShot("ui_page_" + c); yield return Tap(Key.PageDown, 0.5f); }
        yield return CloseAll(); var full = typeof(Minimap).GetMethod("SetFull", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public); if (full != null) full.Invoke(Minimap.Instance, new object[] { true }); yield return Real(2.5f); yield return RawShot("ui_map"); yield return CloseAll(); yield return Tap(Key.I, 1f); yield return RawShot("ui_inventory"); yield return CloseAll();
    }
    private IEnumerator Hour2(float h) { var c = WorldClock.Instance; c.ApplyRemote(c.Day, h, Weather.Sunny); yield return Game(1f); }
}
#endif
