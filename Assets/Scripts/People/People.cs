using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Puts people into the world. Build.TryModelHeight asks here first for every "Characters/..." model, so shopkeepers, workers, buyers,
/// villagers, drivers, co-op players and the player all get the new bodies; the old Kenney models stay as the fallback
/// (data missing, or People.Enabled = false). Clothes go through NpcWardrobe.Dress / Appearance as before.
/// </summary>
public static class People
{
    /// <summary>Off: the old models are used (fallback, tests).</summary>
    public static bool Enabled = true;
    public static bool Available => Enabled && PeopleData.Load();
    /// <summary>Share of the screen height at which the next level of detail / nothing is drawn.</summary>
    public const float Lod1At = 0.34f, Lod2At = 0.12f, CullAt = 0.012f;

    /// <summary>parts: the order they lie in the meshes. Looks with the same parts share a set even when they list them in another order.</summary>
    public class MeshSet { public Mesh[] lods; public int[][] keys; public int[] parts; }
    private static readonly Dictionary<string, MeshSet> meshes = new Dictionary<string, MeshSet>();
    private static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
    public static int MeshSets => meshes.Count;
    public static int MaterialCount => materials.Count;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Enabled = true; meshes.Clear(); materials.Clear(); }

    /// <summary>A new person under parent, facing +z, feet on the parent's origin; null when the data is missing. Already dressed for the region.</summary>
    public static GameObject Create(string modelName, Transform parent, float height)
    {
        if (!Available) return null;
        var go = new GameObject(modelName);
        go.transform.SetParent(parent, false);
        var p = go.AddComponent<PersonBody>();
        bool female = modelName.Contains("female");
        int seed = 0; if (parent != null) foreach (char c in parent.name + Mathf.RoundToInt(parent.position.x * 3f) + Mathf.RoundToInt(parent.position.z * 3f)) seed = (seed * 31 + c) & 0xffff;
        // sizes under 1.4 m were seated drivers of the old models: keep them small enough for today's cabs
        if (height > 0.1f && height < 1.4f) go.transform.localScale = Vector3.one * Mathf.Clamp(height / 1.4f, 0.6f, 1f);
        p.Wear(PersonLook.Regional(NpcWardrobe.EgyptianRegion, female, seed));
        return go;
    }

    public static PersonBody BodyOf(GameObject character)
    {
        if (character == null) return null;
        var all = character.GetComponentsInChildren<PersonBody>(true);   // also when switched off (drivers, the player in first person)
        return all.Length > 0 ? all[0] : null;
    }

    public static MeshSet Meshes(PersonLook look)
    {
        string key = look.MeshKey; MeshSet set;
        if (meshes.TryGetValue(key, out set) && set.lods[0] != null) return set;
        int body = Mathf.Max(0, PeopleData.BodyIndex(look.body)); var parts = new List<int>();
        foreach (var n in look.parts) { int i = PeopleData.PartIndex(n); if (i >= 0 && PeopleData.ShapeOf(body, i) != null) parts.Add(i); }
        set = new MeshSet { lods = new Mesh[3], keys = new int[3][], parts = parts.ToArray() }; var keys = new List<int>();
        for (int l = 0; l < 3; l++) { set.lods[l] = PeopleData.Build(body, parts, l, keys); set.keys[l] = keys.ToArray(); if (look.parts.Contains("bisht")) ClothLayers.Settle(set.lods[l], body, set.parts, l); }
        meshes[key] = set;
        return set;
    }

    private static readonly string[] AtlasNames = { "people_skin", "people_cloth_a", "people_cloth_b", "people_hair", "people_cloth_c" };
    /// <summary>Printed cloth: cloth atlas a in other weaves, same layout and normal map.</summary>
    public const int Printed = 4;

    /// <summary>Material of an atlas in a colour (one per colour, shared): the shipped material asset, else one made in code.</summary>
    public static Material MaterialFor(int atlas, Color c)
    {
        string key = atlas + ColorUtility.ToHtmlStringRGB(c); Material m;
        if (materials.TryGetValue(key, out m) && m != null) return m;
        string n = AtlasNames[atlas]; var asset = Resources.Load<Material>("People/" + n);
        if (asset != null && asset.shader != null && asset.shader.isSupported && Rp.IsHdrpLit(asset) == Rp.IsHdrp) m = new Material(asset);
        else
        {
            m = new Material(Rp.Lit());
            Rp.SetBaseMap(m, Resources.Load<Texture2D>("People/" + n));
            if (atlas != 3) Rp.SetNormalMap(m, Resources.Load<Texture2D>("People/" + (atlas == Printed ? AtlasNames[1] : n) + "_n"));
            Rp.SetMetallic(m, 0f);
            if (atlas == 3 && m.HasProperty("_AlphaClip")) { m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.42f); m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = 2450; }
            if (atlas != 0 && m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
        }
        m.name = n; m.enableInstancing = true;
        Rp.SetColor(m, c);
        Rp.SetSmoothness(m, atlas == 0 ? 0.42f : atlas == 3 ? 0.38f : 0.14f);
        materials[key] = m;
        return m;
    }
}
