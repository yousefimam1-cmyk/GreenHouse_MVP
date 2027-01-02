using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The road surfaces: one continuous ribbon per road draped on the drawn ground, rows of vertices every 2 m. At a junction
/// the smaller road widens into a rounded mouth, runs just under the bigger one and loses its verge there, and the bigger
/// one's verge gives way, so asphalt meets asphalt. Dirt tracks are two worn lines on trodden ground. A road that
/// ends somewhere fans out and its lip lies under dust.
/// In 320 m pieces which rise a few centimetres with distance: the terrain's far detail levels never bury them.
/// </summary>
public partial class OpenWorld
{
    private const float RoadCell = 320f, MouthReach = 8f;
    private struct RoadSeg { public Vector3 a, b; public int road; }
    private readonly Dictionary<long, List<RoadSeg>> roadGrid = new Dictionary<long, List<RoadSeg>>();
    private readonly List<(Transform t, Vector3 c)> roadPieces = new List<(Transform, Vector3)>();
    /// <summary>Pieces of road surface (tests).</summary>
    public int RoadPieces => roadPieces.Count;

    private static int Rank(WorldRoad r) => r.highway || r.width >= WorldLayout.HighwayWidth ? 0 : r.asphalt ? (r.width >= WorldLayout.AsphaltWidth ? 1 : 2) : 3;
    private bool Outranks(int a, int b)
    {
        int x = Rank(Layout.Roads[a]), y = Rank(Layout.Roads[b]);
        return x != y ? x < y : a < b;
    }

    private void IndexRoads()
    {
        roadGrid.Clear();
        for (int i = 0; i < Layout.Roads.Count; i++)
        {
            var r = Layout.Roads[i]; if (r.ferry) continue;
            for (int k = 0; k + 1 < r.path.Count; k++)
            {
                Vector3 a = Flat(r.path[k]), b = Flat(r.path[k + 1]); const float pad = 16f;
                int x0 = Mathf.FloorToInt((Mathf.Min(a.x, b.x) - pad) / 40f), x1 = Mathf.FloorToInt((Mathf.Max(a.x, b.x) + pad) / 40f), z0 = Mathf.FloorToInt((Mathf.Min(a.z, b.z) - pad) / 40f), z1 = Mathf.FloorToInt((Mathf.Max(a.z, b.z) + pad) / 40f);
                for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++)
                { long key = ((long)x << 32) ^ (uint)z; if (!roadGrid.TryGetValue(key, out var l)) roadGrid[key] = l = new List<RoadSeg>(); l.Add(new RoadSeg { a = a, b = b, road = i }); }
            }
        }
    }

    /// <summary>Metres from q to the carriageway's edge of the nearest road that is bigger (or smaller) than road self; negative on it.</summary>
    private float OtherEdge(Vector3 q, int self, bool bigger, bool asphaltOnly = false)
    {
        float best = float.MaxValue; var me = Layout.Roads[self];
        if (!roadGrid.TryGetValue(((long)Mathf.FloorToInt(q.x / 40f) << 32) ^ (uint)Mathf.FloorToInt(q.z / 40f), out var l)) return best;
        foreach (var s in l)
        {
            if (s.road == self) continue; var o = Layout.Roads[s.road];
            if (o.name == me.name && o.highway == me.highway || asphaltOnly && !o.asphalt || Outranks(s.road, self) != bigger) continue;
            float d = WorldShape.Seg(q, s.a, s.b, out float t) - o.width * 0.5f;
            // the far side of this road is not touched by a smaller one that ends on its middle
            if (!bigger && (t <= 0f && Flat(o.path[0] - s.a).sqrMagnitude < 0.01f || t >= 1f && Flat(o.path[o.path.Count - 1] - s.b).sqrMagnitude < 0.01f)) continue;
            best = Mathf.Min(best, d);
        }
        return best;
    }

    // The point beyond a road's end where the same road goes on (its next piece), so the two pieces share their last row.
    private Vector3? Beyond(int self, Vector3 end)
    {
        var me = Layout.Roads[self];
        for (int i = 0; i < Layout.Roads.Count; i++)
        {
            var o = Layout.Roads[i]; if (i == self || o.ferry || o.name != me.name || o.path.Count < 2) continue;
            if (Flat(o.path[0] - end).sqrMagnitude < 0.01f) return Vector3.MoveTowards(Flat(o.path[0]), Flat(o.path[1]), RoadSampleStep);
            int n = o.path.Count - 1; if (Flat(o.path[n] - end).sqrMagnitude < 0.01f) return Vector3.MoveTowards(Flat(o.path[n]), Flat(o.path[n - 1]), RoadSampleStep);
        }
        return null;
    }

    /// <summary>Highest drawn ground within a metre of q along and across the road: the ~3.5 m terrain grid never pokes through between two vertices.</summary>
    private float RoadBed(Vector3 q, Vector3 dir, Vector3 side) =>
        Mathf.Max(TerrainY(q), Mathf.Max(Mathf.Max(TerrainY(q + dir), TerrainY(q - dir)), Mathf.Max(TerrainY(q + side), TerrainY(q - side))));

    private class RoadRow { public Vector3 c, side; public Vector3[] p; public float half, bigger; public bool hidden; public Vector3[] dust = new Vector3[4]; public bool openL, openR;
        public bool OpenSide(int s) => s < 0 ? openL : openR;
        public Vector3 Dust(int s, bool solid) => dust[(s < 0 ? 0 : 2) + (solid ? 0 : 1)];
        // the tarmac's edge (t = 0) and about a metre in (t = 1), just over the ribbon
        public Vector3 Rim(int s, float w, int n, float t) => Vector3.Lerp(s < 0 ? p[2] : p[n + 1], s < 0 ? p[3] : p[n], t * 0.8f) + Vector3.up * 0.015f; }

    private void BuildRoads()
    {
        IndexRoads(); roadPieces.Clear();
        bool delta = Shape.Delta;
        var asphalt = LookLibrary.Tinted(LookMat.Asphalt, delta ? new Color(0.72f, 0.7f, 0.68f) : new Color(0.52f, 0.5f, 0.49f), 0.2f);
        Color loose = GroundEdge.Dust(delta);   // the map's own dust: verges, shoulders and the blown edge all wear it
        var gravel = WorldPlaces.Dye(LookMat.Gravel, loose.r, loose.g, loose.b);
        var rut = delta ? WorldPlaces.Dye(LookMat.Soil, 0.43f, 0.37f, 0.28f, 0.05f) : WorldPlaces.Dye(LookMat.Gravel, 0.68f, 0.56f, 0.42f, 0.05f);
        var crown = delta ? LookLibrary.Tinted(LookMat.Grass, new Color(0.82f, 0.8f, 0.62f)) : WorldPlaces.Dye(LookMat.Gravel, 0.75f, 0.63f, 0.48f);
        var paint = WorldMesh.Mat(new Color(0.82f, 0.8f, 0.74f), 0.25f);
        var edgePaint = delta ? paint : WorldMesh.Mat(new Color(0.8f, 0.6f, 0.14f), 0.25f);   // Saudi roads: yellow edge line
        bool softRuts = GroundEdge.Mat(loose) != null;
        Color wornLine = delta ? new Color(0.36f, 0.29f, 0.21f, 0.92f) : new Color(0.56f, 0.45f, 0.325f, 0.8f), trodden = delta ? new Color(0.44f, 0.37f, 0.26f, 0.75f) : new Color(0.7f, 0.585f, 0.44f, 0.55f);
        var holder = new GameObject("Roads").transform; holder.SetParent(root, false);
        // the two tyre ruts of a dirt track: pressed floor, a lip of pushed-up earth each side, standing water or slick mud now and then in the Delta
        var rutFloor = delta ? WorldPlaces.Dye(LookMat.Soil, 0.36f, 0.30f, 0.23f, 0.18f) : WorldPlaces.Dye(LookMat.Gravel, 0.66f, 0.54f, 0.40f, 0.04f);
        var rutLip = delta ? WorldPlaces.Dye(LookMat.Soil, 0.50f, 0.42f, 0.31f, 0.06f) : WorldPlaces.Dye(LookMat.Gravel, 0.78f, 0.65f, 0.48f, 0.04f);
        var wet = WorldPlaces.Dye(LookMat.Soil, 0.17f, 0.14f, 0.11f, 0.9f);
        var cells = new Dictionary<long, (WorldMesh m, Vector3 c)>();
        System.Func<Vector3, (WorldMesh m, Vector3 c)> at = p =>
        {
            int x = Mathf.FloorToInt(p.x / RoadCell), z = Mathf.FloorToInt(p.z / RoadCell); long k = ((long)x << 32) ^ (uint)z;
            if (!cells.TryGetValue(k, out var v)) cells[k] = v = (new WorldMesh(), new Vector3((x + 0.5f) * RoadCell, BaseY, (z + 0.5f) * RoadCell));
            return v;
        };
        for (int ri = 0; ri < Layout.Roads.Count; ri++)
        {
            var r = Layout.Roads[ri];
            if (r.ferry || r.path.Count < 2) continue;
            var pts = WorldMesh.Densify(r.path, RoadSampleStep); Vector3? before = Beyond(ri, r.path[0]), after = Beyond(ri, r.path[r.path.Count - 1]);
            // columns across: skirt foot, verge edge, carriageway..., verge edge, skirt foot
            float w = r.width * 0.5f, lift = RoadLift - 0.012f * Rank(r);
            float[] o = r.asphalt ? Columns(w) : new[] { -w, -1.15f, -0.45f, 0.45f, 1.15f, w }; int n = o.Length;
            RoadRow last = null; float run = 0f, total = (pts.Count - 1) * RoadSampleStep;
            bool openA = !r.inCore && !before.HasValue && Layout.Nodes[r.a].roads.Count == 1, openB = !r.inCore && !after.HasValue && Layout.Nodes[r.b].roads.Count == 1;   // the road stops here, at a yard or a field
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 c = Flat(pts[i]), a = i > 0 ? Flat(pts[i - 1]) : before ?? c, b = i + 1 < pts.Count ? Flat(pts[i + 1]) : after ?? c, dir = (b - a).normalized;
                if (dir.sqrMagnitude < 0.5f) dir = last != null ? Vector3.Cross(last.side, Vector3.up) : Vector3.forward;
                var row = new RoadRow { c = c, side = Vector3.Cross(Vector3.up, dir), p = new Vector3[n + 4] };
                float e = row.bigger = OtherEdge(c, ri, true), open = e < MouthReach ? 1f - Mathf.Clamp01(e / MouthReach) : 0f, flare = open * open * (r.asphalt ? 5f : 2.6f);
                // where a road ends it fans out into the yard, as wheels turn off to both sides
                float toEnd = Mathf.Min(openA ? i * RoadSampleStep : 99f, openB ? total - i * RoadSampleStep : 99f), fan = 1f - Mathf.Clamp01(toEnd / 12f); flare = Mathf.Max(flare, fan * fan * (r.asphalt ? 3.2f : 2f));
                row.half = w + flare; row.hidden = e < -1.8f;
                for (int k = 0; k < n; k++)
                {
                    Vector3 q = c + row.side * (o[k] * row.half / w);
                    if (r.asphalt && (k == 0 || k == n - 1)) q += row.side * (Mathf.Sign(o[k]) * (Mathf.PerlinNoise(c.x * 0.9f + k, c.z * 0.9f) - 0.55f) * 0.42f);   // the tarmac's edge is broken, never ruled
                    q.y = RoadBed(q, dir, row.side) + lift;
                    float under = OtherEdge(q, ri, true); if (under < 0f) q.y -= Mathf.Min(0.16f, -under * 0.16f);   // dives under the bigger road
                    row.p[k + 2] = q;
                }
                foreach (int s in new[] { -1, 1 })
                {
                    float ragged = Mathf.PerlinNoise(c.x * 0.21f + s * 7f, c.z * 0.21f) - 0.5f;
                    float verge = r.asphalt ? 0.55f + ragged * 0.35f : 0.55f + ragged * 0.9f;
                    Vector3 q = c + row.side * (s * (row.half + verge)), f = q + row.side * (s * 0.5f);
                    float ground = TerrainY(q); q.y = ground + 0.015f; f.y = TerrainY(f) - 0.4f;
                    // a smaller road opens here, or this verge lies on a bigger one: out of its way
                    if (OtherEdge(q, ri, false, true) < 3.4f || OtherEdge(q, ri, true) < 0.4f) { q.y = ground - 0.25f; f.y = ground - 0.5f; if (s < 0) row.openL = true; else row.openR = true; }
                    Vector3 near = c + row.side * (s * (row.half + 0.25f)), far = c + row.side * (s * (row.half + verge + 1.9f)); near.y = TerrainY(near) + lift + 0.01f; far.y = TerrainY(far) + 0.02f;
                    row.dust[s < 0 ? 0 : 2] = near; row.dust[s < 0 ? 1 : 3] = far;
                    int edge = s < 0 ? 1 : n + 2, foot = s < 0 ? 0 : n + 3; row.p[edge] = q; row.p[foot] = f;
                }
                if (last != null && !(row.hidden && last.hidden))
                {
                    var g = at((last.c + c) * 0.5f);
                    if (!r.asphalt && softRuts)
                    {   // a track is two worn lines on trodden ground, not a striped carpet laid on it; at its end the lines fade out
                        var worn = g.m.Edge(wornLine); var soil = g.m.Edge(trodden); float len = (c - last.c).magnitude, fade = Mathf.Clamp01(1f - toEnd / 7f) * 0.8f;
                        Vector3 c0 = (last.p[4] + last.p[5]) * 0.5f - g.c, c1 = (row.p[4] + row.p[5]) * 0.5f - g.c; c0.y -= 0.012f; c1.y -= 0.012f;
                        foreach (float eo in new[] { -1f, 1f }) soil.Quad(c0, c0 + last.side * (eo * (last.half + 0.7f)), c1, c1 + row.side * (eo * (row.half + 0.7f)), run + 3f + eo, run + len + 3f + eo, 0.12f + fade);
                        float deep = Mathf.Clamp01(toEnd / 7f);
                        for (int k = 3; k <= 5; k += 2)
                        {
                            Vector3 m0 = (last.p[k] + last.p[k + 1]) * 0.5f - g.c, m1 = (row.p[k] + row.p[k + 1]) * 0.5f - g.c;
                            // the ruts come and go along the track; only near its end is there the soft worn line
                            if (deep <= 0.05f) { foreach (float eo in new[] { -0.62f, 0.62f }) worn.Quad(m0, m0 + last.side * eo, m1, m1 + row.side * eo, run + k, run + len + k, 0.4f + fade * 0.6f); continue; }
                            if (Show(last) <= 0.02f && Show(row) <= 0.02f) continue;
                            bool pool = delta && Mathf.PerlinNoise(row.c.x * 0.083f + k * 5.3f, row.c.z * 0.083f) > 0.68f;
                            for (int q = 0; q < 5; q++)
                            {
                                var mq = q == 2 ? pool ? wet : rutFloor : rutLip;
                                g.m.AddQuad(mq, m0 + Rut(last, k, q, deep), m1 + Rut(row, k, q, deep), m1 + Rut(row, k, q + 1, deep), m0 + Rut(last, k, q + 1, deep));
                            }
                        }
                        // grass holds on between the wheels
                        var grass = FoliageGrass.Ensure(); var gr = new System.Random(Mathf.RoundToInt(c.x * 31f + c.z * 7f));
                        Vector3 g0 = (last.p[4] + last.p[5]) * 0.5f, g1 = (row.p[4] + row.p[5]) * 0.5f;
                        if (deep > 0.5f && Mathf.PerlinNoise(c.x * 0.06f + 40f, c.z * 0.06f) > 0.42f)
                            for (int t = 0; t < 4 && grass.InstanceCount < 70000; t++)
                                grass.Add(Vector3.Lerp(g0, g1, (float)gr.NextDouble()) + row.side * ((float)gr.NextDouble() * 0.5f - 0.25f), !delta, 0.25f + (float)gr.NextDouble() * 0.3f, gr.Next());
                    }
                    else
                    for (int k = 0; k + 1 < n + 4; k++)
                    {
                        bool verge = k < 2 || k >= n + 1; Material m = r.asphalt ? (verge ? gravel : asphalt) : k == 3 || k == 5 ? rut : k == 4 && row.bigger >= 10f ? crown : gravel;
                        g.m.AddQuad(m, last.p[k] - g.c, row.p[k] - g.c, row.p[k + 1] - g.c, last.p[k + 1] - g.c);
                    }
                    float step = (c - last.c).magnitude; run += step;
                    var dust = g.m.Edge(loose);
                    if (r.asphalt || !softRuts) foreach (int sd in new[] { -1, 1 })
                    {   // blown dust from the verge out over the land, and a little in over the tarmac's edge
                        if (row.OpenSide(sd) || last.OpenSide(sd)) continue;
                        float shift = sd < 0 ? 0f : 4.3f;
                        dust.Quad(last.Dust(sd, true) - g.c, last.Dust(sd, false) - g.c, row.Dust(sd, true) - g.c, row.Dust(sd, false) - g.c, run - step + shift, run + shift);
                        if (r.asphalt) dust.Quad(last.Rim(sd, w, n, 0f) - g.c, last.Rim(sd, w, n, 1f) - g.c, row.Rim(sd, w, n, 0f) - g.c, row.Rim(sd, w, n, 1f) - g.c, run - step + shift + 2f, run + shift + 2f, 0.3f);
                    }
                    if (r.asphalt && !delta && Mathf.PerlinNoise(c.x * 0.047f + 9f, c.z * 0.047f) > 0.66f)
                    {   // a tongue of sand the wind laid over one lane
                        int sd = Mathf.PerlinNoise(c.x * 0.011f, c.z * 0.011f) > 0.5f ? 1 : -1;
                        if (!row.OpenSide(sd) && !last.OpenSide(sd)) dust.Quad(last.Rim(sd, w, n, 0f) - g.c + Vector3.up * 0.006f, last.Rim(sd, w, n, 1f) * 0.4f + last.c * 0.6f + Vector3.up * (RoadLift + 0.02f) - g.c,
                            row.Rim(sd, w, n, 0f) - g.c + Vector3.up * 0.006f, row.Rim(sd, w, n, 1f) * 0.4f + row.c * 0.6f + Vector3.up * (RoadLift + 0.02f) - g.c, run * 2f, run * 2f + step * 2f, 0.45f);
                    }
                    if (r.asphalt && r.width >= WorldLayout.AsphaltWidth)
                    {
                        if (run % 12f < 5f && row.bigger > 4f && OtherEdge(c, ri, false, true) > 1.5f) Line(g, last, row, 0f, 0.07f, n, w, paint);
                        if (r.highway || r.width >= WorldLayout.HighwayWidth)
                            foreach (float s in new[] { -1f, 1f }) if (OtherEdge(row.c + row.side * s * w, ri, false, true) > 4.5f && row.bigger > 0.5f) Line(g, last, row, s * (w - 0.28f), 0.06f, n, w, edgePaint);
                    }
                }
                if (r.asphalt && (i == 0 && openA || i == pts.Count - 1 && openB))
                {   // the lip of the tarmac is worn and buried, never a cut: dust out over the yard and in over the last metres
                    var g = at(c); var cap = g.m.Edge(loose); Vector3 outward = i == 0 ? -dir : dir;
                    for (int k = 0; k + 1 < n; k++)
                    {
                        Vector3 a0 = row.p[k + 2] - g.c + Vector3.up * 0.02f, a1 = row.p[k + 3] - g.c + Vector3.up * 0.02f; float s0 = k * 1.4f, s1 = s0 + 1.4f, reach = 2.4f + 1.2f * Mathf.PerlinNoise(c.x + k * 0.7f, c.z), reach1 = 2.4f + 1.2f * Mathf.PerlinNoise(c.x + (k + 1) * 0.7f, c.z);
                        cap.Quad(a0, a0 + outward * reach, a1, a1 + outward * reach1, s0, s1); cap.Quad(a0, a0 - outward * reach, a1, a1 - outward * reach1, s0 + 4f, s1 + 4f);
                    }
                }
                last = row;
            }
        }
        foreach (var v in cells.Values)
        {
            var go = new GameObject("Road"); go.transform.SetParent(holder, false); go.transform.position = v.c;
            v.m.Emit(go.transform, "Road", false);   // no colliders: the terrain under the road carries wheels and feet
            roadPieces.Add((go.transform, v.c));
        }
    }

    private static readonly float[] rutX = { -0.46f, -0.28f, -0.15f, 0.15f, 0.28f, 0.46f }, rutY = { -0.01f, 0.05f, 0.006f, 0.006f, 0.05f, -0.01f };
    // A point of a rut's cross-section beside the row's middle line: uneven in width and height, the same from both segments that share it.
    private static Vector3 Rut(RoadRow r, int k, int q, float deep)
    {
        float n = Mathf.PerlinNoise(r.c.x * 0.45f + q * 7.1f + k, r.c.z * 0.45f);
        float show = Show(r);
        return r.side * (rutX[q] * (0.8f + n * 0.45f) * (0.1f + 0.9f * show)) + Vector3.up * (rutY[q] > 0f ? rutY[q] * (0.35f + n * 1.3f) * deep * show : rutY[q]);
    }
    private static float Show(RoadRow r) => Mathf.Clamp01((Mathf.PerlinNoise(r.c.x * 0.031f + 5f, r.c.z * 0.031f) - 0.3f) * 3.5f);

    private static float[] Columns(float w)
    {
        int n = Mathf.CeilToInt(w * 2f / 1.4f) + 1; var o = new float[n];
        for (int i = 0; i < n; i++) o[i] = Mathf.Lerp(-w, w, i / (n - 1f));
        return o;
    }

    // A painted line between two rows, lying exactly on the ribbon.
    private static void Line((WorldMesh m, Vector3 c) g, RoadRow a, RoadRow b, float off, float half, int n, float w, Material paint)
    {
        System.Func<RoadRow, float, Vector3> on = (r, x) => { float f = Mathf.Clamp((x + w) / (2f * w) * (n - 1), 0f, n - 1.001f); int k = (int)f; return Vector3.Lerp(r.p[k + 2], r.p[k + 3], f - k) + Vector3.up * 0.012f - g.c; };
        g.m.AddQuad(paint, on(a, off - half), on(b, off - half), on(b, off + half), on(a, off + half));
    }

    // Terrain drawn at a coarser level far away can be a little higher than the road on it: far pieces ride a little higher too.
    private void RaiseRoads(Vector3 a)
    {
        foreach (var piece in roadPieces)
        {
            Transform t = piece.t; Vector3 c = piece.c; if (t == null) continue;
            float d = Mathf.Max(0f, Mathf.Min(Flat(c - a).magnitude, Flat(c - eye).magnitude) - RoadCell * 0.72f), y = c.y + Mathf.Min(1.4f, d * 0.0016f);
            if (Mathf.Abs(t.position.y - y) > 0.01f) t.position = new Vector3(c.x, y, c.z);
        }
    }
}
