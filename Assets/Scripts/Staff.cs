using UnityEngine;

namespace UnityRoom
{
    /// <summary>
    /// The till assistant (invented, unnamed): greets with a nod, serves the till, now and then straightens a pair, always gives way.
    /// Locomotion gives the walking, personal space, breathing and weight shift; Body blinks by itself.
    /// </summary>
    public class Staff : MonoBehaviour
    {
        public Locomotion Walk { get; private set; }

        enum Job { Stand, Serve, ToShelf, Tidy, Back }
        Job job;
        Transform post;
        float clock, nextTidy = 25, nextGlance = 6, nod = -1, waited;
        Customer greeting, served;
        Vector3 glance;
        ShelfSlot slot; GameObject item; Vector3 goal, goalFace;
        readonly System.Collections.Generic.HashSet<Customer> greeted = new System.Collections.Generic.HashSet<Customer>();
        bool yielding; float stepped;

        public static Staff Create(Spot tillStaff)
        {
            var body = Body.Create(Body.Kind.Staff, 11);
            var go = body.gameObject; go.name = "Staff";
            var s = go.AddComponent<Staff>();
            s.post = tillStaff.transform;
            s.Walk = Locomotion.Attach(go, body.Bone);
            s.Walk.maxSpeed = .85f;
            s.Walk.Stepped += at => Sound.Play(Sound.Id.Step, at);
            s.Walk.Warp(s.post.position, s.post.eulerAngles.y);
            Customer.Solid(go);
            return s;
        }

        void Update()
        {
            var game = Game.Me; float dt = Time.deltaTime;
            if (!game || dt <= 0) return;
            clock += dt;
            Greet(game, dt);

            var paying = game.Paying;
            if (paying && job != Job.Serve)
            {
                Leave();
                if (Flat(transform.position - post.position) < .25f) { job = Job.Serve; served = paying; clock = 0; stepped = 0; Walk.Goto(game.StaffEdge, post.forward); }
                else if (job != Job.Back) Send(Job.Back, post.position, post.forward);
            }

            switch (job)
            {
                case Job.Stand: Stand(game, dt); break;
                case Job.Serve: Serve(game); break;
                case Job.ToShelf:
                    if (!Still()) { Finish(); break; }
                    Walk.LookAt(slot.transform.position);
                    if (Travel(dt)) { job = Job.Tidy; clock = 0; }
                    else if (Walk.NoPath || waited > 8) Finish();
                    break;
                case Job.Tidy: Tidy(); break;
                case Job.Back:
                    Walk.LookAt(null);
                    if (Travel(dt)) job = Job.Stand;
                    else if (Walk.NoPath || waited > 8) Send(Job.Back, post.position, post.forward);
                    break;
            }
            if (nod >= 0) Nod(dt);
        }

        // ---------- people coming in ----------
        void Greet(Game game, float dt)
        {
            foreach (var c in game.Customers)
            {
                if (c.Now == Customer.Step.Away) { greeted.Remove(c); continue; }
                if (greeting || c.Now != Customer.Step.Enter || c.transform.position.z < .1f || !greeted.Add(c)) continue;
                greeting = c; nod = 0;
            }
        }

        /// <summary>Looks at the newcomer, dips the head once, looks up again. Overrides the gaze of the current job.</summary>
        void Nod(float dt)
        {
            nod += dt;
            if (!greeting || nod > 2f) { greeting = null; nod = -1; return; }
            var at = greeting.Walk.Head.position;
            if (nod > .7f && nod < 1.1f) at += Vector3.down * (.4f * Mathf.Max(1, Flat(at - transform.position) * .6f));
            Walk.LookAt(at);
        }

        // ---------- till ----------
        void Stand(Game game, float dt)
        {
            if (Walk.Arrived && Vector3.Angle(transform.forward, post.forward) > 8) Walk.Face(post.forward);
            if ((nextGlance -= dt) < 0)
            {
                nextGlance = Random.Range(3f, 7f);
                glance = Random.value < .5f ? Vector3.zero : post.position + post.rotation * new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(1f, 1.6f), 2);
            }
            Walk.LookAt(glance == Vector3.zero ? (Vector3?)null : glance);
            if ((nextTidy -= dt) < 0) { nextTidy = Random.Range(20f, 45f); if (game.Line.Count == 0) Choose(game); }
        }

        void Serve(Game game)
        {
            var c = game.Paying;
            if (!c || c != served) { Walk.Release(Locomotion.Side.Right, .6f); served = null; Send(Job.Back, post.position, post.forward); return; }
            // first the step up to the counter
            if (!Walk.Arrived && (stepped += Time.deltaTime) < 2) { clock = 0; if (nod < 0) Walk.LookAt(c.Walk.Head.position); return; }
            var to = c.transform.position - transform.position; to.y = 0;
            if (Vector3.Angle(transform.forward, to) > 25 && Walk.Arrived) Walk.Face(to);
            var head = c.Walk.Head.position;
            var pair = c.Held ? c.Held.transform.position : game.HandOver;          // where the customer holds the pair out
            var desk = transform.TransformPoint(new Vector3(.16f, 1.05f, .32f));
            // reach for it, bring it in to wrap, hand it back
            if (clock > .6f)
            {
                var at = clock < 1.5f ? pair : clock < 2.3f ? desk : pair;
                Walk.Reach(Locomotion.Side.Right, at, to.normalized, clock < 2.3f ? -transform.right : Vector3.up, clock < 2.3f ? .6f : .35f, .55f);
            }
            if (nod < 0) Walk.LookAt(clock > 1.5f && clock < 2.2f ? desk : head);
            if (clock > 2.9f) game.Served = true;
        }

        // ---------- shelves ----------
        static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }

        void Choose(Game game)
        {
            ShelfSlot best = null; float low = float.MaxValue;
            foreach (var s in game.Slots)
            {
                float y = s.transform.position.y;
                if (!s.item || y < .7f || y > 1.62f || Game.Claimed.Contains(s)) continue;
                var at = s.transform.position + s.transform.forward * .56f; at.y = 0;
                bool taken = false;
                foreach (var p in Locomotion.All) if (p != Walk && Flat(p.transform.position - at) < 1f) { taken = true; break; }
                float cost = Random.value * 3 + Flat(at - post.position);
                if (!taken && cost < low) { low = cost; best = s; }
            }
            if (!best) return;
            slot = best; item = best.item; Game.Claimed.Add(best);
            var stand = best.transform.position + best.transform.forward * .56f; stand.y = post.position.y;
            Send(Job.ToShelf, stand, -best.transform.forward);
        }

        /// <summary>The pair chosen is still where it was (the player may take it).</summary>
        bool Still() => slot && item && slot.item == item;

        void Tidy()
        {
            if (!Still()) { Finish(); return; }
            var t = slot.transform; var p = t.position;
            // the walk may have ended short of the shelf: then only look
            if (Flat(p - transform.position) > .75f) { Finish(); return; }
            Walk.LookAt(p);
            float shift = Mathf.Sin(Mathf.Clamp01((clock - .9f) / 1.2f) * Mathf.PI * 2);
            if (clock < 2.4f) Walk.Reach(Locomotion.Side.Right, p + t.right * (.066f + .008f * shift) + t.forward * .01f, -t.forward, -t.right, .5f, .7f);
            item.transform.SetPositionAndRotation(p + t.right * (.006f * shift), t.rotation * Quaternion.Euler(0, 4 * shift, 0));
            if (clock > 3.1f) Finish();
        }

        /// <summary>Lets go of the shelf, if one is in hand.</summary>
        void Leave()
        {
            if (!slot) return;
            if (Still()) item.transform.SetPositionAndRotation(slot.transform.position, slot.transform.rotation);
            Game.Claimed.Remove(slot); slot = null; item = null;
            Walk.Release(Locomotion.Side.Right, .5f);
        }

        void Finish() { Leave(); Send(Job.Back, post.position, post.forward); }

        // ---------- walking ----------
        void Send(Job next, Vector3 to, Vector3 face) { job = next; goal = to; goalFace = face; waited = 0; yielding = false; Walk.Goto(to, face); }

        /// <summary>Walks to the goal, standing still while somebody else wants to pass. True on arrival.</summary>
        bool Travel(float dt)
        {
            bool someone = false;
            foreach (var p in Locomotion.All)
            {
                if (p == Walk) continue;
                var r = transform.position - p.transform.position; r.y = 0;
                if (r.magnitude < 1.2f && p.Speed > .15f && Vector3.Dot(p.Velocity.normalized, r.normalized) > .5f) { someone = true; break; }
            }
            if (someone)
            {
                if (!yielding) { yielding = true; Walk.Stop(); }
                waited += dt * .5f;
                return false;
            }
            if (yielding) { yielding = false; Walk.Goto(goal, goalFace); return false; }
            waited = Walk.StuckTime > .5f ? waited + dt : 0;
            return Walk.Arrived;
        }

        void OnDisable() { if (slot) Game.Claimed.Remove(slot); }
    }
}
