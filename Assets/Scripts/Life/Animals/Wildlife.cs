using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Animals out in the open world: camel herds and flocks on the plain, buffalo and donkeys along the Delta canals, egrets,
/// hoopoes and pigeons that take off when you come close, desert foxes and gerbils after sunset, lizards in the sun.
/// The land is a grid of 230 m cells and each cell decides from its place and the season who lives there, so a herd you
/// found is there again tomorrow; only cells around you are alive (a budget of bodies, built one at a time) and nothing is
/// saved. Herds are run by HerdSim, bodies by AnimalBody (instanced stills far away).
/// </summary>
[MazraaSystem(69)]
public class Wildlife : MonoBehaviour
{
    public static Wildlife Instance { get; private set; }
    public const float Cell = 230f, WakeAt = 200f, SleepAt = 250f;
    /// <summary>Most animals alive at once (mobile and low presets can lower it).</summary>
    public static int Budget = 48;

    public class Member { public HerdAgent agent; public AnimalBody body; public Transform t; public float air = -1f, airTime, wait; public Vector3 from, to; public float y; }
    public class Group
    {
        public string species; public AnimalSpecies sp; public HerdSim sim; public Vector3 origin; public readonly List<Member> members = new List<Member>();
        public long key; public int want, seed; public float farOwed, groundTimer, yaw; public bool tame, kept;
    }
    private readonly Dictionary<long, Group> groups = new Dictionary<long, Group>();
    public IEnumerable<Group> Groups => groups.Values;
    public int Alive { get { int n = 0; foreach (var g in groups.Values) n += g.members.Count; return n; } }
    private readonly List<long> drop = new List<long>();
    private float scan; private Vector3 playerLast; private bool seen; private string region = "";

    private void Awake() => Instance = this;
    private void OnDestroy() { if (Instance == this) Instance = null; }

    private struct Kind { public string id; public float weight; public int min, max; public float radius; public bool water; public Kind(string id, float w, int min, int max, float r, bool water = false) { this.id = id; weight = w; this.min = min; this.max = max; radius = r; this.water = water; } }
    private static readonly Kind[] Najd = { new Kind("camel", 0.17f, 3, 6, 24f), new Kind("sheep", 0.14f, 8, 13, 19f), new Kind("goat", 0.10f, 6, 10, 18f), new Kind("lizard", 0.10f, 1, 2, 12f), new Kind("gerbil", 0.09f, 3, 6, 9f), new Kind("fox", 0.09f, 1, 2, 22f), new Kind("hoopoe", 0.08f, 1, 2, 12f), new Kind("pigeon", 0.05f, 5, 9, 9f) };
    private static readonly Kind[] Delta = { new Kind("egret", 0.30f, 4, 8, 15f), new Kind("buffalo", 0.17f, 1, 4, 11f, true), new Kind("cow", 0.08f, 2, 4, 16f), new Kind("donkey", 0.10f, 1, 2, 10f), new Kind("sheep", 0.08f, 6, 10, 17f), new Kind("goat", 0.07f, 4, 8, 16f), new Kind("pigeon", 0.09f, 6, 10, 9f), new Kind("hoopoe", 0.07f, 1, 2, 12f) };

    /// <summary>Animals that belong to a place: in a pen of the camel market (x, z from its centre, half sizes) or on free ground beside it (half = 0).</summary>
    public struct Kept { public string place, id; public int n; public float x, z, half; public Kept(string p, string id, int n, float x = 0f, float z = 0f, float half = 0f) { place = p; this.id = id; this.n = n; this.x = x; this.z = z; this.half = half; } }
    public static readonly Kept[] NajdKept = { new Kept("camel_market", "camel", 4, -20f, -3f, 5.6f), new Kept("camel_market", "camel", 3, -33f, -3f, 5.6f), new Kept("camel_market", "camel", 3, -7f, -3f, 5.6f), new Kept("camel_market", "camel", 3, -20f, -25f, 5.6f), new Kept("camel_market", "sheep", 6, 6f, -25f, 5.6f), new Kept("camel_market", "goat", 6, -7f, -25f, 5.6f),
        new Kept("dairy", "cow", 5), new Kept("n_abufahd", "camel", 3), new Kept("n_alotaibi", "sheep", 8), new Kept("n_alharbi", "goat", 6), new Kept("red_dunes", "camel", 3), new Kept("old_village", "goat", 5) };
    public static readonly Kept[] DeltaKept = { new Kept("dairy", "cow", 5), new Kept("ezba", "buffalo", 4), new Kept("ezba", "donkey", 2), new Kept("village", "donkey", 2), new Kept("village", "buffalo", 3), new Kept("n_hassan", "buffalo", 2), new Kept("n_saad", "sheep", 7), new Kept("n_fathy", "goat", 5), new Kept("island", "buffalo", 3), new Kept("moulid", "donkey", 2), new Kept("brick_kiln", "donkey", 3) };

    private bool KeptGroup(OpenWorld w, int i, Kept k, Vector3 player)
    {
        long key = long.MinValue + i; if (groups.ContainsKey(key)) return false;
        WorldPoi poi = null; foreach (var p in w.Layout.Pois) if (p.id == k.place) { poi = p; break; }
        if (poi == null || Flat(poi.pos - player) > WakeAt + poi.radius || !AnimalBody.Has(k.id)) return false;
        Vector3 at = poi.pos; float yaw = 0f;
        if (k.half > 0f)
        {
            if (!w.Places.TryGetValue(k.place, out var t) || t == null) return false;
            at = t.TransformPoint(new Vector3(k.x, 0f, k.z)); yaw = t.eulerAngles.y;
        }
        else
        {
            bool found = false;
            for (int a = 0; a < 24 && !found; a++) { Vector3 q = poi.pos + Quaternion.Euler(0f, 47f * (a + i * 5), 0f) * Vector3.forward * (poi.radius + 24f + a * 0.8f); if (w.FreeSpot(q, 11f)) { at = q; found = true; } }
            if (!found) return false;
        }
        if (Flat(at - player) > WakeAt) return false;   // the place is near, its animals are not yet: woken now they fell asleep at the next look, again and again, and nobody else ever came
        var sp = AnimalSpecies.Get(k.id); var g = new Group { species = k.id, sp = sp, origin = w.OnGround(at), yaw = yaw, key = key, want = k.n, seed = 500 + i * 37, tame = true, kept = true, sim = new HerdSim(500 + i) { HasFeed = false, HasWater = false, Pasture = k.half <= 0f, RestRadius = 4f } };
        if (k.half > 0f) { g.sim.Half = new Vector2(k.half, k.half); float s = k.z > -14f ? 1f : -1f; g.sim.Blocks.Add(new Vector4(-1.8f, s * 4.6f - 0.4f, 1.8f, s * 4.6f + 0.4f)); g.sim.Radius = 0f; }
        else g.sim.Radius = 10f;
        groups[key] = g; return true;
    }

    private static uint Hash(int x, int z, int s) { unchecked { uint h = (uint)(x * 73856093) ^ (uint)(z * 19349663) ^ (uint)(s * 83492791); h ^= h >> 13; h *= 1274126177u; return h ^ (h >> 16); } }
    private static float Unit(uint h) => (h & 0xffff) / 65536f;

    /// <summary>Who lives in a cell of the land (null = nobody). The same answer every time.</summary>
    public static string Resident(int cx, int cz, bool delta, out int count, out float radius, out bool water)
    {
        count = 0; radius = 0f; water = false; float r = Unit(Hash(cx, cz, 1));
        foreach (var k in delta ? Delta : Najd)
        {
            if ((r -= k.weight) > 0f) continue;
            count = k.min + (int)(Hash(cx, cz, 2) % (uint)(k.max - k.min + 1)); radius = k.radius; water = k.water; return k.id;
        }
        return null;
    }

    /// <summary>Hours when these animals are out.</summary>
    public static bool Out(AnimalSpecies sp, float hour, float heat)
    {
        if (sp.night) return hour >= 17.5f || hour < 6.8f;
        if (sp.kind == AnimalKind.Lizard) return hour > 8f && hour < 18f;
        if (sp.kind == AnimalKind.Bird) return hour > 5.5f && hour < 19f;
        return true;
    }

    private static float Hour { get { var c = WorldClock.Instance; return c == null ? 10f : (6f + c.DayProgress * 24f) % 24f; } }
    private static float Heat { get { var c = WorldClock.Instance; return c == null ? 0f : Husbandry.HeatLoad(c.Season, c.Weather); } }

    private void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.5f); if (dt <= 0f) return;
        var veh = Vehicle.Current; var p = veh != null ? veh.transform : CozyFx.Player; if (p == null) return;
        Vector3 v = seen ? (p.position - playerLast) / dt : Vector3.zero; v.y = 0f; if (v.magnitude > 45f) v = Vector3.zero;
        playerLast = p.position; seen = true;
        if ((scan -= dt) <= 0f) { scan = 0.4f; Scan(p.position); }
        foreach (var g in groups.Values) Run(g, dt, p.position, v, veh != null);
        PondFish(p.position, v, dt);
    }

    /// <summary>Wake the cells around the player, put far ones to sleep; one new animal per call.</summary>
    public void Scan(Vector3 player)
    {
        if (region != Regions.CurrentId) { Clear(); region = Regions.CurrentId; }
        var world = OpenWorld.Instance; if (world == null || !world.IsBuilt) return;
        float hour = Hour, heat = Heat; drop.Clear();
        foreach (var kv in groups)
        {
            float d = Flat(kv.Value.origin - player);
            if (d > SleepAt || (!Out(kv.Value.sp, hour, heat) && d > 90f)) drop.Add(kv.Key);
        }
        foreach (long k in drop) { Free(groups[k]); groups.Remove(k); }
        // finish the group that is still growing first
        int alive = Alive;
        foreach (var g in groups.Values) if (g.members.Count < g.want) { if (alive >= Budget) { g.want = g.members.Count; return; } for (int m = g.kept ? 3 : 1; m > 0 && g.members.Count < g.want; m--) AddMember(g); return; }
        var kept = region == "nile_delta" ? DeltaKept : NajdKept; for (int i = 0; i < kept.Length; i++) if (alive < Budget && KeptGroup(world, i, kept[i], player)) return;
        if (alive >= Budget) return;
        int cx = Mathf.FloorToInt(player.x / Cell), cz = Mathf.FloorToInt(player.z / Cell);
        for (int x = cx - 1; x <= cx + 1; x++) for (int z = cz - 1; z <= cz + 1; z++)
        {
            long key = ((long)x << 32) ^ (uint)z; if (groups.ContainsKey(key)) continue;
            string id = Resident(x, z, region == "nile_delta", out int count, out float radius, out bool water); var sp = AnimalSpecies.Get(id);
            if (sp == null || !Out(sp, hour, heat) || !AnimalBody.Has(id)) continue;
            if (!Site(world, x, z, id, radius, water, out Vector3 at)) continue;
            float d = Flat(at - player); if (d > WakeAt || d < (sp.halfLength > 0.5f ? 70f : 28f)) continue;     // never pops up in front of you
            var g = new Group { species = id, sp = sp, origin = at, key = key, want = count, seed = (int)(Hash(x, z, 3) & 0xffff), sim = new HerdSim((int)(Hash(x, z, 4) & 0x7fffff)) { Radius = radius, Pasture = true, HasFeed = false, HasWater = false, RestRadius = Mathf.Min(radius * 0.4f, 7f) }, tame = sp.halfLength > 0.5f && !sp.night };
            groups[key] = g; AddMember(g); return;
        }
    }

    /// <summary>Buffalo live at the water: a herd stands this close to a canal, the river or a drain, or it is not there.</summary>
    public const float WaterSide = 60f;

    /// <summary>A free spot in the cell: off roads, fields, places; water lovers only beside a canal.</summary>
    public static bool Site(OpenWorld w, int cx, int cz, string id, float radius, bool water, out Vector3 at)
    {
        bool green = w.Shape != null && w.Shape.Delta;
        for (int i = 0; i < (green ? 18 : 6); i++)
        {
            at = new Vector3((cx + 0.15f + 0.7f * Unit(Hash(cx, cz, 10 + i))) * Cell, 0f, (cz + 0.15f + 0.7f * Unit(Hash(cx, cz, 30 + i))) * Cell);
            if (green && !water && i < 14 && !Likes(w, id, at)) continue;
            if (w.FreeSpot(at, radius) && (!water || w.Shape == null || w.Shape.CanalDistance(at.x, at.z) < WaterSide)) { at = w.OnGround(at); return true; }
        }
        at = Vector3.zero; return false;
    }

    // ------------------------------------------------------------------ fish in the farm reservoir
    private Group pond; private float pondTimer;
    public Group Pond => pond;
    private void PondFish(Vector3 player, Vector3 vel, float dt)
    {
        var water = FishingManager.Instance != null ? FishingManager.Instance.Pond : null;
        if (water == null) { pond = null; return; }
        if (pond == null || pond.members.Count == 0)
        {
            if ((pondTimer -= dt) > 0f || Flat(water.position - player) > 90f) return;
            pondTimer = 5f; if (!AnimalBody.Has("fish")) return;
            var sp = AnimalSpecies.Get("fish");
            pond = new Group { species = "fish", sp = sp, origin = water.position, want = 7, seed = 11, sim = new HerdSim(11) { Radius = FishingManager.PondRadius - 0.5f, Pasture = true, HasFeed = false, HasWater = false, RestRadius = 3f } };
            for (int i = 0; i < pond.want; i++) AddMember(pond);
            foreach (var m in pond.members) { m.body.OnGround = false; m.t.SetParent(water, true); }
        }
        if (Flat(water.position - player) > 60f) return;
        pond.sim.Hour = 10f; pond.sim.Threats.Clear(); pond.sim.Threats.Add(new HerdThreat { pos = HerdSim.Flat(player - water.position), velocity = vel, size = 0.3f }); pond.sim.Step(dt);
        foreach (var m in pond.members)
        {
            Vector3 p = water.position + m.agent.pos; p.y = water.position.y + FishingManager.WaterTop - 0.125f * m.agent.scale;     // backs just under the surface
            m.t.SetPositionAndRotation(p, Quaternion.Euler(0f, m.agent.heading, 0f));
        }
    }

    /// <summary>In the Delta they stand where people see them: egrets and buffalo in the green berseem, the others on bare or cut fields.</summary>
    public static bool Likes(OpenWorld w, string id, Vector3 p)
    {
        int f = w.Shape.FieldAt(p.x, p.z, out _);
        return id == "egret" ? f == WorldShape.Berseem || f == WorldShape.Leafy : id == "buffalo" || id == "cow" ? f == WorldShape.Berseem || f == WorldShape.Fallow : id == "donkey" || id == "sheep" || id == "goat" ? f == WorldShape.Fallow || f == WorldShape.Berseem : true;
    }

    private void AddMember(Group g)
    {
        int i = g.members.Count, id = (g.seed + i * 131) & 0x7fff;
        var go = new GameObject("Wild " + g.species); go.transform.SetParent(transform, false);
        var body = AnimalBody.TryAttach(go, g.species, id);
        if (body == null) { Destroy(go); g.want = i; return; }
        float ang = i * 2.4f, rad = (g.sim.Radius > 0f ? g.sim.Radius : g.sim.Half.x) * 0.55f * Mathf.Sqrt((i + 0.5f) / Mathf.Max(1, g.want)); bool young = g.tame && i > 2 && i % 4 == 3;
        var a = g.sim.Add(g.sp, id, new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * rad, g.tame ? 0.15f : 0f, young ? 0.62f : 0.94f + 0.12f * Unit((uint)(id * 7919)));
        go.transform.localScale = Vector3.one * a.scale;
        var m = new Member { agent = a, body = body, t = go.transform, y = g.origin.y }; g.members.Add(m);
        Place(g, m, 0f, true);
    }

    private void Run(Group g, float dt, Vector3 player, Vector3 vel, bool vehicle)
    {
        float d = Flat(g.origin - player);
        if (d > 110f) { g.farOwed += dt; if (g.farOwed < 0.25f) return; dt = g.farOwed; g.farOwed = 0f; }     // far away: four steps a second
        var s = g.sim; s.Hour = Hour; s.Heat = Heat; var c = WorldClock.Instance; if (c != null) s.DaySeconds = c.secondsPerDay;
        s.Threats.Clear();
        if (d < 80f) { Quaternion back = Quaternion.Euler(0f, -g.yaw, 0f); Vector3 local = back * HerdSim.Flat(player - g.origin); s.Threats.Add(new HerdThreat { pos = local, velocity = back * vel, vehicle = vehicle, size = vehicle ? 2f : 0.3f }); }
        bool bird = g.sp.kind == AnimalKind.Bird && g.sp.id != "chicken";
        // wild ones do not wait to be shooed: they leave at their flight distance
        foreach (var m in g.members)
        {
            if (m.air >= 0f || g.tame || d > 80f) continue;
            float gap = Flat(m.t.position - player), scare = g.sp.flight * (vehicle ? 1.7f : PlayerLife.Crouching && !AnimalRide.Riding ? 0.45f : vel.magnitude > 4f ? 1.35f : 1f);
            if (gap > scare) continue;
            if (bird) { m.wait = m.wait > 0f ? m.wait : 0.05f + 0.5f * Unit((uint)(m.agent.id * 31)); }
            else if (m.agent.doing != AnimalDoing.Flee || m.agent.arrived) Bolt(g, m.agent, m.t.position - player);
        }
        for (float t = dt; t > 0f; t -= 0.1f) s.Step(Mathf.Min(t, 0.1f));
        g.groundTimer -= dt; bool ground = g.groundTimer <= 0f; if (ground) g.groundTimer = d < 60f ? 0.15f : 0.6f;
        foreach (var m in g.members)
        {
            if (m.wait > 0f && (m.wait -= dt) <= 0f) TakeOff(g, m, player);
            if (m.air >= 0f) FlyOn(g, m, dt); else Place(g, m, dt, ground);
        }
    }

    private static void Bolt(Group g, HerdAgent a, Vector3 away)
    {
        away.y = 0f; away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
        a.doing = AnimalDoing.Flee; a.target = a.pos + away * 14f; if (a.target.magnitude > g.sim.Radius) g.sim.Radius = Mathf.Min(70f, a.target.magnitude + 2f);   // open land: their ground moves with them
        a.timer = 2.2f; a.pace = g.sp.run / g.sp.walk * 0.85f; a.arrived = false; a.best = 1e9f; a.stuck = 0f;
    }

    private void Place(Group g, Member m, float dt, bool ground)
    {
        var a = m.agent; Vector3 p = g.origin + Quaternion.Euler(0f, g.yaw, 0f) * a.pos;
        if (ground) m.y = OpenWorld.Instance != null ? OpenWorld.Instance.GroundY(new Vector3(p.x, 0f, p.z)) : Build.GroundY(p);
        float y = dt <= 0f ? m.y : Mathf.Lerp(m.t.position.y, m.y, 1f - Mathf.Exp(-dt * 9f)); if (Mathf.Abs(y - m.y) > 1f) y = m.y;
        m.t.SetPositionAndRotation(new Vector3(p.x, y, p.z), Quaternion.Euler(0f, g.yaw + a.heading, 0f));
        m.body.Pose.Fly = 0f; m.body.Apply(a);
        if (g.sp.night && a.doing == AnimalDoing.Idle && a.arrived) m.body.Pose.Sit = (a.id & 1) == 0 ? 1f : 0f;     // foxes sit and listen, gerbils stand guard
        if (g.sp.id == "pigeon" && a.doing == AnimalDoing.Rest) m.body.Pose.Lie = 0.4f;
    }

    // ------------------------------------------------------------------ birds in the air
    private void TakeOff(Group g, Member m, Vector3 player)
    {
        Vector3 away = HerdSim.Flat(m.t.position - player); away = away.sqrMagnitude > 0.1f ? away.normalized : Vector3.forward;
        uint h = Hash(m.agent.id, g.seed, (int)(Time.time * 0.2f));
        if (!AnyFlying(g)) // the first one up picks the new ground, the others follow
        {
            var w = OpenWorld.Instance; Vector3 best = g.origin + away * 45f;
            for (int i = 0; i < 6; i++)
            {
                float ang = (Unit(Hash(i, (int)h, 5)) - 0.5f) * 110f; Vector3 q = g.origin + Quaternion.Euler(0f, ang, 0f) * away * (38f + 30f * Unit(Hash(i, (int)h, 6)));
                if (w == null || (w.FreeSpot(q, 4f) && (i > 3 || w.Shape == null || !w.Shape.Delta || Likes(w, g.sp.id, q)))) { best = q; break; }
            }
            next[g] = w != null ? w.OnGround(best) : Build.OnGround(best);
        }
        if (!next.TryGetValue(g, out Vector3 land)) land = g.origin + away * 45f;
        m.from = m.t.position; m.to = land + HerdSim.Flat(m.agent.pos) * 0.8f; m.to.y = OpenWorld.Instance != null ? OpenWorld.Instance.GroundY(m.to) : land.y;
        float dist = Flat(m.to - m.from); m.airTime = Mathf.Max(2.2f, dist / (g.sp.run * 0.75f)); m.air = 0f; m.agent.doing = AnimalDoing.Held;
    }
    private readonly Dictionary<Group, Vector3> next = new Dictionary<Group, Vector3>();
    private static bool AnyFlying(Group g) { foreach (var m in g.members) if (m.air >= 0f) return true; return false; }

    private void FlyOn(Group g, Member m, float dt)
    {
        m.air += dt / m.airTime; float t = Mathf.Clamp01(m.air), e = t * t * (3f - 2f * t), high = (g.sp.id == "egret" ? 7f : 9f) + 3f * Unit((uint)(m.agent.id * 77));
        Vector3 d = m.to - m.from, side = new Vector3(d.z, 0f, -d.x).normalized; float bend = Mathf.Sin(t * Mathf.PI) * (6f + 6f * Unit((uint)(m.agent.id * 13))) * ((g.seed & 1) == 0 ? 1f : -1f);
        Vector3 p = m.from + d * Mathf.Lerp(t, e, 0.7f) + side * bend; p.y = Mathf.Lerp(m.from.y, m.to.y, e) + Mathf.Sin(Mathf.Pow(t, 0.8f) * Mathf.PI) * high;
        Vector3 step = p - m.t.position; float flat = Flat(step);
        if (flat > 1e-3f) { float yaw = Mathf.Atan2(step.x, step.z) * Mathf.Rad2Deg, now = m.t.eulerAngles.y, turn = Mathf.DeltaAngle(now, yaw); m.t.rotation = Quaternion.Euler(0f, now + turn * (1f - Mathf.Exp(-dt * 6f)), 0f); m.body.Pose.Bank = Mathf.Clamp(turn * 1.5f, -40f, 40f); m.body.Pose.Climb = Mathf.Clamp(Mathf.Atan2(step.y, flat) * Mathf.Rad2Deg, -35f, 50f); }
        m.t.position = p; var q = m.body.Pose; q.Fly = t < 0.97f ? 1f : 0f; q.Graze = 0f; q.Lie = 0f;
        q.Flap = g.sp.id == "hoopoe" ? (Mathf.Sin(Time.time * 5f + m.agent.id) > -0.2f ? 1f : 0.15f) : t > 0.72f && t < 0.9f ? 0.1f : 1f;      // glide in, brake with beats
        if (m.air < 1f) return;
        m.air = -1f; m.y = m.to.y; Vector3 left = m.t.position - g.origin; m.agent.pos = HerdSim.Flat(left); m.agent.heading = m.t.eulerAngles.y; m.agent.doing = AnimalDoing.Idle; m.agent.arrived = true; m.agent.timer = 1.5f; m.agent.speed = 0f; q.Bank = q.Climb = 0f;
        if (!AnyFlying(g) && next.TryGetValue(g, out Vector3 land)) { Vector3 shift = HerdSim.Flat(g.origin - land); g.origin = land; foreach (var o in g.members) { o.agent.pos += shift; o.agent.target += shift; } next.Remove(g); }
        else g.sim.Radius = Mathf.Max(g.sim.Radius, m.agent.pos.magnitude + 3f);
    }

    private static float Flat(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);
    private void Free(Group g) { next.Remove(g); foreach (var m in g.members) if (m.t != null) Destroy(m.t.gameObject); g.members.Clear(); }
    public void Clear() { foreach (var g in groups.Values) Free(g); groups.Clear(); }
}
