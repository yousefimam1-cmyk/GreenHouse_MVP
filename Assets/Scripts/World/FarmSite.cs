using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds what people would build on the plan (FarmPlan, LAYOUT.md): the gate with its wing walls, the gravel yard, the
/// machine sheds, painted bays with small sign posts, lanes and paths, the well's stone apron and trough, fuel tank and
/// silo, the market lay-by. Mud and gypsum in Najd, red brick and concrete on the Delta. Also settles the things other
/// systems build (hives, pond, boards...) into their slots, once each, and moves an old save's leftovers out of the way.
/// </summary>
[MazraaSystem(-94)]
public class FarmSite : MonoBehaviour
{
    public static FarmSite Instance { get; private set; }
    public int Built { get; private set; }
    public int Settled { get; private set; }
    private Transform root; private bool delta; private float settleUntil; private float tick;
    private readonly HashSet<int> done = new HashSet<int>();
    private const string VersionKey = "mazraa.layout";

    private void Awake()
    {
        Instance = this;
        FarmPlan.ApplyScene();
        if (FarmPlan.On && SaveData.GetInt(VersionKey, 0) < FarmPlan.Version)
        {
            // a farm saved on the old layout: the player and parked machines start again in free places
            foreach (var k in new[] { "x", "z", "yaw" }) SaveData.DeleteKey("mazraa.me." + k);
            foreach (Implement i in System.Enum.GetValues(typeof(Implement))) SaveData.DeleteKey(ImplementYard.PoseKey + i);
            SaveData.SetInt(VersionKey, FarmPlan.Version);
        }
    }
    private void OnDestroy() { if (Instance == this) Instance = null; }
    private void OnEnable() { GameEvents.RegionChanged += OnRegion; GameEvents.NewGameStarted += OnNew; }
    private void OnDisable() { GameEvents.RegionChanged -= OnRegion; GameEvents.NewGameStarted -= OnNew; }
    private void OnRegion(string id) { Rebuild(); }
    private void OnNew() { SaveData.SetInt(VersionKey, FarmPlan.Version); settleUntil = Time.time + 8f; }
    private void Start() { Rebuild(); Invoke(nameof(Measure), 3f); }
    /// <summary>Proof in the player log: where glass, beds and station of each greenhouse really are.</summary>
    private void Measure()
    {
        foreach (var g in FindObjectsByType<GreenhouseManager>(FindObjectsSortMode.None))
        {
            Bounds glass = new Bounds(g.transform.position, Vector3.zero); foreach (var r in g.GetComponentsInChildren<MeshRenderer>()) if (r.transform.parent == g.transform && r.GetComponent<Cropbed>() == null) { glass = r.bounds; break; }
            var bed = g.GetComponentInChildren<Cropbed>(); var st = g.GetComponentInChildren<ControllStation>(); float ty = FarmPlan.TerrainY(g.transform.position);
            Debug.Log($"[FarmSite] {g.name}: root {g.transform.position}, terrain y {ty:0.00}, glass {glass.min} .. {glass.max}, bed {(bed != null ? bed.transform.position.ToString() : "none")} inside {(bed != null && glass.Contains(bed.transform.position + Vector3.up * 0.3f))} above ground {(bed != null ? bed.transform.position.y - ty : 0f):0.00}, station {(st != null ? st.transform.position.ToString() : "none")}");
        }
    }

    public void Rebuild()
    {
        if (!FarmPlan.On) return;
        if (root != null) Destroy(root.gameObject);
        delta = Regions.CurrentId == "nile_delta";
        root = new GameObject("Farm Site").transform; root.SetParent(transform, false); root.position = Vector3.zero;
        try { Build(); } catch (System.Exception e) { Debug.LogWarning("[FarmSite] " + e.Message + "\n" + e.StackTrace); }
        settleUntil = Time.time + 8f;
    }

    private void Update()
    {
        if (!FarmPlan.On) return;   // things built later (a stand, a perch, a board) are settled when they appear
        tick -= Time.unscaledDeltaTime; if (tick > 0f) return; tick = Time.time > settleUntil ? 1f : 0.25f;
        SettleNow();
    }

    /// <summary>Things other systems built at their old spots go to their slots (each object once).</summary>
    public void SettleNow()
    {
        foreach (var kv in FarmPlan.Settle)
        {
            var g = GameObject.Find(kv.Key); if (g == null || g.transform.parent != null || !done.Add(g.GetInstanceID())) continue;
            var s = FarmPlan.Get(kv.Value); Vector3 old = g.transform.position, to = new Vector3(s.x, 0f, s.z); to.y = old.y + FarmPlan.TerrainY(to) - FarmPlan.TerrainY(old);   // same height over the terrain as where it was built
            g.transform.SetPositionAndRotation(to, Quaternion.Euler(0f, s.yaw, 0f)); Settled++;
            if (kv.Key == "Date Palms" || kv.Key == "Apiary") RealTrees(g.transform);
        }
        int b = 0;
        foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (t.parent != null || !t.name.StartsWith("Billboard ") || !done.Add(t.gameObject.GetInstanceID())) { if (t.parent == null && t.name.StartsWith("Billboard ")) b++; continue; }
            if (b < 4) { var s = FarmPlan.Get("bb" + b); t.SetPositionAndRotation(global::Build.OnGround(new Vector3(s.x, 0f, s.z)), Quaternion.Euler(0f, s.x < 0f ? 267f : 87f, 0f)); Settled++; }
            b++;
        }
    }

    // The prototype's stand-in trees (posts with green slabs, a ball on a stick) give way to the real palm and sidr.
    private void RealTrees(Transform t)
    {
        var rnd = new System.Random(7); var spots = new List<Vector3>(); bool sidr = false;
        foreach (var r in t.GetComponentsInChildren<Renderer>(true))
        {
            Transform x = r.transform; bool palm = false, crown = false;
            for (var p = x; p != null && p != t; p = p.parent) { if (p.name == "Palm") { palm = true; if (!spots.Contains(p.position)) spots.Add(p.position); } if (p.name.StartsWith("Sidr")) crown = true; }
            if (palm) r.enabled = false;
            if (crown) { r.enabled = false; if (!sidr) { sidr = true; var at = x.position; at.y = global::Build.GroundY(at); try { DesertProps.Sidr(t, at, rnd); } catch (System.Exception) { r.enabled = true; } } }
        }
        foreach (var p in spots) { try { DesertProps.DatePalm(t, global::Build.OnGround(p), rnd); } catch (System.Exception) { } }
    }

    // ------------------------------------------------------------------ building
    private WorldPlaces.Ctx c;
    private float G(float x, float z) => global::Build.GroundY(new Vector3(x, 0f, z));
    private Vector3 P(float x, float z, float y = 0f) => new Vector3(x, G(x, z) + y, z);
    private Material Wall => delta ? WorldPlaces.Brick : WorldPlaces.Mud;
    private Material Cap => delta ? WorldPlaces.Concrete : WorldPlaces.Gypsum;
    private static Material Line => WorldPlaces.Paint(0.9f, 0.88f, 0.8f, 0.2f);
    private static Material Yellow => WorldPlaces.Paint(0.92f, 0.72f, 0.12f, 0.2f);

    private Material Surface(string s)
    {
        switch (s)
        {
            case "gravel": return delta ? WorldPlaces.Dye(LookMat.Gravel, 0.55f, 0.5f, 0.44f) : WorldPlaces.Dye(LookMat.Gravel, 0.7f, 0.58f, 0.44f);
            case "stone": return WorldPlaces.Stone;
            case "asphalt": return WorldPlaces.Asphalt;
            case "dirt": return delta ? WorldPlaces.Dye(LookMat.Soil, 0.36f, 0.29f, 0.22f) : WorldPlaces.Dye(LookMat.Gravel, 0.72f, 0.56f, 0.4f);   // trodden sand, not grey
            default: return delta ? WorldPlaces.Dye(LookMat.Soil, 0.42f, 0.35f, 0.27f) : WorldPlaces.Dye(LookMat.Soil, 0.66f, 0.5f, 0.36f);
        }
    }

    private void Build()
    {
        c = new WorldPlaces.Ctx { m = new WorldMesh(), cols = new List<WorldCollider>(), rnd = new System.Random(58), delta = delta, r = 110f, models = new List<PlaceModel>(), ground = p => G(p.x, p.z) };
        foreach (var a in FarmPlan.Aprons) Pave(a.x0, a.z0, a.x1, a.z1, Surface(a.surface), a.surface == "stone" ? 0.07f : 0.045f);
        foreach (var w in FarmPlan.Ways) { if (w.id == "farm_road") continue; for (int i = 0; i + 1 < w.pts.Length; i++) Strip(w.pts[i], w.pts[i + 1], w.width, Surface(w.surface), w.drive ? 0.035f : 0.055f); }
        Gate(); Sheds(); Bays(); WellApron(); FuelAndSilo(); Market(); Lanes();
        var visual = new GameObject("Visual"); visual.transform.SetParent(root, false);
        c.m.Emit(visual.transform, "Site", true);
        foreach (var q in c.cols)
        {
            var h = new GameObject("Collider") { layer = DesertProps.PropLayer }; h.transform.SetParent(visual.transform, false); h.transform.localPosition = q.center; h.transform.localRotation = Quaternion.Euler(0f, q.yaw, 0f);
            h.AddComponent<BoxCollider>().size = q.size;
        }
        Built = c.cols.Count;
    }

    // Ground that follows the terrain: 4 m cells, a little above it.
    private void Pave(float x0, float z0, float x1, float z1, Material mat, float lift)
    {
        int nx = Mathf.Max(1, Mathf.CeilToInt((x1 - x0) / 4f)), nz = Mathf.Max(1, Mathf.CeilToInt((z1 - z0) / 4f));
        for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++)
        {
            float ax = Mathf.Lerp(x0, x1, i / (float)nx), bx = Mathf.Lerp(x0, x1, (i + 1) / (float)nx), az = Mathf.Lerp(z0, z1, j / (float)nz), bz = Mathf.Lerp(z0, z1, (j + 1) / (float)nz);
            c.m.AddQuad(mat, P(ax, az, lift), P(ax, bz, lift), P(bx, bz, lift), P(bx, az, lift));
        }
    }
    private void Strip(Vector3 a, Vector3 b, float width, Material mat, float lift)
    {
        Vector3 d = b - a; float len = d.magnitude; if (len < 0.1f) return; d = d * (1f / len); Vector3 n = new Vector3(-d.z, 0f, d.x) * (width * 0.5f); int k = Mathf.Max(1, Mathf.CeilToInt(len / 4f));
        for (int i = 0; i < k; i++)
        {
            Vector3 p = a + d * (len * i / k), q = a + d * (len * (i + 1) / k);
            c.m.AddQuad(mat, P(p.x - n.x, p.z - n.z, lift), P(q.x - n.x, q.z - n.z, lift), P(q.x + n.x, q.z + n.z, lift), P(p.x + n.x, p.z + n.z, lift));
        }
    }
    private void Box(float x, float y, float z, float w, float h, float d, Material mat, float yaw = 0f) => c.m.Box(P(x, z, y), new Vector3(w, h, d), Quaternion.Euler(0f, yaw, 0f), mat);
    private void Solid(float x, float z, float w, float h, float d, float yaw = 0f) => c.cols.Add(new WorldCollider(P(x, z, h * 0.5f), new Vector3(w, h, d), yaw));
    private void WallRun(float ax, float az, float bx, float bz, float h = 2f)
    {
        float len = Mathf.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az)); int n = Mathf.Max(1, Mathf.RoundToInt(len / 4f)); bool alongX = Mathf.Abs(bx - ax) > Mathf.Abs(bz - az);
        for (int i = 0; i < n; i++)
        {
            float t = (i + 0.5f) / n, x = Mathf.Lerp(ax, bx, t), z = Mathf.Lerp(az, bz, t), l = len / n + 0.02f;
            Box(x, -0.3f, z, alongX ? l : 0.4f, h + 0.3f, alongX ? 0.4f : l, Wall); Box(x, h, z, alongX ? l : 0.54f, 0.12f, alongX ? 0.54f : l, Cap);
        }
        Solid((ax + bx) * 0.5f, (az + bz) * 0.5f, alongX ? len : 0.45f, h, alongX ? 0.45f : len);
    }
    private void Rail(float ax, float az, float bx, float bz, Material mat)
    {
        float len = Mathf.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az)); int n = Mathf.Max(1, Mathf.RoundToInt(len / 2.5f)); float yaw = Mathf.Atan2(bx - ax, bz - az) * Mathf.Rad2Deg;
        for (int i = 0; i <= n; i++) Box(Mathf.Lerp(ax, bx, i / (float)n), 0f, Mathf.Lerp(az, bz, i / (float)n), 0.1f, 1.15f, 0.1f, mat);
        for (int i = 0; i < n; i++) { float t = (i + 0.5f) / n; foreach (float y in new[] { 0.35f, 0.7f, 1.02f }) c.m.Box(P(Mathf.Lerp(ax, bx, t), Mathf.Lerp(az, bz, t), y), new Vector3(0.05f, 0.07f, len / n), Quaternion.Euler(0f, yaw, 0f), mat); }
        Solid((ax + bx) * 0.5f, (az + bz) * 0.5f, 0.12f, 1.15f, len, yaw);
    }
    private void Pier(float x, float z, float h = 3f)
    {
        WorldPlaces.Taper(c.m, P(x, z, -0.3f), 0.95f, 0.95f, h + 0.3f, delta ? 0f : 0.08f, Quaternion.identity, Wall); Box(x, h, z, 1.05f, 0.18f, 1.05f, Cap);
        if (!delta) c.m.Cone(P(x, z, h + 0.18f), 0.5f, 0.55f, 4, Cap);
        Solid(x, z, 0.95f, h, 0.95f);
    }
    /// <summary>A small sign post people would put up: one post, one board (no glow, no beam).</summary>
    private void SignPost(float x, float z, float yaw, string text, Material board)
    {
        Box(x, 0f, z, 0.09f, 2.1f, 0.09f, WorldPlaces.SteelDark); Box(x, 1.45f, z, 1.15f, 0.55f, 0.05f, board, yaw);
        Solid(x, z, 0.2f, 2.1f, 0.2f);
        var holder = new GameObject("Sign " + text).transform; holder.SetParent(root, false); holder.position = P(x, z, 1.72f); holder.rotation = Quaternion.Euler(0f, yaw, 0f);
        var l = global::Build.Label(holder, new Vector3(0f, 0f, -0.04f), text, 1.5f, Color.white);
        if (l != null) { var bb = l.GetComponent<Billboard>(); if (bb != null) Destroy(bb); l.transform.localRotation = Quaternion.identity; }
    }

    private void Gate()
    {
        float z = FarmPlan.GateZ;
        foreach (float s in new[] { -1f, 1f })
        {
            Pier(s * 4.6f, z, 3.2f); WallRun(s * 5.1f, z, s * 26f, z); Pier(s * 26.4f, z, 2.4f);
            // the leaf stands open, back against its wall
            for (int i = 0; i < 9; i++) Box(s * (5.2f + i * 0.46f), 0.15f, z - 0.55f, 0.07f, 1.75f, 0.07f, WorldPlaces.Door(0));
            foreach (float y in new[] { 0.25f, 1.05f, 1.8f }) Box(s * 7.05f, y, z - 0.55f, 4.1f, 0.09f, 0.09f, WorldPlaces.Door(0));
        }
        WallRun(FarmPlan.YardX0 - 0.4f, z, FarmPlan.YardX0 - 0.4f, FarmPlan.YardZ1 + 0.5f);   // the sheds' end walls turn the corner and end at a pier
        WallRun(26.4f, z, 26.4f, FarmPlan.YardZ1 + 0.5f); Pier(FarmPlan.YardX0 - 0.4f, FarmPlan.YardZ1 + 0.2f, 2.4f); Pier(26.4f, FarmPlan.YardZ1 + 0.2f, 2.4f);
        var sgn = FarmPlan.Get("farm_sign");
        Box(sgn.x - 1f, 0f, sgn.z, 0.14f, 2.6f, 0.14f, WorldPlaces.Trunk); Box(sgn.x + 1f, 0f, sgn.z, 0.14f, 2.6f, 0.14f, WorldPlaces.Trunk); Box(sgn.x, 1.6f, sgn.z, 2.3f, 0.9f, 0.08f, WorldPlaces.Paint(0.16f, 0.36f, 0.22f));
        Solid(sgn.x, sgn.z, 2.3f, 2.6f, 0.2f);
        var holder = new GameObject("Farm name").transform; holder.SetParent(root, false); holder.position = P(sgn.x, sgn.z, 2.05f); holder.rotation = Quaternion.Euler(0f, 180f, 0f);
        var l = global::Build.Label(holder, new Vector3(0f, 0f, -0.07f), "Your farm", 2.2f, Color.white);
        if (l != null) { var bb = l.GetComponent<Billboard>(); if (bb != null) Destroy(bb); l.transform.localRotation = Quaternion.identity; }
    }

    // Open-fronted machine sheds against the gate wall: posts between the bays, a tin roof falling to the back.
    private void Sheds()
    {
        var roof = delta ? WorldPlaces.Paint(0.5f, 0.2f, 0.16f, 0.4f) : WorldPlaces.Paint(0.62f, 0.6f, 0.56f, 0.45f); var post = WorldPlaces.SteelDark;
        foreach (float s in new[] { -1f, 1f })
        {
            float x0 = s < 0f ? -24f : 4f, x1 = x0 + 20f, zf = 50.6f, zb = FarmPlan.GateZ - 0.3f;
            for (int i = 0; i <= 5; i++) { float x = x0 + i * 4f; Box(x, 0f, zf, 0.16f, 4.3f, 0.16f, post); Solid(x, zf, 0.2f, 4.3f, 0.2f); Box(x, 3.5f, (zf + zb) * 0.5f, 0.1f, 0.14f, zb - zf, post); }
            c.m.Box(P((x0 + x1) * 0.5f, (zf + zb) * 0.5f, 3.95f), new Vector3(20.6f, 0.08f, zb - zf + 1.2f), Quaternion.Euler(6f, 0f, 0f), roof);
            Box((x0 + x1) * 0.5f, 4.2f, zf, 20.4f, 0.16f, 0.12f, post);
            for (int i = 0; i < 5; i++) Box(x0 + 2f + i * 4f, 0.05f, 51.2f, 3.3f, 0.02f, 0.12f, Line);   // bay line at the shed mouth
        }
    }

    private void Outline(FarmPlan.Slot s, Material mat, bool hatch)
    {
        var q = Quaternion.Euler(0f, s.yaw, 0f); System.Func<float, float, Vector3> at = (lx, lz) => { Vector3 w = q * new Vector3(lx, 0f, lz); return P(s.x + w.x, s.z + w.z, 0.055f); };
        float hw = s.w * 0.5f, hd = s.d * 0.5f;
        c.m.Box(at(-hw, 0f), new Vector3(0.12f, 0.02f, s.d), q, mat); c.m.Box(at(hw, 0f), new Vector3(0.12f, 0.02f, s.d), q, mat);
        c.m.Box(at(0f, -hd), new Vector3(s.w, 0.02f, 0.12f), q, mat); if (hatch) c.m.Box(at(0f, hd), new Vector3(s.w, 0.02f, 0.12f), q, mat);
        if (hatch) for (float z = -hd + 1.5f; z < hd; z += 1.5f) c.m.Box(at(0f, z), new Vector3(s.w * 1.05f, 0.02f, 0.1f), q * Quaternion.Euler(0f, 35f, 0f), mat);
    }
    private void Bays()
    {
        var bay = FarmPlan.Get("bay"); Outline(bay, Yellow, true); Outline(FarmPlan.Get("tractor"), Line, false);
        SignPost(25.4f, 30f, 270f, "Loading bay", WorldPlaces.Paint(0.2f, 0.5f, 0.24f));
        // a low loading ramp at the head of the bay (crates are handed up from it)
        Box(24.6f, 0f, 27.4f, 1.6f, 0.5f, 2.2f, WorldPlaces.Concrete); Solid(24.6f, 27.4f, 1.6f, 0.5f, 2.2f);
        var m = FarmPlan.Get("market"); Outline(m, Yellow, true);
        SignPost(9.3f, 85.6f, 270f, "Market", WorldPlaces.Paint(0.75f, 0.5f, 0.1f));
    }

    private void WellApron()
    {
        var w = FarmPlan.Get("well");
        // stone drinking trough fed from the well, on the apron's south side
        float tx = w.x - 0.4f, tz = w.z - 2.2f;
        Box(tx, 0f, tz, 2.6f, 0.5f, 0.9f, WorldPlaces.Stone); Box(tx, 0.5f, tz, 2.3f, 0.02f, 0.62f, WorldPlaces.Paint(0.2f, 0.42f, 0.5f, 0.8f)); Solid(tx, tz, 2.6f, 0.5f, 0.9f);
        // kerb round the apron
        var a = FarmPlan.Aprons.Find(x => x.id == "well");
        Box((a.x0 + a.x1) * 0.5f, 0f, a.z0, a.x1 - a.x0, 0.14f, 0.16f, WorldPlaces.Stone); Box((a.x0 + a.x1) * 0.5f, 0f, a.z1, a.x1 - a.x0, 0.14f, 0.16f, WorldPlaces.Stone); Box(a.x1, 0f, (a.z0 + a.z1) * 0.5f, 0.16f, 0.14f, a.z1 - a.z0, WorldPlaces.Stone);
    }

    private void FuelAndSilo()
    {
        var f = FarmPlan.Get("fuel");
        // fuel: a tank on saddles inside a low bund, a hand pump at its end
        Box(f.x, 0f, f.z, 4.6f, 0.3f, 2.4f, WorldPlaces.Concrete); foreach (float s in new[] { -1.2f, 1.2f }) Box(f.x + s, 0.3f, f.z, 0.3f, 0.5f, 1.4f, WorldPlaces.SteelDark);
        c.m.Cylinder(P(f.x - 1.9f, f.z, 1.45f), 0.75f, 3.8f, 14, Quaternion.Euler(0f, 0f, -90f), delta ? WorldPlaces.Paint(0.2f, 0.4f, 0.6f) : WorldPlaces.Paint(0.8f, 0.3f, 0.12f));
        Box(f.x + 2.6f, 0f, f.z, 0.4f, 1.3f, 0.4f, WorldPlaces.Paint(0.75f, 0.12f, 0.1f)); Solid(f.x + 0.2f, f.z, 5.4f, 2.2f, 2.4f);
        SignPost(f.x + 3.4f, f.z - 1.6f, 0f, "Fuel", WorldPlaces.Paint(0.7f, 0.14f, 0.1f));
        // silo: ribbed bin on legs with a cone roof and a ladder
        var s2 = FarmPlan.Get("silo"); var tin = WorldPlaces.Paint(0.7f, 0.72f, 0.74f, 0.55f);
        for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3f; Box(s2.x + Mathf.Cos(a) * 1.8f, 0f, s2.z + Mathf.Sin(a) * 1.8f, 0.14f, 2.2f, 0.14f, WorldPlaces.SteelDark); }
        c.m.Cone(P(s2.x, s2.z, 1.1f), 0.4f, 1.1f, 16, tin, 2f); c.m.Cylinder(P(s2.x, s2.z, 2.2f), 2f, 5.2f, 18, Quaternion.identity, tin);
        for (float y = 2.6f; y < 7.4f; y += 0.65f) c.m.Cylinder(P(s2.x, s2.z, y), 2.04f, 0.06f, 18, Quaternion.identity, WorldPlaces.SteelDark, false);
        c.m.Cone(P(s2.x, s2.z, 7.4f), 2.15f, 1.2f, 18, tin); Box(s2.x, 0f, s2.z + 2.1f, 0.45f, 7.4f, 0.05f, WorldPlaces.SteelDark);
        Solid(s2.x, s2.z, 4f, 8f, 4f);
    }

    private void Market()
    {
        // kerb between the lay-by and the stalls' ground, shade posts with a palm-frond roof over the walk
        Box(9.4f, 0f, 80f, 0.18f, 0.14f, 28f, WorldPlaces.Concrete);
        for (int i = 0; i < 4; i++)
        {
            float z = 70f + i * 7f; foreach (float x in new[] { 11.7f, 16.6f }) { Box(x, 0f, z, 0.14f, 2.9f, 0.14f, WorldPlaces.Trunk); Solid(x, z, 0.2f, 2.9f, 0.2f); }
            Box(13.9f, 2.9f, z, 5.6f, 0.1f, 0.1f, WorldPlaces.Trunk);
        }
        c.m.Box(P(13.9f, 80.5f, 3f), new Vector3(5.9f, 0.07f, 22.6f), Quaternion.identity, delta ? WorldPlaces.Dye(LookMat.Linen, 0.75f, 0.68f, 0.5f) : WorldPlaces.Dye(LookMat.Linen, 0.62f, 0.5f, 0.32f));
    }

    private void Lanes()
    {
        // field track: a post-and-rail fence on the pen side from the yard to the walk, ending at posts; palms / trees stand in DesertDressing's rows
        var wood = WorldPlaces.WoodPale;
        
        // home lane kerbs of stone so the lane reads as built
        foreach (float s in new[] { -2.7f, 2.7f }) for (float x = -37f; x < FarmPlan.YardX0 - 1f; x += 3f) Box(x, 0f, 32f + s, 0.5f, 0.16f, 0.3f, WorldPlaces.Stone);
    }
}
