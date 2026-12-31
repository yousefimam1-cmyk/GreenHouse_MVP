using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The visible animal: model, coat, skeleton (AnimalPoser) and levels of detail. Put it on any object that something else
/// moves (pen herd, pets, wildlife, a bumped animal): it measures how fast the object really goes and walks accordingly.
/// Detail by distance: full mesh posed every frame, a lighter mesh posed every 2nd to 4th frame, then small still meshes
/// flipped like a flick book (no skinning, instanced), then nothing. AnimalDirector runs them all from one Update.
/// Models and coats: Tools/blender/animals -> Resources/Models/Animals. Without the file TryAttach returns null and the
/// caller keeps its old body.
/// </summary>
public class AnimalBody : MonoBehaviour
{
    public const string Path = "Models/Animals/";
    public static readonly List<AnimalBody> All = new List<AnimalBody>();
    private static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { All.Clear(); materials.Clear(); }

    public AnimalSpecies Species { get; private set; }
    public AnimalPoser Pose { get; private set; }
    public string Coat { get; private set; } = "";
    public int Level { get; private set; } = -1;          // 0 near, 1 mid, 2 far, 3 hidden
    /// <summary>Not drawn at all (pets while a film runs).</summary>
    public bool Hidden { get => hidden; set { if (hidden == value) return; hidden = value; Show(hidden ? 3 : 0); } }
    private bool hidden;
    /// <summary>Follow the slope of the ground (not for fliers and fish).</summary>
    public bool OnGround = true;
    public GameObject Model { get; private set; }

    private Transform tilt;
    private Renderer near, mid, wings, folded;
    private readonly List<Renderer> far = new List<Renderer>();
    private readonly List<string> farNames = new List<string>();
    private int farShown = -1, skip;
    private Vector3 last; private float lastYaw, owed, slopeTimer, slope, lift, size = 1f; private bool hasLast;

    public static bool Has(string id) => AnimalSpecies.Get(id) != null && Resources.Load<GameObject>(Path + id) != null;

    /// <summary>Give an object an animal body; null when there is no such model (yet).</summary>
    public static AnimalBody TryAttach(GameObject host, string id, int seed, string coat = null)
    {
        var sp = AnimalSpecies.Get(id); if (host == null || sp == null) return null;
        var prefab = Resources.Load<GameObject>(Path + id); if (prefab == null) return null;
        var b = host.AddComponent<AnimalBody>();
        b.tilt = new GameObject("Slope").transform; b.tilt.SetParent(host.transform, false);
        var m = Object.Instantiate(prefab, b.tilt, false); m.name = id; if (!m.activeSelf) m.SetActive(true);
        b.Model = m; b.Species = sp;
        foreach (var c in m.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
        foreach (var an in m.GetComponentsInChildren<Animation>(true)) an.enabled = false;
        foreach (var r in m.GetComponentsInChildren<Renderer>(true))
        {
            string n = r.gameObject.name.ToLowerInvariant();
            if (n.Contains("_far")) { b.far.Add(r); b.farNames.Add(n.Substring(n.IndexOf("_far") + 4)); }
            else if (n.Contains("_mid")) b.mid = r; else if (n.Contains("_wings")) b.wings = r; else if (n.Contains("_folded")) b.folded = r; else if (n.Contains("_near")) b.near = r;
        }
        b.Fit(seed);
        b.SetCoat(coat ?? sp.Coat(seed, Delta));
        b.size = Mathf.Clamp(sp.halfLength / 1.1f, 0.22f, 1.25f);
        b.Show(0);
        return b;
    }

    /// <summary>The importer's units and facing do not matter: the bones tell how big the model is and where its head is.</summary>
    private void Fit(int seed)
    {
        Pose = new AnimalPoser(tilt, Species, seed);
        if (!Pose.Bound) return;
        Transform head = null, body = null;
        foreach (var kv in Pose.Bones) { if (kv.Key == "head") head = kv.Value; else if (kv.Key == "body") body = kv.Value; }
        bool again = false;
        if (head != null && body != null && tilt.InverseTransformPoint(head.position).z < tilt.InverseTransformPoint(body.position).z) { Model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * Model.transform.localRotation; again = true; }
        float k = Species.leg > 0f ? Species.leg / Mathf.Max(1e-4f, Pose.LegLength) : 1f;
        if (Species.kind != AnimalKind.Fish && (k > 1.03f || k < 0.97f)) { Model.transform.localScale = Model.transform.localScale * k; again = true; }
        if (again) Pose = new AnimalPoser(tilt, Species, seed);
    }

    public static bool Delta => Regions.CurrentId == "nile_delta";

    /// <summary>Rides along in a vehicle: it moves, its legs don't.</summary>
    public bool Carried;

    public void SetCoat(string coat)
    {
        Coat = coat ?? "";
        var fur = Mat(Species.id, Coat, false); var eye = Mat(Species.id, Coat, true);
        if (fur == null) return;
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            var ms = r.sharedMaterials; int n = ms != null && ms.Length > 0 ? ms.Length : 1; var set = new Material[n];
            for (int i = 0; i < n; i++) set[i] = i == 1 ? eye : fur;
            r.sharedMaterials = set; r.receiveShadows = true;
        }
    }

    private static Material Mat(string id, string coat, bool eye)
    {
        string key = id + "/" + coat + (eye ? "/eye" : "");
        if (materials.TryGetValue(key, out var m) && m != null) return m;
        string file = Path + "Textures/" + id + (string.IsNullOrEmpty(coat) ? "" : "_" + coat);
        m = new Material(Rp.Lit()) { name = "Animal " + key };
        Rp.SetColor(m, Color.white); Rp.SetMetallic(m, 0f);
        var d = Resources.Load<Texture2D>(file + "_d"); if (d != null) Rp.SetBaseMap(m, d);
        if (!eye) { var n = Resources.Load<Texture2D>(Path + "Textures/" + id + "_n"); if (n != null) Rp.SetNormalMap(m, n); }
        Rp.SetSmoothness(m, eye ? 0.93f : id == "buffalo" ? 0.34f : id == "horse" ? 0.3f : id == "fish" ? 0.62f : 0.12f);
        m.enableInstancing = true;
        materials[key] = m; return m;
    }

    private void OnEnable() { if (!All.Contains(this)) All.Add(this); hasLast = false; }
    private void OnDisable() => All.Remove(this);

    /// <summary>Distance bands of this animal (m): full detail, light detail, still pictures.</summary>
    public Vector3 Bands => new Vector3(16f, 58f, 300f) * (size * AnimalDirector.Detail);

    public static int LevelFor(float distance, Vector3 bands, int now)
    {
        // a little slack so an animal on the border does not flicker
        float s = 1.08f;
        int l = distance < bands.x * (now == 0 ? s : 1f) ? 0 : distance < bands.y * (now >= 0 && now <= 1 ? s : 1f) ? 1 : distance < bands.z * (now >= 0 && now <= 2 ? s : 1f) ? 2 : 3;
        return l;
    }

    private void Show(int level)
    {
        if (level == 0 && near == null) level = 1;
        Level = level;
        bool skinned = level <= 1, flying = Pose != null && Pose.FlyNow > 0.04f;
        if (near != null) near.enabled = level == 0 || (level == 1 && mid == null);
        if (mid != null) mid.enabled = level == 1;
        if (wings != null) wings.enabled = skinned && flying;
        if (folded != null) folded.enabled = skinned && !flying;
        if (far.Count == 0 && level == 2) { if (mid != null) mid.enabled = true; else if (near != null) near.enabled = true; }
        var shadow = level == 0 || (level == 1 && size > 0.4f) ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        if (near != null) near.shadowCastingMode = shadow; if (mid != null) mid.shadowCastingMode = shadow;
        farShown = -1; for (int i = 0; i < far.Count; i++) far[i].enabled = false;
        if (level == 2) Flick();
    }

    /// <summary>Show the right level again after something else switched renderers (pets are never to disappear).</summary>
    public void Refresh()
    {
        if (hidden) return;
        Show(Mathf.Clamp(Level, 0, 2));
        foreach (var r in new[] { near, mid, wings, folded }) { var k = r as SkinnedMeshRenderer; if (k != null) k.updateWhenOffscreen = true; }
    }

    /// <summary>Name of the still picture that fits what the animal does.</summary>
    public string FarPose()
    {
        if (Pose.FlyNow > 0.3f) return "fly" + (Pose.Flap < 0.2f ? 1 : Mathf.FloorToInt(Time.time * 7f + Pose.Phase * 3f) % 3);
        if (Pose.LieNow > 0.5f || Pose.SitNow > 0.5f) return "lie";
        if (Pose.Speed > 0.08f) return "walk" + Mathf.Clamp(Mathf.FloorToInt(Pose.Phase * 4f), 0, 3);
        return Pose.GrazeNow > 0.5f ? "graze" : "stand";
    }

    private void Flick()
    {
        if (far.Count == 0) return;
        int want = farNames.IndexOf(FarPose()); if (want < 0) want = Mathf.Max(0, farNames.IndexOf("stand"));
        if (want == farShown) return;
        if (farShown >= 0) far[farShown].enabled = false;
        far[want].enabled = true; farShown = want;
    }

    /// <summary>Called by AnimalDirector: camera distance decides how much work this animal gets.</summary>
    public void Run(float dt, Vector3 eye, int frame)
    {
        if (Level >= 3 && hasLast && (frame & 7) != 0) return;   // not drawn (far away): look again every 8th frame
        Vector3 p = transform.position; float yaw = transform.eulerAngles.y;
        owed += dt;
        float d = (p - eye).magnitude; int level = hidden ? 3 : LevelFor(d, Bands, Level);
        bool flying = Pose.FlyNow > 0.04f;
        if (level != Level || (wings != null && level <= 1 && wings.enabled != flying)) Show(level);
        if (Level >= 3) { owed = 0f; last = p; lastYaw = yaw; hasLast = true; return; }
        int every = Level == 0 ? 1 : Level == 2 ? 6 : d < Bands.y * 0.5f ? 2 : 4;
        if (++skip < every) return;
        skip = 0; dt = Mathf.Min(owed, 0.25f);
        if (owed <= 0f) return;
        if (hasLast)
        {
            Vector3 v = (p - last) / owed; if (Species.kind != AnimalKind.Fish && !flying) v.y = 0f;
            float speed = v.magnitude; if (speed > 25f || Carried) speed = 0f;      // moved elsewhere or carried, not walked
            Pose.Speed = speed; Pose.Turn = Mathf.DeltaAngle(lastYaw, yaw) / owed;
        }
        last = p; lastYaw = yaw; hasLast = true; owed = 0f;
        if (Level == 2) { if (OnGround && Species.rideable && Pose.LegCount == 4) Stand(dt); Pose.Tick(dt); Flick(); return; }
        var r = Level == 0 ? near : mid != null ? mid : near;
        if (r != null && !r.isVisible && frame % 8 != 0) return;           // out of view: keep the state, skip the bones
        if (OnGround && Species.rideable && Pose.LegCount == 4) Stand(dt); else
        {
            if (OnGround && Level == 0 && Species.halfLength > 0.25f && (slopeTimer -= dt) <= 0f)
            {
                slopeTimer = 0.18f; float h = Species.halfLength * 0.55f * transform.localScale.x; Vector3 f = transform.forward * h;
                float a = Build.GroundNear(p + f, 1.5f, 4f).y, b = Build.GroundNear(p - f, 1.5f, 4f).y;
                slope = Mathf.Clamp(-Mathf.Atan2(a - b, 2f * h) * Mathf.Rad2Deg, -24f, 24f); lift = Mathf.Clamp((a + b) * 0.5f - p.y, -0.4f, 0.4f);
            }
            if (OnGround && Species.halfLength > 0.25f)
            {
                float k = 1f - Mathf.Exp(-dt * 7f); slopeNow += (slope - slopeNow) * k; liftNow += (lift - liftNow) * k;
                tilt.localRotation = Quaternion.Euler(slopeNow, 0f, 0f); tilt.localPosition = new Vector3(0f, liftNow / Mathf.Max(0.1f, transform.localScale.y), 0f);
            }
        }
        Pose.Tick(dt);
    }
    private float slopeNow, liftNow;
    private readonly float[] under = new float[4]; private bool stood; private Vector3 stoodAt;
    public const float MaxSlope = 30f;

    /// <summary>
    /// Horse, camel and donkey on a slope: the body lies along the line between the ground under the fore and the hind feet (smooth, up to
    /// MaxSlope), and what is left at each foot (crest, hollow, cross slope, the lag of the smoothing) is taken up by that leg.
    /// </summary>
    public void Stand(float dt)
    {
        float s = Mathf.Max(0.05f, transform.lossyScale.y), L = Pose.LegLength; Vector3 p = transform.position; bool moved = !stood || (p - stoodAt).sqrMagnitude > 0.0001f || Mathf.Abs(Pose.Turn) > 2f;
        Vector3 f = Pose.Stand(0), h = Pose.Stand(2); float zf = f.z * s, zh = h.z * s;
        if (moved || (slopeTimer -= dt) <= 0f)
        {
            slopeTimer = 0.4f; stoodAt = p; var flat = Quaternion.Euler(0f, transform.eulerAngles.y, 0f); float level = Mathf.Cos(slopeNow * Mathf.Deg2Rad);
            foreAt = Sand(p, flat, s, 0f, zf); hindAt = Sand(p, flat, s, 0f, zh); for (int i = 0; i < 4; i++) { under[i] = Sand(p, flat, s, Pose.Stand(i).x * s, (Pose.Stand(i).z + Pose.Reached[i]) * s * level); at[i] = (Pose.Stand(i).z + Pose.Reached[i]) * s; }
        }
        slope = Mathf.Clamp(-Mathf.Atan2(foreAt - hindAt, Mathf.Max(0.1f, zf - zh)) * Mathf.Rad2Deg, -MaxSlope, MaxSlope); lift = (foreAt + hindAt) * 0.5f + (zf + zh) * 0.5f * Mathf.Tan(slope * Mathf.Deg2Rad);
        float k = stood ? 1f - Mathf.Exp(-dt * 14f) : 1f; stood = true; slopeNow += (slope - slopeNow) * k; liftNow += (lift - liftNow) * k;
        float up = Mathf.Cos(slopeNow * Mathf.Deg2Rad), down = Mathf.Sin(slopeNow * Mathf.Deg2Rad), reach = 0.3f * L;
        // legs are nearly straight at rest, so they bend but hardly stretch: the body comes down to the lowest foot
        float low = 0f; for (int i = 0; i < 4; i++) { Pose.Uneven[i] = Mathf.Clamp((under[i] - liftNow + at[i] * down) * up / s, -reach, reach); low = Mathf.Min(low, Pose.Uneven[i] + 0.012f * L); }
        lowNow += (low - lowNow) * k; for (int i = 0; i < 4; i++) Pose.Uneven[i] -= lowNow;
        tilt.localRotation = Quaternion.Euler(slopeNow, 0f, 0f); tilt.localPosition = new Vector3(0f, liftNow / s + lowNow / up, 0f);
    }
    private static float Sand(Vector3 p, Quaternion yaw, float s, float x, float z) => Mathf.Clamp(Build.GroundNear(p + yaw * new Vector3(x, 0f, z), 1.6f, 3f).y - p.y, -1.4f * s, 1.4f * s);
    private float foreAt, hindAt, lowNow; private readonly float[] at = new float[4];
    /// <summary>How far the body is pitched to the slope now (degrees, nose down positive).</summary>
    public float SlopeNow => slopeNow;

    /// <summary>Turn what the herd logic says into a pose.</summary>
    public void Apply(HerdAgent a, bool heldFeed = false)
    {
        var q = Pose; bool here = a.arrived; var d = a.doing;
        q.Graze = here && (d == AnimalDoing.Graze || d == AnimalDoing.Eat || d == AnimalDoing.Drink) || (d == AnimalDoing.Come && here && heldFeed) ? 1f : 0f;
        q.FeedHeight = a.spot != null ? a.spot.height / Mathf.Max(0.2f, a.scale) : d == AnimalDoing.Come ? 0.95f : 0.02f * q.LegLength;
        bool down = here && (d == AnimalDoing.Rest || d == AnimalDoing.Sleep), standing = Species.id == "horse" || Species.id == "donkey";
        q.Lie = down && !(standing && (a.id & 3) != 0) ? 1f : 0f; q.Sit = 0f; q.Sleep = here && d == AnimalDoing.Sleep ? 1f : 0f;
        q.Chew = Species.ruminant && here && (d == AnimalDoing.Rest || d == AnimalDoing.Idle && (a.id & 1) == 0) ? 1f : 0f;
        q.Alert = a.alert;
        float h = -a.heading * Mathf.Deg2Rad, dx = a.look.x - a.pos.x, dz = a.look.z - a.pos.z;
        Look(a.hasLook, new Vector3(dx * Mathf.Cos(h) + dz * Mathf.Sin(h), 0f, -dx * Mathf.Sin(h) + dz * Mathf.Cos(h)));
    }

    /// <summary>Turn the head towards a point in the animal's own space (x right, z forward).</summary>
    public void Look(bool on, Vector3 localTarget)
    {
        if (!on) { Pose.LookYaw = 0f; Pose.LookPitch = 0f; return; }
        Vector3 to = localTarget;
        Pose.LookYaw = Mathf.DeltaAngle(0f, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg); Pose.LookPitch = 0f;
        if (Mathf.Abs(Pose.LookYaw) > 130f) Pose.LookYaw = 0f;
    }
}
