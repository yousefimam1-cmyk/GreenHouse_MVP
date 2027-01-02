using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fracture and soft body, cosmetic only: pre-cut pieces (Models/Smash, Tools/blender/build_smash.py) fly on their own small
/// arc from a pool, settle and shrink away; squash and stretch is a spring on the scale of things without a collider.
/// No rigidbodies and no colliders, so nothing is ever pushed. Who may break is decided by Party (on the host).
/// </summary>
public class Smash : MonoBehaviour
{
    public enum Kind { Melon, Pumpkin, Tomato, Jar, Crate, Bale, Fence }
    public const float Life = 8f;
    public static int? Cap;   // tests
    public static int MaxPieces => Cap ?? (Application.isMobilePlatform ? 20 : 60);

    /// <summary>Impact speed (m/s) that breaks. Every real throw is faster, putting something down is slower.</summary>
    public static bool Breaks(Kind k, float impact) => impact >= (k == Kind.Tomato ? 4f : k == Kind.Crate || k == Kind.Bale ? 7.5f : 6.5f);
    /// <summary>The pieces are drawn bigger than life, so the smash reads from the normal camera.</summary>
    public static float Bigger(Kind k) => k == Kind.Melon || k == Kind.Tomato || k == Kind.Pumpkin ? 2.4f : k == Kind.Fence ? 1.4f : 2f;
    private static int MaxBits => Application.isMobilePlatform ? 20 : 48;

    private class Part { public Mesh mesh; public Material[] mats; public Vector3 pos; public Quaternion rot; public Vector3 scale; }
    private class Model { public Part whole; public readonly List<Part> pieces = new List<Part>(); }
    private class Piece { public Transform t; public MeshFilter f; public MeshRenderer r; public Vector3 v, spin, size; public float age, floor, half; public bool live; }
    private class Bit { public Transform t; public Renderer r; public Vector3 v; public float age, life, floor, size; public bool flat; }
    private class Spring { public Transform t; public Vector3 rest; public float x, v; }

    private static readonly Dictionary<Kind, Model> models = new Dictionary<Kind, Model>();
    private readonly List<Piece> pool = new List<Piece>();
    private readonly List<Bit> bits = new List<Bit>();
    private readonly List<Spring> springs = new List<Spring>();
    private AudioSource voice;
    private static Smash instance;
    public static int Alive { get { int n = 0; if (instance != null) foreach (var p in instance.pool) if (p.live) n++; return n; } }
    public static int Pooled => instance != null ? instance.pool.Count : 0;
    public static int Bits => instance != null ? instance.bits.Count : 0;
    public static int Squashing => instance != null ? instance.springs.Count : 0;
    public static int Bursts { get; private set; }

    private static Smash Get()
    {
        if (instance == null) instance = new GameObject("Smash").AddComponent<Smash>();
        return instance;
    }

    private static Color Colour(string n)
    {
        switch (n)
        {
            case "melon": return new Color(0.15f, 0.4f, 0.17f);
            case "stripe": return new Color(0.48f, 0.68f, 0.32f);
            case "rind": return new Color(0.87f, 0.93f, 0.75f);
            case "flesh": return new Color(0.9f, 0.2f, 0.25f);
            case "seed": return new Color(0.1f, 0.07f, 0.05f);
            case "pumpkin": return new Color(0.9f, 0.55f, 0.08f);
            case "pith": return new Color(0.97f, 0.83f, 0.45f);
            case "stem": return new Color(0.4f, 0.48f, 0.18f);
            case "tomato": return new Color(0.85f, 0.18f, 0.1f);
            case "pulp": return new Color(0.93f, 0.42f, 0.28f);
            case "clay": return new Color(0.7f, 0.42f, 0.28f);
            case "clayedge": return new Color(0.88f, 0.62f, 0.42f);
            case "wood": return new Color(0.54f, 0.38f, 0.2f);
            case "woodin": return new Color(0.86f, 0.71f, 0.5f);
            case "straw": return new Color(0.86f, 0.74f, 0.38f);
            default: return new Color(0.94f, 0.86f, 0.57f);
        }
    }

    private static Color Juice(Kind k) => Colour(k == Kind.Melon ? "flesh" : k == Kind.Pumpkin ? "pith" : k == Kind.Tomato ? "tomato"
        : k == Kind.Jar ? "clayedge" : k == Kind.Bale ? "straw" : "woodin");

    private static Model Of(Kind k)
    {
        Model m;
        if (models.TryGetValue(k, out m) && m.whole.mesh != null) return m;
        m = new Model();
        var prefab = Resources.Load<GameObject>("Models/Smash/" + k);
        if (prefab != null)
            foreach (var f in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = f.GetComponent<MeshRenderer>(); if (r == null || f.sharedMesh == null) continue;
                var from = r.sharedMaterials ?? new Material[0];
                var mats = new Material[from.Length];
                for (int i = 0; i < from.Length; i++) mats[i] = Build.Mat(Colour(from[i] != null ? from[i].name : ""), 0.25f);
                var part = new Part { mesh = f.sharedMesh, mats = mats, pos = f.transform.localPosition, rot = f.transform.localRotation, scale = f.transform.localScale };
                if (f.name.EndsWith("_whole")) m.whole = part; else m.pieces.Add(part);
            }
        if (k == Kind.Fence && LookLibrary.IsTextured(LookMat.Wood)) { if (m.whole != null) Grain(m.whole); foreach (var p in m.pieces) Grain(p); }
        if (m.whole == null || m.pieces.Count == 0)
        {   // no model (test world): plain blocks of the right size
            float s = k == Kind.Tomato ? 0.26f : k == Kind.Fence ? 0.9f : 0.5f;
            var box = new Mesh { name = k + " block" };
            var mat = new[] { Build.Mat(Juice(k), 0.25f) };
            m.whole = new Part { mesh = box, mats = mat, pos = new Vector3(0f, s * 0.5f, 0f), rot = Quaternion.identity, scale = Vector3.one * s };
            m.pieces.Clear();
            for (int i = 0; i < 9; i++) m.pieces.Add(new Part { mesh = box, mats = mat, pos = new Vector3((i % 3 - 1) * s / 3f, s * 0.2f + i / 3 * s / 3f, 0f), rot = Quaternion.identity, scale = Vector3.one * s / 3f });
        }
        models[k] = m;
        return m;
    }

    /// <summary>The weak fences show their wood: the look library's planks over each board, tinted to the old colour.</summary>
    private static void Grain(Part part)
    {
        if (!part.mesh.isReadable) return;
        var mesh = UnityEngine.Object.Instantiate(part.mesh);
        LookLibrary.BoxUV(mesh, Matrix4x4.TRS(part.pos, part.rot, part.scale), LookLibrary.TileSize(LookMat.Wood));
        var mats = new Material[part.mats.Length];
        for (int i = 0; i < mats.Length; i++) mats[i] = LookLibrary.Tinted(LookMat.Wood, FarmLook.Tint(Rp.GetColor(part.mats[i]), LookLibrary.AverageColor(LookMat.Wood)), 0.1f);
        part.mesh = mesh; part.mats = mats;
    }

    public static int PieceCount(Kind k) => Of(k).pieces.Count;

    /// <summary>The unbroken thing, standing on its origin. Squash the returned transform freely.</summary>
    public static Transform Whole(Kind k, Transform parent)
    {
        var part = Of(k).whole;
        var root = new GameObject(k.ToString()).transform; root.SetParent(parent, false);
        var go = new GameObject("Whole"); go.transform.SetParent(root, false);
        go.transform.localPosition = part.pos; go.transform.localRotation = part.rot; go.transform.localScale = part.scale;
        go.AddComponent<MeshFilter>().sharedMesh = part.mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = part.mats;
        return root;
    }

    /// <summary>Pieces, juice and a noise where a thing stood.</summary>
    public static void Burst(Kind k, Vector3 at, Quaternion rot, Vector3 vel)
    {
        var s = Get(); var m = Of(k); Bursts++;
        float floor = Build.GroundNear(at + Vector3.up * 0.5f, 0.3f, 30f).y;
        vel.y = 0f; if (vel.magnitude > 5f) vel = vel.normalized * 5f;
        int max = MaxPieces, n = Mathf.Min(m.pieces.Count, max);
        for (int i = 0; i < n; i++)
        {
            var part = m.pieces[i]; var p = s.Free(max);
            p.f.sharedMesh = part.mesh; p.r.sharedMaterials = part.mats;
            Vector3 off = rot * part.pos;
            p.t.position = at + off * 1.3f; p.t.rotation = rot * part.rot; p.t.localScale = p.size = part.scale * Bigger(k);
            Vector3 out_ = off - Vector3.up * 0.15f; out_.y = Mathf.Abs(out_.y);
            p.v = vel * 0.55f + out_.normalized * (1.2f + i % 3 * 0.5f) + Vector3.up * 1.2f;
            p.spin = new Vector3(i * 97f % 360f - 180f, i * 53f % 360f - 180f, i * 31f % 360f - 180f);
            p.age = 0f; p.floor = floor; p.half = k == Kind.Fence ? 0.05f : k == Kind.Tomato ? 0.05f : 0.09f; p.live = true;
            p.t.gameObject.SetActive(true);
        }
        bool fruit = k == Kind.Melon || k == Kind.Pumpkin || k == Kind.Tomato;
        Color juice = k == Kind.Melon ? new Color(0.8f, 0.05f, 0.08f) : Juice(k);
        if (fruit)
        {   // the wet splat goes down first, so the flying drops are the ones dropped when the pool is full
            float wide = k == Kind.Tomato ? 1.1f : 1.9f;
            Color soaked = Color.Lerp(juice, new Color(0.22f, 0.13f, 0.08f), 0.45f);   // juice in the dust, not red paper
            for (int i = 0; i < 12; i++)
            {   // a few overlapping pools and a ring of drops round them
                float a = i * 2.4f, r = i == 0 ? 0f : wide * (i < 5 ? 0.22f : 0.45f + i % 3 * 0.1f);
                s.AddBit(i < 2 ? juice * 0.7f : soaked, new Vector3(at.x + Mathf.Cos(a) * r, floor + 0.05f + i * 0.001f, at.z + Mathf.Sin(a) * r), Vector3.zero, Life, floor, wide * (i == 0 ? 0.6f : i < 5 ? 0.38f : 0.06f + i % 3 * 0.03f), true);
            }
            for (int i = 0; i < 8; i++)
            {
                float a = i * 0.8f + 0.3f;
                s.AddBit(Colour("seed"), at + Vector3.up * 0.25f, new Vector3(Mathf.Cos(a) * (1.4f + i % 3), 2.5f + i % 3 * 0.6f, Mathf.Sin(a) * (1.4f + i % 3)), 3f, floor, 0.06f, false);
            }
        }
        s.Spray(juice, at + Vector3.up * 0.3f, floor, vel, fruit ? 22 : 14);
        s.Play(k == Kind.Jar || k == Kind.Crate || k == Kind.Fence ? "crack" : k == Kind.Bale ? "rustle" : "splat", at, 1f);
    }

    public static void Laugh(Vector3 at) => Get().Play("haha", at, 0.6f);

    private Piece Free(int max)
    {
        Piece oldest = null; int alive = 0;
        foreach (var p in pool)
        {
            if (p.live) { alive++; if (oldest == null || p.age > oldest.age) oldest = p; }
            else if (pool.Count <= max) return p;
        }
        if (alive >= max && oldest != null) return oldest;
        foreach (var p in pool) if (!p.live) return p;
        var go = new GameObject("Piece"); go.transform.SetParent(transform, false);
        var made = new Piece { t = go.transform, f = go.AddComponent<MeshFilter>(), r = go.AddComponent<MeshRenderer>() };
        made.r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pool.Add(made);
        return made;
    }

    private void Spray(Color c, Vector3 at, float floor, Vector3 vel, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float a = i * 2.4f;
            AddBit(c, at, vel * 0.4f + new Vector3(Mathf.Cos(a) * (1.3f + i % 3 * 0.8f), 2f + i % 4 * 0.8f, Mathf.Sin(a) * (1.3f + i % 3 * 0.8f)), 1.1f, floor, 0.09f + i % 3 * 0.035f, false);
        }
    }

    private void AddBit(Color c, Vector3 at, Vector3 v, float life, float floor, float size, bool flat)
    {
        if (bits.Count >= MaxBits) { Destroy(bits[0].t.gameObject); bits.RemoveAt(0); }
        var t = Build.Part(flat ? PrimitiveType.Cylinder : PrimitiveType.Cube, transform, Vector3.zero, Vector3.one * size, Build.Mat(c, flat ? 0.92f : 0.7f), flat ? "Splat" : "Drop").transform;
        var col = t.GetComponent<Collider>(); if (col != null) Destroy(col);
        t.position = at; if (flat) { t.localScale = new Vector3(size, 0.005f, size * 0.8f); t.rotation = Quaternion.Euler(0f, (at.x + at.z) * 977f, 0f); }
        bits.Add(new Bit { t = t, v = v, life = life, floor = floor, size = size, flat = flat });
    }

    /// <summary>Squash and stretch: amount 0.35 is a good landing. Parts with a collider are left alone.</summary>
    public static void Squash(Transform t, float amount)
    {
        if (t == null) return;
        if (t.GetComponentInChildren<Collider>() != null)
        {
            for (int i = 0; i < t.childCount; i++) Squash(t.GetChild(i), amount);
            return;
        }
        var s = Get();
        var spring = s.springs.Find(x => x.t == t);
        if (spring == null) s.springs.Add(spring = new Spring { t = t, rest = t.localScale });
        spring.x = Mathf.Clamp(amount, -0.6f, 0.6f); spring.v = 0f;
    }

    private void LateUpdate()
    {
        float real = Time.deltaTime, dt = Mathf.Min(real, 0.05f);   // ages run on real time, motion takes short steps
        if (dt <= 0f) return;
        foreach (var p in pool)
        {
            if (!p.live) continue;
            if ((p.age += real) >= Life) { p.live = false; p.t.gameObject.SetActive(false); continue; }
            if (p.age > Life - 1f) p.t.localScale = p.size * (Life - p.age);
            if (p.v.sqrMagnitude == 0f) continue;
            p.v.y -= 9.8f * dt;
            Vector3 at = p.t.position + p.v * dt;
            if (at.y <= p.floor + p.half && p.v.y < 0f)
            {
                at.y = p.floor + p.half;
                if (p.v.y > -1.2f) p.v = Vector3.zero;
                else { p.v.y *= -0.45f; p.v.x *= 0.6f; p.v.z *= 0.6f; p.spin *= 0.5f; }
            }
            p.t.position = at;
            p.t.rotation = Quaternion.Euler(p.spin * dt) * p.t.rotation;
        }
        for (int i = bits.Count - 1; i >= 0; i--)
        {
            var b = bits[i];
            if (b.t == null || (b.age += real) >= b.life) { if (b.t != null) Destroy(b.t.gameObject); bits.RemoveAt(i); continue; }
            float left = Mathf.Clamp01((b.life - b.age) * (b.flat ? 0.35f : 2f));   // the splat dries away over its last seconds
            if (b.flat) left *= Mathf.Clamp01(0.3f + b.age * 8f);
            b.t.localScale = b.flat ? new Vector3(b.size * left, 0.005f, b.size * 0.8f * left) : Vector3.one * b.size * left;
            if (b.flat) continue;
            b.v.y -= 9.8f * dt;
            Vector3 at = b.t.position + b.v * dt;
            if (at.y < b.floor + 0.02f) { at.y = b.floor + 0.02f; b.v = Vector3.zero; }
            b.t.position = at;
        }
        for (int i = springs.Count - 1; i >= 0; i--)
        {
            var s = springs[i];
            if (s.t == null) { springs.RemoveAt(i); continue; }
            // two half steps keep the spring calm on a slow frame
            for (int k = 0; k < 2; k++) { s.v += (-260f * s.x - 11f * s.v) * dt * 0.5f; s.x += s.v * dt * 0.5f; }
            bool done = Mathf.Abs(s.x) < 0.005f && Mathf.Abs(s.v) < 0.1f;
            float x = done ? 0f : s.x;
            s.t.localScale = new Vector3(s.rest.x * (1f + x * 0.6f), s.rest.y * (1f - x), s.rest.z * (1f + x * 0.6f));
            if (done) springs.RemoveAt(i);
        }
    }

    // ------------------------------------------------------------ noises made here, once

    private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

    private static AudioClip Clip(string name)
    {
        AudioClip c;
        if (clips.TryGetValue(name, out c) && c != null) return c;
        const int rate = 22050;
        var d = new float[(int)(rate * (name == "haha" ? 0.7f : name == "splat" ? 0.5f : 0.35f))];
        var rnd = new System.Random(name.Length); float low = 0f, phase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate, white = (float)rnd.NextDouble() * 2f - 1f;
            low += (white - low) * (name == "splat" ? 0.12f : 0.5f);
            if (name == "haha")
            {   // three short voiced puffs, each a little lower
                float u = t % 0.22f / 0.22f; int n = (int)(t / 0.22f);
                phase += (330f - n * 35f - u * 60f) / rate;
                d[i] = n < 3 && u < 0.7f ? Mathf.Sin(u / 0.7f * Mathf.PI) * (Mathf.Sin(phase * 6.283f) + 0.4f * Mathf.Sin(phase * 12.566f) + low * 0.2f) * 0.4f : 0f;
            }
            else if (name == "crack") d[i] = low * (Mathf.Exp(-t * 30f) + (t > 0.07f ? 0.6f * Mathf.Exp(-(t - 0.07f) * 45f) : 0f)) * 1.4f;
            else if (name == "rustle") d[i] = (white - low) * Mathf.Exp(-t * 11f) * 0.5f;
            else
            {   // squelch: a wet thud, then a sucking wobble that slides down
                float late = Mathf.Max(0f, t - 0.07f);
                phase += (t < 0.07f ? 110f : 420f - late * 800f + Mathf.Sin(t * 190f) * 130f) / rate;
                d[i] = Mathf.Clamp((low * 3f * Mathf.Exp(-t * 22f) + (t > 0.07f ? (low * 2.2f + Mathf.Sin(phase * 6.283f) * 0.45f) * Mathf.Exp(-late * 9f) * (0.6f + 0.4f * Mathf.Sin(t * 120f)) : 0f)), -1f, 1f);
            }
        }
        c = AudioClip.Create("smash " + name, d.Length, 1, rate, false); c.SetData(d, 0);
        clips[name] = c;
        return c;
    }

    private void Play(string name, Vector3 at, float volume)
    {
        if (voice == null) { var mouth = new GameObject("Noise"); mouth.transform.SetParent(transform, false); voice = mouth.AddComponent<AudioSource>(); voice.playOnAwake = false; voice.spatialBlend = 0.8f; voice.minDistance = 4f; voice.maxDistance = 45f; }
        voice.transform.position = at;
        voice.PlayOneShot(Clip(name), volume * MazraaAudio.Effects);
    }
}
