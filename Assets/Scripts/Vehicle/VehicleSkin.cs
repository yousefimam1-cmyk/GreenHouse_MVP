using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Finishes one of our own vehicle models after loading: materials by name from the vehicle's atlas (VPaint, VTrim, VMetal:
/// albedo + mask map; VGlass see-through; lenses; the map's number plate) and one LOD group from the node names ("..._L1" or
/// "..._LOD1"; no ending = full detail). Materials are shared by all vehicles of a kind. Traffic uses the 1K textures.
/// </summary>
public static class VehicleSkin
{
    private static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => mats.Clear();

    /// <summary>Screen height at which LOD0, 1 and 2 end.</summary>
    public static readonly float[] Screen = { 0.25f, 0.08f, 0.015f };

    public static int LodOf(string name)
    {
        int n = name == null ? 0 : name.Length;
        if (n < 3 || name[n - 1] < '0' || name[n - 1] > '3') return 0;
        return name.EndsWith("_L" + name[n - 1]) || name.EndsWith("_LOD" + name[n - 1]) ? name[n - 1] - '0' : 0;
    }

    public static void Dress(GameObject root, string id, bool detailed)
    {
        var lods = new[] { new List<Renderer>(), new List<Renderer>(), new List<Renderer>() };
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r.name.StartsWith("Col_")) { r.enabled = false; continue; }
            var ms = r.sharedMaterials;
            if (ms != null)
            {
                bool changed = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    var m = ms[i] != null ? Skin(id, ms[i], detailed) : null;
                    if (m == null) continue;
                    ms[i] = m; changed = true;
                }
                if (changed) r.sharedMaterials = ms;
            }
            lods[Mathf.Min(2, LodOf(r.name))].Add(r);
        }
        if (lods[1].Count == 0 && lods[2].Count == 0) return;
        foreach (var old in root.GetComponentsInChildren<LODGroup>(true)) if (old.gameObject != root) old.enabled = false;   // made by the importer per part: one group decides for the whole vehicle
        var g = root.GetComponent<LODGroup>();
        if (g == null) g = root.AddComponent<LODGroup>();
        var l = new List<LOD>();
        for (int i = 0; i < 3; i++) if (lods[i].Count > 0) l.Add(new LOD(Screen[i], lods[i].ToArray()));
        g.SetLODs(l.ToArray());
        g.RecalculateBounds();
    }

    private static Material Skin(string id, Material src, bool detailed)
    {
        string n = src.name ?? "";
        int cut = n.IndexOfAny(new[] { ' ', '.', '(' });
        if (cut > 0) n = n.Substring(0, cut);
        if (n.Length < 3 || n[0] != 'V' || n[1] < 'A' || n[1] > 'Z') return null;
        string key = id + "|" + n + (detailed ? "" : "|1K");
        if (mats.TryGetValue(key, out var m) && m != null) return m;
        string dir = "Models/Vehicles/" + id + "/" + id;
        switch (n)
        {
            case "VPaint": case "VTrim": case "VMetal":
                var albedo = Tex(dir + "_Albedo", detailed);
                if (albedo == null) return null;                                 // no atlas: the importer's material stays
                m = new Material(Rp.Lit());
                Rp.SetColor(m, Color.white); Rp.SetBaseMap(m, albedo);
                Rp.SetMetallic(m, n == "VMetal" ? 0.8f : 0f); Rp.SetSmoothness(m, n == "VPaint" ? 0.5f : 0.3f);
                var mask = Tex(dir + "_Mask", detailed);
                if (mask != null && Rp.IsHdrpLit(m))
                {
                    m.SetTexture("_MaskMap", mask); m.EnableKeyword("_MASKMAP");
                    m.SetFloat("_MetallicRemapMin", 0f); m.SetFloat("_MetallicRemapMax", 1f); m.SetFloat("_SmoothnessRemapMin", 0f); m.SetFloat("_SmoothnessRemapMax", 1f);
                    m.SetFloat("_AORemapMin", 0f); m.SetFloat("_AORemapMax", 1f);
                }
                break;
            case "VGlass":
                m = new Material(Rp.Lit());
                Rp.SetColor(m, new Color(0.06f, 0.09f, 0.1f, 0.42f)); Rp.SetSmoothness(m, 0.94f); Rp.SetMetallic(m, 0f); Rp.MakeTransparent(m);
                break;
            case "VLampHead": m = Lens(new Color(0.86f, 0.87f, 0.85f)); break;
            case "VLampTail": m = Lens(new Color(0.45f, 0.03f, 0.03f)); break;
            case "VLampAmber": m = Lens(new Color(0.75f, 0.36f, 0.04f)); break;
            case "VLampWhite": m = Lens(new Color(0.8f, 0.8f, 0.8f)); break;
            case "VPlate":
                var plate = Resources.Load<Texture2D>("Models/Vehicles/Plates/" + (Regions.IsEgypt ? "Plate_Delta" : "Plate_Najd"));
                m = Lens(new Color(0.88f, 0.86f, 0.78f));
                if (plate != null) { Rp.SetColor(m, Color.white); Rp.SetBaseMap(m, plate); }
                Rp.SetSmoothness(m, 0.35f);
                break;
            default: return null;
        }
        m.name = n + " " + id;
        mats[key] = m;
        return m;
    }

    private static Material Lens(Color c) { var m = new Material(Rp.Lit()); Rp.SetColor(m, c); Rp.SetSmoothness(m, 0.88f); Rp.SetMetallic(m, 0f); return m; }

    private static Texture2D Tex(string path, bool detailed)
    {
        Texture2D t = detailed ? null : Resources.Load<Texture2D>(path + "_1K");
        return t != null ? t : Resources.Load<Texture2D>(path);
    }
}
