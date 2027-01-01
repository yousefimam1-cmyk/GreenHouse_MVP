using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Traffic on the open world's roads, as plain logic (no GameObjects; WorldTraffic shows it, tests run it for days):
/// right-hand lanes on the road graph of WorldLayout, cars that keep their distance, brake for whatever is in front of
/// them (another car, the player, a player's vehicle, people), slow down for bends and junctions, and pass a junction one
/// at a time - only when there is room behind it, so nobody is ever left standing on one and no two cars overlap.
/// Cars turn round at a dead end (a place's gate, the edge of the map). They exist only near the player and never appear
/// or vanish close by. A slow or standing vehicle in front (the player's tractor, a tanker) is overtaken: only where the other
/// lane is free far enough and no junction comes, with a short horn; oncoming cars brake for whoever is still out there.
/// </summary>
public class TrafficSim
{
    public class Car
    {
        public int id, road, from, model; public bool forward;      // forward = from the road's node a to b
        public float s, speed, cruise, length = 4.6f;
        public Vector3 pos; public float yaw; public bool braking, honk; public int indicator;
        public float saved, moved;                                  // seconds since its last step / of that step
        public float stuck, cutTime;                                // seconds standing still for no reason / reaction time to being cut up
        internal int holds = -1, tail = -1, nextRoad = -1; internal bool turning, honked; internal float t, turnLen, shiftWas; internal Vector3 p0, p1, p2, p3; internal bool nextForward;
        public bool Turning => turning;
        /// <summary>Seconds held up by somebody or something that is not traffic; metres steered out of the lane to get round it (+ = left).</summary>
        /// <summary>Seconds left standing for somebody who walked up; waited: it has done that once.</summary>
        public float hold; public bool waited;
        public float blocked, dodge; internal bool byThing; internal float dodgeTo, dodgeUntil, side; internal Vector3 shown;
        /// <summary>0 = in its lane, 1 = fully in the other one (overtaking).</summary>
        public float shift;
        public bool Overtaking => pass != null; internal Pass pass; internal float wait;
    }

    /// <summary>What a car overtakes: another car, or a mover (the player's vehicle).</summary>
    internal class Pass { public Car car; public int mover = -1; public float time; }
    /// <summary>Vehicles on the road that are not traffic: middle, direction, speed along it (m/s), length, radius to the side.</summary>
    public struct Mover { public Vector3 p, dir; public float speed, length, r; }
    public readonly List<Mover> Movers = new List<Mover>();
    public int Overtakes { get; private set; }

    private class Lane { public List<Vector3> pts; public float[] at; public float length, limit, trimA, trimB, off; public WorldRoad road; }

    private readonly WorldLayout layout;
    private readonly Lane[] lanes;                       // two per road: 2r = a -> b, 2r + 1 = b -> a
    private readonly Dictionary<int, int> holder = new Dictionary<int, int>();   // junction node -> car id in it
    private readonly System.Random rnd;
    public readonly List<Car> Cars = new List<Car>();
    public int Spawned { get; private set; }
    public int Honks { get; private set; }
    public int DespawnedNear { get; private set; }
    private int nextId = 1;

    public const float SpawnMin = 170f, SpawnMax = 430f, DropAt = 520f, NeverWithin = 60f;

    /// <summary>Things in the way that are not traffic: position, radius (the player, vehicles, people on the road).</summary>
    public readonly List<(Vector3 p, float r)> Obstacles = new List<(Vector3, float)>();

    public TrafficSim(WorldLayout layout, int seed)
    {
        this.layout = layout; rnd = new System.Random(seed);
        lanes = new Lane[layout.Roads.Count * 2];
        for (int r = 0; r < layout.Roads.Count; r++)
        {
            var road = layout.Roads[r];
            if (road.inCore || road.ferry || road.name == "farmroad" || road.path.Count < 3) continue;   // the farm's own road is private
            for (int k = 0; k < 2; k++) lanes[r * 2 + k] = MakeLane(road, k == 0);
        }
    }

    private Lane MakeLane(WorldRoad road, bool forward)
    {
        var src = road.path; int n = src.Count; float off = Mathf.Max(1.15f, road.width * 0.25f);   // on a narrow track both keep to the edge
        var pts = new List<Vector3>(n);
        for (int i = 0; i < n; i++)
        {
            int k = forward ? i : n - 1 - i, a = forward ? Mathf.Max(0, k - 1) : Mathf.Min(n - 1, k + 1), b = forward ? Mathf.Min(n - 1, k + 1) : Mathf.Max(0, k - 1);
            Vector3 d = src[b] - src[a]; d.y = 0f; d = d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.forward;
            pts.Add(src[k] + Vector3.Cross(Vector3.up, d) * off);
        }
        var l = new Lane { pts = pts, at = new float[n], road = road, off = off, limit = road.highway ? 19f : road.asphalt ? (road.width >= WorldLayout.HighwayWidth ? 18f : 14f) : 8.5f };
        for (int i = 1; i < n; i++) l.at[i] = l.at[i - 1] + (pts[i] - pts[i - 1]).magnitude;
        l.length = l.at[n - 1];
        float trim = Mathf.Min(l.length * 0.3f, 13f); l.trimA = trim; l.trimB = trim;
        return l;
    }

    private Lane LaneOf(Car c) => lanes[c.road * 2 + (c.forward ? 0 : 1)];
    private int EndNode(int road, bool forward) => forward ? layout.Roads[road].b : layout.Roads[road].a;
    private int StartNode(int road, bool forward) => forward ? layout.Roads[road].a : layout.Roads[road].b;

    private static Vector3 At(Lane l, float s, out Vector3 dir)
    {
        int lo = 0, hi = l.at.Length - 1;
        while (hi - lo > 1) { int m = (lo + hi) >> 1; if (l.at[m] <= s) lo = m; else hi = m; }
        float t = Mathf.Clamp01((s - l.at[lo]) / Mathf.Max(1e-4f, l.at[hi] - l.at[lo]));
        dir = l.pts[hi] - l.pts[lo]; dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward;
        return Vector3.LerpUnclamped(l.pts[lo], l.pts[hi], t);
    }

    /// <summary>How many cars belong on the roads around the player at an hour (0..1 of the maximum).</summary>
    public static float Density(float hour)
    {
        float h = Mathf.Repeat(hour, 24f);
        if (h < 5f) return 0.12f; if (h < 7f) return Mathf.Lerp(0.12f, 1f, (h - 5f) / 2f); if (h < 9f) return 1f; if (h < 12f) return 0.8f;
        if (h < 15f) return 0.62f; if (h < 19f) return 1f; if (h < 23f) return Mathf.Lerp(1f, 0.3f, (h - 19f) / 4f); return Mathf.Lerp(0.3f, 0.12f, h - 23f);
    }

    // ------------------------------------------------------------------ population

    /// <summary>Bring the number of cars around p toward want (call a few times a second).</summary>
    public void Populate(Vector3 p, int want)
    {
        for (int i = Cars.Count - 1; i >= 0; i--)
        {
            float d = Dist(Cars[i].pos, p);
            bool surplus = Cars.Count > want && d > SpawnMin + 60f;
            if (d > DropAt || surplus) Remove(i, d);
        }
        for (int tries = 0; Cars.Count < want && tries < 40; tries++) TrySpawn(p);
    }

    /// <summary>One car leaves the traffic (somebody borrowed it).</summary>
    public void Remove(Car c) { int i = Cars.IndexOf(c); if (i >= 0) Remove(i, float.MaxValue); }
    private void Remove(int i, float d) { var c = Cars[i]; if (d < NeverWithin) DespawnedNear++; Free(c, c.holds); Free(c, c.tail); Cars.RemoveAt(i); }
    private void Free(Car c, int node) { if (node >= 0 && holder.TryGetValue(node, out int who) && who == c.id) holder.Remove(node); }
    public void Clear() { Cars.Clear(); holder.Clear(); }

    private bool TrySpawn(Vector3 p)
    {
        int k = rnd.Next(lanes.Length); var l = lanes[k];
        if (l == null || l.length < 40f || (!l.road.asphalt && rnd.Next(3) != 0)) return false;
        float s = l.trimA + (float)rnd.NextDouble() * (l.length - l.trimA - l.trimB);
        Vector3 at = At(l, s, out var dir); float d = Dist(at, p);
        if (d < SpawnMin || d > SpawnMax) return false;
        if (Vector3.Dot(dir, p - at) < 0f && rnd.Next(8) != 0) return false;     // mostly cars on their way past the player
        foreach (var o in Cars) if (Dist(o.pos, at) < 22f) return false;
        var c = new Car { id = nextId++, road = k / 2, forward = k % 2 == 0, s = s, model = rnd.Next(1 << 20), cruise = l.limit * (0.82f + 0.3f * (float)rnd.NextDouble()) };
        c.speed = Mathf.Min(c.cruise, l.limit) * 0.8f; c.pos = at; c.yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        Cars.Add(c); Spawned++;
        return true;
    }

    // ------------------------------------------------------------------ driving

    public void Step(float dt)
    {
        for (int i = 0; i < Cars.Count; i++) { Cars[i].moved = dt; Drive(Cars[i], dt); }
    }

    private int turn;
    /// <summary>The same for a player who stands at eye: cars more than 120 m away drive in every 3rd step, beyond 260 m in every
    /// 6th (for the time that has passed), one after another. Car.moved = seconds it drove just now, 0 = its turn is still to come.</summary>
    public void Step(float dt, Vector3 eye)
    {
        turn++;
        for (int i = 0; i < Cars.Count; i++)
        {
            var c = Cars[i]; float x = c.pos.x - eye.x, z = c.pos.z - eye.z, d = x * x + z * z; int every = d < 120f * 120f ? 1 : d < 260f * 260f ? 3 : 6;
            c.saved += dt;
            if (every > 1 && (turn + c.id) % every != 0) { c.moved = 0f; continue; }
            c.moved = Mathf.Min(c.saved, 0.25f); c.saved = 0f; Drive(c, c.moved);
        }
    }

    private void Drive(Car c, float dt)
    {
        var l = LaneOf(c);
        c.honk = false;
        c.byThing = false;
        Overtake(c, l, dt);
        float limit = Mathf.Min(c.cruise, l.limit), gap = Ahead(c, l, out bool cut), stop = float.MaxValue;
        if (c.pass != null) limit = l.limit * 1.1f;
        if (!c.turning)
        {
            float left = l.length - l.trimB - c.s;      // metres to where the junction begins
            float brakeFrom = c.speed * c.speed / (2f * 3f) + 8f;
            if (left < Mathf.Max(brakeFrom, 25f))
            {
                if (c.nextRoad < 0) Choose(c);
                limit = Mathf.Min(limit, Mathf.Sqrt(TurnSpeed(c, l) * TurnSpeed(c, l) + 2f * 2.6f * Mathf.Max(0f, left)));
                if (c.holds < 0 && !Enter(c)) stop = left - 0.6f;       // not our turn: stop at the line
            }
            // bends
            At(l, c.s, out var d0); At(l, Mathf.Min(l.length, c.s + 14f + c.speed), out var d1);
            float bend = Vector3.Angle(d0, d1); if (bend > 6f) limit = Mathf.Min(limit, Mathf.Lerp(l.limit, 5f, Mathf.Clamp01(bend / 70f)));
        }
        else limit = Mathf.Min(limit, TurnSpeed(c, l));
        float room = Mathf.Min(gap, stop);
        float want = room > 900f ? limit : Mathf.Min(limit, Mathf.Sqrt(2f * 3.4f * Mathf.Max(0f, room - 0.4f)));
        if (room < 0.8f) want = 0f;
        if (c.dodge != 0f || c.dodgeTo != 0f) want = Mathf.Min(want, 3f);
        float rate = want < c.speed ? (cut || c.speed * c.speed / (2f * Mathf.Max(0.3f, room)) > 3.6f ? 11f : 4.2f) : 2.4f;
        float before = c.speed;
        if (c.hold > 0f) { c.hold -= dt; want = 0f; rate = Mathf.Max(rate, 5f); }
        c.speed = Mathf.MoveTowards(c.speed, want, rate * dt);
        c.braking = c.speed < before - 1e-4f || (want <= 0f && c.speed < 0.1f);
        if (cut) { c.cutTime += dt; if (!c.honked) { c.honked = true; c.honk = true; Honks++; } } else { c.cutTime = 0f; if (gap > 14f) c.honked = false; }
        c.stuck = c.speed < 0.05f && gap > 6f && c.hold <= 0f ? c.stuck + dt : 0f;
        float move = c.speed * dt;
        // never into what is in front, whatever the frame time
        if (gap < 900f) move = Mathf.Min(move, Mathf.Max(0f, gap - 0.3f));
        Blocked(c, l, move, dt);
        if (c.turning)
        {
            c.t += move / Mathf.Max(0.5f, c.turnLen);
            if (c.t >= 1f) { c.turning = false; c.road = c.nextRoad; c.forward = c.nextForward; c.nextRoad = -1; c.indicator = 0; c.tail = c.holds; c.holds = -1; var n = LaneOf(c); c.s = n.trimA + (c.t - 1f) * c.turnLen; c.pos = At(n, c.s, out var d); Face(c, d, dt); return; }
            c.pos = Bezier(c.p0, c.p1, c.p2, c.p3, c.t); Vector3 e = Bezier(c.p0, c.p1, c.p2, c.p3, Mathf.Min(1f, c.t + 0.03f)) - c.pos; if (e.sqrMagnitude > 1e-6f) Face(c, e, dt);
            if (c.dodge != 0f) c.pos += Vector3.Cross(e.normalized, Vector3.up) * c.dodge;
            return;
        }
        if (stop < 900f) move = Mathf.Min(move, Mathf.Max(0f, stop));
        c.s += move;
        if (c.tail >= 0 && c.tail != c.holds && c.s > l.trimA + Mathf.Min(c.length + 1.5f, (l.length - l.trimA - l.trimB) * 0.8f)) { Free(c, c.tail); c.tail = -1; }   // clear of the junction behind
        if (c.nextRoad >= 0 && c.holds >= 0 && c.s >= l.length - l.trimB) { Turn(c, l); return; }
        c.pos = At(l, Mathf.Min(c.s, l.length), out var dir);
        if (c.shift > 0f)
        {   // out over the middle line and back in, the nose follows the way it moves
            Vector3 left = Vector3.Cross(dir, Vector3.up); float k = Smooth(c.shift), was = Smooth(c.shiftWas); c.pos += left * (l.off * 2f * k);
            if (move > 1e-4f) dir += left * Mathf.Clamp(l.off * 2f * (k - was) / move, -0.35f, 0.35f);
        }
        if (c.dodge != 0f) c.pos += Vector3.Cross(new Vector3(dir.x, 0f, dir.z).normalized, Vector3.up) * c.dodge;
        Face(c, dir, dt);
    }

    public const float HonkAfter = 1.5f, HonkAgain = 6f, GoRoundAfter = 8f, Round = 3.4f;
    // Held up by a person or a parked vehicle: horn, then round it at walking pace. Nothing holds a road for ever.
    private void Blocked(Car c, Lane l, float move, float dt)
    {
        bool held = c.byThing && c.speed < 0.3f;
        float was = c.blocked;
        if (held) c.blocked += dt; else if (c.speed > 1f && c.dodgeTo == 0f) c.blocked = 0f;
        if (held && (was < HonkAfter && c.blocked >= HonkAfter || Mathf.FloorToInt((was - HonkAfter) / HonkAgain) < Mathf.FloorToInt((c.blocked - HonkAfter) / HonkAgain) && c.blocked > HonkAfter + 1f)) { c.honk = true; Honks++; }
        if (held && c.blocked > GoRoundAfter && c.dodgeTo == 0f && c.shift <= 0f && (c.turning || HeadOn(c, l) > 25f))
        { c.dodgeTo = c.side >= 0f ? Round : -Round; c.dodgeUntil = 14f + c.length; }
        if (c.dodgeTo != 0f) { c.dodgeUntil -= move; if (c.dodgeUntil <= 0f) { c.dodgeTo = 0f; c.blocked = 0f; } else if (held && c.blocked > GoRoundAfter + 10f) { c.dodgeTo = -c.dodgeTo; c.blocked = GoRoundAfter; } }   // that side is no good: try the other
        c.dodge = Mathf.MoveTowards(c.dodge, c.dodgeTo, (c.dodgeTo == 0f ? 0.5f * c.speed : 1.4f) * dt);
    }
    private static float Smooth(float x) => x * x * (3f - 2f * x);

    // ------------------------------------------------------------------ overtaking

    private const float ShiftSeconds = 1.7f;

    private void Overtake(Car c, Lane l, float dt)
    {
        c.shiftWas = c.shift;
        if (c.turning) { c.pass = null; c.shift = 0f; return; }
        if (c.pass == null)
        {
            c.shift = Mathf.MoveTowards(c.shift, 0f, dt / ShiftSeconds);
            if (c.shift <= 0f && Slow(c, l, out var p, out float at, out float v, out float len)) { c.wait += dt; if (c.wait > 1.2f && Room(c, l, at, v, len)) { c.pass = p; c.wait = 0f; c.honk = true; Honks++; Overtakes++; } }
            else c.wait = 0f;
            return;
        }
        c.pass.time += dt;
        // pulled out only as fast as it rolls: nobody slides sideways
        c.shift = Mathf.MoveTowards(c.shift, 1f, dt / ShiftSeconds * Mathf.Clamp01(c.speed / 2.5f));
        float s, half;
        if (c.pass.car != null) { s = Cars.Contains(c.pass.car) && c.pass.car.road == c.road && c.pass.car.forward == c.forward && !c.pass.car.turning ? c.pass.car.s : -1000f; half = c.pass.car.length * 0.5f; }
        else if (c.pass.mover < Movers.Count) { var m = Movers[c.pass.mover]; s = c.s + Along(c, l, m.p, out float side); half = m.length * 0.5f; if (Mathf.Abs(side) > l.off * 5f) s = -1000f; }
        else { s = -1000f; half = 0f; }
        float past = c.s - s - half - c.length * 0.5f;
        if (past > 5f && Free(c, l, c.s - c.length * 0.5f - 3f, c.s + c.length * 0.5f + 5f)) c.pass = null;   // by, and the own lane is empty: back in
        else if (past < -(half * 2f + c.length + 3f) && (HeadOn(c, l) < 45f || l.length - l.trimB - c.s < 30f)) c.pass = null;   // still behind it: rather not
    }

    /// <summary>Metres along the lane from the car to p (and to the side, right = +).</summary>
    private static float Along(Car c, Lane l, Vector3 p, out float side)
    {
        At(l, c.s, out var dir); Vector3 d = p - At(l, c.s, out _); d.y = 0f; dir.y = 0f; dir = dir.normalized;
        side = Vector3.Dot(d, Vector3.Cross(Vector3.up, dir)); return Vector3.Dot(d, dir);
    }

    /// <summary>Something slow in front in our lane that is worth passing.</summary>
    private bool Slow(Car c, Lane l, out Pass pass, out float at, out float v, out float len)
    {
        pass = null; at = v = len = 0f; float best = 14f + c.speed * 1.6f, slow = Mathf.Min(c.cruise, l.limit) * 0.62f;
        if (l.off < 1.3f) return false;                                         // on a narrow track nobody passes
        foreach (var o in Cars)
        {
            if (o == c || o.turning || o.road != c.road || o.forward != c.forward) continue;
            float d = o.s - c.s;
            if (d > -30f && d < 60f && (o.pass != null || o.shift > 0f)) return false;   // one at a time
            if (d <= 0f || d - (o.length + c.length) * 0.5f > best) continue;
            best = d - (o.length + c.length) * 0.5f; pass = null;
            if (o.speed < slow && Mathf.Min(o.cruise, l.limit) < slow) { pass = new Pass { car = o }; at = o.s; v = o.speed; len = o.length; }   // slow by itself, not queueing
        }
        for (int i = 0; i < Movers.Count; i++)
        {
            var m = Movers[i]; float d = Along(c, l, m.p, out float side);
            if (d <= 0f || Mathf.Abs(m.p.y - c.pos.y) > 4f || Mathf.Abs(side) > 1.15f + m.r || d - (m.length + c.length) * 0.5f > best) continue;
            At(l, c.s, out var dir); float mv = m.speed * Vector3.Dot(m.dir, dir);
            best = d - (m.length + c.length) * 0.5f; pass = null;
            if (mv > -0.5f && mv < slow) { pass = new Pass { mover = i }; at = c.s + d; v = Mathf.Max(0f, mv); len = m.length; }
        }
        return pass != null;
    }

    /// <summary>Is there road enough? The other lane stays empty until we are back in ours, and no junction or bend comes before that.</summary>
    private bool Room(Car c, Lane l, float at, float v, float len)
    {
        float fast = l.limit * 1.1f, mean = Mathf.Max(3f, (c.speed + fast) * 0.5f);
        float way = at - c.s + (len + c.length) * 0.5f + 8f, seconds = way / Mathf.Max(1.5f, mean - v) + ShiftSeconds, dist = mean * seconds + 8f;
        if (c.s < l.trimA + 6f || c.s + dist > l.length - l.trimB - 28f) return false;
        At(l, c.s, out var d0);
        for (float s = 15f; s <= dist; s += 15f) { At(l, c.s + s, out var d1); if (Vector3.Angle(d0, d1) > 22f) return false; }
        if (HeadOn(c, l) < dist + seconds * l.limit + 15f) return false;
        if (!Free(c, l, at + len * 0.5f + 2f, c.s + dist + 6f)) return false;   // a place to come back to
        // people, animals or a closed crossing on either lane
        foreach (var o in Obstacles)
        {
            if (OfMover(o.p)) continue;
            float d = Along(c, l, o.p, out float side);
            if (d > 0f && d < dist && side < 3f && side > -l.off * 4f - 1f && Mathf.Abs(o.p.y - c.pos.y) < 4f) return false;
        }
        return true;
    }

    private bool OfMover(Vector3 p) { foreach (var m in Movers) { Vector3 d = p - m.p; d.y = 0f; if (d.sqrMagnitude < (m.length * 0.5f + 0.6f) * (m.length * 0.5f + 0.6f)) return true; } return false; }

    /// <summary>No car or mover in our own lane between two marks (whoever we are passing counts too).</summary>
    private bool Free(Car c, Lane l, float from, float to)
    {
        foreach (var o in Cars) if (o != c && !o.turning && o.road == c.road && o.forward == c.forward && o.shift < 0.6f && o.s + o.length * 0.5f > from && o.s - o.length * 0.5f < to) return false;
        foreach (var m in Movers) { float d = c.s + Along(c, l, m.p, out float side); if (Mathf.Abs(side) < 1.2f + m.r && d + m.length * 0.5f > from && d - m.length * 0.5f < to) return false; }
        return true;
    }

    /// <summary>Metres to the nearest car that comes towards us on this road (also one about to turn into it).</summary>
    private float HeadOn(Car c, Lane l)
    {
        float best = float.MaxValue; float scale = l.length / Mathf.Max(1f, lanes[c.road * 2 + (c.forward ? 1 : 0)].length);
        foreach (var o in Cars)
        {
            if (o == c) continue;
            float s = -1f;
            if (!o.turning && o.road == c.road && o.forward != c.forward) s = l.length - o.s * scale;
            else if ((o.turning || o.holds >= 0) && o.nextRoad == c.road && o.nextForward != c.forward) s = l.length - l.trimB;
            if (s > c.s) best = Mathf.Min(best, s - c.s - (o.length + c.length) * 0.5f);
        }
        return best;
    }

    private static void Face(Car c, Vector3 d, float dt) => c.yaw = Mathf.MoveTowardsAngle(c.yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 160f * dt + 0.01f);

    private float TurnSpeed(Car c, Lane l)
    {
        if (c.nextRoad < 0) return 6f;
        if (c.nextRoad == c.road) return 2.6f;                                  // turning round
        At(l, l.length - l.trimB, out var a); var n = lanes[c.nextRoad * 2 + (c.nextForward ? 0 : 1)]; At(n, n.trimA, out var b);
        return Mathf.Lerp(13f, 4.2f, Mathf.Clamp01(Vector3.Angle(a, b) / 70f));
    }

    // Which way at the next junction: mostly straight on, sometimes a turn, never back unless there is no other way.
    private void Choose(Car c)
    {
        int node = EndNode(c.road, c.forward); var l = LaneOf(c); At(l, l.length, out var inDir);
        float total = 0f; int pick = -1; bool fw = true;
        foreach (int r in layout.Nodes[node].roads)
        {
            if (r == c.road || lanes[r * 2] == null) continue;
            bool f = layout.Roads[r].a == node; var n = lanes[r * 2 + (f ? 0 : 1)]; At(n, 0f, out var d);
            float w = 0.25f + Mathf.Max(0f, Vector3.Dot(inDir, d)) * 1.6f; if (!n.road.asphalt) w *= 0.35f; if (n.length < 60f) w *= 0.4f;
            total += w; if (rnd.NextDouble() * total < w) { pick = r; fw = f; }
        }
        if (pick < 0) { c.nextRoad = c.road; c.nextForward = !c.forward; c.indicator = -1; return; }
        c.nextRoad = pick; c.nextForward = fw;
        At(lanes[pick * 2 + (fw ? 0 : 1)], lanes[pick * 2 + (fw ? 0 : 1)].trimA, out var o); float side = Vector3.SignedAngle(inDir, o, Vector3.up);
        c.indicator = side > 25f ? 1 : side < -25f ? -1 : 0;
    }

    // Take the junction if it is free, there is room on the road behind it, and nothing else stands in it.
    private bool Enter(Car c)
    {
        int node = EndNode(c.road, c.forward);
        if (holder.TryGetValue(node, out int who) && who != c.id)
        {   // a car behind us in our own lane has it (we came onto the road in front of it): it could never go, so it gives way
            var h = Cars.Find(o => o.id == who);
            if (h != null && (h.turning || h.road != c.road || h.forward != c.forward || h.s >= c.s)) return false;
            if (h != null) h.holds = -1;
        }
        var n = lanes[c.nextRoad * 2 + (c.nextForward ? 0 : 1)];
        float need = n.trimA + c.length + 7f; Vector3 centre = layout.Nodes[node].pos;
        foreach (var o in Cars)
        {
            if (o == c) continue;
            if (!o.turning && o.road == c.road && o.forward == c.forward && o.s > c.s) return false;   // the first in the lane goes first
            if (!o.turning && o.road == c.nextRoad && o.forward == c.nextForward && o.s - o.length * 0.5f < need) return false;
            // someone still standing inside the junction's square
            if (!o.turning && Dist(o.pos, centre) < 6f && o.road != c.nextRoad && !(o.road == c.road && o.forward == c.forward)) return false;
        }
        if (c.blocked < GoRoundAfter) foreach (var o in Obstacles)
        {   // somebody stands on the road we want, just behind the junction: we would block it
            Vector3 q = At(n, n.trimA, out var nd), d = o.p - q; if (Mathf.Abs(d.y) > 4f) continue; d.y = 0f; float along = Vector3.Dot(d, nd);
            if (along > -n.trimA * 0.5f && along < c.length + 7f && (d - nd * along).magnitude < 1.15f + o.r) { c.byThing = true; return false; }
        }
        // a short road leads straight into the next junction: that one must be free too, or we would stand across this one
        if (n.length < n.trimA + n.trimB + c.length + 4f && holder.ContainsKey(EndNode(c.nextRoad, c.nextForward))) return false;
        holder[node] = c.id; c.holds = node;
        return true;
    }

    private void Turn(Car c, Lane l)
    {
        var n = lanes[c.nextRoad * 2 + (c.nextForward ? 0 : 1)];
        c.p0 = At(l, l.length - l.trimB, out var a); c.p3 = At(n, n.trimA, out var b); float k = Dist(c.p0, c.p3) * 0.42f;
        if (c.nextRoad == c.road) k = Mathf.Max(k, Mathf.Min(l.trimB * 0.9f, 9f));     // round the turning circle of the dead end
        c.p1 = c.p0 + a * k; c.p2 = c.p3 - b * k; c.turnLen = 0f; Vector3 q = c.p0;
        for (int i = 1; i <= 8; i++) { Vector3 e = Bezier(c.p0, c.p1, c.p2, c.p3, i / 8f); c.turnLen += (e - q).magnitude; q = e; }
        if (c.tail >= 0 && c.tail != c.holds) Free(c, c.tail);
        c.tail = -1; c.turning = true; c.t = 0f;
    }

    private static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t) { float u = 1f - t; return a * (u * u * u) + b * (3f * u * u * t) + c * (3f * u * t * t) + d * (t * t * t); }

    // Free metres in front of the car's bumper. cut = something that is not traffic is suddenly close.
    private float Ahead(Car c, Lane l, out bool cut)
    {
        cut = false; float best = float.MaxValue, nose = c.length * 0.5f;
        foreach (var o in Cars)
        {
            if (o == c) continue;
            if (!c.turning && !o.turning && o.road == c.road && o.forward != c.forward && (c.shift > 0.15f || o.shift > 0.15f))
            {   // somebody is out in the other lane: the one who comes stops well short, the one who passes only when nose to nose
                float d = l.length - o.s * l.length / Mathf.Max(1f, LaneOf(o).length) - c.s - nose - o.length * 0.5f;
                if (d > -1f) best = Mathf.Min(best, d - (c.shift > 0.15f ? 2.5f : 9f));
                continue;
            }
            if (!c.turning && !o.turning && o.road == c.road && o.forward == c.forward && (c.pass != null && c.pass.car == o && c.shift > 0.55f || o.pass != null && o.pass.car == c && o.shift > 0.55f)) continue;   // side by side
            if (!c.turning && !o.turning && o.road == c.road && o.forward == c.forward) { float d = o.s - c.s; if (d > 0f || (d == 0f && o.id < c.id)) best = Mathf.Min(best, d - nose - o.length * 0.5f - 1.6f); continue; }
            // the car still turning onto our road, or we are turning onto its road
            if (o.turning && !c.turning && o.nextRoad == c.road && o.nextForward == c.forward) continue;                       // behind us
            if (c.turning && !o.turning && o.road == c.nextRoad && o.forward == c.nextForward) best = Mathf.Min(best, (1f - c.t) * c.turnLen + o.s - LaneOf(o).trimA - nose - o.length * 0.5f - 1.6f);
            else if (!c.turning && o.turning && o.road == c.road && o.forward == c.forward) best = Mathf.Min(best, l.length - l.trimB - c.s + o.t * o.turnLen - nose - o.length * 0.5f - 1.6f);
        }
        Vector3 f = Quaternion.Euler(0f, c.yaw, 0f) * Vector3.forward; float reach = 8f + c.speed * 2.2f;
        foreach (var o in Obstacles)
        {
            Vector3 d = o.p - c.pos; if (Mathf.Abs(d.y) > 4f) continue; d.y = 0f; float along = Vector3.Dot(d, f);
            if (along < 0.2f || along > reach) continue;
            float side = (d - f * along).magnitude; if (side > (c.dodge != 0f ? 0.9f + Mathf.Min(o.r, 0.7f) : 1.15f + o.r)) continue;
            float g = along - nose - o.r - 1.2f - (l.off >= 1.3f && !c.turning && c.shift <= 0f && OfMover(o.p) ? 3.5f : 0f); /* far enough back to pull out */ if (g < best) { best = g; c.byThing = true; c.side = Vector3.Dot(d, Vector3.Cross(Vector3.up, f)); if (g < c.speed * 0.9f + 1f && c.speed > 2f) cut = true; }
        }
        return best;
    }

    /// <summary>What a car is waiting for (log of a failing test).</summary>
    public string Why(Car c)
    {
        int node = EndNode(c.road, c.forward); var l = LaneOf(c); float gap = Ahead(c, l, out _); holder.TryGetValue(node, out int who); var h = Cars.Find(o => o.id == who);
        return $"#{c.id} s {c.s:F0}/{l.length:F0} trim {l.trimB:F0} gap {gap:F1} next {(c.nextRoad < 0 ? "-" : layout.Roads[c.nextRoad].name)}{(c.nextRoad == c.road ? " (U)" : "")} holds {c.holds} tail {c.tail} end {node} held by #{who}" + (h != null ? $" [{layout.Roads[h.road].name} s {h.s:F0}/{LaneOf(h).length:F0} v {h.speed:F1} turning {h.turning} next {(h.nextRoad < 0 ? "-" : layout.Roads[h.nextRoad].name)} holds {h.holds} tail {h.tail}]" : " [gone]");
    }

    private static float Dist(Vector3 a, Vector3 b) { float x = a.x - b.x, z = a.z - b.z; return Mathf.Sqrt(x * x + z * z); }

    /// <summary>Do two cars overlap right now (boxes on the ground)?</summary>
    public static bool Overlap(Car a, Car b)
    {
        Vector3 fa = Quaternion.Euler(0f, a.yaw, 0f) * Vector3.forward, fb = Quaternion.Euler(0f, b.yaw, 0f) * Vector3.forward;
        foreach (var x in new[] { fa, Vector3.Cross(Vector3.up, fa), fb, Vector3.Cross(Vector3.up, fb) })
        {
            float d = Mathf.Abs(Vector3.Dot(new Vector3(b.pos.x - a.pos.x, 0f, b.pos.z - a.pos.z), x)), ra = Half(fa, x, a.length), rb = Half(fb, x, b.length);
            if (d > ra + rb) return false;
        }
        return true;
    }
    private static float Half(Vector3 f, Vector3 x, float len) => Mathf.Abs(Vector3.Dot(f, x)) * len * 0.5f + Mathf.Abs(Vector3.Dot(Vector3.Cross(Vector3.up, f), x)) * 0.9f;
}
