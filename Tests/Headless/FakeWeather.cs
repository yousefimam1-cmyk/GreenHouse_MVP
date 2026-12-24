// Fake UnityEngine members used by the weather effects (Assets/Scripts/Graphics/Weather): particle modules, Emit, gradients and
// curves, shader ids. Same names and signatures as Unity 6. Emit counts, so tests can compare with MazraaFx's own budget.
using System.Collections.Generic;

namespace UnityEngine
{
    public struct Keyframe { public float time, value; public Keyframe(float t, float v) { time = t; value = v; } }
    public class AnimationCurve { public Keyframe[] keys; public AnimationCurve(params Keyframe[] k) { keys = k; } }
    public struct GradientColorKey { public Color color; public float time; public GradientColorKey(Color c, float t) { color = c; time = t; } }
    public struct GradientAlphaKey { public float alpha, time; public GradientAlphaKey(float a, float t) { alpha = a; time = t; } }
    public class Gradient { public GradientColorKey[] colorKeys; public GradientAlphaKey[] alphaKeys; public void SetKeys(GradientColorKey[] c, GradientAlphaKey[] a) { if (c.Length > 8 || a.Length > 8) throw new System.ArgumentException("a Unity gradient has at most 8 keys"); colorKeys = c; alphaKeys = a; } }
    public enum ParticleSystemNoiseQuality { Low, Medium, High }
    public partial class ParticleSystem
    {
        public int EmitCalls, MaxParticles;
        public struct MinMaxCurve { public float constant; public MinMaxCurve(float c) { constant = c; } public MinMaxCurve(float m, AnimationCurve c) { constant = m; } public static implicit operator MinMaxCurve(float c) => new MinMaxCurve(c); }
        public struct MinMaxGradient { public MinMaxGradient(Gradient g) { } public MinMaxGradient(Color c) { } public static implicit operator MinMaxGradient(Color c) => new MinMaxGradient(c); }
        public partial struct MainModule { public bool loop { set { } } public bool playOnAwake { set { } } }
        public partial struct ShapeModule { public bool enabled { set { } } }
        public struct ColorOverLifetimeModule { public bool enabled { set { } } public MinMaxGradient color { set { } } }
        public struct SizeOverLifetimeModule { public bool enabled { set { } } public MinMaxCurve size { set { } } }
        public struct LimitVelocityOverLifetimeModule { public bool enabled { set { } } public MinMaxCurve limit { set { } } public float dampen { set { } } public MinMaxCurve drag { set { } } }
        public struct NoiseModule { public bool enabled { set { } } public MinMaxCurve strength { set { } } public float frequency { set { } } public MinMaxCurve scrollSpeed { set { } } public ParticleSystemNoiseQuality quality { set { } } }
        public ColorOverLifetimeModule colorOverLifetime => new ColorOverLifetimeModule();
        public SizeOverLifetimeModule sizeOverLifetime => new SizeOverLifetimeModule();
        public LimitVelocityOverLifetimeModule limitVelocityOverLifetime => new LimitVelocityOverLifetimeModule();
        public NoiseModule noise => new NoiseModule();
        public struct EmitParams { public Vector3 position, velocity; public Color32 startColor; public float startSize, startLifetime, rotation, angularVelocity; }
        public static readonly List<EmitParams> Sent = new List<EmitParams>();   // tests: what was emitted since they cleared it
        public static bool Record;
        public void Emit(EmitParams p, int count)
        {
            if (float.IsNaN(p.position.x + p.position.y + p.position.z + p.velocity.x + p.velocity.y + p.velocity.z + p.startSize + p.startLifetime)) throw new System.ArgumentException("NaN particle");
            EmitCalls += count; if (Record) Sent.Add(p);
        }
    }
    public partial class ParticleSystemRenderer { public float velocityScale, maxParticleSize; }
    public partial struct Color { public static Color operator +(Color a, Color b) => new Color(a.r + b.r, a.g + b.g, a.b + b.b, a.a + b.a); }
    public partial struct Color32 { public static implicit operator Color32(Color c) => new Color32((byte)(Mathf.Clamp01(c.r) * 255f), (byte)(Mathf.Clamp01(c.g) * 255f), (byte)(Mathf.Clamp01(c.b) * 255f), (byte)(Mathf.Clamp01(c.a) * 255f)); }
    public partial class Shader
    {
        private static readonly Dictionary<string, int> ids = new Dictionary<string, int>(); private static readonly List<string> names = new List<string>();
        public static int PropertyToID(string n) { if (!ids.TryGetValue(n, out var i)) { i = names.Count; ids[n] = i; names.Add(n); } return i; }
        internal static string NameOf(int id) => names[id];
        public static void SetGlobalVector(int id, Vector4 v) => Globals[names[id]] = v;
    }
    public partial class Material
    {
        public void SetFloat(int id, float v) => SetFloat(Shader.NameOf(id), v);
        public void SetColor(int id, Color c) => SetColor(Shader.NameOf(id), c);
    }
    public partial class Texture2D { public Texture2D(int w, int h, TextureFormat f, bool mips, bool linear) : this(w, h, f, mips) { } }
    public partial struct Quaternion
    {
        public static Quaternion FromToRotation(Vector3 a, Vector3 b)
        {
            a = a.normalized; b = b.normalized; float d = Vector3.Dot(a, b);
            if (d < -0.9999f) return new Quaternion(1f, 0f, 0f, 0f);
            Vector3 c = Vector3.Cross(a, b); float w = 1f + d, l = (float)System.Math.Sqrt(c.x * c.x + c.y * c.y + c.z * c.z + w * w);
            return new Quaternion(c.x / l, c.y / l, c.z / l, w / l);
        }
    }
}
