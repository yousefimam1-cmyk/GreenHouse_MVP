using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Somebody in the saddle: tack on the animal (RideTack), the rider's skeleton astride it and the reins from the bit to both fists.
/// The same for the player, co-op players and villagers, on horse, camel and donkey: RideRig.On(animal).Seat(person).
/// The legs are solved once when somebody gets on (ankles outside the flanks, knees turned out until thigh and shin clear the body,
/// whatever the size of the person); every frame costs two short limbs a side, 20 bones and one 100-point strip for the reins.
/// Runs after everything that moves the animal, so the rider never lags behind the saddle.
/// </summary>
[DefaultExecutionOrder(200)]
public class RideRig : MonoBehaviour
{
    public const float MountTime = 0.9f;
    private const int Hips = 0, Spine = 1, Chest = 2, Upper = 3, Neck = 4, Head = 5, LArm = 6, RArm = 12, LLeg = 18, RLeg = 22, Posed = 26;

    public AnimalBody Animal { get; private set; }
    public RideShape Shape { get; private set; }
    public PersonBody Rider { get; private set; }
    /// <summary>1 in the saddle, 0 on the ground.</summary>
    public float Seated { get; private set; }
    public bool Leaving { get; private set; }
    /// <summary>Somebody rides without a body to be seen (first person): the reins go to where the hands would be.</summary>
    public bool Held;

    private Transform saddle, head; private readonly Transform[] neck = new Transform[4]; private Vector3 bodyRest, headRest;
    private RideTack tack; private GameObject stirrups; private float scale = 1f;

    /// <summary>The tack of an animal, put on when it has none yet. Null for animals nobody rides.</summary>
    public static RideRig On(AnimalBody b)
    {
        if (b == null || b.Pose == null || !b.Pose.Bound || RideShape.Get(b.Species.id) == null) return null;
        var r = b.GetComponent<RideRig>(); if (r != null) return r;
        r = b.gameObject.AddComponent<RideRig>(); r.Setup(b); return r;
    }
    public static void Off(AnimalBody b) { var r = b != null ? b.GetComponent<RideRig>() : null; if (r != null) { r.Let(); r.tack.Remove(); Destroy(r); } }

    private void Setup(AnimalBody b)
    {
        Animal = b; Shape = RideShape.Get(b.Species.id);
        saddle = Holder("body", "Saddle", out bodyRest); head = Holder("head", "Bridle", out headRest); if (head == null) { head = saddle; headRest = bodyRest; }
        for (int i = 0; i < 4; i++) { Quaternion q; Vector3 p; b.Pose.Rest(i < 3 ? "neck" + (i + 1) : "head", out neck[i], out q, out p); if (neck[i] == null) neck[i] = saddle; }
        tack = new RideTack(this, saddle, bodyRest, head, headRest);
    }
    /// <summary>A node on a bone that stands like the animal (x right, y up, z forward) while it is at rest.</summary>
    private Transform Holder(string bone, string what, out Vector3 pos)
    {
        Transform t; Quaternion rest; if (!Animal.Pose.Rest(bone, out t, out rest, out pos)) return null;
        var h = new GameObject(what).transform; h.SetParent(t, false); h.localRotation = Quaternion.Inverse(rest); float s = Mathf.Max(1e-6f, Mathf.Abs(t.lossyScale.y)); h.localScale = Vector3.one * (transform.lossyScale.y / s); return h;
    }
    public Vector3 World(Vector3 rest) => saddle.TransformPoint(rest - bodyRest);
    public Vector3 Rest(Vector3 world) => saddle.InverseTransformPoint(world) + bodyRest;

    // ---------------------------------------------------------------- getting on and off
    private readonly Quaternion[] w = new Quaternion[Posed]; private readonly Vector3[] p = new Vector3[Posed], j = new Vector3[Posed]; private Quaternion[] idle, fist;
    private Vector3 homePos, groundPos; private Quaternion homeRot, groundRot; private bool fitted; private float clock; private RideCloth cloth;
    private Vector3 hip0, footR, poleR; private float k = 1f, thigh, shin, upperArm, foreArm;

    /// <summary>Put somebody in the saddle. at once: no climbing on (view switched, a rider met on the road).</summary>
    public void Seat(PersonBody who, bool atOnce)
    {
        if (who == null || who.Bones == null || who == Rider && !Leaving) return;
        if (Rider != null) Let();
        Rider = who; who.Seated = true; Leaving = false; var t = who.transform; homePos = t.localPosition; homeRot = t.localRotation; groundPos = t.position; groundRot = t.rotation; clock = atOnce ? 1f : 0f; Seated = clock;
        Fit(); if (atOnce) Dress(true); Tick(0f);
    }
    /// <summary>Climb down to a place on the ground; the body belongs to its owner again when that is done.</summary>
    public void Leave(Vector3 ground, Quaternion facing) { Held = false; if (Rider == null) return; if (!Rider.gameObject.activeInHierarchy) { Let(); return; } Leaving = true; clock = 1f; groundPos = ground; groundRot = facing; }
    /// <summary>Let go of the rider at once.</summary>
    public void Let()
    {
        if (Rider != null) { Dress(false); Rider.transform.localPosition = homePos; Rider.transform.localRotation = homeRot; if (Rider.Bones != null) for (int i = 26; i < Rider.Bones.Length; i++) Rider.Bones[i].localRotation = Quaternion.identity; }
        if (Rider != null) Rider.Seated = false; Rider = null; Leaving = false; Seated = 0f; clock = 0f; fitted = false; if (stirrups != null) stirrups.SetActive(false);
    }
    private void OnDestroy() { if (Rider != null) Let(); if (tack != null) tack.Remove(); }

    private void Dress(bool on) { if (cloth != null) cloth.Wear(on); }

    /// <summary>Everything that depends on the size of the person: seat, feet, knees, robe.</summary>
    public void Fit()
    {
        var d = Rider.Data; scale = Mathf.Max(0.01f, saddle.lossyScale.y); k = Mathf.Max(0.05f, Rider.transform.lossyScale.y) / scale; fitted = true; fitFor = d; fitScale = k;
        for (int i = 0; i < Posed; i++) j[i] = d.joints[i] * k;
        thigh = (j[RLeg + 1] - j[RLeg]).magnitude; shin = (j[RLeg + 2] - j[RLeg + 1]).magnitude; upperArm = (j[RArm + 2] - j[RArm + 1]).magnitude; foreArm = (j[RArm + 3] - j[RArm + 2]).magnitude;
        var s = Shape; hip0 = new Vector3(0f, s.centre + s.Skin(s.seat, 0f) + s.Thick(s.seat, 0f) + 0.118f * k + (j[Hips].y - j[RLeg].y), s.seat);
        if (idle == null || fist == null) { idle = Clip("idle"); fist = Clip("drive"); }
        Legs(); Pose(0f, 0f, 0f, 0f, 0f, 0f, 0f);
        cloth = RideCloth.For(this, Rider, k);
        if (s.stirrups) Stirrups();
    }
    private PeopleData.Body fitFor; private float fitScale;
    private static Quaternion[] Clip(string name)
    {
        var q = new Quaternion[Posed]; for (int i = 0; i < Posed; i++) q[i] = Quaternion.identity;
        foreach (var c in PeopleData.Clips) if (c.name == name) for (int i = 0; i < Posed; i++) q[i] = PeopleData.Rotation(c, 0, i); return q;
    }

    /// <summary>Radius of the leg with a sleeve of cloth round it: thigh (0..1) and shin (1..2).</summary>
    public static float LegRadius(float t) => t < 1f ? Mathf.Lerp(0.092f, 0.070f, t) : Mathf.Lerp(0.070f, 0.056f, t - 1f);

    /// <summary>Free space between the legs and the animal where they come closest (rest pose).</summary>
    public float Room { get; private set; }
    private void Legs()
    {   // the right leg, the left one is its mirror image
        var s = Shape; float len = thigh + shin; Vector3 h = hip0 + j[RLeg] - j[Hips]; float best = -9f;
        for (float drop = s.drop; drop > s.drop * 0.62f; drop -= s.drop * 0.08f)   // short legs on a broad back: knees higher
        for (float x = 0.12f; x < 0.62f; x += 0.01f)
        {
            if (x < s.Skin(h.z + s.ahead * len, 90f) - (s.ahead > 0.3f ? 0.06f : -0.04f)) continue;   // beside the widest part, not under the belly where the forelegs swing
            Vector3 a = new Vector3(x, h.y - drop * len, h.z + s.ahead * len), dir = a - h; float d = dir.magnitude; if (d > len * 0.985f) break;
            if (s.Distance(a + new Vector3(0f, -0.04f * k, 0.08f * k), true) < 0.062f * k) continue;
            dir /= d; Vector3 f = Vector3.ProjectOnPlane(Vector3.forward, dir).normalized, o = Vector3.Cross(f, dir).normalized; if (o.x < 0f) o = -o;
            for (float g = 12f; g <= 84f; g += 4f)
            {
                Vector3 pole = f * Mathf.Cos(g * Mathf.Deg2Rad) + o * Mathf.Sin(g * Mathf.Deg2Rad), knee = Knee(h, a, thigh, shin, pole); float clear = 9f;
                for (int i = 2; i <= 16; i++) { float t = i / 8f; Vector3 q = t < 1f ? Vector3.Lerp(h, knee, t) : Vector3.Lerp(knee, a, t - 1f); clear = Mathf.Min(clear, s.Distance(q, true) - LegRadius(t) * k + (t < 0.6f ? 0.022f * (0.6f - t) / 0.35f : 0f)); }
                if (clear > best) { best = Room = clear; footR = a; poleR = pole; }
                if (clear >= 0.004f) return;
            }
        }
    }
    private static Vector3 Knee(Vector3 a, Vector3 c, float l0, float l1, Vector3 pole)
    {
        Vector3 to = c - a; float d = Mathf.Clamp(to.magnitude, Mathf.Abs(l0 - l1) + 1e-4f, (l0 + l1) * 0.9995f); Vector3 n = to.normalized; pole = Vector3.ProjectOnPlane(pole, n).normalized;
        float x = (l0 * l0 + d * d - l1 * l1) / (2f * d); return a + n * x + pole * Mathf.Sqrt(Mathf.Max(0f, l0 * l0 - x * x));
    }
    /// <summary>The turn that brings a rest direction and its front to a new direction and front.</summary>
    private static Quaternion Turn(Vector3 dir0, Vector3 front0, Vector3 dir, Vector3 front) => Quaternion.LookRotation(Vector3.ProjectOnPlane(front, dir), dir) * Quaternion.Inverse(Quaternion.LookRotation(Vector3.ProjectOnPlane(front0, dir0), dir0));

    // ---------------------------------------------------------------- the pose, in the animal's rest space
    private void Pose(float lift, float lean, float pitch, float roll, float rein, float back, float nod)
    {
        // hips go with the saddle, the trunk stays over them whatever the back does
        w[Hips] = Quaternion.Euler(pitch * 0.35f + lean * 0.35f, 0f, roll * 0.3f); p[Hips] = hip0 + new Vector3(0f, lift, back);
        Vector3 up = new Vector3(0f, 1f, 0f);
        for (int i = Spine; i <= Upper; i++) { float u = i / 3f; w[i] = Quaternion.Slerp(w[Hips], Quaternion.Euler(pitch + lean, 0f, roll), u); Place(i, i - 1); }
        w[Neck] = Quaternion.Euler(pitch + lean * 0.5f, 0f, roll); Place(Neck, Upper); w[Head] = Quaternion.Euler(pitch + lean * 0.15f + nod, 0f, roll); Place(Head, Neck);
        for (int s = 0; s < 2; s++)
        {
            float x = s == 0 ? -1f : 1f; int a = s == 0 ? LArm : RArm, l = s == 0 ? LLeg : RLeg;
            // leg
            w[l] = w[Hips]; Place(l, Hips); Vector3 foot = new Vector3(footR.x * x, footR.y, footR.z), pole = new Vector3(poleR.x * x, poleR.y, poleR.z), knee = Knee(p[l], foot, thigh, shin, pole);
            Vector3 front = Vector3.ProjectOnPlane(pole, foot - p[l]);
            w[l] = Turn(j[l + 1] - j[l], Vector3.forward, knee - p[l], front); p[l + 1] = knee; w[l + 1] = Turn(j[l + 2] - j[l + 1], Vector3.forward, foot - knee, front); p[l + 2] = foot;
            w[l + 2] = w[l + 3] = Quaternion.Euler(Shape.toes, x * 14f, 0f); Place(l + 3, l + 2);
            // arm: fist over the pommel, thumb up, elbow down and a little out
            w[a] = w[Upper]; Place(a, Upper); w[a + 1] = w[a]; Place(a + 1, a);
            Vector3 fistAt = hip0 + new Vector3(Shape.hands.x * x, (Shape.hands.y + 0.03f) * k + lift * 0.4f, Shape.hands.z * k + rein), dir = new Vector3(-0.34f * x, -0.12f, 1f).normalized, thumb = new Vector3(-0.22f * x, 1f, 0.10f), wrist = fistAt - dir * 0.085f * k;
            Vector3 to = wrist - p[a + 1]; float reach = (upperArm + foreArm) * 0.985f; if (to.magnitude > reach) { wrist = p[a + 1] + to.normalized * reach; }
            Vector3 elbow = Knee(p[a + 1], wrist, upperArm, foreArm, new Vector3(0.55f * x, -1f, -0.35f));
            Vector3 bend = Vector3.Cross(elbow - p[a + 1], wrist - elbow);
            Vector3 rest = Vector3.Cross(j[a + 2] - j[a + 1], new Vector3(0f, 0f, 1f));
            w[a + 1] = Turn(j[a + 2] - j[a + 1], rest, elbow - p[a + 1], bend); p[a + 2] = elbow; w[a + 2] = Turn(j[a + 3] - j[a + 2], rest, wrist - elbow, bend); p[a + 3] = wrist;
            Vector3 f0 = (j[a + 4] - j[a + 3]).normalized, t0 = j[a + 5] - j[a + 3]; w[a + 3] = Turn(f0, t0, dir, thumb);
            w[a + 4] = w[a + 3] * fist[a + 4]; w[a + 5] = w[a + 3] * fist[a + 5]; Place(a + 4, a + 3); Place(a + 5, a + 3);
        }
    }
    private void Place(int i, int parent) { p[i] = p[parent] + w[parent] * (j[i] - j[parent]); }
    /// <summary>Where a bone is and how it is turned in the pose just made (rest space of the animal).</summary>
    public Vector3 At(int bone) => p[bone];
    public Quaternion TurnOf(int bone) => w[bone];
    public Vector3 Joint(int bone) => j[bone];

    /// <summary>The middle of the closed hand, where the rein runs through (world). side 0 left, 1 right.</summary>
    public Vector3 Grip(int side)
    {
        float x = side == 0 ? -1f : 1f;
        if (Rider != null && Rider.gameObject.activeInHierarchy && Rider.Bones != null)
        {   // on the real hand bone, also while climbing on
            int h = side == 0 ? LArm + 3 : RArm + 3; var b = Rider.Bones[h]; var d = Rider.Data.joints; Vector3 f = d[h + 1] - d[h], t = d[h + 2] - d[h], palm = Vector3.Cross(f, t).normalized * x;
            return b.TransformPoint(f * 0.82f + palm * 0.024f);
        }
        var s = Shape; float y = s.centre + s.Skin(s.seat, 0f) + s.Thick(s.seat, 0f);
        return Held ? World(new Vector3(s.hands.x * x, y + 0.14f + s.hands.y, s.seat + s.hands.z)) : World(s.On(s.seat + 0.22f, 14f * x, s.Thick(s.seat + 0.22f, 14f) + 0.012f));
    }
    /// <summary>The bit ring (camel, donkey: ring of the head rope) on one side (world).</summary>
    public Vector3 Bit(int side) => head.TransformPoint(new Vector3(side == 0 ? -Shape.bit.x : Shape.bit.x, Shape.bit.y, Shape.bit.z) - headRest);
    public Vector3 ReinEnd(int side) => tack != null ? tack.ReinEnd(side) : Vector3.zero;

    // ---------------------------------------------------------------- every frame
    private float pitchNow, rollNow, leanNow, reinNow;
    private void LateUpdate() => Tick(Time.deltaTime);

    /// <summary>Move rider and reins on by dt (LateUpdate; tests call it themselves).</summary>
    public void Tick(float dt)
    {
        if (Animal == null || saddle == null) return;
        if (Rider == null && !ReferenceEquals(Rider, null)) { Rider = null; Leaving = false; cloth = null; }   // gone with its owner
        bool near = Animal.Level <= 1 && !Animal.Hidden; tack.Show(near || (Animal.Level == 2 && (Rider != null || Held)), near);
        if (Rider != null && Rider.gameObject.activeInHierarchy) Ride(dt);
        else if (Leaving) Let();
        if (near) tack.Reins(this, neck, scale0);
    }
    private float scale0 => saddle.lossyScale.y;

    private void Ride(float dt)
    {
        if (!fitted || Rider.Data != fitFor || Mathf.Abs(Mathf.Max(0.05f, Rider.transform.lossyScale.y) / Mathf.Max(0.01f, saddle.lossyScale.y) - fitScale) > 0.01f || (cloth != null && !cloth.Fits(Rider))) { bool on = Seated > 0.5f; Dress(false); Fit(); Dress(on); }
        if (Leaving) { clock -= dt / MountTime; if (clock <= 0f) { Let(); return; } } else clock = Mathf.Min(1f, clock + dt / MountTime);
        Seated = clock; var q = Animal.Pose; float go = q.GoNow, gallop = q.GallopNow * go, trot = q.TrotNow * go * (1f - q.GallopNow), phase = q.Phase * Mathf.PI * 2f, ease = 1f - Mathf.Exp(-dt * 7f);
        Vector3 up = Quaternion.Inverse(saddle.rotation) * Vector3.up;
        // the bounce of the gait is evened out; a slope tilts the rider with the saddle, who gives way by less than half of it
        pitchNow += (Mathf.Clamp(Mathf.Atan2(up.z, up.y) * Mathf.Rad2Deg, -35f, 35f) * 0.8f + Animal.SlopeNow * 0.4f - pitchNow) * (dt > 0f ? 1f - Mathf.Exp(-dt * 18f) : 1f); rollNow += (Mathf.Clamp(-Mathf.Atan2(up.x, up.y) * Mathf.Rad2Deg, -20f, 20f) * 0.75f - rollNow) * (dt > 0f ? 1f - Mathf.Exp(-dt * 18f) : 1f);
        bool camel = Shape.ahead > 0.3f; leanNow += (2f * go + trot * (camel ? 2f : 6f) + gallop * (camel ? 6f : 15f) - leanNow) * ease;
        Vector3 bit = (Rest(Bit(0)) + Rest(Bit(1))) * 0.5f; reinNow += (Mathf.Clamp((bit.z - Shape.bit.z) * 0.35f + (bit.y - Shape.bit.y) * 0.05f, -0.05f, 0.06f) - reinNow) * (dt > 0f ? 1f - Mathf.Exp(-dt * 14f) : 1f);
        float lift = trot * (camel ? 0.008f : 0.030f) * (0.5f + 0.5f * Mathf.Sin(phase)) + gallop * (camel ? 0.01f : 0.020f + 0.014f * Mathf.Sin(phase + 1.8f)), sway = Mathf.Sin(phase * 2f) * (1f - gallop);
        Pose(lift, leanNow + sway * go * 1.2f, pitchNow, rollNow, reinNow, gallop * 0.015f * Mathf.Sin(phase), -sway * go * 0.8f);
        Apply();
    }

    private void Apply()
    {
        var b = Rider.Bones; var t = Rider.transform; Quaternion rot = saddle.rotation; Vector3 at = World(p[Hips]) - rot * Vector3.Scale(Rider.Data.joints[Hips], t.lossyScale); float m = Mathf.Clamp01(clock);
        if (m >= 1f)
        {
            t.SetPositionAndRotation(at, rot); b[0].localPosition = Vector3.zero; b[0].localRotation = w[0]; for (int i = 1; i < Posed; i++) b[i].localRotation = Quaternion.Inverse(w[PeopleData.Parents[i]]) * w[i];
            for (int i = Posed; i < b.Length; i++) b[i].localRotation = Quaternion.identity;
            Dress(true); return;
        }
        // up beside the animal, right leg over its back, down into the saddle
        float rise = Smooth(m * 1.45f), over = Smooth((m - 0.18f) / 0.82f), bend = Smooth((m - 0.10f) / 0.85f); Vector3 g = groundPos;
        Vector3 now = Vector3.Lerp(g, at, over); now.y = Mathf.Lerp(g.y, at.y, rise) + Mathf.Sin(m * Mathf.PI) * 0.10f; t.SetPositionAndRotation(now, Quaternion.Slerp(groundRot, rot, Smooth(m * 1.3f)));
        b[0].localPosition = Vector3.zero;
        for (int i = 0; i < Posed; i++) { Quaternion r = i == 0 ? w[0] : Quaternion.Inverse(w[PeopleData.Parents[i]]) * w[i]; b[i].localRotation = Quaternion.Slerp(idle[i], r, bend); }
        float swing = Mathf.Sin(Mathf.Clamp01((m - 0.12f) / 0.7f) * Mathf.PI); b[RLeg].localRotation = Quaternion.AngleAxis(62f * swing, Vector3.forward) * Quaternion.AngleAxis(25f * swing, Vector3.right) * b[RLeg].localRotation;
        for (int i = Posed; i < b.Length; i++) b[i].localRotation = Quaternion.identity;
        Dress(m > 0.5f);
    }
    private static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

    private void Stirrups()
    {
        if (stirrups != null) Destroy(stirrups);
        stirrups = tack.MakeStirrups(Shape, footR, k);
    }
}
