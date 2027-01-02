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
    private PersonTools tools;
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
        if (fresh) { gameObject.AddComponent<PersonFace>().Setup(this); feet = gameObject.AddComponent<PersonFeet>(); } feet.Setup(this);
        paced = null;
        // legs of another length: the clip set of that length replaces the old one
        string playing = played;
        foreach (var c in PeopleData.ClipsFor(data.LegLength)) anim.AddClip(c, c.name);
        paced = null;   // the clips were replaced: look the state up again
        anim.Play(string.IsNullOrEmpty(playing) ? "idle" : playing);
        if (fresh) Shift("idle");
    }

    /// <summary>Not everybody breathes and steps in time.</summary>
    private void Shift(string clip) { var st = anim[clip]; if (st != null) st.time = (Mathf.Abs(GetInstanceID()) % 97) / 97f * st.length; }

    /// <summary>The clip this person uses for a general one: women and the old have their own walk, some elders stand and stroll with their hands behind the back.</summary>
    public string Own(string clip)
    {
        bool woman = Data != null && (Data.sex == 1 || Data.sex == 3), old = Look.body != null && Look.body.Contains("old");
        if (clip == "walk") return woman && !old ? "walk-woman" : old ? "walk-old" : Look.parts != null && Look.parts.Contains("bisht") ? "walk-formal" : clip;
        if (clip == "idle" && !woman && (old || Look.parts != null && Look.parts.Contains("bisht"))) return "idle-back";
        return clip;
    }

    /// <summary>Metres a second at which the feet of a clip stand still on the ground (0: a clip on the spot).</summary>
    public float GroundSpeed(string clip) => PeopleData.GroundSpeed(Own(clip)) * (Data != null ? Data.LegLength : 0.86f) * Mathf.Max(0.3f, transform.lossyScale.y);

    /// <summary>The gait whose own speed is nearest to this one.</summary>
    public string Gait(float metresPerSecond)
    {
        float walk = GroundSpeed("walk"), run = GroundSpeed("run"), sprint = GroundSpeed("sprint");
        bool jogging = current == "run" || current == "sprint", flat = current == "sprint";
        if (metresPerSecond < Mathf.Sqrt(walk * run) * (jogging ? 0.9f : 1.1f)) return "walk";
        return metresPerSecond < Mathf.Sqrt(run * sprint) * (flat ? 0.95f : 1.05f) ? "run" : "sprint";
    }

    /// <summary>The walk keeps up with the ground: play the current clip at the rate that belongs to this speed.</summary>
    public void Pace(float metresPerSecond)
    {
        if (anim == null || string.IsNullOrEmpty(played)) return;
        if (!ReferenceEquals(paced, played)) { paced = played; paceSpeed = PeopleData.GroundSpeed(played); paceState = paceSpeed > 0f ? anim[played] : null; }   // looked up once per clip: the search makes garbage
        float v = paceSpeed; if (v <= 0f) return;
        var st = paceState; if (st == null) return;
        // near the camera the legs share a change of speed between longer steps and quicker ones, like people do
        float k = metresPerSecond / (v * Data.LegLength * Mathf.Max(0.3f, transform.lossyScale.y)), longer = feet != null && feet.Holding ? Mathf.Clamp(Mathf.Sqrt(k), 0.72f, 1.22f) : 1f;
        if (feet != null) feet.Stride = longer; st.speed = Mathf.Clamp(k / longer, 0.35f, 2.2f);
        if (fading != null) { if (Time.time < fadeEnd) fading.speed = st.speed * fading.length / Mathf.Max(0.1f, st.length); else fading = null; }   // both gaits put the same foot down while one turns into the other
    }

    /// <summary>After Pace: run the step the other way round.</summary>
    public void Backwards(bool on) { if (on && paceState != null && paceState.speed > 0f) { paceState.speed = -paceState.speed; if (fading != null) fading.speed = -Mathf.Abs(fading.speed); } }

    private PersonFeet feet; private AnimationState fading; private float fadeEnd, since; private bool otherFoot;
    /// <summary>The player's own body stands still in the picture: no motion blur on it.</summary>
    public void Sharp() { Player = true; for (int i = 0; i < 3; i++) if (skins[i] != null) { skins[i].skinnedMotionVectors = false; skins[i].motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion; } }
    /// <summary>The player's own body (third person).</summary>
    public bool Player { get; private set; }
    /// <summary>In a saddle or on a seat: somebody else places the legs.</summary>
    public bool Seated;
    /// <summary>A walking clip plays.</summary>
    public bool Walking { get; private set; }
    public bool Running => Walking && Time.time - since > 0.2f && (played == "run" || played == "sprint");
    /// <summary>A clip with both feet on the ground or walking (not sitting, kneeling, driving).</summary>
    public bool OnFeet { get; private set; } = true;
    private static bool Gaits(string c) => c != null && (c.StartsWith("walk", System.StringComparison.Ordinal) || c == "run" || c == "sprint" || c == "carry-walk");

    private string current, played, paced; private float paceSpeed; private AnimationState paceState;
    /// <summary>The general clip that plays (walk, idle, talk...).</summary>
    public string Current => current;
    /// <summary>The clip really on the body.</summary>
    public string Played => played;
    /// <summary>Where the hips are in a clip's first frame, from the feet's origin (to put someone on a seat).</summary>
    public Vector3 HipsIn(string clip)
    {
        foreach (var c in PeopleData.Clips) if (c.name == clip) return Vector3.Scale(Data.joints[0] + c.hips[0] * Data.LegLength, transform.localScale);
        return Data.joints[0];
    }

    /// <summary>Someone who is only seen from outside a car: gone sooner than people on foot.</summary>
    public void Small() { if (group == null) return; var l = group.GetLODs(); l[2].screenRelativeTransitionHeight = 0.03f; group.SetLODs(l); }

    /// <summary>A legacy Animation stops when its object is switched off (parked drivers, first person): go on where it was.</summary>
    private void OnEnable() { if (anim != null) anim.Play(string.IsNullOrEmpty(played) ? "idle" : played); }

    /// <summary>Blend to a clip by its exact name (idle, walk, run, talk, sit, drive, work-hoe, work-sow, work-pick, work-water, kneel-work, carry-walk, emote-greet, emote-wave...).</summary>
    public bool Play(string clip, float blend = 0.3f)
    {
        if (anim == null) return false;
        if (current == clip) return true;
        if (anim[clip] == null) return false;
        string own = Own(clip); if (anim[own] == null) own = clip;
        bool gait = Gaits(own), was = Gaits(played); var old = was ? anim[played] : null; float phase = old != null ? Mathf.Repeat(old.normalizedTime, 1f) : 0f; if (gait && !was) blend = Mathf.Min(blend, 0.2f);
        anim.CrossFade(own, blend); current = clip; played = own; since = Time.time; Walking = gait; OnFeet = !(own.StartsWith("sit", System.StringComparison.Ordinal) || own == "drive" || own == "kneel-work" || own == "crouch" || own == "jump" || own == "push");
        fading = null;
        if (gait && was) { anim[own].normalizedTime = phase; fading = old; fadeEnd = Time.time + blend; }   // from walking to running in step
        else if (gait) { anim[own].normalizedTime = (own == "run" || own == "sprint" ? 0.42f : 0.4f) + (otherFoot ? 0.5f : 0f); otherFoot = !otherFoot; }   // sets off with one foot under the body and the other on its way
        if (tools == null && PersonTools.For(clip) != PersonTools.Kind.None) tools = new PersonTools(this);
        if (tools != null) tools.Show(PersonTools.For(clip));
        return true;
    }

    /// <summary>What the hands hold now.</summary>
    public PersonTools.Kind Holding => tools != null ? tools.Shown : PersonTools.Kind.None;
}
