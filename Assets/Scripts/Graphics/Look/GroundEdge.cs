using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Soft, ragged edges where one ground meets another (road shoulders, yards, slabs, fields): a flat strip of blown sand or
/// earth over the seam that thins out to nothing on its outer side. One alpha-blended material per colour, no colliders,
/// no shadows. Without it every yard and road ended in a ruler-straight cut on the open ground.
/// </summary>
public static class GroundEdge
{
    public const string MaterialPath = "Look/Materials/GroundEdge";
    /// <summary>Metres of ground along the strip for one texture repeat.</summary>
    public const float Repeat = 9f;
    private static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => mats.Clear();

    /// <summary>The colour of loose ground on this map: pale blown sand in Najd, grey-brown dust in the Delta.</summary>
    public static Color Dust(bool delta) => delta ? new Color(0.5f, 0.42f, 0.31f) : new Color(0.78f, 0.67f, 0.51f);

    /// <summary>Edge material in a colour (null when the asset is not in the build: no strips then).</summary>
    public static Material Mat(Color c)
    {
        string key = ColorUtility.ToHtmlStringRGBA(c);
        if (mats.TryGetValue(key, out var m) && m != null) return m;
        var src = Resources.Load<Material>(MaterialPath);
        if (src == null || src.shader == null || !src.shader.isSupported) return null;
        m = new Material(src) { name = "Ground edge " + key };
        Rp.SetColor(m, c);
        return mats[key] = m;
    }

    /// <summary>A strip being built: rows of (solid side, thin side) points with their run along the edge.</summary>
    public class Strip
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<int> t = new List<int>();

        /// <summary>One quad: a0/a1 on the solid side, b0/b1 on the thin side, always facing up.</summary>
        public void Quad(Vector3 a0, Vector3 b0, Vector3 a1, Vector3 b1, float s0, float s1, float u0 = 0f)
        {
            int i = v.Count;
            v.Add(a0); v.Add(b0); v.Add(a1); v.Add(b1);
            uv.Add(new Vector2(u0, s0 / Repeat)); uv.Add(new Vector2(1f, s0 / Repeat)); uv.Add(new Vector2(u0, s1 / Repeat)); uv.Add(new Vector2(1f, s1 / Repeat));
            bool up = Vector3.Cross(b0 - a0, a1 - a0).y > 0f;
            if (up) { t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i + 1); t.Add(i + 3); t.Add(i + 2); }
            else { t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i + 1); t.Add(i + 2); t.Add(i + 3); }
        }

        /// <summary>Round a disc: from r0 (solid) out to r1 (nothing).</summary>
        public void Ring(Vector3 c, float r0, float r1, int n = 40)
        {
            float round = Mathf.Max(1f, Mathf.Round(2f * Mathf.PI * r1 / Repeat)) * Repeat;   // whole repeats: no seam
            for (int i = 0; i < n; i++)
            {
                float a = i * 2f * Mathf.PI / n, b = (i + 1) * 2f * Mathf.PI / n;
                Vector3 da = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)), db = new Vector3(Mathf.Sin(b), 0f, Mathf.Cos(b));
                Quad(c + da * r0, c + da * r1, c + db * r0, c + db * r1, round * i / n, round * (i + 1) / n);
            }
        }

        /// <summary>Round a rectangle (w x d, turned by q): in metres inside its border, out metres beyond, soft corners.</summary>
        public void Rect(Vector3 c, Quaternion q, float w, float d, float inside, float outside)
        {
            float hx = Mathf.Max(0.1f, w * 0.5f - inside), hz = Mathf.Max(0.1f, d * 0.5f - inside), o = inside + outside;
            Vector3[] p = { new Vector3(-hx, 0, -hz), new Vector3(hx, 0, -hz), new Vector3(hx, 0, hz), new Vector3(-hx, 0, hz) };
            Vector3[] n = { Vector3.back, Vector3.right, Vector3.forward, Vector3.left };
            float run = 0f;
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = p[i], b = p[(i + 1) % 4], m = n[(i + 1) % 4];
                float len = (b - a).magnitude;
                Quad(c + q * a, c + q * (a + n[i] * o), c + q * b, c + q * (b + n[i] * o), run, run + len);
                for (int k = 0; k < 3; k++)
                {   // a quarter fan at the corner
                    float x0 = k * Mathf.PI / 6f, x1 = (k + 1) * Mathf.PI / 6f;
                    Vector3 e0 = n[i] * Mathf.Cos(x0) + m * Mathf.Sin(x0), e1 = n[i] * Mathf.Cos(x1) + m * Mathf.Sin(x1);
                    Quad(c + q * b, c + q * (b + e0 * o), c + q * b, c + q * (b + e1 * o), run + len + k * 0.4f, run + len + (k + 1) * 0.4f);
                }
                run += len + 1.2f;
            }
        }

        public MeshRenderer Emit(Transform parent, string name, Material mat)
        {
            if (mat == null || t.Count == 0) return null;
            var mesh = ProcMesh.Finish(name, v, t);
            var up = new Vector3[v.Count];
            for (int i = 0; i < up.Length; i++) up[i] = Vector3.up;   // lit like the flat ground under it
            mesh.normals = up;
            mesh.uv = uv.ToArray();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = true;
            return r;
        }
    }

    /// <summary>
    /// Both sides of a road: sand from the shoulder out over the open ground, and a thin dusting in over the tarmac edge.
    /// ground(p) is the drawn ground height, lift the carriageway's height above it.
    /// </summary>
    public static void Road(Strip s, IList<Vector3> path, System.Func<Vector3, float> ground, float width, float shoulder, float lift, bool dustOnTop)
    {
        float half = width * 0.5f, run = 0f;
        var last = new Vector3[8];
        for (int i = 0; i < path.Count; i++)
        {
            Vector3 dir = path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]; dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, dir.normalized), c = new Vector3(path[i].x, 0f, path[i].z);
            var now = new Vector3[8];
            for (int k = 0; k < 2; k++)
            {
                Vector3 sd = k == 0 ? side : -side;
                now[k * 4] = At(c + sd * (half + shoulder * 0.35f), ground, lift + 0.01f);
                now[k * 4 + 1] = At(c + sd * (half + shoulder + 1.9f), ground, 0.02f);
                now[k * 4 + 2] = At(c + sd * (half + 0.12f), ground, lift + 0.015f);
                now[k * 4 + 3] = At(c + sd * (half - Mathf.Min(1.1f, half * 0.35f)), ground, lift + 0.015f);
            }
            if (i > 0)
            {
                Vector3 d = path[i] - path[i - 1]; d.y = 0f; float len = d.magnitude;
                for (int k = 0; k < 2; k++)
                {
                    float off = k * 4.3f;   // the two sides do not mirror each other
                    s.Quad(last[k * 4], last[k * 4 + 1], now[k * 4], now[k * 4 + 1], run + off, run + len + off);
                    if (dustOnTop) s.Quad(last[k * 4 + 2], last[k * 4 + 3], now[k * 4 + 2], now[k * 4 + 3], run + off + 2f, run + len + off + 2f, 0.3f);
                }
                run += len;
            }
            last = now;
        }
    }

    private static Vector3 At(Vector3 p, System.Func<Vector3, float> ground, float lift) { p.y = ground(p) + lift; return p; }
}
