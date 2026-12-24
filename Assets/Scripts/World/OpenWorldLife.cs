using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>People, animals and birds of the places (built near the player only, following the hours of the day), and the
/// Delta's railway with its train.</summary>
public partial class OpenWorld
{
    /// <summary>Who is where: place, local x / z, yaw, kind (m man, w woman, s sheep, c cow, h horse, d dog, k cat, b birds), from / to hour, wander radius.</summary>
    private struct Who { public string place; public float x, z, yaw, from, to, roam; public char kind; public Who(string p, char k, float x, float z, float yaw, float from = 6f, float to = 22f, float roam = 0f) { place = p; kind = k; this.x = x; this.z = z; this.yaw = yaw; this.from = from; this.to = to; this.roam = roam; } }

    private static readonly Who[] People4 =
    {
        new Who("old_village", 'm', -10.2f, -31.8f, 90f, 6f, 11f), new Who("old_village", 'm', -10.2f, -35.2f, 90f, 16f, 22f), new Who("old_village", 'm', -6.8f, 5f, 90f, 7f, 21f), new Who("old_village", 'm', -6.8f, 14f, 90f, 7f, 21f), new Who("old_village", 'w', 6f, 0f, 0f, 7f, 20f, 9f), new Who("old_village", 'm', 1f, 32f, 180f, 7f, 21f, 12f), new Who("old_village", 'k', -8f, -34f, 0f, 0f, 24f, 4f), new Who("old_village", 'k', 5f, 20f, 0f, 0f, 24f, 8f), new Who("old_village", 's', 10f, -36f, 0f, 6f, 18f, 5f), new Who("old_village", 's', 12f, -38f, 0f, 6f, 18f, 5f), new Who("old_village", 'b', 0f, -40f, 16f, 6f, 18f),
        new Who("marqab", 'm', 4f, 8f, 200f, 17f, 20f), new Who("marqab", 'e', 0f, 0f, 30f, 7f, 18f),
        new Who("oasis", 'm', 30f, 40f, 0f, 6f, 11f, 6f), new Who("oasis", 'm', -20f, 43f, 20f, 6f, 19f), new Who("oasis", 'w', -9f, 28f, 0f, 16f, 20f), new Who("oasis", 's', -34f, 26f, 0f, 6f, 18f, 9f), new Who("oasis", 's', -30f, 22f, 0f, 6f, 18f, 9f), new Who("oasis", 's', -38f, 20f, 0f, 6f, 18f, 9f), new Who("oasis", 'b', 0f, 0f, 14f, 6f, 18f),
        new Who("pivots", 'm', 24f, -15f, 0f, 6f, 18f), new Who("pivots", 'm', 20f, 6f, 90f, 6f, 17f, 8f), new Who("pivots", 'b', -160f, 0f, 9f, 6f, 17f),
        new Who("camel_market", 'm', -20f, 4f, 0f, 6f, 18f, 5f), new Who("camel_market", 'm', 20f, 2f, 20f, 6f, 18f), new Who("camel_market", 'm', 34f, -6f, 0f, 7f, 12f), new Who("camel_market", 'm', 3.4f, 18f, 200f, 6f, 22f), new Who("camel_market", 's', -46f, -3f, 0f, 0f, 24f, 4f), new Who("camel_market", 's', -45f, -4f, 0f, 0f, 24f, 4f), new Who("camel_market", 's', -48f, -2f, 0f, 0f, 24f, 4f), new Who("camel_market", 'h', -33f, -3f, 0f, 0f, 24f, 3f), new Who("camel_market", 'h', -20f, -25f, 0f, 0f, 24f, 3f), new Who("camel_market", 'd', 10f, 30f, 0f, 0f, 24f, 9f),
        new Who("date_factory", 'm', -18f, -7f, 0f, 6f, 14f), new Who("date_factory", 'w', -20f, 6f, 90f, 6f, 14f, 5f), new Who("date_factory", 'm', 21f, 12.6f, 0f, 0f, 24f),
        new Who("rest_stop", 'm', -8f, -14.2f, 0f, 6f, 23f), new Who("rest_stop", 'm', 14f, -17f, 20f, 7f, 23f), new Who("rest_stop", 'm', -14f, -15.4f, 180f, 11f, 23f), new Who("rest_stop", 'm', -30f, 8f, 90f, 6f, 22f, 10f), new Who("rest_stop", 'd', 22f, -12f, 0f, 0f, 24f, 7f),
        new Who("wadi_dam", 'm', -4f, -6f, 90f, 7f, 17f), new Who("wadi_dam", 'b', -10f, -30f, 12f, 6f, 18f),
        new Who("red_dunes", 'm', -2f, -2f, 60f, 16f, 24f), new Who("red_dunes", 'm', 4f, -1.6f, 290f, 16f, 24f), new Who("red_dunes", 'm', 7f, 1.6f, 0f, 6f, 9f),
        new Who("quarry", 'm', 5f, 14f, 200f, 6f, 18f), new Who("quarry", 'm', -14f, -6f, 40f, 6f, 12f, 5f), new Who("quarry", 'm', -20f, 7f, 180f, 15f, 18f, 4f),
        new Who("barrage", 'm', 1f, 2f, 200f, 6f, 18f), new Who("barrage", 'm', -20f, -10f, 270f, 5f, 8f), new Who("barrage", 'w', 5f, 12f, 180f, 15f, 20f), new Who("barrage", 'm', 9f, 20.4f, 0f, 8f, 23f), new Who("barrage", 'c', 26f, 6f, 0f, 6f, 19f, 6f), new Who("barrage", 'b', -30f, 0f, 14f, 6f, 18f),
        new Who("bridge_cafe", 'm', -9.8f, -7.8f, 55f, 6f, 24f), new Who("bridge_cafe", 'm', -4f, 0f, 120f, 9f, 23f), new Who("bridge_cafe", 'm', 3f, 1.6f, 250f, 9f, 23f), new Who("bridge_cafe", 'm', 10f, 17f, 0f, 6f, 9f), new Who("bridge_cafe", 'k', 2f, -7f, 0f, 0f, 24f, 5f),
        new Who("ferry", 'm', 3.6f, 9f, 270f, 6f, 20f), new Who("ferry", 's', 8f, 2f, 0f, 0f, 24f, 3f), new Who("ferry", 'b', -30f, 0f, 9f, 6f, 18f),
        new Who("island", 'm', 5f, 2f, 0f, 6f, 19f, 7f), new Who("island", 'w', -8f, -5f, 20f, 7f, 18f, 4f), new Who("island", 'c', -14f, 20f, 0f, 0f, 24f, 6f), new Who("island", 'c', -10f, 24f, 0f, 0f, 24f, 6f),
        new Who("fish_lake", 'm', 12f, 24f, 180f, 6f, 18f), new Who("fish_lake", 'w', 17f, 24f, 180f, 9f, 13f), new Who("fish_lake", 'm', -20f, 18f, 0f, 15f, 19f, 6f), new Who("fish_lake", 'k', 10f, 26f, 0f, 0f, 24f, 6f), new Who("fish_lake", 'k', 14f, 18f, 0f, 0f, 24f, 6f), new Who("fish_lake", 'k', -6f, 26f, 0f, 0f, 24f, 8f), new Who("fish_lake", 'b', 0f, -30f, 12f, 6f, 18f),
        new Who("station", 'm', 0f, 11f, 0f, 5f, 22f), new Who("station", 'm', 6f, 8f, 60f, 5f, 22f, 8f), new Who("station", 'w', -8f, 10f, 30f, 6f, 20f, 6f), new Who("station", 'd', -4f, 6f, 0f, 0f, 24f, 9f),
        new Who("sugar_factory", 'm', 9f, 19f, 270f, 0f, 24f), new Who("sugar_factory", 'm', -10f, -8f, 0f, 6f, 22f, 9f), new Who("sugar_factory", 'm', 20f, 20f, 100f, 6f, 22f),
        new Who("brick_kiln", 'm', -22f, 12f, 0f, 5f, 11f, 6f), new Who("brick_kiln", 'm', -12f, 16f, 90f, 5f, 18f, 6f), new Who("brick_kiln", 'm', 12f, 3f, 200f, 5f, 18f, 4f), new Who("brick_kiln", 'h', 9f, 14.6f, 40f, 0f, 24f), new Who("brick_kiln", 'k', 14f, -8f, 0f, 0f, 24f, 5f),
        new Who("ezba", 'w', 12f, 15.6f, 180f, 5f, 9f), new Who("ezba", 'm', -13f, 13f, 40f, 6f, 21f), new Who("ezba", 'm', -4f, -2f, 0f, 6f, 18f, 9f), new Who("ezba", 'w', 18f, 0f, 0f, 7f, 18f, 7f), new Who("ezba", 'c', 24f, 6f, 0f, 0f, 24f, 5f), new Who("ezba", 'c', 26f, 2f, 0f, 0f, 24f, 5f), new Who("ezba", 'n', 4f, 8f, 0f, 5f, 19f, 9f), new Who("ezba", 'n', 2f, 11f, 0f, 5f, 19f, 9f), new Who("ezba", 'n', 6f, 12f, 0f, 5f, 19f, 9f), new Who("ezba", 'b', -38f, -33f, 17f, 6f, 18f),
        new Who("moulid", 'm', -4f, -20f, 0f, 7f, 19f), new Who("moulid", 'm', -18.4f, 2f, 90f, 7f, 23f), new Who("moulid", 'm', 18.4f, 10f, 270f, 7f, 23f), new Who("moulid", 'w', 4f, 8f, 0f, 16f, 23f, 14f), new Who("moulid", 'm', -6f, 14f, 0f, 16f, 23f, 14f), new Who("moulid", 'w', 8f, -6f, 0f, 16f, 23f, 12f),
        new Who("silo", 'm', 9f, 2f, 270f, 6f, 18f, 5f), new Who("dairy", 'm', 6f, -9f, 0f, 5f, 19f, 5f), new Who("dairy", 'c', -17f, 1f, 0f, 0f, 24f, 4f), new Who("dairy", 'c', -15f, -2f, 0f, 0f, 24f, 4f), new Who("fodder", 'm', 9f, 7f, 270f, 6f, 18f, 4f), new Who("fuel", 'm', 4.6f, 2f, 270f, 0f, 24f), new Who("dealer", 'm', -7f, -8f, 0f, 7f, 20f, 6f), new Who("port", 'm', -8f, -9f, 60f, 6f, 20f, 9f), new Who("port", 'm', 28f, 13f, 200f, 0f, 24f), new Who("gin", 'm', -12f, -5f, 20f, 6f, 18f, 5f), new Who("ricemill", 'm', -14f, -3f, 90f, 6f, 18f, 5f),
        new Who("village", 'm', -4.5f, -12.4f, 0f, 7f, 20f), new Who("village", 'w', 4.5f, -9f, 180f, 7f, 19f, 6f), new Who("village", 'n', 18f, 4f, 0f, 5f, 19f, 8f), new Who("village", 'b', -27f, 9f, 13f, 6f, 18f),
    };
    /// <summary>Places that have somebody in them (tests).</summary>
    public static HashSet<string> Peopled { get { var h = new HashSet<string>(); foreach (var w in People4) h.Add(w.place); return h; } }

    private void Life(Transform place, WorldPoi p)
    {
        var list = new List<Who>(); foreach (var w in People4) if (w.place == p.id) list.Add(w);
        if (p.kind == PoiKind.Neighbour) { list.Add(new Who(p.id, 'm', -8f, -14f, 0f, 6f, 18f, 16f)); list.Add(new Who(p.id, 'm', 6f, -8f, 0f, 6f, 18f, 16f)); list.Add(new Who(p.id, 's', 40f, 20f, 0f, 0f, 24f, 6f)); list.Add(new Who(p.id, 'd', 38f, 36f, 0f, 0f, 24f, 8f)); }
        if (list.Count == 0) return;
        AddChunk(new Chunk { name = "Life " + p.id, c = place.position, near = Mathf.Max(p.radius, 60f) + 90f, build = t => Spawn(t, place, list, p) });
    }

    private IEnumerator Spawn(Transform parent, Transform place, List<Who> list, WorldPoi p)
    {
        int n = p.id.Length; var hours = parent.gameObject.AddComponent<PlaceHours>();
        foreach (var w in list)
        {
            n++; Vector3 at = OnGround(place.TransformPoint(new Vector3(w.x, 0f, w.z)));
            if (w.kind == 'b') { var f = BirdFlock.Create(parent, at, w.yaw, n); hours.Add(f.gameObject, w.from, w.to); yield return null; continue; }
            bool person = w.kind == 'm' || w.kind == 'w'; Actor a;
            if (person)
            {
                a = Actor.Spawn(w.kind == 'w' ? (n % 2 == 0 ? "Characters/character-female-b" : "Characters/character-female-d") : (n % 2 == 0 ? "Characters/character-male-a" : "Characters/character-male-c"), 1.7f + (n % 4) * 0.03f, true, p.kind == PoiKind.Neighbour ? ActorMode.Worker : w.roam > 0f ? ActorMode.Wander : ActorMode.Stand, at, parent);
                if (a != null) NpcWardrobe.DressRegional(a.gameObject, w.kind == 'w', n * 7 + 3);
            }
            else
            {
                string m = w.kind == 's' ? "sheep" : w.kind == 'c' ? "cow" : w.kind == 'h' ? "horse" : w.kind == 'd' ? "dog" : w.kind == 'k' ? "cat" : w.kind == 'n' ? "chicken" : "eagle";
                a = Actor.Spawn(m, w.kind == 'c' ? 2.1f : w.kind == 'h' ? 2.2f : w.kind == 's' ? 1.15f : w.kind == 'd' ? 0.9f : w.kind == 'k' ? 0.5f : w.kind == 'n' ? 0.4f : 1.4f, false, w.kind == 'e' ? ActorMode.Fly : ActorMode.Wander, at, parent);
            }
            if (a == null) continue;
            a.transform.rotation = Quaternion.Euler(0f, place.eulerAngles.y + w.yaw, 0f);
            a.home = at; a.radius = Mathf.Max(w.roam, w.kind == 'e' ? 40f : 0.5f); a.speed = person ? 1f : 0.55f;
            hours.Add(a.gameObject, w.from, w.to);
            yield return null;
        }
    }

    // ------------------------------------------------------------------ railway

    public WorldTrain Train { get; private set; }

    private void BuildRailway()
    {
        Train = null;
        var line = Shape.Lines.Find(l => l.def.kind == WorldPlan.LineKind.Rail);
        if (line == null) return;
        var holder = new GameObject("Railway").transform; holder.SetParent(root, false);
        float x = line.pts[0].x, y = BaseY + line.def.floor, z0 = Layout.Center.z - Layout.Half, step = 250f;
        for (int i = 0; i < Mathf.CeilToInt(Layout.Half * 2f / step); i++)
        {
            Vector3 c = new Vector3(x, y, z0 + (i + 0.5f) * step); var m = new WorldMesh(); var near = new WorldMesh();
            m.Box(new Vector3(0f, -0.35f, 0f), new Vector3(3.4f, 0.42f, step), Quaternion.identity, WorldPlaces.Gravel);
            foreach (float s in new[] { -0.75f, 0.75f }) m.Box(new Vector3(s, 0.16f, 0f), new Vector3(0.08f, 0.15f, step), Quaternion.identity, WorldPlaces.Steel);
            for (float s = -step * 0.5f + 0.4f; s < step * 0.5f; s += 0.8f) near.Box(new Vector3(0f, 0.04f, s), new Vector3(2.5f, 0.14f, 0.26f), Quaternion.identity, WorldPlaces.Wood);
            var go = new GameObject("Rails"); go.transform.SetParent(holder, false); go.transform.position = c; m.Emit(go.transform, "Rails", false);
            var sl = new GameObject("Sleepers"); sl.transform.SetParent(holder, false); sl.transform.position = c; near.Emit(sl.transform, "Sleepers", false);
            culled.Add((go, c, 1100f)); culled.Add((sl, c, 230f));
        }
        Train = WorldTrain.Create(holder, new Vector3(x, y + 0.31f, Layout.Center.z), Layout.Half - 20f);
    }
}

/// <summary>Switches people and animals of a place on and off by the hour (checked every 2 s).</summary>
public class PlaceHours : MonoBehaviour
{
    private readonly List<(GameObject go, float from, float to)> who = new List<(GameObject, float, float)>(); private float tick;
    public void Add(GameObject go, float from, float to) { if (from > 0f || to < 24f) { who.Add((go, from, to)); go.SetActive(In(TownLife.Hour, from, to)); } }
    public static bool In(float h, float from, float to) => h >= from && h < to;
    private void Update() { if ((tick -= Time.deltaTime) > 0f) return; tick = 2f; float h = TownLife.Hour; foreach (var w in who) if (w.go != null) { bool on = In(h, w.from, w.to); if (w.go.activeSelf != on) w.go.SetActive(on); } }
}

/// <summary>A flock of small birds wheeling over a place: one mesh, two triangles a wing.</summary>
public class BirdFlock : MonoBehaviour
{
    private const int Birds = 18; private Mesh mesh; private readonly Vector3[] v = new Vector3[Birds * 6]; private float t; private int seed; private float high;

    public static BirdFlock Create(Transform parent, Vector3 at, float height, int seed)
    {
        var go = new GameObject("Birds"); go.transform.SetParent(parent, false); go.transform.position = at + Vector3.up * height;
        var f = go.AddComponent<BirdFlock>(); f.seed = seed; f.high = height; f.t = seed * 3.1f; var idx = new int[Birds * 12];
        for (int i = 0; i < Birds; i++) for (int w = 0; w < 2; w++) { int a = i * 6 + w * 3, k = i * 12 + w * 6; idx[k] = a; idx[k + 1] = a + 1; idx[k + 2] = a + 2; idx[k + 3] = a; idx[k + 4] = a + 2; idx[k + 5] = a + 1; }
        f.mesh = new Mesh { name = "Birds" }; f.Shape(); f.mesh.triangles = idx; f.mesh.bounds = new Bounds(Vector3.zero, new Vector3(90f, 30f, 90f)); go.AddComponent<MeshFilter>().sharedMesh = f.mesh;
        var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = WorldMesh.Mat(new Color(0.62f, 0.62f, 0.64f), 0.05f); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return f;
    }
    private void OnDestroy() { if (mesh != null) Destroy(mesh); }
    private void Shape()
    {
        for (int i = 0; i < Birds; i++)
        {
            float o = i * 0.137f, a = t * 0.42f + o, r = 16f + 8f * Mathf.Sin(t * 0.13f + seed) + (i * 7 % 5) * 1.3f; Vector3 p = new Vector3(Mathf.Sin(a) * r, Mathf.Sin(t * 0.5f + i) * 1.2f + (i % 4) * 0.8f, Mathf.Cos(a) * r * 0.8f), f = new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a) * 0.8f).normalized, s = new Vector3(f.z, 0f, -f.x);
            float flap = Mathf.Sin(t * 11f + i * 1.7f) * 0.22f; int k = i * 6;
            v[k] = p + f * 0.17f; v[k + 1] = p + s * 0.34f + Vector3.up * flap - f * 0.05f; v[k + 2] = p - f * 0.2f; v[k + 3] = p + f * 0.17f; v[k + 4] = p - f * 0.2f; v[k + 5] = p - s * 0.34f + Vector3.up * flap - f * 0.05f;
        }
        mesh.vertices = v;
    }
    private void Update() { t += Time.deltaTime; Shape(); }
}

/// <summary>
/// The Delta's train: a diesel engine and five coaches of its own design, north or south every six hours, slowing into the
/// halt and waiting there. Cars on the road stop at the crossing while it comes (it is an obstacle for TrafficSim), and it
/// pushes nobody: it stops for the player on the rails.
/// </summary>
public class WorldTrain : MonoBehaviour
{
    public const float TopSpeed = 17f, WaitAtHalt = 30f; public static readonly float[] Hours = { 0f, 6f, 12f, 18f };
    public static WorldTrain Instance { get; private set; }
    private float half, z, speed, wait, haltZ = 280f; private int dir = 1; private float lastHour = -1f; private bool halted;
    private readonly List<Transform> cars = new List<Transform>();
    public bool Running { get; private set; }
    public int Passes { get; private set; }
    public float Speed => speed;
    /// <summary>Nose of the train along the line (world z).</summary>
    public float NoseZ => transform.position.z + z;
    public const float Length = 6 * 15.4f;

    public static WorldTrain Create(Transform parent, Vector3 at, float half)
    {
        var go = new GameObject("Train"); go.transform.SetParent(parent, false); go.transform.position = at; var t = go.AddComponent<WorldTrain>(); t.half = half; Instance = t;
        for (int i = 0; i < 6; i++)
        {
            var c = new GameObject(i == 0 ? "Engine" : "Coach " + i); c.transform.SetParent(go.transform, false); var m = new WorldMesh(); Carriage(m, i == 0); m.Emit(c.transform, "Train", true);
            c.layer = DesertProps.PropLayer; var b = c.AddComponent<BoxCollider>(); b.center = new Vector3(0f, 2f, 0f); b.size = new Vector3(2.9f, 3.8f, 14.8f); var rb = c.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false; t.cars.Add(c.transform); c.SetActive(false);
        }
        return t;
    }

    private static void Carriage(WorldMesh m, bool engine)
    {
        var q = Quaternion.identity; var body = engine ? WorldPlaces.Paint(0.12f, 0.27f, 0.42f, 0.4f) : WorldPlaces.Paint(0.72f, 0.68f, 0.56f, 0.4f); var band = WorldPlaces.Paint(0.55f, 0.16f, 0.1f, 0.4f);
        m.Box(new Vector3(0f, 0.75f, 0f), new Vector3(2.5f, 0.3f, 14.6f), q, WorldPlaces.SteelDark);
        foreach (float b in new[] { -5f, 5f }) foreach (float w in new[] { -1.1f, 1.1f }) foreach (float s in new[] { -0.82f, 0.68f }) m.Cylinder(new Vector3(s, 0.46f, b + w), 0.46f, 0.14f, 14, Quaternion.Euler(0f, 0f, -90f), WorldPlaces.SteelDark);
        if (engine)
        {
            m.Box(new Vector3(0f, 1.05f, -1f), new Vector3(2.2f, 2.3f, 11.4f), q, body); m.Box(new Vector3(0f, 1.05f, 5.6f), new Vector3(2.75f, 2.9f, 2.4f), q, body); m.Box(new Vector3(0f, 2.75f, 6.82f), new Vector3(2.3f, 0.9f, 0.08f), q, WorldPlaces.Glass); m.Box(new Vector3(0f, 1.5f, 6.84f), new Vector3(2.5f, 0.35f, 0.06f), q, band);
            foreach (float s in new[] { -0.8f, 0.8f }) m.Box(new Vector3(s, 2f, 6.86f), new Vector3(0.3f, 0.3f, 0.08f), q, WorldPlaces.Glow(1f, 0.92f, 0.7f)); for (int i = 0; i < 7; i++) foreach (float s in new[] { -1.12f, 1.12f }) m.Box(new Vector3(s, 1.7f, -5.4f + i * 1.4f), new Vector3(0.05f, 1.1f, 1f), q, WorldPlaces.SteelDark); m.Cylinder(new Vector3(0f, 3.3f, -2f), 0.3f, 0.5f, 10, q, WorldPlaces.SteelDark);
            return;
        }
        m.Box(new Vector3(0f, 1.05f, 0f), new Vector3(2.8f, 2.7f, 14.4f), q, body); m.Box(new Vector3(0f, 1.4f, 0f), new Vector3(2.84f, 0.4f, 14.42f), q, band); m.Box(new Vector3(0f, 3.75f, 0f), new Vector3(2.5f, 0.22f, 14.2f), q, WorldPlaces.Steel);
        for (int i = 0; i < 9; i++) foreach (float s in new[] { -1.41f, 1.41f }) m.Box(new Vector3(s, 2.25f, -5.8f + i * 1.45f), new Vector3(0.05f, 0.85f, 1.05f), q, WorldPlaces.Glass); foreach (float z in new[] { -6.7f, 6.7f }) foreach (float s in new[] { -1.42f, 1.42f }) m.Box(new Vector3(s, 1.2f, z), new Vector3(0.05f, 2.1f, 0.8f), q, WorldPlaces.SteelDark);
    }

    private void Awake() => Instance = this;
    private void OnDestroy() { if (Instance == this) Instance = null; }

    /// <summary>Start a run now (the timetable does this every six hours).</summary>
    public void Depart(int direction)
    {
        dir = direction >= 0 ? 1 : -1; z = -dir * half; speed = TopSpeed; Running = true; halted = false; wait = 0f;
        foreach (var c in cars) c.gameObject.SetActive(true); Place();
    }

    private void Update()
    {
        float h = TownLife.Hour;
        if (lastHour >= 0f && !Running) for (int i = 0; i < Hours.Length; i++) if (Crossed(lastHour, h, Hours[i])) Depart(i % 2 == 0 ? 1 : -1);
        lastHour = h;
        if (!Running) return;
        float dt = Mathf.Min(Time.deltaTime, 0.1f), want = TopSpeed;
        if (!halted)
        {   // brake into the halt (the train's middle at the platform)
            float left = (haltZ + dir * Length * 0.5f - z) * dir;
            if (left > -2f) want = Mathf.Min(want, Mathf.Sqrt(2f * 0.7f * Mathf.Max(0f, left)));
            if (left < 1f && left > -6f) { speed = 0f; wait += dt; if (wait > WaitAtHalt) halted = true; return; }
        }
        var p = Minimap.Anchor();
        if (p != null) { float ahead = (p.position.z - NoseZ) * dir; if (Mathf.Abs(p.position.x - transform.position.x) < 2.6f && ahead > -1f && ahead < speed * speed / 5f + 12f && p.position.y < transform.position.y + 3f) want = 0f; }
        speed = Mathf.MoveTowards(speed, want, (want < speed ? 2.6f : 0.8f) * dt); z += dir * speed * dt; Place();
        if (z * dir > half + Length) { Running = false; Passes++; foreach (var c in cars) c.gameObject.SetActive(false); }
    }
    private static bool Crossed(float a, float b, float t) => b >= a ? t > a && t <= b : t > a || t <= b;

    private void Place()
    {
        for (int i = 0; i < cars.Count; i++) { float at = z - dir * (7.6f + i * 15.4f); cars[i].localPosition = new Vector3(0f, 0f, at); cars[i].localRotation = Quaternion.Euler(0f, dir > 0 ? 0f : 180f, 0f); bool on = Mathf.Abs(at) < half; if (cars[i].gameObject.activeSelf != on) cars[i].gameObject.SetActive(on); }
    }

    /// <summary>Is the crossing at world z closed (train near or on it)?</summary>
    public bool Closed(float crossingZ) { if (!Running) return false; float ahead = (crossingZ - NoseZ) * dir; return ahead < 130f && ahead > -Length - 8f; }
}
