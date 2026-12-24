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

    public class MeshSet { public Mesh[] lods; public int[][] keys; }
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
        set = new MeshSet { lods = new Mesh[3], keys = new int[3][] }; var keys = new List<int>();
        for (int l = 0; l < 3; l++) { set.lods[l] = PeopleData.Build(body, parts, l, keys); set.keys[l] = keys.ToArray(); }
        meshes[key] = set;
        return set;
    }

    private static readonly string[] AtlasNames = { "people_skin", "people_cloth_a", "people_cloth_b", "people_hair" };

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
            if (atlas != 3) Rp.SetNormalMap(m, Resources.Load<Texture2D>("People/" + n + "_n"));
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

/// <summary>One person: the skeleton, three skinned levels of detail and the clips. Wear() changes clothes at any time.</summary>
public class PersonBody : MonoBehaviour
{
    public PersonLook Look { get; private set; }
    public PeopleData.Body Data { get; private set; }
    public Transform[] Bones { get; private set; }
    public int BuiltVertices { get; private set; }
    private readonly SkinnedMeshRenderer[] skins = new SkinnedMeshRenderer[3];
    private Animation anim;
    private GameObject tool;

    public Transform Bone(string name) { int i = System.Array.IndexOf(PeopleData.BoneNames, name); return i < 0 || Bones == null ? null : Bones[i]; }
    public SkinnedMeshRenderer Skin(int lod) => skins[lod];

    public void Wear(PersonLook look)
    {
        int bi = Mathf.Max(0, PeopleData.BodyIndex(look.body)); var data = PeopleData.Bodies[bi];
        Look = look;
        if (Data != data) Skeleton(data);
        var set = People.Meshes(look);
        for (int l = 0; l < 3; l++)
        {
            var r = skins[l]; r.sharedMesh = set.lods[l];
            var ms = new Material[set.keys[l].Length];
            for (int i = 0; i < ms.Length; i++)
            {
                int ch = set.keys[l][i] % 8;
                Color c = ch == PeopleData.Skin ? look.skin : ch == PeopleData.Main ? look.main : ch == PeopleData.Head ? look.head : ch == PeopleData.Hair ? look.hair : Color.white;
                ms[i] = People.MaterialFor(set.keys[l][i] / 8, c);
            }
            r.sharedMaterials = ms;
            r.localBounds = new Bounds(new Vector3(0f, data.height * 0.5f, 0f), new Vector3(1.8f, data.height + 0.6f, 1.8f));
        }
        BuiltVertices = set.lods[0].vertexCount;
    }

    private void Skeleton(PeopleData.Body data)
    {
        Data = data; int n = PeopleData.BoneNames.Length; bool fresh = Bones == null;
        Transform rig;
        if (fresh)
        {
            rig = new GameObject("Rig").transform; rig.SetParent(transform, false); Bones = new Transform[n];
            for (int i = 0; i < n; i++) { Bones[i] = new GameObject(PeopleData.BoneNames[i]).transform; Bones[i].SetParent(PeopleData.Parents[i] < 0 ? rig : Bones[PeopleData.Parents[i]], false); }
        }
        else rig = Bones[0].parent;
        rig.localPosition = data.joints[0];
        for (int i = 0; i < n; i++) { int p = PeopleData.Parents[i]; Bones[i].localPosition = p < 0 ? Vector3.zero : data.joints[i] - data.joints[p]; }
        if (fresh)
        {
            for (int l = 0; l < 3; l++)
            {
                var go = new GameObject(l == 0 ? "Person" : "Person LOD" + l); go.transform.SetParent(transform, false); go.layer = gameObject.layer;
                var r = go.AddComponent<SkinnedMeshRenderer>();
                r.bones = Bones; r.updateWhenOffscreen = false; r.receiveShadows = true; r.quality = l == 0 ? SkinQuality.Bone4 : SkinQuality.Bone2;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; skins[l] = r;
            }
            var lod = gameObject.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(People.Lod1At, new Renderer[] { skins[0] }), new LOD(People.Lod2At, new Renderer[] { skins[1] }), new LOD(People.CullAt, new Renderer[] { skins[2] }) });
            lod.RecalculateBounds();
            anim = gameObject.AddComponent<Animation>();
            anim.playAutomatically = false; anim.cullingType = AnimationCullingType.BasedOnRenderers;
        }
        // legs of another length: the clip set of that length replaces the old one
        string playing = current;
        foreach (var c in PeopleData.ClipsFor(data.LegLength)) anim.AddClip(c, c.name);
        anim.Play(string.IsNullOrEmpty(playing) ? "idle" : playing);
    }

    private string current;
    /// <summary>Blend to a clip by its exact name (idle, walk, run, talk, sit, drive, work-hoe, work-sow, work-pick, work-water, kneel-work, carry-walk, emote-greet, emote-wave...).</summary>
    public bool Play(string clip, float blend = 0.3f)
    {
        if (anim == null || anim[clip] == null) return false;
        if (current == clip) return true;
        anim.CrossFade(clip, blend); current = clip;
        Hold(clip == "work-hoe");
        return true;
    }

    /// <summary>Show or put away the hoe in the hands (it points along the thumb side, as the hoeing clip holds it).</summary>
    public void Hold(bool on)
    {
        if (on && tool == null)
        {
            var hand = Bone("RightHand"); int h = System.Array.IndexOf(PeopleData.BoneNames, "RightHand");
            Vector3 f = (Data.joints[h + 1] - Data.joints[h]).normalized, t = Data.joints[h + 2] - Data.joints[h]; t = (t - f * Vector3.Dot(t, f)).normalized;
            tool = new GameObject("Hoe"); tool.transform.SetParent(hand, false);
            tool.transform.localPosition = f * 0.085f + Vector3.Cross(f, t) * ToolSide;
            tool.transform.localRotation = Quaternion.LookRotation(t, f);
            var wood = Build.Mat(new Color(0.46f, 0.32f, 0.2f), 0.2f); var iron = Build.Mat(new Color(0.32f, 0.32f, 0.34f), 0.45f);
            Build.Part(PrimitiveType.Cylinder, tool.transform, new Vector3(0f, 0f, 0.12f), new Vector3(0.032f, 0.62f, 0.032f), wood, "Handle", new Vector3(90f, 0f, 0f));
            Build.Part(PrimitiveType.Cube, tool.transform, new Vector3(0f, -0.09f, 0.72f), new Vector3(0.14f, 0.2f, 0.012f), iron, "Blade", new Vector3(12f, 0f, 0f));
            foreach (var c in tool.GetComponentsInChildren<Collider>(true)) Destroy(c);
        }
        if (tool != null && tool.activeSelf != on) tool.SetActive(on);
    }
    public const float ToolSide = 0.025f;
}
