using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Flowing water: the material of canals and ditches (Mazraa/Water: ripples carried by the flow, foam at the bank, depth, sky and
/// screen reflections by preset), the strip meshes that carry the flow, and a list of shore points for mist and fireflies.
/// Falls back to the old HDRP/Lit Water material when the shader is missing.
/// </summary>
public static class WaterLook
{
    public const string WaterPath = "Look/Fx/FlowWater";
    private static Material channel, puddle; private static bool tried;
    private struct Shore { public Transform owner; public Vector3 p; }
    private static readonly List<Shore> shores = new List<Shore>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { channel = puddle = null; tried = false; shores.Clear(); nearCount = cursor = 0; System.Array.Clear(near, 0, near.Length); }

    /// <summary>0 colour only, 1 ripples and foam, 2 + refraction and short reflections, 3 + long reflections.</summary>
    public static int Quality => Mathf.Clamp(GraphicsEnhancer.Preset, 0, 3);
    public static int ShorePoints => shores.Count;

    /// <summary>The flowing water material, or null when its shader is not there (then MaxLook keeps the HDRP/Lit one).</summary>
    public static Material Channel()
    {
        if (!tried)
        {
            tried = true;
            var m = Resources.Load<Material>(WaterPath);
            if (m != null && m.shader != null && m.shader.isSupported)
            {
                channel = new Material(m) { name = "Water" };
                channel.SetTexture("_NoiseMap", MazraaFx.Noise());
                channel.SetFloat("_Mode", 1f);
                channel.renderQueue = 2970;
            }
        }
        return channel;
    }

    /// <summary>Set a copy of the water material up as still water (reservoir, fish tanks): no flow, no foam.</summary>
    public static void Still(Material m) { m.SetFloat("_Mode", 0f); m.SetFloat("_Foam", 0f); m.SetFloat("_Ripple", 0.3f); m.SetFloat("_Clarity", 0.5f); m.renderQueue = 2970; }

    public static Material PuddleMaterial()
    {
        if (puddle != null) return puddle;
        var w = Channel();
        if (w == null) return MaxLook.TintedWater(new Color(0.3f, 0.32f, 0.33f), 0.45f, 0.9f);
        puddle = new Material(w) { name = "Puddle" };
        Rp.SetColor(puddle, new Color(0.28f, 0.25f, 0.2f, 0.3f));
        puddle.SetColor("_Deep", new Color(0.1f, 0.09f, 0.07f, 1f));
        puddle.SetFloat("_Mode", 2f); puddle.SetFloat("_Foam", 0f); puddle.SetFloat("_Ripple", 0.18f);
        puddle.renderQueue = 2960;
        return puddle;
    }

    /// <summary>
    /// A channel of water along a path (heights = water level at each point, world space). The mesh knows how far each point is from the
    /// bank and which way the water runs (speed m/s), so foam and ripples follow bends. No collider, no shadow.
    /// </summary>
    public static GameObject Strip(Transform parent, IList<Vector3> path, IList<float> heights, float width, float speed, Material mat, string name = "Water")
    {
        if (path == null || path.Count < 2) return null;
        var go = new GameObject(name);
        go.transform.SetParent(parent, true);
        Vector3 origin = path[path.Count / 2]; origin.y = heights[path.Count / 2];
        go.transform.SetPositionAndRotation(origin, Quaternion.identity);
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var flow = new List<Vector2>(); var t = new List<int>();
        float along = 0f, half = width * 0.5f;
        for (int i = 0; i < path.Count; i++)
        {
            Vector3 d = path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]; d.y = 0f;
            d = d.sqrMagnitude < 1e-4f ? Vector3.forward : d.normalized;
            if (i > 0) { Vector3 s = path[i] - path[i - 1]; s.y = 0f; along += s.magnitude; }
            Vector3 side = Vector3.Cross(Vector3.up, d), c = new Vector3(path[i].x, heights[i], path[i].z) - origin;
            for (int k = 0; k < 5; k++)
            {
                float x = k == 0 ? -half : k == 1 ? -half * 0.6f : k == 2 ? 0f : k == 3 ? half * 0.6f : half;
                v.Add(c + side * x); uv.Add(new Vector2(half - Mathf.Abs(x), along)); flow.Add(new Vector2(d.x, d.z) * speed * (1.15f - 0.6f * Mathf.Abs(x) / half));
            }
            if (i > 0) for (int k = 0; k < 4; k++)
            {
                int a = (i - 1) * 5 + k, b = a + 5;
                t.Add(a); t.Add(b); t.Add(a + 1); t.Add(a + 1); t.Add(b); t.Add(b + 1);
            }
            if (i % 2 == 0) shores.Add(new Shore { owner = go.transform, p = new Vector3(path[i].x, heights[i], path[i].z) + side * (width > 9f ? (i % 4 == 0 ? half : -half) * 0.8f : 0f) });
        }
        var m = new Mesh { name = "Water strip" };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetUVs(1, flow); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
        go.AddComponent<MeshFilter>().sharedMesh = m;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        return go;
    }

    /// <summary>
    /// A random point on the water within reach of the eye (false when there is none). A 4 km map has thousands of shore points, so
    /// a short list of the near ones is kept up to date: every call looks at a few dozen more.
    /// </summary>
    public static bool ShoreNear(Vector3 eye, float reach, out Vector3 p)
    {
        p = eye;
        for (int n = Mathf.Min(48, shores.Count); n > 0 && shores.Count > 0; n--)
        {
            cursor = (cursor + 1) % shores.Count;
            var s = shores[cursor];
            if (s.owner == null) { shores[cursor] = shores[shores.Count - 1]; shores.RemoveAt(shores.Count - 1); continue; }   // the map was rebuilt
            if (nearCount < near.Length && Within(s.p, eye, NearReach) && !Listed(s.p)) near[nearCount++] = s;
        }
        for (int tries = 0; tries < 10 && nearCount > 0; tries++)
        {
            int i = Mathf.Min(nearCount - 1, (int)(FxRandom.Value * nearCount));
            var s = near[i];
            if (s.owner == null || !Within(s.p, eye, NearReach * 1.2f)) { near[i] = near[--nearCount]; near[nearCount] = default(Shore); continue; }
            if (Within(s.p, eye, reach)) { p = s.p; return true; }
        }
        return false;
    }

    public const float NearReach = 130f;
    private static readonly Shore[] near = new Shore[96];
    private static int nearCount, cursor;
    private static bool Within(Vector3 a, Vector3 b, float r) { float x = a.x - b.x, z = a.z - b.z; return x * x + z * z < r * r; }
    private static bool Listed(Vector3 p) { for (int i = 0; i < nearCount; i++) if (near[i].p.x == p.x && near[i].p.z == p.z) return true; return false; }
}
