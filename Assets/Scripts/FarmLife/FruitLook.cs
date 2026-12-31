using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The fruit of a rare crop: a copy of the plant's material where only the fruit pixels of the atlas change (golden metal,
/// two-tone stripes, moon glow, electric shimmer); leaves and stems stay as they are. Fruit is found by its atlas cell
/// (BedCrops, Tools/blender/build_bedcrops.py) or by its red colour (the other crop atlases). Made once per material and kind.
/// </summary>
public static class FruitLook
{
    public const int Golden = 0, Giant = 1, Striped = 2, Moonlit = 3, Storm = 4;
    private static readonly Dictionary<Material, Material>[] made = new Dictionary<Material, Material>[5];
    private static readonly Color[] Glow = { new Color(0.22f, 0.14f, 0.01f), Color.black, new Color(0.05f, 0.04f, 0f), new Color(0.3f, 0.45f, 0.9f), new Color(0.5f, 0.3f, 1f) };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { for (int i = 0; i < made.Length; i++) made[i] = null; }

    /// <summary>Is this atlas point (uv 0..1) fruit in the BedCrops atlas? 4 x 4 cells counted from the top left.</summary>
    public static bool BedFruit(float u, float v)
    {
        int col = Mathf.Clamp((int)(u * 4f), 0, 3), row = Mathf.Clamp((int)((1f - v) * 4f), 0, 3), cell = row * 4 + col;
        if (cell == 9) return v * 4f - (3 - row) < 0.46f;   // the cucumber swatch in the lower part of "solid"
        return cell == 5 || cell >= 10;                      // lettuce; berry, melon, aubergine, red, gold, unripe
    }

    public static void Apply(GameObject plant, int kind)
    {
        if (kind == Giant || plant == null) return;
        var cache = made[kind] ?? (made[kind] = new Dictionary<Material, Material>());
        foreach (var r in plant.GetComponentsInChildren<MeshRenderer>(true))
        {
            var ms = r.sharedMaterials; if (ms == null) continue;
            for (int i = 0; i < ms.Length; i++)
            {
                if (ms[i] == null) continue;
                if (!cache.TryGetValue(ms[i], out var d) || d == null) { d = Make(ms[i], kind); cache[ms[i]] = d; cache[d] = d; }
                ms[i] = d;
            }
            r.sharedMaterials = ms;
        }
    }

    /// <summary>Night brightens the moon glow; the storm glow flickers.</summary>
    public static void Shimmer(float time, bool night)
    {
        for (int k = 3; k <= 4; k++)
        {
            if (made[k] == null) continue;
            float s = k == 3 ? (night ? 1f : 0.3f) : 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(time * 7f) * Mathf.Sin(time * 2.3f));
            foreach (var m in made[k].Values) if (m != null) m.SetColor("_EmissiveColor", Glow[k] * s);
        }
    }

    private static Material Make(Material source, int kind)
    {
        var m = new Material(source) { name = source.name + " (rare " + kind + ")" };
#if UNITY_5_3_OR_NEWER
        var src = Rp.GetBaseMap(source);
        if (src == null) return m;
        const int N = 1024;
        var pixels = Read(src, N, RenderTextureReadWrite.sRGB);
        var oldMask = source.HasProperty("_MaskMap") ? source.GetTexture("_MaskMap") : null;
        var mask = oldMask != null ? Read(oldMask, N, RenderTextureReadWrite.Linear) : null;
        if (mask == null) { mask = new Color32[N * N]; for (int i = 0; i < mask.Length; i++) mask[i] = new Color32(0, 255, 0, 60); }
        var glow = new Color32[N * N];
        bool bed = source.name.Contains("BedCrops");
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                int i = y * N + x;
                Color32 c = pixels[i];
                glow[i] = new Color32(0, 0, 0, 255);
                if (!(bed ? BedFruit((x + 0.5f) / N, (y + 0.5f) / N) : c.r > 90 && c.r > c.g * 1.25f)) continue;
                Color o = c; float l = o.r * 0.35f + o.g * 0.5f + o.b * 0.15f; Color n = o;
                bool stripe = (bed ? x / 16 : (x + y) / 9) % 2 == 0;
                if (kind == Golden) { n = new Color(1f, 0.74f, 0.16f) * (0.7f + 0.7f * l); mask[i] = new Color32(230, 255, 0, 190); }
                else if (kind == Striped) { n = stripe ? new Color(1f, 0.92f, 0.55f) : new Color(o.r * 0.8f, o.g * 0.35f, o.b * 0.6f); }
                else if (kind == Moonlit) n = Color.Lerp(o, new Color(0.72f, 0.84f, 1f), 0.75f);
                else if (kind == Storm) n = Color.Lerp(o, new Color(0.55f, 0.35f, 0.95f), 0.65f);
                n.a = o.a; pixels[i] = n;
                glow[i] = new Color32(255, 255, 255, 255);
            }
        Rp.SetBaseMap(m, Write(pixels, N, false));
        m.SetTexture("_MaskMap", Write(mask, N, true)); m.EnableKeyword("_MASKMAP");
        foreach (var p in new[] { "_MetallicRemapMax", "_SmoothnessRemapMax" }) m.SetFloat(p, 1f);
        m.SetTexture("_EmissiveColorMap", Write(glow, N, false)); m.EnableKeyword("_EMISSIVE_COLOR_MAP");
        m.SetFloat("_EmissiveExposureWeight", 0f);   // the glow is in screen brightness, day or night
        m.SetColor("_EmissiveColor", Glow[kind]);
#endif
        return m;
    }

#if UNITY_5_3_OR_NEWER
    private static Color32[] Read(Texture src, int n, RenderTextureReadWrite space)
    {
        var rt = RenderTexture.GetTemporary(n, n, 0, RenderTextureFormat.ARGB32, space);
        var was = RenderTexture.active;
        Graphics.Blit(src, rt);
        RenderTexture.active = rt;
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false, space == RenderTextureReadWrite.Linear);
        t.ReadPixels(new Rect(0, 0, n, n), 0, 0);
        RenderTexture.active = was;
        RenderTexture.ReleaseTemporary(rt);
        var p = t.GetPixels32();
        Object.Destroy(t);
        return p;
    }

    private static Texture2D Write(Color32[] p, int n, bool linear)
    {
        var t = new Texture2D(n, n, TextureFormat.RGBA32, true, linear);
        t.SetPixels32(p); t.Apply(true, true);
        return t;
    }
#endif
}
