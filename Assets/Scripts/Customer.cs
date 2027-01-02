using System;
using System.Collections;
using UnityEngine;

namespace UnityRoom
{
    /// <summary>One pair of glasses that can be carried, sold and worn.</summary>
    public class Pair : MonoBehaviour
    {
        public int design; public bool golden;

        public static Pair Make(int design, bool golden = false)
        {
            var p = Glasses.Build(design).AddComponent<Pair>();
            p.design = design; p.golden = golden;
            if (!golden) return p;
            foreach (var r in p.GetComponentsInChildren<MeshRenderer>(true))
            {
                var list = r.materials;
                foreach (var m in list)
                {
                    if (m.renderQueue >= 2450) continue;                    // lenses stay clear
                    if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(1f, .72f, .25f));
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 1);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", .85f);
                }
                r.materials = list;
            }
            return p;
        }

        public void Layer(int layer) { if (layer >= 0) foreach (var t in GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer; }
    }

    /// <summary>The way a pair moves to the face, and where hands hold it. Shared by customers and the player.</summary>
    public static class Wear
    {
        /// <summary>Where a hand takes the pair: on the arm, just behind the hinge (pair space). side +1 = right.</summary>
        public static Vector3 Grip(float side) => new Vector3(side * .068f, 0, -.03f);

        /// <summary>The place for a pair on the nose. Child of the head bone.</summary>
        public static Transform Face(Body body)
        {
            var head = body.Bone("head");
            var t = body.Bone("face");
            if (t) return t;
            t = new GameObject("face").transform;
            t.SetParent(head, false);
            t.SetPositionAndRotation(head.position + body.transform.rotation * new Vector3(0, .078f, .103f), body.transform.rotation);
            return t;
        }

        /// <summary>t 0..1: from a start pose (face space) in front of the chest, up, and then straight back until the arms lie on the ears.</summary>
        public static Pose Path(Transform face, Pose start, float t)
        {
            t = Mathf.Clamp01(t); float e = t * t * (3 - 2 * t), u = 1 - e;
            Vector3 b = new Vector3(0, -.06f, .24f), c = new Vector3(0, .012f, .13f);
            var p = start.position * (u * u * u) + b * (3 * u * u * e) + c * (3 * u * e * e);
            // arms tips come in a little high, pass over the ears, then settle
            var tilt = Quaternion.Euler(9 * Mathf.Sin(Mathf.PI * Mathf.Clamp01((e - .35f) / .65f)), 0, 0);
            var q = Quaternion.Slerp(start.rotation, tilt, Mathf.SmoothStep(0, 1, e / .55f));
            return new Pose(face.TransformPoint(p), face.rotation * q);
        }

        public static Pose InFace(Transform face, Transform pair) => new Pose(face.InverseTransformPoint(pair.position), Quaternion.Inverse(face.rotation) * pair.rotation);

        /// <summary>Both hands on the arms of the pair.</summary>
        public static void Hands(Locomotion walk, Transform body, Pose pair, float ease = .4f)
        {
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1 : -1;
                walk.Reach((Locomotion.Side)i, pair.position + pair.rotation * Grip(s), body.rotation * new Vector3(-s * .28f, .82f, .42f), body.rotation * new Vector3(-s, -.15f, -.1f), .62f, ease);
            }
        }
    }

    /// <summary>A visitor: comes in, browses, takes a pair, tries it on at the mirror, pays or puts it back, leaves.</summary>
    [DefaultExecutionOrder(60)]
    public class Customer : MonoBehaviour
    {
        public enum Step { Away, Enter, Browse, Pick, ToMirror, PutOn, Check, TakeOff, PutBack, Queue, Pay, Leave }

        public Step Now { get; private set; }
        public Locomotion Walk { get; private set; }
        /// <summary>0..1 on the way to the face; 1 = sits on nose and ears.</summary>
        public float Worn { get; private set; }
        public Pair Held { get; private set; }
        public Transform Face { get; private set; }

        enum Hold { None, Hand, Path, Face }
        Hold hold; Quaternion heldTurn, heldWant; Pose start; float fromHand; Vector3 offHand;
        ShelfSlot slot; bool there;

        public static Customer Create(int seed)
        {
            var body = Body.Create(seed % 2 == 0 ? Body.Kind.Man : Body.Kind.Woman, seed);
            var go = body.gameObject; go.name = "Customer " + seed;
            var c = go.AddComponent<Customer>();
            c.Walk = Locomotion.Attach(go, body.Bone);
            c.Walk.maxSpeed = .95f + (seed * 37 % 10) * .025f;
            c.Walk.Stepped += at => Sound.Play(Sound.Id.Step, at);
            c.Face = Wear.Face(body);
            Solid(go);
            go.SetActive(false);
            return c;
        }

        /// <summary>A solid core, so that the player cannot walk through a person.</summary>
        public static void Solid(GameObject go)
        {
            var hull = go.AddComponent<CapsuleCollider>(); hull.radius = .22f; hull.height = 1.72f; hull.center = new Vector3(0, .88f, 0);
            var rigid = go.AddComponent<Rigidbody>(); rigid.isKinematic = true; rigid.useGravity = false;
        }

        public void Begin(Vector3 from, Vector3 exit)
        {
            gameObject.SetActive(true);
            Walk.Warp(from, from.x < 0 ? 90 : -90);
            Physics.SyncTransforms();
            StartCoroutine(Visit(exit));
        }

        // ---------- small steps ----------
        IEnumerator Go(Vector3 to, Vector3? face, float limit = 30)
        {
            there = false; float end = Time.time + limit;
            Walk.Goto(to, face);
            while (Time.time < end)
            {
                yield return null;
                if (Walk.Arrived) { there = true; yield break; }
                if (Walk.NoPath) break;
            }
            Walk.Stop();
        }

        static IEnumerator Wait(float seconds) { for (float t = 0; t < seconds; t += Time.deltaTime) yield return null; }

        static Vector3 Stand(ShelfSlot s) { var p = s.transform.position + s.transform.forward * (s.transform.position.y < .85f ? .46f : .56f); p.y = 0; return p; }   // closer to a low table

        void Claim(ShelfSlot s) { if (slot) Game.Claimed.Remove(slot); slot = s; if (s) Game.Claimed.Add(s); }

        // ---------- a visit ----------
        IEnumerator Visit(Vector3 exit)
        {
            var game = Game.Me;
            Now = Step.Enter; Walk.LookAt(null);
            yield return Go(game.Spot(Spot.Kind.Entry).position, null);
            Sound.Play(Sound.Id.Chime, game.Spot(Spot.Kind.Entry).position);

            int looks = UnityEngine.Random.Range(2, 4);
            for (int i = 0, tries = 0; i < looks && tries < 8; tries++)
            {
                Now = Step.Browse;
                var s = game.Interesting(slot, transform.position);
                if (!s) { yield return Wait(1.5f); continue; }
                Claim(s);
                Walk.LookAt(s.transform.position);
                yield return Go(Stand(s), -s.transform.forward, 22);
                if (!there || !s.item) { Claim(null); continue; }
                i++;
                // eyes go over the neighbours and come back
                for (int k = 0; k < 2; k++) { Walk.LookAt(s.transform.position + s.transform.right * UnityEngine.Random.Range(-.45f, .45f) + Vector3.up * UnityEngine.Random.Range(-.2f, .15f)); yield return Wait(UnityEngine.Random.Range(.7f, 1.3f)); }
                Walk.LookAt(s.transform.position); yield return Wait(.5f);
                if (i < looks) continue;
                yield return Pick(s);
                if (!Held) { i--; Claim(null); }
            }

            if (Held)
            {
                bool tried = false, likes = UnityEngine.Random.value < .8f;
                for (float t = 0; t < 14 && !game.TakeMirror(this); t += .5f) yield return Wait(.5f);
                if (game.MirrorUser == this)
                {
                    Now = Step.ToMirror; Walk.LookAt(null);
                    var m = game.Spot(Spot.Kind.Mirror);
                    yield return Go(game.MirrorStand(), m.forward);
                    if (there) { yield return TryOn(m); tried = true; }
                    if (game.MirrorUser == this) game.FreeMirror(this);
                }
                if (likes || !tried && UnityEngine.Random.value < .5f) yield return Pay(); else yield return PutBack();
                if (Held && hold == Hold.Hand && slot == null) { }   // bought: carried home
            }
            Claim(null);
            Now = Step.Leave; Walk.LookAt(null);
            do yield return Go(exit, null, 60); while (!there);
            if (Held) Destroy(Held.gameObject);
            Held = null; hold = Hold.None; Worn = 0; Now = Step.Away;
            Walk.Release(Locomotion.Side.Right); Walk.Release(Locomotion.Side.Left);
            gameObject.SetActive(false);
        }

        /// <summary>Right-hand target for a pair held at a pose.</summary>
        void RightHand(Vector3 pairAt, Quaternion pairTurn, float curl, float ease = .5f)
        {
            // pair looking at the person: its left arm is at their right hand
            float s = Vector3.Dot(pairTurn * Vector3.right, transform.right) >= 0 ? 1 : -1;
            offHand = Wear.Grip(s);
            Walk.Reach(Locomotion.Side.Right, pairAt + pairTurn * offHand, transform.rotation * new Vector3(-.25f, Mathf.Lerp(-.75f, .1f, (pairAt.y - transform.position.y - .78f) / .25f), 1), transform.rotation * new Vector3(-1, -.1f, -.2f), curl, ease);
        }

        IEnumerator Reaching(ShelfSlot s, bool empty)
        {
            var p = s.transform.position; var q = s.transform.rotation; var front = p + s.transform.forward * .13f + Vector3.up * .03f;
            for (float t = 0; t < .75f; t += Time.deltaTime) { RightHand(front, q, empty ? .15f : .62f, .7f); heldWant = q; yield return null; }
            for (float t = 0; t < .45f; t += Time.deltaTime) { RightHand(Vector3.Lerp(front, p, Mathf.SmoothStep(0, 1, t / .4f)), q, empty ? .15f : .62f); yield return null; }
        }

        IEnumerator Chest(float seconds)
        {
            var from = Held.transform.position;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float e = Mathf.SmoothStep(0, 1, t / seconds);
                var to = transform.TransformPoint(new Vector3(.13f, 1.16f, .36f)); heldWant = transform.rotation * Quaternion.Euler(-28, 180, 0);
                RightHand(Vector3.Lerp(from, to, e) + Vector3.up * (.03f * Mathf.Sin(Mathf.PI * e)), heldWant, .62f); yield return null;
            }
        }

        IEnumerator Pick(ShelfSlot s)
        {
            Now = Step.Pick;
            yield return Reaching(s, true);
            if (!s.item) { Walk.Release(Locomotion.Side.Right); yield break; }
            for (float t = 0; t < .22f; t += Time.deltaTime) { RightHand(s.transform.position, s.transform.rotation, .62f); yield return null; }
            if (!s.item) { Walk.Release(Locomotion.Side.Right); yield break; }
            Held = s.item.GetComponent<Pair>(); s.item = null; s.design = -1; Held.transform.SetParent(null, true);
            hold = Hold.Hand; heldTurn = heldWant = Held.transform.rotation; fromHand = 0; start = new Pose(Held.transform.position, heldTurn);
            Sound.Play(Sound.Id.Pick, Held.transform.position);
            yield return Chest(1.1f);
            Walk.LookAt(Held.transform.position); yield return Look(1.2f);
        }

        /// <summary>Keeps the pair in front of the chest for a while (also while walking, see LateUpdate).</summary>
        IEnumerator Look(float s) { for (float t = 0; t < s; t += Time.deltaTime) { Walk.LookAt(Held.transform.position); yield return null; } Walk.LookAt(null); }

        IEnumerator TryOn(Transform spot)
        {
            Now = Step.PutOn;
            var mirror = spot.position + spot.forward * 1.3f + Vector3.up * 1.6f;
            Walk.LookAt(mirror); yield return Wait(.4f);
            // turn the pair round in front of the chest and take it with both hands
            var ready = new Pose(new Vector3(0, -.30f, .33f), Quaternion.Euler(-20, 0, 0)); var from = Wear.InFace(Face, Held.transform);
            hold = Hold.Path; 
            for (float t = 0; t < 1.1f; t += Time.deltaTime)
            {
                float e = Mathf.SmoothStep(0, 1, t / 1.1f);
                var p = new Pose(Face.TransformPoint(Vector3.Lerp(from.position, ready.position, e) + new Vector3(0, 0, .05f * Mathf.Sin(Mathf.PI * e))), Face.rotation * Quaternion.Slerp(from.rotation, ready.rotation, e));
                start = p; if (e > .5f) Wear.Hands(Walk, transform, p, .45f); else RightHand(p.position, p.rotation, .62f);
                yield return null;
            }
            for (Worn = 0; Worn < 1; Worn += Time.deltaTime / 1.7f) { start = Wear.Path(Face, ready, Worn); Wear.Hands(Walk, transform, start); yield return null; }
            Worn = 1; hold = Hold.Face;
            for (float t = 0; t < .25f; t += Time.deltaTime) { Wear.Hands(Walk, transform, new Pose(Face.position, Face.rotation)); yield return null; }
            Sound.Play(Sound.Id.Try, Face.position);
            Walk.Release(Locomotion.Side.Right, .8f); Walk.Release(Locomotion.Side.Left, .7f);

            Now = Step.Check;
            foreach (float x in new[] { 0f, -.75f, .75f, 0f }) { Walk.LookAt(mirror + spot.right * x); yield return Wait(UnityEngine.Random.Range(.9f, 1.3f)); }

            Now = Step.TakeOff;
            for (float t = 0; t < .7f; t += Time.deltaTime) { Wear.Hands(Walk, transform, new Pose(Face.position, Face.rotation), .6f); yield return null; }
            hold = Hold.Path;
            for (Worn = 1; Worn > 0; Worn -= Time.deltaTime / 1.3f) { start = Wear.Path(Face, ready, Worn); Wear.Hands(Walk, transform, start); yield return null; }
            Worn = 0; Walk.Release(Locomotion.Side.Left, .6f);
            heldTurn = Held.transform.rotation; start = new Pose(Held.transform.position, heldTurn); fromHand = 0; hold = Hold.Hand;
            yield return Chest(.9f);
        }

        IEnumerator PutBack()
        {
            Now = Step.PutBack;
            if (!slot || slot.item) { var s = Game.Me.EmptySlot(true); if (s) Claim(s); }
            if (!slot || slot.item) yield break;
            yield return Go(Stand(slot), -slot.transform.forward);
            if (!there || slot.item) yield break;                                  // the pair stays in the hand; Game gives it back to the box
            Walk.LookAt(slot.transform.position);
            yield return Reaching(slot, false);
            Game.Me.Put(Held, slot); Held = null; hold = Hold.None;
            Sound.Play(Sound.Id.Place, slot.transform.position);
            Walk.Release(Locomotion.Side.Right, .6f); yield return Wait(.5f);
        }

        IEnumerator Pay()
        {
            var game = Game.Me; Now = Step.Queue; Claim(null);
            game.Line.Add(this);
            try
            {
                int place = -1; float first = 0;
                // near enough counts too: somebody may stand on the spot
                bool Here() { var d = game.LinePlace(0) - transform.position; d.y = 0; return Walk.Arrived || Walk.StuckTime > 1 && d.magnitude < .9f || first > 20; }
                while (game.Line.IndexOf(this) != 0 || place != 0 || !Here())
                {
                    int n = game.Line.IndexOf(this); if (n == 0) first += Time.deltaTime;
                    if (n != place || Walk.NoPath) { place = n; Walk.Goto(game.LinePlace(n), game.Spot(Spot.Kind.Till).forward); }
                    yield return null;
                }
                if (!Walk.Arrived) Walk.Face(game.Spot(Spot.Kind.Till).forward);
                game.Served = false; Now = Step.Pay;
                Walk.LookAt(game.Spot(Spot.Kind.TillStaff).position + Vector3.up * 1.55f);
                for (float t = 0; t < .9f; t += Time.deltaTime) { heldWant = transform.rotation * Quaternion.Euler(0, 180, 0); var to = transform.InverseTransformPoint(game.HandOver); if (new Vector2(to.x, to.z).magnitude > .75f) to = new Vector3(.08f, 1.12f, .5f); RightHand(transform.TransformPoint(to), heldWant, .62f, .6f); yield return null; }
                float wait = game.Shop.HasTillStaff ? 7 : 10;
                for (float t = 0; t < wait && !game.Served; t += Time.deltaTime) yield return null;
                game.Sold(Held);
                yield return Wait(.4f); yield return Chest(.8f);
            }
            finally { game.Line.Remove(this); }
        }

        void Update()
        {
            // walking with a pair: it stays in front of the chest
            if (hold == Hold.Hand && Held && Walk.Speed > .15f) { heldWant = transform.rotation * Quaternion.Euler(-28, 180, 0); RightHand(transform.TransformPoint(new Vector3(.15f, 1.1f, .33f)), heldWant, .62f); }
        }

        // after Locomotion has posed the bones
        void LateUpdate()
        {
            if (!Held) return;
            float dt = Time.deltaTime; var t = Held.transform;
            if (hold == Hold.Face) t.SetPositionAndRotation(Face.position, Face.rotation);
            else if (hold == Hold.Path) t.SetPositionAndRotation(start.position, start.rotation);
            else if (hold == Hold.Hand)
            {
                heldTurn = Quaternion.Slerp(heldTurn, heldWant, 1 - Mathf.Exp(-6 * dt)); fromHand = Mathf.Min(1, fromHand + dt / .3f);
                float s = Vector3.Dot(heldTurn * Vector3.right, transform.right) >= 0 ? 1 : -1;
                if (s != Mathf.Sign(offHand.x)) offHand = Wear.Grip(s);
                t.SetPositionAndRotation(Vector3.Lerp(start.position, Walk.GripPoint(Locomotion.Side.Right) - heldTurn * offHand, fromHand), heldTurn);
            }
        }
    }
}
