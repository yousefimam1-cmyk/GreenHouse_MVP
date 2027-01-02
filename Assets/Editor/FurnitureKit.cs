using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace UnityRoom
{
    /// <summary>
    /// Shop furniture made by code. Origin = floor centre (SpotLamp: ceiling mount), front = +z, metres.
    /// Each child is named after its material slot: oak, offwhite, green, brass, glass, fabric, dark, emit.
    /// Set Materials before building, or assign by child name afterwards.
    /// </summary>
    public static class FurnitureKit
    {
        public static Func<string, Material> Materials;

        /// <summary>Height of a resting frame's nose bridge above the board.</summary>
        public const float SlotLift = .032f;
        public const float SlotPitch = .19f;

        public static GameObject Shelf(float w, float h, float d, int boards)
        {
            var k = new Kit("Shelf", $"shelf_{w}_{h}_{d}_{boards}");
            const float t = .025f, back = .018f, plinth = .08f;
            float inner = w - 2 * t;
            k.Box("oak", -w / 2 + t / 2, h / 2, 0, t, h, d, .004f);
            k.Box("oak", w / 2 - t / 2, h / 2, 0, t, h, d, .004f);
            k.Box("oak", 0, h - t / 2, 0, inner, t, d, .004f);
            k.Box("dark", 0, plinth / 2, -.015f, inner, plinth, d - .03f, .003f);
            k.Box("oak", 0, plinth + t / 2, 0, inner, t, d, .004f);
            k.Box("offwhite", 0, (h + plinth) / 2, -d / 2 + back / 2, inner, h - plinth - 2 * t, back, .003f);
            k.Box("emit", 0, h - t - .004f, d / 2 - .05f, inner - .04f, .008f, .018f, .003f);

            for (int b = 0; b < boards; b++)
            {
                float top = BoardTop(h, boards, b);
                k.Box("oak", 0, top - t / 2, back / 2, inner, t, d - back, .004f);
                k.Box("brass", 0, top - t / 2, d / 2 + .003f, inner, .012f, .006f, .002f);
                k.Box("emit", 0, top - t - .004f, d / 2 - .05f, inner - .04f, .008f, .018f, .003f);
                int n = Mathf.FloorToInt(inner / SlotPitch + .001f);
                for (int i = 0; i < n; i++)
                {
                    var slot = new GameObject($"slot_{b}_{i}");
                    slot.transform.SetParent(k.Root.transform, false);
                    slot.transform.localPosition = new Vector3((i - (n - 1) / 2f) * SlotPitch, top + SlotLift, d / 2 - .025f);
                    slot.AddComponent<ShelfSlot>();
                }
            }
            k.Collide(0, h / 2, 0, w, h, d + .012f);
            return k.Done();
        }

        /// <summary>Height of the upper face of board b.</summary>
        public static float BoardTop(float h, int boards, int b)
        {
            float low = Mathf.Min(.45f, h * .3f), high = Mathf.Max(low, h - .32f);
            return boards == 1 ? (low + high) / 2 : Mathf.Lerp(low, high, b / (boards - 1f));
        }

        public const float CaseTop = .9f;

        /// <summary>Display case, open on top: cabinet, light deck, low glass rim. Slots look to +z.</summary>
        public static GameObject Case(float w, float d)
        {
            var k = new Kit("Case", $"case_{w}_{d}");
            const float rim = .1f;
            k.Box("dark", 0, .04f, 0, w - .06f, .08f, d - .06f, .003f);
            k.Box("oak", 0, .46f, 0, w, .76f, d, .006f);
            k.Box("brass", 0, .845f, 0, w + .004f, .01f, d + .004f, .002f);
            k.Box("offwhite", 0, .875f, 0, w, .05f, d, .005f);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Box("glass", 0, CaseTop + rim / 2, s * (d / 2 - .008f), w - .03f, rim, .006f, .0015f);
                k.Box("glass", s * (w / 2 - .008f), CaseTop + rim / 2, 0, .006f, rim, d - .03f, .0015f);
                k.Box("emit", 0, .83f, s * (d / 2 + .001f), w - .1f, .008f, .006f, .002f);
                for (int z = -1; z <= 1; z += 2) k.Box("brass", s * (w / 2 - .008f), CaseTop + rim / 2, z * (d / 2 - .008f), .012f, rim + .006f, .012f, .002f);
            }
            int n = Mathf.FloorToInt((w - .1f) / .21f);
            for (int row = 0; row < 2; row++)
                for (int i = 0; i < n; i++)
                {
                    var slot = new GameObject($"slot_{row}_{i}");
                    slot.transform.SetParent(k.Root.transform, false);
                    slot.transform.localPosition = new Vector3((i - (n - 1) / 2f) * .21f, CaseTop + SlotLift, row == 0 ? d / 2 - .06f : d / 2 - .27f);
                    slot.AddComponent<ShelfSlot>();
                }
            k.Collide(0, CaseTop / 2, 0, w, CaseTop, d);
            return k.Done();
        }

        public static GameObject Table()
        {
            var k = new Kit("Table", "table");
            k.Box("oak", 0, .735f, 0, 1.2f, .03f, .7f, .008f);
            k.Box("offwhite", 0, .7525f, 0, 1f, .005f, .52f, .002f);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    k.Lathe("brass", new Vector3(x * .54f, 0, z * .29f), .02f, .02f, .72f, .004f, 16);
                    k.Lathe("dark", new Vector3(x * .54f, 0, z * .29f), .024f, .024f, .015f, .003f, 16);
                }
            k.Box("oak", 0, .69f, .29f, 1.04f, .06f, .018f, .003f);
            k.Box("oak", 0, .69f, -.29f, 1.04f, .06f, .018f, .003f);
            k.Box("oak", -.54f, .69f, 0, .018f, .06f, .54f, .003f);
            k.Box("oak", .54f, .69f, 0, .018f, .06f, .54f, .003f);
            k.Collide(0, .378f, 0, 1.2f, .756f, .7f);
            return k.Done();
        }

        public static GameObject Counter()
        {
            var k = new Kit("Counter", "counter");
            k.Box("dark", 0, .04f, -.01f, 1.56f, .08f, .54f, .004f);
            k.Box("offwhite", 0, .54f, 0, 1.6f, .92f, .58f, .008f);
            k.Box("green", 0, .54f, .296f, 1.46f, .74f, .012f, .004f);
            for (int i = 0; i < 25; i++) k.Box("oak", -.696f + i * .058f, .54f, .31f, .028f, .74f, .016f, .005f);
            k.Box("brass", 0, .945f, .298f, 1.6f, .012f, .016f, .003f);
            k.Box("oak", 0, 1.02f, .01f, 1.68f, .04f, .66f, .008f);
            // till: screen looks at the staff (-z), and a small card reader
            k.Box("dark", .45f, 1.047f, -.14f, .2f, .014f, .14f, .004f);
            k.Box("brass", .45f, 1.11f, -.13f, .03f, .12f, .02f, .004f);
            k.Box("dark", .45f, 1.25f, -.14f, .34f, .22f, .022f, .006f);
            k.Box("emit", .45f, 1.25f, -.1525f, .31f, .19f, .004f, .0015f);
            k.Box("dark", -.35f, 1.052f, .2f, .08f, .024f, .13f, .006f);
            k.Collide(0, .52f, .005f, 1.68f, 1.04f, .66f);
            k.Collide(.45f, 1.2f, -.14f, .34f, .32f, .14f);
            return k.Done();
        }

        public static GameObject Chair()
        {
            var k = new Kit("Chair", "chair");
            for (int x = -1; x <= 1; x += 2)
            {
                k.Box("oak", x * .2f, .21f, .19f, .038f, .42f, .038f, .006f);
                k.Box("oak", x * .2f, .43f, -.2f, .038f, .86f, .038f, .006f);
                k.Box("oak", x * .2f, .39f, -.005f, .024f, .05f, .352f, .004f);
            }
            k.Box("oak", 0, .39f, .19f, .362f, .05f, .024f, .004f);
            k.Box("oak", 0, .39f, -.2f, .362f, .05f, .024f, .004f);
            k.Box("fabric", 0, .44f, .005f, .45f, .05f, .43f, .008f);
            k.Box("fabric", 0, .72f, -.18f, .362f, .2f, .035f, .008f);
            k.Collide(0, .43f, -.005f, .45f, .86f, .45f);
            return k.Done();
        }

        public static GameObject Sofa()
        {
            var k = new Kit("Sofa", "sofa");
            for (int x = -1; x <= 1; x += 2)
            {
                for (int z = -1; z <= 1; z += 2) k.Lathe("brass", new Vector3(x * .78f, 0, z * .32f), .018f, .026f, .14f, .004f, 16);
                k.Box("green", x * .785f, .39f, 0, .13f, .5f, .8f, .035f);
                k.Box("fabric", x * .36f, .4f, .06f, .715f, .13f, .64f, .035f);
                k.Box("fabric", x * .36f, .64f, -.2f, .715f, .34f, .15f, .045f);
            }
            k.Box("green", 0, .24f, 0, 1.44f, .2f, .8f, .008f);
            k.Box("green", 0, .57f, -.335f, 1.44f, .46f, .13f, .03f);
            k.Collide(0, .4f, 0, 1.7f, .8f, .8f);
            return k.Done();
        }

        public static GameObject MirrorStand()
        {
            var k = new Kit("MirrorStand", "mirrorstand");
            const float w = .6f, h = 1.6f, y = .99f, f = .025f;
            k.Box("brass", -w / 2 - f / 2, y, 0, f, h + 2 * f, .04f, .005f);
            k.Box("brass", w / 2 + f / 2, y, 0, f, h + 2 * f, .04f, .005f);
            k.Box("brass", 0, y + h / 2 + f / 2, 0, w, f, .04f, .005f);
            k.Box("brass", 0, y - h / 2 - f / 2, 0, w, f, .04f, .005f);
            k.Box("oak", 0, y, -.012f, w, h, .012f, .003f);
            k.Box("glass", 0, y, -.002f, w, h, .008f, .003f);
            for (int x = -1; x <= 1; x += 2)
            {
                k.Box("brass", x * (w / 2 + .04f), .6f, -.01f, .025f, 1.16f, .025f, .004f);
                k.Box("oak", x * (w / 2 + .04f), .02f, 0, .05f, .04f, .4f, .008f);
            }
            var pane = new GameObject("mirrorPlane");
            pane.transform.SetParent(k.Root.transform, false);
            pane.transform.localPosition = new Vector3(0, y, .0025f);
            pane.AddComponent<MirrorPlane>().size = new Vector2(w, h);
            k.Collide(0, .91f, 0, w + .13f, 1.82f, .4f);
            return k.Done();
        }

        public static GameObject StockBox()
        {
            var k = new Kit("StockBox", "stockbox");
            const float w = .44f, h = .26f, d = .32f, t = .016f;
            k.Box("oak", 0, t / 2, 0, w - 2 * t, t, d - 2 * t, .003f);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Box("oak", 0, h / 2, s * (d - t) / 2, w, h, t, .004f);
                k.Box("oak", s * (w - t) / 2, h / 2, 0, t, h, d - 2 * t, .004f);
                k.Box("brass", 0, h - .03f, s * (d / 2 + .0015f), .12f, .022f, .004f, .0015f);
            }
            for (int i = 0; i < 4; i++) k.Box("dark", -.144f + i * .096f, t + .025f, 0, .08f, .05f, .18f, .006f);
            k.Collide(0, h / 2, 0, w, h, d + .008f);
            return k.Done();
        }

        public static GameObject Plant()
        {
            var k = new Kit("Plant", "plant");
            k.Lathe("offwhite", Vector3.zero, .13f, .18f, .4f, .008f, 32);
            k.Lathe("dark", new Vector3(0, .4f, 0), .16f, .16f, .008f, .003f, 32);
            k.Lathe("oak", new Vector3(0, .4f, 0), .018f, .01f, .55f, .003f, 10);
            var rnd = new System.Random(7);
            float R() => (float)rnd.NextDouble();
            for (int i = 0; i < 90; i++)
            {
                float a = i * 2.399963f, u = i / 89f;
                var outward = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var start = new Vector3(0, .55f + .5f * u, 0) + outward * (.02f + .1f * R() * (1 - .5f * u));
                var dir = (outward + Vector3.up * (.1f + u)).normalized;
                k.Leaf("green", start, dir, .11f + .06f * R(), .05f + .02f * R());
            }
            k.Collide(0, .6f, 0, .4f, 1.2f, .4f);
            return k.Done();
        }

        public static GameObject SpotLamp()
        {
            var k = new Kit("SpotLamp", "spotlamp");
            k.Lathe("dark", new Vector3(0, -.02f, 0), .05f, .05f, .02f, .004f, 24);
            k.Lathe("brass", new Vector3(0, -.09f, 0), .008f, .008f, .07f, .002f, 12);
            k.Lathe("dark", new Vector3(0, -.2f, 0), .055f, .035f, .11f, .006f, 24);
            k.Lathe("brass", new Vector3(0, -.207f, 0), .058f, .058f, .01f, .003f, 24);
            k.Lathe("emit", new Vector3(0, -.21f, 0), .042f, .042f, .004f, .001f, 24);
            k.Collide(0, -.105f, 0, .12f, .21f, .12f);
            return k.Done();
        }

        // ---------------------------------------------------------------- building

        class Part
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> t = new List<int>();

            public int Add(Vector3 p, Vector3 normal, Vector2 tex)
            {
                v.Add(p); n.Add(normal.normalized); uv.Add(tex);
                return v.Count - 1;
            }

            // winding follows the vertex normals
            public void Tri(int a, int b, int c)
            {
                var face = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
                if (Vector3.Dot(face, n[a] + n[b] + n[c]) < 0) { int s = b; b = c; c = s; }
                t.Add(a); t.Add(b); t.Add(c);
            }

            public void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }
        }

        static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();

        class Kit
        {
            public readonly GameObject Root;
            readonly string key;
            readonly Dictionary<string, Part> parts = new Dictionary<string, Part>();

            public Kit(string name, string key) { Root = new GameObject(name); this.key = key; }

            Part P(string slot)
            {
                if (!parts.TryGetValue(slot, out var p)) parts[slot] = p = new Part();
                return p;
            }

            public void Collide(float x, float y, float z, float w, float h, float d)
            {
                var c = Root.AddComponent<BoxCollider>();
                c.center = new Vector3(x, y, z);
                c.size = new Vector3(w, h, d);
            }

            static Vector3 Axis(int i, float s) { var a = Vector3.zero; a[i] = s; return a; }

            static void FaceAxes(Vector3 n, out Vector3 u, out Vector3 v)
            {
                v = Mathf.Abs(n.y) > .5f ? new Vector3(0, 0, n.y) : Vector3.up;
                u = Vector3.Cross(n, v);
            }

            static Vector2 Planar(Vector3 p, Vector3 n)
            {
                FaceAxes(n, out var u, out var v);
                return new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, v));
            }

            /// <summary>Box with a chamfer of r whose normals blend from face to face.</summary>
            public void Box(string slot, float x, float y, float z, float w, float h, float d, float r)
            {
                int first = P(slot).v.Count;
                Chamfer(slot, x, y, z, w, h, d, r);
                if (slot != "oak") return;
                var q = P(slot);
                for (int i = first; i < q.v.Count; i++) q.uv[i] = Grain(q.uv[i], q.n[i], new Vector3(w, h, d));
            }

            /// <summary>The veneer grain runs along u; turn it to the longest side of the board.</summary>
            static Vector2 Grain(Vector2 uv, Vector3 n, Vector3 size)
            {
                FaceAxes(n, out var u, out var v);
                float a = Mathf.Abs(Vector3.Dot(size, u)), b = Mathf.Abs(Vector3.Dot(size, v));
                return b > a ? new Vector2(uv.y, -uv.x) : uv;
            }

            void Chamfer(string slot, float x, float y, float z, float w, float h, float d, float r)
            {
                var part = P(slot);
                var c = new Vector3(x, y, z);
                var half = new Vector3(w, h, d) * .5f;
                r = Mathf.Min(r, Mathf.Min(half.x, Mathf.Min(half.y, half.z)) * .8f);

                // point of the face `axis` at the corner with the given signs
                Vector3 At(int axis, Vector3 sign)
                {
                    var p = Vector3.zero;
                    for (int i = 0; i < 3; i++) p[i] = sign[i] * (i == axis ? half[i] : half[i] - r);
                    return c + p;
                }

                for (int i = 0; i < 3; i++)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        int j = (i + 1) % 3, k = (i + 2) % 3;
                        var n = Axis(i, s);
                        var q = new int[4];
                        for (int m = 0; m < 4; m++)
                        {
                            var sg = n + Axis(j, m == 1 || m == 2 ? 1 : -1) + Axis(k, m >= 2 ? 1 : -1);
                            var p = At(i, sg);
                            q[m] = part.Add(p, n, Planar(p, n));
                        }
                        part.Quad(q[0], q[1], q[2], q[3]);
                    }

                for (int i = 0; i < 3; i++)
                {
                    int j = (i + 1) % 3, k = (i + 2) % 3;
                    for (int s = -1; s <= 1; s += 2)
                        for (int t = -1; t <= 1; t += 2)
                        {
                            Vector3 na = Axis(i, s), nb = Axis(j, t);
                            FaceAxes(na, out var u, out var v);
                            var spread = new Vector2(Vector3.Dot(nb, u), Vector3.Dot(nb, v)) * (r * 1.4142f);
                            var q = new int[4];
                            for (int m = 0; m < 2; m++)
                            {
                                var sg = na + nb + Axis(k, m == 0 ? -1 : 1);
                                Vector3 a = At(i, sg), b = At(j, sg);
                                q[m] = part.Add(a, na, Planar(a, na));
                                q[3 - m] = part.Add(b, nb, Planar(a, na) + spread);
                            }
                            part.Quad(q[0], q[1], q[2], q[3]);
                        }
                }

                for (int m = 0; m < 8; m++)
                {
                    var sg = new Vector3((m & 1) == 0 ? -1 : 1, (m & 2) == 0 ? -1 : 1, (m & 4) == 0 ? -1 : 1);
                    var q = new int[3];
                    for (int i = 0; i < 3; i++)
                    {
                        var p = At(i, sg);
                        q[i] = part.Add(p, Axis(i, sg[i]), Planar(p, Axis(1, sg.y)));
                    }
                    part.Tri(q[0], q[1], q[2]);
                }
            }

            /// <summary>Upright round solid with bevelled rims: radius r0 at the bottom, r1 at the top.</summary>
            public void Lathe(string slot, Vector3 at, float r0, float r1, float h, float b, int sides)
            {
                var part = P(slot);
                b = Mathf.Min(b, Mathf.Min(h * .4f, Mathf.Min(r0, r1) * .8f));
                var side = new Vector2(h, r0 - r1).normalized; // (radial, up)
                var pos = new[] { new Vector2(0, 0), new Vector2(r0 - b, 0), new Vector2(r0, b), new Vector2(r1, h - b), new Vector2(r1 - b, h), new Vector2(0, h) };
                var nrm = new[] { Vector2.down, Vector2.down, side, side, Vector2.up, Vector2.up };
                float len = 0, girth = 2 * Mathf.PI * Mathf.Max(r0, r1);
                for (int s = 0; s < 5; s++)
                {
                    float next = len + Vector2.Distance(pos[s], pos[s + 1]);
                    bool cap = s == 0 || s == 4;
                    var rows = new int[2, sides + 1];
                    for (int e = 0; e < 2; e++)
                        for (int i = 0; i <= sides; i++)
                        {
                            float a = i * 2 * Mathf.PI / sides, cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                            Vector2 q = pos[s + e], m = nrm[s + e];
                            var p = at + new Vector3(cos * q.x, q.y, sin * q.x);
                            var tex = cap ? Planar(p, new Vector3(0, m.y, 0)) : new Vector2(girth * i / sides, e == 0 ? len : next);
                            rows[e, i] = part.Add(p, new Vector3(cos * m.x, m.y, sin * m.x), tex);
                        }
                    for (int i = 0; i < sides; i++)
                    {
                        if (pos[s].x > 0) part.Tri(rows[0, i], rows[0, i + 1], rows[1, i]);
                        if (pos[s + 1].x > 0) part.Tri(rows[0, i + 1], rows[1, i + 1], rows[1, i]);
                    }
                    len = next;
                }
            }

            /// <summary>Pointed leaf with two faces a hair apart.</summary>
            public void Leaf(string slot, Vector3 from, Vector3 dir, float length, float width)
            {
                var part = P(slot);
                var across = Vector3.Cross(Vector3.up, dir).normalized;
                var up = Vector3.Cross(dir, across).normalized;
                if (up.y < 0) up = -up;
                var pts = new[] { new Vector2(0, 0), new Vector2(.35f, .5f), new Vector2(.7f, .38f), new Vector2(1, 0), new Vector2(.7f, -.38f), new Vector2(.35f, -.5f) };
                for (int f = -1; f <= 1; f += 2)
                {
                    var q = new int[6];
                    for (int i = 0; i < 6; i++)
                    {
                        var p = from + dir * (pts[i].x * length) + across * (pts[i].y * width) + up * (f * .0004f);
                        q[i] = part.Add(p, up * f, new Vector2(pts[i].y * width * f, pts[i].x * length));
                    }
                    for (int i = 1; i < 5; i++) part.Tri(q[0], q[i], q[i + 1]);
                }
            }

            public GameObject Done()
            {
                foreach (var pair in parts)
                {
                    var go = new GameObject(pair.Key);
                    go.transform.SetParent(Root.transform, false);
                    string id = key + "_" + pair.Key;
                    if (!Cache.TryGetValue(id, out var mesh) || !mesh)
                    {
                        var p = pair.Value;
                        mesh = new Mesh { name = id };
                        if (p.v.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
                        mesh.SetVertices(p.v);
                        mesh.SetNormals(p.n);
                        mesh.SetUVs(0, p.uv);
                        mesh.SetTriangles(p.t, 0);
                        mesh.RecalculateTangents();
                        Unwrapping.GenerateSecondaryUVSet(mesh);
                        Cache[id] = mesh;
                    }
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = go.AddComponent<MeshRenderer>();
                    if (Materials != null) renderer.sharedMaterial = Materials(pair.Key);
                }
                return Root;
            }
        }
    }
}
