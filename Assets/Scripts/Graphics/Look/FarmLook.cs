using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Farm buildings at the town's level: the pen, stalls, stands, tanks and pads are built from plain coloured boxes
/// (Build.Mat), which read as plastic next to the textured town. This gives each large box or cylinder the CC0 look
/// material its colour stands for (wood, plaster, concrete, cloth), tinted to keep the colour, with world-scale UVs.
/// Small parts, metal, glass, lights and models are left alone. Safe to call again (new objects only).
/// </summary>
public static class FarmLook
{
    private static readonly string[] Roots =
    {
        "Animal Pen", "Roadside Stand", "Shop Stall", "Fish Reservoir", "Aquaculture Tanks", "LoadingBay", "Market",
        "Daily Quest Board", "Collection Crate", "Produce Crate", "Hay Bale", "Orchard", "Utility Yard", "Utilities Yard", "Farm Storage", "Irrigation Network",
        "Dovecote", "Animal Records Board", "Pen Shade", "Flower Stall", "Festival Stand",
    };
    private static readonly HashSet<int> done = new HashSet<int>();
    /// <summary>Renderers dressed so far (tests / diagnostics).</summary>
    public static int Dressed { get; private set; }
    public const float MinSize = 0.9f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { done.Clear(); Dressed = 0; }

    public static int Dress()
    {
        int n = 0;
        // glass and plastic sheets let the sun through: a greenhouse was pitch dark inside because its glazing cast full shadows
        foreach (var g in Object.FindObjectsByType<GreenhouseManager>(FindObjectsSortMode.None))
            foreach (var r in g.GetComponentsInChildren<MeshRenderer>(true))
                if (r != null && r.sharedMaterial != null && r.sharedMaterial.renderQueue >= 2900) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        foreach (var name in Roots)
        {
            var root = GameObject.Find(name);
            if (root == null) continue;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (r == null || !done.Add(r.GetInstanceID())) continue;
                var mf = r.GetComponent<MeshFilter>();
                var m = r.sharedMaterial;
                if (mf == null || mf.sharedMesh == null || m == null || r.sharedMaterials == null || r.sharedMaterials.Length != 1) continue;
                string mesh = mf.sharedMesh.name ?? "";
                if (!mesh.StartsWith("Cube") && !mesh.StartsWith("Cylinder")) continue;
                if (m.renderQueue >= 2450 || Rp.GetBaseMap(m) != null) continue;                      // cut-out / glass / already textured
                if (m.HasProperty("_Metallic") && m.GetFloat("_Metallic") > 0.3f) continue;          // metal keeps its shine
                if (m.HasProperty("_EmissiveColor") && m.GetColor("_EmissiveColor").maxColorComponent > 0.01f) continue;   // lamps, beacons
                Vector3 s = r.bounds.size;
                if (Mathf.Max(s.x, Mathf.Max(s.y, s.z)) < MinSize) continue;
                Color c = Rp.GetColor(m);
                LookMat k = Pick(c);
                if (!LookLibrary.IsTextured(k)) continue;
                var copy = Object.Instantiate(mf.sharedMesh);
                copy.name = mesh + " (farm look)";
                LookLibrary.BoxUV(copy, r.transform.localToWorldMatrix, LookLibrary.TileSize(k));
                mf.sharedMesh = copy;
                r.sharedMaterial = LookLibrary.Tinted(k, Tint(c, LookLibrary.AverageColor(k)), 0.1f);
                n++;
            }
        }
        Dressed += n;
        return n;
    }

    /// <summary>The look material a flat colour stands for.</summary>
    public static LookMat Pick(Color c)
    {
        float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
        float sat = max <= 0.001f ? 0f : (max - min) / max;
        if (sat < 0.16f) return max > 0.8f ? LookMat.Plaster : LookMat.Concrete;                  // greys: concrete; near white: plaster
        if (c.r >= c.g && c.g >= c.b && max < 0.72f) return LookMat.Wood;                          // browns
        if (sat > 0.45f) return LookMat.Linen;                                                    // awnings, flags: cloth
        return LookMat.Plaster;
    }

    /// <summary>Tint that keeps the object's own colour under a texture of the given average (quantised: few materials).</summary>
    public static Color Tint(Color want, Color average)
    {
        var t = new Color(want.r / Mathf.Max(0.05f, average.r), want.g / Mathf.Max(0.05f, average.g), want.b / Mathf.Max(0.05f, average.b));
        float mx = Mathf.Max(1f, Mathf.Max(t.r, Mathf.Max(t.g, t.b)));
        return new Color(Mathf.Round(t.r / mx * 16f) / 16f, Mathf.Round(t.g / mx * 16f) / 16f, Mathf.Round(t.b / mx * 16f) / 16f, 1f);
    }
}
