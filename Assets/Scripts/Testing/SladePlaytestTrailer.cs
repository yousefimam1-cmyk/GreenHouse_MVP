#if UNITY_5_3_OR_NEWER
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Scenarios trailer_najd_a .. trailer_delta_c: planned camera moves in the real game for the trailer (HUD hidden, 60 fps clips).
/// With the extra argument -mazraa-stills every shot gives three pictures (start, middle, end) instead of a clip: look at the framing first.</summary>
public partial class SladePlaytest
{
    private static readonly Dictionary<string, string> Reels = new Dictionary<string, string>
    {
        { "trailer_najd_a", "gate_dusk gate_dawn face_elder face_farmer well" },
        { "trailer_najd_b", "workers farm_sunset storm_farmer camp_night camels" },
        { "trailer_najd_c", "oasis_sun oasis_fly village_street drive_front" },
        { "trailer_najd_d", "combine_front combine_side unload combine_high plough_low plough_front" },
        { "trailer_najd_e", "storm_wall ride_side ride_front greenhouse" },
        { "trailer_najd_f", "plough_low plough_front" }, { "trailer_najd_g", "combine_side combine_front" }, { "trailer_najd_h", "unload well" }, { "trailer_najd_i", "camp_night face_farmer storm_farmer" }, { "trailer_najd_j", "drive_front camels" },
        { "trailer_delta_d", "delta_face delta_drive" }, { "trailer_delta_e", "moulid_night delta_workers" }, { "trailer_delta_f", "barrage ezba_towers" },
        { "trailer_delta_a", "fields_air village_walk village_market canal_dawn delta_face" },
        { "trailer_delta_b", "ezba_towers barrage moulid_night delta_drive delta_workers" },
        { "trailer_delta_c", "wheat buffalo" },
    };
    private bool stillsOnly; private int clipCrf = 23;
    private Camera[] camList = new Camera[16];
    private Action everyFrame;   // moves the actors of a shot
    private float shake;         // degrees of hand movement

    private IEnumerator TrailerBody(string s)
    {
        stillsOnly = Array.IndexOf(Environment.GetCommandLineArgs(), "-mazraa-stills") >= 0; clipCrf = 14;
        bool delta = s.StartsWith("trailer_delta"); if (delta) Dlc.Provider = id => true;
        yield return ToMainMenu(false); yield return NewFarm(delta ? "nile_delta" : "najd", false); yield return Step("first_day_card", 120f, CardBody());
        yield return Step("rig", 60f, RigBody());
        foreach (string shot in Reels[s].Split(' ')) { string id = shot; yield return Step("shot_" + id, 2400f, Take(id)); everyFrame = null; yield return Step("clear_" + id, 90f, Strike()); }
    }
    private IEnumerator RigBody()
    {
        yield return CloseAll(); CutsceneDirector.AutoPlay = false; EventDirector.RandomEventsEnabled = false; Time.fixedDeltaTime = 1f / ClipFps;
        ThirdPersonView.SetMode(true); yield return Game(0.5f); var pets = PetSystem.Instance; if (pets != null) { pets.enabled = false; if (pets.Saluki != null) pets.Saluki.SetActive(false); if (pets.Cat != null) pets.Cat.SetActive(false); }
        var go = new GameObject("Trailer Camera"); DontDestroyOnLoad(go); tourCam = go.AddComponent<Camera>(); tourCam.nearClipPlane = 0.15f; tourCam.farClipPlane = 3000f; tourCam.depth = 60f; GraphicsEnhancer.ConfigureCamera(tourCam); go.tag = "MainCamera"; tourCam.enabled = false;
        Note("sun azimuth at 07:00 and 17:00 follow"); yield return Hour(0.04f); Note("to the sun 07:00 " + Az(ToSun())); yield return Hour(0.45f); Note("to the sun 16:48 " + Az(ToSun()));
        foreach (var b in FindObjectsByType<Cropbed>(FindObjectsSortMode.None)) Note("bed " + V(b.transform.position) + " " + b.data.state + " growth " + b.Growth.ToString("F2"));
    }
    private IEnumerator Strike()
    {
        ReleaseAll(); if (Vehicle.Current != null) { yield return Press(Key.E); yield return Game(0.5f); if (Vehicle.Current != null) Vehicle.Current.Exit(); }
        if (AnimalRide.Riding) AnimalRide.Instance.Dismount(); Walker(true);
        foreach (var o in props) if (o != null) Destroy(o); props.Clear();
        if (EventDirector.Instance != null && EventDirector.Instance.Running) EventDirector.Instance.EndActive();
        yield return Game(1f); yield return CloseAll();
    }
    private void Walker(bool on) { var cc = Body.GetComponent<CharacterController>(); if (cc != null) cc.enabled = on; var f = Body.GetComponent<StarterAssets.FirstPersonController>(); if (f != null) f.enabled = on; }
    private readonly Dictionary<string, string> sown = new Dictionary<string, string>();
    private void Stubble() { foreach (var f in FarmFields.Instance.Fields) { for (int i = 0; i < f.Cells; i++) { f.ground[i] = (byte)Ground.Stubble; f.crop[i] = 0; f.Set(FieldLayer.Growth, i, 0f); } f.TouchAll(); } }
    /// <summary>The farm's own hands stay out of the way of the machines.</summary>
    private void ClearField() { Vector3 m = Core(16f, -10f, 0f); foreach (var a in FindObjectsByType<Actor>(FindObjectsSortMode.None)) if (!a.IsAnimal && a.mode != ActorMode.Driver && Flat(a.transform.position, m) < 22f) a.gameObject.SetActive(false); }
    private readonly List<GameObject> props = new List<GameObject>();

    // ------------------------------------------------------------------ camera

    private static string Az(Vector3 d) { return (Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg).ToString("F0"); }
    private static Vector3 ToSun() { Vector3 d = -RenderSettings.sun.transform.forward; d.y = 0f; return d.normalized; }
    /// <summary>A flat direction so many degrees to the right of the sun.</summary>
    private static Vector3 Sun(float deg) { return Quaternion.Euler(0f, deg, 0f) * ToSun(); }
    private static Vector3 U(float y) { return Vector3.up * y; }
    private static Vector3 G(Vector3 p, float up) { p.y = Build.GroundY(p) + up; return p; }
    private IEnumerator Hour(float h) { var c = WorldClock.Instance; c.ApplyRemote(c.Day, h, Weather.Sunny); yield return Game(2.5f); }

    private int hudTick; private Renderer strip;
    /// <summary>My camera is the only one; no HUD, no floating names, no goal arrow.</summary>
    private void Only()
    {
        tourCam.enabled = true;
        int n = Camera.GetAllCameras(camList); for (int i = 0; i < n; i++) if (camList[i] != tourCam && camList[i] != null && camList[i].targetTexture == null) camList[i].enabled = false;
        var ps = PetSystem.Instance; if (ps != null) { if (ps.Saluki != null && ps.Saluki.activeSelf) ps.Saluki.SetActive(false); if (ps.Cat != null && ps.Cat.activeSelf) ps.Cat.SetActive(false); }
        if (strip == null) { var w = GameObject.Find("Working width"); if (w != null) strip = w.GetComponent<Renderer>(); } if (strip != null) strip.enabled = false;   // the driver's aid under the tool
        if (hudTick++ % 20 != 0 && !recording) return;   // while filming: every frame, a hint can come up any time
        var mm = Minimap.Instance; if (mm != null) { mm.enabled = false; if (mm.MapCamera != null) mm.MapCamera.enabled = false; }
        foreach (var cv in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (cv.enabled && cv.isRootCanvas && cv.renderMode != RenderMode.WorldSpace) cv.enabled = false;
        foreach (var b in FindObjectsByType<Billboard>(FindObjectsSortMode.None)) { b.enabled = false; foreach (var r in b.GetComponentsInChildren<Renderer>()) r.enabled = false; }
        var om = FindAnyObjectByType<ObjectiveMarker>(); if (om != null) om.enabled = false; var arrow = GameObject.Find("Objective Marker"); if (arrow != null) arrow.SetActive(false);
    }
    private void Aim(Vector3 p, Vector3 look, float fov) { Only(); tourCam.fieldOfView = Screen.height > Screen.width ? 2f * Mathf.Atan(Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * 1.6f) * Mathf.Rad2Deg : fov;   // upright pictures see more sky and ground, and enough to the sides
        tourCam.transform.position = p; tourCam.transform.rotation = Quaternion.LookRotation(look - p) * (shake > 0f ? Quaternion.Euler((Mathf.PerlinNoise(Time.time * 2.3f, 3f) - 0.5f) * 2f * shake, (Mathf.PerlinNoise(7f, Time.time * 1.9f) - 0.5f) * 2f * shake, (Mathf.PerlinNoise(Time.time * 1.6f, 11f) - 0.5f) * 1.4f * shake) : Quaternion.identity); if (everyFrame != null) everyFrame(); }

    private IEnumerator Move(float sec, Func<float, Vector3> pos, Func<float, Vector3> at, float fov)
    {
        float t0 = Time.time; while (true) { float u = (Time.time - t0) / sec; Aim(pos(u), at(u), fov); yield return null; }
    }
    /// <summary>One shot: settle, then a clip (or three pictures). pos / at get 0..1 and may follow moving things.</summary>
    private IEnumerator Shoot(string name, float sec, Func<float, Vector3> pos, Func<float, Vector3> at, float fov = 42f, float settle = 3f)
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-mazraa-short") >= 0) sec = Mathf.Min(sec, 2.6f);
        int bad = 0; string what = ""; for (int i = 0; i <= 12; i++) { Vector3 p = pos(i / 12f); foreach (var c in Physics.OverlapSphere(p, 0.35f, ~0, QueryTriggerInteraction.Ignore)) if (!Own(c.transform)) { bad++; what = c.name; } }
        Note(name + ": from " + V(pos(0f)) + " to " + V(pos(1f)) + ", looks at " + V(at(0f)) + ", " + WorldClock.Instance.TimeText() + (bad > 0 ? ", IN THE WAY " + bad + "x " + what : ""));
        Fast(); float t0 = Time.time; while (Time.time - t0 < settle) { Aim(pos(0f), at(0f), fov); yield return null; }
        if (stillsOnly)
        {
            t0 = Time.time;
            for (int k = 0; k < 3; k++)
            {
                Pace(1f / 30f, 1000); while (Time.time - t0 < sec * k * 0.5f) { Aim(pos((Time.time - t0) / sec), at((Time.time - t0) / sec), fov); yield return null; }
                Pace(1f / ClipFps, 1); for (int i = 0; i < 5; i++) { Aim(pos(k * 0.5f), at(k * 0.5f), fov); yield return null; }
                Aim(pos(k * 0.5f), at(k * 0.5f), fov); yield return RawShot(name + "_" + k);
            }
            Fast(); yield break;
        }
        Pace(1f / ClipFps, 1); for (int i = 0; i < 10; i++) { Aim(pos(0f), at(0f), fov); yield return null; }
        yield return Clip(name, sec, Move(sec, pos, at, fov));
    }
    /// <summary>The free spot nearest to the wanted side from which the target is seen.</summary>
    private Vector3 Free(Vector3 at, Vector3 dir, float dist, float up)
    {
        for (int i = 0; i < 24; i++)
        {
            float a = (i + 1) / 2 * (i % 2 == 0 ? 15f : -15f); Vector3 p = G(at + Quaternion.Euler(0f, a, 0f) * dir * dist, up); RaycastHit h;
            if (Physics.CheckSphere(p, 0.4f, ~0, QueryTriggerInteraction.Ignore)) continue;
            Vector3 d = at - p; if (Physics.SphereCast(p, 0.2f, d.normalized, out h, d.magnitude * 0.7f, ~0, QueryTriggerInteraction.Ignore)) continue;
            return p;
        }
        return G(at + dir * dist, up);
    }
    private Vector3 Core(float x, float z, float up) { Vector3 c = Vector3.zero; return G(c + new Vector3(x, 0f, z), up); }
    /// <summary>The player waits near the shot, out of the picture: the world lives around the player.</summary>
    private IEnumerator Wait(Vector3 p, float seconds = 6f) { Put(p); Fast(); yield return Game(seconds); }
    private static Transform Spot(string id) { Transform t = null; OpenWorld.Instance.Places.TryGetValue(id, out t); if (t == null) Fail("no place " + id); return t; }

    // ------------------------------------------------------------------ actors

    private Actor Cast(Vector3 p, float yaw, string clip, int seed, string role, bool woman = false)
    {
        var a = Actor.Spawn(woman ? "Characters/character-female-b" : "Characters/character-male-a", 1.75f, true, ActorMode.Stand, Build.OnGround(p)); a.enabled = false;
        a.Person.Wear(PersonLook.Regional(NpcWardrobe.EgyptianRegion, woman, seed, role)); a.transform.rotation = Quaternion.Euler(0f, yaw, 0f); a.Person.Play(clip, 0f); props.Add(a.gameObject); return a;
    }
    private void Stroll(Actor a, string clip) { float v = a.Person.GroundSpeed(clip); a.Person.Pace(v); everyFrame += () => { if (a != null) a.transform.position = Build.OnGround(a.transform.position + a.transform.forward * v * Time.deltaTime); }; }

    /// <summary>Both fields full of one crop at this growth (null = bare, ready for the plough).</summary>
    private void Sow(string crop, float growth)
    {
        var ff = FarmFields.Instance;
        foreach (var f in ff.Fields)
        {
            string key = crop + f.id; if (crop != null && sown.ContainsKey(key)) { f.DecodeCells(sown[key]); f.TouchAll(); }
            else foreach (var tool in new[] { FieldTool.Plough, FieldTool.Seeder })
            {
                if (tool == FieldTool.Seeder && crop == null) continue;
                for (float x = -f.width * 0.5f + 1f; x < f.width * 0.5f; x += 2f) { var ctx = ff.NewContext(tool, false); if (tool == FieldTool.Seeder) ctx.crop = crop; ff.Work(tool, f.center + f.Rotation * new Vector3(x, 0f, -f.depth * 0.5f - 1f), f.center + f.Rotation * new Vector3(x, 0f, f.depth * 0.5f + 1f), 2.01f, false, true, ctx); }
            }
            for (int i = 0; i < f.Cells; i++) if (f.crop[i] != 0) { f.Set(FieldLayer.Growth, i, growth); f.SetFlag(i, CellFlags.Withered, false); f.Touch(i); }
            if (crop != null && !sown.ContainsKey(key)) sown[key] = f.EncodeCells(); f.TouchAll();
        }
    }
    private CombineVehicle harvester;
    private IEnumerator Harvest(float runUp)
    {
        var ff = FarmFields.Instance; var f = ff.Fields[0]; Sow("wheat", 1f); ClearField(); Tractor.Instance.RescueTo(Core(10f, 34f, 0f), 90f); yield return Game(1f);
        Vector3 from = f.center - f.Rotation * Vector3.forward * (f.depth * 0.5f + 5.5f);
        harvester = (CombineVehicle)CatalogueVehicle.Create(VehicleCatalogue.Find("combine"), "trailer_combine_" + Time.frameCount, from, f.yaw); props.Add(harvester.gameObject); yield return Game(1f);
        Put(from + f.Rotation * Vector3.right * 4f); harvester.Interact(); yield return Game(1f); Need(Vehicle.Current == harvester, "not in the combine"); harvester.ToggleHeader(); yield return Game(2f); Hold(Key.W, true); yield return Game(runUp);
    }
    private static float Lit(Transform t) { return Vector3.Dot(t.right, ToSun()) > 0f ? 1f : -1f; }   // the side of a machine the sun is on

    private IEnumerator Plough(float runUp)
    {
        var f = FarmFields.Instance.Fields[0]; var tr = Tractor.Instance; Stubble(); ClearField(); yield return Game(1f);
        tr.RescueTo(f.center - f.Rotation * Vector3.forward * (f.depth * 0.5f + 6f), f.yaw); yield return Game(1f); tr.Attach(Implement.Plow); yield return Game(1.5f);
        Put(tr.transform.position + tr.transform.right * 3f); tr.Interact(); yield return Game(1f); Need(Vehicle.Current == tr, "not in the tractor"); tr.SetLowered(true); Hold(Key.W, true); yield return Game(runUp);
    }
    /// <summary>A straight piece of road near a point: start and heading.</summary>
    private bool Straight(Vector3 near, float len, bool asphalt, out Vector3 a, out Vector3 dir)
    {
        a = near; dir = Vector3.forward; float best = 1e9f;
        foreach (var r in OpenWorld.Instance.Layout.Roads)
        {
            if (r.asphalt != asphalt || r.ferry) continue;
            for (int i = 0; i < r.path.Count - 1; i++)
            {
                float l = 0f, turn = 0f; int k = i; while (k + 1 < r.path.Count && l < len) { l += Flat(r.path[k], r.path[k + 1]); k++; }
                if (l < len * 0.95f) break; Vector3 d = r.path[k] - r.path[i]; d.y = 0f; d.Normalize();
                for (int m = i + 1; m < k; m++) { Vector3 q = r.path[m] - r.path[i]; q.y = 0f; turn = Mathf.Max(turn, Mathf.Abs(Vector3.Cross(d, q).y)); }
                float score = Flat(r.path[i], near) + turn * 60f; if (score < best) { best = score; a = r.path[i]; dir = d; }
            }
        }
        return best < 1e8f;
    }
    private IEnumerator OnTheRoad(Vector3 a, Vector3 dir, float runUp)
    {
        var truck = FarmTruck.Instance; Vector3 right = Vector3.Cross(Vector3.up, dir); float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg; Vector3 p = a + right * 1.4f;
        yield return Wait(p + right * 4f, 6f); truck.RescueTo(Build.OnGround(p), yaw); yield return Game(1f); Put(truck.transform.position + right * 3f); truck.Interact(); yield return Game(1f); Need(Vehicle.Current == truck, "not in the pickup");
        everyFrame = () => { float off = Mathf.DeltaAngle(truck.Yaw, yaw) + Mathf.Clamp(-Vector3.Dot(truck.transform.position - p, right) * 3f, -8f, 8f); Hold(Key.W, true); Hold(Key.D, off > 1.5f); Hold(Key.A, off < -1.5f); };
        float t0 = Time.time; while (Time.time - t0 < runUp) { everyFrame(); yield return null; }
        Note("pickup at " + truck.Speed.ToString("F0") + " m/s, road from " + V(a) + " heading " + yaw.ToString("F0"));
    }
    private Wildlife.Group Herd(string species, Vector3 near) { return Wildlife.Instance.Groups.Where(q => q.species == species && q.members.Count > 0).OrderBy(q => (q.members[0].t.position - near).sqrMagnitude).FirstOrDefault(); }
    private static Vector3 Middle(Wildlife.Group g) { Vector3 m = Vector3.zero; foreach (var x in g.members) m += x.t.position; return m / g.members.Count; }

    // ------------------------------------------------------------------ the shots

    private IEnumerator Take(string id)
    {
        if (id.StartsWith("plough") || id.StartsWith("combine") || id == "unload" || id == "delta_plough") yield return MachineShot(id);
        else if (id.StartsWith("gate") || id.StartsWith("face") || id == "delta_face" || id == "workers" || id == "delta_workers" || id == "greenhouse" || id == "well") yield return PeopleShot(id);
        else if (id.StartsWith("ride") || id.StartsWith("drive") || id == "delta_drive" || id == "delta_town") yield return RideShot(id);
        else if (id.StartsWith("storm") || id == "farm_sunset" || id == "delta_sunset") yield return SkyShot(id);
        else yield return PlaceShot(id);
    }

    private IEnumerator MachineShot(string id)
    {
        yield return Hour(id == "delta_plough" ? 0.07f : id.StartsWith("plough") ? 0.08f : id == "unload" ? 0.36f : 0.15f);
        if (id.Contains("plough"))
        {
            yield return Plough(1.2f); var t = Tractor.Instance.transform; float s = Lit(t);
            if (id == "plough_low") yield return Shoot(id, 3.5f, u => G(t.position - t.forward * (9.5f - u) + t.right * s * (5.2f - u * 0.8f), 1.0f), u => t.position - t.forward * 1.2f + U(0.9f), 44f, 0.4f);
            else yield return Shoot(id, 3.5f, u => G(t.position + t.forward * (8.5f - u * 1.2f) + t.right * s * (3.6f - u), 0.9f), u => t.position + U(0.9f), 42f, 0.4f);
            yield break;
        }
        yield return Harvest(id == "unload" ? 3.5f : 0.8f); var c = harvester.transform; float k = Lit(c);
        if (id == "combine_front") yield return Shoot(id, 3.6f, u => G(c.position + c.forward * (11.5f - u * 1.5f) + c.right * k * (4.8f - u * 1.6f), 1.5f), u => c.position + c.forward * 2f + U(1.5f), 42f, 0.4f);
        else if (id == "combine_side") yield return Shoot(id, 3.6f, u => G(c.position + c.forward * (5.5f + u) + c.right * k * 7.5f, 1.5f + u * 0.5f), u => c.position + c.forward * 2.6f + U(1.2f), 42f, 0.4f);
        else if (id == "combine_high") yield return Shoot(id, 3.6f, u => c.position - c.forward * (9f - u * 2f) + c.right * k * (7f + u * 2f) + U(8f + u * 1.5f), u => c.position + c.forward * 3f + U(0.5f), 46f, 0.4f);
        else
        {
            ReleaseAll(); Hold(Key.Space, true); yield return Game(2f); ReleaseAll(); harvester.ToggleHeader(); FarmFields.Instance.Tank.kg = 900f;
            var truck = FarmTruck.Instance; truck.RescueTo(c.position - c.right * 4.5f - c.forward * 1f, harvester.Yaw); yield return Game(3.2f); var b = truck.transform;
            yield return Shoot(id, 3.6f, u => G(b.position - c.right * (5.2f - u * 0.6f) - c.forward * (4.4f - u * 1.4f), 2.7f), u => b.position + c.right * 1.2f - c.forward * 0.4f + U(1.3f), 46f, 0.3f);
        }
    }

    private IEnumerator PeopleShot(string id)
    {
        switch (id)
        {
            case "gate_dawn": case "gate_dusk":
                yield return Hour(id == "gate_dawn" ? 0.035f : 0.452f); yield return Wait(Core(-14f, 36f, 0f));
                yield return Shoot(id, 4f, u => Core(-24.5f - u * 6f, 32f, 1.5f + u * 0.3f), u => Core(-50f, 32.6f, 2.4f), 50f); break;
            case "greenhouse":
            {
                yield return Hour(0.42f); foreach (var b in FindObjectsByType<Cropbed>(FindObjectsSortMode.None)) { if (!b.IsActive) b.data.state = CropState.Active; b.Skip(1e6f); }
                yield return Wait(Core(54f, 25f, 0f), 3f); float y = Build.GroundY(Core(54f, 45f, 0f)); var w = Cast(new Vector3(39.6f, 0f, 45.2f), 20f, "work-pick", 9, "worker"); w.transform.position = new Vector3(39.6f, y + 0.05f, 45.2f);
                yield return Shoot(id, 4f, u => new Vector3(47.2f - u * 3f, y + 1.6f, 45f), u => new Vector3(37f, y + 0.95f, 45f), 52f); break;
            }
            case "well":
            {
                yield return Hour(0.44f); var w = Nearest<WellController>(Core(29.6f, 21.2f, 0f)); yield return Wait(Core(20f, 24f, 0f), 2f); w.Interact(); Vector3 at = w.transform.position + U(1f);
                Vector3 p = Free(at, Sun(-50f), 5.2f, 1.6f); yield return Shoot(id, 3.6f, u => at + Quaternion.Euler(0f, u * 14f, 0f) * (p - at) * (1f - 0.12f * u), u => at + U(0.15f), 42f); break;
            }
            case "face_elder": case "face_farmer": case "delta_face":
            {
                yield return Hour(0.44f); bool lane = id != "delta_face"; Vector3 at = Core(-32f, 32f, 0f); yield return Wait(Core(-14f, 38f, 0f), 2f); Vector3 dir = Sun(38f);
                float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg; var a = Cast(at, yaw - 14f, id == "face_farmer" ? "work-sow" : "talk", id == "face_elder" ? 41 : id == "delta_face" ? 23 : 28, id == "face_farmer" ? "worker" : "elder");
                if (id != "face_farmer") Cast(at + Quaternion.Euler(0f, yaw, 0f) * new Vector3(-1.15f, 0f, -0.55f), yaw + 40f, "idle", 30, id == "delta_face" ? "worker" : "sheikh"); yield return Game(1.5f);
                Vector3 h = a.Person.Bone("Head").position; yield return Shoot(id, 3.6f, u => h + dir * (id == "face_farmer" ? 2.4f - u * 0.35f : 1.55f - u * 0.3f) + U(0.02f), u => h - U(id == "face_farmer" ? 0.35f : 0.03f), 34f, 1f); break;
            }
            default:   // workers in the field
            {
                bool delta = id == "delta_workers"; yield return Hour(delta ? 0.075f : 0.43f); Sow(delta ? "berseem" : "wheat", 1f); var f = FarmFields.Instance.Fields[1]; var f0 = FarmFields.Instance.Fields[0]; if (f0.crop[0] == 0) Sow("wheat", 1f); yield return Wait(Core(-6f, -2f, 0f), 2f);
                Vector3 north = Core(16f, 0.5f, 0f); var carry = Cast(north + new Vector3(-6f, 0f, 1.6f), 90f, "carry-walk", 9, "worker"); Stroll(carry, "carry-walk");
                Cast(north + new Vector3(-1.4f, 0f, -0.9f), 200f, "work-pick", 16, "worker"); Cast(north + new Vector3(1.9f, 0f, -0.7f), 170f, "work-hoe", 2, "worker"); Cast(north + new Vector3(4.4f, 0f, -0.9f), 215f, "work-pick", 23, "worker");
                yield return Shoot(id, 4f, u => Core(9.5f + u * 2.2f, 5.6f, 1.5f), u => Core(16f + u * 0.6f, -1.5f, 1.0f), 40f, 1f); break;
            }
        }
    }

    private IEnumerator SkyShot(string id)
    {
        Vector3 mid = Core(6f, 20f, 0f);
        if (id.EndsWith("sunset")) { yield return Hour(0.466f); yield return Wait(Core(4f, 20f, 0f), 3f); yield return Shoot(id, 4.5f, u => mid - Sun(18f) * (78f - u * 10f) + U(13f + u * 7f), u => mid + Sun(18f) * 60f + U(9f), 50f); yield break; }
        yield return Hour(0.36f); string storm = null; foreach (var e in EventDirector.Instance.AllEvents) if (e.type == "haboob") storm = e.id; Need(storm != null && EventDirector.Instance.StartNow(storm), "no storm");
        Vector3 wind = new Vector3(0.6f, 0f, 0.8f); yield return Wait(mid, 1f); Fast();
        if (id == "storm_wall") { yield return Until(() => WeatherFX.Instance.WallVisible, 60f, "the wall", false); yield return Game(25f); yield return Shoot(id, 5f, u => Core(-9f, 17f, 0f) + wind * (u * 2f) + U(6.5f + u * 1.5f), u => Core(-9f, 17f, 0f) + wind * 80f + U(13f), 56f, 1f); }
        else { Vector3 at = Core(-31f, 32f, 0f); var a = Cast(at, 100f, "walk", 4, null); yield return Game(38f); Stroll(a, "walk"); var t = a.transform; yield return Shoot(id, 4f, u => G(t.position + new Vector3(4.4f, 0f, 1.6f), 1.3f), u => t.position + U(1.05f), 42f, 0.5f); }
        Note("storm at " + EventDirector.Instance.StormProgress.ToString("F3") + ", dust " + WeatherFX.StormDust01.ToString("F2"));
    }

    private IEnumerator RideShot(string id)
    {
        if (id.StartsWith("ride"))
        {
            yield return Hour(0.455f); var pen = AnimalPen.Instance; Transform t; Vector3 run = Spot("red_dunes").TransformPoint(new Vector3(34f, 0f, 60f));
            var horse = FindObjectsByType<Actor>(FindObjectsSortMode.None).FirstOrDefault(x => x.Body != null && x.Body.Species.id == "horse"); Need(horse != null, "no horse"); if (tourCam != null) tourCam.enabled = false;
            yield return Wait(horse.transform.position + horse.transform.right * 2f, 2f); Need(AnimalRide.Mount(horse), "cannot mount"); yield return Game(0.5f); yield return Wait(run, 6f); t = Body; Vector3 dir = Sun(75f); t.rotation = Quaternion.LookRotation(dir); Walker(false); everyFrame = () => { t.rotation = Quaternion.LookRotation(dir); t.position = G(t.position + dir * 6f * Time.deltaTime, 0.05f); }; float r0 = Time.time; while (Time.time - r0 < 2.5f) { everyFrame(); yield return null; }
            if (id == "ride_side") yield return Shoot(id, 4f, u => G(t.position - Vector3.Cross(Vector3.up, dir) * 5.6f + dir * (2.6f - u * 1.6f), 1.4f), u => t.position + U(1.35f), 40f, 0.4f);
            else yield return Shoot(id, 4f, u => G(t.position + dir * (7f - u) - Vector3.Cross(Vector3.up, dir) * (2.2f + u), 1.0f), u => t.position + U(1.45f), 40f, 0.4f);
            yield break;
        }
        Vector3 a, d; bool town = id == "drive_front" || id == "delta_town"; yield return Hour(town ? 0.08f : 0.44f);
        var ow = OpenWorld.Instance; var poi = ow.Layout.Pois.First(q => q.kind == PoiKind.Town); Vector3 near = town ? ow.OnGround(poi.arrival) : ow.Layout.Center + new Vector3(0f, 0f, 160f);
        a = near; d = Vector3.forward; if (!FindRoad(near, 90f)) Fail("no straight road"); a = roadA; d = roadD; if (town && Vector3.Dot(d, ow.OnGround(poi.pos) - a) < 0f) { a += d * 90f; d = -d; }
        yield return OnTheRoad(a, d, 3.2f); var c = FarmTruck.Instance.transform; float s = Lit(c);
        if (id.EndsWith("side")) yield return Shoot(id, 3.6f, u => G(c.position + c.right * s * 6.5f + c.forward * (1f + u * 2.5f), 1.2f), u => c.position + U(0.75f), 40f, 0.3f);
        else yield return Shoot(id, 3.6f, u => town ? G(c.position - c.forward * (7.5f - u) + c.right * 2.4f, 1.9f) : G(c.position + c.forward * (8f - u) + c.right * s * 3f, 1.0f), u => town ? c.position + c.forward * 6f + U(1.6f) : c.position + U(0.8f), 46f, 0.3f);
    }
    private Vector3 roadA, roadD;
    private bool FindRoad(Vector3 near, float len) { return Straight(near, len, true, out roadA, out roadD); }

    private Func<float, Vector3> Line(Transform t, Vector3 a, Vector3 b) { return u => { Vector3 p = t.TransformPoint(Vector3.LerpUnclamped(a, b, u)); float g = Build.GroundY(p) + 0.6f; if (p.y < g) p.y = g; return p; }; }
    private Func<float, Vector3> To(Transform t, Vector3 a) { return u => t.TransformPoint(a); }
    private IEnumerator Here(string name, string place, float hour, Vector3 a, Vector3 b, Vector3 look, float fov, float wait, float sec = 4f)
    {
        var t = Spot(place); yield return Hour(hour); Vector3 back = a + (a - look).normalized * 7f; back.y = 0f; yield return Wait(t.TransformPoint(back), wait);
        Note(place + ": the road side (+z) looks to " + Az(t.forward) + ", sun " + Az(ToSun())); yield return Shoot(name, sec, Line(t, a, b), To(t, look), fov);
    }

    private IEnumerator PlaceShot(string id)
    {
        var ow = OpenWorld.Instance; Vector3 o = ow.Layout.Center;
        switch (id)
        {
            case "camp_night": yield return Here(id, "red_dunes", 0.535f, new Vector3(4.5f, 1.3f, 9.5f), new Vector3(2.8f, 1.5f, 7.5f), new Vector3(1f, 1.35f, -6f), 48f, 10f); break;
            case "camels":
            {
                var t = Spot("red_dunes"); yield return Hour(0.458f); yield return Wait(t.TransformPoint(new Vector3(0f, 0f, 60f)), 8f); var g = Herd("camel", t.position); Need(g != null, "no camels"); Vector3 m = Middle(g); Note(g.members.Count + " camels at " + V(m) + ", camp " + V(t.position));
                Vector3 p = Free(m + U(1.2f), Sun(150f), 11f, 1.2f); Put(p + (p - m).normalized * 8f); yield return Game(2f); Vector3 side = Vector3.Cross(Vector3.up, m - p).normalized; yield return Shoot(id, 4f, u => p + side * (u * 1.8f - 0.9f), u => m + U(1.7f), 32f); break;
            }
            case "oasis_sun": case "oasis_fly":
            {
                var t = Spot("oasis"); Vector3 pool = ow.Shape.Pools.OrderBy(q => Flat(q.Item1, t.position)).First().Item1; pool = G(pool, 0f); float r = ow.Shape.Pools.OrderBy(q => Flat(q.Item1, t.position)).First().Item2; bool sun = id == "oasis_sun"; yield return Hour(sun ? 0.462f : 0.08f); yield return Wait(pool + Sun(180f) * (r + 9f), 8f); float y = Build.GroundY(pool + Sun(180f) * (r + 6f)); Note("pool r " + r + " water side " + y);
                if (sun) yield return Shoot(id, 4f, u => { Vector3 p = pool + Sun(180f) * (r + 1f - u * 5f); p.y = y + 1.7f + u * 0.6f; return p; }, u => { Vector3 p = pool + Sun(0f) * 40f; p.y = y + 5f; return p; }, 50f);
                else yield return Shoot(id, 4f, u => { Vector3 p = pool + Sun(35f) * (78f - u * 16f); p.y = y + 15f - u * 3f; return p; }, u => { Vector3 p = pool; p.y = y + 3f; return p; }, 48f);
                break;
            }
            case "village_street": yield return Here(id, "old_village", 0.44f, new Vector3(0.6f, 1.7f, 33f), new Vector3(0.2f, 1.8f, 26f), new Vector3(-0.6f, 3.2f, -20f), 50f, 14f); break;
            case "pivot": { var t = Spot("n_abufahd"); yield return Hour(0.07f); yield return Wait(t.TransformPoint(new Vector3(0f, 0f, 48f)), 6f); Vector3 h = t.TransformPoint(new Vector3(0f, 0f, -10f)); yield return Shoot(id, 4f, u => G(h + Sun(40f) * (46f - u * 10f), 7f + u * 2f), u => G(h, 1.5f), 48f); break; }
            case "fields_air": { var p = ow.OnGround(ow.Layout.Pois.First(q => q.id == "n_hassan").pos); yield return Hour(0.075f); yield return Wait(p, 6f); Vector3 f = Quaternion.Euler(0f, 45f, 0f) * Vector3.forward; yield return Shoot(id, 5f, u => p - f * (62f - u * 26f) + U(15f - u * 3f), u => p + f * 45f, 52f); break; }
            case "wheat": { var p = ow.OnGround(ow.Layout.Pois.First(q => q.id == "n_saad").pos); yield return Hour(0.445f); yield return Wait(p + Sun(180f) * 20f, 6f); yield return Shoot(id, 4f, u => G(p + Sun(180f) * (10f - u * 5f), 1.25f), u => p + Sun(0f) * 60f + U(4f), 46f); break; }
            case "village_market": yield return Here(id, "village", 0.09f, new Vector3(5.2f, 1.7f, 15.5f), new Vector3(3.6f, 1.7f, 11.5f), new Vector3(-6f, 1.5f, -5f), 50f, 14f); break;
            case "village_walk": yield return Here(id, "village", 0.44f, new Vector3(0.5f, 1.7f, 41f), new Vector3(0.3f, 1.8f, 33f), new Vector3(0f, 2.6f, -10f), 48f, 14f); break;
            case "canal_dawn":
            {
                Vector3 best = Vector3.zero, dir = Vector3.forward; float bd = 1e9f, half = 6f;
                foreach (var l in ow.Shape.Lines) if (l.def.name == "canal") for (int i = 1; i + 1 < l.pts.Count; i++) { float q = Flat(l.pts[i], o); if (q < bd && q > 90f) { bd = q; best = l.pts[i]; dir = l.pts[i + 1] - l.pts[i]; half = l.def.half + l.def.bank; } }
                dir.y = 0f; dir.Normalize(); yield return Hour(0.045f); if (Vector3.Dot(dir, ToSun()) < 0f) dir = -dir; Vector3 side = Vector3.Cross(Vector3.up, dir); Vector3 bank = best + side * half; yield return Wait(bank - dir * 9f, 16f); float y = Build.GroundY(bank);
                yield return Shoot(id, 4f, u => { Vector3 p = best + side * (half * 0.35f) + dir * (u * 4f); p.y = y + 1.4f; return p; }, u => { Vector3 p = best + dir * 45f; p.y = y + 0.8f; return p; }, 50f); break;
            }
            case "buffalo":
            {
                var t = Spot("ezba"); yield return Hour(0.445f); yield return Wait(t.TransformPoint(new Vector3(0f, 0f, 50f)), 10f); var g = Herd("buffalo", t.position); Need(g != null, "no buffalo"); Vector3 m = g.members.OrderBy(q => (q.t.position - Body.position).sqrMagnitude).First().t.position, water = m; float bd = 1e9f; foreach (var l in ow.Shape.Lines) foreach (var q in l.pts) if (Flat(q, m) < bd) { bd = Flat(q, m); water = q; }
                Note(g.members.Count + " buffalo at " + V(m) + ", water " + bd.ToString("F0") + " m away"); Vector3 p = Free(m + U(0.9f), Sun(35f), 6f, 1.15f); Put(p + (p - m).normalized * 8f); yield return Game(2f); Vector3 side = Vector3.Cross(Vector3.up, m - p).normalized; yield return Shoot(id, 4f, u => p + side * (u * 1.6f - 0.8f), u => m + U(0.9f), 42f); break;
            }
            case "ezba_towers": yield return Here(id, "ezba", 0.443f, new Vector3(-21f, 1.5f, -20f), new Vector3(-23.5f, 1.7f, -22f), new Vector3(-38.5f, 6.4f, -34f), 52f, 10f); break;
            case "ezba_lane": yield return Here(id, "ezba", 0.07f, new Vector3(0.6f, 1.6f, 36f), new Vector3(0.3f, 1.7f, 29f), new Vector3(0f, 2.2f, -20f), 48f, 14f); break;
            case "barrage":
            {
                yield return Hour(0.452f); Vector3 a = o + new Vector3(-1566f, 0f, 200f), b = o + new Vector3(-1738f, 0f, 200f); yield return Wait(o + new Vector3(-1545f, 0f, 165f), 10f); float y = Build.GroundY(o + new Vector3(-1545f, 0f, 165f)); float s = Vector3.Dot(ToSun(), Vector3.forward) > 0f ? 1f : -1f;
                yield return Shoot(id, 4f, u => new Vector3(a.x - 18f - u * 7f, y + 3.4f + u, a.z + s * 46f), u => new Vector3(b.x + 90f, y + 3f, b.z), 52f); break;
            }
            case "moulid_night": yield return Here(id, "moulid", 0.525f, new Vector3(5f, 1.7f, 33f), new Vector3(3f, 1.9f, 26f), new Vector3(0f, 4.6f, -12f), 52f, 14f); break;
            case "lake": { var t = Spot("fish_lake"); yield return Hour(0.458f); Vector3 n = (new Vector3(o.x + 800f, 0f, o.z + 1820f) - new Vector3(t.position.x, 0f, t.position.z)).normalized, side = Vector3.Cross(Vector3.up, n), j = t.position + n * 46f - side * 10f; float y = t.position.y; yield return Wait(t.position + n * 38f, 10f); yield return Shoot(id, 4f, u => { Vector3 p = j - n * (3f - u * 5f) + side * (15f - u * 1.5f); p.y = y + 2.4f; return p; }, u => { Vector3 p = j + n * 32f - side * 2f; p.y = y + 0.8f; return p; }, 48f); break; }
            default: Fail("no such shot: " + id); break;
        }
    }
}
#endif
