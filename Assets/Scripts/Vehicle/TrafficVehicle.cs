using System;
using UnityEngine;

/// <summary>
/// A vehicle of the traffic: only the look (model, turning and steering wheels, lamps), no Rigidbody, no colliders, no
/// Update of its own. Whoever moves it calls Drive once a frame; far from the camera nothing is computed.
/// </summary>
public class TrafficVehicle : MonoBehaviour
{
    public const float DetailDistance = 90f;
    public static event Action<TrafficVehicle> Honked;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Honked = null; made = 0; All.Clear(); }

    public VehicleDef Def { get; private set; }
    public Color? Paint { get; private set; }
    /// <summary>Every car on the road or standing in a place (BorrowedCar asks the one beside the player).</summary>
    public static readonly System.Collections.Generic.List<TrafficVehicle> All = new System.Collections.Generic.List<TrafficVehicle>();
    private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    private void OnDisable() => All.Remove(this);
    public VehicleModel Look { get; private set; }
    public float Length => Def.length;
    public float WheelSpin { get; private set; }
    public float SteerDeg { get; private set; }
    public bool Detailed { get; private set; }
    /// <summary>People inside (driver, passengers).</summary>
    public int Seated { get; private set; }
    private static int made;

    private Transform body;
    private Quaternion[] rest; private float[] radius; private bool[] front;
    private Renderer[] heads, tails, brakes, left, right;
    private float lastSpeed, blink, honkWait;
    private bool forkKnown; private Quaternion forkBase;
    private SpringValue pitch, roll;

    private static readonly Color[] najd = { new Color(0.86f, 0.85f, 0.8f), new Color(0.72f, 0.63f, 0.47f), new Color(0.55f, 0.57f, 0.58f), new Color(0.18f, 0.2f, 0.23f), new Color(0.42f, 0.52f, 0.62f), new Color(0.38f, 0.11f, 0.1f) };
    private static readonly Color[] delta = { new Color(0.8f, 0.79f, 0.73f), new Color(0.12f, 0.3f, 0.5f), new Color(0.5f, 0.12f, 0.08f), new Color(0.16f, 0.36f, 0.25f), new Color(0.75f, 0.6f, 0.24f), new Color(0.3f, 0.32f, 0.33f) };

    /// <summary>The colour of a traffic car: a third keeps the maker's, taxis, buses and tankers always do.</summary>
    public static Color? ColourOf(VehicleDef d, string region, int seed)
    {
        int k = Mathf.Abs(seed * 7919 + 13) % 9;
        if (d == null || k < 3 || d.id == "taxi" || d.kind == "bus" || d.id == "water_tanker") return d != null ? d.Paint : null;
        return (region == "nile_delta" ? delta : najd)[k - 3];
    }

    /// <summary>For the open world's traffic (WorldTraffic.Factory).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    public static void JoinWorldTraffic()
    {
        WorldTraffic.Factory = (parent, region, seed) =>
        {
            var d = VehicleCatalogue.TrafficPick(region, seed);
            var t = Create(parent, d, ColourOf(d, region, seed));
            return t == null ? null : new WorldTraffic.Look { root = t.transform, length = t.Length, drive = t.Drive, honk = t.Honk };
        };
    }

    public static TrafficVehicle Create(Transform parent, VehicleDef d, Color? paint = null)
    {
        if (d == null) return null;
        VehicleModel.ApplyManifest(d);
        var go = new GameObject("Traffic " + d.id);
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TrafficVehicle>();
        t.Def = d; t.Paint = paint;
        if (!All.Contains(t)) All.Add(t);
        t.body = new GameObject("Body").transform; t.body.SetParent(go.transform, false);
        t.Look = VehicleModel.Build(d, t.body, 0f, false, paint);
        int n = t.Look.wheels.Count;
        t.rest = new Quaternion[n]; t.radius = new float[n]; t.front = new bool[n];
        for (int i = 0; i < n; i++)
        {
            var w = t.Look.wheels[i];
            w.SetParent(go.transform, true);                                  // the body leans, the wheels do not
            t.rest[i] = w.localRotation; t.radius[i] = Mathf.Max(0.2f, d.wheelRadius); t.front[i] = go.transform.InverseTransformPoint(w.position).z > d.wheelbase * 0.25f;
        }
        t.heads = t.Look.Lamps("head_l", "head_r", "head"); t.tails = t.Look.Lamps("tail_l", "tail_r", "tail"); t.brakes = t.Look.Lamps("brake_l", "brake_r", "brake");
        t.left = t.Look.Lamps("ind_fl", "ind_rl"); t.right = t.Look.Lamps("ind_fr", "ind_rr");
        if (t.brakes.Length == 0) t.brakes = t.tails;
        t.Seated = VehicleDriver.SeatTraffic(t.Look, d, t.body, Mathf.Abs(Mathf.RoundToInt(parent != null ? parent.position.x * 3f + parent.position.z * 7f : 0f)) + made++);
        return t;
    }

    /// <summary>Parked with nobody in it.</summary>
    public void Empty() { for (int i = body.childCount - 1; i >= 0; i--) { var c = body.GetChild(i); if (c.name == "Traffic driver" || c.name == "Passenger") { c.gameObject.SetActive(false); Destroy(c.gameObject); } } Seated = 0; }

    /// <summary>Show one frame: speed m/s (+ forward), front wheel angle in degrees, brake lamps, indicator -1 / 0 / +1.</summary>
    public void Drive(float speed, float steerDeg, bool braking, int indicator, float dt)
    {
        if (dt <= 0f) return;
        honkWait -= dt;
        var cam = Camera.main;
        Transform eye = Vehicle.Current != null ? Vehicle.Current.transform : cam != null ? cam.transform : null;
        Detailed = eye == null || (eye.position - transform.position).sqrMagnitude < DetailDistance * DetailDistance;
        if (!Detailed) { lastSpeed = speed; return; }
        SteerDeg = Mathf.Lerp(SteerDeg, Mathf.Clamp(steerDeg, -38f, 38f), 1f - Mathf.Exp(-10f * dt));
        WheelSpin = Mathf.Repeat(WheelSpin + speed * dt / Mathf.Max(0.2f, Def.wheelRadius) * Mathf.Rad2Deg, 360f);
        for (int i = 0; i < rest.Length; i++)
        {
            var w = Look.wheels[i];
            if (w == null) continue;
            if (Look.fork != null && front[i]) { if (!forkKnown) { forkKnown = true; forkBase = Look.fork.localRotation; } Look.fork.localRotation = forkBase * Quaternion.AngleAxis(SteerDeg, Vector3.up); }
            w.localRotation = (front[i] ? Quaternion.AngleAxis(SteerDeg, Vector3.up) : Quaternion.identity) * rest[i] * Quaternion.AngleAxis(WheelSpin, Vector3.right);
        }
        float accel = Mathf.Clamp((speed - lastSpeed) / dt, -8f, 8f);
        lastSpeed = speed;
        float turn = speed * speed * Mathf.Sin(SteerDeg * Mathf.Deg2Rad) / Mathf.Max(1f, Def.wheelbase);
        pitch.Step(-accel * 0.45f, 7f, 0.5f, dt);
        roll.Step(Def.IsBike ? -Mathf.Clamp(turn * 5f, -35f, 35f) : Mathf.Clamp(turn * 0.55f, -4f, 4f), 7f, 0.55f, dt);
        body.localRotation = Quaternion.Euler(pitch.x, 0f, roll.x);

        bool night = DayNightCycle.Instance != null && DayNightCycle.Instance.IsNight;
        blink = Mathf.Repeat(blink + dt * 1.5f, 1f);
        VehicleVisuals.Show(heads, night ? VehicleVisuals.Lamp.Head : VehicleVisuals.Lamp.Off);
        if (brakes != tails) VehicleVisuals.Show(tails, night ? VehicleVisuals.Lamp.Tail : VehicleVisuals.Lamp.Off);
        VehicleVisuals.Show(brakes, braking ? VehicleVisuals.Lamp.Brake : night && brakes == tails ? VehicleVisuals.Lamp.Tail : VehicleVisuals.Lamp.Off);
        VehicleVisuals.Show(left, indicator < 0 && blink < 0.5f ? VehicleVisuals.Lamp.Amber : VehicleVisuals.Lamp.Off);
        VehicleVisuals.Show(right, indicator > 0 && blink < 0.5f ? VehicleVisuals.Lamp.Amber : VehicleVisuals.Lamp.Off);
    }

    /// <summary>A short horn (at most every 2 s): the audio system listens to Honked.</summary>
    public void Honk()
    {
        if (honkWait > 0f) return;
        honkWait = 2f;
        Honked?.Invoke(this);
    }
}
