using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The people of Mazraa (Resources/People/people.bytes, written by Tools/blender/people): 18 bodies with their own faces (men, women,
/// elders, a youth, a boy, a girl), the parts they wear (head, hands, robes, headwear, hair, beards, work clothes, shoes) in up to three
/// levels of detail, one shared skeleton (26 bones and 12 for the skirt), the clips and four face shapes. Everything is read once; meshes are put together per outfit and shared.
/// Sources: MakeHuman (CC0) and Quaternius' Universal Animation Library (CC0), see Assets/ThirdParty/CREDITS.md.
/// </summary>
public static class PeopleData
{
    public const string Path = "People/people";
    public const int Version = 2;

    public class Body { public string name; public int sex, skin; public float height; public Vector3[] joints; public float LegLength => joints[18].y - joints[20].y; }
    public class PartLod { public Vector2[] uv; public byte[] weights; public int[] tris; }
    public class Part { public string name; public int channel, atlas; public PartLod[] lods; }
    public class Shape { public Vector3[] pos, normal; }
    public class Clip { public string name; public bool loop; public float fps; public Vector3[] hips; public short[] rot; public int Frames => hips.Length; public float Length => (Frames - 1) / fps; }

    // colour channel of a part
    public const int Skin = 0, Main = 1, Head = 2, None = 3, Hair = 4;

    public static string[] BoneNames { get; private set; }
    public static int[] Parents { get; private set; }
    public static readonly List<Body> Bodies = new List<Body>();
    public static readonly List<Part> Parts = new List<Part>();
    public static readonly List<Clip> Clips = new List<Clip>();
    /// <summary>A face shape (blink, smile, talk, brow): moves of the points of some parts at the finest level.</summary>
    public class Morph { public string name; public readonly Dictionary<int, KeyValuePair<int[], Vector3[]>> parts = new Dictionary<int, KeyValuePair<int[], Vector3[]>>(); }
    public static readonly List<Morph> Morphs = new List<Morph>();
    public const int Blink = 0, Smile = 1, Talk = 2, Brow = 3;
    private static readonly Dictionary<int, Shape[]> shapes = new Dictionary<int, Shape[]>();
    private static readonly Dictionary<string, int> partIndex = new Dictionary<string, int>(), bodyIndex = new Dictionary<string, int>();
    private static bool tried;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { tried = false; Ok = false; Bodies.Clear(); Parts.Clear(); Clips.Clear(); Morphs.Clear(); paces.Clear(); shapes.Clear(); partIndex.Clear(); bodyIndex.Clear(); }

    public static bool Ok { get; private set; }

    /// <summary>Read the file once. False when it is missing or damaged (the old character models are used then).</summary>
    public static bool Load()
    {
        if (tried) return Ok;
        tried = true;
        var asset = Resources.Load<TextAsset>(Path);
        if (asset == null) return false;
        try { Read(asset.bytes); Ok = Bodies.Count > 0; }
        catch (Exception e) { Debug.LogWarning("People data could not be read, using the old models: " + e.Message); Ok = false; }
        return Ok;
    }

    public static int PartIndex(string name) { int i; return partIndex.TryGetValue(name, out i) ? i : -1; }
    public static int BodyIndex(string name) { int i; return bodyIndex.TryGetValue(name, out i) ? i : -1; }
    /// <summary>A part's shape on a body (null: this body does not wear it).</summary>
    public static Shape[] ShapeOf(int body, int part) { Shape[] s; return shapes.TryGetValue(body * 256 + part, out s) ? s : null; }

    private static void Read(byte[] b)
    {
        int p = 0;
        Func<int> u8 = () => b[p++];
        Func<int> u16 = () => { int v = b[p] | b[p + 1] << 8; p += 2; return v; };
        Func<int> i16 = () => { short v = (short)(b[p] | b[p + 1] << 8); p += 2; return v; };
        Func<float> f32 = () => { float v = BitConverter.ToSingle(b, p); p += 4; return v; };
        Func<string> str = () => { int n = b[p++]; string s = System.Text.Encoding.UTF8.GetString(b, p, n); p += n; return s; };
        Func<Vector3> v3 = () => { float x = f32(), y = f32(), z = f32(); return new Vector3(x, y, z); };
        if (b.Length < 8 || b[0] != 'M' || b[1] != 'Z' || b[2] != 'P' || b[3] != 'L') throw new Exception("not a people file");
        p = 4;
        if (u8() != Version) throw new Exception("other version");
        int bones = u8();
        Parents = new int[bones]; BoneNames = new string[bones];
        for (int i = 0; i < bones; i++) Parents[i] = (sbyte)b[p++];
        for (int i = 0; i < bones; i++) BoneNames[i] = str();
        for (int n = u8(); n > 0; n--)
        {
            var body = new Body { name = str(), sex = u8(), skin = u8(), height = f32(), joints = new Vector3[bones] };
            for (int i = 0; i < bones; i++) body.joints[i] = v3();
            bodyIndex[body.name] = Bodies.Count; Bodies.Add(body);
        }
        for (int n = u8(); n > 0; n--)
        {
            var part = new Part { name = str(), channel = u8(), atlas = u8() };
            p++;   // reserved: open cloth, seen from both sides (the cloth materials are two-sided)
            part.lods = new PartLod[u8()];
            for (int l = 0; l < part.lods.Length; l++)
            {
                int nv = u16(), nt = u16();
                var lod = new PartLod { uv = new Vector2[nv], weights = new byte[nv * 8], tris = new int[nt * 3] };
                for (int i = 0; i < nv; i++) { float x = u16() / 65535f, y = u16() / 65535f; lod.uv[i] = new Vector2(x, y); }
                Buffer.BlockCopy(b, p, lod.weights, 0, nv * 8); p += nv * 8;
                for (int i = 0; i < nt * 3; i++) lod.tris[i] = u16();
                part.lods[l] = lod;
            }
            partIndex[part.name] = Parts.Count; Parts.Add(part);
        }
        for (int n = u16(); n > 0; n--)
        {
            int body = u8(), pi = u8(); var part = Parts[pi]; var s = new Shape[part.lods.Length];
            for (int l = 0; l < s.Length; l++)
            {
                int nv = part.lods[l].uv.Length; var sh = new Shape { pos = new Vector3[nv], normal = new Vector3[nv] };
                for (int i = 0; i < nv; i++) { float x = i16() / 16000f, y = i16() / 16000f, z = i16() / 16000f; sh.pos[i] = new Vector3(x, y, z); }
                for (int i = 0; i < nv; i++) { sh.normal[i] = new Vector3((sbyte)b[p], (sbyte)b[p + 1], (sbyte)b[p + 2]) / 127f; p += 3; }
                s[l] = sh;
            }
            shapes[body * 256 + pi] = s;
        }
        for (int n = u8(); n > 0; n--)
        {
            var c = new Clip { name = str(), loop = u8() == 1, fps = f32() }; int t = u16(); c.hips = new Vector3[t];
            for (int i = 0; i < t; i++) c.hips[i] = v3();
            c.rot = new short[t * bones * 4]; Buffer.BlockCopy(b, p, c.rot, 0, c.rot.Length * 2); p += c.rot.Length * 2;
            Clips.Add(c);
        }
        for (int n = u8(); n > 0; n--)
        {
            var m = new Morph { name = str() };
            for (int k = u8(); k > 0; k--)
            {
                int pi = u8(), count = u16(); var ix = new int[count]; var d = new Vector3[count];
                for (int i = 0; i < count; i++) ix[i] = u16();
                for (int i = 0; i < count; i++) { float x = i16() / 16000f, y = i16() / 16000f, z = i16() / 16000f; d[i] = new Vector3(x, y, z); }
                m.parts[pi] = new KeyValuePair<int[], Vector3[]>(ix, d);
            }
            Morphs.Add(m);
        }
        if (p != b.Length) throw new Exception("length");
    }

    public static Quaternion Rotation(Clip c, int frame, int bone)
    {
        int i = (frame * BoneNames.Length + bone) * 4;
        return new Quaternion(c.rot[i] / 32767f, c.rot[i + 1] / 32767f, c.rot[i + 2] / 32767f, c.rot[i + 3] / 32767f);
    }

    private static readonly Dictionary<string, float> paces = new Dictionary<string, float>();
    /// <summary>
    /// How fast a walking clip covers ground, in leg lengths a second, read from the clip itself: the speed at which the foot that
    /// stands on the ground moves back under the hips. 0 for clips on the spot.
    /// </summary>
    public static float GroundSpeed(string clip)
    {
        float v; if (paces.TryGetValue(clip, out v)) return v;
        Clip c = null; foreach (var x in Clips) if (x.name == clip) c = x;
        if (c == null || Bodies.Count == 0) return 0f;
        var j = Bodies[0].joints; float leg = Bodies[0].LegLength, low = float.MaxValue; int n = c.Frames; var ankle = new Vector3[2, n];
        for (int f = 0; f < n; f++)
            for (int s = 0; s < 2; s++)
            {
                int u = s == 0 ? 18 : 22; Quaternion r = Rotation(c, f, 0); Vector3 at = c.hips[f] * leg + r * (j[u] - j[0]);
                r = r * Rotation(c, f, u); at += r * (j[u + 1] - j[u]); r = r * Rotation(c, f, u + 1); at += r * (j[u + 2] - j[u + 1]);
                ankle[s, f] = at; low = Mathf.Min(low, at.y);
            }
        var back = new List<float>();   // running feet touch the ground for few frames: look a little higher then
        for (float near = 0.012f; near < 0.1f && back.Count < 4; near *= 2f)
        {
            back.Clear(); for (int s = 0; s < 2; s++) for (int f = 1; f < n; f++) if (ankle[s, f].y < low + near && ankle[s, f - 1].y < low + near) back.Add((ankle[s, f - 1].z - ankle[s, f].z) * c.fps);
        }
        back.Sort(); v = back.Count > 0 ? Mathf.Max(0f, back[back.Count / 2] / leg) : 0f; if (v < 0.1f) v = 0f;
        paces[clip] = v; return v;
    }

    // ------------------------------------------------------------------ meshes
    /// <summary>
    /// One mesh for a body and its parts at a level of detail; one sub-mesh per (texture atlas, colour channel), listed in keys as
    /// atlas * 8 + channel. Bones rest without rotation, so a bind pose is only a move.
    /// </summary>
    public static Mesh Build(int body, IList<int> parts, int lod, List<int> keys)
    {
        var bd = Bodies[body];
        var pos = new List<Vector3>(); var nor = new List<Vector3>(); var uv = new List<Vector2>(); var bw = new List<BoneWeight>();
        var tris = new List<List<int>>(); keys.Clear();
        Vector2 tile = new Vector2((bd.skin % 4) * 0.25f, -(bd.skin / 4) * 0.5f);
        foreach (int pi in parts)
        {
            var part = Parts[pi]; var sh = ShapeOf(body, pi);
            if (sh == null || lod >= part.lods.Length) continue;
            var l = part.lods[lod]; int start = pos.Count, key = part.atlas * 8 + part.channel, sub = keys.IndexOf(key);
            if (sub < 0) { sub = keys.Count; keys.Add(key); tris.Add(new List<int>()); }
            pos.AddRange(sh[lod].pos); nor.AddRange(sh[lod].normal);
            for (int i = 0; i < l.uv.Length; i++)
            {
                uv.Add(part.atlas == 0 ? l.uv[i] + tile : l.uv[i]);
                int o = i * 8; var w = l.weights;
                bw.Add(new BoneWeight { boneIndex0 = w[o], boneIndex1 = w[o + 1], boneIndex2 = w[o + 2], boneIndex3 = w[o + 3], weight0 = w[o + 4] / 255f, weight1 = w[o + 5] / 255f, weight2 = w[o + 6] / 255f, weight3 = w[o + 7] / 255f });
            }
            // the file mirrors the right-handed models to Unity's axes, which turns every triangle round: turn it back, or faces are seen from the inside
            for (int i = 0; i + 2 < l.tris.Length; i += 3) { tris[sub].Add(start + l.tris[i]); tris[sub].Add(start + l.tris[i + 2]); tris[sub].Add(start + l.tris[i + 1]); }
        }
        var m = new Mesh { name = bd.name + " LOD" + lod };
        if (pos.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(pos); m.SetNormals(nor); m.SetUVs(0, uv); m.boneWeights = bw.ToArray();
        m.subMeshCount = tris.Count;
        for (int i = 0; i < tris.Count; i++) m.SetTriangles(tris[i], i);
        var bind = new Matrix4x4[bd.joints.Length];
        for (int i = 0; i < bind.Length; i++) bind[i] = Matrix4x4.TRS(-bd.joints[i], Quaternion.identity, Vector3.one);
        m.bindposes = bind;
        if (lod == 0 && Morphs.Count > 0)
        {   // the face near the camera: blinking, smiling, talking
            float size = bd.sex >= 2 ? 0.86f : 1f;
            foreach (var mo in Morphs)
            {
                var d = new Vector3[pos.Count]; int at = 0;
                foreach (int pi in parts)
                {
                    var sh = ShapeOf(body, pi); if (sh == null || lod >= Parts[pi].lods.Length) continue;
                    KeyValuePair<int[], Vector3[]> mv;
                    if (mo.parts.TryGetValue(pi, out mv)) for (int i = 0; i < mv.Key.Length; i++) d[at + mv.Key[i]] = mv.Value[i] * size;
                    at += sh[lod].pos.Length;
                }
                m.AddBlendShapeFrame(mo.name, 100f, d, null, null);
            }
        }
        if (lod < 2) m.RecalculateTangents();
        m.bounds = new Bounds(new Vector3(0f, bd.height * 0.5f, 0f), new Vector3(1.8f, bd.height + 0.6f, 1.8f));
        return m;
    }

    // ------------------------------------------------------------------ clips
    private static readonly Dictionary<int, List<AnimationClip>> clipSets = new Dictionary<int, List<AnimationClip>>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetClips() => clipSets.Clear();

    /// <summary>Legacy clips for legs of about this length (6 cm steps share one set: hips drop by the leg length when sitting).</summary>
    public static List<AnimationClip> ClipsFor(float legLength)
    {
        int step = Mathf.RoundToInt(legLength / 0.06f);
        List<AnimationClip> set;
        if (clipSets.TryGetValue(step, out set)) return set;
        var paths = new string[BoneNames.Length];
        for (int i = 0; i < paths.Length; i++) paths[i] = Parents[i] < 0 ? "Rig/" + BoneNames[i] : paths[Parents[i]] + "/" + BoneNames[i];
        set = new List<AnimationClip>();
        foreach (var c in Clips) set.Add(Make(c, paths, step * 0.06f));
        clipSets[step] = set;
        return set;
    }

    private static readonly string[] RotationNames = { "localRotation.x", "localRotation.y", "localRotation.z", "localRotation.w" };
    private static readonly string[] PositionNames = { "localPosition.x", "localPosition.y", "localPosition.z" };

    private static AnimationClip Make(Clip c, string[] paths, float leg)
    {
        var clip = new AnimationClip { name = c.name, legacy = true, wrapMode = c.loop ? WrapMode.Loop : WrapMode.ClampForever, frameRate = c.fps };
        int bones = paths.Length; var v = new float[c.Frames];
        for (int b = 0; b < bones; b++)
            for (int k = 0; k < 4; k++)
            {
                for (int f = 0; f < c.Frames; f++) v[f] = c.rot[(f * bones + b) * 4 + k] / 32767f;
                clip.SetCurve(paths[b], typeof(Transform), RotationNames[k], Curve(v, c.fps, c.loop, 0.0015f));
            }
        // the hips node sits in "Rig", which stands at the hips' rest height, so the curve is only the offset
        for (int k = 0; k < 3; k++)
        {
            for (int f = 0; f < c.Frames; f++) v[f] = (k == 0 ? c.hips[f].x : k == 1 ? c.hips[f].y : c.hips[f].z) * leg;
            clip.SetCurve(paths[0], typeof(Transform), PositionNames[k], Curve(v, c.fps, c.loop, 0.0005f));
        }
        clip.EnsureQuaternionContinuity();
        return clip;
    }

    /// <summary>A smooth curve through the samples; a channel that does not move becomes one key.</summary>
    private static AnimationCurve Curve(float[] v, float fps, bool loop, float still)
    {
        float min = v[0], max = v[0]; int n = v.Length;
        for (int i = 1; i < n; i++) { min = Mathf.Min(min, v[i]); max = Mathf.Max(max, v[i]); }
        if (max - min < still) return new AnimationCurve(new Keyframe(0f, v[0]), new Keyframe((n - 1) / fps, v[0]));
        var keys = new Keyframe[n];
        for (int i = 0; i < n; i++)
        {
            float a = i > 0 ? v[i - 1] : loop ? v[n - 2] : v[0], b = i < n - 1 ? v[i + 1] : loop ? v[1] : v[n - 1];
            float slope = (b - a) * fps * 0.5f;
            keys[i] = new Keyframe(i / fps, v[i], slope, slope);
        }
        return new AnimationCurve(keys);
    }
}
