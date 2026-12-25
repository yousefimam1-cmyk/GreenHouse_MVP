#if UNITY_5_3_OR_NEWER
using System.Collections.Generic;
using UnityEngine;

/// <summary>Finds a way on foot around fences, walls and machines (A* on what is really walkable), like a person who can see. Without it the robot walked straight into the greenhouse wall and had to be teleported.</summary>
public partial class SladePlaytest
{
    private float CellSize = 0.6f;   // 0.3 for a second try through a narrow door
    private class PathNode { public int x, z, from = -1; public float y, g, f; public bool closed; }
    private readonly Collider[] touch = new Collider[16];
    private readonly RaycastHit[] under = new RaycastHit[8];

    private bool Own(Transform t) { return walker != null && t.IsChildOf(walker); }

    /// <summary>Can a person stand here, coming from height y? Gives the ground height.</summary>
    private bool Standable(Vector3 p, float y, out float ground)
    {
        ground = float.MinValue;
        int n = Physics.RaycastNonAlloc(new Vector3(p.x, y + 1.1f, p.z), Vector3.down, under, 2.4f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (!Own(under[i].transform) && under[i].point.y > ground) ground = under[i].point.y;
        if (ground == float.MinValue || Mathf.Abs(ground - y) > 0.42f) return false;
        Vector3 f = new Vector3(p.x, ground, p.z);
        n = Physics.OverlapCapsuleNonAlloc(f + Vector3.up * 0.7f, f + Vector3.up * 1.5f, 0.33f, touch, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            if (Own(touch[i].transform) || touch[i] is TerrainCollider) continue;
            if (touch[i].GetComponentInParent<Animator>() != null) continue;   // people and animals move away
            return false;
        }
        return true;
    }

    /// <summary>What the player walks to use: near is not enough, a wall between the eye and it means "go round and in by the door".</summary>
    private Collider goalSeen;
    private bool Sees(Vector3 feet)
    {
        if (goalSeen == null) return true;
        Vector3 eye = feet + Vector3.up * 1.45f, to = goalSeen.bounds.Contains(eye) ? goalSeen.bounds.center : goalSeen.bounds.ClosestPoint(eye), d = to - eye; if (d.magnitude < 0.05f) return true;
        int n = Physics.RaycastNonAlloc(eye, d.normalized, under, d.magnitude - 0.03f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (!Own(under[i].transform) && under[i].collider != goalSeen && !under[i].transform.IsChildOf(goalSeen.transform) && !(under[i].collider is TerrainCollider)) return false;
        return true;
    }

    /// <summary>Way points to within reach of a target. complete is false when only a nearer point can be reached.</summary>
    private List<Vector3> FindPath(Vector3 from, Vector3 to, float reach, out bool complete)
    {
        CellSize = 0.6f; var way = FindPath(from, to, reach, out complete, 26000);
        if (!complete && Flat(from, to) < 14f) { bool fine; CellSize = 0.3f; var w = FindPath(from, to, reach, out fine, 26000); CellSize = 0.6f; if (fine) { complete = true; return w; } }
        return way;
    }
    private List<Vector3> FindPath(Vector3 from, Vector3 to, float reach, out bool complete, int maxNodes)
    {
        var nodes = new List<PathNode>(); var at = new Dictionary<long, int>(); var open = new List<int>();   // open: binary heap on f
        System.Func<int, int, long> key = (x, z) => ((long)x << 32) ^ (uint)z;
        System.Action<int> push = i => { open.Add(i); int c = open.Count - 1; while (c > 0) { int p = (c - 1) / 2; if (nodes[open[p]].f <= nodes[open[c]].f) break; int t = open[p]; open[p] = open[c]; open[c] = t; c = p; } };
        System.Func<int> pop = () =>
        {
            int top = open[0]; int last = open.Count - 1; open[0] = open[last]; open.RemoveAt(last); int c = 0;
            while (true) { int l = c * 2 + 1, r = l + 1, s = c; if (l < open.Count && nodes[open[l]].f < nodes[open[s]].f) s = l; if (r < open.Count && nodes[open[r]].f < nodes[open[s]].f) s = r; if (s == c) break; int t = open[s]; open[s] = open[c]; open[c] = t; c = s; }
            return top;
        };
        nodes.Add(new PathNode { y = from.y, f = Flat(from, to) }); at[key(0, 0)] = 0; push(0);
        int best = 0; float bestD = Flat(from, to); complete = bestD <= reach && Sees(from);
        while (open.Count > 0 && nodes.Count < maxNodes && !complete)
        {
            int i = pop(); var a = nodes[i]; if (a.closed) continue; a.closed = true;
            float d = Flat(new Vector3(from.x + a.x * CellSize, 0f, from.z + a.z * CellSize), to);
            if (d < bestD) { bestD = d; best = i; }
            if (d <= reach && Sees(new Vector3(from.x + a.x * CellSize, a.y, from.z + a.z * CellSize))) { best = i; complete = true; break; }
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (dx == 0 && dz == 0) continue;
                    int nx = a.x + dx, nz = a.z + dz; long k = key(nx, nz); int j;
                    float g = a.g + (dx != 0 && dz != 0 ? 1.4142f : 1f) * CellSize;
                    if (at.TryGetValue(k, out j)) { if (j < 0 || nodes[j].closed || nodes[j].g <= g) continue; nodes[j].g = g; nodes[j].from = i; }
                    else
                    {
                        float y; Vector3 p = new Vector3(from.x + nx * CellSize, 0f, from.z + nz * CellSize);
                        if (!Standable(p, a.y, out y)) { if (Mathf.Abs(y - a.y) <= 0.42f) at[k] = -1; continue; }
                        j = nodes.Count; nodes.Add(new PathNode { x = nx, z = nz, y = y, g = g, from = i }); at[k] = j;
                    }
                    nodes[j].f = g + Flat(new Vector3(from.x + nx * CellSize, 0f, from.z + nz * CellSize), to); push(j);
                }
        }
        var way = new List<Vector3>();
        for (int i = best; i > 0; i = nodes[i].from) way.Add(new Vector3(from.x + nodes[i].x * CellSize, nodes[i].y, from.z + nodes[i].z * CellSize));
        way.Reverse();
        return way;
    }
}
#endif
