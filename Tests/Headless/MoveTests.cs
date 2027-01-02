using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

/// <summary>How people move, measured with the game's own code: the clips play on the skeleton as in Unity, FootMeter reads the planted foot.</summary>
public static class MoveTests
{
    const float Dt = 1f / 60f;
    static readonly BindingFlags All = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static void Call(object o, string m) { if (o == null) return; var f = o.GetType().GetMethod(m, All); if (f != null) f.Invoke(o, null); }
    static readonly Dictionary<string, PeopleData.Clip> clip = new Dictionary<string, PeopleData.Clip>();

    /// <summary>What Unity's Animation does in a frame: time goes on, the playing clips are mixed onto the bones.</summary>
    static void Animate(PersonBody p, float dt)
    {
        var a = p.GetComponent<Animation>(); a.Advance(dt); var on = a.Playing.ToList(); float sum = on.Sum(s => s.weight), leg = Mathf.Round(p.Data.LegLength / 0.06f) * 0.06f; if (sum <= 0f) return; int n = p.Bones.Length;
        Vector3 hips = Vector3.zero; var q = new Vector4[n];
        foreach (var s in on)
        {
            PeopleData.Clip c; if (!clip.TryGetValue(s.name, out c)) clip[s.name] = c = PeopleData.Clips.First(x => x.name == s.name);
            float t = c.loop ? Mathf.Repeat(s.time, c.Length) : Mathf.Clamp(s.time, 0f, c.Length), f = t * c.fps, w = s.weight / sum; int i = Mathf.Min((int)f, c.Frames - 1), j = Mathf.Min(i + 1, c.Frames - 1); f -= i; hips += Vector3.Lerp(c.hips[i], c.hips[j], f) * (w * leg);
            for (int b = 0; b < n; b++) { var r = Quaternion.Slerp(PeopleData.Rotation(c, i, b), PeopleData.Rotation(c, j, b), f); float k = w; var v = q[b]; if (r.x * v.x + r.y * v.y + r.z * v.z + r.w * v.w < 0f) k = -w; q[b] = new Vector4(v.x + r.x * k, v.y + r.y * k, v.z + r.z * k, v.w + r.w * k); }
        }
        p.Bones[0].localPosition = hips; for (int b = 0; b < n; b++) { var v = q[b]; float m = Mathf.Sqrt(v.x * v.x + v.y * v.y + v.z * v.z + v.w * v.w); p.Bones[b].localRotation = new Quaternion(v.x / m, v.y / m, v.z / m, v.w / m); }
    }

    static string feetState(Component f) { if (f == null) return ""; var ls = (Array)T.Get(f, "legs"); string o = ""; foreach (var l in ls) o += " [" + ((bool)T.Get(l, "down") ? "D" : "-") + ((bool)T.Get(l, "loose") ? "L" : "-") + ((float)T.Get(l, "step") >= 0f ? "S" : "-") + " " + ((Vector3)T.Get(l, "off")).magnitude.ToString("F3") + " h" + ((float)T.Get(l, "high")).ToString("F3") + "]"; return o + " drop " + ((float)T.Get(f, "reach1")).ToString("F3"); }
    static Func<Vector3, float> ground = p => 0f;
    static readonly List<string> lines = new List<string>();
    static FootMeter Film(string name, PersonBody p, float seconds, Action<float> act, Component late = null)
    {
        var m = new FootMeter(p, ground); var feet = p.gameObject.components.FirstOrDefault(c => c.GetType().Name == "PersonFeet"); var face = p.GetComponent<PersonFace>();
        for (float t = 0f; t < seconds; t += Dt)
        {
            Time.deltaTime = Dt; Time.time += Dt; Time.frameCount++; act(t); if (Camera.main != null) Camera.main.transform.position = p.transform.position + new Vector3(3f, 1.5f, 0f); Animate(p, Dt); Call(face, "LateUpdate"); if (late != null) Call(late, "LateUpdate"); Call(feet, "LateUpdate"); m.Sample(Dt);
            if (Environment.GetEnvironmentVariable("MOVE_DUMP") == name && t < 50f) { Vector3 o = p.transform.position; Func<string, string> v = b => { var q = p.transform.InverseTransformPoint(p.Bone(b).position); return q.y.ToString("F3") + "/" + q.z.ToString("F3"); }; Console.WriteLine("      " + t.ToString("F2") + " hips " + v("Hips") + " kneeL " + v("LeftLowerLeg") + " footL " + v("LeftFoot") + " kneeR " + v("RightLowerLeg") + " footR " + v("RightFoot") + feetState(feet) + " " + string.Join(" ", p.GetComponent<Animation>().Playing.Select(s => s.name + " " + s.weight.ToString("F2") + "@" + s.normalizedTime.ToString("F2")).ToArray())); }
        }
        Console.WriteLine("    " + name + ": " + m); lines.Add(name); return m;
    }

    public static readonly Dictionary<string, FootMeter> Got = new Dictionary<string, FootMeter>();
    public static void Run()
    {
        Console.WriteLine("Moves"); if (!PeopleData.Load()) return;
        T.Static(typeof(PersonFeet), "ResetStatics");   // the fake engine destroys without OnDisable: earlier sections' people would keep all the held-feet places
        // ---- the player: capsule velocity from MoveFeel, legs from ThirdPersonView
        var cap = new GameObject("Capsule"); var cc = cap.AddComponent<CharacterController>(); cc.height = 1.8f; cc.skinWidth = 0f; cc.center = new Vector3(0f, 0.9f, 0f);
        var camGo = new GameObject("Cam"); var cam = camGo.AddComponent<Camera>(); camGo.tag = "MainCamera"; var tp = new GameObject("View").AddComponent<ThirdPersonView>();
        T.Set(tp, "player", cap.transform); T.Set(tp, "cameraRoot", cap.transform); T.Set(tp, "fpCam", cam); T.Set(tp, "cam", cam); T.SetProp(tp, "IsThirdPerson", true); tp.GetType().GetMethod("EnsureModel", All).Invoke(tp, null);
        var me = People.BodyOf(tp.Model); Vector3 vel = Vector3.zero;
        Action<float, float, float, float> go = (speed, heading, look, dt) => { Vector3 want = Quaternion.Euler(0f, heading, 0f) * Vector3.forward * speed; vel = MoveFeel.StepVelocity(vel, want, dt, 1f, true); var q = cap.transform.position + vel * dt; q.y = ground(q); cap.transform.position = q; cap.transform.rotation = Quaternion.Euler(0f, look, 0f); };
        Action rest = () => { vel = Vector3.zero; Film("(rest)", me, 1.5f, t => go(0f, 0f, 0f, Dt), tp); };
        rest(); Got["walk"] = Film("player walk, steady", me, 3f, t => go(4.5f, 0f, 0f, Dt), tp); Got["run"] = Film("player run, steady", me, 3f, t => go(7.5f, 0f, 0f, Dt), tp);
        rest(); Got["start"] = Film("player start", me, 0.7f, t => go(4.5f, 0f, 0f, Dt), tp); Got["stop"] = Film("player stop", me, 0.8f, t => go(0f, 0f, 0f, Dt), tp);
        rest(); Got["slow"] = Film("player half stick 2.2 m/s", me, 3f, t => go(2.2f, 0f, 0f, Dt), tp); Got["stroll"] = Film("player stick 1.2 m/s", me, 3f, t => go(1.2f, 0f, 0f, Dt), tp);
        Got["turn"] = Film("player 180 turn", me, 1.5f, t => go(4.5f, t < 0.4f ? 0f : 180f, t < 0.4f ? 0f : 180f, Dt), tp); rest(); Got["look"] = Film("player looks round standing", me, 1.5f, t => go(0f, 0f, Mathf.Min(150f, t * 300f), Dt), tp);
        rest(); Got["back"] = Film("player backs off", me, 1.5f, t => go(4.5f, 180f, 0f, Dt), tp); rest();
        // ---- a ramp and steps
        var probe = typeof(PersonBody).Assembly.GetType("PersonFeet"); var hook = probe != null ? probe.GetField("Probe", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public) : null; if (hook != null) hook.SetValue(null, (Func<Vector3, float>)(p => ground(p)));
        float z0 = cap.transform.position.z; ground = p => Mathf.Max(0f, p.z - z0 - 1f) * 0.27f; Got["slope"] = Film("player up a 15 degree slope", me, 2f, t => go(4.5f, 0f, 0f, Dt), tp); Got["slopestand"] = Film("player stands on the slope", me, 1.5f, t => go(0f, 0f, 90f, Dt), tp);
        ground = p => 0f; rest(); z0 = cap.transform.position.z; ground = p => Mathf.Clamp(Mathf.Ceil((p.z - z0 - 1f) / 0.4f), 0f, 6f) * 0.17f; Got["steps"] = Film("player up steps of 17 cm", me, 1.2f, t => go(2f, 0f, 0f, Dt), tp); ground = p => 0f;
        // ---- wanderers and workers
        foreach (var k in new[] { "man", "woman", "boy", "old", "work-hoe", "work-pick" })
        {
            var g = new GameObject("Mover " + k); g.transform.position = new Vector3(40f, 0f, 0f); bool fem = k == "woman", job = k.StartsWith("work"); var mo = Build.TryModelHeight(fem ? "Characters/character-female-b" : "Characters/character-male-b", g.transform, 1.75f); var a = Actor.Attach(g, mo, job ? ActorMode.Worker : ActorMode.Wander, false); var b = People.BodyOf(g);
            b.Wear(PersonLook.Regional(false, fem, 4, k == "boy" ? "child" : k == "old" ? "elder" : job ? "worker" : null)); a.radius = job ? 2f : 5f; a.speed = k == "woman" ? 1.1f : k == "old" || job ? 0.7f : 1.2f; if (job) a.job = k; Call(a, "Start");
            Got[k] = Film(k, b, 40f, t => Call(a, "Update"));
        }
        // ---- a citizen of the town: corners, then stopped for a talk
        foreach (bool fem in new[] { false, true })
        {
            var frame = new GameObject("Town").transform; var g = new GameObject("Citizen"); var mo = Build.TryModelHeight(fem ? "Characters/character-female-b" : "Characters/character-male-b", g.transform, 1.75f); var a = Actor.Attach(g, mo, ActorMode.Wander, false); var b = People.BodyOf(g); b.Wear(PersonLook.Regional(false, fem, 4, null));
            var c = new NpcSim.Citizen { id = 3, female = fem, speed = 1.3f, moving = true }; Vector3 o = new Vector3(80f, 0f, 0f); foreach (var q in new[] { new Vector3(0, 0, 6), new Vector3(6, 0, 6), new Vector3(6, 0, 0), new Vector3(0, 0, 0), new Vector3(0, 0, 9) }) c.path.Add(o + q); c.pos = o; var w = g.AddComponent<TownWalker>(); w.Setup(a, c, frame, 0f);
            var walk = typeof(NpcSim).GetMethod("Walk", BindingFlags.Static | BindingFlags.Public); Action<float> step = dt => { if (walk != null) { walk.Invoke(null, new object[] { c, dt }); return; } float left = c.speed * dt; while (left > 0f && c.leg < c.path.Count) { Vector3 to = c.path[c.leg] - c.pos; to.y = 0f; float m = to.magnitude; if (m <= left) { c.pos = c.path[c.leg++]; left -= m; continue; } to /= m; c.pos += to * left; c.yaw = Mathf.MoveTowardsAngle(c.yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 260f * dt); left = 0f; } };
            string n = fem ? "woman of the town" : "man of the town"; Got[n] = Film(n + ", four corners", b, 20f, t => { step(Dt); Call(w, "Update"); }); var you = new GameObject("You").transform; you.position = g.transform.position + new Vector3(2f, 0f, 0f); w.Hold(3f, you); Got[n + " talk"] = Film(n + ", stopped and turned to you", b, 2f, t => Call(w, "Update"));
        }
        Func<string, float> slip = k => Got[k].PerStep; string all = string.Join(", ", Got.Select(g => g.Key + " " + g.Value.PerStep.ToString("F1")).ToArray());
        T.Check("Moves: a planted foot stays put (people under 6 cm a step, the player under 16)", new[] { "man", "woman", "boy", "old", "work-hoe", "work-pick", "man of the town", "woman of the town" }.All(k => slip(k) < 6f) && new[] { "walk", "run", "start", "stop" }.All(k => slip(k) < 16f), all);
        T.Check("Moves: standing people step round instead of turning like a plate", slip("look") < 4f && slip("man of the town talk") < 8f, all);
        T.Check("Moves: soles on the ground, nobody turns faster than 260 degrees a second while walking", new[] { "man", "woman", "boy", "old" }.All(k => Got[k].Turn < 260f && Got[k].Low > -0.03f));
        {   // what it costs, and never more people than the cap
            T.Static(typeof(PersonFeet), "ResetStatics"); var crowd = new List<PersonBody>(); for (int i = 0; i < 20; i++) { var g = new GameObject("Crowd " + i); g.transform.position = new Vector3(200f + i % 5, 0f, i / 5); crowd.Add(People.BodyOf(Build.TryModelHeight("Characters/character-male-b", g.transform, 1.75f).transform.parent.gameObject)); } foreach (var b in crowd) b.Play("walk");
            Camera.main.transform.position = new Vector3(202f, 1.5f, 1f); var tick = (Action<PersonBody>)(b => Call(b.GetComponent<PersonFeet>(), "LateUpdate")); var clock = new System.Diagnostics.Stopwatch(); int frames = 300;
            for (int f = 0; f < frames; f++) { Time.frameCount++; Time.time += Dt; foreach (var b in crowd) { b.transform.parent.position += new Vector3(0f, 0f, 1.1f * Dt); Animate(b, Dt); } clock.Start(); foreach (var b in crowd) tick(b); clock.Stop(); }
            int held = crowd.Count(b => b.GetComponent<PersonFeet>().Holding); double each = clock.Elapsed.TotalMilliseconds * 1000.0 / frames / Math.Max(1, held); Console.WriteLine("    cost: " + each.ToString("F1") + " microseconds a person and frame here (interpreted test engine), " + held + " of 20 held");
            T.Check("Moves: feet are held for a dozen people at most (4 on a phone)", held == PersonFeet.Most && PersonFeet.MostPhone == 4, held + ""); foreach (var b in crowd) UnityEngine.Object.Destroy(b.transform.parent.gameObject);
        }
        PersonFeet.Probe = null; foreach (var g in new[] { cap, camGo }) UnityEngine.Object.Destroy(g); foreach (var a in UnityEngine.Object.FindObjectsByType<Actor>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(a.gameObject); UnityEngine.Object.Destroy(tp.gameObject);
    }
}
