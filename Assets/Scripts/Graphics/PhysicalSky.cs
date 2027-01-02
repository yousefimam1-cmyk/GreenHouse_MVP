using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

/// <summary>
/// The real sky of Medium, High and Ultra on PC: HDRP's physically based sky (air, dust and ozone scatter the one sun / moon
/// light), with aerial perspective, a sun disc, stars, and sunlight that turns orange by itself when it is low. DayNightCycle
/// drives it from the game clock; HdrpLook owns the volume. Low and phones keep the painted gradient sky.
/// All numbers are public so the robot can compare looks inside one build.
/// </summary>
public static class PhysicalSky
{
    /// <summary>Off = the painted sky everywhere (robot A/B).</summary>
    public static bool Allowed = true;
#if MAZRAA_URP
    public static bool On => false;
#else
    public static bool On => Allowed && Rp.IsHdrp && GraphicsEnhancer.Preset >= GraphicsEnhancer.PresetMedium;
#endif
    /// <summary>Sun scale (the air takes about a fifth of it at noon), sky light in the shade by day and by night, haze reach.</summary>
    public static float SunGain = 1.45f, SkyGain = 1.75f, ShadeDay = 1f, ShadeNight = 1.2f, HazeReach = 2f, TwilightLift = 1f;
    /// <summary>Dust in the air (share of light it takes from straight above): dry Najd, humid Delta.</summary>
    public static float DustNajd = 0.02f, DustDelta = 0.03f;

    /// <summary>Extra exposure (EV) while the sun is low: the eye opens up for the glow.</summary>
    public static float TwilightEV { get; private set; }
    /// <summary>What the air leaves of the sun's light now (1 = all); white when the painted sky is on.</summary>
    public static Color Transmittance { get; private set; } = Color.white;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Allowed = true; TwilightEV = 0f; Transmittance = Color.white; stars = null; lit = null; Dusk = 0f; lastAlt = 999f; hurry = 0; }

    // sun altitude (degrees) -> extra EV
    private static readonly Vector2[] lift = { new Vector2(-14f, 0f), new Vector2(-8f, 0.5f), new Vector2(-4f, 1f), new Vector2(0f, 1f), new Vector2(5f, 0.9f), new Vector2(12f, 0.7f), new Vector2(25f, 0.3f), new Vector2(42f, 0f) };
    public static float LiftFor(float alt)
    {
        if (alt <= lift[0].x) return lift[0].y;
        for (int i = 1; i < lift.Length; i++) if (alt < lift[i].x) return Mathf.Lerp(lift[i - 1].y, lift[i].y, (alt - lift[i - 1].x) / (lift[i].x - lift[i - 1].x));
        return lift[lift.Length - 1].y;
    }

    /// <summary>Share of red, green and blue sunlight that reaches the ground (same constants as HDRP's air, dust and ozone).</summary>
    public static Color TransmittanceFor(float alt, float dust)
    {
        if (alt <= -0.8f) return Color.black;
        float a = Mathf.Max(0f, alt), mass = 1f / (Mathf.Sin(a * Mathf.Deg2Rad) + 0.50572f * Mathf.Pow(a + 6.07995f, -1.6364f)), d = -(float)System.Math.Log(1f - Mathf.Clamp(dust, 0f, 0.9f)) * Mathf.Min(mass, 30f), edge = Mathf.Clamp01((alt + 0.8f) / 0.8f), o3 = Mathf.Min(mass, 12f);
        return new Color(Mathf.Exp(-0.0464f * mass - 0.013f * o3 - d) * edge, Mathf.Exp(-0.108f * mass - 0.0376f * o3 - d) * edge, Mathf.Exp(-0.2648f * mass - 0.0016f * o3 - d) * edge);
    }

    /// <summary>The sun above the air: near white at noon, warmer when it is low (so evenings are orange, not lemon).</summary>
    public static Color SunColor(float alt, bool morning)
    {
        float low = 1f - Mathf.Clamp01((alt - 2f) / 20f); return Color.Lerp(new Color(1f, 0.97f, 0.93f), morning ? new Color(1f, 0.86f, 0.72f) : new Color(1f, 0.86f, 0.72f), low * low);
    }

    /// <summary>1 while the sun is near the horizon: the shade gets a little more light then, and the picture a little less contrast.</summary>
    public static float Dusk { get; private set; }
    private static float lastAlt = 999f; private static int hurry;
    private static Light lit;
    private static Texture stars;

    /// <summary>Once a frame from DayNightCycle: light the sky from the sun (or moon) that was just placed.</summary>
    public static void Drive(Light sun, float alt, float moon, float grey, float storm, float weather)
    {
        if (!On) { TwilightEV = 0f; Transmittance = Color.white; if (lit != null) Sun(lit, false); lit = null; return; }
        bool delta = Vegetation.Current == Biome.Delta; float dust = delta ? DustDelta : DustNajd;
        Transmittance = moon > 0f ? TransmittanceFor(42f, dust) : TransmittanceFor(alt, dust);
        TwilightEV = LiftFor(alt) * TwilightLift * Mathf.Lerp(1f, 0.5f, storm);
        if (sun != null && lit != sun) { lit = sun; Sun(sun, true); }
#if !MAZRAA_URP
        if (sun != null)
        {
            var hd = sun.GetComponent<HDAdditionalLightData>();
            // the disc: as large and as bright as the picture can show, not the real 15000 times the sky
            if (hd != null) { float s = Mathf.Clamp01(weather) * (1f - storm); hd.diameterMultiplier = moon > 0f ? 2.6f : 1.7f; Color t = Color.white * (moon > 0f ? 0.015f : 0.025f * s * s); t.a = 1f; hd.surfaceTint = t.gamma; hd.flareMultiplier = moon > 0f ? 0.00003f : 0.00005f * s; }
        }
        Dusk = Mathf.Clamp01(1f - Mathf.Abs(alt - 1f) / 16f);
        var h = HdrpLook.Instance; var sky = h != null ? h.RealSky : null; if (sky == null) return;
        sky.skyIntensityMode.Override(SkyIntensityMode.Multiplier); sky.multiplier.Override(SkyGain * (1f + 0.45f * Mathf.Round(Dusk * 50f) / 50f));   // painters make the sky brighter than it is
        sky.aerosolDensity.Override(dust);
        sky.aerosolTint.Override(delta ? new Color(0.94f, 0.94f, 0.93f) : new Color(0.96f, 0.93f, 0.88f));
        sky.groundTint.Override(delta ? new Color(0.3f, 0.29f, 0.2f) : new Color(0.52f, 0.41f, 0.29f));   // the land below the horizon throws its colour up into the shade
        // bad weather takes the blue out; a dust wall turns everything brown
        sky.colorSaturation.Override(Mathf.Round(Mathf.Lerp(Mathf.Lerp(1f, 0.25f, grey), 0.15f, storm) * 100f) / 100f);
        Color tint = Color.Lerp(Color.white, new Color(1f, 0.72f, 0.44f), storm);
        // after a jump of the clock (sleep, load) the sky's light on the land follows at once, else in small steps
        if (Mathf.Abs(alt - lastAlt) > 1f) hurry = 40; lastAlt = alt; if (hurry > 0) hurry--;
        sky.updatePeriod.Override(hurry > 0 ? 0f : 0.4f);
        if (GraphicsEnhancer.Instance != null) GraphicsEnhancer.Instance.DayContrast(alt < -6f ? 0f : 1f - Dusk);
        float dusk = Mathf.Round(Mathf.Clamp01(1f - Mathf.Abs(alt - 1f) / 16f) * 50f) / 50f * (1f - grey) * (1f - storm);
        sky.horizonTint.Override(tint * Color.Lerp(Color.white, new Color(1f, 0.8f, 0.74f), dusk)); sky.zenithTint.Override(tint * Color.Lerp(new Color(0.88f, 0.95f, 1f), new Color(0.6f, 0.66f, 1f), dusk));
        float night = Mathf.Round(Mathf.Clamp01((-alt - 5f) / 8f) * 20f) / 20f * (1f - Mathf.Max(grey, storm));
        if (night > 0f && stars == null) { stars = Stars(); sky.spaceEmissionTexture.Override(stars); }
        sky.spaceEmissionMultiplier.Override(night * 0.07f);
#endif
    }

    private static void Sun(Light sun, bool on)
    {
#if !MAZRAA_URP
        var hd = sun.GetComponent<HDAdditionalLightData>(); if (hd == null) return;
        hd.interactsWithSky = on; if (!on) return;
        hd.diameterMultiplerMode = true; hd.flareSize = 14f; hd.flareFalloff = 3.5f; hd.flareTint = Color.white;
#endif
    }

#if !MAZRAA_URP
    /// <summary>A night sky drawn once: about 2600 stars of very different brightness, a few of them warm or blue.</summary>
    private static Texture Stars()
    {
        const int n = 512; var cube = new Cubemap(n, TextureFormat.RGBA32, false) { name = "Stars (runtime)", wrapMode = TextureWrapMode.Clamp }; var px = new Color32[n * n];
        for (int f = 0; f < 6; f++)
        {
            System.Array.Clear(px, 0, px.Length);
            for (int i = 0; i < 430; i++)
            {
                float u = FxRandom.Hash(i, f, 11), v = FxRandom.Hash(i, f, 23), b = FxRandom.Hash(i, f, 37), c = FxRandom.Hash(i, f, 51); b = 0.12f + 0.88f * b * b * b * b * b * b;
                int x = Mathf.Clamp((int)(u * n), 1, n - 2), y = Mathf.Clamp((int)(v * n), 1, n - 2); var col = c < 0.15f ? new Color(1f, 0.78f, 0.6f) : c > 0.8f ? new Color(0.7f, 0.82f, 1f) : Color.white;
                px[y * n + x] = Dim(col, b);
            }
            cube.SetPixelData(px, 0, (CubemapFace)f);
        }
        cube.Apply(false, true); return cube;
    }
    private static Color32 Dim(Color c, float k) => new Color32((byte)(c.r * k * 255f), (byte)(c.g * k * 255f), (byte)(c.b * k * 255f), 255);
#endif
}
