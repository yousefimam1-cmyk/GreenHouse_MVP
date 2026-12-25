using System.Collections.Generic;
using UnityEngine;

/// <summary>Small meshes of the weather effects (made once, shared).</summary>
public static class FxMeshes
{
    private static Mesh Make(string name, List<Vector3> v, List<Vector2> uv, List<int> t, List<Color> c = null, float bounds = 0f)
    {
        var m = new Mesh { name = name };
        if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(v); m.SetUVs(0, uv);
        if (c != null) m.SetColors(c);
        m.SetTriangles(t, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        if (bounds > 0f) m.bounds = new Bounds(Vector3.zero, Vector3.one * bounds);
        return m;
    }

    public static GameObject Holder(string name, Transform parent, Mesh mesh, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.layer = MazraaFx.Layer;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat; r.receiveShadows = false; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    public static Mesh Quad() => Make("Fx quad",
        new List<Vector3> { new Vector3(-0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(0.5f, -0.5f, 0f) },
        new List<Vector2> { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) }, new List<int> { 0, 1, 2, 0, 2, 3 },
        new List<Color> { Color.white, Color.white, Color.white, Color.white });

    private static Mesh flames;
    /// <summary>Three upright cards for one fire, foot at y 0, 1 m high, facing +z; vertex red is the seed of each flame.</summary>
    public static Mesh Flames()
    {
        if (flames != null) return flames;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>(); var t = new List<int>();
        System.Action<float, float, float, float, float> Card = (x, z, w, h, seed) =>
        {
            int b = v.Count; var col = new Color(seed, 1f, 1f, 1f);
            v.Add(new Vector3(x - w, 0f, z)); v.Add(new Vector3(x - w, h, z)); v.Add(new Vector3(x + w, h, z)); v.Add(new Vector3(x + w, 0f, z));
            uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(0f, 1f)); uv.Add(new Vector2(1f, 1f)); uv.Add(new Vector2(1f, 0f));
            for (int i = 0; i < 4; i++) c.Add(col);
            t.Add(b); t.Add(b + 1); t.Add(b + 2); t.Add(b); t.Add(b + 2); t.Add(b + 3);
        };
        Card(0.02f, -0.12f, 0.42f, 1f, 0.31f); Card(-0.16f, 0.02f, 0.30f, 0.72f, 0.77f); Card(0.17f, 0.1f, 0.28f, 0.62f, 0.53f);
        return flames = Make("Fx flames", v, uv, t, c);
    }

    /// <summary>Box around the camera (the air of a storm; its shader only looks at what is behind it).</summary>
    public static Mesh Box(float size)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); float h = size * 0.5f;
        for (int i = 0; i < 8; i++) { v.Add(new Vector3((i & 1) == 0 ? -h : h, (i & 2) == 0 ? -h : h, (i & 4) == 0 ? -h : h)); uv.Add(Vector2.zero); }
        return Make("Fx storm air", v, uv, new List<int> { 0, 1, 2, 1, 3, 2, 4, 6, 5, 5, 6, 7, 0, 2, 4, 2, 6, 4, 1, 5, 3, 3, 5, 7, 2, 3, 6, 3, 7, 6, 0, 4, 1, 1, 4, 5 });
    }

    /// <summary>Flat unit square facing up (puddles; the shader cuts the shape).</summary>
    public static Mesh Disc() => Make("Fx puddle",
        new List<Vector3> { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) },
        new List<Vector2> { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) }, new List<int> { 0, 1, 2, 0, 2, 3 });

    /// <summary>Low drift of sand, 1 m across and 1 m high (scaled flat): steep on one side like a small dune.</summary>
    public static Mesh Mound()
    {
        const int rings = 5, seg = 16;
        var v = new List<Vector3> { new Vector3(0.08f, 1f, 0f) }; var uv = new List<Vector2> { Vector2.zero }; var t = new List<int>();
        for (int r = 1; r <= rings; r++) for (int s = 0; s < seg; s++)
        {
            float k = r / (float)rings, a = s * 6.2832f / seg, h = 0.5f + 0.5f * Mathf.Cos(k * 3.1416f);
            float wob = 1f + 0.12f * Mathf.Sin(a * 3f + 1f), x = Mathf.Cos(a) * k * 0.5f * wob + 0.08f * (1f - k);
            v.Add(new Vector3(x, r == rings ? -0.15f : h, Mathf.Sin(a) * k * 0.5f * wob)); uv.Add(new Vector2(x, Mathf.Sin(a) * k * 0.5f));
        }
        for (int s = 0; s < seg; s++)
        {
            int n = (s + 1) % seg;
            t.Add(0); t.Add(1 + n); t.Add(1 + s);
            for (int r = 0; r < rings - 1; r++)
            {
                int a = 1 + r * seg + s, b = 1 + r * seg + n, c = a + seg, d = b + seg;
                t.Add(a); t.Add(b); t.Add(c); t.Add(b); t.Add(d); t.Add(c);
            }
        }
        return Make("Fx sand drift", v, uv, t);
    }

    /// <summary>Curved sheets of the haboob front (layers one behind the other), facing +z, foot at y 0.</summary>
    public static Mesh Curtain(float radius, float halfAngle, float height, int layers)
    {
        const int seg = 28;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>(); var t = new List<int>();
        for (int l = layers - 1; l >= 0; l--)   // the far sheet first: they blend in mesh order
        {
            int b = v.Count; float back = l * 32f, h = height * (1f + 0.18f * l);
            for (int i = 0; i <= seg; i++)
            {
                float a = Mathf.Lerp(-halfAngle, halfAngle, i / (float)seg) * Mathf.Deg2Rad;
                // the middle comes first, the wings hang back
                float x = Mathf.Sin(a) * radius, z = (Mathf.Cos(a) - 1f) * radius * 0.45f - back;
                for (int y = 0; y < 2; y++)
                {
                    v.Add(new Vector3(x, y * h, z - y * 18f)); uv.Add(new Vector2(a * radius / 100f, y)); c.Add(new Color(l / (float)Mathf.Max(1, layers), 0f, 0f, 1f));
                }
                if (i == 0) continue;
                int k = b + i * 2;
                t.Add(k - 2); t.Add(k - 1); t.Add(k); t.Add(k); t.Add(k - 1); t.Add(k + 1);
            }
        }
        return Make("Fx haboob front", v, uv, t, c, radius * 3f);
    }

    /// <summary>Upright ring around the origin (heat haze). uv.x 0..1 around, uv.y 0..1 up.</summary>
    public static Mesh Ring(float radius, float y0, float y1, int seg)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        for (int i = 0; i <= seg; i++)
        {
            float a = i * 6.2832f / seg;
            for (int y = 0; y < 2; y++) { v.Add(new Vector3(Mathf.Sin(a) * radius, y == 0 ? y0 : y1, Mathf.Cos(a) * radius)); uv.Add(new Vector2(i / (float)seg, y)); }
            if (i == 0) continue;
            int k = i * 2;
            t.Add(k - 2); t.Add(k - 1); t.Add(k); t.Add(k); t.Add(k - 1); t.Add(k + 1);
        }
        return Make("Fx haze ring", v, uv, t);
    }
}

/// <summary>
/// The night sky's stars: the bright stars people know (Orion, the Plough, Cassiopeia, the Summer Triangle, Suhail: Canopus, the
/// star Najdi farmers watch for the end of the heat...) at their real places, plus faint ones and the Milky Way band. One mesh, one draw call. The dome
/// turns with the night around the pole at the map's latitude.
/// </summary>
public static class StarDome
{
    // right ascension (hours), declination (degrees), magnitude, warmth (0 blue .. 1 orange)
    private static readonly float[] bright =
    {
        6.75f,-16.7f,-1.5f,0f,  6.40f,-52.7f,-0.7f,0.2f,  14.26f,19.2f,0f,0.9f,  18.62f,38.8f,0f,0f,  5.28f,46.0f,0.1f,0.4f,  5.24f,-8.2f,0.1f,0f,  7.66f,5.2f,0.4f,0.2f,
        5.92f,7.4f,0.5f,1f,  19.85f,8.9f,0.8f,0.1f,  4.60f,16.5f,0.9f,1f,  16.49f,-26.4f,1f,1f,  13.42f,-11.2f,1f,0f,  7.76f,28.0f,1.1f,0.7f,  22.96f,-29.6f,1.2f,0.1f,  20.69f,45.3f,1.3f,0f,
        10.14f,12.0f,1.4f,0f,  7.58f,31.9f,1.6f,0f,  5.42f,6.3f,1.6f,0f,  5.44f,28.6f,1.7f,0f,  5.60f,-1.2f,1.7f,0f,  5.68f,-1.9f,1.8f,0f,  5.53f,-0.3f,2.2f,0f,  5.80f,-9.7f,2.1f,0f,
        11.06f,61.8f,1.8f,0.6f,  11.03f,56.4f,2.4f,0f,  11.90f,53.7f,2.4f,0f,  12.26f,57.0f,3.3f,0f,  12.90f,56.0f,1.8f,0f,  13.40f,54.9f,2.2f,0f,  13.79f,49.3f,1.9f,0f,
        2.53f,89.3f,2f,0.3f,  14.85f,74.2f,2.1f,0.8f,  0.68f,56.5f,2.2f,0.7f,  0.15f,59.1f,2.3f,0.2f,  0.95f,60.7f,2.2f,0f,  1.43f,60.2f,2.7f,0f,  1.91f,63.7f,3.4f,0f,
        3.41f,49.9f,1.8f,0.3f,  3.14f,41.0f,2.1f,0f,  2.12f,23.5f,2f,0.6f,  0.14f,29.1f,2.1f,0f,  1.16f,35.6f,2.1f,0.9f,  2.07f,42.3f,2.1f,0.6f,  23.08f,15.2f,2.5f,0f,  23.06f,28.1f,2.4f,0.9f,
        0.22f,15.2f,2.8f,0f,  3.79f,24.1f,2.9f,0f,  3.77f,24.4f,3.7f,0f,  3.75f,24.1f,3.7f,0f,  3.82f,24.1f,3.6f,0f,  17.56f,-37.1f,1.6f,0f,  18.40f,-34.4f,1.8f,0f,  17.62f,-43.0f,1.9f,0.2f,
        16.00f,-22.6f,2.3f,0f,  18.92f,-26.3f,2f,0f,  17.58f,12.6f,2.1f,0.1f,  15.58f,26.7f,2.2f,0f,  20.37f,40.3f,2.2f,0.2f,  20.77f,34.0f,2.5f,0.5f,  19.51f,28.0f,3.1f,0.6f,  19.75f,45.1f,2.9f,0f,
        11.82f,14.6f,2.1f,0f,  10.33f,19.8f,2.1f,0.6f,  11.24f,20.5f,2.6f,0f,  9.46f,-8.7f,2f,0.8f,  7.14f,-26.4f,1.8f,0.2f,  6.98f,-29.0f,1.5f,0f,  6.38f,-18.0f,2f,0f,  6.63f,16.4f,1.9f,0f,
        8.16f,-47.3f,1.8f,0f,  8.38f,-59.5f,1.9f,0.8f,  5.55f,-17.8f,2.6f,0.2f,  21.74f,9.9f,2.4f,0.8f,  21.31f,62.6f,2.5f,0f,  0.73f,-18.0f,2f,0.6f
    };
    public static int Bright => bright.Length / 4;

    /// <summary>Direction of a star in the dome's own space (y = north pole).</summary>
    public static Vector3 Dir(float ra, float dec)
    {
        float a = ra / 24f * 6.2832f, d = dec * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(d) * Mathf.Sin(a), Mathf.Sin(d), Mathf.Cos(d) * Mathf.Cos(a));
    }

    /// <summary>Turn of the dome: its pole stands in the north (+z) at the latitude, and it goes round once a day.</summary>
    public static Quaternion Turn(float dayProgress, float latitude) => Quaternion.Euler(90f - latitude, 0f, 0f) * Quaternion.Euler(0f, -dayProgress * 361f - 100f, 0f);

    public static Mesh Build(float radius, int faint)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>(); var t = new List<int>();
        for (int i = 0; i + 3 < bright.Length; i += 4)
        {
            float k = Mathf.Clamp01((4f - bright[i + 2]) / 5f);
            Color col = Color.Lerp(new Color(0.75f, 0.85f, 1f), new Color(1f, 0.74f, 0.5f), bright[i + 3]);
            Star(v, uv, c, t, Dir(bright[i], bright[i + 1]) * radius, radius * Mathf.Lerp(0.004f, 0.0085f, k), new Color(col.r, col.g, col.b, 0.35f + 0.65f * k));
        }
        uint seed = 4242;
        // plane of the Milky Way: pole at 12.86 h, +27.1 degrees
        Vector3 pole = Dir(12.86f, 27.1f);
        for (int n = 0, tries = 0; n < faint && tries < faint * 12; tries++)
        {
            float z = FxRandom.Next(ref seed) * 2f - 1f, a = FxRandom.Next(ref seed) * 6.2832f, r = Mathf.Sqrt(1f - z * z);
            var d = new Vector3(Mathf.Cos(a) * r, z, Mathf.Sin(a) * r);
            float band = Mathf.Abs(Vector3.Dot(d, pole));
            if (FxRandom.Next(ref seed) > 0.18f + 0.82f * Mathf.Exp(-band * band * 40f)) continue;
            float k = FxRandom.Next(ref seed); k *= k;
            Star(v, uv, c, t, d * radius, radius * Mathf.Lerp(0.0022f, 0.0036f, k), new Color(0.85f, 0.9f, 0.7f + 0.3f * FxRandom.Next(ref seed), 0.16f + 0.3f * k));
            n++;
        }
        var m = new Mesh { name = "Stars" };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetColors(c); m.SetTriangles(t, 0);
        m.bounds = new Bounds(Vector3.zero, Vector3.one * radius * 2f);
        return m;
    }

    private static void Star(List<Vector3> v, List<Vector2> uv, List<Color> c, List<int> t, Vector3 p, float s, Color col)
    {
        Vector3 n = p.normalized, x = Vector3.Cross(Mathf.Abs(n.y) > 0.9f ? Vector3.right : Vector3.up, n).normalized * s, y = Vector3.Cross(n, x);
        int b = v.Count;
        v.Add(p - x - y); v.Add(p - x + y); v.Add(p + x + y); v.Add(p + x - y);
        uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(0f, 1f)); uv.Add(new Vector2(1f, 1f)); uv.Add(new Vector2(1f, 0f));
        for (int i = 0; i < 4; i++) c.Add(col);
        t.Add(b); t.Add(b + 1); t.Add(b + 2); t.Add(b); t.Add(b + 2); t.Add(b + 3);
    }
}
