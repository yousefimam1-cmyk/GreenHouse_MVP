using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Our own trees, shrubs, reeds and field crops (Tools/blender/build_trees.py, build_palm.py, build_crops.py), chosen by map: only
/// what really grows in Najd or in the Delta (REALISM.md). Kinds are looked up by name, so a kind added to TreeType needs one line
/// here. Vegetation.Assemble asks Dress() first and keeps its generated meshes when a model is not in the build.
/// Every tree brings its LODGroup: 3 mesh LODs and a last one of picture cards, which AddFar / EmitFar also merge for whole far cells.
/// </summary>
public static class TreeModels
{
    private const string A = "DatePalm/DatePalm_Adult";
    private static readonly string[] None = new string[0], Palms = { A, A, A, "DatePalm/DatePalm_Mid" };

    /// <summary>Models that stand for a kind of tree (TreeType name) on this map.</summary>
    public static string[] Names(string kind, bool delta)
    {
        switch (kind)
        {
            case "DatePalm": return Palms;
            case "Acacia": return delta ? T("Casuarina") : T("Acacia");                                 // talh, samr
            case "Ghaf": case "Tamarisk": return delta ? T("Tarfa") : T("Athel");                       // ghaf does not grow in Qassim: athel stands in the farm rows
            case "Sidr": return delta ? T("Mulberry") : T("Sidr");
            case "Eucalyptus": return delta ? T("Eucalyptus", "Eucalyptus", "Willow", "Mulberry") : T("Athel");   // canal banks: a mix
            case "Shrub": return delta ? T("Tarfa") : T("Arfaj");
            case "DryShrub": return delta ? T("Tarfa") : T("Rimth");
            case "Casuarina": case "Willow": case "Mulberry": case "Sycamore": case "Mango": case "Citrus": case "Banana": return delta ? T(kind) : T("Sidr");
            case "Athel": case "Ghada": case "Tarfa": case "Reed": case "Typha": return T(kind);
            default: return None;
        }
    }

    private static readonly Dictionary<string, string[]> lists = new Dictionary<string, string[]>();
    private static string[] T(params string[] species)
    {
        string key = string.Join("+", species); string[] l;
        if (lists.TryGetValue(key, out l)) return l;
        l = species.Length == 1 ? new[] { "Trees/" + key + "_1", "Trees/" + key + "_2" } : new string[species.Length];
        for (int i = 0; species.Length > 1 && i < l.Length; i++) l[i] = "Trees/" + species[i] + "_" + (i % 2 + 1);
        return lists[key] = l;
    }

    private static string Pick(string kind, int variant)
    {
        var n = Names(kind, Regions.IsEgypt); if (n.Length == 0) return null;
        string s = n[((variant % n.Length) + n.Length) % n.Length];
        return MazraaModels.Has(s) ? s : null;
    }

    /// <summary>Put the model under a vegetation root; false when it is not in this build.</summary>
    public static bool Dress(GameObject root, TreeType type, int variant)
    {
        string n = Pick(type.ToString(), variant); if (n == null) return false;
        var go = MazraaModels.Spawn(n, root.transform); if (go == null) return false;
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = root.layer;
        if (!Application.isEditor) foreach (var r in go.GetComponentsInChildren<Renderer>(true)) foreach (var m in r.sharedMaterials) Dull(m);
        TreeSway.Add(go.transform);
        return true;
    }

    private static readonly HashSet<Material> dulled = new HashSet<Material>();
    /// <summary>Leaves and bark are not plastic: little shine, and a touch less of the photograph's green.</summary>
    private static void Dull(Material m)
    {
        if (m == null || !dulled.Add(m) || !m.HasProperty("_SmoothnessRemapMax")) return;
        m.SetFloat("_SmoothnessRemapMax", Mathf.Min(m.GetFloat("_SmoothnessRemapMax"), 0.22f));
        var c = Rp.GetColor(m); Rp.SetColor(m, new Color(c.r * 0.93f, c.g * 0.88f, c.b * 0.88f, c.a));
    }

    // ------------------------------------------------------------------ far cells: one merged mesh of picture cards
    /// <summary>Collects the far card of the same tree Vegetation.PlaceTree(world, type) makes; false = not in this build.</summary>
    public static bool AddFar(Dictionary<Material, List<CombineInstance>> parts, Vector3 local, Vector3 world, TreeType type)
    {
        var rnd = new System.Random(Mathf.RoundToInt(world.x * 73.1f + world.z * 31.7f));            // the same draws as PlaceTree: turn, size, variant
        var q = Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f);
        float s = type == TreeType.DatePalm ? 0.9f + (float)rnd.NextDouble() * 0.25f : 0.8f + (float)rnd.NextDouble() * 0.45f;
        string n = Pick(type.ToString(), rnd.Next(FoliageMeshes.Variants)); Mesh mesh; Material mat; Matrix4x4 own;
        if (n == null || !Part(n, 3, out mesh, out mat, out own) || !mesh.isReadable) return false;
        List<CombineInstance> l; if (!parts.TryGetValue(mat, out l)) parts[mat] = l = new List<CombineInstance>();
        l.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(local, q, Vector3.one * s) * own });
        return true;
    }

    private static readonly Dictionary<Material, Material> farTones = new Dictionary<Material, Material>();
    /// <summary>The far cards catch the whole sun (no shadow of their own crown on them) and glowed next to the near trees: a darker copy.</summary>
    private static Material FarTone(Material m)
    {
        if (farTones.TryGetValue(m, out var f) && f != null) return f;
        f = new Material(m) { name = m.name + " far" }; var c = Rp.GetColor(m); Rp.SetColor(f, new Color(c.r * 0.7f, c.g * 0.66f, c.b * 0.7f, c.a));
        return farTones[m] = f;
    }

    public static void EmitFar(Dictionary<Material, List<CombineInstance>> parts, Transform parent)
    {
        foreach (var kv in parts)
        {
            var m = new Mesh { name = "Far tree cards" }; if (kv.Value.Count * 12 > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.CombineMeshes(kv.Value.ToArray(), true, true);
            var go = new GameObject("Far cards"); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = FarTone(kv.Key); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        }
    }

    // ------------------------------------------------------------------ instanced plants
    private struct P { public Mesh mesh; public Material mat; public Matrix4x4 own; }
    private static readonly Dictionary<string, P> found = new Dictionary<string, P>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { found.Clear(); ripe.Clear(); ripeOwn.Clear(); warmth = Color.white; through = new Color(0f, 0f, 0f, 0f); farTones.Clear(); dulled.Clear(); System.Array.Clear(coverParts, 0, coverParts.Length); }

    public static bool Part(string name, int lod, out Mesh mesh, out Material mat) { Matrix4x4 own; return Part(name, lod, out mesh, out mat, out own); }

    /// <summary>Mesh, material (instancing on) and own transform of one LOD of a one-material plant, e.g. "Crops/Wheat_4", lod 1 = far cards.</summary>
    public static bool Part(string name, int lod, out Mesh mesh, out Material mat, out Matrix4x4 own)
    {
        P p; string key = name + "#" + lod;
        if (!found.TryGetValue(key, out p) || (p.mesh == null && !ReferenceEquals(p.mesh, null)))
        {
            p = new P { own = Matrix4x4.identity };
            var prefab = Resources.Load<GameObject>("Models/" + MazraaModels.Root + name);
            if (prefab != null)
                foreach (var f in prefab.GetComponentsInChildren<MeshFilter>(true))
                {
                    var r = f.GetComponent<MeshRenderer>();
                    if (!f.name.EndsWith("_LOD" + lod) || f.sharedMesh == null || r == null || r.sharedMaterial == null) continue;
                    p.mesh = f.sharedMesh; p.mat = name == "Crops/Wheat_4" || name == "Crops/Rice_4" ? Ripe(new Material(r.sharedMaterial) { name = r.sharedMaterial.name + " ripe" }) : r.sharedMaterial; p.mat.enableInstancing = true; p.own = prefab.transform.worldToLocalMatrix * f.transform.localToWorldMatrix; break;
                }
            found[key] = p;
        }
        mesh = p.mesh; mat = p.mat; own = p.own;
        return mesh != null && mat != null;
    }

    // ---- ripe grain: thin dry leaves and ears glow when the sun stands behind them. Without that a field in the low evening sun shows
    // only its shaded sides, lit by the blue sky, and looks grey.
    private static readonly List<Material> ripe = new List<Material>(); private static Color through; private static readonly int EmissiveId = Shader.PropertyToID("_EmissiveColor");
    private static readonly Color Straw = new Color(0.52f, 0.31f, 0.09f);     // linear
    // After sunset only the violet evening sky lights a field, and pale straw took its colour: the straw answers with its own warm share of that light and gives less blue back.
    private static readonly List<Color> ripeOwn = new List<Color>(); private static readonly List<float> ripeShare = new List<float>(); private static Color warmth = Color.white; private static readonly Color Evening = new Color(1f, 0.93f, 0.62f, 1f);
    /// <summary>A material of ripe grain (its copies too): it takes part in the light through the leaves.
    /// share = how ripe it is (a field on its way from green to gold), warm = copied from a material that already takes part.</summary>
    public static Material Ripe(Material m, float share = 1f, bool warm = true)
    {
        if (m == null || ripe.Contains(m)) return m;
        Color c = Rp.GetColor(m); ripe.Add(m); ripeOwn.Add(warm ? new Color(c.r / warmth.r, c.g / warmth.g, c.b / warmth.b, c.a) : c); ripeShare.Add(share);   // a copy of a material that is already warm
        if (share < 1f || !warm) Rp.SetColor(m, ripeOwn[ripeOwn.Count - 1] * Color.Lerp(Color.white, warmth, share));
        if (m.HasProperty("_EmissiveColor")) m.SetColor(EmissiveId, through * share);
        if (m.HasProperty("_SmoothnessRemapMax")) m.SetFloat("_SmoothnessRemapMax", Mathf.Lerp(m.GetFloat("_SmoothnessRemapMax"), 0.35f, share));   // dry straw is dull: it does not mirror the blue sky
        return m;
    }
    /// <summary>How much of the light is evening and night sky: 0 while the sun is well up, 1 once it is down.</summary>
    public static float Dusk(float high) => 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((high + 0.02f) / 0.2f));
    /// <summary>Told by WeatherFX: the sun's light (colour x lux, linear), how high it stands (0 horizon, 1 overhead) and the light of the sky.</summary>
    public static void SunThrough(Color sun, float high, Color sky)
    {
        float k = 0.17f * Mathf.Lerp(1f, 0.3f, Mathf.Clamp01(high * 1.4f)) * Mathf.Clamp01(high * 12f + 0.4f) / Mathf.PI, dusk = Dusk(high), s = 0.045f * dusk * (sky.r * 0.3f + sky.g * 0.55f + sky.b * 0.15f);
        var c = new Color(Straw.r * (sun.r * k + s), Straw.g * (sun.g * k + s), Straw.b * (sun.b * k + s), 1f); var w = Color.Lerp(Color.white, Evening, dusk);
        if (Mathf.Abs(w.b - warmth.b) < 0.004f && Mathf.Abs(c.r - through.r) + Mathf.Abs(c.g - through.g) + Mathf.Abs(c.b - through.b) < 0.01f * (through.r + through.g + 1e-4f)) return;
        through = c; warmth = w;
        for (int i = ripe.Count - 1; i >= 0; i--)
        {
            var m = ripe[i]; if (m == null) { ripe.RemoveAt(i); ripeOwn.RemoveAt(i); ripeShare.RemoveAt(i); continue; }
            Rp.SetColor(m, ripeOwn[i] * Color.Lerp(Color.white, w, ripeShare[i])); if (m.HasProperty("_EmissiveColor")) m.SetColor(EmissiveId, c * ripeShare[i]);
        }
    }

    private class CoverPart { public Mesh mesh; public Material[] mats; }
    private static readonly CoverPart[] coverParts = new CoverPart[CoverKinds * 4];
    /// <summary>All materials of one LOD of a plant (instancing on), in submesh order.</summary>
    private static Material[] Mats(string name, int lod)
    {
        var m = new Material[0]; var prefab = Resources.Load<GameObject>("Models/" + MazraaModels.Root + name);
        if (prefab != null) foreach (var r in prefab.GetComponentsInChildren<MeshRenderer>(true)) if (r.name.EndsWith("_LOD" + lod)) { m = r.sharedMaterials; foreach (var x in m) if (x != null) x.enableInstancing = true; break; }
        return m;
    }

    // ------------------------------------------------------------------ crops
    private static readonly Dictionary<string, string> crops = new Dictionary<string, string>
    {
        { "wheat", "Wheat" }, { "barley", "Wheat" }, { "corn", "Maize" }, { "maize", "Maize" }, { "sweetcorn", "Maize" }, { "sorghum", "Maize" }, { "rice", "Rice" },
        { "berseem", "Berseem" }, { "alfalfa", "Berseem" }, { "cotton", "Cotton" }, { "tomato", "Tomato" },
    };

    /// <summary>Our model of a crop at stage 0..3 ("Crops/Wheat_4", a patch of 1 x 1 m), or null.</summary>
    public static string Crop(string cropId, int stage)
    {
        string n; if (string.IsNullOrEmpty(cropId) || !crops.TryGetValue(cropId.ToLowerInvariant(), out n)) return null;
        n = "Crops/" + n + "_" + (Mathf.Clamp(stage, 0, 3) + 1);
        return MazraaModels.Has(n) ? n : null;
    }

    // What GroundCover draws besides its tufts: field crops of the Delta by WorldShape crop number, reeds in the shallows.
    public const int CoverKinds = 11, ReedA = 7, BushA = 9;
    private static readonly string[] cover = { "Crops/Berseem_3", "Crops/Wheat_4", "Crops/Cotton_4", "Crops/Rice_3", "Crops/Maize_4", "Crops/Wheat_3", "Crops/Maize_3", "Trees/Reed_1", "Trees/Typha_1", "Trees/Rimth_1", "Trees/Arfaj_1" };

    /// <summary>Index of the plant for a Delta field crop (WorldShape: 0 berseem, 1 wheat, 4 cotton, 5 rice, 6 maize), -1 = none of ours.</summary>
    public static int CoverOf(int crop)
    {
        int i = crop == 0 ? 0 : crop == 1 ? 1 : crop == 4 ? 2 : crop == 5 ? 3 : crop == 6 ? 4 : -1;
        return i >= 0 && MazraaModels.Has(cover[i]) ? i : -1;
    }

    /// <summary>Wheat that is still green (it turns gold strip by strip).</summary>
    public static int GreenWheat => MazraaModels.Has(cover[5]) ? 5 : -1;

    /// <summary>Draw cover plants: the near mesh within 34 m, cards (reeds: the lightest mesh) further out.</summary>
    public static void DrawCover(int i, Matrix4x4[] arr, int n, Bounds b, float dist)
    {
        bool reed = i >= ReedA && i < BushA;
        int lod = i >= BushA ? (dist < 30f ? 1 : dist < 60f ? 2 : 3) : reed ? (dist < 34f ? 1 : 2) : dist < 34f ? 0 : 1;
        var k = coverParts[i * 4 + lod];
        if (k == null || (k.mesh == null && !ReferenceEquals(k.mesh, null)))
        {   // looked up once: no text is put together while drawing
            k = new CoverPart(); Material mat; if (Part(cover[i], lod, out k.mesh, out mat)) k.mats = i >= BushA ? Mats(cover[i], lod) : new[] { mat };
            coverParts[i * 4 + lod] = k;
        }
        if (k.mats == null) return;
        for (int s = 0; s < k.mats.Length && s < Mathf.Max(1, k.mesh.subMeshCount); s++) FoliageGrass.DrawInstanced(k.mats[s], k.mesh, arr, n, b, s);   // bushes: wood and leaves
    }
}
