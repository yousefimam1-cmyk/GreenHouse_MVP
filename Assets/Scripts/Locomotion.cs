using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace UnityRoom
{
    /// <summary>
    /// Walks a person. Path from the NavMesh, own steering, feet planted in the world (they cannot slide), arms by two-bone IK.
    /// Use: var l = Locomotion.Attach(go, body.Bone); l.Goto(point, faceDir); if (l.Arrived) ...; l.LookAt(point); l.Reach(...); l.Release(side).
    /// Root object: feet on the floor, looks to +z. Bones (own rest rotation is fine): hips spine chest neck head,
    /// uarmR farmR handR thighR shinR footR (+x side) and the same with L. Optional: fingR tipR thumbR, fingL tipL thumbL.
    /// Call order each frame: Customer/Staff Update, this Update (moves the root), this LateUpdate (poses the bones).
    /// Anything that follows a hand must run in LateUpdate with an execution order above 50.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class Locomotion : MonoBehaviour
    {
        public enum Side { Right = 0, Left = 1 }

        /// <summary>Nobody walks closer to another person than this.</summary>
        public const float Personal = .6f;
        public static readonly List<Locomotion> All = new List<Locomotion>();

        public float maxSpeed = 1.1f, acceleration = 1.5f, turnSpeed = 150f;

        /// <summary>At the goal, standing still and turned the right way.</summary>
        public bool Arrived { get; private set; } = true;
        /// <summary>Seconds without progress on the way to the goal. Above 3 it repaths by itself.</summary>
        public float StuckTime { get; private set; }
        /// <summary>No way to the goal at all: choose another one.</summary>
        public bool NoPath { get; private set; }
        public Vector3 Velocity { get; private set; }
        public float Speed => Velocity.magnitude;
        /// <summary>True when somebody else (the player) moves the root.</summary>
        public bool External { get; private set; }
        /// <summary>Raised when a foot lands, with the place.</summary>
        public event Action<Vector3> Stepped;

        // ---------- setup ----------
        class Bone { public Transform t; public Quaternion rot; public Vector3 pos; }
        class Arm
        {
            public Bone up, low, hand, fing, tip, thumb; public float a, b, s;
            public Vector3 dir, palm, hinge;                            // at rest, root space
            public Vector3 grip, now, fingers, palmTo; public float want, weight, speed, curl, curlWant;
        }
        class Foot
        {
            public Bone thigh, shin, foot; public float a, b, s; public Vector3 ball;   // ball: from the ankle, root space at rest
            public Vector3 at, from, to; public float yaw, yawFrom, yawTo, t, time, pitch, lift, pitchFrom; public bool swing;
        }
        Bone hips, spine, chest, neck, head;
        Arm[] arms; Foot[] feet;
        float floorToHip, hipNow, breath, sway, landed, gait, lean, idle;
        int lastFoot;
        Vector3 before; float yawBefore, yawRate, yawVel;
        bool ready;

        public static Locomotion Attach(GameObject go, Func<string, Transform> bone, bool external = false)
        {
            var l = go.AddComponent<Locomotion>();
            l.External = external;
            l.Bind(bone);
            return l;
        }

        void Bind(Func<string, Transform> find)
        {
            var inv = Quaternion.Inverse(transform.rotation);
            Bone B(string n)
            {
                var t = find(n);
                return t ? new Bone { t = t, rot = inv * t.rotation, pos = inv * (t.position - transform.position) } : null;
            }
            hips = B("hips"); spine = B("spine"); chest = B("chest"); neck = B("neck"); head = B("head");
            arms = new Arm[2]; feet = new Foot[2];
            // the rig may call either side "L": what counts is the side it is on
            bool swap = B("uarmR").pos.x < 0;
            for (int i = 0; i < 2; i++)
            {
                string n = (i == 0) != swap ? "R" : "L";
                float s = i == 0 ? 1 : -1;
                var a = new Arm { up = B("uarm" + n), low = B("farm" + n), hand = B("hand" + n), fing = B("fing" + n), tip = B("tip" + n), thumb = B("thumb" + n), s = s };
                a.a = (a.low.pos - a.up.pos).magnitude; a.b = (a.hand.pos - a.low.pos).magnitude;
                a.dir = (a.hand.pos - a.up.pos).normalized;
                a.hinge = Ortho(Vector3.right, a.dir); a.palm = Ortho(new Vector3(-s, 0, 0), a.dir);
                a.fingers = a.dir; a.palmTo = a.palm; arms[i] = a;
                var f = new Foot { thigh = B("thigh" + n), shin = B("shin" + n), foot = B("foot" + n), s = s };
                f.a = (f.shin.pos - f.thigh.pos).magnitude; f.b = (f.foot.pos - f.shin.pos).magnitude;
                f.ball = new Vector3(0, -f.foot.pos.y, .085f); feet[i] = f;
            }
            floorToHip = hipNow = hips.pos.y;
            breath = (GetInstanceID() & 255) * .1f;
            ready = true;
            Warp(transform.position, transform.eulerAngles.y);
        }

        /// <summary>Puts the person somewhere at once, standing still.</summary>
        public void Warp(Vector3 place, float yaw)
        {
            transform.SetPositionAndRotation(place, Quaternion.Euler(0, yaw, 0));
            Velocity = Vector3.zero; yawVel = yawRate = 0; before = place; yawBefore = headYaw = yaw; headPitch = 0; Arrived = true; StuckTime = 0; walking = false; NoPath = false;
            if (!ready) return;
            foreach (var f in feet) { f.swing = false; f.at = Rest(f, place, yaw); f.yaw = yaw + f.s * 6; f.pitch = f.lift = 0; }
        }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() => All.Remove(this);

        // ---------- orders ----------
        NavMeshPath path; readonly Vector3[] corners = new Vector3[64]; int count, corner;
        bool walking; Vector3 goal, side; Vector3? faceTo; float best, detour;

        /// <summary>Walks there; then turns to face, if given (a direction).</summary>
        public void Goto(Vector3 point, Vector3? face = null)
        {
            goal = OnMesh(point, transform.position); faceTo = Flat(face); walking = true; Arrived = false; NoPath = false; StuckTime = 0; detour = 0;
            Repath();
        }

        /// <summary>Slows to a stand where they are.</summary>
        public void Stop() { walking = false; faceTo = null; }

        /// <summary>Turns on the spot to a direction.</summary>
        public void Face(Vector3 direction) { walking = false; faceTo = Flat(direction); Arrived = false; }

        static Vector3? Flat(Vector3? v)
        {
            if (v == null) return null;
            var d = v.Value; d.y = 0;
            return d.sqrMagnitude < 1e-6f ? (Vector3?)null : d.normalized;
        }

        static Vector3 OnMesh(Vector3 p, Vector3 other) => NavMesh.SamplePosition(p, out var hit, 1f, NavMesh.AllAreas) ? hit.position : other;

        void Repath()
        {
            if (path == null) path = new NavMeshPath();
            count = corner = 0; best = float.MaxValue;
            NoPath = !NavMesh.CalculatePath(OnMesh(transform.position, transform.position), goal, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete;
            count = path.GetCornersNonAlloc(corners);
            corner = count > 1 ? 1 : 0;
        }

        /// <summary>For the player: say where the root is now. Feet and arms follow.</summary>
        public void Drive(Vector3 place, float yaw) => transform.SetPositionAndRotation(place, Quaternion.Euler(0, yaw, 0));

        void Update()
        {
            float dt = Time.deltaTime;
            if (!ready || dt <= 0) return;
            if (!External) Move(dt);
            var p = transform.position; float y = transform.eulerAngles.y;
            if (External && Dist(p, before) > .8f) Warp(p, y);          // put somewhere else
            if (External) Velocity = Vector3.Lerp(Velocity, Vector3.ClampMagnitude((p - before) / dt, 6), 1 - Mathf.Exp(-14 * dt));
            yawRate = Mathf.Lerp(yawRate, Mathf.DeltaAngle(yawBefore, y) / dt, 1 - Mathf.Exp(-14 * dt));
            before = p; yawBefore = y;
            Steps(dt);
        }

        void Move(float dt)
        {
            var p = transform.position; float yaw = transform.eulerAngles.y;
            Vector3 want = Vector3.zero; float left = 0;
            if (walking && count > 0)
            {
                while (corner < count - 1 && Dist(p, corners[corner]) < .12f) corner++;
                left = Dist(p, corners[corner]);
                for (int i = corner; i < count - 1; i++) left += Dist(corners[i], corners[i + 1]);
                if (corner == count - 1 && left < .035f && Speed < .25f) walking = false;
                else
                {
                    want = corners[corner] - p; want.y = 0; want.Normalize();
                    if (left < best - .12f) { best = left; StuckTime = 0; } else StuckTime += dt;
                    if (StuckTime > 3) { Repath(); best = left + 1; StuckTime = 0; detour = 1.4f; side = Vector3.Cross(Vector3.up, want) * (UnityEngine.Random.value < .5f ? -1 : 1); }
                    if (detour > 0) { detour -= dt; want = (want * .25f + side).normalized; if (detour <= 0) Repath(); }
                    want = Steer(p, want, Mathf.Min(maxSpeed, 1.2f), left);
                }
            }

            // turn first, then walk
            float? to = want.sqrMagnitude > .01f ? Mathf.Atan2(want.x, want.z) * Mathf.Rad2Deg : faceTo != null && !walking ? Mathf.Atan2(faceTo.Value.x, faceTo.Value.z) * Mathf.Rad2Deg : (float?)null;
            float off = to == null ? 0 : Mathf.DeltaAngle(yaw, to.Value);
            if (to != null && left < .18f && walking && faceTo != null) off = Mathf.DeltaAngle(yaw, Mathf.Atan2(faceTo.Value.x, faceTo.Value.z) * Mathf.Rad2Deg);   // last little step: no need to turn to it
            float turn = Mathf.Clamp(off * 4.5f, -turnSpeed, turnSpeed);
            yawVel = Mathf.MoveTowards(yawVel, turn, 620 * dt);
            if (Mathf.Abs(off) < .3f && Mathf.Abs(yawVel) < 8) yawVel = 0;
            yaw += yawVel * dt;

            float speed = want.sqrMagnitude < .01f ? 0 : Mathf.Min(maxSpeed, Mathf.Sqrt(2 * acceleration * .8f * Mathf.Max(0, left - .01f)) + .04f);
            if (left > .18f) speed *= Mathf.Clamp01((70 - Mathf.Abs(off)) / 40);
            Velocity = Vector3.MoveTowards(Velocity, want * speed, acceleration * (speed < Speed ? 1.6f : 1) * dt);
            if (Speed < .004f && want == Vector3.zero) Velocity = Vector3.zero;
            var next = Free(p, Velocity * dt);
            if (Dist(next, p) < Speed * dt * .5f) Velocity *= Mathf.Exp(-8 * dt);
            transform.SetPositionAndRotation(next, Quaternion.Euler(0, yaw, 0));
            if (!walking && !Arrived && Speed < .02f && (faceTo == null || Mathf.Abs(off) < 3)) { Arrived = true; StuckTime = 0; }
        }

        static float Dist(Vector3 a, Vector3 b) { a.y = b.y = 0; return (a - b).magnitude; }

        static readonly float[] Fan = { 0, 18, -18, 36, -36, 58, -58, 85, -85, 115, -115 };

        /// <summary>The heading nearest to the wish that keeps clear of people and edges for the next moments.</summary>
        Vector3 Steer(Vector3 p, Vector3 wish, float v, float left)
        {
            Vector3 pick = Vector3.zero; float low = float.MaxValue;
            foreach (float a in Fan)
            {
                var d = Quaternion.Euler(0, a, 0) * wish;
                float cost = Mathf.Abs(a) * .011f + (a < 0 ? .03f : 0) + (Speed > .1f ? Vector3.Angle(d, Velocity) * .003f : 0);   // both keep right, so two people do not dance
                float ahead = Mathf.Min(.5f, left);
                if (a != 0 && NavMesh.Raycast(p, p + d * ahead, out var hit, NavMesh.AllAreas)) cost += 1.5f * (1 - hit.distance / ahead);
                foreach (var o in All)
                {
                    if (o == this || o == null) continue;
                    var r = o.transform.position - p; r.y = 0;
                    float gap = r.magnitude; if (gap > 2.6f) continue;
                    var rel = d * v - o.Velocity; rel.y = 0;
                    float horizon = Mathf.Min(1.9f, left / v + .1f), t = Mathf.Clamp(Vector3.Dot(r, rel) / Mathf.Max(rel.sqrMagnitude, .01f), 0, horizon);
                    float close = (r - rel * t).magnitude;
                    if (close < Personal + .12f) cost += (Personal + .12f - close) * 5 * (1.3f - t / 2.2f);
                }
                if (cost < low) { low = cost; pick = d; }
            }
            return low > 3.2f ? Vector3.zero : pick;      // boxed in: wait
        }

        /// <summary>The step cut short by the mesh edge and by other people's space.</summary>
        Vector3 Free(Vector3 p, Vector3 step)
        {
            var n = p + step;
            foreach (var o in All)
            {
                if (o == this || o == null) continue;
                var q = o.transform.position; q.y = p.y;
                float was = Dist(p, q), now = Dist(n, q);
                if (now >= Personal || now >= was) continue;
                var away = n - q; away.y = 0; if (away.sqrMagnitude < 1e-6f) return p;
                n = q + away.normalized * Mathf.Min(Personal, was);
            }
            if (Dist(n, p) < 1e-5f) return p;
            foreach (var o in All) if (o != this && o != null) { float now = Dist(n, o.transform.position); if (now < Personal - .002f && now < Dist(p, o.transform.position) - 1e-4f) return p; }
            if (NavMesh.Raycast(p, n, out var hit, NavMesh.AllAreas))
            {
                var along = n - p; along -= hit.normal * Vector3.Dot(along, hit.normal); along.y = 0;
                n = p + along;
                if (NavMesh.Raycast(p, n, out hit, NavMesh.AllAreas)) return p;
                foreach (var o in All) if (o != this && o != null && Dist(n, o.transform.position) < Mathf.Min(Personal, Dist(p, o.transform.position)) - 1e-4f) return p;
            }
            if (NavMesh.SamplePosition(n, out var floor, .3f, NavMesh.AllAreas)) n.y = floor.position.y;
            return n;
        }

        // ---------- feet ----------
        static Vector3 Rest(Foot f, Vector3 root, float yaw) => root + Quaternion.Euler(0, yaw, 0) * new Vector3(f.foot.pos.x, 0, f.foot.pos.z + f.ball.z);

        void Steps(float dt)
        {
            float v = Speed, yaw = transform.eulerAngles.y; var p = transform.position; bool move = v > .12f;
            var dir = move ? Velocity / v : transform.forward;
            float L = Mathf.Clamp(.27f + .27f * v, .25f, 1.1f);
            gait = Mathf.MoveTowards(gait, move ? Mathf.Clamp01(v / .9f) : 0, dt * 3);
            landed += v * dt;
            foreach (var f in feet)
            {
                if (!f.swing) { f.at.y = p.y; continue; }
                f.t += dt / f.time;
                float rest = (1 - Mathf.Min(1, f.t)) * f.time;
                if (f.t < .9f)
                {
                    f.to = Rest(f, p + Velocity * rest, yaw + yawRate * rest * .6f) + (move ? dir * (.5f * L) : Vector3.zero);
                    f.yawTo = yaw + yawRate * rest * .6f + f.s * 6;
                }
                float t = Mathf.Clamp01(f.t), e = t * t * (3 - 2 * t);
                f.at = Vector3.Lerp(f.from, f.to, e); f.yaw = Mathf.LerpAngle(f.yawFrom, f.yawTo, e);
                float size = Mathf.Clamp01(Dist(f.from, f.to) / .5f);
                f.lift = Mathf.Sin(Mathf.PI * Mathf.Pow(t, .85f)) * Mathf.Lerp(.025f, .05f, size);
                f.pitch = Mathf.Lerp(f.pitchFrom, 0, Smooth(0, .55f, t)) + size * (18 * Bump(t, .22f, .2f) - 15 * Bump(t, .84f, .14f));
                if (f.t >= 1) { f.swing = false; f.at = f.to; f.at.y = p.y; f.pitch = f.lift = 0; landed = 0; lastFoot = f == feet[0] ? 0 : 1; if (size > .2f) Stepped?.Invoke(f.at); }
            }
            foreach (var f in feet)
            {
                if (f.swing) continue;
                var other = feet[f == feet[0] ? 1 : 0];
                float behind = Vector3.Dot(p + transform.forward * f.ball.z - f.at, dir);
                f.pitch = move ? Smooth(.10f, .46f, behind) * 42 : Mathf.MoveTowards(f.pitch, 0, 140 * dt);
                bool go;
                if (move) go = (!other.swing && (landed > .1f * L || behind > .55f * L) && (f != feet[lastFoot] || Vector3.Dot(f.at - other.at, dir) < -.05f)) || (behind > .62f && v > 1.8f);
                else go = !other.swing && (Dist(f.at, Rest(f, p, yaw)) > .05f || Mathf.Abs(Mathf.DeltaAngle(f.yaw, yaw + f.s * 6)) > (Mathf.Abs(yawRate) > 12 ? 24 : 12));
                if (!go) continue;
                f.swing = true; f.t = 0; f.from = f.at; f.yawFrom = f.yaw; f.pitchFrom = f.pitch; f.time = move ? Mathf.Clamp(.86f * L / v, .2f, .46f) : .34f;
            }
        }

        /// <summary>Foot 0 = right, 1 = left. True while it carries weight: then FootPoint must not move.</summary>
        public bool Planted(int foot) => !feet[foot].swing;
        /// <summary>The ball of the foot, measured on the posed bone.</summary>
        public Vector3 FootPoint(int foot) { var f = feet[foot]; return f.foot.t.position + f.foot.t.rotation * Quaternion.Inverse(f.foot.rot) * f.ball; }
        public Transform Head => head.t;

        // ---------- head and hands ----------
        Vector3? look; float headYaw, headPitch, headYawV, headPitchV;

        /// <summary>Head turns to a point; null = straight ahead.</summary>
        public void LookAt(Vector3? point) => look = point;
        /// <summary>For the player: the head simply has this direction.</summary>
        public void HeadTo(float yaw, float pitch) { headYaw = yaw; headPitch = pitch; }

        /// <summary>
        /// Hand goes to a world place. grip = the point between thumb and finger tips, fingers = where the fingers point, palm = where the palm looks.
        /// Call it every frame with a moving target for a path; the hand eases in and out in about `ease` seconds. curl 0..1 closes the fingers.
        /// </summary>
        public void Reach(Side side, Vector3 grip, Vector3 fingers, Vector3 palm, float curl = .5f, float ease = .45f)
        {
            var a = arms[(int)side]; if (a.weight <= 0) a.now = Quaternion.Inverse(transform.rotation) * (grip - transform.position); a.grip = grip; a.fingers = fingers.normalized; a.palmTo = Ortho(palm, a.fingers); a.want = 1; a.curlWant = curl; a.speed = 1 / Mathf.Max(.05f, ease);
        }
        public void Release(Side side, float ease = .5f) { var a = arms[(int)side]; a.want = 0; a.curlWant = .25f; a.speed = 1 / Mathf.Max(.05f, ease); }
        /// <summary>0..1, how far the hand has gone over to the Reach target.</summary>
        public float ReachWeight(Side side) => arms[(int)side].weight;
        /// <summary>Where the hand holds things now (after the pose of this frame).</summary>
        public Vector3 GripPoint(Side side) { var a = arms[(int)side]; Axes(a, out var f, out var p); return a.hand.t.position + f * GripOut + p * GripIn; }
        /// <summary>Hand directions now: where the fingers point and where the palm looks.</summary>
        public void HandAxes(Side side, out Vector3 fingers, out Vector3 palm) => Axes(arms[(int)side], out fingers, out palm);
        /// <summary>Can the hand get there from a standing place? (point relative to the floor place and its look direction)</summary>
        public float ArmLength => arms[0].a + arms[0].b + GripOut;

        const float GripOut = .125f, GripIn = .032f;
        static void Axes(Arm a, out Vector3 f, out Vector3 p) { var q = a.hand.t.rotation * Quaternion.Inverse(a.hand.rot); f = q * a.dir; p = q * a.palm; }

        // ---------- pose ----------
        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (!ready || dt <= 0) return;
            var root = transform.rotation; var p = transform.position; float yaw = transform.eulerAngles.y;
            breath += dt * 1.5f; idle += dt;

            // -1..1: how far the right foot is in front of the left one
            var fwd = transform.forward;
            float stride = Mathf.Clamp(Vector3.Dot(feet[0].at - feet[1].at, fwd) / .6f, -1.1f, 1.1f);
            float load = feet[0].swing ? -1 : feet[1].swing ? 1 : 0;       // which leg carries
            sway = Mathf.Lerp(sway, load, 1 - Mathf.Exp(-7 * dt));
            float slow = 1 - gait, drift = Mathf.Sin(idle * .55f + breath * .1f);
            var local = Quaternion.Inverse(root) * Velocity;
            lean = Mathf.Lerp(lean, Mathf.Clamp(local.z * 1.6f, -3, 7), 1 - Mathf.Exp(-5 * dt));

            // reaching out moves the whole upper body a little
            Vector3 bend = Vector3.zero;
            foreach (var a in arms)
            {
                a.weight = Mathf.MoveTowards(a.weight, a.want, a.speed * dt); a.curl = Mathf.MoveTowards(a.curl, a.curlWant, 3 * dt);
                if (a.weight <= 0) continue;
                a.now = Vector3.MoveTowards(a.now, Quaternion.Inverse(root) * (a.grip - p), 3 * dt); var r = a.now; float far = new Vector2(r.x - a.up.pos.x, r.z).magnitude; float w = Ease(a.weight);
                bend.x += w * Mathf.Clamp((far - .42f) * 75, 0, 16) + w * Smooth(.3f, .5f, far) * Mathf.Clamp((1.2f - r.y) * 105, 0, 46); bend.y += w * a.s * -Mathf.Clamp((far - .35f) * 50, 0, 14);
            }

            float hipYaw = stride * -7 * Mathf.Clamp01(gait + .3f), hipRoll = sway * 2.2f * gait + drift * .7f * slow;
            var qHips = Quaternion.Euler(lean * .35f + bend.x * .35f, hipYaw, -hipRoll);
            float y = floorToHip - .012f;
            var hipAt = p + root * (new Vector3(hips.pos.x + sway * .018f * gait + drift * .012f * slow, 0, hips.pos.z + lean * .002f - bend.x * .0035f));
            // the hips drop as low as the spread legs need, never jump
            foreach (var f in feet)
            {
                var ank = Ankle(f); var joint = hipAt + root * qHips * (f.thigh.pos - hips.pos); joint.y = 0; var h = ank; h.y = 0;
                float reach = (f.a + f.b) * .9985f, flat = Mathf.Min((joint - h).magnitude, reach * .9f);
                float top = ank.y - p.y + Mathf.Sqrt(reach * reach - flat * flat) - (f.thigh.pos.y - hips.pos.y);
                if (f.swing) top += .05f;
                y = Mathf.Min(y, top);
            }
            hipNow = y < hipNow ? Mathf.Lerp(hipNow, y, 1 - Mathf.Exp(-45 * dt)) : Mathf.Lerp(hipNow, y, 1 - Mathf.Exp(-16 * dt));
            hips.t.position = hipAt + Vector3.up * hipNow;
            Turn(hips, root, qHips);
            float air = Mathf.Sin(breath);
            var qSpine = Quaternion.Euler(lean * .7f + bend.x * .7f + air * .3f, hipYaw * .2f + bend.y * .5f, hipRoll * .2f);
            var qChest = Quaternion.Euler(lean * .8f + bend.x - air * .8f, stride * 6.5f * gait + bend.y, hipRoll * .5f);
            Turn(spine, root, qSpine); Turn(chest, root, qChest);

            // head: eased in world space, so turning the body does not whip it round
            float hy = yaw, hx = 3;
            if (look != null)
            {
                var d = look.Value - head.t.position; var l = Quaternion.Inverse(root) * d; float flat = new Vector2(l.x, l.z).magnitude;
                if (flat > .05f) { hy = yaw + Mathf.Clamp(Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg, -62, 62); hx = Mathf.Clamp(-Mathf.Atan2(l.y - .07f, flat) * Mathf.Rad2Deg, -32, 38); }
            }
            if (!External)
            {
                headYaw = Mathf.SmoothDampAngle(headYaw, hy, ref headYawV, .22f, 190, dt); headPitch = Mathf.SmoothDampAngle(headPitch, hx, ref headPitchV, .22f, 120, dt);
                headYaw = yaw + Mathf.Clamp(Mathf.DeltaAngle(yaw, headYaw), -70, 70);
            }
            float turnHead = Mathf.DeltaAngle(yaw, headYaw);
            Turn(neck, root, Quaternion.Slerp(qChest, Quaternion.Euler(headPitch * .5f, turnHead * .5f, 0), .6f));
            Turn(head, root, Quaternion.Euler(headPitch, turnHead, -turnHead * .05f));

            foreach (var a in arms) PoseArm(a, root, qChest, stride, air);
            foreach (var f in feet) PoseLeg(f, root);
        }

        static void Turn(Bone b, Quaternion root, Quaternion delta) => b.t.rotation = root * delta * b.rot;

        Vector3 Ankle(Foot f)
        {
            var at = f.at + Vector3.up * f.lift;
            return at - Quaternion.Euler(0, f.yaw, 0) * Quaternion.Euler(f.pitch, 0, 0) * f.ball;
        }

        void PoseLeg(Foot f, Quaternion root)
        {
            var ank = Ankle(f); var hip = f.thigh.t.position; var footRot = Quaternion.Euler(0, f.yaw, 0) * Quaternion.Euler(f.pitch, 0, 0);
            var knee = Quaternion.Slerp(root, Quaternion.Euler(0, f.yaw, 0), .5f) * Vector3.forward;
            Solve(hip, ank, f.a, f.b, knee, out var u, out var l);
            var hinge = -Vector3.Cross(l + u, knee).normalized;
            var rest = Quaternion.Inverse(Quaternion.LookRotation((f.shin.pos - f.thigh.pos).normalized, Vector3.right));
            var rest2 = Quaternion.Inverse(Quaternion.LookRotation((f.foot.pos - f.shin.pos).normalized, Vector3.right));
            f.thigh.t.rotation = Quaternion.LookRotation(u, hinge) * rest * f.thigh.rot;
            f.shin.t.rotation = Quaternion.LookRotation(l, hinge) * rest2 * f.shin.rot;
            f.foot.t.rotation = footRot * f.foot.rot;
        }

        void PoseArm(Arm a, Quaternion root, Quaternion qChest, float stride, float air)
        {
            // hanging, with a swing against the leg on the same side
            float swing = -a.s * stride * 20 * gait + 3 - lean * .5f, flex = 12 + 10 * gait * Mathf.Clamp01(.5f - a.s * stride * .6f) + air * .5f;
            var body = root * Quaternion.Slerp(Quaternion.identity, qChest, .6f);
            var uq = Quaternion.Euler(-swing, 0, a.s * 7.5f); var lq = Quaternion.Euler(-swing - flex, -a.s * 10, a.s * 5);
            Vector3 u = body * (uq * Vector3.down), l = body * (lq * Vector3.down), hinge = body * Vector3.right;
            Vector3 f = l, palm = Ortho(body * new Vector3(-a.s, 0, .25f), l); float curl = .25f;
            if (a.weight > 0)
            {
                float w = Ease(a.weight); var at = a.up.t.position;
                var wristHang = at + u * a.a + l * a.b; var wristTo = transform.position + root * a.now - a.fingers * GripOut - a.palmTo * GripIn;
                // the hand swings out round the body, not through it
                var wrist = Vector3.Lerp(wristHang, wristTo, w) + root * new Vector3(a.s * .06f, 0, .07f) * (4 * w * (1 - w));
                var pole = root * new Vector3(a.s * .55f, -1, Mathf.Lerp(-.35f, 1.1f, Smooth(-.25f, .12f, wrist.y - at.y)));   // elbows come forward when the hand is high
                Solve(at, wrist, a.a, a.b, pole, out var iu, out var il);
                var ih = Vector3.Cross((wrist - at).normalized, pole).normalized;
                u = iu; l = il; hinge = Vector3.Slerp(hinge, ih, Mathf.Clamp01(w * 1.5f)).normalized;
                var hq = Quaternion.Slerp(Quaternion.LookRotation(f, palm), Quaternion.LookRotation(a.fingers, a.palmTo), w); f = hq * Vector3.forward; palm = hq * Vector3.up; curl = Mathf.Lerp(.25f, a.curl, w);
            }
            var rest = Quaternion.Inverse(Quaternion.LookRotation(a.dir, a.hinge));
            a.up.t.rotation = Quaternion.LookRotation(u, hinge) * rest * a.up.rot;
            var fore = Quaternion.LookRotation(l, hinge) * rest;
            float twist = Vector3.SignedAngle(Ortho(fore * a.palm, l), Ortho(palm, l), l);
            a.low.t.rotation = Quaternion.AngleAxis(twist * .5f, l) * fore * a.low.rot;
            var hand = Quaternion.LookRotation(f, palm) * Quaternion.Inverse(Quaternion.LookRotation(a.dir, a.palm));
            a.hand.t.rotation = hand * a.hand.rot;
            var axis = Vector3.Cross(f, palm);
            if (a.fing != null) a.fing.t.rotation = Quaternion.AngleAxis(curl * 62, axis) * hand * a.fing.rot;
            if (a.tip != null) a.tip.t.rotation = Quaternion.AngleAxis(curl * 120, axis) * hand * a.tip.rot;
            if (a.thumb != null) a.thumb.t.rotation = Quaternion.AngleAxis(curl * 24, axis) * hand * a.thumb.rot;
        }

        // ---------- maths ----------
        /// <summary>Two-bone IK: directions of both bones from `from` to `to`, bent towards pole.</summary>
        static void Solve(Vector3 from, Vector3 to, float a, float b, Vector3 pole, out Vector3 u, out Vector3 l)
        {
            var d = to - from; float len = Mathf.Clamp(d.magnitude, Mathf.Abs(a - b) + .02f, a + b - .0005f); var n = d.sqrMagnitude > 1e-8f ? d.normalized : Vector3.down;
            var side = Ortho(pole, n); float c = Mathf.Clamp((a * a + len * len - b * b) / (2 * a * len), -1, 1);
            u = n * c + side * Mathf.Sqrt(1 - c * c); l = (n * len - u * a).normalized;
        }
        static Vector3 Ortho(Vector3 v, Vector3 n)
        {
            var o = v - n * Vector3.Dot(v, n);
            if (o.sqrMagnitude < 1e-6f) { o = Vector3.Cross(n, Mathf.Abs(n.y) < .9f ? Vector3.up : Vector3.right); }
            return o.normalized;
        }
        static float Smooth(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }
        static float Ease(float x) => x * x * x * (x * (x * 6 - 15) + 10);
        static float Bump(float x, float at, float w) { x = (x - at) / w; return Mathf.Exp(-x * x); }
    }
}
