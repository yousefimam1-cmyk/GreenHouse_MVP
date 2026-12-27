// Headless tests: animals (Scripts/Life/Animals). Pure() needs no game: herds lived through for days, gaits on the real
// skeletons. World() plays petting, feeding, riding, wildlife and old saves in the running game. Quick run: animals.sh.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

#if ANIMALS_ONLY
static class T
{
    public static int Bad;
    public static void Check(string n, bool ok, string more = "") { Console.WriteLine((ok ? "  ok    " : "  FAIL  ") + n + (ok && more == "" ? "" : "  [" + more + "]")); if (!ok) Bad++; }
}
static class AnimalsOnly { static int Main(string[] a) { FakeEngine.ResourcesRoot = a[0]; AnimalTests.Pure(); return T.Bad; } }
#endif

static class AnimalTests
{
    const float Day = 1440f;

    public static HerdSim Pen(int seed)
    {
        var h = new HerdSim(seed) { Half = new Vector2(9f, 6f), RestPlace = new Vector3(-2f, 0f, 1.6f), RestRadius = 3.6f, DaySeconds = Day };
        h.Blocks.Add(new Vector4(2.5f, -6f, 9f, -0.2f)); h.Blocks.Add(new Vector4(-1.5f, -5.15f, 1.5f, -4.45f)); h.Blocks.Add(new Vector4(-7.9f, -1.2f, -7.1f, 1.2f));
        foreach (float x in new[] { -1.05f, 0f, 1.05f }) h.Spots.Add(new HerdSpot { pos = new Vector3(x, 0f, -4.55f), heading = 180f, height = 0.52f });
        foreach (float z in new[] { -0.95f, 0f, 0.95f }) h.Spots.Add(new HerdSpot { pos = new Vector3(-7.2f, 0f, z), heading = -90f, height = 0.56f, water = true });
        return h;
    }
    static void Fill(HerdSim h, params (string id, int n)[] kinds)
    {
        int id = 1; var r = new System.Random(5);
        foreach (var k in kinds) for (int i = 0; i < k.n; i++) h.Add(AnimalSpecies.Get(k.id), id++, new Vector3((float)r.NextDouble() * 14f - 7f, 0f, (float)r.NextDouble() * 9f - 4f));
    }

    class Watch { public float worst, sum, outside; public long pairs, bad; public int steps; public Dictionary<HerdAgent, float[]> life = new Dictionary<HerdAgent, float[]>(); }

    static Watch Live(HerdSim h, float days, float dt = 0.1f, Action<HerdSim, float> also = null)
    {
        var w = new Watch(); foreach (var a in h.Agents) w.life[a] = new float[6];   // walked, ate, drank, slept at night, night, longest wait on the way
        var last = h.Agents.ToDictionary(a => a, a => a.pos); var wait = h.Agents.ToDictionary(a => a, a => 0f);
        for (float t = 0f; t < days * Day; t += dt)
        {
            h.Hour = (6f + t / Day * 24f) % 24f; also?.Invoke(h, t); h.Step(dt); w.steps++;
            bool night = h.Hour > 22f || h.Hour < 5f;
            foreach (var a in h.Agents)
            {
                var l = w.life[a]; float moved = (a.pos - last[a]).magnitude; l[0] += moved; last[a] = a.pos;
                if (a.arrived && a.doing == AnimalDoing.Eat) l[1] += dt; if (a.arrived && a.doing == AnimalDoing.Drink) l[2] += dt;
                if (night) { l[4] += dt; if (a.doing == AnimalDoing.Sleep && a.arrived) l[3] += dt; }
                wait[a] = !a.arrived && moved < 0.02f * dt ? wait[a] + dt : 0f; l[5] = Mathf.Max(l[5], wait[a]);
                float m = Mathf.Max(a.sp.halfWidth * 1.25f, a.sp.halfLength * 0.72f) * a.scale;
                if (!h.Clear(a.pos, m - 0.02f)) w.outside += dt;
            }
            for (int i = 0; i < h.Agents.Count; i++) for (int j = i + 1; j < h.Agents.Count; j++)
            {
                float g = HerdSim.Gap(h.Agents[i], h.Agents[j]); w.pairs++; float tol = 0.12f * (h.Agents[i].sp.halfLength + h.Agents[j].sp.halfLength); if (g < -tol) { w.bad++; } w.worst = Mathf.Min(w.worst, g / (h.Agents[i].sp.halfLength + h.Agents[j].sp.halfLength));
            }
        }
        return w;
    }

    public static void Pure()
    {
        Console.WriteLine("Animals: a full pen lives through three days");
        var h = Pen(3); Fill(h, ("camel", 2), ("cow", 4), ("sheep", 6), ("goat", 6), ("chicken", 12));
        var clock = System.Diagnostics.Stopwatch.StartNew(); var w = Live(h, 3f); clock.Stop();
        T.Check("Nobody walks through the fence, the barn or a trough", w.outside < 0.5f, w.outside.ToString("F1") + " s");
        T.Check("Nobody stands in another animal", w.bad < w.pairs / 5000, w.bad + " of " + w.pairs + " worst " + w.worst.ToString("F2"));
        T.Check("Everyone eats and drinks", w.life.Values.All(l => l[1] > 20f && l[2] > 8f), "least eating " + w.life.Values.Min(l => l[1]).ToString("F0") + " s, drinking " + w.life.Values.Min(l => l[2]).ToString("F0") + " s");
        T.Check("They sleep at night", w.life.Values.All(l => l[3] > l[4] * 0.75f), w.life.Values.Min(l => l[3] / l[4]).ToString("P0"));
        T.Check("Everyone gets around", w.life.All(kv => kv.Value[0] > 60f), string.Join(" ", w.life.GroupBy(k => k.Key.sp.id).Select(g => g.Key + " " + g.Min(k => k.Value[0]).ToString("F0") + "m")));
        T.Check("Nobody is stuck", w.life.Values.All(l => l[5] < 14f), "longest wait " + w.life.Values.Max(l => l[5]).ToString("F1") + " s, given up " + h.Agents.Sum(a => a.giveUps));
        T.Check("Few changes of mind", h.Agents.Sum(a => a.giveUps) < h.Agents.Count * 3 * 12, h.Agents.Sum(a => a.giveUps) + "");
        Console.WriteLine("  (step of 30 animals: " + (clock.Elapsed.TotalMilliseconds / w.steps).ToString("F3") + " ms with the checks)");

        Console.WriteLine("Animals: strangers, friends, cars");
        h = Pen(4); Fill(h, ("sheep", 5), ("cow", 2)); Live(h, 0.1f); var shy = h.Agents[0]; foreach (var a in h.Agents) { a.trust = 0f; a.hunger = a.thirst = 0f; }
        h.Hour = 9f; Vector3 man = new Vector3(5f, 0f, 3f); float closest = 99f;
        for (float t = 0f; t < 25f; t += 0.1f) { Vector3 to = shy.pos - man; Vector3 v = to.normalized * 1.3f; man += v * 0.1f; h.Threats.Clear(); h.Threats.Add(new HerdThreat { pos = man, velocity = v, size = 0.3f }); h.Step(0.1f); if (t > 4f) closest = Mathf.Min(closest, HerdSim.Flat(shy.pos - man).magnitude); }
        T.Check("A shy sheep keeps away from a stranger who walks after it", shy.doing == AnimalDoing.MoveOff || shy.doing == AnimalDoing.Flee || HerdSim.Flat(shy.pos - man).magnitude > 1.2f, closest.ToString("F2") + " " + shy.doing);
        h = Pen(5); Fill(h, ("cow", 1), ("goat", 1)); foreach (var a in h.Agents) { a.trust = 0.9f; a.hunger = a.thirst = 0f; }
        h.Hour = 9f; man = new Vector3(-2f, 0f, 3f); float near = 99f;
        for (float t = 0f; t < 60f; t += 0.1f) { h.Threats.Clear(); h.Threats.Add(new HerdThreat { pos = man, feedInHand = true, size = 0.3f }); h.Step(0.1f); near = Mathf.Min(near, h.Agents.Max(a => HerdSim.Flat(a.pos - man).magnitude)); }
        T.Check("Trusting animals come to hay in your hand", near < 2.6f, near.ToString("F2"));
        h = Pen(6); Fill(h, ("sheep", 6), ("chicken", 6)); foreach (var a in h.Agents) a.trust = 0.8f; float fast = 0f; h.Hour = 9f;
        var car = Live(h, 0.03f, 0.05f, (q, t) => { q.Threats.Clear(); float x = -20f + (t % 6f) * 8f; q.Threats.Add(new HerdThreat { pos = new Vector3(x, 0f, 7.5f), velocity = new Vector3(8f, 0f, 0f), vehicle = true, size = 2f }); fast = Mathf.Max(fast, q.Agents.Max(a => a.speed)); });
        T.Check("Even friends run from a fast car, and stay inside", fast > 1.4f && car.outside < 0.2f, fast.ToString("F1") + " m/s, outside " + car.outside.ToString("F1"));

        Console.WriteLine("Animals: herds on open land, calling the herd");
        foreach (string id in new[] { "camel", "sheep", "buffalo", "egret", "gerbil" })
        {
            h = new HerdSim(8) { Radius = id == "gerbil" ? 9f : 18f, Pasture = true, HasFeed = false, HasWater = false, DaySeconds = Day, RestRadius = 6f }; Fill(h, (id, id == "sheep" ? 12 : 5)); foreach (var a in h.Agents) a.pos = a.pos * 0.6f;
            w = Live(h, 1f); T.Check(id + ": grazes, keeps together, no overlap", w.outside < 0.5f && w.bad < w.pairs / 5000 && w.life.Values.All(l => l[5] < 14f && l[0] > 4f), "outside " + w.outside.ToString("F1") + " overlaps " + w.bad + "/" + w.pairs + " wait " + w.life.Values.Max(l => l[5]).ToString("F1") + " walked " + w.life.Values.Min(l => l[0]).ToString("F0"));
        }
        h = new HerdSim(9) { Radius = 60f, Pasture = true, HasFeed = false, HasWater = false, DaySeconds = Day }; Fill(h, ("sheep", 10)); h.Hour = 9f; Vector3 lead = Vector3.zero;
        for (float t = 0f; t < 60f; t += 0.1f) { lead += new Vector3(0.07f, 0f, 0.03f); h.Leader = lead; h.Step(0.1f); }
        T.Check("The flock follows its shepherd", h.Agents.All(a => HerdSim.Flat(a.pos - lead).magnitude < 13f), h.Agents.Max(a => HerdSim.Flat(a.pos - lead).magnitude).ToString("F1") + " m behind at most");
        foreach (var sp in AnimalSpecies.All) T.Check(sp.id + ": sensible numbers", sp.walk > 0.1f && sp.run > sp.walk * 2f && sp.halfLength > sp.halfWidth && sp.leg > 0f && sp.Coat(12, true) == sp.Coat(12, true), "leg " + sp.leg);
        Gaits();
    }

    static void Gaits()
    {
        Console.WriteLine("Animals: gaits on the real skeletons (AnimalRigs.json)");
        foreach (var sp in AnimalSpecies.All)
        {
            string json = AnimalRigs.Json(sp.id); if (json == null) { T.Check(sp.id + ": skeleton written", System.IO.Directory.GetFiles(FakeEngine.ResourcesRoot + "/Models/Animals", sp.id + ".fbx").Length == 0); continue; }
            var root = new GameObject(sp.id).transform; AnimalRigs.Build(json, root, out var rest); root.position = new Vector3(3f, 0f, -2f); root.rotation = Quaternion.Euler(0f, 40f, 0f);
            var q = new AnimalPoser(root, sp, 7); var ground = Enumerable.Range(0, q.LegCount).Select(i => q.Foot(i, root).y).ToArray();
            T.Check(sp.id + ": bones found, right size", q.Bound && (sp.kind == AnimalKind.Fish || Mathf.Abs(q.LegLength / sp.leg - 1f) < 0.05f), q.LegLength.ToString("F3") + " vs " + sp.leg);
            if (sp.kind == AnimalKind.Quadruped || sp.kind == AnimalKind.Bird)
            {
                foreach (float v in sp.kind == AnimalKind.Bird ? new[] { sp.walk } : new[] { sp.walk, 0.95f * Mathf.Sqrt(9.81f * q.LegLength) })
                {
                    float slip = 0f, under = 0f, lift = 0f, dt = q.LegLength < 0.4f ? 1f / 240f : 1f / 60f; int held = 0; q.Speed = v; for (int i = 0; i < 180; i++) { root.position = root.position + root.forward * (v * dt); q.Tick(dt); }
                    var prev = Enumerable.Range(0, q.LegCount).Select(i => root.TransformPoint(q.Foot(i, root))).ToArray();
                    var down = new int[q.LegCount]; var speeds = new List<float>[q.LegCount]; for (int l = 0; l < q.LegCount; l++) speeds[l] = new List<float>();
                    for (int i = 0; i < 480; i++)
                    {
                        root.position = root.position + root.forward * (v * dt); q.Tick(dt);
                        for (int l = 0; l < q.LegCount; l++)
                        {
                            Vector3 f = root.TransformPoint(q.Foot(l, root)); float up = f.y - ground[l]; lift = Mathf.Max(lift, up); under = Mathf.Min(under, up);
                            // the middle of each step on the ground: the foot must stand still
                            if (up < 0.012f * q.LegLength) speeds[l].Add(HerdSim.Flat(f - prev[l]).magnitude / dt / v); else { int trim = Math.Max(4, speeds[l].Count / 5); for (int m = trim; m < speeds[l].Count - trim; m++) { held++; slip = Mathf.Max(slip, speeds[l][m]); } speeds[l].Clear(); }
                            prev[l] = f;
                        }
                    }
                    T.Check(sp.id + " at " + v.ToString("F1") + " m/s: feet hold the ground, lift and never sink", held > 24 && slip < 0.35f && under > -0.05f * q.LegLength && lift > 0.03f * q.LegLength, "held " + held + " slip " + slip.ToString("F2") + " sink " + (under / q.LegLength).ToString("F3") + " lift " + (lift / q.LegLength).ToString("F2"));
                }
                q.Speed = 0f; q.Graze = 1f; q.FeedHeight = 0.02f * q.LegLength; for (int i = 0; i < 300; i++) q.Tick(1f / 60f);
                float lo = 9f; for (int i = 0; i < 300; i++) { q.Tick(1f / 60f); lo = Mathf.Min(lo, q.Muzzle(root).y); }
                if (sp.grazer) T.Check(sp.id + ": the mouth reaches the ground and stays above it", lo > -0.06f * q.LegLength && lo < 0.24f * q.LegLength, (lo / q.LegLength).ToString("F2"));
                q.Graze = 0f; q.Lie = 1f; float jump = 0f; var bones = q.Bones.ToArray(); var before = bones.Select(b => b.Value.localRotation).ToArray();
                for (int i = 0; i < 300; i++) { q.Tick(1f / 60f); for (int b = 0; b < bones.Length; b++) { jump = Mathf.Max(jump, Quaternion.Angle(before[b], bones[b].Value.localRotation)); before[b] = bones[b].Value.localRotation; } }
                T.Check(sp.id + ": lies down without a jerk, up again by itself when it walks", q.LieNow > 0.95f && jump < (sp.kind == AnimalKind.Bird ? 12f : 9f), jump.ToString("F1") + " deg/frame");
                q.Speed = sp.walk; for (int i = 0; i < 200; i++) q.Tick(1f / 60f); T.Check(sp.id + ": stands to walk", q.LieNow < 0.01f);
            }
        }
    }
#if !ANIMALS_ONLY
    static int e0;
    public static void Run() { Pure(); if (HerdManager.Instance == null) { Program.BuildWorld(); FakeEngine.Run(4f, 0.1f); } World(); }
    public static void World()
    {
        Console.WriteLine("Animals: care, riding, wildlife in the game");
        e0 = FakeEngine.Errors.Count; var herd = HerdManager.Instance; var eco = EconomyManager.Instance; var pen = AnimalPen.Instance; var clock = WorldClock.Instance;
        if (eco.Owned("sheep") == 0) { eco.AddMoney(3000); eco.TryBuy("sheep"); } eco.AddFeed(20f); FakeEngine.Run(1.5f, 0.1f);
        var s = pen.Animals.First(a => a.animalId == "sheep"); var r = herd.Find(s.uid);
        T.Check("Pen animals have a body, a herd place and a name", s.Body != null && s.Agent != null && AnimalNames.For(r).Length > 1 && s.GetComponent<CozyProp>() != null, AnimalNames.For(r));
        r.food = 0.4f; r.treatDay = -9; r.petDay = -9; float feed = eco.Feed, trust = r.trust; int money = eco.Money;
        T.Check("A hungry one is fed first", AnimalCare.Next(s) == AnimalCare.Act.Feed); AnimalCare.Use(s);
        T.Check("Hand feeding uses the same ration as the feeder", Mathf.Abs(feed - eco.Feed - SpeciesTraits.Get("sheep").ration) < 0.01f && r.food == 1f && r.trust > trust && eco.Money == money);
        AnimalCare.Use(s); float t1 = r.trust; AnimalCare.Use(s); T.Check("Petting counts once a day", r.petDay == clock.Day && r.trust == t1 && t1 > trust + 0.15f);
        string n0 = AnimalNames.For(r); AnimalNames.Change(r, 1); herd.Save(); T.Check("Names can be changed and are in the records", AnimalNames.For(r) != n0 && herd.ShortLine(r).Contains(AnimalNames.For(r)));
        T.Check("A sheep is not for riding", !AnimalRide.Can(s, r));
        // records from before the new animals
        var old = JsonUtility.FromJson<AnimalRecord>("{\"uid\":7,\"species\":\"sheep\",\"ageDays\":12,\"trait\":1.1}"); T.Check("Old saves load: no trust yet, a name anyway", old.uid == 7 && old.trust == 0f && AnimalNames.For(old).Length > 1);
        Heel(); Ride(); Wild();
        var buf = eco.Animal("buffalo"); T.Check("Buffalo and donkeys are only sold in the Delta", buf != null && eco.Animal("donkey") != null && (Regions.IsEgypt ? eco.PriceOf("buffalo") == buf.price : eco.PriceOf("buffalo") < 0));
        foreach (var act in PlaceActions.All.Where(x => x.what == PlaceAction.Do.Animal)) { var d = eco.Animal(act.good); T.Check("Buying at " + act.place + " to sell again never pays", d != null && PlaceActionSpot.CostOf(act) > d.price * HerdManager.ResaleShare * 1.05f, act.good + " " + PlaceActionSpot.CostOf(act) + " of " + (d != null ? d.price : 0)); }
        T.Check("Animals: no errors", FakeEngine.Errors.Count == e0, string.Join(" | ", FakeEngine.Errors.Skip(e0).Take(3)));
    }

    /// <summary>The dog is at heel, out of the picture, and stays when you aim at it.</summary>
    static void Heel()
    {
        var pets = PetSystem.Instance; var p = CozyFx.Player; if (pets == null || pets.Saluki == null || p == null) { T.Check("Pets there", false); return; }
        var dog = pets.Saluki.GetComponent<Actor>(); Vector3 back = p.position; Quaternion rot = p.rotation; p.rotation = Quaternion.identity; float front = 0f, all = 0f, far = 0f;
        Func<Actor, bool> inFront = a => { Vector3 l = p.InverseTransformPoint(a.transform.position); return l.z > 0.3f && Mathf.Abs(l.x) < l.z * 0.62f; };
        for (int i = 0; i < 300; i++) { p.position = p.position + p.forward * 0.18f; FakeEngine.Run(0.05f, 0.05f); all++; if (inFront(dog)) front++; if (i > 60) far = Mathf.Max(far, HerdSim.Flat(dog.transform.position - p.position).magnitude); }
        T.Check("The saluki runs at heel beside you, not in your view", front / all < 0.05f && far < 6f, (front / all).ToString("P0") + " in front, at most " + far.ToString("F1") + " m away");
        p.rotation = Quaternion.Euler(0f, 180f, 0f); FakeEngine.Run(4f, 0.05f); T.Check("Turn round: it steps out of the picture", !inFront(dog), p.InverseTransformPoint(dog.transform.position).ToString());
        p.position = back; p.rotation = rot; FakeEngine.Run(0.5f, 0.05f);
    }

    static void Ride()
    {
        var player = CozyFx.Player; var life = PlayerLife.Instance; if (player == null || AnimalRide.Instance == null) { T.Check("Ride: player and system there", false); return; }
        var horse = UnityEngine.Object.FindObjectsByType<Actor>(FindObjectsSortMode.None).FirstOrDefault(a => a.Body != null && a.Body.Species.id == "horse"); T.Check("The farm has a horse", horse != null); if (horse == null) return;
        if (life.Carried != null) life.ToggleCarry(); Vector3 back = player.position; var fpc = player.GetComponent<StarterAssets.FirstPersonController>() ?? player.gameObject.AddComponent<StarterAssets.FirstPersonController>(); float drop = fpc != null ? fpc.CrouchDrop : 0f;
        T.Check("Get on the horse", AnimalRide.Mount(horse) && AnimalRide.Riding && !horse.enabled); FakeEngine.Run(0.2f, 0.05f);
        T.Check("In the saddle: higher and faster", fpc.CrouchDrop < -0.4f && PlayerLife.SpeedFactor > 1.2f && PlayerLife.Crouching && !PlayerLife.JumpAllowed);
        for (int i = 0; i < 40; i++) { player.position = player.position + new Vector3(0.25f, 0f, 0f); FakeEngine.Run(0.05f, 0.05f); }
        T.Check("The horse carries you and turns the way you go", HerdSim.Flat(horse.transform.position - player.position).magnitude < 0.3f && Mathf.Abs(Mathf.DeltaAngle(horse.transform.eulerAngles.y, 90f)) < 20f, horse.transform.eulerAngles.y + "");
        T.Check("Your own horse is not bumped", NpcBump.Instance == null || !NpcBump.Instance.Hit(horse.gameObject, Vector3.forward, 6f, null));
        Steer(player, horse);
        AnimalRide.Instance.Dismount(); FakeEngine.Run(1f, 0.05f);
        T.Check("Get off: everything as before, beside the horse", !AnimalRide.Riding && Mathf.Abs(fpc.CrouchDrop - drop) < 0.001f && !PlayerLife.Crouching && PlayerLife.JumpAllowed && horse.enabled && HerdSim.Flat(horse.transform.position - player.position).magnitude > 0.7f, fpc.CrouchDrop + " vs " + drop);
        player.position = back; FakeEngine.Run(0.1f, 0.05f);
    }

    /// <summary>What the FirstPersonController does in the saddle, with keys held for a while: ask Drive, move, let the animal follow.</summary>
    static void Hold(Transform p, float seconds, Vector2 keys, float target, Action<Vector3> each = null)
    {
        var r = AnimalRide.Instance; Vector3 v = p.forward * AnimalRide.Pace; float dt = 1f / 30f;
        for (float t = 0f; t < seconds; t += dt) { v = r.Drive(p, dt, keys, target, v); p.position += v * dt; r.Carry(dt); if (each != null) each(v); }
    }
    static void Steer(Transform p, Actor horse)
    {
        var box = horse.GetComponent<BoxCollider>(); T.Check("Riding: the animal's own collider does not push its rider out", box == null || !box.enabled);
        Vector3 open = p.position; p.position = Build.OnGround(open + new Vector3(4000f, 0f, 4000f)); p.rotation = horse.transform.rotation; AnimalRide.Moved(); Hold(p, 0.2f, Vector2.zero, 6f);
        Vector3 a = p.position; Hold(p, 3f, Vector2.zero, 6f); T.Check("Riding: nobody presses a key: it stands still", (p.position - a).magnitude < 0.001f);
        float side = 0f, spin = 0f, top = 0f, last = horse.transform.eulerAngles.y; Action<Vector3> watch = v => { side = Mathf.Max(side, Mathf.Abs(Vector3.Dot(v, horse.transform.right))); float y = horse.transform.eulerAngles.y; spin = Mathf.Max(spin, Mathf.Abs(Mathf.DeltaAngle(last, y)) * 30f); last = y; top = Mathf.Max(top, v.magnitude); };
        Hold(p, 1f, new Vector2(0f, 1f), 10f, watch); float after1 = top; Hold(p, 2f, new Vector2(0f, 1f), 10f, watch); T.Check("Riding: walk, trot, gallop: it gathers speed over a few strides", after1 > 3f && after1 < 7f && top > 9.5f, after1 + " then " + top);
        Hold(p, 2f, new Vector2(-0.7f, 0.7f), 10f, watch); Hold(p, 1f, new Vector2(1f, 0f), 10f, watch); T.Check("Riding: it goes where its nose points, never sideways, and turns like a horse", side < 0.02f && spin > 40f && spin < 130f, side + " m/s sideways, " + spin + " deg/s");
        T.Check("Riding: the view turns with the animal", Mathf.Abs(Mathf.DeltaAngle(p.eulerAngles.y, horse.transform.eulerAngles.y)) < 3f);
        Hold(p, 1.5f, Vector2.zero, 10f); float h0 = horse.transform.eulerAngles.y; a = p.position; Hold(p, 2f, new Vector2(0f, -1f), 10f); T.Check("Riding: back means stepping back, not turning round", Vector3.Dot(p.position - a, horse.transform.forward) < -1f && Mathf.Abs(Mathf.DeltaAngle(h0, horse.transform.eulerAngles.y)) < 1f, Vector3.Dot(p.position - a, horse.transform.forward).ToString());
        p.Rotate(Vector3.up * 90f); spin = 0f; last = horse.transform.eulerAngles.y; Hold(p, 0.3f, new Vector2(0f, 1f), 10f, watch); Hold(p, 2f, new Vector2(0f, 1f), 10f, watch); T.Check("Riding: forward follows the view", Mathf.Abs(Mathf.DeltaAngle(p.eulerAngles.y, horse.transform.eulerAngles.y)) < 4f && spin < 130f);
        // a wall across the way
        Hold(p, 1.5f, Vector2.zero, 10f); Vector3 f = horse.transform.forward; var wall = new GameObject("Test wall"); wall.transform.position = p.position + f * 8f + Vector3.up * 1.5f; wall.transform.rotation = horse.transform.rotation; var wc = wall.AddComponent<BoxCollider>(); wc.size = new Vector3(20f, 3f, 0.3f);
        Hold(p, 4f, new Vector2(0f, 1f), 10f); float gap = Vector3.Dot(wall.transform.position - p.position, f) - 0.15f; T.Check("Riding: the head stops before a wall, not the rider in it", gap > 1.2f && gap < 2.2f && AnimalRide.Pace < 0.2f, gap.ToString("F2") + " m");
        a = p.position; Hold(p, 1.5f, new Vector2(0f, -1f), 10f); T.Check("Riding: and it backs off again", Vector3.Dot(p.position - a, f) < -0.8f); UnityEngine.Object.Destroy(wall); FakeEngine.Tick(0.05f);
        var rock = new GameObject("Test rock"); rock.transform.position = p.position + f * 7f + Vector3.up * 1.5f; var rc = rock.AddComponent<BoxCollider>(); rc.size = new Vector3(0.6f, 3f, 0.6f); a = p.position; Hold(p, 5f, new Vector2(0f, 1f), 6f); T.Check("Riding: it goes round a tree or a rock by itself", (p.position - a).magnitude > 10f, (p.position - a).magnitude.ToString("F1") + " m"); UnityEngine.Object.Destroy(rock); FakeEngine.Tick(0.05f);
        p.position = open; AnimalRide.Moved(); Hold(p, 0.2f, Vector2.zero, 6f); FakeEngine.Run(0.2f, 0.05f);
    }

    static void Wild()
    {
        int kinds = 0; var seen = new HashSet<string>(); for (int x = -8; x < 8; x++) for (int z = -8; z < 8; z++) foreach (bool d in new[] { false, true }) { string a = Wildlife.Resident(x, z, d, out int n, out float rad, out _); if (a != null) { seen.Add(a); if (n > 0 && rad > 4f && AnimalSpecies.Get(a) != null) kinds++; else kinds = -9999; } if (a != Wildlife.Resident(x, z, d, out _, out _, out _)) kinds = -9999; }
        T.Check("Wildlife: the same land always has the same animals", kinds > 150 && seen.Count >= 11, kinds + " groups, " + string.Join(" ", seen));
        T.Check("Foxes at night, lizards by day", Wildlife.Out(AnimalSpecies.Get("fox"), 22f, 0f) && !Wildlife.Out(AnimalSpecies.Get("fox"), 12f, 0f) && Wildlife.Out(AnimalSpecies.Get("lizard"), 12f, 1f) && !Wildlife.Out(AnimalSpecies.Get("lizard"), 23f, 0f));
        var w = Wildlife.Instance; if (w == null || OpenWorld.Instance == null || !OpenWorld.Instance.IsBuilt) { Console.WriteLine("  (no open world here: groups not spawned)"); return; }
        var L = OpenWorld.Instance.Layout; int most = 0, groups = 0;
        for (int i = 0; i < 6; i++) { Vector3 at = L.Center + Quaternion.Euler(0f, i * 60f, 0f) * new Vector3(0f, 0f, L.Half * 0.72f); for (int k = 0; k < 90; k++) w.Scan(at); most = Math.Max(most, w.Alive); groups += w.Groups.Count(); }
        T.Check("Wildlife: herds around you, within the budget", most > 5 && most <= Wildlife.Budget && groups >= 4, most + " alive at most, " + groups + " groups");
        // coming up to a place with its own animals: they wake once and stay, they do not block the herds of the plain
        var empty = new List<string>();
        foreach (var k in (L.Delta ? Wildlife.DeltaKept : Wildlife.NajdKept).Select(k => k.place).Distinct())
        {
            var poi = L.Pois.FirstOrDefault(q => q.id == k); if (poi == null) continue;
            foreach (float far in new[] { 60f, 130f, 190f }) { Vector3 at = poi.pos + new Vector3(poi.radius + far, 0f, 0f); for (int n = 0; n < 40; n++) w.Scan(at); if (w.Groups.Any(g => g.members.Count == 0)) empty.Add(k + " from " + far + " m"); }
        }
        T.Check("Animals of a place do not wake and sleep in a loop while you come closer", empty.Count == 0, string.Join(", ", empty));
        T.Check("Nobody lives on a road or in a field", w.Groups.All(g => OpenWorld.Instance.FreeSpot(g.origin, 5f)));
        var market = L.Pois.FirstOrDefault(x => x.id == "camel_market");
        if (market != null) { w.Clear(); for (int k = 0; k < 120; k++) w.Scan(market.pos); var penned = w.Groups.Where(g => g.kept && g.sim.Radius <= 0f).ToList(); T.Check("Camels, sheep and goats stand in the pens of the camel market", penned.Count == 6 && penned.Where(g => g.species == "camel").Sum(g => g.members.Count) == 13, penned.Count + " pens, " + w.Alive + " animals"); }
        w.Clear(); T.Check("Cleared without leftovers", w.Alive == 0);
    }
#endif
}
