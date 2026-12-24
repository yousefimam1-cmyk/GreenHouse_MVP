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
    private static void ResetStatics() => Honked = null;

    public VehicleDef Def { get; private set; }
    public VehicleModel Look { get; private set; }
    public float Length => Def.length;
    public float WheelSpin { get; private set; }
    public float SteerDeg { get; private set; }
    public bool Detailed { get; private set; }

    private Transform body;
    private Quaternion[] rest; private float[] radius; private bool[] front;
    private Renderer[] heads, tails, brakes, left, right;
    private float lastSpeed, blink, honkWait;
    private SpringValue pitch, roll;

    public static TrafficVehicle Create(Transform parent, VehicleDef d)
    {
        if (d == null) return null;
        VehicleModel.ApplyManifest(d);
        var go = new GameObject("Traffic " + d.id);
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TrafficVehicle>();
        t.Def = d;
        t.body = new GameObject("Body").transform; t.body.SetParent(go.transform, false);
        t.Look = VehicleModel.Build(d, t.body, 0f, false);
        int n = t.Look.wheels.Count;
        t.rest = new Quaternion[n]; t.radius = new float[n]; t.front = new bool[n];
        for (int i = 0; i < n; i++)
        {
            var w = t.Look.wheels[i];
            w.SetParent(go.transform, true);                                  // the body leans, the wheels do not
            t.rest[i] = w.localRotation; t.radius[i] = Mathf.Max(0.2f, d.wheelRadius); t.front[i] = go.transform.InverseTransformPoint(w.position).z > d.wheelbase * 0.25f;
        }
        t.heads = t.Look.Lamps("head_l", "head_r"); t.tails = t.Look.Lamps("tail_l", "tail_r"); t.brakes = t.Look.Lamps("brake_l", "brake_r");
        t.left = t.Look.Lamps("ind_fl", "ind_rl"); t.right = t.Look.Lamps("ind_fr", "ind_rr");
        if (t.brakes.Length == 0) t.brakes = t.tails;
        return t;
    }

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
