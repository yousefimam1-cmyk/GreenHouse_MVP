using UnityEngine;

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
    private LODGroup group;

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
                int atlas = set.keys[l][i] / 8;
                if (atlas == 1 && (ch == PeopleData.Main && look.printMain || ch == PeopleData.Head && look.printHead)) atlas = People.Printed;
                ms[i] = People.MaterialFor(atlas, c);
            }
            r.sharedMaterials = ms;
            r.localBounds = new Bounds(new Vector3(0f, data.height * 0.5f, 0f), new Vector3(1.8f, data.height + 0.6f, 1.8f));
        }
        BuiltVertices = set.lods[0].vertexCount;
        if (group != null) group.RecalculateBounds();   // once the meshes are in: the size decides the level of detail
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
            group = lod;
            anim = gameObject.AddComponent<Animation>();
            anim.playAutomatically = false; anim.cullingType = AnimationCullingType.BasedOnRenderers;
        }
        // legs of another length: the clip set of that length replaces the old one
        string playing = current;
        foreach (var c in PeopleData.ClipsFor(data.LegLength)) anim.AddClip(c, c.name);
        anim.Play(string.IsNullOrEmpty(playing) ? "idle" : playing);
    }

    private string current;
    /// <summary>Where the hips are in a clip's first frame, from the feet's origin (to put someone on a seat).</summary>
    public Vector3 HipsIn(string clip)
    {
        foreach (var c in PeopleData.Clips) if (c.name == clip) return Vector3.Scale(Data.joints[0] + c.hips[0] * Data.LegLength, transform.localScale);
        return Data.joints[0];
    }

    /// <summary>Someone who is only seen from outside a car: gone sooner than people on foot.</summary>
    public void Small() { if (group == null) return; var l = group.GetLODs(); l[2].screenRelativeTransitionHeight = 0.03f; group.SetLODs(l); }

    /// <summary>A legacy Animation stops when its object is switched off (parked drivers, first person): go on where it was.</summary>
    private void OnEnable() { if (anim != null) anim.Play(string.IsNullOrEmpty(current) ? "idle" : current); }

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
