using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A farm trailer. Pulled, its axle follows the tow ball at the drawbar's length (the exact path a real trailer takes, and
/// it cannot sway or jackknife); reversing is helped: it follows the steering and straightens when you do. The angle to the
/// tow vehicle is limited. It rides on the ground under its own wheels. Not driven by forces, so no load can throw it about.
/// </summary>
public class VehicleTrailer : MonoBehaviour
{
    private static readonly List<VehicleTrailer> all = new List<VehicleTrailer>();
    public static IReadOnlyList<VehicleTrailer> All => all;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => all.Clear();

    public const float MaxAngle = 60f;
    public VehicleDef Def { get; private set; }
    public string Uid { get; private set; }
    public Vehicle Tow { get; private set; }
    public Transform Bed { get; private set; }
    /// <summary>Angle to the tow vehicle (degrees).</summary>
    public float Angle { get; private set; }
    public float Yaw { get; private set; }
    private VehicleModel look;
    private Rigidbody rb;
    private Transform body;
    private float drawbar;                    // tow ball to axle
    private SpringValue height, roll, pitch;
    private float spin;
    private Transform jockey; private float jockeyDown; private SpringValue jockeyUp;   // the wheel under the drawbar, wound up while towed
    private Quaternion[] wheelBase;

    public static VehicleTrailer Create(VehicleDef d, string uid, Vector3 pos, float yaw)
    {
        VehicleModel.ApplyManifest(d);
        var go = new GameObject("Trailer_" + uid);
        go.layer = 7;
        go.transform.SetPositionAndRotation(Build.OnGround(pos), Quaternion.Euler(0f, yaw, 0f));
        var t = go.AddComponent<VehicleTrailer>();
        t.Def = d; t.Uid = uid; t.Yaw = yaw;
        t.rb = go.AddComponent<Rigidbody>();
        t.rb.isKinematic = true; t.rb.interpolation = RigidbodyInterpolation.Interpolate; t.rb.mass = d.mass;
        var box = go.AddComponent<BoxCollider>();
        float bed = d.wheelRadius * 2f + 0.1f;
        box.center = new Vector3(0f, bed, 0f); box.size = new Vector3(d.width, 0.9f, d.length * 0.8f);
        t.body = new GameObject("Body").transform; t.body.SetParent(go.transform, false);
        t.look = VehicleModel.Build(d, t.body, 0f);
        t.Bed = t.look.Anchor("bed");
        if (t.Bed == null) { t.Bed = new GameObject("Cargo").transform; t.Bed.SetParent(t.body, false); t.Bed.localPosition = new Vector3(0f, bed, 0f); }
        var h = t.look.Anchor("hitch");
        t.drawbar = h != null ? Mathf.Max(1.2f, go.transform.InverseTransformPoint(h.position).z) : d.length * 0.6f;
        foreach (var n in t.look.root.GetComponentsInChildren<Transform>(true)) if (n.name == "Jockey") { t.jockey = n; t.jockeyDown = n.localPosition.y; break; }
        t.wheelBase = new Quaternion[t.look.wheels.Count];
        for (int i = 0; i < t.wheelBase.Length; i++) t.wheelBase[i] = t.look.wheels[i].localRotation;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = 7;
        t.height.Set(go.transform.position.y);
        return t;
    }

    private void Awake() => all.Add(this);
    private void OnDestroy() { VehicleVisuals.Forget(tails); VehicleVisuals.Forget(left); VehicleVisuals.Forget(right); all.Remove(this); if (Tow != null) Tow.Unhitch(true); }

    /// <summary>World position of the drawbar's eye.</summary>
    public Vector3 Eye => transform.position + Quaternion.Euler(0f, Yaw, 0f) * new Vector3(0f, 0.5f, drawbar);

    public static VehicleTrailer Nearest(Vector3 towPoint, float range)
    {
        VehicleTrailer best = null;
        foreach (var t in all)
        {
            if (t == null || t.Tow != null) continue;
            Vector3 d = t.Eye - towPoint; d.y = 0f;
            if (d.magnitude < range) { range = d.magnitude; best = t; }
        }
        return best;
    }

    public void Attach(Vehicle v) { Tow = v; Pair(v, true); PlaceTurned(v.TowPoint, v.Yaw); }
    public void Detach() { if (Tow != null) Pair(Tow, false); Tow = null; }

    private void Pair(Vehicle v, bool ignore)
    {
        var a = GetComponent<Collider>(); var b = v != null ? v.GetComponent<Collider>() : null;
        if (a != null && b != null) Physics.IgnoreCollision(a, b, ignore);
    }

    private void PlaceTurned(Vector3 tow, float towYaw)
    {
        Yaw = towYaw + Mathf.Clamp(Mathf.DeltaAngle(towYaw, Yaw), -MaxAngle, MaxAngle);
        Settle(tow, towYaw);
    }

    /// <summary>Put a free trailer where another player's farm has it.</summary>
    public void PlaceAt(Vector3 at, float yaw)
    {
        Yaw = yaw; Vector3 p = Build.OnGround(at); height.Set(p.y); roll.Set(0f); pitch.Set(0f);
        transform.SetPositionAndRotation(p, Quaternion.Euler(0f, yaw, 0f));
        rb.position = p; rb.rotation = transform.rotation;
    }

    public void PlaceBehind(Vector3 tow, float towYaw) { Yaw = towYaw; Settle(tow, towYaw); }

    private void Settle(Vector3 tow, float towYaw)
    {
        Vector3 p = Build.OnGround(tow - Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward * drawbar);
        Angle = Mathf.DeltaAngle(towYaw, Yaw);
        height.Set(p.y); roll.Set(0f); pitch.Set(0f);
        transform.SetPositionAndRotation(p, Quaternion.Euler(0f, Yaw, 0f));
        rb.position = p; rb.rotation = transform.rotation;
    }

    /// <summary>The heading after the tow ball moved to <paramref name="tow"/> (pure geometry, any step length).</summary>
    public static float NextYaw(Vector3 axle, float yaw, Vector3 tow, float towYaw, float drawbar, float speed, float steer, float dt)
    {
        float angle;
        if (speed >= -0.02f)
        {
            Vector3 d = tow - axle; d.y = 0f;
            float to = d.sqrMagnitude > 1e-4f ? Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg : yaw;
            angle = Mathf.DeltaAngle(towYaw, to);
        }
        else
        {   // reversing: the end of the trailer goes where you steer, and comes straight again with the wheel
            float goal = -steer * 36f, now = Mathf.DeltaAngle(towYaw, yaw);
            angle = goal + (now - goal) * Mathf.Exp(speed * dt / (drawbar * 0.8f));
        }
        return towYaw + Mathf.Clamp(angle, -MaxAngle, MaxAngle);
    }

    /// <summary>One physics step behind the tow vehicle. False when it would back into something solid (it stays where it is).</summary>
    public bool Follow(Vector3 tow, float towYaw, float speed, float steer, float dt)
    {
        Vector3 at = rb.position;
        float yaw = NextYaw(at, Yaw, tow, towYaw, drawbar, speed, steer, dt);
        Vector3 p = tow - Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * drawbar;
        Vector3 move = p - at; move.y = 0f;
        float dist = move.magnitude;
        if (speed < -0.05f && dist > 1e-4f && rb.SweepTest(move / dist, out var hit, dist + Vehicle.Skin, QueryTriggerInteraction.Ignore)
            && hit.collider != null && !hit.collider.transform.IsChildOf(Tow.transform) && VehicleObstacles.Blocks(hit, at.y)) return false;

        Yaw = yaw; Angle = Mathf.DeltaAngle(towYaw, yaw);
        Vector3 side = Quaternion.Euler(0f, yaw, 0f) * Vector3.right * (Def.width * 0.45f);
        float l = Ground(p - side, at.y), r = Ground(p + side, at.y), y = (l + r) * 0.5f;
        height.Step(y, 16f, 1f, dt);
        roll.Step(Mathf.Clamp(Mathf.Atan2(r - l, Def.width * 0.9f) * Mathf.Rad2Deg, -25f, 25f), 13f, 1f, dt);
        pitch.Step(Mathf.Clamp(Mathf.Atan2(tow.y - 0.5f - y, drawbar) * Mathf.Rad2Deg, -25f, 25f), 13f, 1f, dt);
        p.y = Mathf.Clamp(height.x, y - 0.08f, y + 0.25f);
        rb.MovePosition(p);
        rb.MoveRotation(Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(-pitch.x, 0f, roll.x));
        spin = Mathf.Repeat(spin + Vector3.Dot(move, Quaternion.Euler(0f, yaw, 0f) * Vector3.forward) / Mathf.Max(0.2f, Def.wheelRadius) * Mathf.Rad2Deg, 360f);
        for (int i = 0; i < wheelBase.Length; i++) if (look.wheels[i] != null) look.wheels[i].localRotation = wheelBase[i] * Quaternion.AngleAxis(spin, Vector3.right);
        return true;
    }

    // ---- jockey wheel and lamps
    private Renderer[] tails, left, right; private VehicleVisuals towLamps; private Vehicle lampsOf;
    public const float JockeyTravel = 0.34f;
    public float Jockey => jockeyUp.x;

    private void LateUpdate()
    {
        if (look == null) return;
        float dt = Time.deltaTime, up = Tow != null ? JockeyTravel : 0f;
        if (jockey != null && Mathf.Abs(jockeyUp.x - up) > 1e-4f)
        {
            jockeyUp.Step(up, 4f, 1f, dt);
            if (Mathf.Abs(jockeyUp.x - up) <= 1e-4f) jockeyUp.Set(up);
            Vector3 p = jockey.localPosition; p.y = jockeyDown + jockeyUp.x; jockey.localPosition = p;
        }
        if (Tow != lampsOf) { lampsOf = Tow; towLamps = Tow != null ? Tow.GetComponent<VehicleVisuals>() : null; }
        if (tails == null) { tails = look.Lamps("tail_l", "tail_r"); left = look.Lamps("ind_rl"); right = look.Lamps("ind_rr"); }
        // plugged into the vehicle in front
        VehicleVisuals.Show(tails, towLamps == null ? VehicleVisuals.Lamp.Off : towLamps.BrakeLightsOn ? VehicleVisuals.Lamp.Brake : towLamps.TailLit ? VehicleVisuals.Lamp.Tail : VehicleVisuals.Lamp.Off);
        VehicleVisuals.Show(left, towLamps != null && towLamps.IndicatorLeftOn ? VehicleVisuals.Lamp.Amber : VehicleVisuals.Lamp.Off);
        VehicleVisuals.Show(right, towLamps != null && towLamps.IndicatorRightOn ? VehicleVisuals.Lamp.Amber : VehicleVisuals.Lamp.Off);
    }

    private static float Ground(Vector3 p, float near) =>
        Physics.Raycast(new Vector3(p.x, near + 2.5f, p.z), Vector3.down, out var h, 6f, Build.GroundMask, QueryTriggerInteraction.Ignore) ? h.point.y : near;
}
