using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Random = System.Random;

namespace UnityRoom
{
    /// <summary>
    /// Invented evening street in front of the room. Pavement z -4..0, road, far pavement and fronts.
    /// Ground and walls are lightmapped (UV2); cars, palms, lamps and windows are probe-lit (no ContributeGI).
    /// </summary>
    public static class StreetKit
    {
        class Part { public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public readonly List<Vector2> uv = new List<Vector2>(); public readonly List<int> t = new List<int>(); }

        static Dictionary<string, Part> parts;
        static Dictionary<string, Material> mats;
        static int triangles;

        public static GameObject Build()
        {
            var root = new GameObject("Street");
            parts = new Dictionary<string, Part>(); mats = new Dictionary<string, Material>(); triangles = 0;
            var rnd = new Random(7);
            MakeMaterials();

            // ground: pavement top at y=0 (room floor level), road 12 cm lower
            Box("paving", new Vector3(0, -.15f, -1.96f), new Vector3(60, .3f, 3.92f));
            for (int i = -30; i < 30; i++) Rounded("kerb", new Vector3(i + .5f, -.08f, -4f), new Vector3(.99f, .17f, .18f), .03f);
            Box("asphalt", new Vector3(0, -.22f, -7.5f), new Vector3(60, .2f, 7));
            for (int i = -30; i < 30; i++) Rounded("kerb", new Vector3(i + .5f, -.08f, -11f), new Vector3(.99f, .17f, .18f), .03f);
            Box("paving", new Vector3(0, -.15f, -12.04f), new Vector3(60, .3f, 1.92f));
            for (int i = -14; i <= 14; i++) Box("line", new Vector3(i * 2.1f, -.117f, -7.5f), new Vector3(1.1f, .004f, .12f));
            Collide(root, "Pavement", new Vector3(0, -.15f, -2), new Vector3(60, .3f, 4));
            Collide(root, "Road", new Vector3(0, -.22f, -7.5f), new Vector3(60, .2f, 7));
            Collide(root, "FarPavement", new Vector3(0, -.15f, -12), new Vector3(60, .3f, 2));

            // far fronts, neighbours beside the shop, street ends
            for (float x = -30; x < 30; x += 6) Front(rnd, new Vector3(x + 3, 0, -13), Quaternion.identity, 6, 4.2f + (float)rnd.NextDouble() * 3);
            foreach (int s in new[] { -1, 1 })
            {
                for (int i = 0; i < 4; i++) Front(rnd, new Vector3(s * (8.5f + i * 6.15f), 0, 0), Quaternion.Euler(0, 180, 0), 6.15f, 3.8f + (float)rnd.NextDouble() * 2);
                Front(rnd, new Vector3(s * 30, 0, -6.5f), Quaternion.Euler(0, -90 * s, 0), 14, 7);
            }
            Collide(root, "FarFronts", new Vector3(0, 3, -13.2f), new Vector3(60, 6, .4f));

            foreach (var c in new[] { new Vector3(-4.4f, 0, -5.1f), new Vector3(3.9f, 1, -5.1f), new Vector3(11.5f, 2, -5.1f), new Vector3(-12.5f, 1, -5.1f), new Vector3(-1.2f, 2, -9.9f), new Vector3(8.2f, 0, -9.9f) })
                Car(root, new Vector3(c.x, -.12f, c.z), (int)c.y);
            foreach (float x in new[] { -17f, -8.2f, 7.4f, 16f }) Palm(root, rnd, new Vector3(x, 0, -3.6f));
            foreach (float x in new[] { -14f, -5.6f, 2f, 10f }) Palm(root, rnd, new Vector3(x, 0, -11.6f));
            foreach (float x in new[] { -12f, -2.6f, 5.7f, 13.5f }) Lamp(root, new Vector3(x, 0, x < 0 || x > 10 ? -3.75f : -11.35f), x < 0 || x > 10 ? -1 : 1);

            // invisible borders of the walkable strip x -5.2..5.2, z -4..0; ends overlap the front wall line
            Collide(root, "BorderRoad", new Vector3(0, 1.5f, -4.15f), new Vector3(11.4f, 3.4f, .3f));
            Collide(root, "BorderLeft", new Vector3(-5.35f, 1.5f, -1.95f), new Vector3(.3f, 3.4f, 4.7f));
            Collide(root, "BorderRight", new Vector3(5.35f, 1.5f, -1.95f), new Vector3(.3f, 3.4f, 4.7f));

            Flush(root);
            Sky(root);
            Probes(root);
            Debug.Log("StreetKit triangles: " + triangles);
            return root;
        }

        /// <summary>Warm early evening: skybox, ambient, fog and, if the scene has no sun yet, a low sun.</summary>
        public static void Sky(GameObject parent = null)
        {
            var sky = new Material(Shader.Find("Skybox/Procedural")) { name = "EveningSky" };
            sky.SetColor("_SkyTint", new Color(.62f, .52f, .58f));
            sky.SetColor("_GroundColor", new Color(.36f, .28f, .24f));
            sky.SetFloat("_AtmosphereThickness", 1.35f);
            sky.SetFloat("_Exposure", .9f);
            sky.SetFloat("_SunSize", .035f);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.45f, .42f, .55f);
            RenderSettings.ambientEquatorColor = new Color(.52f, .38f, .30f);
            RenderSettings.ambientGroundColor = new Color(.18f, .14f, .12f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(.72f, .52f, .42f);
            RenderSettings.fogStartDistance = 20; RenderSettings.fogEndDistance = 90;
            if (RenderSettings.sun != null) return;
            var sun = new GameObject("Sun").AddComponent<Light>();
            if (parent) sun.transform.SetParent(parent.transform);
            sun.type = LightType.Directional;
            sun.color = new Color(1f, .68f, .42f);
            sun.intensity = 1.1f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(16, 35, 0); // from the road side, into the window
            RenderSettings.sun = sun;
        }

        static void Probes(GameObject root)
        {
            var g = new GameObject("StreetProbes").AddComponent<LightProbeGroup>();
            g.transform.SetParent(root.transform);
            var p = new List<Vector3>();
            for (float x = -15; x <= 15; x += 2.5f)
                foreach (float z in new[] { -.6f, -3f, -5.1f, -9.9f, -12.4f })
                    foreach (float y in new[] { .4f, 2f, 4.5f }) p.Add(new Vector3(x, y, z));
#if UNITY_EDITOR // the setter exists only in the editor
            g.probePositions = p.ToArray();
#endif
        }

        // ---------------- things ----------------

        static void Front(Random rnd, Vector3 at, Quaternion rot, float w, float h)
        {
            string wall = new[] { "sand", "clay", "cream" }[rnd.Next(3)];
            Func<Vector3, Vector3> m = p => at + rot * p; // local +z faces the street
            Box(wall, new Vector3(0, h / 2, -.5f), new Vector3(w - .06f, h, .6f), m, rot);
            Box("trim", new Vector3(0, h + .08f, -.45f), new Vector3(w, .16f, .8f), m, rot);
            Box("trim", new Vector3(0, 3.05f, -.15f), new Vector3(w - .06f, .12f, .14f), m, rot);
            for (float y = .35f; y + 1.5f < h; y += y < 1 ? 3.1f : 2.2f)
                for (float x = -w / 2 + 1.1f; x < w / 2 - .6f; x += 1.9f)
                {
                    bool ground = y < 1;
                    float wh = ground ? 2.2f : 1.2f, ww = ground ? 1.4f : 1f;
                    var c = new Vector3(x, y + wh / 2, -.19f);
                    Box(rnd.NextDouble() < .65 ? "lit" : "glass", c, new Vector3(ww, wh, .02f), m, rot);
                    Box("dark", c, new Vector3(.05f, wh, .05f), m, rot);
                    Box("trim", c + Vector3.down * (wh / 2), new Vector3(ww + .16f, .08f, .14f), m, rot);
                    Box("trim", c + Vector3.up * (wh / 2), new Vector3(ww + .16f, .08f, .1f), m, rot);
                }
        }

        static void Car(GameObject root, Vector3 at, int colour)
        {
            string paint = new[] { "paintWhite", "paintBlue", "paintRed" }[colour];
            Func<Vector3, Vector3> m = p => at + p;
            Rounded(paint, new Vector3(0, .6f, 0), new Vector3(4.1f, .62f, 1.76f), .24f, m);
            // cabin narrows towards the roof
            Rounded("glass", new Vector3(-.2f, 1.08f, 0), new Vector3(2.4f, .52f, 1.62f), .2f, p =>
            {
                float k = Mathf.Clamp01((p.y - .82f) / .52f);
                return m(new Vector3(-.2f + (p.x + .2f) * (1 - .3f * k), p.y, p.z * (1 - .14f * k)));
            });
            Rounded(paint, new Vector3(-.24f, 1.34f, 0), new Vector3(1.6f, .11f, 1.38f), .05f, m);
            foreach (int sx in new[] { -1, 1 })
                foreach (int sz in new[] { -1, 1 })
                {
                    var hub = at + new Vector3(sx * 1.32f, .32f, sz * .79f);
                    var face = Quaternion.Euler(sz * 90, 0, 0);
                    Lathe("tyre", hub, face, 20, new[] { V(0, -.11f), V(.27f, -.11f), V(.32f, -.06f), V(.32f, .08f), V(.27f, .12f), V(.19f, .12f) });
                    Lathe("metal", hub, face, 20, new[] { V(.19f, .12f), V(.16f, .1f), V(.06f, .13f), V(0, .135f) });
                    Rounded(sx > 0 ? "lamp" : "tail", new Vector3(sx * 2.03f, .66f, sz * .56f), new Vector3(.08f, .14f, .34f), .035f, m);
                }
            Rounded("dark", new Vector3(0, .36f, 0), new Vector3(3.9f, .18f, 1.68f), .07f, m);
            Collide(root, "CarBody", at + new Vector3(0, .55f, 0), new Vector3(4.15f, .9f, 1.84f));
            Collide(root, "CarCabin", at + new Vector3(-.2f, 1.2f, 0), new Vector3(2.2f, .42f, 1.5f));
        }

        static void Palm(GameObject root, Random rnd, Vector3 at)
        {
            float h = 4.2f + (float)rnd.NextDouble() * 1.2f;
            var prof = new List<Vector2> { V(.24f, 0) };
            for (int i = 1; i <= 16; i++) { float y = h * i / 16, r = Mathf.Lerp(.19f, .12f, i / 16f); prof.Add(V(r, y - .06f)); prof.Add(V(r + .025f, y)); }
            prof.Add(V(0, h + .1f));
            Lathe("trunk", at, Quaternion.identity, 10, prof.ToArray());
            var top = at + Vector3.up * h;
            for (int f = 0; f < 11; f++) Frond(top, f * 33 + rnd.Next(20), f % 2 == 0 ? .9f : .45f, 2f + (float)rnd.NextDouble() * .4f);
            Rounded("trunk", top, new Vector3(.4f, .45f, .4f), .18f);
            Rounded("soil", at + Vector3.up * .01f, new Vector3(.75f, .03f, .75f), .012f);
            Collide(root, "PalmTrunk", at + Vector3.up * (h / 2), new Vector3(.45f, h, .45f));
        }

        static void Frond(Vector3 top, float yaw, float lift, float length)
        {
            var q = Quaternion.Euler(0, yaw, 0);
            Func<float, Vector3> spine = s => top + q * new Vector3(0, lift * s * 2 - (lift + .7f) * s * s * 1.6f, length * s);
            const int steps = 12;
            foreach (int side in new[] { -1, 1 })
                for (int i = 0; i < steps; i++) // separate leaflets give a jagged edge
                {
                    float s = (float)i / steps, e = (i + .8f) / steps;
                    var a = spine(s); var b = spine(e);
                    var tip = spine(Mathf.Min(1, e + .08f)) + q * new Vector3(side * (.5f * Mathf.Sin(Mathf.PI * (s * .85f + .1f))), -.14f, 0);
                    var nrm = Vector3.Cross(b - a, tip - a).normalized; if (nrm.y < 0) nrm = -nrm;
                    var p = Get("leaf");
                    foreach (var d in new[] { nrm, -nrm })
                        Tri(p, Add(p, a, d, V(0, s)), Add(p, b, d, V(0, e)), Add(p, tip, d, V(1, e)));
                }
        }

        static void Lamp(GameObject root, Vector3 at, int toRoad)
        {
            Lathe("dark", at, Quaternion.identity, 12, new[] { V(.14f, 0), V(.13f, .25f), V(.07f, .32f), V(.055f, 3.7f), V(0, 3.72f) });
            Rounded("dark", at + new Vector3(0, 3.68f, toRoad * .32f), new Vector3(.07f, .07f, .7f), .03f);
            Rounded("dark", at + new Vector3(0, 3.66f, toRoad * .68f), new Vector3(.34f, .13f, .4f), .06f);
            Rounded("lamp", at + new Vector3(0, 3.58f, toRoad * .68f), new Vector3(.26f, .07f, .3f), .03f);
            Collide(root, "LampPost", at + Vector3.up * 1.9f, new Vector3(.28f, 3.8f, .28f));
        }

        // ---------------- materials ----------------

        static void MakeMaterials()
        {
            Mat("paving", new Color(.62f, .57f, .51f), .15f, 0, "paving", .8f);
            Mat("kerb", new Color(.70f, .68f, .64f), .15f);
            Mat("asphalt", new Color(.17f, .17f, .18f), .12f, 0, "asphalt", .5f);
            Mat("line", new Color(.78f, .76f, .70f), .2f);
            Mat("sand", new Color(.76f, .62f, .46f), .1f, 0, "plaster", .5f);
            Mat("clay", new Color(.66f, .43f, .33f), .1f, 0, "plaster", .5f);
            Mat("cream", new Color(.83f, .77f, .66f), .1f, 0, "plaster", .5f);
            Mat("trim", new Color(.88f, .85f, .79f), .2f);
            Mat("glass", new Color(.07f, .10f, .14f), .92f, .2f);
            Mat("lit", new Color(.55f, .40f, .22f), .6f, 0, null, 1, new Color(1.5f, .95f, .45f));
            Mat("lamp", new Color(.9f, .85f, .7f), .5f, 0, null, 1, new Color(2.6f, 1.8f, .9f));
            Mat("tail", new Color(.4f, .03f, .02f), .7f, 0, null, 1, new Color(.5f, .02f, 0));
            Mat("dark", new Color(.07f, .07f, .08f), .4f, .3f);
            Mat("tyre", new Color(.035f, .035f, .035f), .2f);
            Mat("metal", new Color(.65f, .66f, .68f), .7f, .9f);
            Mat("paintWhite", new Color(.82f, .82f, .80f), .85f, .1f);
            Mat("paintBlue", new Color(.09f, .22f, .38f), .85f, .3f);
            Mat("paintRed", new Color(.45f, .07f, .06f), .85f, .3f);
            Mat("trunk", new Color(.36f, .26f, .17f), .08f);
            Mat("leaf", new Color(.17f, .33f, .13f), .25f);
            Mat("soil", new Color(.20f, .13f, .08f), .05f);
        }

        static void Mat(string name, Color c, float smooth, float metal = 0, string tex = null, float scale = 1, Color emit = default)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Street_" + name, enableInstancing = true };
            var t = tex == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/" + tex + "_c.png");
            if (t != null)
            {
                m.SetTexture("_BaseMap", t);
                m.SetTextureScale("_BaseMap", new Vector2(scale, scale));
                c = Color.Lerp(c, Color.white, .5f);
            }
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            if (emit.maxColorComponent > 0)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emit);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            mats[name] = m;
        }

        // ---------------- meshes ----------------

        static Vector2 V(float x, float y) => new Vector2(x, y);
        static Part Get(string mat) { if (!parts.TryGetValue(mat, out var p)) parts[mat] = p = new Part(); return p; }

        static int Add(Part p, Vector3 v, Vector3 n, Vector2 uv) { p.v.Add(v); p.n.Add(n); p.uv.Add(uv); return p.v.Count - 1; }

        /// <summary>Winds the triangle so its front agrees with the vertex normals.</summary>
        static void Tri(Part p, int a, int b, int c)
        {
            var face = Vector3.Cross(p.v[b] - p.v[a], p.v[c] - p.v[a]);
            if (face.sqrMagnitude < 1e-12f) return;
            if (Vector3.Dot(face, p.n[a] + p.n[b] + p.n[c]) < 0) { int x = b; b = c; c = x; }
            p.t.Add(a); p.t.Add(b); p.t.Add(c);
        }

        static void Box(string mat, Vector3 centre, Vector3 size, Func<Vector3, Vector3> map = null, Quaternion? rot = null)
        {
            var p = Get(mat); var h = size / 2; var q = rot ?? Quaternion.identity;
            for (int axis = 0; axis < 3; axis++)
                foreach (int s in new[] { -1, 1 })
                {
                    var n = Vector3.zero; n[axis] = s;
                    int u = (axis + 1) % 3, w = (axis + 2) % 3, start = p.v.Count;
                    for (int i = 0; i < 4; i++)
                    {
                        var v = Vector3.zero; v[axis] = s * h[axis];
                        v[u] = (i & 1) == 0 ? -h[u] : h[u]; v[w] = i < 2 ? -h[w] : h[w];
                        var at = centre + v;
                        Add(p, map == null ? at : map(at), q * n, V(at[u], at[w]));
                    }
                    Tri(p, start, start + 1, start + 3); Tri(p, start, start + 3, start + 2);
                }
        }

        static void Rounded(string mat, Vector3 centre, Vector3 size, float r, Func<Vector3, Vector3> map = null)
        {
            var p = Get(mat); var h = size / 2;
            r = Mathf.Min(r, Mathf.Min(h.x, Mathf.Min(h.y, h.z)));
            Func<int, int, float> at = (i, a) =>
            {
                float e = h[a];
                return i == 0 ? -e : i == 1 ? -e + r * .4f : i == 2 ? -e + r : i == 3 ? e - r : i == 4 ? e - r * .4f : e;
            };
            for (int axis = 0; axis < 3; axis++)
                foreach (int s in new[] { -1, 1 })
                {
                    int u = (axis + 1) % 3, w = (axis + 2) % 3, start = p.v.Count;
                    for (int j = 0; j < 6; j++)
                        for (int i = 0; i < 6; i++)
                        {
                            var v = Vector3.zero; v[axis] = s * h[axis]; v[u] = at(i, u); v[w] = at(j, w);
                            var core = new Vector3(Mathf.Clamp(v.x, r - h.x, h.x - r), Mathf.Clamp(v.y, r - h.y, h.y - r), Mathf.Clamp(v.z, r - h.z, h.z - r));
                            var n = (v - core).normalized;
                            var pos = centre + core + n * r;
                            Add(p, map == null ? pos : map(pos), n, V(pos[u], pos[w]));
                        }
                    for (int j = 0; j < 5; j++)
                        for (int i = 0; i < 5; i++)
                        {
                            int a = start + j * 6 + i;
                            Tri(p, a, a + 1, a + 7); Tri(p, a, a + 7, a + 6);
                        }
                }
        }

        /// <summary>Surface of revolution about local y; profile points are (radius, height).</summary>
        static void Lathe(string mat, Vector3 at, Quaternion rot, int sides, Vector2[] prof)
        {
            var p = Get(mat);
            for (int k = 0; k + 1 < prof.Length; k++)
            {
                var d = prof[k + 1] - prof[k];
                var n2 = V(d.y, -d.x).normalized;
                int start = p.v.Count;
                for (int i = 0; i <= sides; i++)
                {
                    float a = i * Mathf.PI * 2 / sides;
                    var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    var n = rot * (dir * n2.x + Vector3.up * n2.y);
                    for (int e = 0; e < 2; e++)
                        Add(p, at + rot * (dir * prof[k + e].x + Vector3.up * prof[k + e].y), n, V((float)i / sides, prof[k + e].y));
                }
                for (int i = 0; i < sides; i++)
                {
                    int a = start + i * 2;
                    Tri(p, a, a + 1, a + 3); Tri(p, a, a + 3, a + 2);
                }
            }
        }

        static BoxCollider Collide(GameObject root, string name, Vector3 centre, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform);
            go.transform.position = centre;
            go.isStatic = true;
            var c = go.AddComponent<BoxCollider>();
            c.size = size;
            return c;
        }

        static void Flush(GameObject root)
        {
            var baked = new HashSet<string> { "paving", "kerb", "asphalt", "sand", "clay", "cream", "trim" };
            foreach (var kv in parts)
            {
                var p = kv.Value;
                var mesh = new Mesh { name = "Street_" + kv.Key, indexFormat = p.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(p.v); mesh.SetNormals(p.n); mesh.SetUVs(0, p.uv); mesh.SetTriangles(p.t, 0);
                mesh.RecalculateTangents(); mesh.RecalculateBounds();
                triangles += p.t.Count / 3;
                var flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
                if (baked.Contains(kv.Key)) { Unwrapping.GenerateSecondaryUVSet(mesh); flags |= StaticEditorFlags.ContributeGI; }
                var go = new GameObject(mesh.name);
                go.transform.SetParent(root.transform);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mats[kv.Key];
                GameObjectUtility.SetStaticEditorFlags(go, flags);
            }
        }
    }
}
