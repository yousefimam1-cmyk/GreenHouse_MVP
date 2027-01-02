using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The land between the places. Nile Delta: the crop quilt as far as the eye goes (every 20 x 80 m strip is a low mesh with
/// its crop's rows on one shared texture, one draw per 160 m block, streamed; the tufts of GroundCover stand in it close to
/// the camera), irrigation ditches beside the roads and hamlets. Najd: camps, herds, boulders and wheel tracks.
/// </summary>
public partial class OpenWorld
{
    private const float Block = 160f, QuiltReach = 720f;
    private Material quiltMat;
    /// <summary>Metres of ditch with water beside the roads; hamlets; camps, herds and boulder groups (tests, logs).</summary>
    public float DitchMetres { get; private set; }
    public int Hamlets { get; private set; }
    public int Fillers { get; private set; }

    private void BuildFields()
    {
        DitchMetres = 0f; Hamlets = 0; Fillers = 0;
        if (Shape.Delta) { BuildQuilt(); BuildDitches(); BuildHamlets(); BuildFieldLife(); }
        else BuildWilds();
    }

    // ------------------------------------------------------------------ the crop quilt

    /// <summary>Height of a grown crop of the quilt (m; 0 = nothing stands there).</summary>
    public static float CropHeight(int crop)
    {
        switch (crop)
        {
            case WorldShape.Berseem: return 0.45f; case WorldShape.Wheat: return 0.9f; case WorldShape.Leafy: return 0.4f; case WorldShape.Cotton: return 1f;
            case WorldShape.Rice: return 0.75f; case WorldShape.Maize: return 2f; case WorldShape.Cane: return 2.7f; default: return 0f;
        }
    }

    private bool greenWheat;
    public bool WheatGreen => greenWheat;
    private Season quiltSeason;
    private static Season SeasonNow => WorldClock.Instance != null ? WorldClock.Instance.Season : Season.Spring;
    private void SetSeason() { quiltSeason = SeasonNow; Shape.Summer = quiltSeason == Season.Summer || quiltSeason == Season.Autumn; greenWheat = quiltSeason == Season.Winter; }

    // The fields change with the season: the strips are laid again as the player comes near them.
    private void TickSeason()
    {
        if (Shape == null || !Shape.Delta || SeasonNow == quiltSeason) return;
        SetSeason();
        foreach (var c in chunks) if (c.name == "Quilt" && c != building) { if (c.go != null) Destroy(c.go); c.go = null; c.run = null; c.ready = false; }
        GroundCover.Attach(this);
    }

    private void BuildQuilt()
    {
        if (quiltMat == null)
        {
            var carpet = Resources.Load<Material>("Look/Materials/CropCarpet");   // leaves and their normals as a tiled detail map: no flat green sheet under the plants near the camera
            bool own = carpet != null && carpet.shader != null && carpet.shader.isSupported && Rp.IsHdrpMaterial(carpet);
            quiltMat = new Material(own ? carpet : Build.Mat(Color.white, 0.12f)) { name = "Crop quilt" };
            if (own) quiltMat.SetTextureScale("_DetailMap", new Vector2(64f, 5f));   // about 2.4 m a repeat (one u = 154 m across, one v = 12 m along)
            Rp.SetBaseMap(quiltMat, QuiltTexture());
        }
        int n = Mathf.CeilToInt(Layout.Half * 1.5f / Block);
        float cu, cv; WorldShape.ToQuilt(Layout.Center.x, Layout.Center.z, out cu, out cv);
        int bu0 = Mathf.FloorToInt(cu / Block), bv0 = Mathf.FloorToInt(cv / Block);
        for (int i = -n; i <= n; i++)
            for (int j = -n; j <= n; j++)
            {
                int bu = bu0 + i, bv = bv0 + j;
                Vector3 c = WorldShape.FromQuilt((bu + 0.5f) * Block, (bv + 0.5f) * Block);
                if (!Layout.InWorld(c, 60f) || Shape.LagoonDepth(c.x, c.z) > 60f) continue;
                AddChunk(new Chunk { name = "Quilt", c = c, near = QuiltReach, build = t => QuiltBlock(t, bu, bv, c) });
            }
    }

    /// <summary>Is this on (or beside) a parcel nobody has bought yet?</summary>
    public bool LandFree(Vector3 q)
    {
        foreach (var p in Layout.Pois)
            if (p.kind == PoiKind.Land && (p.pos.x - q.x) * (p.pos.x - q.x) + (p.pos.z - q.z) * (p.pos.z - q.z) < (p.radius + 8f) * (p.radius + 8f)) return WorldLand.Instance == null || !WorldLand.Instance.Owned(p.parcel);
        return true;
    }

    /// <summary>May a field crop of the quilt stand here?</summary>
    public bool CropGround(Vector3 q) => Layout.InWorld(q, -30f) && !Layout.InCore(q, 12f) && Shape.CanalDistance(q.x, q.z) > 28.5f && Shape.LineEdge(q.x, q.z, WorldPlan.LineKind.Rail) > 4.5f && Shape.Built(q.x, q.z) < 0.12f && !InOrchard(q);

    // One block: 16 strips, each a carpet of 5 x 5 m cells, cut cleanly where a road, a yard or water is.
    private IEnumerator QuiltBlock(Transform parent, int bu, int bv, Vector3 c)
    {
        const int A = 4, B = 16; const float inset = 0.8f;
        bool turned = WorldShape.Turned(bu, bv); float y0 = BaseY;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>(); var ok = new bool[A + 1, B + 1];
        var poly = new List<Vector2>(); var cut = new List<bool>();
        for (int s = 0; s < 16; s++)
        {
            float a0 = (s % 8) * 20f, b0 = (s / 8) * 80f;
            // strip coordinates: x = 0..1 across, y = 0..1 along
            System.Func<Vector2, Vector3> at = q => { float a = Mathf.Lerp(inset, 20f - inset, q.x), b = Mathf.Lerp(inset, 80f - inset, q.y); return turned ? WorldShape.FromQuilt(bu * Block + b0 + b, bv * Block + a0 + a) : WorldShape.FromQuilt(bu * Block + a0 + a, bv * Block + b0 + b); };
            Vector3 mid = at(new Vector2(0.5f, 0.5f)); float edge; int crop = Shape.FieldAt(mid.x, mid.z, out edge); float h = CropHeight(crop) * 0.56f;
            if (h <= 0f) continue;
            bool any = false;
            for (int i = 0; i <= A; i++) for (int k = 0; k <= B; k++) if (ok[i, k] = CropGround(at(new Vector2(i / (float)A, k / (float)B)))) any = true;
            if (!any) { yield return null; continue; }
            int column = crop == WorldShape.Wheat && (greenWheat || !WorldShape.Early(mid.x, mid.z)) ? WorldShape.Rice : crop;   // wheat turns gold strip by strip in spring
            float u0 = column / 8f + 0.004f, uw = 0.117f, wave = mid.x * 0.13f + mid.z * 0.07f;
            // the carpet runs down to its border, so a field has no step where the plants begin
            System.Func<Vector2, float> bank = q =>
            {
                float i = q.x * A, k = q.y * B; int gi = Mathf.RoundToInt(i), gk = Mathf.RoundToInt(k); if (q.x < 0.001f || q.x > 0.999f || q.y < 0.001f || q.y > 0.999f) return 0.3f;
                return Mathf.Abs(i - gi) < 0.001f && Mathf.Abs(k - gk) < 0.001f && ok[gi, gk] ? 1f : 0.3f;   // points between the cells' corners lie on a cut
            };
            System.Func<Vector2, bool, int> put = (q, top) =>
            {
                Vector3 w = at(q); w.y = TerrainY(w) + (top ? h * bank(q) * (0.88f + 0.24f * Mathf.PerlinNoise(w.x * 0.21f, w.z * 0.21f)) : -0.1f);
                v.Add(new Vector3(w.x - c.x, w.y - y0, w.z - c.z)); uv.Add(new Vector2(u0 + uw * q.x, q.y * B * 0.41f + wave + (top ? 0f : 0.12f))); return v.Count - 1;
            };
            for (int i = 0; i < A; i++)
            {
                for (int k = 0; k < B; k++)
                {
                    int n = (ok[i, k] ? 1 : 0) + (ok[i, k + 1] ? 1 : 0) + (ok[i + 1, k + 1] ? 1 : 0) + (ok[i + 1, k] ? 1 : 0);
                    if (n == 0) continue;
                    // the cell's outline, cut where the field ends (cut[e] = the side from corner e on needs a wall)
                    poly.Clear(); cut.Clear();
                    for (int e = 0; e < 4; e++)
                    {
                        int i0 = i + (e >= 2 ? 1 : 0), k0 = k + (e == 1 || e == 2 ? 1 : 0), i1 = i + (e == 1 || e == 2 ? 1 : 0), k1 = k + (e < 2 ? 1 : 0);
                        Vector2 p0 = new Vector2(i0 / (float)A, k0 / (float)B), p1 = new Vector2(i1 / (float)A, k1 / (float)B);
                        bool rim = e == 0 && i == 0 || e == 1 && k == B - 1 || e == 2 && i == A - 1 || e == 3 && k == 0;
                        if (ok[i0, k0]) { poly.Add(p0); cut.Add(rim); }
                        if (ok[i0, k0] != ok[i1, k1])
                        {
                            Vector2 yes = ok[i0, k0] ? p0 : p1, no = ok[i0, k0] ? p1 : p0;
                            for (int r = 0; r < 6; r++) { Vector2 m = (yes + no) * 0.5f; if (CropGround(at(m))) yes = m; else no = m; }
                            poly.Add(yes); cut.Add(ok[i0, k0] || rim);
                        }
                    }
                    if (poly.Count < 3) continue;
                    int first = v.Count; foreach (var q in poly) put(q, true);
                    for (int e = 2; e < poly.Count; e++) Tri(v, t, first, first + e - 1, first + e, Vector3.up);
                    Vector2 centre = Vector2.zero; foreach (var q in poly) centre += q * (1f / poly.Count);
                    for (int e = 0; e < poly.Count; e++)
                    {
                        if (!cut[e]) continue; Vector2 q0 = poly[e], q1 = poly[(e + 1) % poly.Count];
                        Vector3 outward = at((q0 + q1) * 0.5f) - at(centre); int w = put(q0, false); put(q0, true); put(q1, true); put(q1, false);
                        Tri(v, t, w, w + 1, w + 2, outward); Tri(v, t, w, w + 2, w + 3, outward);
                    }
                }
                yield return null;
            }
        }
        if (t.Count == 0) yield break;
        var mesh = ProcMesh.Finish("Quilt", v, t); mesh.SetUVs(0, uv);
        var tan = new Vector4[v.Count]; for (int i = 0; i < tan.Length; i++) tan[i] = new Vector4(1f, 0f, 0f, -1f); mesh.tangents = tan;   // for the leaf normals
        var go = new GameObject("Crops"); go.transform.SetParent(parent, false); go.transform.position = new Vector3(c.x, y0, c.z);
        go.AddComponent<MeshFilter>().sharedMesh = mesh; var r2 = go.AddComponent<MeshRenderer>(); r2.sharedMaterial = quiltMat;
        r2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.AddComponent<MeshOwner>().mesh = mesh;
    }

    // A triangle facing the given way.
    private static void Tri(List<Vector3> v, List<int> t, int a, int b, int c, Vector3 facing)
    {
        bool turn = Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), facing) < 0f; t.Add(a); t.Add(turn ? c : b); t.Add(turn ? b : c);
    }

    // Eight columns, one per crop: 18 m of strip across (its rows), 12 m along, repeating.
    private Texture2D QuiltTexture()
    {
        const int W = 1024, H = 256, C = W / 8;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "Crop quilt", wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
        // the shaded leaf mass and soil between the plants: darker than the leaves that stand in it
        var leaf = new[] { new Color(0.24f, 0.37f, 0.13f), new Color(0.7f, 0.57f, 0.28f), new Color(0.38f, 0.3f, 0.2f), new Color(0.27f, 0.43f, 0.18f), new Color(0.21f, 0.34f, 0.14f), new Color(0.38f, 0.5f, 0.18f), new Color(0.22f, 0.37f, 0.12f), new Color(0.31f, 0.45f, 0.17f) };
        var rows = new[] { 0f, 40f, 0f, 16f, 14f, 0f, 22f, 12f }; var gap = new[] { 0f, 0.1f, 0f, 0.55f, 0.35f, 0f, 0.4f, 0.45f };
        var soil = new Color(0.3f, 0.23f, 0.15f); var px = new Color[W * H]; var rnd = new System.Random(5);
        for (int x = 0; x < W; x++)
        {
            int c = x / C; float a = (x % C + 0.5f) / C, row = rows[c] > 0f ? 0.5f - 0.5f * Mathf.Cos(a * rows[c] * Mathf.PI * 2f) : 1f;
            for (int y = 0; y < H; y++)
            {
                float yy = y / (float)H * 6.2832f, rag = Mathf.PerlinNoise(x * 0.19f + 3f, 8f + 5f * Mathf.Sin(yy) + 3f * Mathf.Cos(yy * 3f)), patch = Mathf.PerlinNoise(x * 0.035f + 20f, 4f + 1.6f * Mathf.Sin(yy));
                float cover = Mathf.Clamp01((row + rag * 0.5f - gap[c]) * 3f), n = 0.74f + 0.34f * rag + 0.18f * (patch - 0.5f) + 0.2f * ((float)rnd.NextDouble() - 0.5f);
                Color k = Color.Lerp(soil, leaf[c] * n, Mathf.Max(cover, gap[c] <= 0f ? 1f : 0.12f));
                if (c == WorldShape.Cotton && cover > 0.6f && rnd.NextDouble() < 0.09) k = new Color(0.93f, 0.92f, 0.86f);
                k.a = 1f; px[y * W + x] = k;
            }
        }
        tex.SetPixels(px); tex.Apply(true, false);
        // From afar the plants of GroundCover are gone: the smaller mips take on the light of their leaves, so the colour does not jump where they end.
        var small = px; int w = W, hh = H;
        for (int m = 1; m < tex.mipmapCount && w > 1 && hh > 1; m++)
        {
            var next = new Color[w / 2 * (hh / 2)]; for (int y = 0; y < hh / 2; y++) for (int x = 0; x < w / 2; x++) next[y * (w / 2) + x] = (small[y * 2 * w + x * 2] + small[y * 2 * w + x * 2 + 1] + small[(y * 2 + 1) * w + x * 2] + small[(y * 2 + 1) * w + x * 2 + 1]) * 0.25f;
            small = next; w /= 2; hh /= 2; float far = Mathf.Clamp01(m * 0.3f); if (w < 8) far = 1f; var lit = new Color[small.Length];
            for (int i = 0; i < lit.Length; i++) { int c = Mathf.Min(7, i % w * 8 / w); Color k = small[i]; Color to = c == WorldShape.Wheat ? new Color(k.r * 1.04f, k.g * 1.02f, k.b * 0.96f) : c == WorldShape.Fallow ? k : new Color(k.r * 1.22f + 0.01f, k.g * 1.3f + 0.015f, k.b * 1.2f); to.a = 1f; lit[i] = Color.Lerp(k, to, far); }
            tex.SetPixels(lit, m);
        }
        tex.Apply(false, false);
        return tex;
    }

    // ------------------------------------------------------------------ ditches beside the roads

    // The raised irrigation ditch (mesqa) of every Delta road: two earth banks and running water between them, left out at
    // junctions, yards and canals.
    private void BuildDitches()
    {
        var holder = new GameObject("Ditches").transform; holder.SetParent(root, false);
        var mat = MaxLook.WaterMaterial(); var earth = LookLibrary.Tinted(LookMat.Soil, new Color(1.5f, 1.35f, 1.1f)); var grass = LookLibrary.Tinted(LookMat.Grass, new Color(0.54f, 0.56f, 0.40f));
        foreach (var r in Layout.Roads)
        {
            if (r.inCore || r.ferry || r.Length < 60f) continue;
            float off = r.width * 0.5f + WorldLayout.Shoulder + 3f; var run = new List<Vector3>(); var road = r;
            Along(r.path, 5f, (p, d) =>
            {
                Vector3 q = p - Vector3.Cross(Vector3.up, d) * off; bool asphalt; float half;
                bool ok = Layout.InWorld(q, -40f) && !Layout.InCore(q, 6f) && Shape.CanalDistance(q.x, q.z) > 9f && Shape.RoadDistance(q, out asphalt, out half) > road.width * 0.5f + WorldLayout.Shoulder + 2.2f && ClearOfPlaces(q, 4f);
                if (ok && run.Count > 0 && Flat(run[run.Count - 1] - q).magnitude > 11f) ok = false;
                if (ok) { run.Add(q); if (run.Count < 60) return; }
                Ditch(holder, run, mat, earth, grass); var keep = ok ? run[run.Count - 1] : (Vector3?)null; run.Clear(); if (keep.HasValue) run.Add(keep.Value);
            });
            Ditch(holder, run, mat, earth, grass);
        }
    }

    private bool ClearOfPlaces(Vector3 q, float gap)
    {
        foreach (var p in Layout.Pois) if (p.kind != PoiKind.Farm && Flat(q - p.pos).magnitude < p.radius + gap) return false;
        foreach (var f in Layout.Fuels) if (Flat(q - f.pos).magnitude < FuelStations.PadRadius + gap) return false;
        foreach (var h in WorldPlan.Pads(Shape.Delta)) if (h.z > 0f && Flat(q - Layout.Center - new Vector3(h.x, 0f, h.y)).magnitude < h.z + gap) return false;
        return true;
    }

    private void Ditch(Transform holder, List<Vector3> run, Material water, Material earth, Material grass)
    {
        if (run.Count < 5) return;
        var hs = new List<float>(); foreach (var q in run) hs.Add(TerrainY(q));
        for (int k = 0; k < 2; k++) for (int i = 1; i + 1 < hs.Count; i++) hs[i] = (hs[i - 1] + hs[i] * 2f + hs[i + 1]) * 0.25f;   // water lies smooth
        Vector3 c = run[run.Count / 2]; c.y = 0f; var m = new WorldMesh();
        float[] o = { -2.1f, -1.35f, -1.05f, -0.7f, 0.7f, 1.05f, 1.35f, 2.1f }, y = { -0.12f, 0.42f, 0.45f, 0.05f, 0.05f, 0.45f, 0.42f, -0.12f };
        var last = new Vector3[8]; var row = new Vector3[8];
        var mud = LookLibrary.Tinted(LookMat.Soil, new Color(0.55f, 0.46f, 0.38f)) ?? earth;
        var stone = LookLibrary.Tinted(LookMat.Rock, new Color(0.8f, 0.76f, 0.68f)) ?? earth;
        var rnd = new System.Random(Mathf.RoundToInt(c.x * 13f + c.z));
        const int sub = 4;   // an earth bank dug by hand: a step every 1.25 m, no two the same
        int steps = (run.Count - 1) * sub;
        for (int j = 0; j <= steps; j++)
        {
            int i = Mathf.Min(j / sub, run.Count - 2); float t = j / (float)sub - i;
            Vector3 at = Vector3.Lerp(run[i], run[i + 1], t), d = Flat(run[i + 1] - run[i]).normalized, side = Vector3.Cross(Vector3.up, d);
            float level = Mathf.Lerp(hs[i], hs[i + 1], t), end = j == 0 || j == steps ? 0.1f : 1f;
            for (int k = 0; k < 8; k++)
            {
                float a = Mathf.PerlinNoise(at.x * 0.23f + k * 3.1f, at.z * 0.23f), b = Mathf.PerlinNoise(at.x * 0.61f, at.z * 0.61f + k * 1.7f);
                bool outer = k < 2 || k > 5, mouth = k == 3 || k == 4;
                float off = o[k] * (mouth ? 1f : outer ? 0.7f + a * 0.75f : 0.88f + a * 0.3f);
                row[k] = at + side * off - c;
                row[k].y = k == 0 || k == 7 ? TerrainY(at + side * off) + y[k] : level + (y[k] + (mouth ? 0f : (b - 0.5f) * 0.4f)) * end;
            }
            if (j > 0) for (int k = 0; k < 7; k++)
            {
                bool green = Mathf.PerlinNoise(at.x * 0.13f + k * 2f, at.z * 0.13f) > 0.52f;
                m.AddQuad(k >= 2 && k <= 4 ? mud : (k == 0 || k == 6) && green ? grass : earth, last[k], row[k], row[k + 1], last[k + 1]);
            }
            if (rnd.Next(4) == 0)
            {   // a stone on the bank
                int k = rnd.Next(2) == 0 ? 1 : 5; float s = 0.07f + (float)rnd.NextDouble() * 0.16f;
                Vector3 q = Vector3.Lerp(row[k], row[k + 1], (float)rnd.NextDouble()), top = q + new Vector3((float)rnd.NextDouble() * s, s * 0.8f, 0f);
                Vector3 e = q + d * s * 1.3f, f = q + side * s, g = q - d * s, h = q - side * s * 0.8f;
                m.AddTri(stone, e, top, f); m.AddTri(stone, f, top, g); m.AddTri(stone, g, top, h); m.AddTri(stone, h, top, e);
            }
            var swap = last; last = row; row = swap;
        }
        var go = new GameObject("Ditch"); go.transform.SetParent(holder, false); go.transform.position = c;
        m.Emit(go.transform, "Ditch bank", false);
        // reeds and rough grass in clumps, bare earth between them
        var tufts = FoliageGrass.Ensure();
        for (int i = 1; i < run.Count; i++)
        {
            Vector3 side = Vector3.Cross(Vector3.up, Flat(run[i] - run[i - 1]).normalized);
            for (int clump = 0; clump < 3; clump++)
            {
                float t = (float)rnd.NextDouble(), s = rnd.Next(2) == 0 ? 1f : -1f, off = 0.95f + (float)rnd.NextDouble() * 1.1f;
                bool reeds = off < 1.35f;
                for (int k = 0; k < 7 && tufts.InstanceCount < 70000; k++)
                {
                    float o1 = off + (float)rnd.NextDouble() * 0.4f - 0.2f;
                    Vector3 p = Vector3.Lerp(run[i - 1], run[i], t) + side * (s * o1) + Flat(run[i] - run[i - 1]).normalized * ((float)rnd.NextDouble() * 0.8f - 0.4f);
                    p.y = Mathf.Lerp(Mathf.Lerp(hs[i - 1], hs[i], t) + 0.4f, TerrainY(p), Mathf.Clamp01((o1 - 1.35f) / 0.75f));
                    tufts.Add(p, rnd.Next(9) == 0, reeds ? 1.1f + (float)rnd.NextDouble() * 0.8f : 0.45f + (float)rnd.NextDouble() * 0.6f, rnd.Next());
                }
            }
        }
        var pts = run.GetRange(1, run.Count - 2); var ys = new List<float>(); for (int i = 1; i + 1 < hs.Count; i++) ys.Add(hs[i] + 0.3f);
        var strip = WaterLook.Strip(go.transform, pts, ys, 1.85f, 0.3f, water, "Water ditch");
        DitchMetres += run.Count * 5f; culled.Add((go, c, 520f));
    }

    // ------------------------------------------------------------------ hamlets, camps, herds

    /// <summary>Something of its own between the places: shapes and finished models at a spot of the map.</summary>
    private Transform Filler(Transform parent, string name, Vector3 at, float yaw, float view, System.Action<WorldPlaces.Ctx> make)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.SetPositionAndRotation(OnGround(at), Quaternion.Euler(0f, yaw, 0f));
        var gt = go.transform; var c = new WorldPlaces.Ctx { m = new WorldMesh(), cols = new List<WorldCollider>(), rnd = new System.Random(Mathf.RoundToInt(at.x * 7f + at.z)), delta = Shape.Delta, r = 30f, models = new List<PlaceModel>() };
        c.ground = q => TerrainY(gt.TransformPoint(q)) - gt.position.y;
        make(c);
        WorldSolids.Fill(c.m, c.cols, c.ground, c.doors, q => OnRoad(gt.TransformPoint(q))); c.m.Emit(gt, name, true); Colliders(go, c.cols); Models += PlaceModel.SpawnAll(gt, c.models);
        foreach (var l in c.lamps) LampSpots.Add(gt.TransformPoint(l));
        culled.Add((go, go.transform.position, view)); Fillers++;
        return gt;
    }

    private void BuildHamlets()
    {
        var holder = new GameObject("Hamlets").transform; holder.SetParent(root, false); int k = 0;
        foreach (var h in WorldPlan.DeltaHamlets)
        {
            Vector3 at = Layout.Center + new Vector3(h.x, 0f, h.y); at.y = 0f; Vector3 to = NearestRoad(at) - at; int n = k++;
            List<Vector3> found = null; var gt = Filler(holder, "Hamlet", at, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 1000f, c => { WorldPlaces.Hamlet(c, n); found = c.homes; }); Hamlets++; AddHomes(gt, "hamlet" + n, found);
            Herd(at, 40f, new Who("filler", 'm', 1f, 4f, 0f, 6f, 20f, 7f), new Who("filler", 'w', -3f, -9f, 0f, 6f, 19f, 6f), new Who("filler", 'B', 16f, 28f, 0f, 6f, 19f, 5f), new Who("filler", 'n', -2f, -3f, 0f, 5f, 19f, 6f), new Who("filler", 'n', 0f, -1f, 0f, 5f, 19f, 6f), new Who("filler", 'D', 5f, 8f, 90f, 6f, 20f, 1f));
        }
    }

    private Vector3 NearestRoad(Vector3 p)
    {
        float best = float.MaxValue; Vector3 at = p;
        foreach (var r in Layout.Roads) if (!r.inCore && !r.ferry) foreach (var q in r.path) { float d = Flat(q - p).sqrMagnitude; if (d < best) { best = d; at = q; } }
        at.y = p.y; return at;
    }

    private void Herd(Vector3 at, float r, params Who[] who)
    {
        var place = new GameObject("Herd").transform; place.SetParent(root, false); place.position = OnGround(at);
        var poi = new WorldPoi { id = "filler" + (int)(at.x * 3f + at.z), kind = PoiKind.Ezba, pos = at, radius = r }; var list = new List<Who>(who);
        AddChunk(new Chunk { name = "Life filler", c = at, near = r + 110f, build = t => Spawn(t, place, list, poi) });
    }

    // Delta: a family's buffalo and cow tethered on the clover beside the road, a donkey, egrets round them.
    private void BuildFieldLife()
    {
        var rnd = new System.Random(977); int made = 0;
        for (int i = 0; i < 900 && made < 26; i++)
        {
            Vector3 p = Anywhere(rnd); bool asphalt; float half, road = Shape.RoadDistance(p, out asphalt, out half), water = Shape.CanalDistance(p.x, p.z);
            if (road < 13f || road > 60f && water > 60f || !FreeSpot(p, 8f) || !ClearOfPlaces(p, 30f)) continue;
            made++; Fillers++;
            if (made % 3 == 0) Herd(p, 40f, new Who("filler", 'E', 0f, 0f, 0f, 6f, 18f, 9f), new Who("filler", 'E', 3f, 2f, 0f, 6f, 18f, 9f), new Who("filler", 'E', -3f, 4f, 0f, 6f, 18f, 9f), new Who("filler", 'E', 5f, -4f, 0f, 6f, 18f, 9f), new Who("filler", 'E', -5f, -2f, 0f, 6f, 18f, 9f), new Who("filler", 'm', 8f, 3f, 90f, 6f, 17f, 7f));
            else Herd(p, 40f, new Who("filler", 'B', 0f, 0f, 30f, 6f, 19f, 3f), new Who("filler", made % 2 == 0 ? 'B' : 'c', 5f, 3f, 80f, 6f, 19f, 3f), new Who("filler", 'D', -5f, 4f, 200f, 6f, 19f, 2f), new Who("filler", 'E', 2f, 5f, 0f, 6f, 18f, 7f), new Who("filler", 'E', -2f, -3f, 0f, 6f, 18f, 7f), new Who("filler", 'm', 4f, -4f, 330f, 6f, 18f, 4f));
        }
    }

    private void BuildWilds()
    {
        var holder = new GameObject("Wilds").transform; holder.SetParent(root, false); var rnd = new System.Random(4711); int camps = 0, herds = 0, rocks = 0;
        foreach (var k in WorldPlan.NajdCamps)
        {
            Vector3 p = Layout.Center + new Vector3(k.x, 0f, k.y); int n = camps++; Filler(holder, "Camp", p, k.z, 800f, c => WorldPlaces.Camp(c, n));
            Herd(p, 45f, new Who("filler", 'm', 2f, 8f, 180f, 6f, 23f, 3f), new Who("filler", 'C', -14f, 12f, 40f, 0f, 24f, 9f), new Who("filler", 'C', -18f, 8f, 90f, 0f, 24f, 9f), new Who("filler", 's', 16f, 14f, 0f, 0f, 24f, 8f), new Who("filler", 's', 18f, 17f, 0f, 0f, 24f, 8f), new Who("filler", 'g', 14f, 18f, 0f, 0f, 24f, 8f));
        }
        for (int i = 0; i < 900 && (herds < 12 || rocks < 64); i++)
        {
            Vector3 p = Anywhere(rnd); bool asphalt; float half, road = Shape.RoadDistance(p, out asphalt, out half); float slope = Slope(p, 7f);
            if (Shape.EdgeDistance(p.x, p.z) < 160f || !FreeSpot(p, 14f) || !ClearOfPlaces(p, 45f)) continue;
            // herds where the road sees them, boulders everywhere else
            if (herds < 12 && slope < 0.12f && road > 18f && road < 110f)
            {
                herds++; Fillers++;
                if (herds % 2 == 0)
                {   // Najdi sheep and Ardi goats with their herder and his dog
                    Herd(p, 45f, new Who("filler", 'm', 8f, -7f, 300f, 6f, 19f, 6f), new Who("filler", 'd', 9f, -4f, 0f, 6f, 19f, 9f), new Who("filler", 's', 0f, 0f, 20f, 6f, 19f, 9f), new Who("filler", 's', 3f, 2f, 70f, 6f, 19f, 9f), new Who("filler", 's', -3f, 3f, 10f, 6f, 19f, 9f), new Who("filler", 's', 1f, 6f, 340f, 6f, 19f, 9f), new Who("filler", 's', 5f, 6f, 200f, 6f, 19f, 9f), new Who("filler", 's', -5f, -2f, 120f, 6f, 19f, 9f), new Who("filler", 'g', -2f, 7f, 90f, 6f, 19f, 9f), new Who("filler", 'g', 6f, 1f, 30f, 6f, 19f, 9f));
                    continue;
                }
                Herd(p, 50f, new Who("filler", 'C', 0f, 0f, 20f, 0f, 24f, 16f), new Who("filler", 'C', 6f, 4f, 60f, 0f, 24f, 16f), new Who("filler", 'C', -5f, 7f, 300f, 0f, 24f, 16f), new Who("filler", 'C', 9f, -6f, 200f, 0f, 24f, 16f));
            }
            else if (rocks < 64 && Shape.RedSands(p.x, p.z) < 0.35f && road > 9f)
            { int n = rocks++; Filler(holder, "Boulders", p, (float)rnd.NextDouble() * 360f, 620f, c => WorldPlaces.Boulders(c, n)); }
        }
        // wheel tracks across the plain: pairs of pressed lines from the roads to the camps and beyond
        var rut = LookLibrary.Tinted(LookMat.Sand, new Color(0.84f, 0.79f, 0.73f));
        for (int i = 0; i < 26; i++)
        {
            Vector3 p = Anywhere(rnd), d = Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f) * Vector3.forward; if (i < camps && holder.childCount > i) p = holder.GetChild(i).position;
            var m = new WorldMesh(); var l = new List<Vector3>(); Vector3 q = Flat(p);
            for (int k = 0; k < 90; k++) { if (Shape.EdgeDistance(q.x, q.z) < 120f || Layout.InCore(q, 10f) || !ClearOfPlaces(q, 6f) || Shape.PlateauMask(q.x, q.z) > 0.1f) break; l.Add(q); d = Quaternion.Euler(0f, (Mathf.PerlinNoise(k * 0.13f, i * 3.1f) - 0.5f) * 9f, 0f) * d; q += d * 4f; }
            if (l.Count < 12) continue; Vector3 c0 = l[l.Count / 2];
            foreach (float s in new[] { -0.85f, 0.85f })
                for (int k = 1; k < l.Count; k++)
                {
                    Vector3 side = Vector3.Cross(Vector3.up, (l[k] - l[k - 1]).normalized), a = l[k - 1] + side * s, b = l[k] + side * s, w = side * 0.17f; Vector3[] f = { a - w, b - w, b + w, a + w };
                    for (int e = 0; e < 4; e++) { f[e].y = TerrainY(f[e]) + 0.025f; f[e] -= c0; }
                    m.AddQuad(rut, f[0], f[1], f[2], f[3]);
                }
            var go = new GameObject("Wheel tracks"); go.transform.SetParent(holder, false); go.transform.position = c0; m.Emit(go.transform, "Wheel tracks", false); culled.Add((go, c0, 420f));
        }
    }
}
