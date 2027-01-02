using System;
using UnityEngine;

/// <summary>The icons of the greenhouse screen, drawn in code (no picture files): soft shapes, made once.</summary>
public static class CareArt
{
    private const int Px = 96;
    private static readonly Color Nothing = new Color(0f, 0f, 0f, 0f);
    private static Sprite star, disc, happy, sad;
    private static readonly Sprite[] icons = new Sprite[5];

    public static Sprite Star => star != null ? star : star = Draw((x, y) =>
    {
        float a = Mathf.Atan2(x, y), r = Mathf.Sqrt(x * x + y * y), k = Mathf.Abs(Mathf.Repeat(a / (Mathf.PI * 0.4f), 1f) - 0.5f) * 2f;
        return r < Mathf.Lerp(0.45f, 0.98f, k * k) ? Color.white : Nothing;
    });

    public static Sprite Disc => disc != null ? disc : disc = Draw((x, y) => In(x, y, 0f, 0f, 0.98f, 0.98f) ? Color.white : Nothing);

    public static Sprite Face(bool glad)
    {
        var have = glad ? happy : sad; if (have != null) return have;
        var s = Draw((x, y) =>
        {
            var ink = new Color(0.08f, 0.16f, 0.1f);
            if (In(x, y, -0.25f, 0.02f, 0.09f, 0.12f) || In(x, y, 0.25f, 0.02f, 0.09f, 0.12f)) return ink;
            float mouth = glad ? -0.42f + x * x * 1.1f : -0.3f - x * x * 1.1f;
            if (Mathf.Abs(x) < 0.34f && Mathf.Abs(y - mouth) < 0.07f) return ink;
            if (In(x, y, 0f, -0.12f, 0.68f, 0.68f)) return glad ? new Color(0.55f, 0.85f, 0.35f) : new Color(0.82f, 0.74f, 0.32f);
            float lean = glad ? 0.72f : 0.55f;   // the two leaves on top hang when the plant is not happy
            if (In(x, y, -0.3f, lean, 0.3f, 0.15f) || In(x, y, 0.3f, lean, 0.3f, 0.15f)) return new Color(0.25f, 0.65f, 0.3f);
            return Nothing;
        });
        if (glad) happy = s; else sad = s;
        return s;
    }

    public static Sprite Icon(Care c)
    {
        int i = (int)c; if (icons[i] != null) return icons[i];
        return icons[i] = Draw((x, y) => Shape(c, x, y) ? Color.white : Nothing);
    }

    private static bool In(float x, float y, float cx, float cy, float rx, float ry)
    {
        float dx = (x - cx) / rx, dy = (y - cy) / ry; return dx * dx + dy * dy < 1f;
    }

    private static bool Shape(Care c, float x, float y)
    {
        if (c == Care.Water) return In(x, y, 0f, -0.3f, 0.55f, 0.55f) || (y > -0.15f && y < 0.85f && Mathf.Abs(x) < (0.85f - y) * 0.52f);
        if (c == Care.Air)   // three gusts
        {
            for (int k = -1; k <= 1; k++) if (Mathf.Abs(y - k * 0.42f - Mathf.Sin(x * 4f) * 0.12f) < 0.1f && Mathf.Abs(x - k * 0.1f) < 0.72f) return true;
            return false;
        }
        if (c == Care.Light)
        {
            float r = Mathf.Sqrt(x * x + y * y), a = Mathf.Repeat(Mathf.Atan2(y, x) / (Mathf.PI * 0.25f), 1f);
            return r < 0.4f || (r > 0.55f && r < 0.9f && Mathf.Abs(a - 0.5f) < 0.16f);
        }
        if (c == Care.Bees)
        {
            if (In(x, y, -0.25f, 0.38f, 0.24f, 0.36f) || In(x, y, 0.2f, 0.4f, 0.24f, 0.36f)) return true;
            return In(x, y, 0f, -0.18f, 0.7f, 0.46f) && Mathf.Abs(x + 0.08f) > 0.07f && Mathf.Abs(x - 0.28f) > 0.07f;
        }
        // a leaf under a magnifying glass
        float d = Mathf.Sqrt((x + 0.12f) * (x + 0.12f) + (y - 0.12f) * (y - 0.12f));
        if (d > 0.52f && d < 0.68f) return true;
        if (Mathf.Abs(y + x) < 0.11f && x > 0.3f && x < 0.85f) return true;
        return In(x, y, -0.12f, 0.12f, 0.34f, 0.2f);
    }

    private static Sprite Draw(Func<float, float, Color> at)
    {
        var tex = new Texture2D(Px, Px, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color[Px * Px];
        for (int j = 0; j < Px; j++)
            for (int i = 0; i < Px; i++)
            {
                Color sum = Nothing; float alpha = 0f;   // four looks per pixel: smooth edges
                for (int s = 0; s < 4; s++)
                {
                    var c = at((i + 0.25f + 0.5f * (s % 2)) / Px * 2f - 1f, (j + 0.25f + 0.5f * (s / 2)) / Px * 2f - 1f);
                    sum += c * c.a; alpha += c.a;
                }
                if (alpha > 0f) { sum = sum * (1f / alpha); sum.a = alpha / 4f; } else sum = new Color(1f, 1f, 1f, 0f);
                pixels[j * Px + i] = sum;
            }
        tex.SetPixels(pixels); tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, Px, Px), new Vector2(0.5f, 0.5f), Px);
    }
}
