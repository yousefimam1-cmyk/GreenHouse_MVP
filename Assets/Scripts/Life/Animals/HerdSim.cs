using System;
using System.Collections.Generic;
using UnityEngine;

public enum AnimalDoing { Idle, Walk, Graze, Eat, Drink, Rest, Sleep, Flee, MoveOff, Watch, Come, Follow, Held }

/// <summary>A place where one animal at a time eats or drinks (a stretch of trough, a gap at the hay).</summary>
public class HerdSpot { public Vector3 pos; public float heading, height; public bool water; public HerdAgent user; }

/// <summary>Something the animals mind: a person on foot or a vehicle.</summary>
public struct HerdThreat { public Vector3 pos, velocity; public bool vehicle, feedInHand; public float size; }

/// <summary>One animal in a herd: where it is, what it wants, what it does.</summary>
public class HerdAgent
{
    public int id; public AnimalSpecies sp;
    public float scale = 1f;
    /// <summary>0 shy stranger .. 1 comes when it sees you (petting and hand feeding raise it).</summary>
    public float trust;
    /// <summary>Character, fixed per animal: 0 timid .. 1 bold.</summary>
    public float bold = 0.5f;
    public Vector3 pos; public float heading, speed, turnRate;
    public AnimalDoing doing = AnimalDoing.Idle;
    public float timer, hunger, thirst, tired;
    public Vector3 target; public HerdSpot spot;
    public bool hasLook; public Vector3 look; public float alert;
    /// <summary>Hurry of the current walk (1 = walking pace).</summary>
    public float pace = 1f;
    public int giveUps;                    // targets dropped because the way was blocked (tests)
    internal float stuck, best, watch; internal Vector3 way; internal bool arrived;
    public bool Down => arrived && (doing == AnimalDoing.Rest || doing == AnimalDoing.Sleep);
    public bool Moving => speed > 0.03f;
    /// <summary>Half extent of the footprint towards a direction given relative to the heading (radians).</summary>
    public float Extent(float rel)
    {
        float c = Mathf.Cos(rel) / (sp.halfLength * scale), s = Mathf.Sin(rel) / (sp.halfWidth * scale);
        return 1f / Mathf.Sqrt(c * c + s * s);
    }
}

/// <summary>
/// A herd on its ground (a pen or a stretch of pasture), without any scene objects so whole days can be tested headlessly.
/// Local space: x / z in metres, y unused. Animals graze in little steps, eat and drink at free places, rest at noon, sleep
/// at night, watch people, move off from strangers, run from fast vehicles, come to those they trust, and keep out of each
/// other, the fence and the buildings (a final pass guarantees it, whatever the steering did). No allocations per step.
/// Cost: one decision now and then plus n * n / 2 distance checks per step; herds stay under 45.
/// </summary>
public class HerdSim
{
    public readonly List<HerdAgent> Agents = new List<HerdAgent>();
    public readonly List<HerdSpot> Spots = new List<HerdSpot>();
    /// <summary>Axis-aligned blocks nobody walks through: x0, z0, x1, z1.</summary>
    public readonly List<Vector4> Blocks = new List<Vector4>();
    public readonly List<HerdThreat> Threats = new List<HerdThreat>();
    /// <summary>Half sizes of a fenced rectangle, or a circle when Radius &gt; 0 (open pasture).</summary>
    public Vector2 Half = new Vector2(9f, 6f);
    public float Radius;
    /// <summary>Hour of the day, heat 0..1, length of a day in seconds.</summary>
    public float Hour = 10f, Heat, DaySeconds = 360f;
    public bool HasFeed = true, HasWater = true, Pasture;
    /// <summary>Shade or shelter where they lie at noon and at night (local).</summary>
    public Vector3 RestPlace; public float RestRadius = 4f;
    /// <summary>When set, the herd walks after this point (a shepherd, a player who called them).</summary>
    public Vector3? Leader;
    private readonly System.Random rnd;

    public HerdSim(int seed = 1) { rnd = new System.Random(seed); }
    private float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

    public HerdAgent Add(AnimalSpecies sp, int id, Vector3 pos, float trust = 0f, float scale = 1f)
    {
        var a = new HerdAgent { sp = sp, id = id, pos = Flat(pos), heading = R(0f, 360f), trust = trust, scale = scale, hunger = R(0f, 0.5f), thirst = R(0f, 0.5f), timer = R(0f, 3f) };
        a.bold = ((id * 2654435761u) >> 8 & 0xff) / 255f; a.target = a.way = a.pos;
        Agents.Add(a); Resolve(4);
        return a;
    }
    public void Remove(HerdAgent a) { if (a == null) return; Free(a); Agents.Remove(a); }

    public static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    private static float Heading(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
    private static Vector3 Dir(float h) { h *= Mathf.Deg2Rad; return new Vector3(Mathf.Sin(h), 0f, Mathf.Cos(h)); }
    private static float Wrap(float a) { a %= 360f; return a > 180f ? a - 360f : a < -180f ? a + 360f : a; }
    private void Free(HerdAgent a) { if (a.spot != null) { if (a.spot.user == a) a.spot.user = null; a.spot = null; } }

    public bool Night(AnimalSpecies sp) { bool dark = Hour >= 20.5f || Hour < 5.3f; return sp.night ? Hour > 8f && Hour < 17f : dark; }
    private float Margin(HerdAgent a) => Mathf.Max(a.sp.halfWidth * 1.25f, a.sp.halfLength * 0.72f) * a.scale;

    /// <summary>Is the point free for this animal (inside the ground, clear of the blocks)?</summary>
    public bool Clear(Vector3 p, float margin)
    {
        if (Radius > 0f) { if (p.x * p.x + p.z * p.z > (Radius - margin) * (Radius - margin)) return false; }
        else if (Mathf.Abs(p.x) > Half.x - margin || Mathf.Abs(p.z) > Half.y - margin) return false;
        foreach (var b in Blocks) if (p.x > b.x - margin && p.x < b.z + margin && p.z > b.y - margin && p.z < b.w + margin) return false;
        return true;
    }

    private Vector3 Keep(Vector3 p, float m)
    {
        if (Radius > 0f) { float d = p.magnitude; if (d > Radius - m) p = p * ((Radius - m) / d); }
        else { p.x = Mathf.Clamp(p.x, -Half.x + m, Half.x - m); p.z = Mathf.Clamp(p.z, -Half.y + m, Half.y - m); }
        for (int i = 0; i < Blocks.Count; i++)
        {
            var b = Blocks[i]; float x0 = b.x - m, z0 = b.y - m, x1 = b.z + m, z1 = b.w + m;
            if (p.x <= x0 || p.x >= x1 || p.z <= z0 || p.z >= z1) continue;
            // out through the nearest side that is still inside the fence
            float l = p.x - x0, r = x1 - p.x, d = p.z - z0, u = z1 - p.z, big = 1e6f;
            if (Radius <= 0f) { if (x0 < -Half.x + m) l += big; if (x1 > Half.x - m) r += big; if (z0 < -Half.y + m) d += big; if (z1 > Half.y - m) u += big; }
            float min = Mathf.Min(Mathf.Min(l, r), Mathf.Min(d, u));
            if (min == l) p.x = x0; else if (min == r) p.x = x1; else if (min == d) p.z = z0; else p.z = z1;
        }
        return p;
    }

    private Vector3 Place(HerdAgent a, Vector3 around, float radius)
    {
        float m = Margin(a); Vector3 best = a.pos; float score = -1e9f;
        for (int i = 0; i < 9; i++)
        {
            float ang = R(0f, 360f), d = radius * Mathf.Sqrt(R(0.02f, 1f)); Vector3 p = Keep(around + Dir(ang) * d, m);
            if (!Clear(p, m - 0.01f)) continue;
            float room = 3f;
            foreach (var o in Agents) if (o != a) room = Mathf.Min(room, ((o.Moving ? o.target : o.pos) - p).magnitude - o.sp.halfLength * o.scale - a.sp.halfLength * a.scale);
            float s = room * 2f - (p - around).magnitude * 0.25f - (p - a.pos).magnitude * 0.08f;
            if (s > score) { score = s; best = p; }
        }
        return best;
    }

    private void Do(HerdAgent a, AnimalDoing d, Vector3 to, float seconds, float pace = 1f)
    {
        if (a.spot != null && d != AnimalDoing.Eat && d != AnimalDoing.Drink) Free(a);
        a.doing = d; a.target = Keep(Flat(to), Margin(a)); a.timer = seconds; a.pace = pace; a.arrived = false; a.stuck = 0f; a.best = 1e9f; a.way = a.target;
    }

    private bool TakeSpot(HerdAgent a, bool water)
    {
        HerdSpot best = null; float bd = 1e9f;
        foreach (var s in Spots)
        {
            if (s.water != water || (s.user != null && s.user != a)) continue;
            float d = (s.pos - a.pos).magnitude; if (d < bd) { bd = d; best = s; }
        }
        if (best == null) return false;
        Free(a); best.user = a; a.spot = best;
        // stand back so the muzzle, not the chest, is over the trough
        Do(a, water ? AnimalDoing.Drink : AnimalDoing.Eat, best.pos - Dir(best.heading) * (a.sp.halfLength * a.scale * 0.92f), water ? R(6f, 11f) : R(12f, 24f));
        return true;
    }

    private void Decide(HerdAgent a)
    {
        var sp = a.sp;
        if (Leader.HasValue && sp.herd) { Vector3 to = Leader.Value - a.pos; if (to.magnitude > 3f + 0.35f * Agents.Count * sp.halfWidth) { Do(a, AnimalDoing.Follow, Leader.Value - to.normalized * 2.2f + Dir(R(0f, 360f)) * R(0f, 1.8f), 2.5f, to.magnitude > 9f ? 1.9f : 1.25f); return; } }
        if (Night(sp))
        {
            if (a.doing == AnimalDoing.Sleep) { a.timer = R(20f, 60f); return; }
            Do(a, AnimalDoing.Sleep, Place(a, RestPlace, RestRadius + Mathf.Sqrt(Agents.Count) * 0.4f), R(20f, 60f)); return;
        }
        if (HasWater && a.thirst > 0.62f && TakeSpot(a, true)) return;
        if (HasFeed && a.hunger > 0.55f && TakeSpot(a, false)) return;
        float r = R(0f, 1f), noon = Hour > 11.5f && Hour < 15.5f ? 0.25f + 0.35f * Heat : 0f, rest = 0.10f + noon + a.tired * 0.3f, graze = sp.grazer ? (Pasture ? 0.62f : 0.30f) : 0f;
        if (r < rest) Do(a, AnimalDoing.Rest, Place(a, noon > 0f ? RestPlace : a.pos, noon > 0f ? RestRadius : 2.5f), R(25f, 70f));
        else if (r < rest + graze) Do(a, AnimalDoing.Graze, Nibble(a), R(4f, 9f), 0.45f);
        else if (r < rest + graze + 0.22f) Do(a, AnimalDoing.Walk, Place(a, Middle(a), Radius > 0f ? Radius * 0.7f : Mathf.Max(Half.x, Half.y)), R(1f, 4f), R(0.8f, 1.1f));
        else { Do(a, AnimalDoing.Idle, a.pos, R(3f, 9f)); a.arrived = true; }
    }

    /// <summary>The next mouthful: a step or two ahead, drifting with the herd.</summary>
    private Vector3 Nibble(HerdAgent a)
    {
        float m = Margin(a); Vector3 mid = Middle(a); float step = a.sp.halfLength * a.scale * R(0.8f, 2.2f), pull = (mid - a.pos).magnitude > 6f ? 0.5f : 0f;
        for (int i = 0; i < 5; i++)
        {
            Vector3 d = Dir(a.heading + R(-50f, 50f) * (1f + i * 0.7f)); if (pull > 0f) d = (d + (mid - a.pos).normalized * pull).normalized;
            Vector3 p = a.pos + d * step; if (Clear(p, m)) return p;
        }
        return Place(a, a.pos, 3f);
    }

    private Vector3 Middle(HerdAgent a)
    {
        if (!Pasture || !a.sp.herd) return Vector3.zero;
        Vector3 c = Vector3.zero; int n = 0;
        foreach (var o in Agents) if (o.sp == a.sp) { c += o.pos; n++; }
        return n > 0 ? c / n * 0.8f : Vector3.zero;   // drifts back towards the middle of its ground
    }

    /// <summary>People and vehicles: watch, come, move off or bolt.</summary>
    private void Mind(HerdAgent a, float dt)
    {
        a.hasLook = false; float want = 0f;
        foreach (var t in Threats)
        {
            Vector3 d = Flat(a.pos - t.pos); float dist = Mathf.Max(0.01f, d.magnitude) - t.size, v = Flat(t.velocity).magnitude; Vector3 away = d / Mathf.Max(0.01f, d.magnitude);
            float closing = v > 0.1f ? Vector3.Dot(t.velocity / v, away) : 0f;
            float calm = 1f - 0.92f * a.trust, scare;
            if (t.vehicle) scare = v < 0.6f ? 0.4f : closing > 0.2f ? 2.5f + v * 0.9f : 1.6f;
            else scare = a.sp.shy * calm * (1.25f - 0.5f * a.bold) * (v > 4f ? 2f : 1f) * (t.feedInHand ? 0.3f : 1f);
            if (dist < scare)
            {
                bool bolt = t.vehicle || (v > 4f && a.trust < 0.7f);
                Vector3 side = new Vector3(away.z, 0f, -away.x); if (Vector3.Dot(side, a.pos) > 0f) side = -side;      // slip past along the fence instead of pressing into it
                Vector3 go = (away + (t.vehicle ? side * 0.8f : side * 0.35f)).normalized; float reach = bolt ? 6f + v * 0.5f : a.sp.halfLength + 1.6f;
                Vector3 p = Keep(a.pos + go * reach, Margin(a)); if ((p - a.pos).magnitude < reach * 0.35f) p = Keep(a.pos + side * reach - away * 0.5f, Margin(a));
                if (a.doing != AnimalDoing.Flee && a.doing != AnimalDoing.MoveOff || a.timer < 0.3f || a.arrived || (bolt && a.doing != AnimalDoing.Flee)) Do(a, bolt ? AnimalDoing.Flee : AnimalDoing.MoveOff, p, bolt ? 2.5f : 1.6f, bolt ? Mathf.Clamp(a.sp.run / a.sp.walk * (Radius > 0f ? 0.8f : 0.5f), 1.5f, 9f) : 1.5f);
                want = 1f; a.look = t.pos; a.hasLook = true;
                continue;
            }
            if (Night(a.sp) && a.doing == AnimalDoing.Sleep && a.arrived) continue;
            bool friend = a.trust > 0.55f || t.feedInHand && a.trust > 0.12f;
            if (!t.vehicle && friend && dist < (t.feedInHand ? 11f : 5.5f) && v < 1.2f && a.doing != AnimalDoing.Come && a.doing != AnimalDoing.Drink && a.doing != AnimalDoing.Flee && a.watch <= 0f && dist > a.sp.halfLength + 0.9f)
            { Do(a, AnimalDoing.Come, t.pos + away * (a.sp.halfLength * a.scale + 0.75f), t.feedInHand ? 14f : 7f, 1f); a.watch = R(14f, 40f); }
            float notice = Mathf.Max(4.5f, a.sp.shy * 2.4f) + (t.vehicle ? v * 1.2f : 0f);
            if (dist < notice && !a.Down) { a.look = t.pos; a.hasLook = true; want = Mathf.Max(want, (1f - dist / notice) * calm); }
        }
        a.watch = Mathf.Max(0f, a.watch - dt); a.alert += Mathf.Clamp(want - a.alert, -dt * 0.7f, dt * 3f);
        // a running neighbour is reason enough
        if (a.sp.herd && a.doing != AnimalDoing.Flee && Threats.Count > 0)
            foreach (var o in Agents) if (o.doing == AnimalDoing.Flee && o.sp == a.sp && !o.arrived && (o.pos - a.pos).sqrMagnitude < 12f) { Do(a, AnimalDoing.Flee, a.pos + (o.target - o.pos), 1.4f, o.pace * 0.85f); break; }
    }

    public void Step(float dt)
    {
        if (dt <= 0f) return;
        int n = Agents.Count;
        for (int i = 0; i < n; i++)
        {
            var a = Agents[i];
            float day = Mathf.Max(60f, DaySeconds);
            a.hunger = Mathf.Min(1f, a.hunger + dt / day * 2.2f); a.thirst = Mathf.Min(1f, a.thirst + dt / day * (1.8f + 1.6f * Heat)); a.tired = Mathf.Clamp01(a.tired + dt / day * (a.Down ? -5f : 1.4f));
            if (a.doing == AnimalDoing.Held) { a.speed = 0f; a.turnRate = 0f; continue; }
            Mind(a, dt);
            if (a.arrived || a.doing == AnimalDoing.Flee || a.doing == AnimalDoing.Follow || a.doing == AnimalDoing.Come) a.timer -= dt;
            if (a.arrived) switch (a.doing)
            {
                case AnimalDoing.Eat: a.hunger = Mathf.Max(0f, a.hunger - dt * 0.07f); if (!HasFeed) a.timer = 0f; break;
                case AnimalDoing.Drink: a.thirst = Mathf.Max(0f, a.thirst - dt * 0.13f); if (!HasWater) a.timer = 0f; break;
                case AnimalDoing.Graze: if (Pasture) a.hunger = Mathf.Max(0f, a.hunger - dt * 0.012f); break;
                case AnimalDoing.Sleep: if (!Night(a.sp)) a.timer = 0f; break;
            }
            if (Leader.HasValue && a.sp.herd && a.doing != AnimalDoing.Follow && a.doing != AnimalDoing.Flee && (Leader.Value - a.pos).magnitude > 5f + 0.35f * n * a.sp.halfWidth) a.timer = 0f;   // called: come along now
            if (a.timer <= 0f) Decide(a);
            else if (a.doing != AnimalDoing.Sleep && a.arrived && Night(a.sp) && a.doing != AnimalDoing.Watch) a.timer = Mathf.Min(a.timer, R(0.5f, 6f));
            Move(a, dt);
        }
        Resolve(3);
    }

    private void Move(HerdAgent a, float dt)
    {
        Vector3 to = a.target - a.pos; float dist = to.magnitude, near = 0.10f + 0.12f * a.sp.halfLength * a.scale, vmax = a.arrived ? 0f : a.sp.walk * a.pace * Mathf.Sqrt(Mathf.Max(0.3f, a.scale));
        float before = a.heading;
        if (!a.arrived && dist < near) { a.arrived = true; vmax = 0f; }
        Vector3 want = Vector3.zero;
        if (!a.arrived)
        {
            // way round a building: aim at the corner that makes the shortest detour
            a.way = Way(a.pos, a.target, Margin(a));
            want = (a.way - a.pos); want = want.magnitude > 1e-4f ? want.normalized : Dir(a.heading);
            // keep clear of others on the way: swing to the freer side
            foreach (var o in Agents)
            {
                if (o == a) continue;
                Vector3 d = o.pos - a.pos; float dd = d.magnitude, room = a.sp.halfLength * a.scale + o.sp.halfLength * o.scale + 0.35f;
                if (dd > room || dd < 1e-4f) continue;
                float ahead = Vector3.Dot(d / dd, want); if (ahead < -0.2f) continue;
                Vector3 side = new Vector3(want.z, 0f, -want.x); if (Vector3.Dot(side, d) > 0f || (Mathf.Abs(Vector3.Dot(side, d)) < 0.02f && a.id < o.id)) side = -side;
                float k = (1f - dd / room); want = want + side * k * (1.1f + ahead) - d / dd * k * 0.5f;
            }
            want = want.magnitude > 1e-4f ? want.normalized : Dir(a.heading);
            // nobody pushes forever: no progress for a while = change of mind
            if (dist < a.best - 0.05f) { a.best = dist; a.stuck = 0f; } else a.stuck += dt;
            if (a.stuck > 4f + a.sp.halfLength * 2f) { a.giveUps++; a.stuck = 0f; Free(a); if (a.doing == AnimalDoing.Sleep || a.doing == AnimalDoing.Rest) { a.arrived = true; a.target = a.pos; } else Do(a, AnimalDoing.Idle, a.pos, R(1f, 3f)); }
        }
        else if (a.spot != null) want = Dir(a.spot.heading);
        else if (a.hasLook && a.doing == AnimalDoing.Come) want = Flat(a.look - a.pos).normalized;
        if (want.sqrMagnitude > 0.01f && !(a.Down))
        {
            float err = Wrap(Heading(want) - a.heading), rate = a.sp.turn * (a.arrived ? 0.6f : 1f + 0.5f * Mathf.Clamp01(a.pace - 1f)), step = Mathf.Clamp(err, -rate * dt, rate * dt);
            a.heading = Wrap(a.heading + step);
            float left = Mathf.Abs(err); if (!a.arrived) vmax *= left > 100f ? 0.12f : left > 45f ? 0.45f : 1f;
            if (a.arrived && left > 12f) vmax = 0f;
        }
        if (!a.arrived) vmax = Mathf.Min(vmax, 0.12f + dist * (a.doing == AnimalDoing.Flee ? 4f : 1.6f));
        float acc = a.doing == AnimalDoing.Flee ? 9f : 2.2f; a.speed += Mathf.Clamp(vmax - a.speed, -acc * 1.6f * dt, acc * dt); if (a.arrived && a.speed < 0.03f) a.speed = 0f;
        a.turnRate = Wrap(a.heading - before) / dt;
        a.pos += Dir(a.heading) * a.speed * dt;
    }

    private Vector3 Way(Vector3 from, Vector3 to, float m)
    {
        for (int i = 0; i < Blocks.Count; i++)
        {
            var b = Blocks[i]; float x0 = b.x - m, z0 = b.y - m, x1 = b.z + m, z1 = b.w + m;
            if (!Crosses(from, to, x0 + 0.02f, z0 + 0.02f, x1 - 0.02f, z1 - 0.02f)) continue;
            Vector3 best = to; float bd = 1e9f; const float pad = 0.12f;
            for (int c = 0; c < 4; c++)
            {
                var q = new Vector3((c & 1) == 0 ? x0 - pad : x1 + pad, 0f, (c & 2) == 0 ? z0 - pad : z1 + pad);
                if (!Clear(q, m * 0.98f) || (q - from).magnitude < 0.25f || Crosses(from, q, x0 + 0.05f, z0 + 0.05f, x1 - 0.05f, z1 - 0.05f)) continue;
                float d = (q - from).magnitude + (to - q).magnitude + (Crosses(q, to, x0 + 0.05f, z0 + 0.05f, x1 - 0.05f, z1 - 0.05f) ? 3f : 0f);
                if (d < bd) { bd = d; best = q; }
            }
            return best;
        }
        return to;
    }

    private static bool Crosses(Vector3 a, Vector3 b, float x0, float z0, float x1, float z1)
    {
        float t0 = 0f, t1 = 1f, dx = b.x - a.x, dz = b.z - a.z;
        for (int i = 0; i < 4; i++)
        {
            float p = i == 0 ? -dx : i == 1 ? dx : i == 2 ? -dz : dz, q = i == 0 ? a.x - x0 : i == 1 ? x1 - a.x : i == 2 ? a.z - z0 : z1 - a.z;
            if (Mathf.Abs(p) < 1e-7f) { if (q < 0f) return false; continue; }
            float r = q / p; if (p < 0f) { if (r > t1) return false; if (r > t0) t0 = r; } else { if (r < t0) return false; if (r < t1) t1 = r; }
        }
        return t0 < t1;
    }

    /// <summary>How far two animals are apart, footprint to footprint (negative: overlapping).</summary>
    public static float Gap(HerdAgent a, HerdAgent b)
    {
        Vector3 d = b.pos - a.pos; float dist = d.magnitude; if (dist < 1e-4f) return -1f;
        float h = Mathf.Atan2(d.x, d.z);
        return dist - a.Extent(h - a.heading * Mathf.Deg2Rad) - b.Extent(h - b.heading * Mathf.Deg2Rad);
    }

    /// <summary>Last word of every step: nobody stands in somebody else, in a building or beyond the fence.</summary>
    public void Resolve(int passes)
    {
        int n = Agents.Count;
        for (int it = 0; it < passes; it++)
        {
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                {
                    var a = Agents[i]; var b = Agents[j]; float reach = a.sp.halfLength * a.scale + b.sp.halfLength * b.scale;
                    float dx = b.pos.x - a.pos.x, dz = b.pos.z - a.pos.z; if (dx > reach || dx < -reach || dz > reach || dz < -reach) continue;
                    float gap = Gap(a, b); if (gap >= 0f) continue;
                    Vector3 d = b.pos - a.pos; d = d.sqrMagnitude > 1e-6f ? d.normalized : Dir(i * 77f);
                    float wa = Weight(a), wb = Weight(b), s = wa + wb; if (s <= 0f) continue;
                    gap = Mathf.Max(gap, -0.25f * reach);
                    a.pos += d * (gap * wa / s); b.pos -= d * (gap * wb / s);
                }
            for (int i = 0; i < n; i++) if (Agents[i].doing != AnimalDoing.Held) Agents[i].pos = Keep(Agents[i].pos, Margin(Agents[i]));
        }
    }
    private static float Weight(HerdAgent a) => a.doing == AnimalDoing.Held ? 0f : (a.Down ? 0.12f : a.arrived ? 0.5f : 1f) / Mathf.Max(0.02f, a.sp.halfWidth * a.scale);
}
