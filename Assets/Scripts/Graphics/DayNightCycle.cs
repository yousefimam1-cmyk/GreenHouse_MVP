using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Moves the sun with the in-game clock on every preset (a tilted arc, moon at night), colours the gradient sky (HdrpLook.SetSky), dims light
/// and sky at night, and turns on vehicle headlights and lamps at the pads after dusk. Weather dims the sun too.
/// The scene's baked lighting stays as it is; this only drives the real-time sun, ambient and skybox exposure.
/// On HDRP the RenderSettings ambient / skybox are ignored: HdrpLook matches exposure and sky ambient to the sun set here
/// (the clear-noon intensity is recorded as HdrpLook.SunReference, so any light unit scale stays consistent).
/// </summary>
public class DayNightCycle : MonoBehaviour
{
    public static DayNightCycle Instance;
    public bool IsNight { get; private set; }

    private Light sun;
    private float sunIntensity = 1f, ambientIntensity = 1f, skyExposure = 1f;
    private Color ambientColor;
    private Material sky;
    private Quaternion sunBaseRot;
    private float weatherLight = -1f;
    private readonly List<Light> nightLights = new List<Light>();
    private static readonly Color Moon = new Color(0.74f, 0.83f, 1f);   // pale, not saturated: under pure blue light the red soil went black

    private void Awake() => Instance = this;

    private void Start()
    {
        sun = RenderSettings.sun;
        if (sun == null) foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) { sun = l; break; }
        if (sun != null) { sunIntensity = sun.intensity; sunBaseRot = sun.transform.rotation; HdrpLook.SetSunReference(sunIntensity); }
        ambientIntensity = RenderSettings.ambientIntensity;
        ambientColor = RenderSettings.ambientLight;
        if (RenderSettings.skybox != null && !Rp.IsHdrp)
        {
            // Work on a copy so Play mode never edits the skybox asset.
            sky = new Material(RenderSettings.skybox);
            RenderSettings.skybox = sky;
            if (sky.HasProperty("_Exposure")) skyExposure = sky.GetFloat("_Exposure");
        }
        Invoke(nameof(AddLights), 1.5f);
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void AddLights()
    {
        foreach (var v in FindObjectsByType<Vehicle>(FindObjectsSortMode.None))
        {
            if (v.transform.Find("Body/Headlamp") != null) continue;   // VehicleVisuals already gave it a headlamp: one beam, not three
            foreach (var x in new[] { -0.6f, 0.6f })
            {
                var go = new GameObject("Headlight");
                go.transform.SetParent(v.transform, false);
                go.transform.localPosition = new Vector3(x, 0.8f, 2.2f);
                go.transform.localRotation = Quaternion.Euler(8f, 0, 0);
                var l = go.AddComponent<Light>();
                l.type = LightType.Spot; l.range = 28f; l.spotAngle = 55f; Rp.LegacyLight(l, 2.5f); l.color = new Color(1f, 0.95f, 0.85f);
                l.shadows = LightShadows.None;
                nightLights.Add(l);
            }
        }
        foreach (var z in new[] { DeliveryZone.LoadingBay, DeliveryZone.Market })
        {
            if (z == null) continue;
            var go = new GameObject("Pad Lamp");
            go.transform.SetParent(z.transform, false);
            go.transform.localPosition = new Vector3(6.4f, 8.5f, 0);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.range = 22f; Rp.LegacyLight(l, 2f); l.color = new Color(1f, 0.8f, 0.55f);
            nightLights.Add(l);
        }
        // warm lamps where people work at night (no shadows: cheap)
        foreach (var name in new[] { "Animal Pen", "Roadside Stand", "Shop Stall", "Well", "GreenHouse", "GreenHouse-1", "Daily Quest Board", "Collection Crate" })
        {
            var at = GameObject.Find(name);
            if (at == null) continue;
            var go = new GameObject("Work Lamp");
            go.transform.SetParent(transform, false);
            go.transform.position = at.transform.position + Vector3.up * 3.4f;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.range = 16f; Rp.LegacyLight(l, 0.8f); l.color = new Color(1f, 0.72f, 0.42f);
            l.shadows = LightShadows.None;
            nightLights.Add(l);
        }
    }

    /// <summary>The sun's arc leans this far off the vertical (noon sun at 58 degrees, never straight overhead: shadows all day).</summary>
    public const float SunTilt = 32f;
    /// <summary>Moonlight and the night light level (exposure), as fractions of the clear-noon sun.</summary>
    public const float MoonLevel = 0.1f, NightLevel = 0.12f;
    /// <summary>The title screen is always shown in the late afternoon (long warm shadows); the game clock is not touched.</summary>
    public const float TitleHour = 16.8f;   // golden hour over the home yard
    /// <summary>Sun altitude in degrees (negative below the horizon).</summary>
    public float SunAltitude { get; private set; }

    // sky colours as seen on screen (linear): zenith, horizon, ground bounce
    private static readonly Color[] SkyNoon = { new Color(0.16f, 0.33f, 0.70f), new Color(0.64f, 0.70f, 0.80f), new Color(0.70f, 0.52f, 0.33f) };
    private static readonly Color[] SkyDawn = { new Color(0.14f, 0.26f, 0.6f), new Color(1f, 0.62f, 0.42f), new Color(0.24f, 0.16f, 0.11f) };
    private static readonly Color[] SkyDusk = { new Color(0.1f, 0.13f, 0.42f), new Color(1f, 0.42f, 0.15f), new Color(0.26f, 0.14f, 0.08f) };
    private static readonly Color[] SkyNight = { new Color(0.012f, 0.026f, 0.075f), new Color(0.03f, 0.055f, 0.13f), new Color(0.012f, 0.016f, 0.03f) };
    private static readonly Color SunReal = new Color(1f, 0.97f, 0.92f);   // above the air: the real sky colours it on the way down
    private static readonly Color StormSun = new Color(1f, 0.72f, 0.42f);
    private static readonly Color SunDay = new Color(1f, 0.93f, 0.82f), SunDawn = new Color(1f, 0.72f, 0.5f), SunDusk = new Color(1f, 0.52f, 0.24f);

    private static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

    private readonly Color[] skyNow = new Color[3];
    private void Update()
    {
        var clock = WorldClock.Instance;
        if (clock == null) return;
        float hours = GameMenu.OnTitle ? TitleHour : (6f + clock.DayProgress * 24f) % 24f;
        float a = (hours - 6f) / 12f * 180f;   // 0 at 06:00, 90 at noon, 180 at 18:00
        float alt = Mathf.Asin(Mathf.Cos(SunTilt * Mathf.Deg2Rad) * Mathf.Sin(a * Mathf.Deg2Rad)) * Mathf.Rad2Deg;
        SunAltitude = alt;
        bool morning = hours < 12f;
        // the weather's light changes in steps (cloudy 0.7, rain 0.45): ease it over a few seconds, no jump in light or exposure
        float wTarget = GameMenu.OnTitle ? 1f : clock.WeatherLight;
        weatherLight = weatherLight < 0f ? wTarget : Mathf.MoveTowards(weatherLight, wTarget, Time.deltaTime * 0.12f);
        float weather = weatherLight;
        float storm = WeatherFX.Instance != null && !GameMenu.OnTitle ? WeatherFX.Instance.Model.StormDust : 0f;
        // the real sky glows on its own while the sun is just below the horizon: there the light stays on until -7 degrees and only then becomes the moon
        bool real = PhysicalSky.On; float change = real ? -8.75f : -3.5f, discAmt = Smooth(-2f, 8f, alt);
        float sunAmt = real ? Smooth(-8.5f, -7f, alt) : discAmt, moonAmt = real ? Smooth(-9f, -13f, alt) : Smooth(-5f, -12f, alt);
        float day = Smooth(-12f, 6f, alt);           // sky: night .. day (the dusk glow outlasts the sun)
        float level = Smooth(-2f, 12f, alt);         // exposure: opens up as the sun goes, so 18:00 glows instead of going black
        float low = 1f - Smooth(3f, 24f, alt);       // how much of the dawn / dusk colours
        IsNight = alt < 3f;
        if (sun != null)
        {
            // Sun and moon share the one light. It is at zero between -5 and -2 degrees, which is when it changes sides: no pop.
            float yaw = sunBaseRot.eulerAngles.y;
            if (alt > change) sun.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.AngleAxis(SunTilt, Vector3.forward) * Quaternion.Euler(a, 0f, 0f);
            else sun.transform.rotation = Quaternion.Euler(42f, yaw + 160f, 0f);
            sun.intensity = Mathf.Max(1e-4f, sunIntensity * weather * (1f - 0.7f * storm) * (sunAmt * (real ? PhysicalSky.SunGain : Mathf.Lerp(0.75f, 1f, Smooth(8f, 35f, alt))) + moonAmt * MoonLevel));
            sun.color = alt > change ? real ? SunReal : Color.Lerp(SunDay, morning ? SunDawn : SunDusk, low) : Moon;
            if (storm > 0f) sun.color = Color.Lerp(sun.color, StormSun, storm);
            SunDisc.Set(sun, Mathf.Clamp01(weather) * (1f - storm) * (real ? discAmt : sunAmt + 0.35f * moonAmt));
            HdrpLook.SetLightLevel(sunIntensity * weather * Mathf.Lerp(NightLevel, 1f, level));
        }
        PhysicalSky.Drive(sun, alt, alt > change ? 0f : Mathf.Max(0.001f, moonAmt), Mathf.Clamp01((1f - weather) * 1.4f), storm, weather);
        // sky: night -> twilight -> day; dawn is pink and cool, dusk is deep orange; bad weather greys it
        var twi = morning ? SkyDawn : SkyDusk;
        float grey = Mathf.Clamp01((1f - weather) * 1.4f);
        var c = skyNow;   // (no array per frame)
        for (int i = 0; i < 3; i++)
        {
            Color k = Color.Lerp(SkyNight[i], Color.Lerp(SkyNoon[i], twi[i], low), day);
            float lum = k.r * 0.3f + k.g * 0.55f + k.b * 0.15f;
            c[i] = Color.Lerp(k, new Color(lum * 0.78f, lum * 0.8f, lum * 0.84f), grey);
            if (storm > 0f) c[i] = Color.Lerp(c[i], new Color(lum * 1.05f, lum * 0.76f, lum * 0.47f), storm * 0.9f);   // the light under a dust wall is brown, not blue
        }
        HdrpLook.SetSky(c[0], c[1], c[2]);
        if (Rp.IsHdrp) { foreach (var nl in nightLights) if (nl != null) nl.enabled = IsNight; return; }   // legacy ambient: never written on HDRP
        RenderSettings.ambientIntensity = ambientIntensity * Mathf.Lerp(0.55f, 1f, day);
        RenderSettings.ambientLight = Color.Lerp(Color.Lerp(ambientColor * 0.6f, Moon * 0.45f, 0.3f), ambientColor, day);
        if (sky != null && sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", skyExposure * Mathf.Lerp(0.35f, 1f, day));
        foreach (var l in nightLights) if (l != null) l.enabled = IsNight;
    }
}
