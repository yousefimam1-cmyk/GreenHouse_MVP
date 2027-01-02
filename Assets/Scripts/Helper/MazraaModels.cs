using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Our own Blender-made models (Tools/blender, Assets/Resources/Models/Mazraa/&lt;Group&gt;/&lt;Name&gt;.fbx; list in
/// MODELS.md). All are in metres with the origin on the ground, face +Z, and carry LOD0-2 and one HDRP/Lit material.
/// Spawn("NajdHouse/NajdHouse_1", parent, "Barn") gives the new model, or today's model (the fallback id of the
/// model catalog) when the new one is not in the build, or null: the caller then keeps its primitive placeholder.
/// </summary>
public static class MazraaModels
{
    public const string Root = "Mazraa/";

    public static bool Has(string name) => !string.IsNullOrEmpty(name) && Resources.Load<GameObject>("Models/" + Root + name) != null;

    /// <summary>Spawn at real size (no fitting). name = "Group/Name". fallbackId = id for Build.TryModel when ours is missing.</summary>
    public static GameObject Spawn(string name, Transform parent, string fallbackId = null, float fallbackFit = 0f)
    {
        GameObject go = Has(name) ? Build.TryModel(Root + name, parent) : null;
        if (go != null) TreeMark.Put(go, TreeMark.Species(name));   // look at it and read its name (TreeNames)
        if (go == null && !string.IsNullOrEmpty(fallbackId)) go = Build.TryModel(fallbackId, parent, fallbackFit, 0f);
        return go;
    }

    /// <summary>
    /// Put our well on a scene well whose old model is broken or missing: hides the old renderers, keeps colliders and
    /// scripts, and returns the windlass ("Handle", turns about its local X) or null when our model is not in the build.
    /// </summary>
    public static Transform DressWell(Transform well)
    {
        if (well == null || !Has("Well/Well")) return null;
        var old = well.GetComponentsInChildren<Renderer>(true);
        var go = Build.TryModel(Root + "Well/Well", well);
        if (go == null) return null;
        foreach (var r in old) if (r != null) r.enabled = false;
        Vector3 s = well.lossyScale;
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = new Vector3(Inv(s.x), Inv(s.y), Inv(s.z));   // real metres whatever the scene object's scale
        WorldSolids.Fit(go.transform, "Well/Well", Vector3.zero);
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t != null && t.name == "Handle") return t;
        return go.transform;
    }

    public const string Zir = "Props/WaterJar";
    // colour variants of the one texture set: as baked, older and paler, darker red
    private static readonly Color[] ZirTints = { Color.white, new Color(0.86f, 0.9f, 0.88f), new Color(0.9f, 0.76f, 0.7f) };
    private static readonly Dictionary<(Material, Color), Material> tinted = new Dictionary<(Material, Color), Material>();

    /// <summary>Give the zir at a spot one of its colours (the same spot always the same colour).</summary>
    public static void TintZir(GameObject go, float x, float z)
    {
        int v = (int)Mathf.Repeat(Mathf.Floor(x * 3f + z * 7f), 3f);
        if (v != 0) Tint(go, ZirTints[v]);
    }

    /// <summary>Colour variant of a model without a second texture: one shared material copy per colour.</summary>
    public static void Tint(GameObject go, Color colour)
    {
        if (go == null) return;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            var src = r.sharedMaterial; if (src == null) continue;
            if (!tinted.TryGetValue((src, colour), out var m) || m == null)
            {
                tinted[(src, colour)] = m = new Material(src) { name = src.name + " tint" };
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", colour);
                if (m.HasProperty("_Color")) m.SetColor("_Color", colour);
            }
            r.sharedMaterial = m;
        }
    }

    private static float Inv(float v) => Mathf.Abs(v) < 1e-4f ? 1f : 1f / v;
}
