using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Looks of stations, gathering spots and hand tools until the Blender models arrive: "Craft/&lt;id&gt;", "Nodes/&lt;id&gt;" and
/// "Tools/&lt;tool&gt;" in the model catalog win over these. Meshes and materials are shared, so many spots cost little.
/// </summary>
public static class StationLooks
{
    static readonly Color Wood = new Color(0.46f, 0.33f, 0.21f), WoodDark = new Color(0.33f, 0.23f, 0.15f), Mud = new Color(0.66f, 0.5f, 0.35f), MudDark = new Color(0.5f, 0.37f, 0.26f), Stone = new Color(0.62f, 0.55f, 0.45f),
        Iron = new Color(0.32f, 0.32f, 0.34f), Copper = new Color(0.72f, 0.42f, 0.24f), Soot = new Color(0.12f, 0.1f, 0.09f), Straw = new Color(0.76f, 0.66f, 0.4f), Red = new Color(0.62f, 0.16f, 0.13f);

    static GameObject P(PrimitiveType t, Transform p, float x, float y, float z, float sx, float sy, float sz, Color c, float rx = 0f, float ry = 0f, float rz = 0f, float metal = 0f)
        => Build.Part(t, p, new Vector3(x, y, z), new Vector3(sx, sy, sz), Build.Mat(c, metal > 0f ? 0.45f : 0.12f, metal), null, new Vector3(rx, ry, rz));
    const PrimitiveType Cube = PrimitiveType.Cube, Cyl = PrimitiveType.Cylinder, Sph = PrimitiveType.Sphere;

    /// <summary>Build the look under root; returns its height (for the collider).</summary>
    public static float Make(string id, Transform r, bool built)
    {
        if (!built)
        {   // a plot: four corner stones and a peg, waiting for materials
            for (int i = 0; i < 4; i++) Rock(r, new Vector3(i % 2 == 0 ? -0.9f : 0.9f, 0f, i < 2 ? -0.6f : 0.6f), 0.28f, Stone, i);
            P(Cyl, r, 0f, 0.35f, 0f, 0.06f, 0.35f, 0.06f, Wood); P(Cube, r, 0f, 0.62f, 0.02f, 0.5f, 0.26f, 0.03f, Straw);
            return 0.9f;
        }
        if (Build.TryModel("Craft/" + id, r, 0f, 0f) != null) return 1.6f;
        switch (id)
        {
            case "workbench":
                P(Cube, r, 0f, 0.86f, 0f, 1.9f, 0.09f, 0.8f, Wood);
                foreach (float x in new[] { -0.82f, 0.82f }) foreach (float z in new[] { -0.3f, 0.3f }) P(Cube, r, x, 0.42f, z, 0.11f, 0.84f, 0.11f, WoodDark);
                P(Cube, r, 0f, 0.25f, 0f, 1.6f, 0.06f, 0.6f, WoodDark); P(Cube, r, -0.55f, 0.97f, 0.1f, 0.16f, 0.13f, 0.36f, Iron, 0f, 0f, 0f, 0.8f);
                P(Cyl, r, 0.35f, 0.93f, 0.05f, 0.04f, 0.22f, 0.04f, WoodDark, 90f, 30f); P(Cube, r, 0.5f, 0.94f, 0.25f, 0.16f, 0.07f, 0.07f, Iron, 0f, 30f, 0f, 0.8f);
                return 1.1f;
            case "kiln":
                P(Cyl, r, 0f, 0.35f, 0f, 1.7f, 0.35f, 1.7f, MudDark); P(Sph, r, 0f, 0.75f, 0f, 1.6f, 1.5f, 1.6f, Mud); P(Cyl, r, 0f, 1.55f, 0f, 0.42f, 0.18f, 0.42f, MudDark);
                P(Cube, r, 0f, 0.35f, 0.75f, 0.5f, 0.5f, 0.3f, Soot); P(Cyl, r, 1.05f, 0.24f, 0.4f, 0.32f, 0.24f, 0.32f, Copper * 0.8f);
                return 1.8f;
            case "kitchen":
                P(Cube, r, 0f, 0.42f, 0f, 1.9f, 0.84f, 0.8f, Mud); P(Cube, r, 0f, 0.87f, 0f, 2f, 0.06f, 0.9f, Stone);
                P(Cube, r, -0.45f, 0.3f, 0.36f, 0.5f, 0.4f, 0.14f, Soot); P(Cyl, r, -0.45f, 1.02f, 0f, 0.5f, 0.12f, 0.5f, Iron, 0f, 0f, 0f, 0.7f);
                P(Cyl, r, 0.35f, 0.99f, 0.1f, 0.16f, 0.09f, 0.16f, Copper, 0f, 0f, 0f, 0.9f); P(Cyl, r, 0.35f, 1.14f, 0.1f, 0.09f, 0.06f, 0.09f, Copper, 0f, 0f, 0f, 0.9f); P(Cyl, r, 0.7f, 0.95f, -0.1f, 0.3f, 0.05f, 0.3f, Straw);
                return 1.3f;
            case "loom":
                foreach (float x in new[] { -0.85f, 0.85f }) { P(Cube, r, x, 0.8f, -0.3f, 0.1f, 1.6f, 0.1f, Wood, -10f); P(Cube, r, x, 0.4f, 0.25f, 0.1f, 0.8f, 0.1f, WoodDark); }
                P(Cyl, r, 0f, 1.5f, -0.42f, 0.1f, 0.9f, 0.1f, WoodDark, 0f, 0f, 90f); P(Cyl, r, 0f, 0.75f, 0.25f, 0.1f, 0.9f, 0.1f, WoodDark, 0f, 0f, 90f);
                for (int i = 0; i < 5; i++) P(Cube, r, 0f, 0.82f + i * 0.155f, 0.2f - i * 0.135f, 1.5f, 0.02f, 0.205f, i % 2 == 0 ? Red : i == 1 ? Soot : new Color(0.9f, 0.86f, 0.76f), 49f);
                return 1.7f;
            case "forge":
                P(Cube, r, -0.35f, 0.4f, 0f, 1.2f, 0.8f, 1f, Stone); P(Cube, r, -0.35f, 0.82f, 0f, 0.8f, 0.06f, 0.6f, Soot);
                Build.Part(Cube, r, new Vector3(-0.35f, 0.86f, 0f), new Vector3(0.4f, 0.03f, 0.3f), Build.Mat(new Color(0.9f, 0.3f, 0.08f), 0.2f, 0f, new Color(1.6f, 0.45f, 0.08f)), "Coals");
                P(Cube, r, -0.35f, 1.35f, -0.42f, 0.9f, 1.1f, 0.18f, MudDark); P(Cyl, r, 0.75f, 0.28f, 0.1f, 0.4f, 0.28f, 0.4f, WoodDark); P(Cube, r, 0.75f, 0.66f, 0.1f, 0.24f, 0.18f, 0.55f, Iron, 0f, 0f, 0f, 0.85f);
                return 1.9f;
            default:   // press
                P(Cyl, r, 0f, 0.22f, 0f, 1.3f, 0.22f, 1.3f, Stone); P(Cyl, r, 0f, 0.62f, 0f, 0.7f, 0.2f, 0.7f, Straw); P(Cyl, r, 0f, 0.86f, 0f, 0.8f, 0.05f, 0.8f, Stone);
                foreach (float x in new[] { -0.7f, 0.7f }) P(Cube, r, x, 0.85f, 0f, 0.14f, 1.7f, 0.14f, Wood);
                P(Cube, r, 0f, 1.68f, 0f, 1.7f, 0.18f, 0.2f, WoodDark); P(Cyl, r, 0f, 1.25f, 0f, 0.12f, 0.4f, 0.12f, Iron, 0f, 0f, 0f, 0.8f); P(Cyl, r, 0f, 1.05f, 0f, 0.05f, 0.6f, 0.05f, WoodDark, 0f, 0f, 90f);
                return 1.8f;
        }
    }

    // ------------------------------------------------------------ gathering spots

    private static bool Stones(Transform r, string model, System.Random rnd, params Vector4[] at)
    {
        if (!MazraaModels.Has(model)) return false;
        foreach (var a in at)
        {
            var g = MazraaModels.Spawn(model, r); g.name = model;
            g.transform.localPosition = new Vector3(a.x, 0f, a.z); g.transform.localScale = Vector3.one * a.w; g.transform.localRotation = Quaternion.Euler(0f, rnd.Next(360), 0f);
            if (model == "Props/Node_clay_bank")
            {   // a low mound one steps onto, not through; it goes when its chunk is dug
                MazraaModels.Tint(g, new Color(1.5f, 1.3f, 1.1f));   // dry ochre earth, not chocolate
                var lb = PlaceModel.LocalBounds(g.transform); var box = g.AddComponent<BoxCollider>(); box.center = new Vector3(lb.center.x, 0.16f / a.w, lb.center.z); box.size = new Vector3(lb.size.x * 0.75f, 0.32f / a.w, lb.size.z * 0.75f);
            }
        }
        return true;
    }

    /// <summary>Look of a spot in separate chunks (they disappear one by one as you work). Returns the collider size.</summary>
    public static Vector3 Node(GatherNodeDef d, Transform r, System.Random rnd)
    {
        Func<float, float, float> R = (a, b) => a + (float)rnd.NextDouble() * (b - a);
        GatherLooks.Clear();
        if (Build.TryModel("Nodes/" + d.id, r, 0f, 0f) != null) return new Vector3(1.6f, 1.2f, 1.6f);
        // scanned stone, each piece its own chunk so they go one by one as you work
        if (d.id == "deadwood" && Stones(r, "Props/Node_deadwood", rnd, new Vector4(0f, 0f, 0f, 1.25f)) && Stones(r, "Props/Node_twigs", rnd, new Vector4(0.6f, 0f, 0.3f, 0.7f))) return new Vector3(1.5f, 2.3f, 1.5f);
        if (d.id == "twigs" && Stones(r, "Props/Node_twigs", rnd, new Vector4(-0.15f, 0f, 0f, 0.95f), new Vector4(0.3f, 0f, 0.2f, 0.75f))) return new Vector3(1.1f, 0.6f, 1.1f);
        if (d.id == "clay_bank" && Stones(r, "Props/Node_clay_bank", rnd, new Vector4(-0.15f, 0f, 0f, 0.8f), new Vector4(0.75f, 0f, 0.5f, 0.4f))) return new Vector3(2f, 0.7f, 1.8f);
        if (d.id == "salt_crust" && Stones(r, "Props/Node_salt_crust", rnd, new Vector4(-0.2f, 0f, 0f, 0.8f), new Vector4(0.75f, 0f, 0.4f, 0.5f))) return new Vector3(2.2f, 0.5f, 2f);
        if (d.id == "rock" && Stones(r, "Props/Node_rock", rnd, new Vector4(0f, 0f, 0f, 0.62f), new Vector4(0.9f, 0f, 0.4f, 0.36f), new Vector4(-0.75f, 0f, 0.55f, 0.28f))) return new Vector3(2f, 1.4f, 1.8f);
        if (d.id == "loose_stone" && Stones(r, "Props/Node_loose_stone", rnd, new Vector4(-0.18f, 0f, 0f, 0.75f), new Vector4(0.28f, 0f, 0.2f, 0.6f))) return new Vector3(1f, 0.6f, 1f);
        if (GatherLooks.Make(d, r, rnd.Next(4), out var made)) return made;
        Color c = d.Color, dark = c * 0.72f; dark.a = 1f;
        switch (d.id)
        {
            case "rock": Rock(r, new Vector3(0f, 0f, 0f), 1.25f, c, 0); Rock(r, new Vector3(0.75f, 0f, 0.35f), 0.75f, dark, 1); Rock(r, new Vector3(-0.6f, 0f, 0.5f), 0.55f, c, 2); return new Vector3(2f, 1.4f, 1.8f);
            case "gypsum_seam": Rock(r, Vector3.zero, 1f, c, 3); Rock(r, new Vector3(0.6f, 0f, -0.3f), 0.7f, new Color(0.62f, 0.54f, 0.44f), 1); Rock(r, new Vector3(-0.6f, 0f, 0.3f), 0.5f, c, 0); return new Vector3(1.8f, 1.1f, 1.6f);
            case "loose_stone": for (int i = 0; i < 4; i++) Rock(r, new Vector3(R(-0.35f, 0.35f), 0f, R(-0.35f, 0.35f)), R(0.14f, 0.3f), i % 2 == 0 ? c : dark, i); return new Vector3(1f, 0.6f, 1f);
            case "fallen_palm":
                for (int i = 0; i < 6; i++) P(Cyl, r, -1.9f + i * 0.76f, 0.2f, Mathf.Sin(i * 0.6f) * 0.06f, 0.4f - i * 0.018f, 0.4f, 0.4f - i * 0.018f, i % 2 == 0 ? c : dark, 0f, 0f, 90f);
                Tuft(r, new Vector3(2.4f, 0.1f, 0f), "frond", 1.2f, new Color(0.6f, 0.5f, 0.28f)); return new Vector3(4.6f, 0.9f, 1f);
            case "deadwood":
                P(Cyl, r, 0f, 0.7f, 0f, 0.26f, 0.75f, 0.26f, c, 6f, 0f, 5f); P(Cyl, r, 0.35f, 1.5f, 0.1f, 0.13f, 0.5f, 0.13f, dark, 0f, 0f, -45f); P(Cyl, r, -0.3f, 1.4f, 0f, 0.12f, 0.45f, 0.12f, dark, 20f, 0f, 48f); P(Cyl, r, 0.05f, 1.75f, -0.25f, 0.09f, 0.4f, 0.09f, c, -40f); return new Vector3(1.1f, 2f, 1.1f);
            case "twigs": for (int i = 0; i < 5; i++) P(Cyl, r, R(-0.3f, 0.3f), 0.04f, R(-0.3f, 0.3f), 0.035f, R(0.18f, 0.34f), 0.035f, i % 2 == 0 ? c : dark, 90f, R(0f, 180f)); return new Vector3(1f, 0.5f, 1f);
            case "scrap":
                P(Cyl, r, -0.4f, 0.3f, 0f, 0.6f, 0.45f, 0.6f, c, 82f, 20f, 0f, 0.4f); P(Cube, r, 0.45f, 0.25f, 0.1f, 0.8f, 0.45f, 0.5f, dark, 8f, 25f, 12f, 0.4f); P(Cube, r, 0.1f, 0.6f, -0.1f, 1.3f, 0.05f, 0.5f, c, 14f, -18f, 16f, 0.4f); P(Cyl, r, 0.6f, 0.62f, 0.2f, 0.42f, 0.05f, 0.42f, Iron, 70f, 0f, 0f, 0.6f); return new Vector3(1.9f, 1f, 1.3f);
            case "clay_bank": case "sand_drift": case "salt_crust":
                Mound(r, Vector3.zero, d.id == "salt_crust" ? 0.16f : 0.42f, 1.1f, c); Mound(r, new Vector3(0.7f, 0f, 0.35f), d.id == "salt_crust" ? 0.12f : 0.3f, 0.75f, d.id == "salt_crust" ? c : dark); return new Vector3(2f, 0.7f, 1.8f);
            case "reed_bed": for (int i = 0; i < 3; i++) Tuft(r, new Vector3(R(-0.5f, 0.5f), 0f, R(-0.4f, 0.4f)), "reed", R(1.7f, 2.3f), i == 1 ? dark : c); return new Vector3(1.6f, 1.9f, 1.4f);
            case "palm_skirt": Tuft(r, Vector3.zero, "frond", 1.1f, c); Tuft(r, new Vector3(0.3f, 0f, 0.2f), "frond", 0.8f, dark); return new Vector3(1.5f, 0.9f, 1.5f);
            case "herb_patch": for (int i = 0; i < 3; i++) Tuft(r, new Vector3(R(-0.3f, 0.3f), 0f, R(-0.3f, 0.3f)), "grass", R(0.22f, 0.35f), i == 0 ? new Color(0.55f, 0.45f, 0.6f) : c); return new Vector3(1f, 0.6f, 1f);
            default: for (int i = 0; i < 3; i++) Tuft(r, new Vector3(R(-0.4f, 0.4f), 0f, R(-0.4f, 0.4f)), "grass", R(0.45f, 0.7f), i == 1 ? dark : c); return new Vector3(1.2f, 0.8f, 1.2f);
        }
    }

    private static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => meshes.Clear();

    private static GameObject MeshPart(Transform parent, string key, Func<Mesh> make, Vector3 at, Vector3 scale, Color c, float yaw)
    {
        if (!meshes.TryGetValue(key, out var m) || m == null) meshes[key] = m = make();
        var go = new GameObject(key, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = at; go.transform.localScale = scale; go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        go.GetComponent<MeshFilter>().sharedMesh = m;
        go.GetComponent<MeshRenderer>().sharedMaterial = Build.Mat(c, 0.08f);
        return go;
    }

    private static void Rock(Transform p, Vector3 at, float size, Color c, int variant) => MeshPart(p, "Boulder " + variant % 4, () => Boulder(variant % 4), at + Vector3.up * size * 0.28f, Vector3.one * size, c, variant * 77f);
    private static void Mound(Transform p, Vector3 at, float h, float radius, Color c) => MeshPart(p, "Mound", () => Boulder(9), at, new Vector3(radius * 1.5f, h * 1.6f, radius * 1.3f), c, at.x * 90f);
    private static void Tuft(Transform p, Vector3 at, string kind, float h, Color c) => MeshPart(p, "Tuft " + kind, () => Blades(kind), at, Vector3.one * h, c, at.x * 200f + at.z * 90f);

    /// <summary>A faceted boulder about 1 m across (flat shaded: every triangle has its own corners).</summary>
    private static Mesh Boulder(int seed)
    {
        const int rings = 5, segs = 9;
        var rnd = new System.Random(seed * 31 + 5);
        var grid = new Vector3[rings + 1, segs];
        for (int i = 0; i <= rings; i++)
        {
            float a = Mathf.PI * i / rings, tip = (float)rnd.NextDouble() * 0.05f;
            for (int s = 0; s < segs; s++)
            {
                float b = s * Mathf.PI * 2f / segs, k = i == 0 || i == rings ? 0.42f + tip : 0.42f + (float)rnd.NextDouble() * (seed == 9 ? 0.05f : 0.16f);
                grid[i, s] = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a) * 0.8f, Mathf.Sin(a) * Mathf.Sin(b)) * k;
            }
        }
        var v = new List<Vector3>(); var t = new List<int>();
        Action<Vector3, Vector3, Vector3> Tri = (a, b, c) => { int n = v.Count; v.Add(a); v.Add(b); v.Add(c); t.Add(n); t.Add(n + 1); t.Add(n + 2); };
        for (int i = 0; i < rings; i++) for (int s = 0; s < segs; s++)
        {
            int q = (s + 1) % segs;
            if (i < rings - 1) Tri(grid[i, s], grid[i + 1, q], grid[i + 1, s]);
            if (i > 0) Tri(grid[i, s], grid[i, q], grid[i + 1, q]);
        }
        return ProcMesh.Finish("Boulder", v, t);
    }

    /// <summary>A clump of bent blades, 1 m tall, both sides drawn.</summary>
    private static Mesh Blades(string kind)
    {
        int n = kind == "reed" ? 22 : kind == "frond" ? 16 : 26;
        float width = kind == "reed" ? 0.012f : kind == "frond" ? 0.07f : 0.022f, spread = kind == "reed" ? 0.16f : kind == "frond" ? 0.1f : 0.22f, lean = kind == "reed" ? 0.12f : kind == "frond" ? 1.1f : 0.45f;
        var rnd = new System.Random(kind.Length * 17 + 3);
        var v = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i < n; i++)
        {
            float a = (float)rnd.NextDouble() * Mathf.PI * 2f, h = 0.6f + 0.4f * (float)rnd.NextDouble(), l = lean * (0.4f + 0.6f * (float)rnd.NextDouble());
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), side = new Vector3(-dir.z, 0f, dir.x) * width, root = dir * spread * (float)rnd.NextDouble();
            float y1 = kind == "frond" ? h * 0.45f : h * 0.55f, y2 = kind == "frond" ? h * 0.3f : h;
            Vector3 mid = root + dir * l * 0.4f + Vector3.up * y1, tip = root + dir * l + Vector3.up * y2;
            for (int f = 0; f < 2; f++)
            {
                int b = v.Count; var s = f == 0 ? side : -side;
                v.Add(root - s); v.Add(root + s); v.Add(mid - s * 0.8f); v.Add(mid + s * 0.8f); v.Add(tip);
                t.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3, b + 2, b + 4, b + 3 });
            }
        }
        return ProcMesh.Finish("Tuft", v, t);
    }

    // ------------------------------------------------------------ tool in hand (first person)

    public static GameObject Tool(string kind, int tier, Transform parent)
    {
        var go = new GameObject("Tool in hand");
        go.transform.SetParent(parent, false);
        if (Build.TryModel("Tools/" + kind, go.transform, 0f, 0f) != null) return go;
        Color head = tier <= 1 ? Stone : tier == 2 ? Iron : new Color(0.5f, 0.45f, 0.42f); float m = tier <= 1 ? 0f : 0.8f;
        if (string.IsNullOrEmpty(kind)) return go;
        P(Cyl, go.transform, 0f, 0f, 0f, 0.035f, kind == "sickle" ? 0.12f : 0.36f, 0.035f, Wood);
        if (kind == "axe") P(Cube, go.transform, 0f, 0.3f, 0.07f, 0.035f, 0.13f, 0.17f, head, 0f, 0f, 0f, m);
        else if (kind == "pick") { P(Cube, go.transform, 0f, 0.34f, 0.13f, 0.035f, 0.045f, 0.28f, head, 12f, 0f, 0f, m); P(Cube, go.transform, 0f, 0.34f, -0.13f, 0.035f, 0.045f, 0.28f, head, -12f, 0f, 0f, m); }
        else if (kind == "shovel") P(Cube, go.transform, 0f, 0.44f, 0f, 0.19f, 0.24f, 0.02f, head, 0f, 0f, 0f, m);
        else for (int i = 0; i < 5; i++) { float a = i * 32f * Mathf.Deg2Rad; P(Cube, go.transform, 0f, 0.14f + Mathf.Sin(a) * 0.14f, 0.14f - Mathf.Cos(a) * 0.14f, 0.012f, 0.035f, 0.09f, head, -90f + i * 32f, 0f, 0f, m); }
        return go;
    }
}
