using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Moves an animal's skeleton in code: planted feet at any speed (walk, trot or pace, gallop; the stride follows the real
/// ground speed), grazing and drinking with the muzzle at the right height, lying down, sitting, sleeping, looking around,
/// tail, ears and chewing, birds that peck and fly, fish and lizards that bend. No clips, so nothing can slide or pop, and
/// every state blends into the next. Works in the animal's own space (x right, y up, z forward, metres), whatever axes the
/// importer gave the bones. One Tick costs some 30 bone rotations; AnimalBody calls it less often far away.
/// </summary>
public sealed class AnimalPoser
{
    private struct Bone { public Transform t; public Quaternion rest, invParent; public Vector3 pos; }
    private sealed class Leg
    {
        public int u, m, l, h; public bool fore, right; public float phase;
        public Vector2 j0, j3;                       // rest hip and fetlock (y, z)
        public float l0, l1, l2, a0, a1, a2, a3, bend;
        public Vector3 hip;
    }

    private readonly List<Bone> bones = new List<Bone>();
    private readonly Dictionary<string, int> index = new Dictionary<string, int>();
    private readonly List<Leg> legs = new List<Leg>();
    private readonly AnimalSpecies sp;
    private readonly float seed;
    private int body = -1, hips = -1, chest = -1, head = -1, jaw = -1, earL = -1, earR = -1, wingAL, wingAR, wingBL, wingBR, finL, finR;
    private readonly int[] neck, tail;
    private readonly Vector3 bodyParentScale; private readonly Quaternion bodyParentRot; private readonly Vector3 bodyLocal;
    private readonly Vector3 muzzle;

    // ---- what the animal is doing (0..1 are blended by the caller or here)
    /// <summary>Ground speed (m/s) and turn rate (degrees/s) of the root.</summary>
    public float Speed, Turn;
    /// <summary>Targets, reached smoothly.</summary>
    public float Graze, Lie, Sit, Sleep, Fly, Alert, Chew;
    /// <summary>Where the muzzle goes while grazing or drinking (m above the feet).</summary>
    public float FeedHeight;
    /// <summary>Look direction relative to the body (degrees, right and down positive).</summary>
    public float LookYaw, LookPitch;
    /// <summary>Climb angle while flying (degrees up), bank (degrees right).</summary>
    public float Climb, Bank;
    /// <summary>Wing beats: 0 glides, 1 flaps.</summary>
    public float Flap = 1f;

    /// <summary>Ground under each foot above the plane the body stands on (m, in the animal's space; order as Foot): uneven ground, crests, cross slopes.</summary>
    public readonly float[] Uneven = new float[4];
    /// <summary>How far each foot is before (+) or behind its resting place in the stride now (m).</summary>
    public readonly float[] Reached = new float[4];
    /// <summary>Where a foot stands at rest (x right, z forward, animal's space).</summary>
    public Vector3 Stand(int i) => new Vector3(legs[i].hip.x, 0f, legs[i].j3.y);

    public float LegLength { get; }
    public float Phase { get; private set; }
    public bool Bound => body >= 0;
    public float GrazeNow { get; private set; }
    public float LieNow { get; private set; }
    public float SitNow { get; private set; }
    public float FlyNow { get; private set; }
    private float sleepNow, yawNow, pitchNow, speedNow, turnNow, heightNow, alertNow, chewNow, time, wingPhase, trotNow, gallopNow, flickL, flickR, flickTimer, climbNow, bankNow;

    public AnimalPoser(Transform root, AnimalSpecies species, int seed = 0)
    {
        sp = species; this.seed = (seed * 0.618f) % 1f; time = this.seed * 40f; Phase = this.seed;
        neck = new int[0]; tail = new int[0];
        if (root == null || species == null) return;
        var inv = Quaternion.Inverse(root.rotation);
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            string n = Clean(t.name);
            if (n == null || index.ContainsKey(n) || t.parent == null) continue;
            index[n] = bones.Count;
            bones.Add(new Bone { t = t, rest = inv * t.rotation, invParent = Quaternion.Inverse(inv * t.parent.rotation), pos = root.InverseTransformPoint(t.position) });
        }
        body = Find("body"); hips = Find("hips"); chest = Find("chest"); head = Find("head"); jaw = Find("jaw"); earL = Find("earL"); earR = Find("earR");
        wingAL = Find("wingAL"); wingAR = Find("wingAR"); wingBL = Find("wingBL"); wingBR = Find("wingBR"); finL = Find("finL"); finR = Find("finR");
        if (body < 0) return;
        neck = Chain("neck"); tail = Chain("tail");
        var bt = bones[body].t; bodyParentRot = Quaternion.Inverse(inv * bt.parent.rotation); bodyLocal = bt.localPosition;
        Vector3 ls = bt.parent.lossyScale, rs = root.lossyScale;
        bodyParentScale = new Vector3(Safe(rs.x / Safe(ls.x)), Safe(rs.y / Safe(ls.y)), Safe(rs.z / Safe(ls.z)));
        int tip = Find("muzzle"); muzzle = tip >= 0 ? bones[tip].pos : head >= 0 ? bones[head].pos + new Vector3(0f, -0.1f, 0.2f) : Vector3.zero;
        AddLeg("fore", "R", true); AddLeg("fore", "L", true); AddLeg("hind", "R", false); AddLeg("hind", "L", false); AddLeg("leg", "R", false); AddLeg("leg", "L", false);
        float len = 0f; foreach (var l in legs) len = Mathf.Max(len, l.j0.x);
        LegLength = Mathf.Max(0.02f, len);
    }

    private static float Safe(float v) => Mathf.Abs(v) < 1e-6f ? 1f : v;
    /// <summary>Bones carry the prefix "b_" in the files, so mesh objects can never be mistaken for them.</summary>
    private static string Clean(string n) => n != null && n.StartsWith("b_") ? n.Substring(2) : null;
    private int Find(string n) => index.TryGetValue(n, out int i) ? i : -1;
    private int[] Chain(string n) { var l = new List<int>(); for (int i = 1; Find(n + i) >= 0; i++) l.Add(Find(n + i)); return l.ToArray(); }

    // angles in the y/z plane: 0 = forward, 90 = down (Unity's rotation about x adds to them)
    private static float Ang(Vector2 yz) => Mathf.Atan2(-yz.x, yz.y) * Mathf.Rad2Deg;
    private static Vector2 Dir(float a) { a *= Mathf.Deg2Rad; return new Vector2(-Mathf.Sin(a), Mathf.Cos(a)); }
    private static Vector2 YZ(Vector3 v) => new Vector2(v.y, v.z);
    private static Quaternion Rx(float a) => Quaternion.AngleAxis(a, Vector3.right);
    private static Quaternion Ry(float a) => Quaternion.AngleAxis(a, Vector3.up);
    private static Quaternion Rz(float a) => Quaternion.AngleAxis(a, Vector3.forward);
    private static float Wrap(float a) { a %= 360f; return a > 180f ? a - 360f : a < -180f ? a + 360f : a; }
    private static float Mix(float a, float b, float t) => a + Wrap(b - a) * t;
    private static float Go(float v, float to, float step) => v < to ? Mathf.Min(to, v + step) : Mathf.Max(to, v - step);
    private static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

    private void AddLeg(string part, string side, bool fore)
    {
        bool bird = part == "leg";
        int u = Find(part + "U" + side), m = Find(part + "M" + side), l = bird ? -1 : Find(part + "L" + side), h = Find(part + (bird ? "F" : "H") + side);
        if (u < 0 || m < 0 || h < 0 || (!bird && l < 0)) return;
        var g = new Leg { u = u, m = m, l = l, h = h, fore = fore, right = side == "R", hip = bones[u].pos };
        int toe = Find(part + "T" + side);
        Vector2 j0 = YZ(bones[u].pos), j1 = YZ(bones[m].pos), j2 = bird ? YZ(bones[h].pos) : YZ(bones[l].pos), j3 = YZ(bones[h].pos), j4 = toe >= 0 ? YZ(bones[toe].pos) : j3 + new Vector2(-0.05f, 0.03f);
        g.j0 = j0; g.j3 = j3; g.l0 = Len(Sub(j1, j0)); g.l1 = Len(Sub(j2, j1)); g.l2 = bird ? 0f : Len(Sub(j3, j2));
        g.a0 = Ang(Sub(j1, j0)); g.a1 = Ang(Sub(j2, j1)); g.a2 = bird ? 90f : Ang(Sub(j3, j2)); g.a3 = Ang(Sub(j4, j3));
        g.bend = Mathf.Sign(Wrap(g.a0 - Ang(Sub(j2, j0))));
        legs.Add(g);
    }
    private static float Len(Vector2 v) => Mathf.Max(1e-4f, Mathf.Sqrt(v.x * v.x + v.y * v.y));
    private static Vector2 Sub(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);

    private void Set(int b, Quaternion local) { if (b >= 0) { var k = bones[b]; k.t.localRotation = k.invParent * local * k.rest; } }

    /// <summary>Skip the blending (tests, spawning an animal that already lies down).</summary>
    public void Snap()
    {
        GrazeNow = Graze; LieNow = Lie; SitNow = Sit; sleepNow = Sleep; FlyNow = Fly; speedNow = Speed; turnNow = Turn; yawNow = LookYaw; pitchNow = LookPitch; heightNow = FeedHeight; alertNow = Alert; chewNow = Chew; climbNow = Climb; bankNow = Bank;
        bendNow = float.NaN; float f = Froude(speedNow); trotNow = f > 0.55f ? 1f : 0f; gallopNow = f > 1.4f ? 1f : 0f;
    }
    public void SetPhase(float p) { Phase = p; wingPhase = p; }

    private float Froude(float v) => v / Mathf.Sqrt(9.81f * LegLength);

    /// <summary>Metres covered by one full stride at speed v.</summary>
    public float Stride(float v, out float duty)
    {
        float f = Froude(v);
        duty = Mathf.Lerp(Mathf.Lerp(0.64f, 0.46f, trotNow), 0.32f, gallopNow);
        float want = LegLength * (0.85f + 1.2f * f), reach = 0.42f;
        return Mathf.Clamp(want, LegLength * 0.35f, 2f * reach * LegLength / duty);
    }

    public void Tick(float dt)
    {
        if (!Bound) return;
        time += dt; maxBend = dt > 0f ? dt * 220f : 360f;
        // states blend at an animal's pace: big ones lie down slowly
        float slow = Mathf.Lerp(1.4f, 0.55f, Mathf.Clamp01(LegLength));
        bool moving = Speed > 0.03f;
        LieNow = Go(LieNow, moving ? 0f : Lie, dt * slow); SitNow = Go(SitNow, moving ? 0f : Sit, dt * slow * 1.4f);
        GrazeNow = Go(GrazeNow, LieNow > 0.3f && Sleep < 0.5f ? 0f : Graze, dt * 0.9f); sleepNow = Go(sleepNow, Sleep, dt * 0.5f); FlyNow = Go(FlyNow, Fly, dt * 3f);
        alertNow = Go(alertNow, Alert, dt * 2.5f); chewNow = Go(chewNow, Chew, dt * 2f);
        float k = 1f - Mathf.Exp(-dt * 6f), kl = 1f - Mathf.Exp(-dt * 3.5f);
        speedNow += (Speed - speedNow) * (1f - Mathf.Exp(-dt * 10f)); turnNow += (Mathf.Clamp(Turn, -160f, 160f) - turnNow) * kl; yawNow += (Mathf.Clamp(LookYaw, -95f, 95f) - yawNow) * kl; pitchNow += (Mathf.Clamp(LookPitch, -45f, 45f) - pitchNow) * kl;
        heightNow += (FeedHeight - heightNow) * k; climbNow += (Climb - climbNow) * kl; bankNow += (Bank - bankNow) * kl;
        float f = Froude(speedNow);
        trotNow = Go(trotNow, f > 0.55f ? 1f : 0f, dt * 3f); gallopNow = Go(gallopNow, f > 1.4f ? 1f : 0f, dt * 2.5f);
        if (speedNow > 0.02f) { float s = Stride(speedNow, out _); Phase += speedNow * dt / s; } 
        Phase -= Mathf.Floor(Phase);
        if (dt > 0f && (flickTimer -= dt) <= 0f) { flickTimer = 1.2f + 3.5f * Rand(11f); if (Rand(3f) > 0.5f) flickL = 1f; else flickR = 1f; }
        flickL = Go(flickL, 0f, dt * 4f); flickR = Go(flickR, 0f, dt * 4f);
        switch (sp.kind)
        {
            case AnimalKind.Bird: Bird(dt); break;
            case AnimalKind.Fish: Fish(dt); break;
            case AnimalKind.Lizard: Lizard(); break;
            default: Quadruped(); break;
        }
    }

    private float Rand(float k) { float v = Mathf.Sin((time + seed) * 12.9898f + k * 78.233f) * 43758.547f; return v - Mathf.Floor(v); }

    private void MoveBody(Vector3 offset, Quaternion rot)
    {
        var b = bones[body];
        Vector3 o = Vector3.Scale(bodyParentRot * offset, bodyParentScale);
        b.t.localPosition = bodyLocal + o;
        Set(body, rot);
    }

    // ---------------------------------------------------------------- four legs
    private void Quadruped()
    {
        float L = LegLength, go = Mathf.Clamp01(speedNow / Mathf.Max(0.05f, sp.walk * 0.5f)), lie = Ease(LieNow), sit = Ease(SitNow) * (1f - lie);
        float stride = Stride(speedNow, out float duty), A = go * stride * duty * 0.5f, breathe = Mathf.Sin(time * (1.5f + gallopNow * 3f)) * 0.004f * L;
        float tau = Mathf.PI * 2f, ph2 = Phase * tau * 2f;
        // how far the body sinks when the animal lies: elbows come down to a hand above the ground
        float elbow = L; foreach (var g in legs) if (g.fore) elbow = Mathf.Min(elbow, bones[g.m].pos.y);
        float drop = lie * (elbow - 0.115f * L) + go * 0.022f * L;
        float bob = go * (Mathf.Sin(ph2 + 0.6f) * Mathf.Lerp(0.010f, 0.030f, trotNow) * (1f - gallopNow) + Mathf.Sin(Phase * tau) * 0.045f * gallopNow) * L;
        float pitch = gallopNow * go * Mathf.Sin(Phase * tau + 1.2f) * 5f + Mathf.Sin(lie * Mathf.PI) * (sp.kind == AnimalKind.Quadruped ? 9f : 0f);   // down on the knees first
        float roll = go * Mathf.Sin(Phase * tau) * (sp.pace ? 2.6f : 1.6f) * (1f - gallopNow) + lie * 7f * (seed > 0.5f ? 1f : -1f);
        Vector3 hipPos = hips >= 0 ? bones[hips].pos : Vector3.zero, bodyPos = bones[body].pos;
        var off = new Vector3(0f, breathe - drop + bob, 0f);
        if (sit > 0f && chest >= 0)
        {   // haunches down, shoulders where they were
            Vector3 cp = bones[chest].pos; float dz = Mathf.Max(0.02f, cp.z - hipPos.z), low = Mathf.Clamp((hipPos.y - 0.40f * L) / dz, 0f, 0.80f);
            pitch -= Mathf.Asin(low) * Mathf.Rad2Deg * sit; Vector3 now = Rx(pitch) * (cp - bodyPos) + bodyPos; off += new Vector3(0f, cp.y - now.y - 0.03f * L, cp.z - now.z) * sit;
        }
        MoveBody(off, Rx(pitch) * Rz(roll));
        float bend = Mathf.Clamp(turnNow, -90f, 90f) * 0.10f;
        Quaternion hipL = Ry(-bend) * Rx(-gallopNow * go * Mathf.Sin(Phase * tau) * 6f), chL = Ry(bend * 0.6f);
        Set(hips, hipL); Set(chest, chL);

        int nth = -1;
        foreach (var g in legs)
        {
            nth++;
            // footfall order: walk = hind then fore of the same side; trot = diagonal pairs (camels pace: side pairs); gallop = hind pair, fore pair
            float walkP = (g.right ? 0f : 0.5f) + (g.fore ? 0.25f : 0f), trotP = sp.pace ? (g.right ? 0f : 0.5f) + (g.fore ? 0.07f : 0f) : (g.right == g.fore ? 0.5f : 0f);
            float gallP = (g.fore ? 0.45f : 0f) + (g.right ? 0f : 0.12f);
            float shift = MixPhase(MixPhase(walkP, trotP, Ease(trotNow)), gallP, Ease(gallopNow));
            float p = Phase - shift; p -= Mathf.Floor(p);
            float z, y = 0f, cannon, hoof = 0f;
            if (p < duty) { float s = p / duty; z = A * (1f - 2f * s); cannon = -z / L * 42f; hoof = Ease((s - 0.7f) / 0.3f) * 38f * go; }
            else
            {
                float s = (p - duty) / (1f - duty), up = Mathf.Sin(s * Mathf.PI); z = -A + 2f * A * Ease(s);
                y = up * go * L * Mathf.Lerp(g.fore ? 0.085f : 0.07f, g.fore ? 0.19f : 0.16f, Mathf.Max(trotNow * 0.6f, gallopNow));
                cannon = -z / L * 42f + go * (g.fore ? 48f : 26f) * Mathf.Sin(Mathf.Clamp01(s * 1.15f) * Mathf.PI) * (0.65f + 0.35f * trotNow); hoof = go * 38f * (1f - Ease(s * 1.2f)) + go * 20f * up;
            }
            if (sp.id == "gerbil") hoof *= 0.35f;      // long flat hind feet: the toes would dig in
            if (nth < 4) Reached[nth] = z;
            // hip joint after the body moved
            int par = g.fore ? chest : hips; Vector3 pp = par >= 0 ? bones[par].pos : bodyPos;
            Quaternion rb = Rx(pitch) * Rz(roll);
            Vector3 hip = bodyPos + off + rb * (pp - bodyPos + (g.fore ? chL : hipL) * (g.hip - pp));
            float parentA = pitch + (g.fore ? 0f : -gallopNow * go * Mathf.Sin(Phase * tau) * 6f);
            var foot = new Vector2(g.j3.x + y + (nth < 4 ? Uneven[nth] * (1f - lie) * (1f - sit) : 0f), g.j3.y + z);
            float ca = g.a2 + cannon * go, ha = g.a3 + hoof;
            if (sit > 0f && !g.fore) { ca = Mix(ca, 10f, sit); foot = new Vector2(Mathf.Lerp(foot.x, 0.06f * L, sit), Mathf.Lerp(foot.y, hip.z + 0.40f * L, sit)); ha = Mix(ha, 6f, sit); }
            var ankle = Sub(foot, Mul(Dir(ca), g.l2));
            Vector2 h2 = YZ(hip); h2.x += drop - go * 0.022f * L;      // legs fold by angle while it lies down, not by squeezing the leg
            Vector2 to = Sub(ankle, h2);
            float d = Mathf.Clamp(Len(to), Mathf.Abs(g.l0 - g.l1) + 1e-3f, (g.l0 + g.l1) * 0.9995f);
            float A0 = Mathf.Acos(Mathf.Clamp((g.l0 * g.l0 + d * d - g.l1 * g.l1) / (2f * g.l0 * d), -1f, 1f)) * Mathf.Rad2Deg;
            float ua = Ang(to) + g.bend * A0; var knee = Add(h2, Mul(Dir(ua), g.l0)); float ma = Ang(Sub(ankle, knee));
            if (lie > 0f)
            {
                // folded under the body: forearm forward, cannon back beneath it; hind shank back, cannon forward. Dogs and cats keep the paws in front.
                float lu, lm, lc, lh;
                if (g.fore) { lu = g.a0 + 6f; lm = 2f; lc = sp.foldedSit ? 4f : 176f; lh = sp.foldedSit ? 6f : 178f; }
                else { lu = 38f; lm = 164f; lc = 8f; lh = 4f; }
                float k = Mathf.Clamp01(lie * 1.25f); ua = Mix(ua, lu, k); ma = Mix(ma, lm, k); ca = Mix(ca, lc, k); ha = Mix(ha, lh, k);
            }
            float splay = lie * (g.fore ? 6f : 10f) * (g.right ? 1f : -1f);
            Set(g.u, Rz(splay - roll * (1f - lie)) * Rx(Wrap(ua - g.a0 - parentA))); Set(g.m, Rx(Wrap(ma - g.a1 - (ua - g.a0)))); Set(g.l, Rx(Wrap(ca - g.a2 - (ma - g.a1)))); Set(g.h, Rx(Wrap(ha - g.a3 - (ca - g.a2))));
        }
        NeckAndHead(off, pitch, chest, go);
        // tail: hangs, swishes at flies, streams out at a run
        float swish = Mathf.Sin(time * 2.3f + seed * 9f) * (0.35f + 0.65f * Mathf.Clamp01(Mathf.Sin(time * 0.37f + seed * 20f) * 3f)) * (1f - sleepNow);
        float wag = sp.id == "dog" ? Mathf.Sin(time * 11f) * 24f * Mathf.Max(alertNow, 0.15f) : 0f;
        for (int i = 0; i < tail.Length; i++)
            Set(tail[i], Ry(swish * (7f + 5f * i) + (i == 0 ? wag : wag * 0.5f) - bend * 0.8f) * Rx((i == 0 ? (trotNow * 14f + gallopNow * 26f) * go + (sp.id == "dog" ? alertNow * 28f : 0f) - pitch * 0.7f + lie * 40f : 3f * Mathf.Sin(ph2 - i) * go) + (sp.id == "cat" && i > 0 ? alertNow * 24f : 0f)));
    }

    private static float MixPhase(float a, float b, float t) { float d = b - a; d -= Mathf.Round(d); return a + d * t; }
    private static Vector2 Mul(Vector2 v, float k) => new Vector2(v.x * k, v.y * k);
    private static Vector2 Add(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);

    /// <summary>Neck joints share the bend; the angle that puts the muzzle at the wanted height is solved, not guessed.</summary>
    private void NeckAndHead(Vector3 bodyOff, float bodyPitch, int root, float go)
    {
        if (neck.Length == 0 || head < 0) return;
        float g = Ease(GrazeNow), sleep = Ease(sleepNow) * Ease(Mathf.Max(LieNow, SitNow));
        float want = Mathf.Lerp(heightNow, 0.03f * LegLength, sleep), w = Mathf.Max(g, sleep);
        float rip = g * (1f - go) * (Mathf.Sin(time * 2.1f + seed * 7f) * 2.2f + Mathf.Max(0f, Mathf.Sin(time * 0.9f + seed * 3f)) * 2f);
        Vector3 basePos = bones[body].pos + bodyOff + Rx(bodyPitch) * (bones[neck[0]].pos - bones[body].pos);
        float headDown = Mathf.Lerp(sp.kind == AnimalKind.Bird ? 62f : 66f, 24f, sleep), restHead = Ang(YZ(muzzle - bones[head].pos));
        float bend = 0f;
        if (w > 0.001f)
        {
            bend = Reach(basePos, bodyPitch, headDown, want);
        }
        float nod = go * (Mathf.Sin(Phase * Mathf.PI * 4f + 0.9f) * Mathf.Lerp(sp.id == "camel" ? 3.5f : 2.4f, 1.2f, trotNow) + gallopNow * Mathf.Sin(Phase * Mathf.PI * 2f) * 6f);
        float idle = (1f - w) * (1f - go) * Mathf.Sin(time * 0.6f + seed * 5f) * 1.5f, sum = bodyPitch, yaw = Mathf.Clamp(yawNow + turnNow * 0.12f, -95f, 95f) * (1f - w * 0.7f), pit = pitchNow * (1f - w);
        float stretch = (gallopNow * 13f + trotNow * 4f) * go - alertNow * 7f * (1f - w) + (sp.foldedSit ? go * 10f : 0f);
        for (int i = 0; i < neck.Length; i++)
        {
            float share = Share(i), b = bend * share * w + (nod + idle + rip + pit * 0.4f + stretch) * share - bodyPitch * share * (1f - w) * 0.75f;
            sum += b; Set(neck[i], Ry(yaw * share * 0.55f) * Rx(b));
        }
        float level = Mathf.Lerp(restHead + pit * 0.6f - nod * 0.4f + stretch * 0.1f - alertNow * 4f, headDown, w);
        Set(head, Ry(yaw * 0.45f) * Rx(Wrap(level - restHead - sum)) * Rz(sleep * 12f * (seed > 0.5f ? 1f : -1f)));
        float chew = Mathf.Max(g * (1f - go), chewNow);
        if (jaw >= 0) Set(jaw, Ry(Mathf.Sin(time * 5.2f) * 4f * chew) * Rx((0.5f + 0.5f * Mathf.Sin(time * 5.2f + 1f)) * 8f * chew));
        float back = gallopNow * go * 22f - alertNow * 6f;
        if (earL >= 0) { Set(earL, Rz(-Mathf.Sin(flickL * Mathf.PI) * 26f) * Rx(-back)); Set(earR, Rz(Mathf.Sin(flickR * Mathf.PI) * 26f) * Rx(-back)); }
    }

    private float Share(int i) => neck.Length == 1 ? 1f : neck.Length == 2 ? (i == 0 ? 0.6f : 0.4f) : (i == 0 ? 0.55f : i == 1 ? 0.27f : 0.18f);

    /// <summary>Smallest neck bend that brings the muzzle down to the height (the lowest it can get when that is out of reach).</summary>
    private float Reach(Vector3 basePos, float pitch, float headDown, float want)
    {
        float lo = -40f, low = 1e9f, at = 0f;
        for (float a = -40f; a <= 170f; a += 15f)
        {
            float y = MuzzleY(basePos, pitch, a, headDown);
            if (y <= want)
            {
                float hi = a; for (int i = 0; i < 6; i++) { float mid = (lo + hi) * 0.5f; if (MuzzleY(basePos, pitch, mid, headDown) > want) lo = mid; else hi = mid; }
                at = (lo + hi) * 0.5f; low = 0f; break;
            }
            if (y < low) { low = y; at = a; }
            lo = a;
        }
        bendNow = float.IsNaN(bendNow) ? at : bendNow + Mathf.Clamp(at - bendNow, -maxBend, maxBend); return bendNow;
    }
    private float bendNow = float.NaN, maxBend = 360f;

    private float MuzzleY(Vector3 basePos, float pitch, float bend, float headDown)
    {
        float y = basePos.y, a = pitch;
        for (int i = 0; i < neck.Length; i++)
        {
            a += bend * Share(i);
            Vector2 seg = YZ((i + 1 < neck.Length ? bones[neck[i + 1]].pos : bones[head].pos) - bones[neck[i]].pos);
            y += Dir(Ang(seg) + a).x * Len(seg);
        }
        return y + Dir(headDown).x * Len(YZ(muzzle - bones[head].pos));
    }

    /// <summary>A bone with its rotation and place in the rest pose, in the animal's space (things that hang on it: saddle, bridle).</summary>
    public bool Rest(string bone, out Transform t, out Quaternion rest, out Vector3 pos)
    {
        int i = Find(bone); if (i < 0) { t = null; rest = Quaternion.identity; pos = Vector3.zero; return false; }
        t = bones[i].t; rest = bones[i].rest; pos = bones[i].pos; return true;
    }
    /// <summary>How much of the gait is trot and gallop, how much it moves at all (0..1).</summary>
    public float TrotNow => trotNow;
    public float GallopNow => gallopNow;
    public float GoNow => Mathf.Clamp01(speedNow / Mathf.Max(0.05f, sp.walk * 0.5f));

    /// <summary>Muzzle in the animal's space as posed now (feeding by hand, tests).</summary>
    public Vector3 Muzzle(Transform root) { int m = Find("muzzle"); return m >= 0 ? root.InverseTransformPoint(bones[m].t.position) : Vector3.zero; }
    /// <summary>Foot (fetlock) in the animal's space as posed now; order: fore right, fore left, hind right, hind left (birds: right, left).</summary>
    public Vector3 Foot(int i, Transform root) => root.InverseTransformPoint(bones[legs[i].h].t.position);
    public int LegCount => legs.Count;
    public IEnumerable<KeyValuePair<string, Transform>> Bones { get { foreach (var kv in index) yield return new KeyValuePair<string, Transform>(kv.Key, bones[kv.Value].t); } }

    // ---------------------------------------------------------------- birds
    private void Bird(float dt)
    {
        float L = LegLength, fly = Ease(FlyNow), go = Mathf.Clamp01(speedNow / Mathf.Max(0.05f, sp.walk * 0.5f)) * (1f - fly), lie = Ease(LieNow) * (1f - fly);
        float stride = Stride(speedNow, out float duty), A = go * stride * duty * 0.5f, tau = Mathf.PI * 2f;
        float beat = sp.id == "eagle" ? 2.1f : sp.id == "egret" ? 2.6f : sp.id == "hoopoe" ? 5f : sp.id == "chicken" ? 7f : 6f;
        if (FlyNow > 0.01f) wingPhase += dt * beat * Mathf.Clamp01(Flap); wingPhase -= Mathf.Floor(wingPhase);
        float feed = Ease(GrazeNow) * (1f - fly), peck = feed * (0.55f + 0.45f * Mathf.Clamp01(Mathf.Sin(time * 3.1f + seed * 9f) * 2f + 0.8f));
        float pitch = peck * (sp.id == "egret" ? 44f : sp.id == "hoopoe" ? 46f : 32f) * (1f - go * 0.4f) - fly * climbNow + fly * 4f;
        float flap = Mathf.Sin(wingPhase * tau), sink = lie * L * 0.66f;
        float knees = go > 0f ? L * (1f - Mathf.Sqrt(1f - Mathf.Min(0.8f, A * A / (L * L)))) + 0.045f * L * go : 0f;    // short straight legs: walks with bent knees or the feet would leave the ground
        var off = new Vector3(0f, -sink - knees + go * Mathf.Abs(Mathf.Sin(Phase * tau)) * 0.03f * L - fly * flap * Flap * 0.05f * L, 0f);
        float waddle = go * Mathf.Sin(Phase * tau) * 3f;      // the body rolls, the legs under it do not
        MoveBody(off, Rx(pitch) * Rz(waddle - fly * bankNow));
        foreach (var g in legs)
        {
            float p = Phase + (g.right ? 0f : 0.5f); p -= Mathf.Floor(p); float z, y = 0f, foot = 0f;
            if (p < duty) z = A * (1f - 2f * p / duty); else { float s = (p - duty) / (1f - duty); z = -A + 2f * A * Ease(s); y = Mathf.Sin(s * Mathf.PI) * go * L * 0.30f; foot = 55f * Mathf.Sin(s * Mathf.PI) * go; }
            Vector3 bp = bones[body].pos; Vector2 hip = YZ(bp + off + Vector3.up * sink + Rx(pitch) * (g.hip - bp)), to = Sub(new Vector2(g.j3.x + y, g.j3.y + z), hip);
            float d = Mathf.Clamp(Len(to), Mathf.Abs(g.l0 - g.l1) + 1e-3f, (g.l0 + g.l1) * 0.9995f);
            float a0 = Mathf.Acos(Mathf.Clamp((g.l0 * g.l0 + d * d - g.l1 * g.l1) / (2f * g.l0 * d), -1f, 1f)) * Mathf.Rad2Deg;
            float ua = Ang(to) + g.bend * a0; var knee = Add(hip, Mul(Dir(ua), g.l0)); float ma = Ang(Sub(Add(hip, to), knee)), fa = g.a3 + foot;
            ua = Mix(ua, 122f, lie); ma = Mix(ma, 10f, lie); fa = Mix(fa, 4f, lie);        // sits on its hocks
            // in the air: legs trail (herons stretch them out behind, others tuck them)
            bool trail = sp.id == "egret"; float fu = trail ? 165f : 120f, fm = trail ? 172f : 40f, ff = trail ? 172f : 110f;
            ua = Mix(ua, fu + pitch, fly); ma = Mix(ma, fm + pitch, fly); fa = Mix(fa, ff + pitch, fly);
            Set(g.u, Rz(-waddle) * Rx(Wrap(ua - g.a0 - pitch))); Set(g.m, Rx(Wrap(ma - g.a1 - (ua - g.a0)))); Set(g.h, Rx(Wrap(fa - g.a3 - (ma - g.a1))));
        }
        // neck: walking birds hold the head still, then thrust it forward
        float saw = Phase * 2f; saw -= Mathf.Floor(saw); float bob = go * (saw < 0.6f ? 1f - saw / 0.6f * 2f : -1f + Ease((saw - 0.6f) / 0.4f) * 2f) * 13f * (sp.id == "eagle" ? 0.2f : 1f);
        float save = GrazeNow; GrazeNow = Mathf.Clamp01(peck);
        BirdNeck(off, pitch, bob, fly, lie); GrazeNow = save;
        float up = Mathf.Lerp(8f, flap * (sp.id == "eagle" ? 34f : 46f) + 6f, Mathf.Clamp01(Flap)), tipLag = Mathf.Sin(wingPhase * tau - 1.0f) * 30f * Mathf.Clamp01(Flap) - 4f;
        Set(wingAR, Rz(up)); Set(wingAL, Rz(-up)); Set(wingBR, Rz(tipLag)); Set(wingBL, Rz(-tipLag));
        if (tail.Length > 0) Set(tail[0], Rx(-pitch * 0.4f * (1f - fly) + go * Mathf.Sin(Phase * tau * 2f) * 3f + fly * climbNow * 0.3f));
    }

    private void BirdNeck(Vector3 off, float pitch, float bob, float fly, float lie)
    {
        if (neck.Length < 2 || head < 0) return;
        float g = Ease(GrazeNow), restHead = Ang(YZ(muzzle - bones[head].pos)), headDown = 62f, bend = 0f;
        Vector3 basePos = bones[body].pos + off + Rx(pitch) * (bones[neck[0]].pos - bones[body].pos);
        if (g > 0.001f) bend = Reach(basePos, pitch, headDown, heightNow);
        float yaw = yawNow * (1f - g), tuck = Ease(sleepNow) * 1f, fwd = fly * (sp.id == "egret" ? -28f : 42f);   // herons fly with the neck folded back
        float b0 = bend * 0.6f * g + bob + fwd - pitch * (1f - g) * 0.6f + tuck * -20f, b1 = bend * 0.4f * g - bob * 1.4f + (sp.id == "egret" ? fly * 70f : fly * 10f) - pitch * (1f - g) * 0.4f + tuck * 34f;
        Set(neck[0], Ry(yaw * 0.2f) * Rx(b0)); Set(neck[1], Ry(yaw * 0.3f) * Rx(b1));
        float level = Mathf.Lerp(restHead + pitchNow * 0.6f, headDown, g) - fly * climbNow * 0.5f;
        Set(head, Ry(yaw * 0.5f + tuck * 40f) * Rx(Wrap(level - restHead - pitch - b0 - b1)));
    }

    // ---------------------------------------------------------------- lizard and fish
    private void Lizard()
    {
        float go = Mathf.Clamp01(speedNow / 0.1f), a = Phase * Mathf.PI * 2f, wave = go * 13f;
        MoveBody(new Vector3(0f, -(1f - go) * 0.012f + alertNow * 0.02f, 0f), Ry(Mathf.Sin(a) * wave * 0.25f) * Rx(-alertNow * 12f));
        Set(hips, Ry(Mathf.Sin(a) * -wave * 0.7f)); Set(chest, Ry(Mathf.Sin(a) * wave * 0.7f));
        for (int i = 0; i < neck.Length; i++) Set(neck[i], Ry(-Mathf.Sin(a) * wave * 0.3f + yawNow * 0.25f) * Rx(-alertNow * 6f + Mathf.Max(0f, Mathf.Sin(time * 5f)) * alertNow * 8f));
        Set(head, Ry(yawNow * 0.25f)); if (jaw >= 0) Set(jaw, Rx(GrazeNow * 10f * Mathf.Max(0f, Mathf.Sin(time * 6f))));
        foreach (var g in legs)
        {
            float p = Phase - (g.right == g.fore ? 0.5f : 0f); p -= Mathf.Floor(p); float s = p < 0.6f ? 1f - 2f * p / 0.6f : -1f + 2f * Ease((p - 0.6f) / 0.4f), lift = p < 0.6f ? 0f : Mathf.Sin((p - 0.6f) / 0.4f * Mathf.PI), side = g.right ? 1f : -1f;
            Set(g.u, Ry(-side * s * 30f * go) * Rz(side * lift * 16f * go)); Set(g.m, Rz(side * lift * 14f * go));
        }
        for (int i = 0; i < tail.Length; i++) Set(tail[i], Ry(Mathf.Sin(a - 0.9f * (i + 1)) * wave * 1.1f + Mathf.Sin(time * 0.8f + i) * 1.5f));
    }

    private void Fish(float dt)
    {
        wingPhase += dt * (1.1f + speedNow * 4.5f); wingPhase -= Mathf.Floor(wingPhase); float a = wingPhase * Mathf.PI * 2f, amp = 7f + 10f * Mathf.Clamp01(speedNow / sp.run) + Mathf.Abs(turnNow) * 0.04f, t = Mathf.Clamp(turnNow, -120f, 120f) * 0.12f;
        MoveBody(new Vector3(0f, Mathf.Sin(time * 1.3f + seed * 6f) * 0.006f, 0f), Ry(Mathf.Sin(a) * amp * 0.35f) * Rx(-climbNow) * Rz(-t * 0.5f));
        Set(head, Ry(t)); for (int i = 0; i < tail.Length; i++) Set(tail[i], Ry(Mathf.Sin(a - 0.9f * (i + 1)) * amp * (1f + 0.5f * i) - t));
        Set(finL, Rz(-Mathf.Sin(time * 5f) * 18f)); Set(finR, Rz(Mathf.Sin(time * 5f) * 18f));
    }
}
