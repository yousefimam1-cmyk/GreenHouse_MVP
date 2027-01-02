using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace UnityRoom
{
    /// <summary>A person: one skinned mesh per level of detail, looks to +z, feet on y = 0. Data: Resources/People, made by Assets/People/tools/body.py.</summary>
    public class Body : MonoBehaviour
    {
        public enum Kind { Man, Woman, Staff }

        public Kind Who { get; private set; }
        /// <summary>Where a pair of glasses sits: on the nose bridge, +z forward.</summary>
        public Transform Face { get; private set; }

        readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
        Transform[] lids; float next, blink = 2;

        /// <summary>hips spine chest neck head jaw, uarm farm hand fing tip thumb thigh shin foot + R/L, eye lid + R/L, face, ear + R/L, grip + R/L. Null when unknown.</summary>
        public Transform Bone(string name) => name != null && bones.TryGetValue(name, out var t) ? t : null;

        public static Body Create(Kind kind, int seed)
        {
            var r = new System.Random(seed * 7919 + (int)kind * 13 + 5);
            float R(float a, float b) => a + (b - a) * (float)r.NextDouble();
            string file = kind == Kind.Woman ? "woman" : kind == Kind.Staff ? "staff" : seed % 4 == 2 ? "casual" : "man";
            var d = Data.Get(file);
            var go = new GameObject(kind + " " + seed); var b = go.AddComponent<Body>(); b.Who = kind;
            float size = kind == Kind.Woman ? R(.955f, 1.02f) : R(.965f, 1.045f);
            var t = new Transform[d.names.Length];
            for (int i = 0; i < t.Length; i++)
            {
                t[i] = new GameObject(d.names[i]).transform; int p = d.parent[i];
                t[i].SetParent(p < 0 ? go.transform : t[p], false); t[i].localPosition = p < 0 ? d.rest[i] : d.rest[i] - d.rest[p];
                b.bones[d.names[i]] = t[i];
            }
            foreach (var a in d.anchors)
            {
                var x = new GameObject(a.Key).transform; x.SetParent(t[a.Value.Item1], false); x.localPosition = a.Value.Item2 - d.rest[a.Value.Item1];
                b.bones[a.Key] = x;
            }
            go.transform.localScale = Vector3.one * size;
            var head = b.Bone("head"); if (head) head.localScale = Vector3.one / size;    // heads hardly differ: the glasses keep fitting
            b.Face = b.Bone("face");
            b.lids = new[] { b.Bone("lidR"), b.Bone("lidL") };
            b.next = R(1, 4);

            bool beard = kind != Kind.Woman && r.Next(3) != 0;
            float tone = R(0, 1); var skin = Color.Lerp(new Color(1, .985f, .97f), new Color(.70f, .60f, .53f), tone * tone);
            var cloth = kind == Kind.Man ? (r.Next(5) == 0 ? new Color(.90f, .86f, .77f) : new Color(.95f, .95f, .94f)) : kind == Kind.Woman ? Color.Lerp(new Color(.050f, .050f, .056f), new Color(.12f, .11f, .13f), R(0, 1)) : new Color(.055f, .17f, .12f);
            if (file == "casual") { var wear = new[] { new Color(.20f, .27f, .38f), new Color(.72f, .70f, .64f), new Color(.34f, .37f, .30f), new Color(.45f, .22f, .20f) }; cloth = wear[r.Next(wear.Length)]; }
            var scarf = kind == Kind.Man ? new Color(.96f, .96f, .96f) : kind == Kind.Staff ? new Color(.05f, .13f, .10f) : r.Next(2) == 0 ? cloth : Color.Lerp(new Color(.36f, .31f, .29f), new Color(.20f, .22f, .28f), R(0, 1));
            var hair = Color.Lerp(new Color(.34f, .29f, .26f), new Color(.75f, .6f, .5f), R(0, .6f));
            var look = new Look(file, skin, cloth, scarf, hair);

            var lods = new LOD[d.lods.Length];
            for (int i = 0; i < lods.Length; i++)
            {
                var use = new List<int>();
                for (int s = 0; s < d.subs.Length; s++) if (d.lods[i].tris[s].Length > 0 && (beard || !d.subs[s].StartsWith("beard"))) use.Add(s);
                var g = new GameObject("lod" + i); g.transform.SetParent(go.transform, false);
                var k = g.AddComponent<SkinnedMeshRenderer>(); k.sharedMesh = d.Mesh(i, use, beard); k.bones = t; k.rootBone = t[0];
                var m = new Material[use.Count]; for (int s = 0; s < m.Length; s++) m[s] = look.Get(d.subs[use[s]]);
                k.sharedMaterials = m; k.quality = i == 0 ? SkinQuality.Bone4 : SkinQuality.Bone2; k.localBounds = new Bounds(new Vector3(0, -.05f, 0), new Vector3(1.9f, 2.2f, 1.9f)); k.skinnedMotionVectors = i == 0;
                lods[i] = new LOD(i == 0 && lods.Length > 1 ? .28f : .012f, new Renderer[] { k });
            }
            var l = go.AddComponent<LODGroup>(); l.SetLODs(lods); l.size = 1.8f; l.localReferencePoint = new Vector3(0, .9f, 0);
            return b;
        }

        /// <summary>Close the eyes once, now.</summary>
        public void Blink() { if (blink >= 1) blink = 0; }

        void LateUpdate()
        {
            next -= Time.deltaTime; if (next <= 0) { next = UnityEngine.Random.Range(1.8f, 5.5f); Blink(); }
            if (blink >= 1 || lids == null) return;
            blink += Time.deltaTime / .22f; float k = blink < .35f ? blink / .35f : 1 - (blink - .35f) / .65f; k = Mathf.SmoothStep(0, 1, k);
            foreach (var t in lids) if (t) t.localRotation = Quaternion.Euler(k * LidTurn, 0, 0);
        }

        const float LidTurn = 46;

        /// <summary>The materials of one person, shared by people who look the same.</summary>
        class Look
        {
            static readonly Dictionary<string, Material> made = new Dictionary<string, Material>();
            static readonly Dictionary<string, Texture2D> pics = new Dictionary<string, Texture2D>();
            readonly string file; readonly Color skin, cloth, scarf, hair;
            public Look(string f, Color s, Color c, Color h, Color a) { file = f; skin = s; cloth = c; scarf = h; hair = a; }

            public Material Get(string sub)
            {
                string kind = sub; Color c = Color.white; float smooth = .3f; string type = "lit";
                if (sub.StartsWith("skin")) { type = "skin"; c = skin; smooth = .42f; }
                else if (sub.StartsWith("cloth")) { type = "cloth"; c = cloth; smooth = .22f; }
                else if (sub.StartsWith("scarf")) { type = "cloth"; c = scarf; smooth = .22f; }
                else if (sub.StartsWith("hair") || sub.StartsWith("beard")) { type = "hair"; c = hair; smooth = .25f; }
                else if (sub.StartsWith("lash") || sub.StartsWith("brow")) { type = "hair"; c = new Color(.5f, .45f, .42f); smooth = .1f; }
                else if (sub == "trouser") { type = "cloth"; c = file == "staff" ? new Color(.07f, .08f, .08f) : new Color(.16f, .17f, .20f); smooth = .2f; }
                else if (sub == "cord") { c = new Color(.03f, .03f, .03f); smooth = .3f; }
                else if (sub.StartsWith("eye")) smooth = .93f;
                else if (sub.StartsWith("shoe")) { smooth = .5f; if (file == "man") c = new Color(.16f, .09f, .055f); }
                string key = file + sub + ColorUtility.ToHtmlStringRGB(c);
                if (made.TryGetValue(key, out var m) && m) return m;
                var asset = Resources.Load<Material>("People/" + type);
                if (asset) m = new Material(asset);
                else
                {
                    var s = type == "skin" ? Shader.Find("UnityRoom/Skin") : type == "cloth" ? Shader.Find("UnityRoom/Cloth") : null;
                    if (!s) s = Shader.Find("Universal Render Pipeline/Lit"); if (!s) s = Shader.Find("Standard");
                    m = new Material(s);
                    if (type == "hair") Hair(m);
                }
                m.name = key; m.enableInstancing = false;
                m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth);
                var t = Pic(file + "_" + kind + "_c", false); if (t) m.SetTexture("_BaseMap", t);
                t = Pic(file + "_" + kind + "_n", true); if (t) { m.SetTexture("_BumpMap", t); m.SetFloat("_BumpScale", 1); m.EnableKeyword("_NORMALMAP"); }
                return made[key] = m;
            }

            /// <summary>Hair, brows and lashes blend softly over the skin, and are drawn before spectacle lenses.</summary>
            static void Hair(Material m)
            {
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_BlendModePreserveSpecular", 0); m.SetFloat("_Cull", 0); m.SetFloat("_ZWrite", 0);
                m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", 10); m.SetFloat("_SrcBlendAlpha", 1); m.SetFloat("_DstBlendAlpha", 10); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 2900; m.SetShaderPassEnabled("ShadowCaster", false); m.SetShaderPassEnabled("DepthOnly", false);
            }

            static Texture2D Pic(string name, bool line)
            {
                if (pics.TryGetValue(name, out var t)) return t;
                var a = Resources.Load<TextAsset>("People/" + name); t = null;
                if (a)
                {
                    t = new Texture2D(2, 2, TextureFormat.RGBA32, true, line) { name = name, wrapMode = TextureWrapMode.Repeat, anisoLevel = 4, filterMode = FilterMode.Trilinear };
                    t.LoadImage(a.bytes, false); t.Compress(true); t.Apply(false, true); Resources.UnloadAsset(a);
                }
                return pics[name] = t;
            }
        }

        /// <summary>One .bytes file: bones, anchors, submeshes, levels of detail.</summary>
        class Data
        {
            public class Lod { public Vector3[] p, n; public Vector4[] t; public Vector2[] uv; public BoneWeight[] w; public int[][] tris; }
            public string[] names, subs; public int[] parent; public Vector3[] rest; public Lod[] lods;
            public readonly Dictionary<string, (int, Vector3)> anchors = new Dictionary<string, (int, Vector3)>();
            readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
            static readonly Dictionary<string, Data> all = new Dictionary<string, Data>();

            public static Data Get(string file)
            {
                if (all.TryGetValue(file, out var d)) return d;
                var a = Resources.Load<TextAsset>("People/" + file) ?? Resources.Load<TextAsset>("People/" + (file == "woman" ? "woman" : "man"));
                if (a) { d = Read(a.bytes); Resources.UnloadAsset(a); } else { Debug.LogError("People/" + file + " is missing"); d = Blocks(); }
                return all[file] = d;
            }

            public Mesh Mesh(int i, List<int> use, bool beard)
            {
                string key = i + (beard ? "b" : ""); if (meshes.TryGetValue(key, out var m) && m) return m;
                var l = lods[i]; m = new Mesh { name = "person " + key, indexFormat = l.p.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.vertices = l.p; m.normals = l.n; m.tangents = l.t; m.uv = l.uv; m.boneWeights = l.w; m.subMeshCount = use.Count;
                for (int s = 0; s < use.Count; s++) m.SetTriangles(l.tris[use[s]], s, false);
                var b = new Matrix4x4[rest.Length]; for (int k = 0; k < b.Length; k++) b[k] = Matrix4x4.Translate(-rest[k]);
                m.bindposes = b; m.RecalculateBounds(); return meshes[key] = m;                 // stays readable: the player cuts the arms out of it
            }

            static Data Read(byte[] bytes)
            {
                using var r = new BinaryReader(new MemoryStream(bytes), Encoding.UTF8);
                string S() => Encoding.UTF8.GetString(r.ReadBytes(r.ReadByte())); Vector3 V() { float x = r.ReadSingle(), y = r.ReadSingle(); return new Vector3(x, y, r.ReadSingle()); }
                if (S4(r) != "PPL2") throw new InvalidDataException("not a person");
                var d = new Data(); int n = r.ReadInt32(); d.names = new string[n]; d.parent = new int[n]; d.rest = new Vector3[n];
                for (int i = 0; i < n; i++) { d.names[i] = S(); d.parent[i] = r.ReadInt32(); d.rest[i] = V(); }
                n = r.ReadInt32(); for (int i = 0; i < n; i++) { var k = S(); int b = r.ReadInt32(); d.anchors[k] = (b, V()); }
                n = r.ReadInt32(); d.subs = new string[n]; for (int i = 0; i < n; i++) d.subs[i] = S();
                d.lods = new Lod[r.ReadInt32()];
                for (int q = 0; q < d.lods.Length; q++)
                {
                    int c = r.ReadInt32(); var l = d.lods[q] = new Lod { p = new Vector3[c], n = new Vector3[c], t = new Vector4[c], uv = new Vector2[c], w = new BoneWeight[c], tris = new int[d.subs.Length][] };
                    for (int i = 0; i < c; i++) { float x = r.ReadInt16(), y = r.ReadInt16(); l.p[i] = new Vector3(x, y, r.ReadInt16()) / 16000f; }
                    for (int i = 0; i < c; i++) { float x = r.ReadInt16(), y = r.ReadInt16(); l.n[i] = new Vector3(x, y, r.ReadInt16()).normalized; }
                    for (int i = 0; i < c; i++) { float x = r.ReadSByte(), y = r.ReadSByte(), z = r.ReadSByte(); var v = new Vector3(x, y, z).normalized; l.t[i] = new Vector4(v.x, v.y, v.z, r.ReadSByte() < 0 ? -1 : 1); }
                    for (int i = 0; i < c; i++) { float x = r.ReadUInt16(); l.uv[i] = new Vector2(x, r.ReadUInt16()) / 65535f; }
                    for (int i = 0; i < c; i++) { l.w[i].boneIndex0 = r.ReadByte(); l.w[i].boneIndex1 = r.ReadByte(); l.w[i].boneIndex2 = r.ReadByte(); l.w[i].boneIndex3 = r.ReadByte(); }
                    for (int i = 0; i < c; i++) { l.w[i].weight0 = r.ReadByte() / 255f; l.w[i].weight1 = r.ReadByte() / 255f; l.w[i].weight2 = r.ReadByte() / 255f; l.w[i].weight3 = r.ReadByte() / 255f; }
                    for (int s = 0; s < d.subs.Length; s++) { var t = l.tris[s] = new int[r.ReadInt32()]; for (int i = 0; i < t.Length; i++) t[i] = r.ReadUInt16(); }
                }
                return d;
            }
            static string S4(BinaryReader r) => Encoding.ASCII.GetString(r.ReadBytes(4));

            /// <summary>A plain stand-in, so that the game still runs without the data files.</summary>
            static Data Blocks()
            {
                var d = new Data { subs = new[] { "cloth" } }; var n = new List<string>(); var par = new List<int>(); var at = new List<Vector3>(); var size = new List<Vector4>();
                void B(string s, int p, float x, float y, float z, float w, float y0, float y1) { n.Add(s); par.Add(p); at.Add(new Vector3(x, y, z)); size.Add(new Vector4(w, y0, y1, w)); }
                B("hips", -1, 0, .95f, 0, .15f, -.05f, .12f); B("spine", 0, 0, 1.07f, 0, .14f, 0, .17f); B("chest", 1, 0, 1.24f, 0, .16f, 0, .2f); B("neck", 2, 0, 1.455f, -.018f, .05f, 0, .09f); B("head", 3, 0, 1.54f, -.008f, .08f, 0, .2f);
                foreach (int s in new[] { 1, -1 })
                {
                    string e = s > 0 ? "R" : "L"; int q = n.Count;
                    B("uarm" + e, 2, .19f * s, 1.4f, 0, .04f, -.27f, 0); B("farm" + e, q, .2f * s, 1.13f, 0, .035f, -.25f, 0); B("hand" + e, q + 1, .2f * s, .88f, 0, .035f, -.17f, 0);
                    B("thigh" + e, 0, .088f * s, .92f, 0, .06f, -.42f, 0); B("shin" + e, q + 3, .092f * s, .5f, .006f, .05f, -.42f, 0); B("foot" + e, q + 4, .095f * s, .085f, -.012f, .05f, -.085f, 0);
                }
                d.names = n.ToArray(); d.parent = par.ToArray(); d.rest = at.ToArray(); d.anchors["face"] = (4, new Vector3(0, 1.618f, .095f));
                int c = n.Count * 24; var l = new Lod { p = new Vector3[c], n = new Vector3[c], t = new Vector4[c], uv = new Vector2[c], w = new BoneWeight[c], tris = new[] { new int[n.Count * 36] } }; int v = 0, k = 0;
                for (int i = 0; i < n.Count; i++) for (int f = 0; f < 6; f++)
                {
                    var a = Vector3.zero; a[f / 2] = f % 2 * 2 - 1; Vector3 u = f / 2 == 1 ? Vector3.right : Vector3.up, w = Vector3.Cross(a, u);
                    for (int j = 0; j < 4; j++)
                    {
                        var o = a + u * (j < 2 ? -1 : 1) + w * (j == 0 || j == 3 ? -1 : 1); l.p[v + j] = at[i] + new Vector3(o.x * size[i].x, o.y < 0 ? size[i].y : size[i].z, o.z * size[i].x * .7f);
                        l.n[v + j] = a; l.t[v + j] = new Vector4(w.x, w.y, w.z, 1); l.w[v + j] = new BoneWeight { boneIndex0 = i, weight0 = 1 };
                    }
                    foreach (int j in new[] { 0, 2, 1, 0, 3, 2 }) l.tris[0][k++] = v + j;
                    v += 4;
                }
                d.lods = new[] { l }; return d;
            }
        }
    }
}
