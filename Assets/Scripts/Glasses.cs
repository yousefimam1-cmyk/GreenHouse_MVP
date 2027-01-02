using System.Collections.Generic;
using UnityEngine;

namespace UnityRoom
{
    /// <summary>24 invented frames, all made by code. Origin = nose bridge, looks to +z, arms to -z, 140 mm wide.</summary>
    public class Glasses : MonoBehaviour
    {
        public int design;
        public Transform armR, armL;   // +x and -x side
        [Range(0, 1)] public float fold;

        public static int Count => FrameGeo.Designs.Length;

        class Parts { public Mesh[] mesh = new Mesh[6]; public Material[][] mats = new Material[6][]; public Vector3 hinge; }
        static readonly Dictionary<int, Parts> parts = new Dictionary<int, Parts>();
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static readonly Dictionary<int, Texture2D> shell = new Dictionary<int, Texture2D>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear() { parts.Clear(); mats.Clear(); shell.Clear(); }

        public static GameObject Build(int design)
        {
            design = ((design % Count) + Count) % Count;
            if (!parts.TryGetValue(design, out var p) || p.mesh[0] == null) parts[design] = p = Make(design);

            var root = new GameObject("Glasses " + design);
            var g = root.AddComponent<Glasses>();
            g.design = design;
            g.armR = Pivot(root.transform, "ArmR", p.hinge);
            g.armL = Pivot(root.transform, "ArmL", new Vector3(-p.hinge.x, p.hinge.y, p.hinge.z));
            var near = new Renderer[3]; var far = new Renderer[3];
            for (int i = 0; i < 3; i++)
            {
                var at = i == 0 ? root.transform : i == 1 ? g.armR : g.armL;
                near[i] = Show(at, "Near", p.mesh[i], p.mats[i], true);
                far[i] = Show(at, "Far", p.mesh[i + 3], p.mats[i + 3], false);
            }
            var lod = root.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(.05f, near), new LOD(.004f, far) });
            lod.RecalculateBounds();
            return root;
        }

        /// <summary>0 = arms open, 1 = arms folded behind the front.</summary>
        public static void SetFold(GameObject g, float t)
        {
            var me = g ? g.GetComponent<Glasses>() : null;
            if (!me) return;
            t = Mathf.Clamp01(t);
            me.fold = t;
            // one arm closes first and lies in front, the other rests on it
            float a = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t * 1.35f)), b = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t * 1.35f - .35f));
            me.armR.localRotation = Quaternion.Euler(0, FrameGeo.FoldR * a, 0);
            me.armL.localRotation = Quaternion.Euler(0, -FrameGeo.FoldL * b, 0);
        }

        static Transform Pivot(Transform root, string n, Vector3 at)
        {
            var t = new GameObject(n).transform;
            t.SetParent(root, false); t.localPosition = at;
            return t;
        }

        static Renderer Show(Transform at, string n, Mesh m, Material[] mat, bool shadow)
        {
            var o = new GameObject(n);
            o.transform.SetParent(at, false);
            o.AddComponent<MeshFilter>().sharedMesh = m;
            var r = o.AddComponent<MeshRenderer>();
            r.sharedMaterials = mat;
            r.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        static Parts Make(int i)
        {
            var p = new Parts();
            var d = FrameGeo.Designs[i];
            for (int lod = 0; lod < 2; lod++)
            {
                var geo = FrameGeo.Make(d, lod == 1);
                p.hinge = geo.hinge;
                for (int k = 0; k < 3; k++)
                {
                    var b = geo.part[k];
                    var m = new Mesh { name = "Frame" + i + "_" + lod + k };
                    m.SetVertices(b.v); m.SetNormals(b.n); m.SetUVs(0, b.uv);
                    var use = new List<int>();
                    for (int s = 0; s < b.tri.Length; s++) if (b.tri[s].Count > 0) use.Add(s);
                    m.subMeshCount = use.Count;
                    var mm = new Material[use.Count];
                    for (int s = 0; s < use.Count; s++) { m.SetTriangles(b.tri[use[s]], s, false); mm[s] = Mat(d, use[s]); }
                    m.RecalculateBounds();
                    if (Application.isPlaying) m.UploadMeshData(true);
                    p.mesh[lod * 3 + k] = m; p.mats[lod * 3 + k] = mm;
                }
            }
            return p;
        }

        static Material Mat(FrameGeo.Design d, int slot)
        {
            switch (slot)
            {
                case FrameGeo.Frame: return Solid(d.frame, d.metalFront);
                case FrameGeo.Arm: return Solid(d.arm, false);
                case FrameGeo.Metal: return Solid(d.metal, true);
                case FrameGeo.Pad: return Solid(new FrameGeo.Paint(.86f, .84f, .8f), false);
                default: return LensMat(d);
            }
        }

        static Material Solid(FrameGeo.Paint c, bool metal)
        {
            string key = c.r + "," + c.g + "," + c.b + "," + c.shell + metal;
            if (mats.TryGetValue(key, out var m) && m) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Frame " + key, enableInstancing = true };
            m.SetColor("_BaseColor", c.shell > 0 ? Color.white : new Color(c.r, c.g, c.b));
            if (c.shell > 0) m.SetTexture("_BaseMap", Shell(c.shell));
            m.SetFloat("_Metallic", metal ? 1 : 0);
            m.SetFloat("_Smoothness", metal ? .8f : .88f);
            return mats[key] = m;
        }

        static Material LensMat(FrameGeo.Design d)
        {
            var c = d.lens;
            string key = "lens" + c.r + "," + c.g + "," + c.b + "," + c.a + "," + d.fade;
            if (mats.TryGetValue(key, out var m) && m) return m;
            var tint = new Color(c.r, c.g, c.b, c.a);
            var s = Shader.Find("UnityRoom/Lens");
            if (s && s.isSupported)
            {
                m = new Material(s);
                m.SetColor("_TintColor", tint);
                m.SetFloat("_Gradient", d.fade);
            }
            else
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                m.SetColor("_BaseColor", tint);
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_ZWrite", 0); m.SetFloat("_Cull", 0);
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_Metallic", 0); m.SetFloat("_Smoothness", .96f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetShaderPassEnabled("ShadowCaster", false);
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            m.name = key; m.enableInstancing = true;
            return mats[key] = m;
        }

        static Texture2D Shell(int kind)
        {
            if (shell.TryGetValue(kind, out var t) && t) return t;
            const int S = 256;
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
            {
                var c = FrameGeo.ShellColor(kind, (x + .5f) / S, (y + .5f) / S);
                px[y * S + x] = new Color32((byte)(c.x * 255), (byte)(c.y * 255), (byte)(c.z * 255), 255);
            }
            t = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "Shell" + kind, wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            t.SetPixels32(px); t.Apply(true, Application.isPlaying);
            return shell[kind] = t;
        }
    }

    /// <summary>Pure maths: no Unity objects, so it can run outside the engine. Works in mm, gives metres.</summary>
    public static class FrameGeo
    {
        public const int Frame = 0, Arm = 1, Metal = 2, Pad = 3, Lens = 4;
        public const float FoldR = 89f, FoldL = 85f;
        const float HalfWidth = 70, Curve = 270, Tilt = .13f;   // face wrap radius, tilt (about 7.5 degrees)

        public struct Paint
        {
            public float r, g, b, a; public int shell;
            public Paint(float r, float g, float b, float a = 1) { this.r = r; this.g = g; this.b = b; this.a = a; shell = 0; }
            public static Paint Shell(int k) => new Paint(.3f, .15f, .06f) { shell = k };
        }

        public enum Rim { Full, Half, Brow, None }

        public class Design
        {
            public Rim rim; public bool metalFront, twoBars, pads, keyhole;
            public float a, b, nT, nB, taper, cat, cut, gap, w, depth;
            public Paint frame, arm, metal, lens; public float fade;
        }

        static readonly Paint Gold = new Paint(.83f, .62f, .32f), Rose = new Paint(.8f, .5f, .4f), Steel = new Paint(.62f, .63f, .65f),
            Gun = new Paint(.16f, .165f, .18f), Black = new Paint(.012f, .012f, .014f), Clear = new Paint(.93f, .97f, .98f, .04f),
            Grey = new Paint(.03f, .035f, .04f, .82f), Brown = new Paint(.13f, .06f, .025f, .8f), Green = new Paint(.03f, .07f, .045f, .8f),
            Blue = new Paint(.03f, .07f, .15f, .74f), Wine = new Paint(.16f, .02f, .035f), Navy = new Paint(.02f, .04f, .11f),
            Olive = new Paint(.09f, .1f, .04f), Sand = new Paint(.62f, .47f, .33f), Teal = new Paint(.01f, .13f, .13f), Milk = new Paint(.8f, .76f, .69f);

        // shape: half width, half height, squareness top/bottom, narrower below, lifted corner, nose cut
        static Design D(Rim rim, bool metal, float a, float b, float nT, float nB, float taper, float cat, float cut, float gap, float w,
            Paint frame, Paint arm, Paint hw, Paint lens, float fade = 0, bool pads = false, bool twoBars = false, bool keyhole = false)
            => new Design { rim = rim, metalFront = metal, a = a, b = b, nT = nT, nB = nB, taper = taper, cat = cat, cut = cut, gap = gap, w = w,
                depth = metal ? 2.1f : 4.2f, frame = frame, arm = arm, metal = hw, lens = lens, fade = fade, pads = pads || metal || rim == Rim.None || rim == Rim.Brow, twoBars = twoBars, keyhole = keyhole };

        public static readonly Design[] Designs =
        {
            // round
            D(Rim.Full, false, 23.5f, 22, 2.1f, 2.1f, .02f, 0, 1, 20, 3.8f, Paint.Shell(1), Paint.Shell(1), Gold, Clear, keyhole: true),
            D(Rim.Full, true, 24, 22.5f, 2, 2, 0, 0, 1, 20, 1.5f, Gold, Paint.Shell(1), Gold, Clear),
            D(Rim.Full, false, 24, 22.5f, 2.2f, 2.1f, .03f, 0, 1, 20, 4.4f, Black, Black, Steel, Green, keyhole: true),
            D(Rim.Full, true, 23, 21.5f, 2.3f, 2.1f, .03f, 0, 1, 21, 1.4f, Gun, Black, Gun, Blue),
            // square
            D(Rim.Full, false, 26, 17, 6, 4.4f, .07f, .5f, 2, 18, 4.2f, Black, Black, Steel, Clear),
            D(Rim.Full, false, 26, 18.5f, 5.5f, 4, .09f, 1, 2, 18, 5, Paint.Shell(1), Paint.Shell(1), Gold, Brown, .5f),
            D(Rim.Full, true, 26, 16.5f, 6.5f, 5, .05f, 0, 2, 18, 1.6f, Steel, Navy, Steel, Clear),
            D(Rim.Full, false, 25, 16.5f, 4.6f, 3.4f, .08f, .6f, 2, 19, 3.8f, Navy, Navy, Steel, Clear, pads: true),
            D(Rim.Full, false, 25.5f, 19.5f, 3.4f, 2.7f, .08f, .8f, 2, 18, 4, Olive, Paint.Shell(3), Gold, Clear, keyhole: true),
            // cat-eye
            D(Rim.Full, false, 23.5f, 17, 3, 2.3f, .1f, 7.5f, 2, 18, 4, Wine, Wine, Gold, Clear),
            D(Rim.Full, false, 23.5f, 18, 3.3f, 2.3f, .11f, 8.5f, 2, 18, 4.8f, Black, Black, Gold, Grey, .5f),
            D(Rim.Full, false, 23.5f, 18, 2.9f, 2.3f, .1f, 7, 2, 18, 4.2f, Paint.Shell(2), Paint.Shell(2), Gold, Brown, .6f),
            D(Rim.Full, true, 24, 18, 2.9f, 2.2f, .09f, 7.5f, 2, 19, 1.6f, Rose, Milk, Rose, Clear),
            // aviator
            D(Rim.Full, true, 27, 23, 2.7f, 2.2f, .06f, 0, 8, 15, 1.5f, Gold, Black, Gold, Green, twoBars: true),
            D(Rim.Full, true, 26.5f, 22, 2.9f, 2.2f, .06f, 0, 7, 16, 1.5f, Gun, Black, Gun, Grey, .5f, twoBars: true),
            D(Rim.Full, true, 26, 21, 2.9f, 2.3f, .05f, 0, 6, 17, 1.4f, Steel, Gun, Steel, Clear, twoBars: true),
            D(Rim.Full, false, 26.5f, 21.5f, 3, 2.2f, .07f, 0, 6.5f, 15, 3.6f, Paint.Shell(3), Paint.Shell(3), Gold, Brown, .5f, twoBars: true),
            // rimless
            D(Rim.None, true, 26, 17, 3.4f, 3, .04f, 0, 2, 18, 0, Gold, Paint.Shell(1), Gold, Clear),
            D(Rim.None, true, 25, 19, 2.3f, 2.2f, .03f, 0, 2, 19, 0, Steel, Gun, Steel, Clear),
            D(Rim.None, true, 26, 20.5f, 3, 2.4f, .07f, 2.5f, 3, 18, 0, Rose, Milk, Rose, Brown, .8f),
            // half-rim
            D(Rim.Half, true, 26, 16, 5.5f, 3.4f, .07f, 0, 2, 18, 2, Gun, Black, Gun, Clear),
            D(Rim.Half, false, 25.5f, 17.5f, 3.8f, 2.7f, .08f, 1, 2, 18, 4.2f, Teal, Teal, Steel, Clear, pads: true),
            D(Rim.Brow, false, 25, 20, 3.1f, 2.3f, .07f, 1, 2.5f, 19, 5, Black, Black, Gold, Clear),
            D(Rim.Brow, false, 25, 20.5f, 3, 2.3f, .07f, 1, 2.5f, 19, 5, Paint.Shell(2), Paint.Shell(2), Gold, Green),
        };

        public class Buf
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int>[] tri = { new List<int>(), new List<int>(), new List<int>(), new List<int>(), new List<int>() };
            public bool front; public float side = 1;   // front parts get wrap and tilt; side -1 mirrors x

            public int Add(Vector3 p, Vector3 m, bool own = false, Vector2 t = default)
            {
                if (!own) t = front ? new Vector2((p.x * side + p.z * .6f) / 46f, p.y / 46f) : new Vector2(p.z / 46f, (p.y + p.x * .6f) / 46f);
                if (front) { m = new Vector3(m.x + p.x / Curve * m.z, m.y - Tilt * m.z, m.z); p = Warp(p); }
                p.x *= side; m.x *= side;
                v.Add(p * .001f); n.Add(m.normalized); uv.Add(t);
                return v.Count - 1;
            }
            public void Tri(int s, int a, int b, int c)
            {
                var g = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
                if (g.sqrMagnitude < 1e-18f) return;
                tri[s].Add(a);
                if (Vector3.Dot(g, n[a] + n[b] + n[c]) >= 0) { tri[s].Add(b); tri[s].Add(c); } else { tri[s].Add(c); tri[s].Add(b); }
            }
            public void Quad(int s, int a, int b, int c, int d) { Tri(s, a, b, c); Tri(s, a, c, d); }
        }

        public class Result { public Buf[] part = { new Buf { front = true }, new Buf(), new Buf { side = -1 } }; public Vector3 hinge; }

        static Vector3 Warp(Vector3 p) => new Vector3(p.x, p.y, p.z - p.x * p.x / (2 * Curve) + Tilt * p.y);

        // ---- sweeps: a rounded box section, hx along S, hy along U, edge radius r, k points per corner ----
        static int Ring(Buf b, Vector3 c, Vector3 S, Vector3 U, float hx, float hy, float r, int k)
        {
            r = Mathf.Min(r, Mathf.Min(hx, hy));
            int first = b.v.Count;
            for (int q = 0; q < 4; q++) for (int i = 0; i < k; i++)
            {
                float t = (q + (k == 1 ? .5f : i / (k - 1f))) * Mathf.PI / 2, cs = Mathf.Cos(t), sn = Mathf.Sin(t);
                float sx = q == 0 || q == 3 ? 1 : -1, sy = q < 2 ? 1 : -1;
                b.Add(c + S * (sx * (hx - r) + r * cs) + U * (sy * (hy - r) + r * sn), S * cs + U * sn);
            }
            return first;
        }
        static void Join(Buf b, int s, int r0, int r1, int m)
        {
            for (int i = 0; i < m; i++) { int j = (i + 1) % m; b.Quad(s, r0 + i, r0 + j, r1 + j, r1 + i); }
        }
        static void Cap(Buf b, int s, int ring, int m, Vector3 dir)
        {
            // repeats the ring with a flat normal; the points are already in final space
            int f = b.v.Count; dir.x *= b.side; dir.Normalize();
            for (int i = 0; i < m; i++) { b.v.Add(b.v[ring + i]); b.n.Add(dir); b.uv.Add(b.uv[ring + i]); }
            for (int i = 1; i < m - 1; i++) b.Tri(s, f, f + i, f + i + 1);
        }
        static void Sweep(Buf b, int s, Vector3[] p, Vector3 up, System.Func<float, Vector2> half, float r, int k)
        {
            int prev = -1, m = 4 * k, first = -1; Vector3 T = default, T0 = default;
            for (int i = 0; i < p.Length; i++)
            {
                T = (p[Mathf.Min(i + 1, p.Length - 1)] - p[Mathf.Max(i - 1, 0)]).normalized;
                if (i == 0) T0 = T;
                var U = (up - T * Vector3.Dot(up, T)).normalized;
                var h = half(i / (p.Length - 1f));
                int ring = Ring(b, p[i], Vector3.Cross(U, T), U, h.x, h.y, r, k);
                if (prev >= 0) Join(b, s, prev, ring, m); else first = ring;
                prev = ring;
            }
            Cap(b, s, first, m, -T0); Cap(b, s, prev, m, T);
        }
        static Vector3[] Bez(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int n)
        {
            var p = new Vector3[n + 1];
            for (int i = 0; i <= n; i++) { float t = i / (float)n, u = 1 - t; p[i] = a * (u * u * u) + b * (3 * u * u * t) + c * (3 * u * t * t) + d * (t * t * t); }
            return p;
        }
        static void Ball(Buf b, int s, Vector3 c, Vector3 X, Vector3 Y, Vector3 Z, int nu, int nv)
        {
            int f = b.v.Count; float lx = X.sqrMagnitude, ly = Y.sqrMagnitude, lz = Z.sqrMagnitude;
            for (int j = 0; j <= nv; j++) for (int i = 0; i < nu; i++)
            {
                float t = Mathf.PI * j / nv, q = 2 * Mathf.PI * i / nu, x = Mathf.Sin(t) * Mathf.Cos(q), y = Mathf.Cos(t), z = Mathf.Sin(t) * Mathf.Sin(q);
                b.Add(c + X * x + Y * y + Z * z, X * (x / lx) + Y * (y / ly) + Z * (z / lz));
            }
            for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++)
            {
                int k = (i + 1) % nu, a = f + j * nu, e = a + nu;
                b.Quad(s, a + i, a + k, e + k, e + i);
            }
        }

        // ---- lens outline, +x side, counter clockwise from the temple ----
        static Vector2 Raw(Design d, float t)
        {
            float c = Mathf.Cos(t), s = Mathf.Sin(t), e = 2 / (s >= 0 ? d.nT : d.nB);
            float x = (c < 0 ? -1 : 1) * Mathf.Pow(Mathf.Abs(c), e), y = (s < 0 ? -1 : 1) * Mathf.Pow(Mathf.Abs(s), e);
            float px = d.a * x * (1 + d.taper * y), py = d.b * y;
            float o = Mathf.Clamp01((x + .25f) / 1.25f), hi = Mathf.Clamp01((y + .6f) / 1.6f);
            py += d.cat * (o * o * o * hi - .45f * (1 - o) * hi * Mathf.Clamp01(y)); px += d.cat * .6f * o * o * hi * hi;
            float lo = Mathf.Clamp01((.45f - y) / 1.45f), inn = Mathf.Clamp01((.55f - x) / 1.55f);
            px += d.cut * inn * lo * (1.55f - .55f * lo);
            return new Vector2(px + d.gap / 2 + d.a, py - 5);
        }
        static void Outline(Design d, int n, out Vector2[] p, out Vector2[] o)
        {
            const int M = 720;
            var q = new Vector2[M + 1]; var len = new float[M + 1];
            for (int i = 0; i <= M; i++) { q[i] = Raw(d, 2 * Mathf.PI * i / M); if (i > 0) len[i] = len[i - 1] + (q[i] - q[i - 1]).magnitude; }
            p = new Vector2[n]; o = new Vector2[n];
            for (int i = 0, j = 0; i < n; i++)
            {
                float l = len[M] * i / n;
                while (len[j + 1] < l) j++;
                p[i] = Vector2.Lerp(q[j], q[j + 1], (l - len[j]) / Mathf.Max(1e-6f, len[j + 1] - len[j]));
            }
            for (int i = 0; i < n; i++) { var t = p[(i + 1) % n] - p[(i + n - 1) % n]; o[i] = new Vector2(t.y, -t.x).normalized; }
        }
        static float EdgeX(Vector2[] p, float y, bool nose)
        {
            float best = nose ? 1e9f : -1e9f;
            for (int i = 0; i < p.Length; i++)
            {
                var a = p[i]; var b = p[(i + 1) % p.Length];
                if ((a.y - y) * (b.y - y) > 0 || Mathf.Abs(a.y - b.y) < 1e-5f) continue;
                float x = Mathf.Lerp(a.x, b.x, (y - a.y) / (b.y - a.y));
                best = nose ? Mathf.Min(best, x) : Mathf.Max(best, x);
            }
            return best;
        }

        public static Result Make(Design d, bool far)
        {
            var res = new Result(); var f = res.part[0];
            bool plastic = !d.metalFront, rimless = d.rim == Rim.None;
            int n = far ? (d.rim == Rim.Brow ? 17 : 19) : 60, k = far ? 1 : plastic ? 3 : 2, kw = far ? 1 : 2;
            Outline(d, n, out var p, out var o);
            float top = d.b * .5f - 5 + d.cat * .75f;                       // height of the hinge
            float yb = rimless ? 0 : d.twoBars ? -1.5f : 1.5f;              // height of the bridge
            float z0 = plastic ? 0 : .3f, edgeT = 1.8f;

            for (int side = 1; side >= -1; side -= 2)
            {
                f.side = side;
                // rim
                if (!rimless)
                {
                    bool part = d.rim != Rim.Full;
                    int from = 0, to = n;
                    if (part) { float cut = -5 - d.b * .12f; while (p[(from + n - 1) % n].y > cut) from--; to = 0; while (p[to + 1].y > cut || to < n / 4) to++; }
                    int prev = -1, first = -1;
                    for (int i = from; i <= to; i++)
                    {
                        if (!part && i == n) { Join(f, Frame, prev, first, 4 * k); break; }
                        int j = (i + n) % n; var N = new Vector3(o[j].x, o[j].y, 0);
                        float up = Mathf.Max(0, N.y), w = d.w * (plastic ? .9f + .28f * up * up + .12f * Mathf.Abs(N.x) : 1), dep = d.depth;
                        if (part) { float e = Mathf.Min(i - from, to - i) / (n * .14f); w *= Mathf.Lerp(.45f, 1, e); }
                        int ring = Ring(f, new Vector3(p[j].x, p[j].y, z0) + N * (w / 2 - .5f), N, Vector3.forward, w / 2, dep / 2, plastic ? .95f : 1, k);
                        if (prev >= 0) Join(f, Frame, prev, ring, 4 * k); else first = ring;
                        prev = ring;
                    }
                    if (part) { Cap(f, Frame, first, 4 * k, Vector3.down); Cap(f, Frame, prev, 4 * k, Vector3.down); }
                    if (d.rim == Rim.Brow)   // thin metal rim under the brow
                    {
                        int pr = -1;
                        for (int i = to - 2; i <= from + n + 2; i++)
                        {
                            int j = i % n; var N = new Vector3(o[j].x, o[j].y, 0);
                            int ring = Ring(f, new Vector3(p[j].x, p[j].y, 0) + N * .3f, N, Vector3.forward, .7f, 1.05f, .7f, kw);
                            if (pr >= 0) Join(f, Metal, pr, ring, 4 * kw);
                            pr = ring;
                        }
                    }
                }
                LensMesh(f, d, p, o, z0, edgeT, far);

                // end piece: from the rim round the corner to the hinge
                float hw = plastic ? 1.75f : .8f, ex = EdgeX(p, top, false), hx = HalfWidth - hw, ze = -5.5f;
                float ey = plastic ? 4.6f : 1.9f;
                if (rimless) ex -= 4.5f;
                float zs = rimless ? LensZ(d, .85f) + .9f : z0;
                var ep = Bez(new Vector3(ex + (plastic ? .8f : 0), top, zs), new Vector3(Mathf.Lerp(ex, hx, .75f), top, zs), new Vector3(hx, top, plastic ? .6f : .4f), new Vector3(hx, top, ze), far ? 3 : 9);
                Sweep(f, Frame, ep, Vector3.up, t => new Vector2(plastic ? Mathf.Lerp(d.depth / 2 - .05f, hw, t) : hw, Mathf.Lerp(ey, plastic ? 3.7f : 1.5f, t)), plastic ? .95f : .6f, k);
                if (!far && rimless) Screw(f, new Vector3(ex + 1.2f, top, zs + .6f));
                if (!far && plastic) { Screw(f, new Vector3(Mathf.Max(ex + 3, 62.5f), top + 1.5f, d.depth / 2 - .25f), .75f); Screw(f, new Vector3(Mathf.Max(ex + 3, 62.5f), top - 1.5f, d.depth / 2 - .25f), .75f); }

                // nose pads
                if (!far)
                {
                    if (d.pads)
                    {
                        float py = -8.5f, nx = EdgeX(p, py + 3, true), padx = Mathf.Min(nx - 1.2f, 8.6f);
                        var pad = new Vector3(padx, py, -7.2f);
                        Sweep(f, Metal, Bez(new Vector3(nx + .2f, py + 3.5f, z0 - .6f), new Vector3(nx + .8f, py + 5.5f, -4.5f), new Vector3(padx + 3.4f, py + 2.5f, -8.5f), pad + new Vector3(.9f, 0, -.2f), 7), Vector3.up, t => new Vector2(.42f, .42f), .42f, 2);
                        var A = new Vector3(.3f, 1, .12f).normalized; A.x = -A.x;   // long axis, tops closer together
                        A = new Vector3(-.26f, .95f, .15f).normalized;
                        var C = new Vector3(.72f, .18f, .66f); C = (C - A * Vector3.Dot(A, C)).normalized; var B = Vector3.Cross(A, C);
                        Ball(f, Pad, pad, C * 1.25f, A * 6.6f, B * 3.5f, 10, 6);
                    }
                    else
                    {
                        float nx = EdgeX(p, -9, true);   // moulded pad, part of the acetate
                        Ball(f, Frame, new Vector3(nx - d.w * .25f, -9, -2.6f), new Vector3(1.9f, .2f, .6f), new Vector3(1.1f, 7, .3f), new Vector3(-.8f, 0, 3f), 10, 6);
                    }
                }
            }
            f.side = 1;
            Bridge(f, d, p, yb, z0, plastic, rimless, far, k);

            // arms, in hinge space, straight then down behind the ear
            float ah = plastic ? 1.75f : .8f;
            res.hinge = Warp(new Vector3(HalfWidth - 2 * ah, top, -5.5f)) * .001f;
            for (int a = 1; a < 3; a++) Temple(res.part[a], d, ah, plastic, far);
            return res;
        }

        static void Screw(Buf f, Vector3 c, float r = 1.1f) => Ball(f, Metal, c, new Vector3(r, 0, 0), new Vector3(0, r, 0), new Vector3(0, 0, .55f), 8, 4);

        static float LensZ(Design d, float rho) => 2.1f * (1 - rho * rho) + .5f;

        static void LensMesh(Buf f, Design d, Vector2[] p, Vector2[] o, float z0, float thick, bool far)
        {
            int n = p.Length; var c = Vector2.zero;
            foreach (var q in p) c += q / n;
            float[] rings = far ? new[] { 1f } : new[] { .55f, 1f };
            bool open = d.rim != Rim.Full;
            float lo = 1e9f, hi = -1e9f;
            foreach (var q in p) { lo = Mathf.Min(lo, q.y); hi = Mathf.Max(hi, q.y); }
            {   // one curved sheet: the lens shader draws both sides; uv.y = 1 at the top for the sun gradient
                const float sg = 1; float off = z0;
                int mid = f.Add(new Vector3(c.x, c.y, LensZ(d, 0) + off), new Vector3(0, 0, sg), true, new Vector2(.5f, (c.y - lo) / (hi - lo)));
                int prev = -1;
                foreach (float r in rings)
                {
                    int ring = f.v.Count;
                    for (int i = 0; i < n; i++)
                    {
                        var v = p[i] - c; float l = v.magnitude; var q = c + v * r;
                        float g = 4.2f * r / l;
                        f.Add(new Vector3(q.x, q.y, LensZ(d, r) + off), new Vector3(v.x / l * g, v.y / l * g, 1) * sg, true,
                            new Vector2(.5f + v.x * r / (2.2f * d.a), (q.y - lo) / (hi - lo)));
                    }
                    for (int i = 0; i < n; i++)
                    {
                        int j = (i + 1) % n;
                        if (prev < 0) f.Tri(Lens, mid, ring + i, ring + j); else f.Quad(Lens, prev + i, prev + j, ring + j, ring + i);
                    }
                    prev = ring;
                }
            }
            if (!open || far) return;
            int e0 = f.v.Count;   // polished edge, seen on rimless and half-rim frames
            for (int i = 0; i < n; i++) for (int s = 0; s < 2; s++)
                f.Add(new Vector3(p[i].x, p[i].y, LensZ(d, 1) + z0 - s * thick), new Vector3(o[i].x, o[i].y, 0), true, new Vector2(.5f, (p[i].y - lo) / (hi - lo)));
            for (int i = 0; i < n; i++) { int j = (i + 1) % n; f.Quad(Lens, e0 + 2 * i, e0 + 2 * j, e0 + 2 * j + 1, e0 + 2 * i + 1); }
        }

        static void Bridge(Buf f, Design d, Vector2[] p, float yb, float z0, bool plastic, bool rimless, bool far, int k)
        {
            int n = far ? 2 : 12;
            bool solid = plastic && d.rim != Rim.Brow;
            if (solid)
            {
                float y = d.keyhole ? 3.2f : 2.4f, x = EdgeX(p, y, true) + .2f, h = d.keyhole ? 2.7f : 3.3f;
                if (d.twoBars) { y = -1; x = EdgeX(p, y, true); h = 1.9f; }
                float arch = d.twoBars ? .6f : 1.5f;
                var q = new Vector3[n + 1];
                for (int i = 0; i <= n; i++) { float t = 2f * i / n - 1; q[i] = new Vector3(x * t, y + arch * (1 - t * t), .5f * (1 - t * t)); }
                // grows towards the rims, like one cut piece
                Sweep(f, Frame, q, Vector3.up, t => { float e = Mathf.Abs(2 * t - 1); return new Vector2(d.depth / 2 - .08f, h + 3.2f * e * e * e); }, .95f, k);
            }
            else
            {
                float x = EdgeX(p, yb, true), zs = z0;
                if (rimless) { x += 4; zs = LensZ(d, .85f) + .9f; }
                var q = Bez(new Vector3(-x, yb, zs), new Vector3(-x * .45f, yb + 3.4f, zs + 1.6f), new Vector3(x * .45f, yb + 3.4f, zs + 1.6f), new Vector3(x, yb, zs), far ? 3 : 14);
                int s = d.rim == Rim.Brow ? Metal : Frame;
                Sweep(f, s, q, Vector3.up, t => new Vector2(.85f, 1.15f), .8f, far ? 1 : 3);
                if (rimless && !far) for (int a = -1; a < 2; a += 2) Screw(f, new Vector3(a * (x - .8f), yb, zs + .6f));
            }
            if (d.twoBars)   // brow bar
            {
                float y = d.b * .74f - 5, x = EdgeX(p, y, true);
                var q = Bez(new Vector3(-x, y, z0), new Vector3(-x * .5f, y + 1.3f, z0 + .8f), new Vector3(x * .5f, y + 1.3f, z0 + .8f), new Vector3(x, y, z0), far ? 2 : 10);
                Sweep(f, Frame, q, Vector3.up, t => plastic ? new Vector2(1.7f, 1.8f) : new Vector2(.8f, .95f), plastic ? .9f : .8f, k);
            }
        }

        static void Temple(Buf b, Design d, float hw, bool plastic, bool far)
        {
            const float L = 142, bend = 90;
            int fine = 142; var line = new Vector3[fine + 1]; var at = new Vector3(hw, 0, 0);
            for (int i = 0; i <= fine; i++)
            {
                line[i] = at; float s = i * L / fine, u = Mathf.Clamp01((s - bend) / 32), ang = 46 * Mathf.Deg2Rad * u * u * (3 - 2 * u);
                at += new Vector3(-.05f * s / L - .06f * u, -Mathf.Sin(ang), -Mathf.Cos(ang)) * (L / fine);
            }
            Vector3[] Cut(float s0, float s1, int m)
            {
                var q = new Vector3[m + 1];
                for (int i = 0; i <= m; i++)
                {
                    float s = Mathf.Lerp(s0, s1, i / (float)m) * fine / L; int j = Mathf.Min((int)s, fine - 1);
                    q[i] = Vector3.Lerp(line[j], line[j + 1], s - j);
                }
                return q;
            }
            float Round(float s) => Mathf.Sqrt(Mathf.Clamp01(1 - Mathf.Pow(Mathf.Clamp01((s - (L - 5)) / 5.2f), 2)));   // round tip
            if (plastic)
            {
                Vector2 H(float s)
                {
                    float e = Round(s), h = Mathf.Lerp(3.7f, 2.5f, Mathf.SmoothStep(0, 1, s / 70)) + 1.1f * Mathf.SmoothStep(0, 1, (s - 92) / 36);
                    return new Vector2(Mathf.Lerp(hw, 1.35f, s / 60) * Mathf.Lerp(.6f, 1, e), h * e);
                }
                if (far) Sweep(b, Arm, Cut(0, L, 7), Vector3.up, t => H(t * L * .985f), .6f, 1);
                else { Sweep(b, Arm, Cut(0, L - 6, 18), Vector3.up, t => H(t * (L - 6)), .95f, 3); Sweep(b, Arm, Cut(L - 6, L, 4), Vector3.up, t => H(L - 6 + t * 6), .95f, 3); }
            }
            else
            {
                const float tip = 84;
                Sweep(b, Frame, Cut(0, tip + 4, far ? 2 : 14), Vector3.up, t => new Vector2(Mathf.Lerp(hw, .6f, t), Mathf.Lerp(1.5f, .8f, t)), .6f, far ? 1 : 2);
                Vector2 H(float s) { float e = Round(s), g = Mathf.SmoothStep(0, 1, (s - tip) / 44); return new Vector2(Mathf.Lerp(1.15f, 1.5f, g) * Mathf.Lerp(.6f, 1, e), Mathf.Lerp(1.3f, 2.9f, g) * e); }
                if (far) Sweep(b, Arm, Cut(tip, L, 5), Vector3.up, t => H(tip + t * (L - tip) * .985f), .6f, 1);
                else { Sweep(b, Arm, Cut(tip, L - 6, 12), Vector3.up, t => H(tip + t * (L - 6 - tip)), 1, 3); Sweep(b, Arm, Cut(L - 6, L, 4), Vector3.up, t => H(L - 6 + t * 6), 1, 3); }
            }
            if (far) return;
            // hinge: barrel on the turning line, with its plate on the arm
            float hh = plastic ? 2.9f : 1.7f;
            Sweep(b, Metal, new[] { new Vector3(-.5f, -hh, 0), new Vector3(-.5f, hh, 0) }, Vector3.forward, t => new Vector2(1.15f, 1.15f), 1.15f, 3);
            Sweep(b, Metal, new[] { new Vector3(-.15f, 0, 0), new Vector3(-.1f, 0, -7) }, Vector3.up, t => new Vector2(.4f, hh * .62f), .3f, 2);
        }

        // ---- tortoise colour, repeats at 0..1 ----
        static float Hash(int x, int y, int s) { unchecked { uint h = (uint)(x * 374_761_393 + y * 668_265_263 + s * 1_274_126_177); h = (h ^ (h >> 13)) * 1_274_126_177u; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }
        static float Noise(float x, float y, int per, int s)
        {
            x *= per; y *= per; int i = (int)Mathf.Floor(x), j = (int)Mathf.Floor(y); float u = x - i, v = y - j;
            u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
            int W(int a) => ((a % per) + per) % per;
            return Mathf.Lerp(Mathf.Lerp(Hash(W(i), W(j), s), Hash(W(i + 1), W(j), s), u), Mathf.Lerp(Hash(W(i), W(j + 1), s), Hash(W(i + 1), W(j + 1), s), u), v);
        }
        public static Vector3 ShellColor(int kind, float x, float y)
        {
            float wx = x + .09f * (Noise(x, y, 4, 11) - .5f), wy = y + .09f * (Noise(x, y, 4, 23) - .5f);
            float v = .58f * Noise(wx, wy, 5, kind * 7) + .29f * Noise(wx, wy, 10, kind * 7 + 1) + .13f * Noise(wx, wy, 22, kind * 7 + 2);
            Vector3 light = kind == 2 ? new Vector3(.86f, .6f, .33f) : kind == 3 ? new Vector3(.5f, .33f, .17f) : new Vector3(.72f, .38f, .11f);
            Vector3 mid = kind == 2 ? new Vector3(.62f, .34f, .14f) : kind == 3 ? new Vector3(.27f, .15f, .08f) : new Vector3(.4f, .17f, .05f);
            Vector3 dark = kind == 2 ? new Vector3(.3f, .14f, .07f) : new Vector3(.085f, .04f, .025f);
            float a = Mathf.SmoothStep(0, 1, Mathf.Clamp01((v - .34f) / .14f)), c = Mathf.SmoothStep(0, 1, Mathf.Clamp01((v - .5f) / .16f));
            return Vector3.Lerp(Vector3.Lerp(dark, mid, a), light, c);
        }
    }
}
