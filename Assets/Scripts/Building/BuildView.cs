using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Kit materials from the look library. A material asset Resources/Look/Materials/Building/&lt;name&gt; wins when it exists (dedicated brick, tile... textures).</summary>
public static class BuildMaterials
{
    private static readonly Dictionary<BMat, Material> cache = new Dictionary<BMat, Material>();
    private static readonly Material[] ghosts = new Material[3];
    private static float glow = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { cache.Clear(); ghosts[0] = ghosts[1] = ghosts[2] = null; glow = -1f; }

    /// <summary>Metres per texture repeat: 3 m is always a whole number of repeats, so modules join without a seam.</summary>
    public static float Tile(BMat m)
    {
        switch (m)
        {
            case BMat.PalmMat: case BMat.Thatch: case BMat.ClothRed: case BMat.ClothCream: case BMat.ClothBlack: return 0.3f;
            case BMat.Stone: return 3f;
            case BMat.Wood: case BMat.WoodDark: case BMat.WoodBlue: return 1f;
            default: return 1.5f;
        }
    }

    public static Material Get(BMat m)
    {
        if (cache.TryGetValue(m, out var mat) && mat != null) return mat;
        mat = Resources.Load<Material>("Look/Materials/Building/" + m);
        if (mat == null || mat.shader == null || !mat.shader.isSupported) mat = Default(m);
        cache[m] = mat;
        return mat;
    }

    private static Color C(float r, float g, float b) => new Color(r, g, b);

    private static Material Default(BMat m)
    {
        switch (m)
        {
            case BMat.Mud: return LookLibrary.Tinted(LookMat.Plaster, C(0.8f, 0.62f, 0.44f), 0.06f);
            case BMat.MudBrick: return LookLibrary.Tinted(LookMat.MudBrick, C(1f, 0.9f, 0.78f), 0.05f);
            case BMat.Stone: return LookLibrary.Tinted(LookMat.Rock, C(1f, 0.93f, 0.82f), 0.1f);
            case BMat.Limestone: return LookLibrary.Tinted(LookMat.Concrete, C(1f, 0.93f, 0.78f), 0.12f);
            case BMat.RedBrick: return LookLibrary.Tinted(LookMat.MudBrick, C(1f, 0.6f, 0.45f), 0.06f);
            case BMat.White: return LookLibrary.Tinted(LookMat.Plaster, C(0.98f, 0.96f, 0.91f), 0.08f);
            case BMat.PalmTrunk: return LookLibrary.Tinted(LookMat.PalmBark, C(1f, 0.9f, 0.78f), 0.06f);
            case BMat.PalmMat: return LookLibrary.Tinted(LookMat.Hessian, C(0.95f, 0.82f, 0.58f), 0.06f);
            case BMat.Reed: return LookLibrary.Tinted(LookMat.Plaster, C(0.76f, 0.63f, 0.38f), 0.14f);
            case BMat.Thatch: return LookLibrary.Tinted(LookMat.Hessian, C(0.78f, 0.66f, 0.42f), 0.05f);
            case BMat.Wood: return LookLibrary.Tinted(LookMat.Wood, C(1f, 0.9f, 0.76f), 0.14f);
            case BMat.WoodDark: return LookLibrary.Tinted(LookMat.Wood, C(0.62f, 0.45f, 0.32f), 0.18f);
            case BMat.WoodBlue: return LookLibrary.Tinted(LookMat.Plaster, C(0.22f, 0.46f, 0.6f), 0.22f);
            case BMat.Tile: return LookLibrary.Tinted(LookMat.Plaster, C(0.74f, 0.38f, 0.24f), 0.16f);
            case BMat.Clay: return LookLibrary.Tinted(LookMat.Plaster, C(0.7f, 0.46f, 0.32f), 0.1f);
            case BMat.ClothRed: return LookLibrary.Tinted(LookMat.Wool, C(0.62f, 0.1f, 0.09f), 0.04f);
            case BMat.ClothCream: return LookLibrary.Tinted(LookMat.Wool, C(0.96f, 0.88f, 0.72f), 0.04f);
            case BMat.ClothBlack: return LookLibrary.Tinted(LookMat.Wool, C(0.11f, 0.1f, 0.1f), 0.04f);
            case BMat.Bark: return LookLibrary.Tinted(LookMat.Bark, C(1f, 0.88f, 0.74f), 0.05f);
            case BMat.Gypsum: return LookLibrary.Tinted(LookMat.Plaster, C(0.9f, 0.86f, 0.78f), 0.42f);
            case BMat.Salt: return LookLibrary.Tinted(LookMat.Concrete, C(1f, 0.95f, 0.9f), 0.3f);
            case BMat.Soil: return LookLibrary.Get(LookMat.Soil);
            case BMat.Sand: return LookLibrary.Get(LookMat.Sand);
            case BMat.Iron: return Build.Mat(C(0.16f, 0.16f, 0.17f), 0.42f, 0.85f);
            case BMat.Brass: return Build.Mat(C(0.78f, 0.56f, 0.24f), 0.62f, 0.95f);
            case BMat.Water: return Build.Mat(C(0.06f, 0.12f, 0.13f), 0.95f);
            case BMat.Leaf: return Build.Mat(C(0.24f, 0.38f, 0.14f), 0.24f);
            case BMat.Ember: return Build.Mat(C(0.35f, 0.08f, 0.03f), 0.1f, 0f, C(2.2f, 0.55f, 0.1f));
            default: { var g = new Material(Build.Mat(C(1f, 0.82f, 0.5f), 0.4f, 0f, C(1.6f, 0.95f, 0.4f))); g.name = "Building lamp glass"; return g; }
        }
    }

    /// <summary>Lamp glass: a dim warm pane by day, bright at night (0..1).</summary>
    public static void SetGlow(float night)
    {
        night = Mathf.Clamp01(night);
        if (Mathf.Abs(night - glow) < 0.04f) return;
        glow = night;
        Rp.SetEmission(Get(BMat.Glow), C(1.6f, 0.95f, 0.4f) * Mathf.Lerp(0.25f, 2.4f, night));
    }

    /// <summary>See-through preview: green = fits, amber = comes down too / will change, red = not here. A clone of the shipped Glass material, so the transparent shader variant is always in the build.</summary>
    public static Material Ghost(int state)
    {
        var m = ghosts[state];
        if (m != null) return m;
        Color c = state == 0 ? new Color(0.35f, 0.95f, 0.5f, 0.42f) : state == 1 ? new Color(1f, 0.75f, 0.2f, 0.45f) : new Color(1f, 0.25f, 0.2f, 0.42f);
        m = new Material(LookLibrary.Get(LookMat.Glass)); m.name = "Build ghost " + state;
        Rp.SetColor(m, c); Rp.SetSmoothness(m, 0.1f); Rp.SetEmission(m, new Color(c.r, c.g, c.b) * 0.25f);
        ghosts[state] = m;
        return m;
    }
}

/// <summary>Optional modelled parts that replace the procedural ones by name (Resources/Models/... or the model catalog): build_wall_najd_1, build_wall_najd, build_wall_1, build_wall.</summary>
public static class BuildHero
{
    private static readonly Dictionary<string, GameObject> found = new Dictionary<string, GameObject>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => found.Clear();

    public static GameObject Find(PartDef d, int kit, int tier)
    {
        string k = kit == 0 ? "najd" : "delta", id = "build_" + d.id, key = id + "_" + k + "_" + tier;
        if (found.TryGetValue(key, out var g)) return g;
        foreach (var n in new[] { key, id + "_" + k, id + "_" + tier, id })
        {
            g = Resources.Load<GameObject>("Models/Mazraa/" + n);
            if (g == null) g = ModelCatalog.Load(n, out _);
            if (g != null) break;
        }
        found[key] = g;
        return g;
    }
}

/// <summary>
/// Draws the parts: everything within a 16 m square is joined into one mesh per material (plus one for small details,
/// hidden beyond DetailDistance) and one collision mesh, so 2,000 parts are some dozens of draw calls and no per-part
/// objects. A change rebuilds only the squares it touches, one per frame.
/// </summary>
public class BuildView
{
    public const float ChunkSize = 16f, DetailDistance = 70f;

    private class Chunk
    {
        public int x, z;
        public GameObject go;
        public readonly HashSet<BuildPiece> parts = new HashSet<BuildPiece>();
        public readonly List<Mesh> meshes = new List<Mesh>();
        public readonly List<MeshRenderer> detail = new List<MeshRenderer>();
        public readonly List<GameObject> heroes = new List<GameObject>();
        public bool dirty, detailOn = true;
        public int triangles;
        public Mesh collision;
    }

    private readonly BuildSite site;
    public readonly Transform Root;
    private readonly Dictionary<long, Chunk> chunks = new Dictionary<long, Chunk>();
    private readonly List<Chunk> dirty = new List<Chunk>();

    public BuildView(BuildSite s, Transform root) { site = s; Root = root; }

    public int Chunks => chunks.Count;
    public int Dirty => dirty.Count;
    public int Renderers { get { int n = 0; foreach (var c in chunks.Values) n += c.meshes.Count; return n; } }
    public int Triangles { get { int n = 0; foreach (var c in chunks.Values) n += c.triangles; return n; } }

    private Chunk At(Vector3 p, bool make)
    {
        int x = Mathf.FloorToInt(p.x / ChunkSize), z = Mathf.FloorToInt(p.z / ChunkSize);
        long k = ((long)x << 32) ^ (uint)z;
        if (!chunks.TryGetValue(k, out var c) && make) chunks[k] = c = new Chunk { x = x, z = z };
        return c;
    }
    private void Mark(Chunk c) { if (c != null && !c.dirty) { c.dirty = true; dirty.Add(c); } }

    /// <summary>A part came, went or changed: mark its square and the neighbours whose edges depend on it.</summary>
    public void Changed(BuildPiece p, bool? added)
    {
        var c = At(p.pos, added != false);
        if (c != null) { if (added == true) c.parts.Add(p); else if (added == false) c.parts.Remove(p); }
        Mark(c);
        if (added == null || p.def.type == PartClass.Prop || p.def.type == PartClass.WallProp) return;
        for (int i = 0; i < 4; i++) Mark(At(p.pos + new Vector3(i == 0 ? 3.2f : i == 1 ? -3.2f : 0f, 0f, i == 2 ? 3.2f : i == 3 ? -3.2f : 0f), false));
    }

    /// <summary>Rebuild up to n marked squares (nearest first would cost more than it gives: they are few).</summary>
    public int Rebuild(int n = 1)
    {
        int done = 0;
        while (done < n && dirty.Count > 0)
        {
            var c = dirty[dirty.Count - 1]; dirty.RemoveAt(dirty.Count - 1); c.dirty = false;
            Make(c); done++;
        }
        return done;
    }

    public void Clear()
    {
        foreach (var c in chunks.Values) Free(c);
        chunks.Clear(); dirty.Clear();
    }

    private static void Free(Chunk c)
    {
        foreach (var m in c.meshes) if (m != null) Object.Destroy(m);
        if (c.collision != null) Object.Destroy(c.collision);
        c.collision = null;
        c.meshes.Clear(); c.detail.Clear(); c.heroes.Clear(); c.triangles = 0;
        if (c.go != null) Object.Destroy(c.go);
        c.go = null;
    }

    // ------------------------------------------------------------------ joining

    private class Batch { public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public readonly List<Vector4> tan = new List<Vector4>(); public readonly List<Vector2> uv = new List<Vector2>(); public readonly List<int> t = new List<int>(); public void Clear() { v.Clear(); n.Clear(); tan.Clear(); uv.Clear(); t.Clear(); } }
    private static readonly Batch[] batches = new Batch[64];
    private static readonly List<BuildPiece> near = new List<BuildPiece>();

    /// <summary>Which neighbours change the shape of this part (see BuildModels.Get).</summary>
    public static int Shape(BuildSite site, BuildPiece p)
    {
        PartClass c = p.def.type;
        bool floor = c == PartClass.Foundation || c == PartClass.Slab || p.def.id == "roof_tile", wall = c == PartClass.Wall || c == PartClass.Parapet;
        if (!floor && !wall) return 0;
        near.Clear(); site.Near(p.pos, 3.3f, near);
        if (floor)
        {
            int free = 15;
            foreach (var o in near)
            {
                bool same = c == PartClass.Foundation ? o.def.type == PartClass.Foundation : o.def.type == PartClass.Slab || o.def.type == PartClass.Roof;
                if (!same || o == p || Mathf.Abs(o.pos.y - p.pos.y) > 0.05f) continue;
                var l = p.Local(o.pos);
                if (l.z > 2.8f && Mathf.Abs(l.x) < 0.3f) free &= ~1; else if (l.x > 2.8f && Mathf.Abs(l.z) < 0.3f) free &= ~2;
                else if (l.z < -2.8f && Mathf.Abs(l.x) < 0.3f) free &= ~4; else if (l.x < -2.8f && Mathf.Abs(l.z) < 0.3f) free &= ~8;
            }
            return free;
        }
        // walls: at a corner one of the two (the older) reaches around it, so no notch is left
        int s = 0;
        for (int e = 0; e < 2; e++)
        {
            Vector3 end = p.World(new Vector3(e == 0 ? -1.5f : 1.5f, 0f, 0f));
            bool straight = false, corner = false, mine = true;
            foreach (var o in near)
            {
                if (o == p || o.def.type != c || Mathf.Abs(o.pos.y - p.pos.y) > 0.1f) continue;
                bool meets = (o.World(new Vector3(-1.5f, 0, 0)) - end).sqrMagnitude < 0.02f || (o.World(new Vector3(1.5f, 0, 0)) - end).sqrMagnitude < 0.02f;
                if (!meets) continue;
                float d = Mathf.Abs(Mathf.DeltaAngle(o.yaw, p.yaw));
                if (d < 20f || d > 160f) straight = true; else { corner = true; if (o.uid < p.uid) mine = false; }
            }
            if (corner && !straight && mine) s |= 1 << e;
        }
        return s;
    }

    private static void Add(BuildPiece p, PartMesh mesh, Vector3 origin, List<Vector3> cv, List<int> ct)
    {
        float a = p.yaw * Mathf.Deg2Rad, sn = Mathf.Sin(a), cs = Mathf.Cos(a);
        float ox = p.pos.x - origin.x, oy = p.pos.y - origin.y, oz = p.pos.z - origin.z;
        foreach (var s in mesh.subs)
        {
            int k = (int)s.mat * 2 + (s.detail ? 1 : 0);
            var b = batches[k] ?? (batches[k] = new Batch());
            int first = b.v.Count; float tile = 1f / BuildMaterials.Tile(s.mat);
            for (int i = 0; i < s.v.Count; i++)
            {
                Vector3 v = s.v[i], n = s.n[i];
                b.v.Add(new Vector3(ox + v.x * cs + v.z * sn, oy + v.y, oz - v.x * sn + v.z * cs));
                b.n.Add(new Vector3(n.x * cs + n.z * sn, n.y, -n.x * sn + n.z * cs));
                b.uv.Add(s.uv[i] * tile);
                // tangent of the box projection: u runs along z on side faces, else along x
                float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
                bool alongZ = ax > ay && ax >= az; Vector3 t = alongZ ? Vector3.forward : Vector3.right, up = ay >= ax && ay >= az ? Vector3.forward : Vector3.up;
                float hand = Vector3.Dot(Vector3.Cross(n, t), up) < 0f ? -1f : 1f;
                b.tan.Add(new Vector4(t.x * cs + t.z * sn, 0f, -t.x * sn + t.z * cs, hand));
            }
            for (int i = 0; i < s.t.Count; i++) b.t.Add(first + s.t[i]);
        }
        if (cv == null) return;
        int c0 = cv.Count;
        foreach (var v in mesh.cv) cv.Add(new Vector3(ox + v.x * cs + v.z * sn, oy + v.y, oz - v.x * sn + v.z * cs));
        foreach (var t in mesh.ct) ct.Add(c0 + t);
    }

    public static PartMesh MeshOf(BuildSite site, BuildPiece p) => BuildModels.Get(p.def, p.kit, p.tier, site != null ? Shape(site, p) : 15, p.ext);

    private static Mesh ToMesh(Batch b, string name)
    {
        var m = new Mesh { name = name };
        if (b.v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
        m.SetVertices(b.v); m.SetNormals(b.n); m.SetTangents(b.tan); m.SetUVs(0, b.uv); m.SetTriangles(b.t, 0);
        m.RecalculateBounds();
        return m;
    }

    private void Make(Chunk c)
    {
        Free(c);
        if (c.parts.Count == 0) { chunks.Remove(((long)c.x << 32) ^ (uint)c.z); return; }
        Vector3 origin = new Vector3((c.x + 0.5f) * ChunkSize, 0f, (c.z + 0.5f) * ChunkSize);
        foreach (var p in c.parts) { origin.y = p.pos.y; break; }
        c.go = new GameObject("Built " + c.x + " " + c.z);
        c.go.transform.SetParent(Root, false);
        c.go.transform.position = origin;
        var cv = new List<Vector3>(); var ct = new List<int>();
        foreach (var p in c.parts)
        {
            var mesh = MeshOf(site, p);
            var hero = BuildHero.Find(p.def, p.kit, p.tier);
            if (hero == null) { Add(p, mesh, origin, cv, ct); continue; }
            var g = Object.Instantiate(hero, c.go.transform, false);
            g.transform.SetPositionAndRotation(p.pos, p.Rot);
            Build.FixPinkMaterials(g);
            foreach (var col in g.GetComponentsInChildren<Collider>(true)) Object.Destroy(col);
            c.heroes.Add(g);
            AddCollision(p, mesh, origin, cv, ct);
        }
        for (int k = 0; k < batches.Length; k++)
        {
            var b = batches[k];
            if (b == null || b.t.Count == 0) continue;
            bool small = (k & 1) == 1; var mat = (BMat)(k >> 1);
            var go = new GameObject((small ? "Detail " : "") + mat);
            go.transform.SetParent(c.go.transform, false);
            var mesh = ToMesh(b, go.name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = BuildMaterials.Get(mat);
            r.shadowCastingMode = small && mat != BMat.Thatch ? ShadowCastingMode.Off : ShadowCastingMode.On;
            c.meshes.Add(mesh); c.triangles += b.t.Count / 3;
            if (small) { c.detail.Add(r); r.enabled = c.detailOn; }
            b.Clear();
        }
        if (ct.Count > 0)
        {
            var cm = new Mesh { name = "Built collision" };
            if (cv.Count > 65000) cm.indexFormat = IndexFormat.UInt32;
            cm.SetVertices(cv); cm.SetTriangles(ct, 0); cm.RecalculateBounds();
            c.go.AddComponent<MeshCollider>().sharedMesh = cm;
            c.collision = cm;
        }
    }

    private static void AddCollision(BuildPiece p, PartMesh mesh, Vector3 origin, List<Vector3> cv, List<int> ct)
    {
        int c0 = cv.Count;
        foreach (var v in mesh.cv) cv.Add(p.World(v) - origin);
        foreach (var t in mesh.ct) ct.Add(c0 + t);
    }

    /// <summary>Small details only near the camera (call twice a second).</summary>
    public void Cull(Vector3 eye)
    {
        foreach (var c in chunks.Values)
        {
            float dx = Mathf.Max(0f, Mathf.Abs(eye.x - (c.x + 0.5f) * ChunkSize) - ChunkSize * 0.5f), dz = Mathf.Max(0f, Mathf.Abs(eye.z - (c.z + 0.5f) * ChunkSize) - ChunkSize * 0.5f);
            float lim = c.detailOn ? DetailDistance + 6f : DetailDistance;   // no flicker on the border
            bool on = dx * dx + dz * dz < lim * lim;
            if (on == c.detailOn) continue;
            c.detailOn = on;
            foreach (var r in c.detail) if (r != null) r.enabled = on;
        }
    }

    /// <summary>One mesh for a set of parts in one material (previews, door leaves), relative to pose zero.</summary>
    public static Mesh Single(List<BuildPiece> parts, System.Func<BuildPiece, PartMesh> meshOf, float grow = 0f)
    {
        var b = new Batch();
        foreach (var p in parts) foreach (var s in meshOf(p).subs)
        {
            int first = b.v.Count;
            for (int i = 0; i < s.v.Count; i++) b.v.Add(p.World(s.v[i] + s.n[i] * grow));
            foreach (var n in s.n) b.n.Add(p.Rot * n);
            for (int i = 0; i < s.v.Count; i++) { b.uv.Add(s.uv[i]); b.tan.Add(new Vector4(1, 0, 0, 1)); }
            foreach (var t in s.t) b.t.Add(first + t);
        }
        return ToMesh(b, "Build preview");
    }

    private static readonly Dictionary<PartMesh, List<KeyValuePair<Material, Mesh>>> shared = new Dictionary<PartMesh, List<KeyValuePair<Material, Mesh>>>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => shared.Clear();

    /// <summary>A separate object from part data, one renderer per material; the meshes are shared between copies (door leaves).</summary>
    public static GameObject Object3D(PartMesh mesh, Transform parent, string name)
    {
        var root = new GameObject(name);
        root.transform.SetParent(parent, false);
        if (!shared.TryGetValue(mesh, out var l))
        {
            shared[mesh] = l = new List<KeyValuePair<Material, Mesh>>();
            Add(new BuildPiece { pos = Vector3.zero }, mesh, Vector3.zero, null, null);
            for (int k = 0; k < batches.Length; k++)
            {
                var b = batches[k];
                if (b == null || b.t.Count == 0) continue;
                l.Add(new KeyValuePair<Material, Mesh>(BuildMaterials.Get((BMat)(k >> 1)), ToMesh(b, name)));
                b.Clear();
            }
        }
        foreach (var kv in l)
        {
            var go = new GameObject("Leaf");
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = kv.Value;
            go.AddComponent<MeshRenderer>().sharedMaterial = kv.Key;
        }
        return root;
    }
}
