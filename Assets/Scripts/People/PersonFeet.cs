using System;
using UnityEngine;

/// <summary>
/// Feet that stand still near the camera, on top of the clips: a planted foot is held where it touched down (position and direction) until the
/// clip lifts it, feet and hips follow slopes, kerbs and steps, somebody who stops or turns on the spot takes small steps instead of gliding,
/// and the trunk leans a little into starts, stops and turns. Two bones per leg, one ground ray per moved foot.
/// </summary>
[DefaultExecutionOrder(110)]   // after the clips, the face and ThirdPersonView; who rides belongs to RideRig (200)
public class PersonFeet : MonoBehaviour
{
    public const float Near = 20f, NearPhone = 9f, StepTime = 0.24f, StepLift = 0.05f;
    /// <summary>Off: the bare clips (tests compare).</summary>
    public static bool Enabled = true;
    /// <summary>Tests: height of the ground.</summary>
    public static Func<Vector3, float> Probe;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Enabled = true; Probe = null; Slots = 0; }

    private class Leg
    {
        public Transform up, low, foot; public Vector3 off, from, heel, ball, a, ta, normal = Vector3.up; public float lift, rise, yaw, fromYaw, step = -1f, ground, groundGoal, high; public Vector3 probed = new Vector3(1e9f, 0f, 0f);
        public Quaternion rot, tr; public bool down, loose, ahead1; public Vector3 speed, relHeel, relBall, ahead, was; public float turning;
    }
    private PersonBody body; private readonly Leg[] legs = { new Leg(), new Leg() }; private Transform hips, spine;
    private bool on, had; private float heelY, sink, bump, reach1, weight, pitch, bank, lastYaw; private Vector3 last, slow, reachRate;
    /// <summary>The feet are being held now (the legs may then take longer strides).</summary>
    public bool Holding => on;
    /// <summary>Longer or shorter strides than the clip's: set by PersonBody.Pace.</summary>
    public float Stride = 1f; private float stride = 1f;

    public void Setup(PersonBody b)
    {
        body = b; hips = b.Bone("Hips"); spine = b.Bone("Spine"); heelY = b.Data.joints[20].y; string[] s = { "Left", "Right" };
        for (int i = 0; i < 2; i++) { var l = legs[i]; l.up = b.Bone(s[i] + "UpperLeg"); l.low = b.Bone(s[i] + "LowerLeg"); l.foot = b.Bone(s[i] + "Foot"); }
        had = false;
    }
    private void OnEnable() => had = false;

    /// <summary>At most this many people at once besides the player (phone, PC).</summary>
    public const int MostPhone = 4, Most = 12; public static int Slots { get; private set; } private bool slot;
    private void OnDisable() => Free();
    private void Free() { if (slot) { slot = false; Slots--; } }
    private static int eyeFrame = -1; private static Vector3 eye; private static bool see;
    private bool Wanted()
    {
        if (!Enabled || body == null || body.Seated || !body.OnFeet || Vector3.Dot(transform.up, Vector3.up) < 0.97f) return false;
        if (!body.Skin(0).isVisible && !body.Skin(1).isVisible) return false;
        if (Time.frameCount != eyeFrame) { eyeFrame = Time.frameCount; var c = FoliageGrass.ViewCamera(); see = c != null; if (see) eye = c.transform.position; }
        float near = Application.isMobilePlatform ? NearPhone : Near; return see && (eye - transform.position).sqrMagnitude < near * near;
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime; if (dt <= 0f) return;
        on = Wanted(); if (!on) Free(); else if (!slot && !body.Player) { if (Slots < (Application.isMobilePlatform ? MostPhone : Most)) { slot = true; Slots++; } else on = false; }
        if (!on) { had = false; stride = 1f; return; }
        Vector3 root = transform.position, fwd = transform.forward; float size = transform.lossyScale.y, yaw = transform.eulerAngles.y; bool going = body.Walking;
        if (had && (root - last).sqrMagnitude > Mathf.Max(0.49f, 196f * dt * dt)) had = false;   // set down somewhere else
        if (!had) { last = root; slow = reachRate = Vector3.zero; lastYaw = yaw; reach1 = bump = sink = pitch = bank = 0f; weight = 1f; foreach (var l in legs) { l.off = Vector3.zero; l.yaw = 0f; l.step = -1f; l.down = l.loose = false; l.speed = Vector3.zero; l.turning = l.lift = 0f; l.probed.x = 1e9f; } }
        stride = Mathf.MoveTowards(stride, going ? Stride : 1f, dt * 2f);

        // what the clip wants
        Vector3 side = transform.right; float low = float.MaxValue;
        for (int i = 0; i < 2; i++)
        {
            var l = legs[i]; l.a = l.foot.position; l.rot = l.foot.rotation;
            if (stride != 1f) l.a += fwd * (Vector3.Dot(l.a - l.up.position, fwd) * (stride - 1f));
            Vector3 he = l.a + l.rot * new Vector3(0f, -heelY * size, -0.055f * size) - root, ba = l.a + l.rot * new Vector3(0f, -heelY * size, 0.125f * size) - root; l.high = Mathf.Min(he.y, ba.y); l.ahead = he.y < ba.y ? he - l.relHeel : ba - l.relBall; l.relHeel = he; l.relBall = ba; low = Mathf.Min(low, l.high);
        }
        // in the air (a jump, a fall): the bare clip
        float up = had ? root.y - last.y : 0f; Vector3 toe = Flat(root - last); toe = toe.sqrMagnitude > 1e-8f ? toe.normalized * (0.2f * size) : Vector3.zero; bool floor = false; for (int i = 0; i < 2; i++) { /* a standing foot keeps its height in the world while the body rises */ if (legs[i].down && Mathf.Abs(up) < 0.5f) legs[i].ground -= up; Ground(legs[i], legs[i].a + legs[i].off, root.y, dt, !had, !legs[i].down && going ? toe : Vector3.zero); floor |= Mathf.Abs(legs[i].groundGoal) < 0.3f; }
        weight = Mathf.MoveTowards(weight, floor ? 1f : 0f, dt * 7f);
        float rise = root.y - last.y; if (had && floor && Mathf.Abs(rise) > 0.05f && Mathf.Abs(rise) < 0.5f) bump = Mathf.Clamp(bump - rise, -0.4f, 0.4f); bump *= Mathf.Exp(-11f * dt);   // up a step at once: the body follows softly

        Vector3 way = Flat(root - last); float gone = way.magnitude; if (gone > 1e-5f) way /= gone;
        for (int i = 0; i < 2; i++)
        {
            var l = legs[i]; var other = legs[1 - i]; float reach = Vector3.Distance(l.up.position, l.low.position) + Vector3.Distance(l.low.position, l.foot.position); bool near = l.high < 0.022f * size && l.high < low + 0.014f * size, low2 = near;
            if (going && had && near) low2 = Vector3.Dot(l.ahead, way) < (!l.down ? -0.4f : body.Running ? -0.5f : 0.15f) * gone;   // on its way forward already: low over the ground is not on the ground
            if (!near || !going || l.off.sqrMagnitude < 0.0009f && Vector3.Dot(l.ahead, way) < -0.5f * gone) l.loose = false;
            else if (l.down && !low2) l.loose = true;   // let go while the clip still skims the ground: lifted
            else if (l.down && other.down && Vector3.Dot(l.a - root, way) < 0f && (l.ta - l.up.position - way * gone).sqrMagnitude > reach * reach) l.loose = true;   // stretched out behind: up it goes
            bool down = floor && low2 && !l.loose;
            if (l.step >= 0f)
            {
                l.step += dt / StepTime; if (l.step >= 1f || going) { l.step = -1f; l.loose = going; if (!going) { l.off = Vector3.zero; l.yaw = 0f; } }
                else { float k = l.step * l.step * (3f - 2f * l.step); l.off = l.from * (1f - k); l.yaw = l.fromYaw * (1f - k); }
                down = false;
            }
            else if (down && l.down && had)
            {
                // held: of heel and ball the one that rests stays exactly where it was
                float turn = Mathf.DeltaAngle(lastYaw, yaw); l.yaw = Mathf.Clamp(l.yaw - turn, -55f, 55f); var q = Quaternion.AngleAxis(l.yaw, Vector3.up) * l.rot;
                Vector3 dh = Flat(l.a + l.off + q * new Vector3(0f, -heelY * size, -0.055f * size) - l.heel), db = Flat(l.a + l.off + q * new Vector3(0f, -heelY * size, 0.125f * size) - l.ball);
                l.off -= dh.sqrMagnitude < db.sqrMagnitude ? dh : db; float most = (going ? 0.36f : 0.5f) * size; if (l.off.sqrMagnitude > most * most) { l.off = l.off.normalized * most; if (going) { l.loose = true; down = false; } }   // left too far behind: it is lifted and catches up
                if (!going && other.step < 0f && (l.off.sqrMagnitude > 0.0025f || Mathf.Abs(l.yaw) > 16f) && Need(l) >= Need(other)) { l.step = 0f; l.from = l.off; l.fromYaw = l.yaw; }
            }
            else { l.off = Glide(l.off, Vector3.zero, ref l.speed, going ? 0.14f : 0.18f, dt); l.yaw = Turn(l.yaw, 0f, ref l.turning, 0.16f, 400f, dt); }
            if (down || l.step >= 0f) { l.speed = had ? Capped((l.off - l.was) / dt, 6f) : Vector3.zero; l.turning = 0f; }   // let go later with the speed it has
            l.was = l.off;
            l.down = down;
            l.tr = Quaternion.AngleAxis(l.yaw, Vector3.up) * l.rot; l.ta = l.a + l.off; l.heel = l.ta + l.tr * new Vector3(0f, -heelY * size, -0.055f * size); l.ball = l.ta + l.tr * new Vector3(0f, -heelY * size, 0.125f * size);
        }

        // the hips go down until both feet reach the ground
        float want = 0f; for (int i = 0; i < 2; i++) { var l = legs[i]; if (l.down || !going) want = Mathf.Min(want, l.ground); }
        sink += (Mathf.Max(want, -0.35f) - sink) * (1f - Mathf.Exp(-12f * dt)); float drop = (sink + bump) * weight;
        for (int i = 0; i < 2; i++)
        {
            var l = legs[i]; float lift = l.lift += ((l.step >= 0f ? Mathf.Sin(l.step * Mathf.PI) * StepLift * size : l.loose ? Mathf.Min(0.11f, l.off.magnitude * 0.35f) * size : 0f) - l.lift) * (1f - Mathf.Exp(-28f * dt)); l.ta.y += (l.ground * weight) + lift + (floor ? Mathf.Max(0f, -l.high) : 0f);
        }
        reach1 = Glide(new Vector3(0f, reach1, 0f), new Vector3(0f, going ? -0.008f - 0.22f * Mathf.Max(0f, stride - 1f) : 0f, 0f), ref reachRate, 0.13f, dt).y; drop += reach1 * weight;   // longer steps: a little lower, steadily (a straight knee jumps far for a centimetre of hip)
        if (Mathf.Abs(drop) > 0.001f) hips.position += Vector3.up * drop;
        Lean(root, yaw, fwd, side, dt, going);
        for (int i = 0; i < 2; i++)
        {
            var l = legs[i]; if (l.normal.y < 0.999f && floor) l.tr = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, l.normal), l.down ? weight : 0.4f * weight) * l.tr;
            if (going || (l.ta - l.foot.position).sqrMagnitude > 1e-6f) Solve(l, fwd); if (l.yaw != 0f || l.normal.y < 0.999f || Mathf.Abs(drop) > 0.001f || l.off != Vector3.zero || l.high < 0f) l.foot.rotation = l.tr;
        }
        last = root; lastYaw = yaw; had = true;
    }

    private static float Need(Leg l) => l.off.sqrMagnitude * 400f + Mathf.Abs(l.yaw) * 0.06f;
    private static Vector3 Capped(Vector3 v, float most) { float m = v.magnitude; return m > most ? v * (most / m) : v; }
    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    /// <summary>Height of the ground under a foot over the body's own, asked again after 5 cm.</summary>
    private void Ground(Leg l, Vector3 at, float rootY, float dt, bool now, Vector3 toe)
    {
        float x = at.x - l.probed.x, z = at.z - l.probed.z;
        if (x * x + z * z > 0.0025f || now || l.ahead1 && toe == Vector3.zero)
        {
            l.probed = at; RaycastHit hit; l.ahead1 = toe != Vector3.zero;
            if (Probe != null) { l.probed.y = Probe(at); Vector3 n = new Vector3(Probe(at) - Probe(at + new Vector3(0.05f, 0f, 0f)), 0.05f, Probe(at) - Probe(at + new Vector3(0f, 0f, 0.05f))); l.normal = n.y > n.magnitude * 0.8f ? n.normalized : Vector3.up; }
            else if (Physics.Raycast(new Vector3(at.x, rootY + 0.55f, at.z), Vector3.down, out hit, 1.3f, Build.GroundMask, QueryTriggerInteraction.Ignore)) { l.probed.y = hit.point.y; l.normal = hit.normal.y > 0.8f ? hit.normal : Vector3.up; }
            else { l.probed.y = rootY - 5f; l.normal = Vector3.up; }
            if (toe != Vector3.zero)   // a foot on its way clears what comes next: the edge of a step, the slope
            {
                float y = Probe != null ? Probe(at + toe) : Physics.Raycast(new Vector3(at.x + toe.x, rootY + 0.55f, at.z + toe.z), Vector3.down, out hit, 1.3f, Build.GroundMask, QueryTriggerInteraction.Ignore) ? hit.point.y : -1e9f;
                if (y > l.probed.y && y < l.probed.y + 0.3f) l.probed.y = y;
            }
        }
        float g = l.probed.y - rootY; l.groundGoal = g; if (Mathf.Abs(g) > 0.42f) g = 0f;   // over an edge: as if it were flat
        if (now) { l.ground = g; l.rise = 0f; } else { Vector3 v = new Vector3(0f, l.rise, 0f); l.ground = Glide(new Vector3(0f, l.ground, 0f), new Vector3(0f, g, 0f), ref v, 0.05f, dt).y; l.rise = v.y; }
    }

    private void Lean(Vector3 root, float yaw, Vector3 fwd, Vector3 side, float dt, bool going)
    {
        Vector3 v = Flat(root - last) / dt; if (!had) v = Vector3.zero; slow += (v - slow) * (1f - Mathf.Exp(-6f * dt)); Vector3 d = v - slow;
        float p = Mathf.Clamp(Vector3.Dot(d, fwd) * 2f, -6f, 8f), b = Mathf.Clamp(-Vector3.Dot(d, side) * 2f, -6f, 6f), k = 1f - Mathf.Exp(-9f * dt); pitch += (p - pitch) * k; bank += (b - bank) * k;
        if (pitch * pitch + bank * bank > 0.04f) spine.rotation = Quaternion.AngleAxis(pitch, side) * Quaternion.AngleAxis(bank, fwd) * spine.rotation;
    }

    private static void Solve(Leg l, Vector3 fwd)
    {
        Vector3 u = l.up.position, k = l.low.position, a = l.foot.position; float ab = (k - u).magnitude, bc = (a - k).magnitude; Vector3 d = l.ta - u; float all = ab + bc, m = Mathf.Max(d.magnitude, Mathf.Abs(ab - bc) + 0.02f), soft = all * 0.975f; if (m > soft) m = soft + all * 0.018f * (1f - Mathf.Exp(-(m - soft) / (all * 0.018f)));   // never quite straight: a straight knee jumps
        Vector3 dir = d.normalized, pole = Vector3.ProjectOnPlane(k - (u + a) * 0.5f, dir) + Vector3.ProjectOnPlane(fwd, dir) * 0.02f; pole = pole.normalized;
        float cos = Mathf.Clamp((ab * ab + m * m - bc * bc) / (2f * ab * m), -1f, 1f); Vector3 knee = u + (dir * cos + pole * Mathf.Sqrt(1f - cos * cos)) * ab, end = u + dir * m;
        l.up.rotation = Quaternion.FromToRotation(k - u, knee - u) * l.up.rotation;
        l.low.rotation = Quaternion.FromToRotation(l.foot.position - l.low.position, end - l.low.position) * l.low.rotation;
    }

    /// <summary>Turn towards a direction with a soft start and a soft end (degrees; rate = its speed now).</summary>
    public static float Turn(float yaw, float want, ref float rate, float time, float most, float dt)
    {
        if (dt <= 0f) return yaw; float w = 2f / Mathf.Max(0.01f, time), x = w * dt, e = 1f / (1f + x + 0.48f * x * x + 0.235f * x * x * x), c = Mathf.Clamp(Mathf.DeltaAngle(want, yaw), -most * time, most * time), t = (rate + w * c) * dt;
        rate = (rate - w * t) * e; return yaw - c + (c + t) * e;
    }
    /// <summary>The same for a place on the ground: no start or stop from one picture to the next, corners become bends.</summary>
    public static Vector3 Glide(Vector3 at, Vector3 want, ref Vector3 speed, float time, float dt)
    {
        if (dt <= 0f) return at; float w = 2f / Mathf.Max(0.01f, time), x = w * dt, e = 1f / (1f + x + 0.48f * x * x + 0.235f * x * x * x); Vector3 c = at - want, t = (speed + c * w) * dt; speed = (speed - t * w) * e; return want + (c + t) * e;
    }
}
