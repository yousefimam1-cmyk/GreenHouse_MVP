using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Finds what looks solid but is not: every triangle between knee and head height is put into 25 cm cells; cells without a
/// solid collider are joined to spots. Used by the robot (scenarios solid, solid_delta) and by the headless SolidTests.</summary>
public class SolidScan
{
    public const float Cell = 0.25f, Low = 0.6f, High = 1.55f;
    public class Miss { public string kind; public Vector3 at; public float w, d, h; public int cells; public long cell; public override string ToString() { return kind + " at " + at.x.ToString("F1") + " " + at.y.ToString("F1") + " " + at.z.ToString("F1") + " size " + w.ToString("F1") + " x " + d.ToString("F1") + " h " + h.ToString("F1"); } }
    public readonly List<Miss> misses = new List<Miss>();
    public int seen;             // spots that are solid or not
    public HashSet<long> drawn;  // set: every cell of every kept spot (the walking check)
    private readonly List<long> joined = new List<long>();
    public Func<Vector3, float> ground; public Func<Vector3, bool> solid, beside;   // beside: something solid within half a metre (trim on a wall)
    private readonly HashSet<long> done = new HashSet<long>();
    private struct Mark { public float lo, hi; }

    /// <summary>One mesh (world-space vertices). Same place twice (two materials of one wall) counts once per kind.</summary>
    public void Add(string kind, Vector3[] v, int[] t, int from, int count, Vector3 centre, float radius)
    {
        var cells = new Dictionary<long, Mark>();
        for (int i = from; i + 2 < from + count; i += 3)
        {
            Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
            float dx = (a.x + b.x + c.x) / 3f - centre.x, dz = (a.z + b.z + c.z) / 3f - centre.z; if (dx * dx + dz * dz > radius * radius) continue;
            float g = ground(a), lo = Mathf.Min(a.y, Mathf.Min(b.y, c.y)), hi = Mathf.Max(a.y, Mathf.Max(b.y, c.y)); if (hi < g + Low || lo > g + High) continue;
            float ab = (b - a).magnitude, ac = (c - a).magnitude, bc = (c - b).magnitude; if (Mathf.Max(ab, Mathf.Max(ac, bc)) > 400f) continue;
            int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(ab, ac) / 0.18f), 1, 900), m = Mathf.Clamp(Mathf.CeilToInt(bc / 0.18f), 1, 900);
            for (int p = 0; p <= n; p++)
            {
                Vector3 e = Vector3.Lerp(a, b, p / (float)n), f = Vector3.Lerp(a, c, p / (float)n); int k = Mathf.Max(1, Mathf.CeilToInt(m * p / (float)n));
                for (int q = 0; q <= k; q++)
                {
                    Vector3 s = Vector3.Lerp(e, f, q / (float)k); if (s.y < g + Low || s.y > g + High) continue;
                    long key = ((long)Mathf.FloorToInt(s.x / Cell) << 32) ^ (uint)Mathf.FloorToInt(s.z / Cell); Mark mk; if (!cells.TryGetValue(key, out mk)) mk = new Mark { lo = s.y, hi = s.y };
                    mk.lo = Mathf.Min(mk.lo, s.y); mk.hi = Mathf.Max(mk.hi, s.y); cells[key] = mk;
                }
            }
        }
        if (cells.Count == 0) return;
        var open = new Dictionary<long, Mark>(); seen++;
        foreach (var kv in cells)
        {
            int x = (int)(kv.Key >> 32), z = (int)(uint)kv.Key; var p = new Vector3((x + 0.5f) * Cell, 0f, (z + 0.5f) * Cell); p.y = ground(p);
            if (!solid(p)) open[kv.Key] = kv.Value;
        }
        var stack = new List<long>();
        while (open.Count > 0)
        {
            long first = 0; foreach (var k in open.Keys) { first = k; break; }
            int x0 = int.MaxValue, x1 = int.MinValue, z0 = int.MaxValue, z1 = int.MinValue, n = 0; float lo = float.MaxValue, hi = float.MinValue; stack.Clear(); stack.Add(first); var mk = open[first]; open.Remove(first); lo = mk.lo; hi = mk.hi; joined.Clear();
            while (stack.Count > 0)
            {
                long k = stack[stack.Count - 1]; stack.RemoveAt(stack.Count - 1); joined.Add(k); int x = (int)(k >> 32), z = (int)(uint)k; n++; x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); z0 = Mathf.Min(z0, z); z1 = Mathf.Max(z1, z);
                for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) { long o = ((long)(x + i) << 32) ^ (uint)(z + j); if (!open.TryGetValue(o, out mk)) continue; open.Remove(o); stack.Add(o); lo = Mathf.Min(lo, mk.lo); hi = Mathf.Max(hi, mk.hi); }
            }
            if (n < 3 && beside != null && beside(new Vector3((x0 + x1 + 1) * 0.5f * Cell, ground(new Vector3((x0 + 0.5f) * Cell, 0f, (z0 + 0.5f) * Cell)), (z0 + z1 + 1) * 0.5f * Cell))) continue;
            float w = (x1 - x0 + 1) * Cell, d = (z1 - z0 + 1) * Cell; if (Mathf.Max(w, d) < 0.5f && hi - lo < 0.5f) continue; if (hi - lo < 0.13f && lo < ground(new Vector3((x0 + 0.5f) * Cell, 0f, (z0 + 0.5f) * Cell)) + Low + 0.05f) continue;   // two cells, or one that stands upright: 0.3 m wide or a post
            if (drawn != null) foreach (var k in joined) drawn.Add(k);
            var at = new Vector3((x0 + x1 + 1) * 0.5f * Cell, lo, (z0 + z1 + 1) * 0.5f * Cell); long id = ((long)Mathf.RoundToInt(at.x) << 32) ^ (uint)Mathf.RoundToInt(at.z); if (!done.Add(id)) continue;
            misses.Add(new Miss { kind = kind, at = at, w = w, d = d, h = hi - lo, cells = n, cell = first });
        }
    }
}
