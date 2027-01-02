using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One rule for "I walk through things": whatever is drawn between knee and head near the player and has no solid cover there
/// gets boxes made from its own shape, as children of the drawn object (they move, hide and go with it: a swung gate stays open).
/// What stays passable is on one list: grass, crops, leaves, small bushes, cloth, flat ground-like faces, and what moves by itself
/// (people, animals, vehicles, carried things: they have their own rule).
/// New things are looked for once a second within Near metres and worked through a little each frame.
/// </summary>
[MazraaSystem(86)]
public class SolidCover : MonoBehaviour
{
    public static SolidCover Instance { get; private set; }
    public const float Near = 35f, Low = 0.6f, High = 1.55f, Cell = 0.2f, Room = 0.18f, Budget = 0.6f;
    private static readonly string[] Open = { "leaves", "leaf", "grass", "frond", "foliage", "crop", "water", "smoke", "decal", "glow", "particle", "shadow", "fx ", "reed", "tuft", "sleepers", "horizon", "farstand", "lamp_", "badge", "sponsor", "glass_", "tool ", "wheel tracks", "road edge", "far trees", "linen", "rimth", "arfaj", "tarfa", "typha", "glint", "saluki", "ground edge" };

    public int Boxes { get; private set; }
    public int Done { get; private set; }
    /// <summary>Meshes the build does not let a script read: they get no cover (tests name them).</summary>
    public readonly HashSet<string> Unreadable = new HashSet<string>();

    private readonly HashSet<int> seen = new HashSet<int>();
    private readonly Queue<MeshRenderer> queue = new Queue<MeshRenderer>();
    private readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
    private readonly Collider[] hits = new Collider[24];
    private float look; private Vector3 last;

    private struct Parked { public Vehicle car; public GameObject boxes; }
    private readonly List<Parked> parked = new List<Parked>();
    private static bool Still(Vehicle v) => v != Vehicle.Current && v.AutoPilot == null && Mathf.Abs(v.Speed) < 0.05f;

    /// <summary>A coarser copy that is only drawn from afar: the detail group says so, else the name.</summary>
    private static bool LowerDetail(MeshRenderer r)
    {
        var g = r.GetComponentInParent<LODGroup>();
        if (g != null && g.enabled)
        {
            var l = g.GetLODs(); bool listed = false;
            for (int i = 0; i < l.Length; i++) if (System.Array.IndexOf(l[i].renderers, r) >= 0) { if (i == 0) return false; listed = true; }
            if (listed) return true;
        }
        return r.name.LastIndexOf("_LOD", System.StringComparison.Ordinal) >= 0 && !r.name.EndsWith("_LOD0");
    }

    /// <summary>Something solid already holds it (a trigger for using it does not).</summary>
    private static bool Stands(Component r) { var c = r.GetComponentInParent<Collider>(); return c != null && !c.isTrigger; }

    private void Awake() => Instance = this;
    private void OnDestroy() { if (Instance == this) Instance = null; }

    /// <summary>Is this drawn thing meant to be walked through, by its names?</summary>
    public static bool Passable(string names)
    {
        string n = names.ToLowerInvariant() + " "; foreach (var s in Open) if (n.Contains(s)) return true; return false;
    }

    private void Update()
    {
        for (int i = parked.Count - 1; i >= 0; i--)
        {
            var k = parked[i]; if (k.boxes == null || k.car == null) { parked.RemoveAt(i); continue; }
            bool still = Still(k.car); if (k.boxes.activeSelf != still) k.boxes.SetActive(still);
        }
        var p = CozyFx.Player; if (p == null || !p.gameObject.activeInHierarchy) return;
        Vector3 at = Vehicle.Current != null ? Vehicle.Current.transform.position : p.position;
        if ((at - last).sqrMagnitude > 400f) { last = at; look = 1f; Now(at, 12f); return; }   // set down somewhere else: what is close, at once
        last = at;
        if ((look -= Time.deltaTime) <= 0f && queue.Count == 0) { look = 1f; Gather(at, Near); }
        watch.Restart();
        while (queue.Count > 0 && watch.Elapsed.TotalMilliseconds < Budget) Cover(queue.Dequeue());
    }

    /// <summary>Everything within radius of at, now (arrivals, tests).</summary>
    public void Now(Vector3 at, float radius)
    {
        Physics.SyncTransforms(); Gather(at, radius);
        while (queue.Count > 0) Cover(queue.Dequeue());
        Physics.SyncTransforms();
    }

    private void Gather(Vector3 at, float radius)
    {
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || seen.Contains(r.GetInstanceID())) continue;
            Vector3 d = r.bounds.ClosestPoint(at) - at; if (d.x * d.x + d.z * d.z > radius * radius) continue;
            seen.Add(r.GetInstanceID()); queue.Enqueue(r);
        }
    }

    /// <summary>Not a thing that stands in the world: moves by itself, is carried, is a person, a sign of the interface.</summary>
    private static bool Own(Transform t)
    {
        var player = CozyFx.Player; if (player != null && t.IsChildOf(player)) return true;
        var cam = Camera.main; if (cam != null && t.IsChildOf(cam.transform)) return true;
        bool vehicle = t.GetComponentInParent<Vehicle>() != null;   // a parked one is in the way too (VehicleCover takes the boxes off while it is driven)
        return t.GetComponentInParent<TrafficVehicle>() != null || t.GetComponentInParent<TownCar>() != null || t.GetComponentInParent<Actor>() != null
            || t.GetComponentInParent<FarmAnimal>() != null || t.GetComponentInParent<PersonBody>() != null || t.GetComponentInParent<Animator>() != null || t.GetComponentInParent<Carriable>() != null
            || t.GetComponentInParent<FieldGate>() != null || !vehicle && t.GetComponentInParent<Rigidbody>() != null || t.GetComponentInParent<Canvas>() != null;
    }

    private static float Ground(Vector3 p) => OpenWorld.Instance != null && OpenWorld.Instance.Layout != null ? OpenWorld.Instance.TerrainY(p) : 0f;

    private bool Solid(Vector3 p, Vehicle own)
    {
        int n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * 0.95f, p + Vector3.up * 1.35f, Room, hits, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = hits[i]; if (c is TerrainCollider || c is CharacterController || c.GetComponentInParent<TownCar>() != null) continue;
            var v = c.GetComponentInParent<Vehicle>(); if (v != null && v != own) continue;   // another vehicle drives away
            if (CozyFx.Player != null && c.transform.IsChildOf(CozyFx.Player)) continue;
            return true;
        }
        return false;
    }

    private static readonly int[] Sides = { 0, 1, 3, 0, 3, 2, 4, 6, 7, 4, 7, 5, 0, 2, 6, 0, 6, 4, 1, 5, 7, 1, 7, 3 };
    private struct Mark { public float ground, top; }

    private void Cover(MeshRenderer r)
    {
        if (r == null || !r.enabled) return; var f = r.GetComponent<MeshFilter>(); var mesh = f != null ? f.sharedMesh : null; if (mesh == null) return;
        var b = r.bounds; float g0 = Ground(b.center); var car = r.GetComponentInParent<Vehicle>();
        if (b.size.y < 0.08f || b.max.y < g0 + Low - 2f || b.min.y > g0 + High + 4f) return;
        string name = r.name; if (LowerDetail(r)) return;
        if (r.GetComponent<TMPro.TMP_Text>() != null || Own(r.transform) || (r.transform.parent != null && Passable(r.transform.parent.name))) return;
                var t = r.transform; bool batched = r.isPartOfStaticBatch; var mx = t.localToWorldMatrix; var turn = Quaternion.Euler(0f, t.eulerAngles.y, 0f); var back = Quaternion.Inverse(turn);
        var mats = r.sharedMaterials; if (mats == null) return; Dictionary<long, Mark> cells = null;
        // a mesh the build keeps to itself: the four sides of its own bounds stand for it (small things only: a house would lose its doorway)
        bool boxed = !mesh.isReadable; Vector3[] v;
        if (boxed)
        {
            Unreadable.Add(mesh.name);
            var lb = batched ? b : mesh.bounds; if (Mathf.Max(b.size.x, b.size.z) > 6f) return;
            v = new Vector3[8]; for (int i = 0; i < 8; i++) v[i] = new Vector3((i & 1) == 0 ? lb.min.x : lb.max.x, (i & 2) == 0 ? lb.min.y : lb.max.y, (i & 4) == 0 ? lb.min.z : lb.max.z);
        }
        else v = mesh.vertices;
        int first = batched ? r.subMeshStartIndex : 0, count = boxed ? 1 : batched ? mats.Length : mesh.subMeshCount;
        bool heap = b.min.y < g0 + 0.3f && !Stands(r);   // a pile resting on the ground: its flat top is in the way too
        for (int s = 0; s < count && (boxed || first + s < mesh.subMeshCount); s++)
        {
            var m = s < mats.Length ? mats[s] : null; if (m == null || m.renderQueue >= 2900) continue;   // see-through: a marker, water, light
            if (Passable(name + " " + m.name + " " + (m.shader != null ? m.shader.name : ""))) continue;
            var tr = boxed ? Sides : mesh.GetTriangles(first + s);
            for (int i = 0; i + 2 < tr.Length; i += 3)
            {
                Vector3 a = v[tr[i]], c = v[tr[i + 1]], d = v[tr[i + 2]];
                if (!batched) { a = mx.MultiplyPoint3x4(a); c = mx.MultiplyPoint3x4(c); d = mx.MultiplyPoint3x4(d); }
                float ground = Ground(a), lo = Mathf.Min(a.y, Mathf.Min(c.y, d.y)), hi = Mathf.Max(a.y, Mathf.Max(c.y, d.y)); if (hi < ground + Low || lo > ground + High) continue;
                var up = Vector3.Cross(c - a, d - a); if (!heap && Mathf.Abs(up.y) > 0.75f * up.magnitude) continue;   // lies flat: ground, ramp, step, roof slope
                float ab = (c - a).magnitude, ac = (d - a).magnitude, cd = (d - c).magnitude; if (Mathf.Max(ab, Mathf.Max(ac, cd)) > 300f) continue;
                int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(ab, ac) / 0.15f), 1, 600), k2 = Mathf.Clamp(Mathf.CeilToInt(cd / 0.15f), 1, 600);
                for (int p = 0; p <= n; p++)
                {
                    Vector3 e = Vector3.Lerp(a, c, p / (float)n), q = Vector3.Lerp(a, d, p / (float)n); int k = Mathf.Max(1, Mathf.CeilToInt(k2 * p / (float)n));
                    for (int j = 0; j <= k; j++)
                    {
                        Vector3 x = Vector3.Lerp(e, q, j / (float)k); if (x.y < ground + Low || x.y > ground + High) continue;
                        Vector3 l = back * x; long key = ((long)Mathf.FloorToInt(l.x / Cell) << 32) ^ (uint)Mathf.FloorToInt(l.z / Cell);
                        if (cells == null) cells = new Dictionary<long, Mark>(); Mark mk; if (!cells.TryGetValue(key, out mk)) mk = new Mark { ground = ground, top = hi };
                        mk.top = Mathf.Max(mk.top, x.y); mk.ground = Mathf.Min(mk.ground, ground); cells[key] = mk;
                    }
                }
            }
        }
        Done++;
        if (cells == null) return;
        var open = new HashSet<long>(); float bottom = float.MaxValue, top = float.MinValue; var w = OpenWorld.Instance;
        foreach (var kv in cells)
        {
            Vector3 p = turn * new Vector3(((int)(kv.Key >> 32) + 0.5f) * Cell, 0f, ((int)(uint)kv.Key + 0.5f) * Cell); p.y = kv.Value.ground;
            if (Solid(p, car) || (w != null && w.Layout != null && w.WaterDepth(p) > 0.9f)) continue;
            open.Add(kv.Key); bottom = Mathf.Min(bottom, kv.Value.ground); top = Mathf.Max(top, Mathf.Min(kv.Value.top, kv.Value.ground + 1.8f));
        }
        if (open.Count == 0) return;
        var holder = new GameObject("Cover") { layer = DesertProps.PropLayer }; var h = holder.transform;
        h.SetPositionAndRotation(Vector3.zero, turn); h.SetParent(car != null && (name.StartsWith("Wheel") || name.StartsWith("Tyre")) ? car.transform : t, true);   // world size, and it goes where the thing goes (a wheel would turn its box over)
        float height = Mathf.Max(0.95f, top - bottom + 0.1f);   // too tall to walk up onto
        foreach (var q in WorldSolids.Join(open, Cell))
        {
            var box = holder.AddComponent<BoxCollider>(); Vector3 want = turn * new Vector3(q.x + q.width * 0.5f, 0f, q.y + q.height * 0.5f); want.y = bottom + height * 0.5f;
            box.center = h.InverseTransformPoint(want); Vector3 k = h.lossyScale;
            box.size = new Vector3(q.width / Mathf.Max(0.01f, Mathf.Abs(k.x)), height / Mathf.Max(0.01f, Mathf.Abs(k.y)), q.height / Mathf.Max(0.01f, Mathf.Abs(k.z))); Boxes++;
        }
        if (car != null) parked.Add(new Parked { car = car, boxes = holder });
    }
}
