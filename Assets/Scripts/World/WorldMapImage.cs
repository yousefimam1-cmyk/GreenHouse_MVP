using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A painted map of the open world (ground colours with hill shading, water, roads, yards), made once per world from the
/// same data as the world itself. North is up; the picture covers the whole square Layout.Min..Max. For the full map and
/// the minimap: WorldMapImage.Get() (null until the world is built).
/// </summary>
public static class WorldMapImage
{
    public const int Size = 1024;
    private static Texture2D tex; private static WorldLayout made;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { tex = null; made = null; }

    public static Texture2D Get()
    {
        var w = OpenWorld.Instance;
        if (w == null || !w.IsBuilt) return null;
        if (tex != null && made == w.Layout) return tex;
        if (tex != null) Object.Destroy(tex);
        made = w.Layout; tex = new Texture2D(Size, Size, TextureFormat.RGB24, true) { name = "World map", wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(Paint(w.Layout, w.Shape, Size)); tex.Apply(true, true);
        return tex;
    }

    public static Color32[] Paint(WorldLayout L, WorldShape S, int n)
    {
        var px = new Color32[n * n]; float step = L.Half * 2f / n; Vector3 o = L.Min; var h = new float[n * n];
        System.Threading.Tasks.Parallel.For(0, n, y => { for (int x = 0; x < n; x++) h[y * n + x] = S.Final(o.x + (x + 0.5f) * step, o.z + (y + 0.5f) * step); });
        System.Threading.Tasks.Parallel.For(0, n, y =>
        {
            for (int x = 0; x < n; x++)
            {
                float wx = o.x + (x + 0.5f) * step, wz = o.z + (y + 0.5f) * step; Color c;
                float gx = h[y * n + Mathf.Min(n - 1, x + 1)] - h[y * n + Mathf.Max(0, x - 1)], gz = h[Mathf.Min(n - 1, y + 1) * n + x] - h[Mathf.Max(0, y - 1) * n + x];
                if (S.Delta)
                {
                    int f = S.FieldAt(wx, wz, out float edge);
                    c = f == WorldShape.Rice ? new Color(0.6f, 0.72f, 0.34f) : f == WorldShape.Maize ? new Color(0.36f, 0.54f, 0.24f) : f == WorldShape.Cane ? new Color(0.5f, 0.66f, 0.32f) : f == WorldShape.Berseem ? new Color(0.45f, 0.62f, 0.3f) : f == WorldShape.Wheat ? new Color(0.8f, 0.7f, 0.38f) : f == WorldShape.Fallow ? new Color(0.5f, 0.4f, 0.3f) : f == WorldShape.Leafy ? new Color(0.38f, 0.55f, 0.28f) : new Color(0.55f, 0.62f, 0.4f);
                    if (edge < step * 0.6f) c *= 0.85f;
                }
                else
                {
                    c = Color.Lerp(new Color(0.85f, 0.68f, 0.48f), new Color(0.78f, 0.4f, 0.26f), S.RedSands(wx, wz)); c = Color.Lerp(c, new Color(0.7f, 0.58f, 0.44f), S.PlateauMask(wx, wz)); c = Color.Lerp(c, new Color(0.9f, 0.82f, 0.64f), S.WadiMask(wx, wz)); c = Color.Lerp(c, new Color(0.55f, 0.62f, 0.38f), S.OasisBasin(wx, wz) * 0.7f);
                }
                c = Color.Lerp(c, S.Delta ? new Color(0.62f, 0.52f, 0.4f) : new Color(0.76f, 0.6f, 0.45f), S.Built(wx, wz) * 0.8f);
                float shade = Mathf.Clamp(1f - (gx * 0.7f - gz * 0.7f) / step * -0.55f, 0.55f, 1.35f); c *= shade;
                float water = S.WaterAt(wx, wz); if (!float.IsNaN(water) && water > h[y * n + x]) c = new Color(0.25f, 0.5f, 0.6f);
                if (L.InCore(new Vector3(wx, 0f, wz))) c = new Color(0.55f, 0.5f, 0.32f);
                c.a = 1f; px[y * n + x] = c;
            }
        });
        foreach (var r in L.Roads)
        {
            if (r.ferry) continue;
            float half = Mathf.Max(r.highway ? 2.2f : r.asphalt ? 1.5f : 0.9f, r.width * 0.5f / step) * (n / 1024f); Color32 col = r.asphalt ? new Color(0.27f, 0.26f, 0.27f) : new Color(0.45f, 0.33f, 0.22f);
            for (int i = 1; i < r.path.Count; i++)
            {
                Vector3 a = (r.path[i - 1] - o) / step, b = (r.path[i] - o) / step; int x0 = Mathf.FloorToInt(Mathf.Min(a.x, b.x) - half), x1 = Mathf.CeilToInt(Mathf.Max(a.x, b.x) + half), y0 = Mathf.FloorToInt(Mathf.Min(a.z, b.z) - half), y1 = Mathf.CeilToInt(Mathf.Max(a.z, b.z) + half);
                for (int y = Mathf.Max(0, y0); y <= Mathf.Min(n - 1, y1); y++) for (int x = Mathf.Max(0, x0); x <= Mathf.Min(n - 1, x1); x++) if (WorldShape.Seg(new Vector3(x + 0.5f, 0f, y + 0.5f), a, b, out _) <= half) px[y * n + x] = col;
            }
        }
        return px;
    }
}
