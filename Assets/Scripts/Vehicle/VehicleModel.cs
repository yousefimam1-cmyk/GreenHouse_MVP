using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The look of one catalogue vehicle: loads its model by name (Resources/Models/Vehicles/&lt;Id&gt;/&lt;Id&gt;) and finds the parts the
/// game moves (wheels, doors, steering wheel, lamps, anchors; names in docs of the vehicle models). While that file does not
/// exist a stand-in model of the right size is shown, and without any model plain boxes: a vehicle always works.
/// Used by owned vehicles, the farm's own truck and tractor, trailers and traffic.
/// </summary>
public class VehicleModel
{
    /// <summary>Sizes measured on the finished model (&lt;Id&gt;.json next to it); they win over the catalogue.</summary>
    [Serializable] public class ManifestSize { public float length, width, height; }
    [Serializable] public class Manifest { public ManifestSize size; public float wheelbase, track, wheelRadius, wheelWidth, massEmptyKg, massFullKg;
        public float length, width, height, track_rear, wheel_radius, wheel_width, wheel_width_rear, mass_empty, mass_full; }   // the pickups' and trucks' spelling

    public GameObject root;
    public bool real;                                   // the vehicle's own model (not a stand-in)
    public readonly List<Transform> wheels = new List<Transform>();
    public readonly List<Transform> doors = new List<Transform>();
    public Transform tailgate, steeringWheel, fork;
    public VehicleAtlas atlas;                          // colour and dirt of the vehicle's own model (null: stand-in)
    public readonly Dictionary<string, List<Renderer>> lamps = new Dictionary<string, List<Renderer>>();
    private readonly Dictionary<string, Transform> anchors = new Dictionary<string, Transform>();

    public Transform Anchor(string name) => anchors.TryGetValue(name.ToLowerInvariant(), out var t) ? t : null;
    public Renderer[] Lamps(params string[] keys)
    {
        var l = new List<Renderer>();
        foreach (var k in keys) if (lamps.TryGetValue(k, out var r)) l.AddRange(r);
        return l.ToArray();
    }

    public static string PathOf(string model) => "Vehicles/" + model + "/" + model;
    public static string PathOf(VehicleDef d) => d.kind == "combine" ? "Machines/" + d.model + "/" + d.model : PathOf(d.model);
    public static bool Exists(string model) => !string.IsNullOrEmpty(model) && Resources.Load<GameObject>("Models/" + PathOf(model)) != null;
    public static bool Exists(VehicleDef d) => d != null && !string.IsNullOrEmpty(d.model) && Resources.Load<GameObject>("Models/" + PathOf(d)) != null;

    /// <summary>Put the model's measured sizes into the definition (once, harmless to repeat).</summary>
    public static void ApplyManifest(VehicleDef d)
    {
        if (d == null || string.IsNullOrEmpty(d.model) || d.kind == "combine") return;   // machines keep their size in the catalogue
        var t = Resources.Load<TextAsset>("Models/" + PathOf(d.model));
        if (t == null || string.IsNullOrEmpty(t.text)) return;
        Manifest m = null;
        try { m = JsonUtility.FromJson<Manifest>(t.text); } catch (Exception e) { Debug.LogWarning("[Vehicles] " + d.model + ".json: " + e.Message); }
        if (m == null) return;
        if (m.size == null || m.size.length <= 0f) m.size = new ManifestSize { length = m.length, width = m.width, height = m.height };
        if (m.track <= 0f) m.track = m.track_rear;
        if (m.wheelRadius <= 0f) m.wheelRadius = m.wheel_radius;
        if (m.wheelWidth <= 0f) m.wheelWidth = Mathf.Max(m.wheel_width, m.wheel_width_rear);
        if (m.massEmptyKg <= 0f) { m.massEmptyKg = m.mass_empty; m.massFullKg = m.mass_full; }
        if (m.size.length > 0f)
        {
            float wide = m.size.width;                                       // with the mirrors: the body is as wide as the wheels
            if (m.track > 0.4f) wide = Mathf.Min(wide, m.track + m.wheelWidth + 0.14f);
            if (m.size.length > 1f && m.size.length < 20f) d.length = m.size.length;
            if (wide > 0.4f && wide < 5f) d.width = wide;
            if (m.size.height > 0.5f && m.size.height < 6f) d.height = m.size.height;
        }
        if (d.sale && m.massEmptyKg > 60f && m.massEmptyKg < 30000f) { d.mass = m.massEmptyKg; if (m.massFullKg > m.massEmptyKg) d.payload = m.massFullKg - m.massEmptyKg; }
        if (m.wheelbase > 0.8f && m.wheelbase < 12f) d.wheelbase = m.wheelbase;
        if (m.wheelRadius > 0.15f && m.wheelRadius < 1.5f) d.wheelRadius = m.wheelRadius;
    }

    /// <summary>Build the look under <paramref name="parent"/>, wheels touching the ground at local height <paramref name="groundY"/>.</summary>
    public static VehicleModel Build(VehicleDef d, Transform parent, float groundY, bool detailed = true, Color? paint = null)
    {
        var m = new VehicleModel();
        if (Exists(d))
        {
            m.root = global::Build.TryModel(PathOf(d), parent, 0f, 0f);
            m.root.transform.localPosition = new Vector3(0f, groundY, 0f);   // origin on the ground, real size
            m.real = true;
            if (d.kind == "combine") VehicleSkin.Dress(m.root, d.model, true, VehicleAtlas.Machines);
            else m.atlas = VehicleSkin.Dress(m.root, d.model, detailed, paint ?? d.Paint);
        }
        else
        {
            string stand = string.IsNullOrEmpty(d.standIn) ? "Truck" : d.standIn;
            if (d.Open || d.IsTrailer) m.root = null;                          // no bike or trailer in the packs: simple shapes read better than a small car
            else m.root = global::Build.TryModel(stand, parent, d.length, groundY);
            if (m.root != null) { global::Build.FaceForwardAndFindWheels(m.root, parent); Repaint(m.root, d.Colour); }
            else m.root = Shapes(d, parent, groundY);
        }
        m.Scan(parent);
        return m;
    }

    private static bool IsWheelName(string n) => n.StartsWith("wheel") && !n.StartsWith("wheelarch") && !n.StartsWith("wheel_well");

    private void Scan(Transform parent)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLowerInvariant();
            if (n.StartsWith("col_"))
            {   // collision hints are never drawn
                foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                continue;
            }
            if (IsWheelName(n)) { if (!UnderAny(t, wheels)) wheels.Add(t); }
            else if (n.StartsWith("door_")) { if (!UnderAny(t, doors) && !n.EndsWith("_glass")) doors.Add(t); }
            else if (n.StartsWith("tailgate")) { if (tailgate == null) tailgate = t; }
            else if (n.StartsWith("fork_front")) { if (fork == null) fork = t; }
            else if (n.StartsWith("bed_najd")) t.gameObject.SetActive(!Regions.IsEgypt);
            else if (n.StartsWith("bed_delta")) t.gameObject.SetActive(Regions.IsEgypt);
            else if (n.StartsWith("steeringwheel")) { if (steeringWheel == null) steeringWheel = t; }
            else if (n.StartsWith("anchor_")) anchors[n.Substring(7)] = t;
            else if (n.StartsWith("lamp_"))
            {
                var r = t.GetComponent<Renderer>();
                if (r == null || VehicleSkin.LodOf(t.name) > 0) continue;
                string k = n.Substring(5);
                int lod = k.IndexOf("_lod", StringComparison.Ordinal);
                if (lod > 0) k = k.Substring(0, lod);
                if (!lamps.TryGetValue(k, out var l)) lamps[k] = l = new List<Renderer>();
                l.Add(r);
            }
        }
        // front-left, front-right, then the back ones: a fixed order for tests and co-op
        wheels.Sort((a, b) =>
        {
            Vector3 pa = parent.InverseTransformPoint(a.position), pb = parent.InverseTransformPoint(b.position);
            return Mathf.Abs(pa.z - pb.z) > 0.2f ? pb.z.CompareTo(pa.z) : pa.x.CompareTo(pb.x);
        });
    }

    private static bool UnderAny(Transform t, List<Transform> parents) { foreach (var p in parents) if (t.IsChildOf(p)) return true; return false; }

    /// <summary>Stand-ins only: one plain paint over the whole body so two different cars do not look the same.</summary>
    private static void Repaint(GameObject go, Color c)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (r.name.ToLowerInvariant().StartsWith("wheel") || r.transform.parent != null && r.transform.parent.name.ToLowerInvariant().StartsWith("wheel")) continue;
            var mats = r.sharedMaterials;
            if (mats == null) continue;
            for (int i = 0; i < mats.Length; i++) if (mats[i] != null) mats[i] = StandInPaint(mats[i], c);
            r.sharedMaterials = mats;
        }
    }

    private static readonly Dictionary<string, Material> paints = new Dictionary<string, Material>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => paints.Clear();

    private static Material StandInPaint(Material src, Color c)
    {
        string key = src.GetHashCode() + ColorUtility.ToHtmlStringRGB(c);
        if (paints.TryGetValue(key, out var m) && m != null) return m;
        m = new Material(src) { name = src.name + " (paint)" };
        Rp.SetColor(m, Color.Lerp(Color.white, c, 0.75f));
        paints[key] = m;
        return m;
    }

    // ------------------------------------------------------------------ plain shapes (no model at all, bikes, trailer)
    private static GameObject Shapes(VehicleDef d, Transform parent, float groundY)
    {
        var go = new GameObject(d.model + " (shapes)");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, groundY, 0f);
        Transform t = go.transform;
        var paint = VehicleVisuals.Paint(d.Colour);
        var dark = global::Build.Mat(new Color(0.08f, 0.08f, 0.09f), 0.3f);
        float w = d.width, l = d.length, h = d.height, r = d.wheelRadius, half = d.wheelbase * 0.5f;
        if (d.IsTrailer)
        {
            float bed = r * 2f + 0.12f;
            Part(t, new Vector3(0f, bed, 0f), new Vector3(w, 0.12f, l * 0.78f), dark, "Bed");
            foreach (float s in new[] { -1f, 1f }) Part(t, new Vector3(s * (w * 0.5f - 0.04f), bed + 0.3f, 0f), new Vector3(0.07f, 0.5f, l * 0.78f), paint, "Side");
            foreach (float s in new[] { -1f, 1f }) Part(t, new Vector3(0f, bed + 0.3f, s * l * 0.39f), new Vector3(w, 0.5f, 0.07f), paint, "End");
            Part(t, new Vector3(0f, 0.5f, l * 0.45f), new Vector3(0.12f, 0.12f, l * 0.3f), dark, "Drawbar");
            Wheels(t, new[] { new Vector3(-w * 0.5f, r, 0f), new Vector3(w * 0.5f, r, 0f) }, r, 0.2f, new[] { "Wheel_Back_L", "Wheel_Back_R" });
            Empty(t, "Anchor_Bed", new Vector3(0f, bed + 0.06f, 0f));
        }
        else if (d.IsBike)
        {
            Part(t, new Vector3(0f, r + 0.28f, 0f), new Vector3(0.24f, 0.34f, l * 0.42f), dark, "Engine");
            Part(t, new Vector3(0f, r + 0.52f, 0.16f), new Vector3(0.28f, 0.24f, 0.5f), paint, "Tank");
            Part(t, new Vector3(0f, r + 0.5f, -0.38f), new Vector3(0.26f, 0.1f, 0.68f), dark, "Seat");
            Part(t, new Vector3(0f, h - 0.1f, half - 0.22f), new Vector3(w, 0.04f, 0.04f), dark, "Handlebar");
            Part(t, new Vector3(0f, (h + r) * 0.5f, half - 0.12f), new Vector3(0.1f, h - r, 0.08f), dark, "Fork", new Vector3(-20f, 0f, 0f));
            Wheels(t, new[] { new Vector3(0f, r, half), new Vector3(0f, r, -half) }, r, 0.1f, new[] { "Wheel_Front", "Wheel_Back" });
        }
        else
        {
            bool tuk = d.kind == "tuktuk";
            Part(t, new Vector3(0f, r + h * 0.16f, 0f), new Vector3(w, h * 0.32f, l), paint, "Body lower");
            Part(t, new Vector3(0f, h - 0.05f, -l * 0.06f), new Vector3(w * 0.94f, 0.09f, l * 0.6f), paint, "Roof");
            float cab = h - (r + h * 0.32f);
            if (tuk) foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { 0.22f, -0.34f }) Part(t, new Vector3(x * w * 0.44f, h - cab * 0.5f, z * l), new Vector3(0.05f, cab, 0.05f), dark, "Post");
            else Part(t, new Vector3(0f, h - cab * 0.5f - 0.05f, -l * 0.06f), new Vector3(w * 0.9f, cab, l * 0.56f), VehicleVisuals.Glass, "Glass house");
            if (tuk) Wheels(t, new[] { new Vector3(0f, r, half), new Vector3(-w * 0.45f, r, -half), new Vector3(w * 0.45f, r, -half) }, r, 0.12f, new[] { "Wheel_Front", "Wheel_Back_L", "Wheel_Back_R" });
            else Wheels(t, new[] { new Vector3(-w * 0.44f, r, half), new Vector3(w * 0.44f, r, half), new Vector3(-w * 0.44f, r, -half), new Vector3(w * 0.44f, r, -half) }, r, 0.2f,
                new[] { "Wheel_Front_L", "Wheel_Front_R", "Wheel_Back_L", "Wheel_Back_R" });
        }
        return go;
    }

    private static void Part(Transform t, Vector3 pos, Vector3 size, Material m, string name, Vector3? euler = null) => global::Build.Part(PrimitiveType.Cube, t, pos, size, m, name, euler);
    private static void Empty(Transform t, string name, Vector3 pos) { var e = new GameObject(name).transform; e.SetParent(t, false); e.localPosition = pos; }

    private static void Wheels(Transform t, Vector3[] at, float r, float width, string[] names)
    {
        for (int i = 0; i < at.Length; i++)
        {
            var w = new GameObject(names[i]).transform; w.SetParent(t, false); w.localPosition = at[i];
            global::Build.Part(PrimitiveType.Cylinder, w, Vector3.zero, new Vector3(r * 2f, width * 0.5f, r * 2f), VehicleVisuals.Rubber, "Tyre", new Vector3(0f, 0f, 90f));
            global::Build.Part(PrimitiveType.Cylinder, w, Vector3.zero, new Vector3(r * 1.1f, width * 0.53f, r * 1.1f), VehicleVisuals.Chrome, "Rim", new Vector3(0f, 0f, 90f));
        }
    }

    // ------------------------------------------------------------------ lamp and exhaust places
    /// <summary>Where lamps, beacon, exhaust and dust go, in the space of <paramref name="body"/>, from the anchors or the size.</summary>
    public VehicleVisuals.Layout Layout(VehicleDef d, Transform body, float groundY)
    {
        float w = d.width * 0.5f, l = d.length * 0.5f, lampY = groundY + Mathf.Clamp(d.height * 0.42f, 0.55f, 1.05f);
        float in_ = d.IsBike ? 0f : w * 0.76f;
        var o = new VehicleVisuals.Layout
        {
            headL = new Vector3(-in_, lampY, l), headR = new Vector3(in_, lampY, l),
            tailL = new Vector3(-in_, lampY + 0.05f, -l), tailR = new Vector3(in_, lampY + 0.05f, -l),
            beacon = new Vector3(0f, groundY + d.height, 0f), noBeacon = !(d.kind == "truck" || d.kind == "tractor" || d.kind == "combine" || d.id == "farm_pickup"),
            exhaust = new Vector3(w * 0.55f, groundY + 0.3f, -l), dust = new Vector3(0f, groundY + 0.15f, -l * 0.8f),
            lamp = Mathf.Clamp(d.width * 0.12f, 0.1f, 0.24f),
        };
        var ex = Anchor("exhaust");
        if (ex != null) o.exhaust = body.InverseTransformPoint(ex.position);
        var eye = Anchor("cabcam");
        if (eye != null) { Vector3 e = body.InverseTransformPoint(eye.position); o.beacon = new Vector3(0f, Mathf.Min(o.beacon.y, e.y + 0.4f), e.z); }   // on the cab, not over the load
        Place(body, "head_l", ref o.headL); Place(body, "head_r", ref o.headR); Place(body, "tail_l", ref o.tailL); Place(body, "tail_r", ref o.tailR);
        return o;
    }

    private void Place(Transform body, string key, ref Vector3 p)
    {
        if (lamps.TryGetValue(key, out var l) && l.Count > 0) p = body.InverseTransformPoint(l[0].bounds.center);
    }
}
