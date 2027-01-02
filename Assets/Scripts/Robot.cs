using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Unity.Profiling;

namespace UnityRoom
{
    /// <summary>
    /// Plays the game by itself: player -robot -out dir. Writes results.json and pictures, exit code 0 or 1.
    /// Every check starts as "did not run" and fails until it has really been measured.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class Robot : MonoBehaviour
    {
        const float RealLimit = 20 * 60, Step = 1 / 30f, Poke = .03f, Near = .35f, Slide = .03f, HeadSpeed = 300, Stuck = 5;
        const float Radius = .2f, Tall = 1.6f;   // body volume of a person without a collider of their own

        class Check { public string name, value = "did not run", where = ""; public bool ok; }
        static readonly List<Check> checks = new List<Check>();
        static readonly HashSet<string> logged = new HashSet<string>();
        static readonly object gate = new object();
        static string dir; static bool closed; static int exceptions; static string firstException = "";
        static readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var a = Environment.GetCommandLineArgs();
            if (Array.IndexOf(a, "-robot") < 0) return;
            int o = Array.IndexOf(a, "-out");
            dir = Path.GetFullPath(o >= 0 && o + 1 < a.Length ? a[o + 1] : "out");
            Directory.CreateDirectory(dir);
            clock.Start();
            foreach (var n in new[] { "walk", "sprint", "people bodies", "people distance", "feet", "heads", "stuck", "keys", "take", "place", "take back", "try on", "take off", "sale", "slots", "pictures", "no exceptions" })
                checks.Add(new Check { name = n });
            Application.logMessageReceivedThreaded += (text, stack, type) =>
            {
                if (type != LogType.Exception) return;
                lock (gate) if (exceptions++ == 0) firstException = text;
            };
            // works even when the main thread hangs
            new Thread(() =>
            {
                while (clock.Elapsed.TotalSeconds < RealLimit) { Thread.Sleep(500); if (closed) return; }
                Finish("time limit of 20 minutes");
                Kill(1);
            }) { IsBackground = true }.Start();
            var go = new GameObject("Robot");
            DontDestroyOnLoad(go);
            go.AddComponent<Robot>();
        }

        // ---------- results ----------
        static void Set(string name, bool ok, string value, string where = "")
        {
            lock (gate)
            {
                var c = checks.Find(x => x.name == name);
                if (c == null) checks.Add(c = new Check { name = name });
                c.ok = ok; c.value = value; c.where = where;
            }
        }

        static void Once(string text) { lock (gate) if (!logged.Add(text)) return; Debug.Log("ROBOT FAIL " + text); }

        static string Num(float f) => f.ToString("0.###", CultureInfo.InvariantCulture);
        static string At(Vector3 p) => $"({Num(p.x)}, {Num(p.y)}, {Num(p.z)})";

        static string Quote(string s)
        {
            var b = new StringBuilder("\"");
            foreach (char c in s ?? "")
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c < 32) b.Append(' ');
                else b.Append(c);
            return b.Append('"').ToString();
        }

        static int Finish(string stopped)
        {
            lock (gate)
            {
                if (closed) return 1;
                closed = true;
                if (stopped != null) checks.Add(new Check { name = "finished", value = stopped });
                bool all = true; var b = new StringBuilder();
                foreach (var c in checks)
                {
                    all &= c.ok;
                    if (!c.ok) Debug.Log("ROBOT FAILED " + c.name + ": " + c.value + " " + c.where);
                    b.Append(b.Length == 0 ? "" : ",\n").Append($"  {{\"name\":{Quote(c.name)},\"ok\":{(c.ok ? "true" : "false")},\"value\":{Quote(c.value)},\"where\":{Quote(c.where)}}}");
                }
                File.WriteAllText(Path.Combine(dir, "results.json"), $"{{\"ok\":{(all ? "true" : "false")},\"checks\":[\n{b}\n]}}\n");
                return all ? 0 : 1;
            }
        }

        /// <summary>Ends the process the hard way if a clean exit does not come.</summary>
        static void Backstop(int seconds) =>
            new Thread(() => { Thread.Sleep(seconds * 1000); System.Diagnostics.Process.GetCurrentProcess().Kill(); }) { IsBackground = true }.Start();

        static void Kill(int code)
        {
            Backstop(10);
            Environment.Exit(code);
        }

        // ---------- run ----------
        Keyboard keys;
        static Player Me => Player.Me;
        static Game Shop => Game.Me;
        Collider probe;          // capsule used to measure how deep a body is inside something
        static float Real => (float)clock.Elapsed.TotalSeconds;

        IEnumerator Start()
        {
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; Application.runInBackground = true;
            Time.captureDeltaTime = Step;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            keys = InputSystem.AddDevice<Keyboard>("RobotKeys");
            var p = new GameObject("RobotProbe") { layer = 2 };
            p.transform.position = new Vector3(0, -500, 0);
            var c = p.AddComponent<CapsuleCollider>(); c.isTrigger = true; probe = c;
            for (int i = 0; i < 5; i++) yield return null;
            Blind(true);
            if (Shop) Shop.enabled = false;   // no visitors until the player's own checks are done
            if (Me) { Me.Auto = true; Me.Push = Vector3.zero; }
            // each part on its own: one that breaks leaves its checks failed and the rest still runs
            foreach (var part in new (string, float, Func<IEnumerator>)[]
            {
                ("slots", 60, Slots), ("walk", 300, Walk), ("play", 120, Play), ("people", 330, People), ("pictures", 700, Pictures)
            })
                yield return Guard(part.Item1, Mathf.Min(Real + part.Item2, RealLimit - 20), part.Item3());
            Keys();
            lock (gate) { int n = exceptions; Set("no exceptions", n == 0, n.ToString(), firstException); }
            int code = Finish(null);
            Debug.Log("ROBOT done, exit code " + code);
            Backstop(30);
            Application.Quit(code);
        }

        Action late;
        void LateUpdate() => late?.Invoke();

        float partEnd;
        IEnumerator Guard(string name, float end, IEnumerator run)
        {
            partEnd = end;
            var stack = new Stack<IEnumerator>(); stack.Push(run);
            while (stack.Count > 0)
            {
                if (Real > end) { Set(name + " in time", false, "cut off at " + (int)Real + " s"); break; }
                object now;
                try { if (!stack.Peek().MoveNext()) { stack.Pop(); continue; } now = stack.Peek().Current; }
                catch (Exception e) { Set(name + " part", false, e.GetType().Name + ": " + e.Message, (e.StackTrace ?? "").Split('\n')[0].Trim()); break; }
                if (now is IEnumerator inner) { stack.Push(inner); continue; }
                yield return now;
            }
            Keys(); late = null;
            if (Me) { Me.Push = Vector3.zero; Me.Fast = false; }
        }

        /// <summary>No drawing while only positions matter (software Vulkan is slow).</summary>
        static void Blind(bool on) { OnDemandRendering.renderFrameInterval = on ? 100000 : 1; }

        void Keys(params Key[] down) { if (keys != null) InputSystem.QueueStateEvent(keys, new KeyboardState(down)); }

        // ---------- geometry ----------
        static readonly Collider[] hits = new Collider[64];

        static bool Person(Collider c) => c.GetComponentInParent<Locomotion>() || c is CharacterController;

        static bool Solid(Collider c) => c && c.enabled && !c.isTrigger && !Person(c);

        /// <summary>Deepest overlap of an upright body with solid things, or 0. Soles are left out so the floor does not count.</summary>
        float Inside(Vector3 feet, float radius, float height, out Collider who)
        {
            who = null; float worst = 0;
            const float sole = .1f;
            var cap = (CapsuleCollider)probe; cap.radius = radius; cap.height = Mathf.Max(height - sole, radius * 2);
            var mid = feet + Vector3.up * (sole + cap.height / 2);
            var half = Vector3.up * (cap.height / 2 - radius);
            int n = Physics.OverlapCapsuleNonAlloc(mid - half, mid + half, radius, hits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = hits[i];
                if (c == probe || !Solid(c)) continue;
                if (Physics.ComputePenetration(probe, mid, Quaternion.identity, c, c.transform.position, c.transform.rotation, out _, out float d) && d > worst) { worst = d; who = c; }
            }
            return worst;
        }

        /// <summary>Room x -5..5, z 0..8; street x -5.2..5.2, z -4..0; door gap between them.</summary>
        static bool InArea(Vector3 p) =>
            p.y > -.3f && p.y < .5f && (p.z >= 0 ? Mathf.Abs(p.x) <= 5.02f && p.z <= 8.02f : Mathf.Abs(p.x) <= 5.22f && p.z >= -4.02f);

        static string Name(Component c)
        {
            if (!c) return "";
            var t = c.transform;
            return t.parent ? t.parent.name + "/" + t.name : t.name;
        }

        // ---------- (d) every slot takes a real pair ----------
        IEnumerator Slots()
        {
            var slots = FindObjectsByType<ShelfSlot>(FindObjectsSortMode.InstanceID);
            int bad = 0; string first = "";
            void Bad(string what, Component at) { bad++; Once("slots: " + what + " " + Name(at) + " " + At(at.transform.position)); if (first == "") first = what + " at " + Name(at) + " " + At(at.transform.position); }
            var made = new List<(ShelfSlot slot, GameObject go, Bounds box)>();
            for (int i = 0; i < slots.Length; i++)
            {
                var s = slots[i];
                var g = Glasses.Build(i % Glasses.Count);
                g.transform.SetPositionAndRotation(s.transform.position, s.transform.rotation);
                var box = Box(g, s.transform, out int vertices);
                // 3D: as wide, high and deep as real glasses, and not a card with a picture
                if (vertices < 300 || box.size.x < .11f || box.size.x > .18f || box.size.y < .02f || box.size.y > .09f || box.size.z < .025f || box.size.z > .19f)
                    Bad($"not a real 3D pair, design {i % Glasses.Count}, {vertices} vertices, size {At(box.size)}", s);
                int n = Physics.OverlapBoxNonAlloc(s.transform.TransformPoint(box.center), box.extents - Vector3.one * .004f, hits, s.transform.rotation, ~0, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < n; k++) if (Solid(hits[k]) && hits[k].transform != s.transform.parent)   // the shelf's own box covers its slots
                        { Bad("pair inside " + Name(hits[k]), s); break; }
                made.Add((s, g, box));
                if (i % 20 == 19) yield return null;
            }
            for (int i = 0; i < made.Count; i++)
                for (int j = i + 1; j < made.Count; j++)
                {
                    if ((made[i].slot.transform.position - made[j].slot.transform.position).sqrMagnitude > .09f) continue;
                    var other = Box(made[j].go, made[i].slot.transform, out _);
                    other.Expand(-.002f);
                    if (other.Intersects(made[i].box)) Bad("pairs overlap", made[j].slot);
                }
            foreach (var m in made) Destroy(m.go);
            yield return null;
            Set("slots", slots.Length > 0 && bad == 0, $"{slots.Length} slots, {bad} problems", first);
        }

        /// <summary>Box of all visible meshes, measured in the space of 'space'.</summary>
        static Bounds Box(GameObject g, Transform space, out int vertices)
        {
            vertices = 0; bool any = false; var b = new Bounds();
            foreach (var f in g.GetComponentsInChildren<MeshFilter>())
            {
                var m = f.sharedMesh;
                if (!m) continue;
                vertices += m.vertexCount;
                var l = m.bounds; var to = space.worldToLocalMatrix * f.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var p = to.MultiplyPoint3x4(l.center + Vector3.Scale(l.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1)));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        // ---------- (a) push the player into everything ----------
        IEnumerator Walk()
        {
            if (!Me) { Set("walk", false, "no player in the scene"); Set("sprint", false, "no player in the scene"); yield break; }
            var me = Me.transform; var cc = Me.GetComponent<CharacterController>();
            float radius = cc.radius, height = cc.height;
            var home = me.position; float homeYaw = me.eulerAngles.y;
            Me.Auto = true;
            var things = new List<Collider>();
            foreach (var c in FindObjectsByType<Collider>(FindObjectsSortMode.InstanceID))
                if (Solid(c) && c.bounds.max.y > .12f && c.bounds.min.y < 1.6f) things.Add(c);
            foreach (bool sprint in new[] { false, true })
            {
                string name = sprint ? "sprint" : "walk";
                float end = Mathf.Min(partEnd - 3, Real + (partEnd - 3 - Real) / (sprint ? 1 : 2));
                var done = new HashSet<(int, int, int)>();
                int runs = 0, bad = 0, met = 0, blocked = 0; float farthest = 0; string first = ""; bool cut = false;
                foreach (var c in things)
                {
                    if (!c) continue;
                    bool reached = false;
                    var b = c.bounds;
                    foreach (var target in Targets(b))
                        for (int k = 0; k < 8 && !cut; k++)
                        {
                            if (Real > end) { cut = true; break; }
                            var push = Quaternion.Euler(0, k * 45, 0) * Vector3.forward;
                            if (!Free(target, push, radius, height, out var from)) continue;
                            if (!done.Add((Mathf.RoundToInt(from.x * 4), Mathf.RoundToInt(from.z * 4), k))) { reached = true; continue; }
                            runs++; reached = true;
                            Me.Push = Vector3.zero;
                            Me.Teleport(from, k * 45);
                            yield return null;
                            var was = me.position;
                            Me.Push = push; Me.Fast = sprint;
                            bool stopped = false;
                            for (int f = 0; f < 22; f++)
                            {
                                var last = me.position;
                                yield return null;
                                var at = me.position;
                                farthest = Mathf.Max(farthest, Flat(at - was).magnitude);
                                if (f > 4 && Flat(at - last).magnitude < .01f) stopped = true;
                                float deep = Inside(at, radius, height, out var who);
                                if (deep > Poke || !InArea(at))
                                {
                                    bad++;
                                    string what = deep > Poke ? $"{Num(deep)} m inside {Name(who)}" : "left the area";
                                    Once($"{name}: {what} pushing at {Name(c)}");
                                    if (first == "") first = $"{what} at {At(at)} from {At(from)}";
                                    break;
                                }
                                if (stopped) break;
                            }
                            if (stopped) blocked++;
                        }
                    if (reached) met++;
                    if (cut) break;
                }
                Me.Push = Vector3.zero; Me.Fast = false;
                if (cut) first = "out of time. " + first;
                // really moved, and was really stopped by things: otherwise nothing was tested
                bool real = runs >= 50 && farthest > .4f && blocked > 10;
                Set(name, real && bad == 0 && !cut, $"{runs} runs at {met} of {things.Count} colliders, {bad} bad, {blocked} stopped, longest {Num(farthest)} m" + (real ? "" : ", too little to judge"), first);
            }
            Me.Teleport(home, homeYaw);
            yield return null;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

        /// <summary>Points along a collider, 1.5 m apart, on the floor.</summary>
        static IEnumerable<Vector3> Targets(Bounds b)
        {
            int nx = Mathf.Max(1, Mathf.CeilToInt(b.size.x / 1.5f)), nz = Mathf.Max(1, Mathf.CeilToInt(b.size.z / 1.5f));
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                    yield return new Vector3(b.min.x + b.size.x * (i + .5f) / nx, 0, b.min.z + b.size.z * (j + .5f) / nz);
        }

        /// <summary>First free standing place going back from the target against the push.</summary>
        bool Free(Vector3 target, Vector3 push, float radius, float height, out Vector3 from)
        {
            for (float d = .1f; d < 1.8f; d += .1f)
            {
                from = target - push * d;
                if (!InArea(from)) continue;
                if (Inside(from, radius + .03f, height, out _) > 0) continue;
                if (from.z > -.3f && from.z < .3f && Mathf.Abs(from.x) > .8f) continue;   // in the front wall
                var back = from - push * .25f;   // a little run-up
                if (InArea(back) && Inside(back, radius + .03f, height, out _) <= 0) from = back;
                return true;
            }
            from = default;
            return false;
        }

        // ---------- (b) three minutes of people ----------
        class Seen { public Quaternion head; public bool known; public readonly Vector3[] foot = new Vector3[2]; public readonly bool[] down = new bool[2]; public Vector3 last; public Vector3 anchor; public float still; }

        IEnumerator People()
        {
            var seen = new Dictionary<Locomotion, Seen>(); var met = new HashSet<Locomotion>(); var gone = new List<Locomotion>();
            int bodies = 0, close = 0, slid = 0, turned = 0, stuck = 0, steps = 0, most = 0;
            float metres = 0, deepest = 0, nearest = 99, worstSlide = 0, worstTurn = 0, worstStuck = 0, time = 0;
            string wb = "", wc = "", wf = "", wh = "", ws = "";
            Blind(true);
            if (!Shop) yield break;
            // everything unlocked: all shelves, the staff, the busiest shop
            for (int i = 0; i < 20000 && !Shop.Shop.Has(Unlock.GrandShop); i++) Shop.Shop.Sell();
            var door = Shop.Spot(Spot.Kind.PlayerStart);
            if (Me) Me.Teleport(door.position, door.eulerAngles.y);
            Shop.FillAll();
            Shop.enabled = true;
            yield return null;
            bool staff = false;
            late = () =>   // after every LateUpdate, when the bones are final
            {
                time += Time.deltaTime;
                var all = Locomotion.All;
                int others = 0;
                // somebody who went home starts afresh on the next visit
                gone.Clear();
                foreach (var l in seen.Keys) if (!all.Contains(l)) gone.Add(l);
                foreach (var l in gone) seen.Remove(l);
                for (int i = 0; i < all.Count; i++)
                {
                    var l = all[i];
                    if (!l) continue;
                    var p = l.transform.position;
                    for (int j = i + 1; j < all.Count; j++)
                    {
                        if (!all[j]) continue;
                        float d = Flat(all[j].transform.position - p).magnitude;
                        nearest = Mathf.Min(nearest, d);
                        if (d < Near) { close++; Once("people distance: " + l.name + " and " + all[j].name); if (wc == "") wc = At(p); }
                    }
                    if (l.External) continue;
                    others++; staff |= l.GetComponent("Staff");
                    if (!seen.TryGetValue(l, out var s)) { seen[l] = s = new Seen { anchor = p, last = p }; met.Add(l); }
                    float deep = Inside(p, Radius, Tall, out var who);
                    deepest = Mathf.Max(deepest, deep);
                    if (deep > Poke) { bodies++; Once("people bodies: " + l.name + " in " + Name(who)); if (wb == "") wb = l.name + " in " + Name(who) + " " + At(p); }

                    float moved = Flat(p - s.last).magnitude;
                    bool jumped = moved > .5f;   // put somewhere new (comes back to the street)
                    if (!jumped) metres += moved;
                    for (int f = 0; f < 2; f++)
                    {
                        var at = l.FootPoint(f); bool down = l.Planted(f);
                        if (!down || jumped) { s.down[f] = false; continue; }
                        if (!s.down[f]) { s.down[f] = true; s.foot[f] = at; steps++; continue; }
                        float slip = Flat(at - s.foot[f]).magnitude;
                        worstSlide = Mathf.Max(worstSlide, slip);
                        if (slip > Slide) { slid++; Once("feet: " + l.name); if (wf == "") wf = l.name + " " + At(at); s.foot[f] = at; }
                    }
                    var h = l.Head.rotation;
                    if (s.known && !jumped)
                    {
                        float turn = Quaternion.Angle(h, s.head) / Time.deltaTime;
                        worstTurn = Mathf.Max(worstTurn, turn);
                        if (turn > HeadSpeed) { turned++; Once("heads: " + l.name); if (wh == "") wh = l.name + " " + At(p); }
                    }
                    s.head = h; s.known = true; s.last = p;
                    // wants to get somewhere and does not
                    if (l.Arrived || Flat(p - s.anchor).magnitude > .15f) { s.still = 0; s.anchor = p; }
                    else s.still += Time.deltaTime;
                    worstStuck = Mathf.Max(worstStuck, s.still);
                    if (s.still > Stuck) { stuck++; Once("stuck: " + l.name); if (ws == "") ws = l.name + " " + At(p); }
                }
                most = Mathf.Max(most, others);
            };
            while (time < 180 && Real < partEnd - 3) yield return null;
            late = null;
            bool real = time >= 179 && met.Count >= 2 && most >= 2 && staff && steps > 100 && metres > 30;
            string seenText = $"; {met.Count} people, {Num(metres)} m, {steps} steps, {Num(time)} s{(staff ? "" : ", no staff")}" + (real ? "" : ", too little to judge");
            Set("people bodies", real && bodies == 0, $"deepest {Num(deepest)} m, {bodies} frames" + seenText, wb);
            Set("people distance", real && close == 0, $"nearest {Num(nearest)} m, {close} frames" + seenText, wc);
            Set("feet", real && slid == 0, $"worst slide {Num(worstSlide)} m, {slid} times" + seenText, wf);
            Set("heads", real && turned == 0, $"fastest {Num(worstTurn)} deg/s, {turned} frames" + seenText, wh);
            Set("stuck", real && stuck == 0, $"longest {Num(worstStuck)} s" + seenText, ws);
        }

        // ---------- (c) the player's own work, with the real E key ----------
        static bool Handy(ShelfSlot s) => s.transform.position.y > .7f && s.transform.position.y < 1.6f;

        static void Face(ShelfSlot s, float away = .6f)
        {
            var at = s.transform.position + s.transform.forward * away; at.y = 0;
            float yaw = Quaternion.LookRotation(-s.transform.forward).eulerAngles.y;
            Me.Teleport(at, yaw);
            float down = at.y + Player.Eye - s.transform.position.y;
            Me.Turn(yaw, Mathf.Atan2(down, away - .09f) * Mathf.Rad2Deg);
        }

        int keyMiss;
        /// <summary>Presses E; if the game does not react, calls the action itself and notes that the key failed.</summary>
        IEnumerator Use(Func<bool> reacted, Func<bool> direct)
        {
            Me.Auto = false;
            yield return null; yield return null;
            Keys(Key.E); yield return null; yield return null; Keys(); yield return null; yield return null;
            if (!reacted()) { keyMiss++; direct(); }
            Me.Auto = true;
            yield return null;
        }

        static IEnumerator Until(Func<bool> done, float seconds) { for (float t = 0; t < seconds && !done(); t += Time.deltaTime) yield return null; }

        static bool Sits(GameObject g, Transform at, out string how)
        {
            float d = g ? (g.transform.position - at.position).magnitude : 9, a = g ? Quaternion.Angle(g.transform.rotation, at.rotation) : 180;
            how = g ? $"{Num(d * 1000)} mm and {Num(a)} degrees off" : "no pair there";
            return d < .005f && a < 2;
        }

        IEnumerator Play()
        {
            if (!Me || !Shop) yield break;
            string how;
            // the W key really walks
            var start = Shop.Spot(Spot.Kind.PlayerStart);
            Me.Teleport(start.position, start.eulerAngles.y); Me.Auto = false;
            yield return null;
            var was = Me.transform.position;
            for (int i = 0; i < 20; i++) { Keys(Key.W); yield return null; }
            Keys(); Me.Auto = true;
            float walked = Flat(Me.transform.position - was).magnitude;

            var slot = Shop.Slots.Find(s => s.item && Handy(s));
            if (!slot) { Once("play: no filled slot at hand height"); yield break; }
            Face(slot);
            yield return Until(() => false, .2f);
            var pair = slot.item; bool seen = Me.Looked(true) == slot;
            yield return Use(() => Me.Carried.Count == 1, () => Me.Take(slot));
            yield return Until(() => !Me.Busy, 3);
            Set("take", seen && Me.Carried.Count == 1 && Me.Top.gameObject == pair && !slot.item, $"{Me.Carried.Count} in hand" + (seen ? "" : ", slot in the middle of the view was not found"), Name(slot));

            yield return Until(() => false, .4f);
            yield return Use(() => Me.Busy || slot.item, () => Me.Place(slot));
            yield return Until(() => !Me.Busy, 5);
            yield return null;
            bool sits = Sits(slot.item, slot.transform, out how);
            Set("place", sits && slot.item == pair && Me.Carried.Count == 0, how, Name(slot));

            yield return Use(() => Me.Carried.Count == 1, () => Me.Take(slot));
            yield return Until(() => !Me.Busy, 3);
            Set("take back", Me.Carried.Count == 1 && !slot.item, $"{Me.Carried.Count} in hand", Name(slot));

            var mirror = Shop.Spot(Spot.Kind.Mirror);
            Me.Teleport(mirror.position, mirror.eulerAngles.y);
            yield return Until(() => false, .3f);
            yield return Use(() => Me.Trying, Me.TryOn);
            yield return Until(() => Me.Trying && !Me.Busy, 12);
            yield return null; yield return null;
            // coroutines run before LateUpdate moves head and pair: compare after it
            bool worn = false; how = "not measured";
            late = () => { worn = Sits(Me.Top ? Me.Top.gameObject : null, Me.Face, out how); late = null; };
            yield return null; yield return null;
            Set("try on", worn && Me.Trying && Me.Worn >= 1, $"worn {Num(Me.Worn)}, {how}", At(Me.transform.position));

            bool was1 = Me.Trying && !Me.Busy;
            yield return Use(() => Me.Busy, Me.TakeOff);
            yield return Until(() => !Me.Trying && !Me.Busy, 8);
            Set("take off", was1 && !Me.Trying && Me.Worn <= 0 && Me.Carried.Count == 1 && Shop.MirrorUser == null, $"worn {Num(Me.Worn)}, {Me.Carried.Count} in hand", At(Me.transform.position));
            Face(slot); yield return null; Me.Place(slot);
            yield return Until(() => !Me.Busy, 5);
            Set("keys", walked > .3f && keyMiss == 0, $"W walked {Num(walked)} m, E missed {keyMiss} times");

            // a visitor buys
            Me.Teleport(Shop.Spot(Spot.Kind.TillStaff).position, Shop.Spot(Spot.Kind.TillStaff).eulerAngles.y);
            Shop.FillAll(); Shop.enabled = true;
            int sales = Shop.Shop.Sales, coins = Shop.Shop.Coins; float t = 0; bool paid = false;
            for (; t < 300 && Shop.Shop.Sales == sales; t += Time.deltaTime)
            {
                if (Shop.Paying) { paid |= Shop.Paying.Held; Shop.Served = true; }
                yield return null;
            }
            Set("sale", paid && Shop.Shop.Sales > sales && Shop.Shop.Coins > coins, $"{Shop.Shop.Sales - sales} sold, {Shop.Shop.Coins - coins} coins after {Num(t)} s");
            Me.Teleport(start.position, start.eulerAngles.y);
        }

        // ---------- (e) pictures, (f) cost ----------
        Camera cam; int viewMask; int shots; string shotBad = "";

        void Aim(Vector3 from, Vector3 to, float fov = 60)
        {
            if (!cam)
            {
                cam = new GameObject("RobotCamera").AddComponent<Camera>();
                var main = Me.View; cam.CopyFrom(main); cam.depth = main.depth + 100; cam.nearClipPlane = .01f; cam.targetTexture = null;
                var a = main.GetUniversalAdditionalCameraData(); var b = cam.GetUniversalAdditionalCameraData();
                b.renderPostProcessing = a.renderPostProcessing; b.antialiasing = a.antialiasing; b.volumeLayerMask = a.volumeLayerMask; b.renderShadows = a.renderShadows;
            }
            cam.enabled = true; cam.fieldOfView = fov;
            if (Me.View.cullingMask != 0) { viewMask = Me.View.cullingMask; Me.View.cullingMask = 0; }   // draw only one view

            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
        }

        void OwnView() { if (cam) cam.enabled = false; if (viewMask != 0) Me.View.cullingMask = viewMask; }

        IEnumerator Shot(string name, bool hud = false)
        {
            var off = new List<Canvas>();
            if (!hud) foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (c.enabled) { c.enabled = false; off.Add(c); }
            Blind(false);
            float step = Time.captureDeltaTime; Time.captureDeltaTime = .002f;   // the picture shows one moment
            yield return null;
            yield return new WaitForEndOfFrame();
            var t = ScreenCapture.CaptureScreenshotAsTexture();
            Time.captureDeltaTime = step;
            Blind(true);
            foreach (var c in off) if (c) c.enabled = true;
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), t.EncodeToPNG());
            // an empty or one-colour picture is no picture
            float low = 1, high = 0;
            for (int i = 0; i < 400; i++) { float g = t.GetPixel(t.width * (i % 20 * 2 + 1) / 40, t.height * (i / 20 * 2 + 1) / 40).grayscale; low = Mathf.Min(low, g); high = Mathf.Max(high, g); }
            if (t.width != 1280 || t.height != 720 || high - low < .08f) { shotBad += $"{name} {t.width}x{t.height} contrast {Num(high - low)}; "; Once("pictures: " + name); }
            Destroy(t); shots++;
        }

        /// <summary>A free place with a clear view of a person, or false.</summary>
        static bool Spy(Transform who, float[] angles, float far, float high, out Vector3 from)
        {
            var head = who.position + Vector3.up * 1.3f;
            foreach (float a in angles)
            {
                from = who.position + Quaternion.Euler(0, a, 0) * who.forward * far + Vector3.up * high;
                var floor = from; floor.y = 0;
                if (InArea(floor) && !Physics.CheckSphere(from, .15f, ~0, QueryTriggerInteraction.Ignore) && !Physics.Linecast(from, Vector3.MoveTowards(head, from, .4f), ~0, QueryTriggerInteraction.Ignore)) return true;
            }
            from = default; return false;
        }

        IEnumerator Pictures()
        {
            if (!Me || !Shop) yield break;
            const int all = 15;
            void Count() => Set("pictures", shots == all && shotBad == "", $"{shots} of {all}", shotBad);
            Count();
            Shop.FillAll(); Shop.enabled = true;
            var hide = new Vector3(4.8f, 0, -3.6f);
            Me.Teleport(hide, 0);
            yield return null;

            // slow on software Vulkan, so the ones that matter most come first
            // a customer putting glasses on
            for (bool got = false; !got && Real < partEnd - 5;)
            {
                yield return null;
                var c = Shop.Customers.Find(x => x.isActiveAndEnabled && x.Now == Customer.Step.PutOn && x.Held && x.Worn < .02f);
                if (!c) { if (Shop.Slots.TrueForAll(s => !s.item)) Shop.FillAll(); continue; }
                var marks = new[] { .02f, .3f, .55f, .8f, 1f }; int i = 0;
                while (i < 5 && c.Held && (c.Now == Customer.Step.PutOn || c.Now == Customer.Step.Check) && Real < partEnd - 3)
                {
                    if (c.Worn >= marks[i])
                    {
                        Aim(c.transform.position + c.transform.forward * .68f + c.transform.right * .5f + Vector3.up * 1.62f, c.transform.position + c.transform.forward * .08f + Vector3.up * 1.52f, 50);
                        yield return Shot("08_put_on_" + ++i);
                    }
                    else yield return null;
                }
                got = true;
            }
            Count();

            // the player's own face in the mirror
            OwnView();
            yield return Until(() => Shop.TakeMirror(Me), 60);   // keep it, or the next customer takes it
            yield return Until(() => false, 3);                 // the last one walks away
            Shop.enabled = false;
            var m = Shop.Spot(Spot.Kind.Mirror);
            Me.Teleport(m.position, m.eulerAngles.y);
            if (!Me.Top) Me.TakeStock();
            yield return Until(() => false, .3f);
            Me.TryOn();
            yield return Until(() => Me.Trying && !Me.Busy, 12);
            yield return Until(() => false, 1.5f);
            if (Me.Trying && Me.Worn >= 1) yield return Shot("09_mirror");
            else shotBad += "player could not try a pair on; ";
            Count();
            Me.TakeOff();
            yield return Until(() => !Me.Trying && !Me.Busy, 8);
            Me.Teleport(hide, 0);
            Shop.enabled = true;

            Aim(new Vector3(2.4f, 1.7f, -3.7f), new Vector3(-.4f, 1.4f, 0), 66); yield return Shot("01_shop_front");
            Aim(new Vector3(4.4f, 2.1f, .7f), new Vector3(-1.8f, .9f, 6)); yield return Shot("02_inside_a");
            Aim(new Vector3(-4.4f, 2.1f, 7.3f), new Vector3(1.8f, .9f, 1.5f)); yield return Shot("03_inside_b");
            var slot = Shop.Slots.Find(s => s.item && s.transform.position.y > 1.1f && s.transform.position.y < 1.6f) ?? Shop.Slots.Find(s => s.item);
            if (slot)
            {
                var t = slot.transform;
                Aim(t.position + t.forward * .75f + t.right * .3f + Vector3.up * .12f, t.position, 45); yield return Shot("04_shelf");
                if (slot.item) { Aim(t.position + t.forward * .2f + t.right * .09f + Vector3.up * .05f, t.position - t.forward * .02f, 42); yield return Shot("05_glasses"); }
            }
            Count();

            // a customer walking
            for (int got = 0; got < 1 && Real < partEnd - 5;)
            {
                yield return null;
                foreach (var c in Shop.Customers)
                {
                    if (!c.isActiveAndEnabled || c.Walk.Speed < .7f || c.transform.position.z < .8f) continue;
                    if (!Spy(c.transform, new[] { 50f, -50, 80, -80, 30, -30 }, 2.3f, 1.35f, out var from)) continue;
                    for (int i = 0; i < 3; i++) { Aim(from, c.transform.position + Vector3.up * .95f, 52); yield return Shot("07_walk_" + (i + 1)); yield return Until(() => false, .22f); }
                    got++; break;
                }
            }
            Count();

            // the player's view with the HUD
            OwnView();
            var open = Shop.Slots.Find(s => s.item && Handy(s));
            if (open) Face(open, .9f);
            yield return Until(() => false, .5f);
            yield return Shot("06_hud", true);
            Count();

            // what the player's view costs
            var start = Shop.Spot(Spot.Kind.PlayerStart);
            using (var calls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count"))
            using (var tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count"))
            {
                double a = 0, b = 0; int n = 0;
                Blind(false);
                for (int k = 0; k < 4; k++)
                {
                    Me.Teleport(start.position, k * 90);
                    for (int i = 0; i < 3; i++) { yield return null; if (i > 1) { a += calls.LastValue; b += tris.LastValue; n++; } }
                }
                Blind(true);
                // left out of the results when this build has no such counters
                if (calls.Valid && tris.Valid && a > 0) Set("draw cost", true, $"{a / n:0} draw calls, {b / n:0} triangles on average");
                else Debug.Log("ROBOT draw cost: no counters in this build, not measured");
            }
            Me.Teleport(hide, 0);
        }
    }
}
