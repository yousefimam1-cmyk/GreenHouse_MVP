using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Neighbours' cars standing beside the road by the farm gate, the places and the fuel stations, each with its owner
/// next to it, so there is always somebody to borrow from. Drawn only near the player; the same spots on every machine.
/// </summary>
public class NeighbourCars : MonoBehaviour
{
    public const float Near = 170f, Far = 220f;
    public class Spot { public string at; public int seed; public readonly List<(Vector3 p, float yaw)> tries = new List<(Vector3, float)>(); public GameObject car; public Vector3 p; }
    public static NeighbourCars Instance { get; private set; }
    public readonly List<Spot> Spots = new List<Spot>();
    private OpenWorld of; private string region; private float tick;

    private void Awake() => Instance = this;
    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void Update() { if ((tick -= Time.deltaTime) <= 0f) { tick = 0.5f; Keep(); } }

    private static float Flat(Vector3 a, Vector3 b) { float x = a.x - b.x, z = a.z - b.z; return Mathf.Sqrt(x * x + z * z); }

    /// <summary>Draw the cars near the player, drop the far ones and the one that is out on loan.</summary>
    public void Keep()
    {
        var w = OpenWorld.Instance;
        if (w == null || !w.IsBuilt) return;
        if (of != w || region != w.BuiltRegion) Plan(w);
        var anchor = Minimap.Anchor(); var loan = BorrowedCar.Instance;
        if (anchor == null || loan == null) return;
        Vector3 me = anchor.position;
        foreach (var s in Spots)
        {
            if (s.car != null) { if (Flat(me, s.p) > Far || loan.LentFrom(s.p)) Drop(s); }
            else if (Flat(me, s.tries[0].p) < Near) Put(w, s, me);
        }
    }

    private static void Drop(Spot s) { s.car.SetActive(false); Destroy(s.car); s.car = null; }

    private void Put(OpenWorld w, Spot s, Vector3 me)
    {
        foreach (var t in s.tries) if (BorrowedCar.Instance.LentFrom(t.p)) return;   // this neighbour's car is the one out on loan
        foreach (var spot in s.tries)
        {
            Vector3 at = spot.p; float yaw = spot.yaw;
            float d = Flat(me, at);
            if (d > Near || d < 7f || !Clear(w, at, yaw)) continue;   // never appears on top of the player
            VehicleDef def = null;
            for (int k = 0; k < 24 && def == null; k++)
            {
                var c = VehicleCatalogue.TrafficPick(w.BuiltRegion, s.seed + k * 977);
                if (c != null && BorrowedCar.Borrowable(c) && !c.IsBike && VehicleModel.Exists(c)) def = c;
            }
            if (def == null) return;
            var t = TrafficVehicle.Create(transform, def, TrafficVehicle.ColourOf(def, w.BuiltRegion, s.seed));
            if (t == null) return;
            t.Empty();
            Vector3 p = at; p.y = w.GroundY(p);
            t.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, yaw, 0f));
            t.gameObject.layer = DesertProps.PropLayer;
            var box = t.gameObject.AddComponent<BoxCollider>(); box.center = new Vector3(0f, def.height * 0.5f + 0.05f, 0f); box.size = new Vector3(def.width, def.height - 0.1f, def.length);
            BorrowedCar.Person(t.transform, "Neighbour", BorrowedCar.Aside(p, yaw, def), p, s.seed);
            s.car = t.gameObject; s.p = p;
            return;
        }
    }

    private static bool Clear(OpenWorld w, Vector3 p, float yaw)
    {
        Vector3 f = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        foreach (float k in new[] { -1.6f, 0f, 1.6f })
        {
            Vector3 q = p + f * k; q.y = w.GroundY(q) + 1.3f;
            foreach (var c in Physics.OverlapSphere(q, 1.1f)) if (c != null && !c.isTrigger && !(c is TerrainCollider)) return false;
        }
        return true;
    }

    /// <summary>A few places beside the nearest road for every spot: the farm gate, each place (not the dealer) and station.</summary>
    public void Plan(OpenWorld w)
    {
        of = w; region = w.BuiltRegion;
        foreach (var s in Spots) if (s.car != null) Drop(s);
        Spots.Clear();
        var L = w.Layout;
        Add(w, "farm", L.Pois[L.FarmPoi].pos, 18f, 450f);
        foreach (var p in L.Pois) if (p.kind != PoiKind.Farm && p.kind != PoiKind.Dealer) Add(w, p.id, p.pos, p.radius + 3f, 120f);
        foreach (var f in L.Fuels) Add(w, f.id, f.pos, FuelStations.PadRadius + 5f, 90f);
    }

    private void Add(OpenWorld w, string at, Vector3 centre, float min, float more)
    {
        var L = w.Layout; var found = new List<(float d, Vector3 p, float yaw)>();
        foreach (var r in L.Roads)
        {
            if (r.ferry) continue;
            for (int i = 0; i < r.path.Count; i++)
            {
                float d = Flat(r.path[i], centre);
                if (d < min || d > min + more) continue;
                Vector3 t = r.path[Mathf.Min(i + 1, r.path.Count - 1)] - r.path[Mathf.Max(i - 1, 0)]; t.y = 0f; t.Normalize();
                Vector3 n = Vector3.Cross(Vector3.up, t);
                foreach (float side in new[] { 1f, -1f })
                {
                    Vector3 p = r.path[i] + n * side * (r.width * 0.5f + 2.2f); p.y = 0f;
                    if (at == "farm" && L.InCore(p, 4f)) continue;   // outside the farm's own ground
                    if (!L.InCore(p) && (w.Shape.RoadDistance(p, out _, out float half) - half < 1.2f || w.Shape.WaterAt(p.x, p.z) > 0f)) continue;
                    found.Add((d, p, Mathf.Atan2(t.x * side, t.z * side) * Mathf.Rad2Deg));
                }
            }
        }
        found.Sort((a, b) => a.d.CompareTo(b.d));
        var s = new Spot { at = at, seed = Spots.Count * 131 + 17 };
        foreach (var c in found)
        {
            if (s.tries.Count >= 10) break;
            bool taken = false; foreach (var o in Spots) if (o.tries.Count > 0 && Flat(o.tries[0].p, c.p) < 14f) taken = true;
            if (!taken) s.tries.Add((c.p, c.yaw));
        }
        if (s.tries.Count > 0) Spots.Add(s);
    }
}
