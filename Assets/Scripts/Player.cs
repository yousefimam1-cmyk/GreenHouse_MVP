using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace UnityRoom
{
    /// <summary>First person: walk, take a pair, place it, take it back, try it on. The robot uses the public methods.</summary>
    [DefaultExecutionOrder(60)]
    public class Player : MonoBehaviour
    {
        public static Player Me { get; private set; }

        public const float Radius = .25f;
        /// <summary>Height and distance in front of the root of the eyes, taken from the face of the body.</summary>
        public static float Eye { get; private set; } = 1.6f;
        float ahead = .09f;
        public Camera View { get; private set; }
        public Locomotion Walk { get; private set; }
        public Transform Face { get; private set; }
        /// <summary>Pairs in the hand; the last one is the one you see.</summary>
        public readonly List<Pair> Carried = new List<Pair>();
        public Pair Top => Carried.Count > 0 ? Carried[Carried.Count - 1] : null;
        public bool Trying { get; private set; }
        /// <summary>0..1 on the way to the face; 1 = on.</summary>
        public float Worn { get; private set; }
        public bool Busy => busy;

        /// <summary>True: keys and mouse are ignored, Push and Turn are used (robot).</summary>
        public bool Auto;
        /// <summary>World direction to walk to, length 0..1, and running or not.</summary>
        public Vector3 Push; public bool Fast;
        public void Turn(float yaw, float pitch) { this.yaw = yaw; this.pitch = pitch; }

        CharacterController hull;
        float yaw, pitch, fall, fov = 62, bob;
        Vector3 speed, lag;
        bool busy, worn;
        Pose path; bool onPath; Coroutine job;
        GameObject ghost; int ghostDesign = -1; Material ghostLook;

        public static Player Create(Transform at)
        {
            // body, hull and player are one object; only the camera is apart
            var body = Body.Create(Body.Kind.Man, 100);
            body.gameObject.name = "Player";
            body.transform.SetPositionAndRotation(at.position, Quaternion.Euler(0, at.eulerAngles.y, 0));
            Physics.SyncTransforms();
            var p = body.gameObject.AddComponent<Player>();
            p.Dress(body);
            return p;
        }

        void Awake()
        {
            Me = this; yaw = transform.eulerAngles.y;
            hull = gameObject.AddComponent<CharacterController>();
            hull.radius = Radius; hull.height = 1.75f; hull.center = new Vector3(0, .895f, 0); hull.stepOffset = .2f; hull.skinWidth = .02f; hull.minMoveDistance = 0; hull.slopeLimit = 45;

            View = Camera.main;
            if (!View)
            {
                View = new GameObject("View").AddComponent<Camera>(); View.tag = "MainCamera";
                View.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            }
            if (!FindAnyObjectByType<AudioListener>()) View.gameObject.AddComponent<AudioListener>();
            View.nearClipPlane = .04f; View.farClipPlane = 120; View.fieldOfView = fov;
        }

        /// <summary>Own body: only mirrors see it, the view sees just the arms.</summary>
        void Dress(Body body)
        {
            Walk = Locomotion.Attach(gameObject, body.Bone, true);
            Walk.Stepped += p => Sound.Play(Sound.Id.Step, p);
            Face = Wear.Face(body);
            var eyes = transform.InverseTransformPoint(Face.position); Eye = eyes.y - .016f; ahead = eyes.z - .012f;      // standing bones sit a little lower than at rest
            int layer = Mirror.BodyLayer;
            Arms(body);
            foreach (var t in body.GetComponentsInChildren<Transform>(true)) if (t.name != "arms" && layer >= 0) t.gameObject.layer = layer;
            if (layer >= 0) View.cullingMask &= ~(1 << layer);
            else foreach (var r in body.GetComponentsInChildren<Renderer>(true)) if (r.name != "arms") r.enabled = false;
        }

        void Start() { if (!Auto) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; } }
        void OnDestroy() { if (Me == this) Me = null; }

        /// <summary>A second skin with only the forearms and hands, for the own view.</summary>
        static void Arms(Body body)
        {
            SkinnedMeshRenderer full = null;
            foreach (var r in body.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (r.sharedMesh && (!full || r.sharedMesh.vertexCount > full.sharedMesh.vertexCount)) full = r;
            if (!full || !full.sharedMesh.isReadable) return;
            var set = new HashSet<Transform>();
            foreach (var s in new[] { "R", "L" }) foreach (var b in new[] { "farm", "hand", "fing", "tip", "thumb" }) { var t = body.Bone(b + s); if (t) set.Add(t); }
            var bones = full.bones; var ok = new bool[bones.Length]; for (int i = 0; i < bones.Length; i++) ok[i] = set.Contains(bones[i]);
            var src = full.sharedMesh; var w = src.boneWeights; var mesh = Instantiate(src); mesh.name = "arms"; bool any = false;
            bool Arm(int v) { var q = w[v]; return (ok[q.boneIndex0] ? q.weight0 : 0) + (ok[q.boneIndex1] ? q.weight1 : 0) + (ok[q.boneIndex2] ? q.weight2 : 0) + (ok[q.boneIndex3] ? q.weight3 : 0) > .5f; }
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var t = src.GetTriangles(s); var keep = new List<int>();
                for (int i = 0; i < t.Length; i += 3) if (Arm(t[i]) && Arm(t[i + 1]) && Arm(t[i + 2])) { keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); }
                mesh.SetTriangles(keep, s, false); any |= keep.Count > 0;
            }
            if (!any) { Destroy(mesh); return; }
            var go = new GameObject("arms"); go.transform.SetParent(body.transform, false); go.transform.SetPositionAndRotation(full.transform.position, full.transform.rotation);
            var a = go.AddComponent<SkinnedMeshRenderer>(); a.sharedMesh = mesh; a.bones = bones; a.rootBone = full.rootBone; a.sharedMaterials = full.sharedMaterials; a.localBounds = new Bounds(Vector3.zero, Vector3.one * 4); a.updateWhenOffscreen = false;
            a.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ---------- walking ----------
        public void Teleport(Vector3 at, float yaw)
        {
            hull.enabled = false; transform.position = at; hull.enabled = true; this.yaw = yaw; pitch = 0; speed = Vector3.zero; fall = 0;
            Walk.Warp(at, yaw); Physics.SyncTransforms();
        }

        /// <summary>Short steps, so that a slow frame cannot jump through a thin thing.</summary>
        void Slide(Vector3 way)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(way.magnitude / .08f));
            for (int i = 0; i < n; i++) hull.Move(way / n);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0 || Menu.IsOpen) return;
            var keys = Keyboard.current; var mouse = Mouse.current;
            bool free = !busy && !Trying, use = false; int change = 0;
            var want = Vector3.zero; bool fast = Fast;
            if (Auto) want = Vector3.ClampMagnitude(new Vector3(Push.x, 0, Push.z), 1);
            else
            {
                if (mouse != null && free)
                {
                    var d = mouse.delta.ReadValue() * (.075f * Menu.MouseSpeed);
                    yaw += d.x; pitch = Mathf.Clamp(pitch - d.y, -80, 80);
                }
                if (keys != null)
                {
                    float x = Key(keys.dKey, keys.rightArrowKey) - Key(keys.aKey, keys.leftArrowKey), z = Key(keys.wKey, keys.upArrowKey) - Key(keys.sKey, keys.downArrowKey);
                    want = Quaternion.Euler(0, yaw, 0) * Vector3.ClampMagnitude(new Vector3(x, 0, z), 1); fast = keys.leftShiftKey.isPressed;
                    use = keys.eKey.wasPressedThisFrame;
                    change = (keys.dKey.wasPressedThisFrame || keys.rightArrowKey.wasPressedThisFrame ? 1 : 0) - (keys.aKey.wasPressedThisFrame || keys.leftArrowKey.wasPressedThisFrame ? 1 : 0);
                }
                if (mouse != null) use |= mouse.leftButton.wasPressedThisFrame;
            }
            if (!free) want = Vector3.zero;
            speed = Vector3.MoveTowards(speed, want * (fast ? 3.4f : 1.9f), (want == Vector3.zero ? 14 : 9) * dt);
            fall = hull.isGrounded ? -1 : Mathf.Max(fall - 9.8f * dt, -12);
            var was = transform.position;
            Slide((speed + Vector3.up * fall) * dt);
            var went = transform.position - was; went.y = 0;
            if (went.magnitude < speed.magnitude * dt * .5f) speed = Vector3.ClampMagnitude(speed, went.magnitude / dt + .3f);
            transform.rotation = Quaternion.Euler(0, yaw, 0);

            if (Trying && worn && !busy)
            {
                Hud.Hint(Strings.T("←  →  other frames     E  take off", "←  →  إطارات أخرى     E  اخلع"));
                if (change != 0) Next(change); else if (use) TakeOff();
            }
            else if (free) Aim(use);
            else Hud.Hint(null);
            if (!free) Ghost(null);

            // body below the view; arms hold what is carried
            Walk.Drive(transform.position, yaw); Walk.HeadTo(yaw, pitch * .8f);
            fov = Mathf.Lerp(fov, Trying ? 25 : 62, 1 - Mathf.Exp(-4 * dt));
            lag = Vector3.Lerp(lag, Quaternion.Inverse(transform.rotation) * speed * -.008f, 1 - Mathf.Exp(-8 * dt));
            if (!onPath && !Trying)
            {
                if (Top) { var p = HandPose(); Walk.Reach(Locomotion.Side.Right, p.position + p.rotation * Wear.Grip(-1), transform.rotation * new Vector3(-.3f, .35f, 1), transform.rotation * new Vector3(-1, .1f, 0), .62f, .35f); }
                else Walk.Release(Locomotion.Side.Right);
            }
        }

        static float Key(UnityEngine.InputSystem.Controls.KeyControl a, UnityEngine.InputSystem.Controls.KeyControl b) => a.isPressed || b.isPressed ? 1 : 0;

        Pose HandPose()
        {
            var q = Quaternion.Euler(pitch * .75f, yaw, 0); var eye = transform.position + Vector3.up * Eye + transform.forward * ahead;
            return new Pose(eye + q * (new Vector3(.15f, -.20f, .46f) + lag), q * Quaternion.Euler(-12, 196, 0));
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            bob = Mathf.Lerp(bob, Mathf.Min(1, speed.magnitude / 2), dt * 6);
            var eye = transform.position + Vector3.up * (Eye + Mathf.Sin(Time.time * 11) * .006f * bob) + transform.forward * ahead;
            if (Trying) eye = Vector3.Lerp(eye, Face.position - Face.forward * .012f, .999f);      // look out of the own eyes
            View.transform.SetPositionAndRotation(eye, Quaternion.Euler(pitch, yaw, 0)); View.fieldOfView = fov;
            for (int i = 0; i < Carried.Count; i++)
            {
                var p = Carried[i]; bool top = i == Carried.Count - 1;
                if (p.gameObject.activeSelf != top) p.gameObject.SetActive(top);
                if (!top) continue;
                if (worn && !busy) p.transform.SetPositionAndRotation(Face.position, Face.rotation);
                else if (onPath) p.transform.SetPositionAndRotation(path.position, path.rotation);
                else { var h = HandPose(); p.transform.SetPositionAndRotation(Vector3.Lerp(p.transform.position, h.position, 1 - Mathf.Exp(-22 * dt)), Quaternion.Slerp(p.transform.rotation, h.rotation, 1 - Mathf.Exp(-16 * dt))); }
            }
        }

        // ---------- what is in front ----------
        /// <summary>The slot in the middle of the view, filled or empty.</summary>
        public ShelfSlot Looked(bool filled)
        {
            ShelfSlot best = null; float low = 7; var cam = transform.position + Vector3.up * Eye + transform.forward * ahead; var dir = Quaternion.Euler(pitch, yaw, 0) * Vector3.forward;
            foreach (var s in Game.Me.Slots)
            {
                var d = s.transform.position - cam; float m = d.magnitude;
                if (m > 1.9f || (s.item != null) != filled || Game.Claimed.Contains(s) || Vector3.Dot(d, s.transform.forward) > .2f) continue;
                float a = Vector3.Angle(dir, d);
                if (a < low) { low = a; best = s; }
            }
            return best;
        }

        bool Near(Spot.Kind k, float far, float angle)
        {
            var s = Game.Me.Spot(k); var d = s.position - transform.position; d.y = 0;
            return d.magnitude < far && Mathf.Abs(Mathf.DeltaAngle(yaw, s.eulerAngles.y)) < angle;
        }

        void Aim(bool use)
        {
            var game = Game.Me; int room = game.Shop.CarryCapacity - Carried.Count;
            if (Near(Spot.Kind.Mirror, .9f, 50) && Top)
            {
                Ghost(null);
                if (game.MirrorUser != null) { Hud.Hint(Strings.T("The mirror is in use", "المرآة مشغولة")); return; }
                Hud.Hint(Strings.T("E  try it on", "E  جرّبها")); if (use) TryOn(); return;
            }
            if (game.Paying && (Near(Spot.Kind.Till, 1.5f, 180) || Near(Spot.Kind.TillStaff, 1f, 180))) { Ghost(null); Hud.Hint(Strings.T("E  take the payment", "E  استلم الدفع")); if (use) game.Served = true; return; }
            if (Near(Spot.Kind.StockBox, .9f, 60))
            {
                Ghost(null);
                if (room > 0) { Hud.Hint(Strings.T("E  take a new pair", "E  خذ نظارة جديدة")); if (use) TakeStock(); }
                else Hud.Hint(Strings.T("Your hands are full", "يداك ممتلئتان"));
                return;
            }
            var empty = Top ? Looked(false) : null;
            if (empty) { Ghost(empty); Hud.Hint(Strings.T("E  place", "E  ضعها")); if (use) Place(empty); return; }
            Ghost(null);
            var full = room > 0 ? Looked(true) : null;
            if (full) { Hud.Hint(Strings.T("E  take", "E  خذها")); if (use) Take(full); return; }
            Hud.Hint(Top && Carried.Count > 1 ? Strings.T("In hand: ", "في اليد: ") + Carried.Count : null);
        }

        void Ghost(ShelfSlot s)
        {
            if (!s) { if (ghost && ghost.activeSelf) ghost.SetActive(false); return; }
            if (!ghost || ghostDesign != Top.design)
            {
                if (ghost) Destroy(ghost);
                ghost = Glasses.Build(ghostDesign = Top.design); ghost.name = "ghost";
                if (!ghostLook) foreach (var r in ghost.GetComponentsInChildren<MeshRenderer>(true)) foreach (var m in r.sharedMaterials) if (m && m.renderQueue >= 2450) ghostLook = m;
                foreach (var r in ghost.GetComponentsInChildren<MeshRenderer>(true))
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (ghostLook) r.sharedMaterials = Enumerable.Repeat(ghostLook, r.sharedMaterials.Length).ToArray();
                }
            }
            ghost.SetActive(true); ghost.transform.SetPositionAndRotation(s.transform.position + Vector3.up * (.006f + .004f * Mathf.Sin(Time.time * 4)), s.transform.rotation);
        }

        // ---------- actions ----------
        void Run(IEnumerator e) { if (job != null) StopCoroutine(job); busy = true; job = StartCoroutine(Then(e)); }
        IEnumerator Then(IEnumerator e) { yield return e; busy = false; job = null; }

        public bool TakeStock()
        {
            if (busy || Carried.Count >= Game.Me.Shop.CarryCapacity) return false;
            var p = Game.Me.NewPair(); var s = Game.Me.Spot(Spot.Kind.StockBox);
            p.transform.SetPositionAndRotation(s.TransformPoint(new Vector3(0, .32f, .7f)), s.rotation * Quaternion.Euler(0, 180, 0));
            Add(p); return true;
        }

        public bool Take(ShelfSlot s)
        {
            if (busy || !s || !s.item || Game.Claimed.Contains(s) || Carried.Count >= Game.Me.Shop.CarryCapacity) return false;
            var p = s.item.GetComponent<Pair>(); s.item = null; s.design = -1; p.transform.SetParent(null, true); Add(p); return true;
        }

        void Add(Pair p) { Carried.Add(p); Sound.Play(Sound.Id.Pick, p.transform.position); }

        public bool Place(ShelfSlot s)
        {
            if (busy || !Top || !s || s.item || Game.Claimed.Contains(s)) return false;
            Game.Claimed.Add(s); Run(Placing(s, Top)); return true;
        }

        IEnumerator Placing(ShelfSlot s, Pair p)
        {
            var from = new Pose(p.transform.position, p.transform.rotation); var mid = s.transform.position + s.transform.forward * .14f + Vector3.up * .05f; float time = Game.Me.Shop.PlaceSeconds;
            onPath = true;
            for (float t = 0; t < 1; t += Time.deltaTime / time)
            {
                float e = Mathf.SmoothStep(0, 1, t), u = 1 - e;
                path = new Pose(from.position * (u * u) + mid * (2 * u * e) + s.transform.position * (e * e), Quaternion.Slerp(from.rotation, s.transform.rotation, Mathf.SmoothStep(0, 1, t * 1.4f)));
                Walk.Reach(Locomotion.Side.Right, path.position + path.rotation * Wear.Grip(-1), transform.rotation * new Vector3(-.25f, .1f, 1), -transform.right, .6f, .3f);
                yield return null;
            }
            Carried.Remove(p); Game.Me.Put(p, s); Game.Claimed.Remove(s); onPath = false;
            Sound.Play(Sound.Id.Place, s.transform.position);
        }

        public bool TryOn()
        {
            if (busy || Trying || !Top || !Game.Me.TakeMirror(this)) return false;
            Trying = true; Run(PuttingOn()); return true;
        }

        readonly Pose ready = new Pose(new Vector3(0, -.13f, .36f), Quaternion.Euler(-18, 0, 0));

        IEnumerator PuttingOn()
        {
            var spot = Game.Me.Spot(Spot.Kind.Mirror); var stand = Game.Me.MirrorStand();
            var p = Top.transform; var eye = transform.position; onPath = true; path = new Pose(p.position, p.rotation);
            // step to the mirror and turn to it, with the pair in the hand
            float fromYaw = yaw, fromPitch = pitch; var local = Quaternion.Inverse(View.transform.rotation) * (p.position - View.transform.position); var turn = Quaternion.Inverse(View.transform.rotation) * p.rotation;
            for (float t = 0; t < 1; t += Time.deltaTime / .9f)
            {
                float e = Mathf.SmoothStep(0, 1, t); yaw = Mathf.LerpAngle(fromYaw, spot.eulerAngles.y, e); pitch = Mathf.Lerp(fromPitch, 0, e);
                var d = Vector3.Lerp(eye, stand, e) - transform.position; d.y = 0; Slide(Vector3.ClampMagnitude(d, 2.5f * Time.deltaTime));
                var q = Quaternion.Euler(pitch, yaw, 0); path = new Pose(transform.position + Vector3.up * Eye + q * local, q * turn);
                Walk.Reach(Locomotion.Side.Right, path.position + path.rotation * Wear.Grip(-1), transform.forward, -transform.right, .62f, .3f);
                yield return null;
            }
            yaw = spot.eulerAngles.y; pitch = 0; yield return null;
            // turn the pair round, both hands, arms open
            var from = Wear.InFace(Face, p);
            for (float t = 0; t < 1; t += Time.deltaTime / .9f)
            {
                float e = Mathf.SmoothStep(0, 1, t); Glasses.SetFold(Top.gameObject, .8f * Mathf.Sin(Mathf.PI * e));
                path = new Pose(Face.TransformPoint(Vector3.Lerp(from.position, ready.position, e)), Face.rotation * Quaternion.Slerp(from.rotation, ready.rotation, e));
                if (e > .45f) Wear.Hands(Walk, transform, path);
                yield return null;
            }
            Glasses.SetFold(Top.gameObject, 0);
            yield return Along(0, 1, 1.6f);
            worn = true; onPath = false; Sound.Play(Sound.Id.Try, Face.position);
            Walk.Release(Locomotion.Side.Right, .8f); Walk.Release(Locomotion.Side.Left, .8f);
        }

        void Stay(float ease) { onPath = true; path = new Pose(Face.position, Face.rotation); Wear.Hands(Walk, transform, path, ease); }

        IEnumerator Along(float a, float b, float time)
        {
            onPath = true; int body = Mirror.BodyLayer;
            for (float t = 0; t <= 1; t += Time.deltaTime / time)
            {
                Worn = Mathf.Lerp(a, b, t); path = Wear.Path(Face, ready, Worn);
                Near(path.position);
                Wear.Hands(Walk, transform, path); yield return null;
            }
            Worn = b; path = Wear.Path(Face, ready, b); Near(path.position);
        }

        /// <summary>A pair right at the eyes would fill the view: from there on only the mirror shows it.</summary>
        void Near(Vector3 at) { int want = (at - Face.position).magnitude < .15f && Mirror.BodyLayer >= 0 ? Mirror.BodyLayer : 0; if (Top.gameObject.layer != want) Top.Layer(want); }

        /// <summary>While a pair is on: the next (+1) or previous (-1) design.</summary>
        public bool Next(int way) { if (!Trying || !worn || busy) return false; Run(Changing(way)); return true; }

        IEnumerator Changing(int way)
        {
            for (float t = 0; t < .3f; t += Time.deltaTime) { Stay(.28f); yield return null; }
            yield return Along(1, .5f, .5f);
            var old = Top; var p = Pair.Make((old.design + way + Glasses.Count) % Glasses.Count, old.golden);
            p.transform.SetPositionAndRotation(old.transform.position, old.transform.rotation); p.Layer(old.gameObject.layer);
            Carried[Carried.Count - 1] = p; Destroy(old.gameObject); Sound.Play(Sound.Id.Click, Face.position);
            yield return Along(.5f, 1, .6f);
            onPath = false; Walk.Release(Locomotion.Side.Right); Walk.Release(Locomotion.Side.Left);
        }

        public bool TakeOff() { if (!Trying || !worn || busy) return false; Run(TakingOff()); return true; }

        IEnumerator TakingOff()
        {
            for (float t = 0; t < .45f; t += Time.deltaTime) { Stay(.4f); yield return null; }
            yield return Along(1, 0, 1.2f);
            worn = false; onPath = false; Top.Layer(0); Walk.Release(Locomotion.Side.Left); Trying = false; Game.Me.FreeMirror(this);
        }
    }
}
