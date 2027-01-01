using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The people who live in a village: every household has a door, and lanes lead round the houses from door to door, to the wells,
/// stalls and benches. They live by NpcSim's clock: out in the morning, home for the noon prayer and the heat, a stroll before
/// sunset, home at night (in through the door). Lanes are worked out from the houses themselves, so nobody walks through a wall.
/// </summary>
public static class VillageFolk
{
    public const float Room = 0.55f;   // a walker keeps this far from a wall
    public const int Most = 9;

    /// <summary>Simulation of a village from its doors (x, direction, z), its solid boxes and places to spend time at (x, direction, z). Null when it is too small to walk in.</summary>
    public static NpcSim Make(List<Vector3> doors, List<WorldCollider> solid, List<Vector3> spots, int seed)
    {
        if (doors == null || doors.Count < 3) return null;
        var walls = new List<WorldCollider>(); foreach (var s in solid) if (s.center.y + s.size.y * 0.5f > 0.45f && s.center.y - s.size.y * 0.5f < 1.6f) walls.Add(s);
        var sim = new NpcSim(seed); var nodes = new List<Vector3>(); var home = new List<Vector3>();
        foreach (var d in doors) { Vector3 p = new Vector3(d.x, 0f, d.z), f = Quaternion.Euler(0f, d.y, 0f) * Vector3.forward, o = p + f * 1.6f; if (Inside(o, walls, Room * 0.9f)) continue; home.Add(d); nodes.Add(o); }
        if (home.Count < 3) return null;
        var there = new List<Vector3>(); foreach (var s in spots) { var p = new Vector3(s.x, 0f, s.z); if (Inside(p, walls, 0.3f)) continue; there.Add(s); nodes.Add(p); }
        // corners of the houses, a step away from the wall
        foreach (var w in walls)
        {
            if (w.size.x < 1f && w.size.z < 1f) continue;
            for (int k = 0; k < 4; k++) { Vector3 c = w.center + Quaternion.Euler(0f, w.yaw, 0f) * new Vector3((k % 2 * 2 - 1) * (w.size.x * 0.5f + 1.1f), 0f, (k / 2 * 2 - 1) * (w.size.z * 0.5f + 1.1f)); c.y = 0f; if (nodes.Count < 150 && !Inside(c, walls, Room)) nodes.Add(c); }
        }
        foreach (var n in nodes) sim.AddNode(n);
        for (int a = 0; a < nodes.Count; a++) for (int b = a + 1; b < nodes.Count; b++) if ((nodes[a] - nodes[b]).sqrMagnitude < 34f * 34f && Free(nodes[a], nodes[b], walls)) sim.Join(a, b);
        var homes = new List<int>(); var errands = new List<int>();
        for (int i = 0; i < home.Count; i++) homes.Add(sim.AddPlace(new Vector3(home[i].x, 0f, home[i].z) + Quaternion.Euler(0f, home[i].y, 0f) * Vector3.forward * 0.35f, home[i].y + 180f, true, false));
        // beside the neighbour's door, and the places of the village
        for (int i = 0; i < home.Count; i += 2) { var q = Quaternion.Euler(0f, home[i].y, 0f); Vector3 p = new Vector3(home[i].x, 0f, home[i].z) + q * new Vector3(1.4f, 0f, 1.5f); if (!Inside(p, walls, 0.4f)) errands.Add(sim.AddPlace(p, home[i].y + 180f, false, false)); }
        foreach (var s in there) errands.Add(sim.AddPlace(new Vector3(s.x, 0f, s.z), s.y, false, false));
        // only what can be reached from the first door counts
        homes.RemoveAll(h => h != homes[0] && !sim.Reaches(homes[0], h)); errands.RemoveAll(e => !sim.Reaches(homes[0], e));
        if (homes.Count < 2 || errands.Count < 2) return null;
        sim.Settle(Mathf.Min(Most, homes.Count + 2), homes, new List<int>(), errands, new List<int>(), -1, 0);
        return sim;
    }

    public static bool Inside(Vector3 p, List<WorldCollider> walls, float room)
    {
        foreach (var w in walls) { Vector3 q = Quaternion.Euler(0f, -w.yaw, 0f) * new Vector3(p.x - w.center.x, 0f, p.z - w.center.z); if (Mathf.Abs(q.x) < w.size.x * 0.5f + room && Mathf.Abs(q.z) < w.size.z * 0.5f + room) return true; }
        return false;
    }

    /// <summary>A straight way that keeps clear of every wall.</summary>
    public static bool Free(Vector3 a, Vector3 b, List<WorldCollider> walls)
    {
        foreach (var w in walls)
        {
            var turn = Quaternion.Euler(0f, -w.yaw, 0f); Vector3 p = turn * new Vector3(a.x - w.center.x, 0f, a.z - w.center.z), d = turn * new Vector3(b.x - w.center.x, 0f, b.z - w.center.z) - p;
            float t0 = 0f, t1 = 1f; bool miss = false;
            for (int k = 0; k < 2 && !miss; k++)
            {
                float o = k == 0 ? p.x : p.z, v = k == 0 ? d.x : d.z, h = (k == 0 ? w.size.x : w.size.z) * 0.5f + Room * 0.85f;
                if (Mathf.Abs(v) < 1e-5f) { if (Mathf.Abs(o) > h) miss = true; continue; }
                float s0 = (-h - o) / v, s1 = (h - o) / v; if (s0 > s1) { float s = s0; s0 = s1; s1 = s; }
                t0 = Mathf.Max(t0, s0); t1 = Mathf.Min(t1, s1); if (t0 >= t1) miss = true;
            }
            if (!miss) return false;
        }
        return true;
    }
}
