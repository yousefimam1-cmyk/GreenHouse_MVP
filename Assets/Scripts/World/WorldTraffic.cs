using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shows TrafficSim on the open world's roads: cars around the player by the hour, solid enough to bump into, braking and
/// sounding the horn when somebody cuts in. The car models come from a factory (the vehicle system's TrafficVehicle when
/// it is there), else from the model catalog's town traffic.
/// </summary>
[MazraaSystem(70)]
public class WorldTraffic : MonoBehaviour
{
    public static WorldTraffic Instance { get; private set; }
    /// <summary>How a traffic car looks and is animated.</summary>
    public class Look { public Transform root; public float length = 4.6f; public Action<float, float, bool, int, float> drive; public Action honk; }
    /// <summary>(parent, region id, seed) -> a car's look; null = use the model catalog.</summary>
    public static Func<Transform, string, int, Look> Factory;

    public TrafficSim Sim { get; private set; }
    public float WorstMs { get; private set; }
    public float AverageMs { get; private set; }
    private readonly Dictionary<int, Look> shown = new Dictionary<int, Look>();
    private readonly List<int> gone = new List<int>();
    private readonly List<Vector3> people = new List<Vector3>(); private float peopleIn;
    private float tick; private readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
    private static readonly int[] maxCars = { 6, 9, 12, 14 };   // by graphics preset

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Factory = null; }

    private void Awake() { Instance = this; OpenWorld.Built += OnWorld; if (GetComponent<BorrowedCar>() == null) gameObject.AddComponent<BorrowedCar>(); }
    private void OnDestroy() { OpenWorld.Built -= OnWorld; if (Instance == this) Instance = null; }

    private void OnWorld()
    {
        foreach (var l in shown.Values) if (l.root != null) Destroy(l.root.gameObject);
        shown.Clear(); Sim = null; people.Clear(); peopleIn = 0f;
        var w = OpenWorld.Instance;
        if (w != null && w.IsBuilt) Sim = new TrafficSim(w.Layout, w.BuiltRegion.Length * 131);
    }

    private void Update()
    {
        var w = OpenWorld.Instance;
        if (Sim == null || w == null || !w.IsBuilt) return;
        var anchor = Minimap.Anchor();
        if (anchor == null) return;
        watch.Restart();
        if ((tick -= Time.deltaTime) <= 0f)
        {
            tick = 0.25f;
            int max = maxCars[Mathf.Clamp(GraphicsEnhancer.Preset, 0, maxCars.Length - 1)];
            Sim.Populate(anchor.position, w.Layout.InWorld(anchor.position) ? Mathf.RoundToInt(max * TrafficSim.Density(TownLife.Hour)) : 0);
        }
        Sim.Obstacles.Clear(); Sim.Movers.Clear();
        float r = Vehicle.Current != null ? 1.3f : 0.5f; Vector3 at = anchor.position; at.y -= w.BaseY;
        Sim.Obstacles.Add((at, r));
        if (Vehicle.Current != null)
        {
            var pv = Vehicle.Current; Vector3 pd = pv.transform.forward; pd.y = 0f; if (pv.Speed < -0.3f) pd = -pd;
            Sim.Movers.Add(new TrafficSim.Mover { p = at, dir = pd.normalized, speed = Mathf.Abs(pv.Speed), length = 5.4f + pv.TrailerLength, r = r });
        }
        if (Vehicle.Current != null) foreach (float d in new[] { -1.8f, 1.8f }) Sim.Obstacles.Add((at + Vehicle.Current.transform.forward * d, r));
        if ((peopleIn -= Time.deltaTime) <= 0f)
        {   // where the townspeople are: ten times a second is enough for somebody who walks, it was the biggest cost of the traffic
            peopleIn = 0.1f; people.Clear(); Vector3 me = anchor.position;
            foreach (var p in TownWalker.All) if (p != null && p.Visible) { Vector3 q = p.transform.position; if ((q - me).sqrMagnitude < 90000f) { q.y -= w.BaseY; people.Add(q); } }
        }
        foreach (var q in people) Sim.Obstacles.Add((q, 0.4f));
        var train = WorldTrain.Instance;   // a closed level crossing: something standing on the road at the rails
        if (train != null && train.Running) foreach (var c in Crossings(w)) if (train.Closed(c.z)) Sim.Obstacles.Add((c, 2.6f));
        float dt = Mathf.Min(Time.deltaTime, 0.1f);
        Sim.Step(dt, at);
        Show(w);
        watch.Stop();
        float ms = (float)watch.Elapsed.TotalMilliseconds; WorstMs = Mathf.Max(WorstMs, ms); AverageMs = Mathf.Lerp(AverageMs, ms, 0.02f);
    }

    private readonly List<Vector3> crossings = new List<Vector3>(); private OpenWorld crossingsOf; private string crossingsRegion;
    /// <summary>Where roads cross the railway (layout heights).</summary>
    public List<Vector3> Crossings(OpenWorld w)
    {
        if (crossingsOf == w && crossingsRegion == w.BuiltRegion) return crossings;
        crossingsOf = w; crossingsRegion = w.BuiltRegion; crossings.Clear();
        var rail = w.Shape.Lines.Find(l => l.def.kind == WorldPlan.LineKind.Rail); if (rail == null) return crossings;
        float x = rail.pts[0].x;
        foreach (var r in w.Layout.Roads) if (!r.inCore && !r.ferry) for (int i = 1; i < r.path.Count; i++) if ((r.path[i - 1].x - x) * (r.path[i].x - x) < 0f) crossings.Add(Vector3.Lerp(r.path[i - 1], r.path[i], (x - r.path[i - 1].x) / (r.path[i].x - r.path[i - 1].x)));
        return crossings;
    }

    private void Show(OpenWorld w)
    {
        foreach (var c in Sim.Cars)
        {
            float dt = c.moved; if (dt <= 0f && shown.ContainsKey(c.id)) continue;   // far away: not its turn
            if (!shown.TryGetValue(c.id, out var l))
            {
                l = Make(w.BuiltRegion, c.model);
                if (l == null) continue;
                shown[c.id] = l; c.length = l.length;
            }
            Vector3 p = c.pos, f = Quaternion.Euler(0f, c.yaw, 0f) * Vector3.forward;
            // both axles on the drawn road
            float a = w.RoadSurfaceY(p + f * l.length * 0.32f), b = w.RoadSurfaceY(p - f * l.length * 0.32f);
            p.y = (a + b) * 0.5f;
            float steer = Mathf.Clamp(Mathf.DeltaAngle(l.root.eulerAngles.y, c.yaw) / Mathf.Max(0.001f, dt) * 0.25f, -32f, 32f);
            l.root.SetPositionAndRotation(p, Quaternion.LookRotation((f * l.length * 0.64f + Vector3.up * (a - b)).normalized));
            l.drive?.Invoke(c.speed, steer, c.braking, c.indicator, dt);
            if (c.honk) l.honk?.Invoke();
        }
        if (shown.Count == Sim.Cars.Count && tick < 0.249f) return;   // cars come and go only when the traffic is counted
        gone.Clear();
        foreach (var kv in shown) { bool alive = false; foreach (var c in Sim.Cars) if (c.id == kv.Key) { alive = true; break; } if (!alive) gone.Add(kv.Key); }
        foreach (int id in gone) { if (shown[id].root != null) Destroy(shown[id].root.gameObject); shown.Remove(id); }
    }

    private Look Make(string region, int seed)
    {
        Look l = null;
        if (Factory != null) try { l = Factory(transform, region, seed); } catch (Exception e) { Debug.LogWarning("[Traffic] " + e.Message); }
        if (l == null)
        {
            string id = ModelCatalog.Variant("traffic_" + region, seed) ?? (region == "nile_delta" || seed % 3 != 0 ? ModelCatalog.Variant("town_car", seed) : "Truck") ?? "Truck";
            var e = ModelCatalog.Find(id); float len = e != null && e.fit > 0f ? e.fit : 4.6f;
            var go = new GameObject("Traffic car"); go.transform.SetParent(transform, false);
            if (Build.TryModel(id, go.transform, len, 0f) == null) { Destroy(go); return null; }
            l = new Look { root = go.transform, length = len };
        }
        l.root.gameObject.layer = DesertProps.PropLayer;
        var box = l.root.gameObject.AddComponent<BoxCollider>(); var car = l.root.GetComponent<TrafficVehicle>(); float wide = car != null && car.Def != null ? Mathf.Max(1f, car.Def.width) : 1.75f, tall = car != null && car.Def != null ? Mathf.Max(1.5f, car.Def.height) : 1.5f;
        box.center = new Vector3(0f, tall * 0.5f + 0.05f, 0f); box.size = new Vector3(wide + 0.25f, tall - 0.1f, l.length * 0.98f);   // the tyres stand out of the body
        var body = l.root.gameObject.AddComponent<Rigidbody>(); body.isKinematic = true; body.useGravity = false;
        return l;
    }

    /// <summary>The simulated car behind a drawn one (null: not one of the traffic's).</summary>
    public TrafficSim.Car CarOf(Transform root)
    {
        if (Sim == null) return null;
        foreach (var kv in shown) if (kv.Value.root == root) foreach (var c in Sim.Cars) if (c.id == kv.Key) return c;
        return null;
    }

    /// <summary>Take a car out of the traffic (it was lent); the count fills up again by itself.</summary>
    public void Take(TrafficSim.Car c)
    {
        if (c == null || Sim == null) return;
        if (shown.TryGetValue(c.id, out var l)) { if (l.root != null) { l.root.gameObject.SetActive(false); Destroy(l.root.gameObject); } shown.Remove(c.id); }
        Sim.Remove(c);
    }

    public int Shown => shown.Count;
    /// <summary>The drawn cars (for tumbling over when one runs into you).</summary>
    public IEnumerable<Transform> Roots { get { foreach (var l in shown.Values) yield return l.root; } }
}
