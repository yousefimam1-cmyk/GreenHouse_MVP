using UnityEngine;

/// <summary>What the weather model needs to know about the world this frame (filled by WeatherFX; plain values in tests).</summary>
public struct WeatherIn
{
    public Weather weather;
    public float sun;            // WorldClock.SunHeight: 1 noon .. 0 horizon .. -1 midnight
    public float dayProgress;    // 0 = 06:00
    public float daySeconds;     // real seconds per in-game day
    public float wind, heat, humidity;   // 0..1
    public bool green;           // a map with canals (Delta)
    public bool storm;           // a haboob is running
    public float stormT, stormSeconds;   // 0..1 through the storm, and its real length
    public bool calm;            // Settings > Calm effects
}

/// <summary>
/// The state of the air and the ground, as plain numbers (no Unity objects: tested headless). WeatherFX turns them into
/// particles, puddles, stars and dust drifts. Every value moves smoothly; nothing here jumps or flashes.
/// </summary>
public class WeatherModel
{
    /// <summary>Rain falling now, water standing in puddles, mist, floating pollen, falling leaves, fireflies, stars: all 0..1.</summary>
    public float Rain, Puddles, Mist, Motes, Leaves, Fireflies, Stars, Haze;
    /// <summary>Sand a haboob left lying around, 0..1: blown and swept away over a day and a half, or washed off by rain.</summary>
    public float DustLeft;
    /// <summary>Dust in the air at the player from a haboob, 0..1.</summary>
    public float StormDust { get; private set; }
    private bool wasStorm; private float stormPeak;

    public const float RainEase = 8f, PuddleFill = 80f, DustDays = 1.5f;

    private float lastDay = -1f;

    public void Step(WeatherIn i, float dt)
    {
        // the clock jumped (sleep, a loaded game, a friend's calendar): the air is already as it should be at this hour
        float jump = Mathf.Abs(i.dayProgress - lastDay); bool jumped = lastDay < 0f || (jump > 0.01f && jump < 0.99f);
        lastDay = i.dayProgress;
        bool rain = i.weather == Weather.Rain;
        Rain = Mathf.MoveTowards(Rain, rain ? 1f : 0f, dt / RainEase);
        float dry = dt / Mathf.Max(60f, i.daySeconds * 0.2f) * (1f + 1.5f * i.heat);
        Puddles = Mathf.Clamp01(Puddles + (Rain > 0.3f ? dt / PuddleFill * Rain : -dry));

        // haboob: dust in the air follows the front; what fell out of it stays behind
        StormDust = i.storm ? HaboobFront.Density(i.stormT, i.stormSeconds) : Mathf.MoveTowards(StormDust, 0f, dt / 6f);
        if (i.storm) stormPeak = Mathf.Max(stormPeak, StormDust);
        if (i.storm) DustLeft = Mathf.Max(DustLeft, stormPeak * Mathf.Clamp01(i.stormT * 1.2f));
        else
        {
            if (wasStorm) DustLeft = Mathf.Max(DustLeft, stormPeak);
            stormPeak = 0f;
            DustLeft = Mathf.Max(0f, DustLeft - dt / Mathf.Max(30f, i.daySeconds * DustDays) - (Rain > 0.3f ? dt / 60f : 0f));
        }
        wasStorm = i.storm;

        bool clear = !i.storm && !rain;
        float ease = jumped ? 1f : dt / 20f;
        Mist = Mathf.MoveTowards(Mist, clear ? MistAt(i.dayProgress, Mathf.Max(i.humidity, Puddles * 0.6f)) * (1f - 0.7f * i.wind) : 0f, ease);
        // pollen shows best in low, warm light; the desert has less of it than the Delta
        float low = Mathf.Clamp01(i.sun * 6f) * Mathf.Lerp(1f, 0.45f, Mathf.Clamp01(i.sun));
        Motes = Mathf.MoveTowards(Motes, clear ? low * (i.green ? 1f : 0.55f) * (1f - 0.6f * i.wind) : 0f, ease);
        Leaves = Mathf.MoveTowards(Leaves, clear && i.sun > -0.2f ? Mathf.Clamp01(0.15f + i.wind) * (i.green ? 1f : 0.4f) : 0f, ease);
        Fireflies = Mathf.MoveTowards(Fireflies, clear && i.green && i.sun < -0.12f && i.wind < 0.6f ? 1f : 0f, ease);
        Stars = Mathf.MoveTowards(Stars, StarsAt(i.sun) * (i.storm || rain ? 0f : i.weather == Weather.Cloudy ? 0.25f : 1f), jumped ? 1f : dt / 10f);
        Haze = i.calm ? 0f : Mathf.MoveTowards(Haze, clear ? Mathf.Clamp01(i.heat * 1.3f - 0.2f) : 0f, ease);
    }

    /// <summary>Morning mist: gathers before dawn (04:00), thickest at 06:30, gone by 09:30.</summary>
    public static float MistAt(float p, float humidity)
    {
        float t = p > 0.5f ? p - 1f : p;                    // hours around 06:00
        float up = Mathf.Clamp01((t + 0.083f) / 0.09f), down = Mathf.Clamp01((0.146f - t) / 0.12f);
        return Mathf.Clamp01(humidity * 1.4f) * up * down;
    }

    /// <summary>Stars come out after dusk and fade before dawn.</summary>
    public static float StarsAt(float sun) => Mathf.Clamp01((-sun - 0.08f) / 0.25f);
}

/// <summary>
/// The front of a haboob, from the storm's own progress only (no state, so a loaded game or a co-op friend sees the same
/// wall): it stands on the horizon, rolls in, swallows the player, and thins out at the end.
/// </summary>
public static class HaboobFront
{
    public const float Start = 700f, Behind = -60f, MaxApproach = 45f, MaxClear = 30f;
    public static float Approach(float len) => Mathf.Min(MaxApproach, len * 0.2f);
    public static float Clear(float len) => Mathf.Min(MaxClear, len * 0.15f);

    /// <summary>Metres from the player to the wall (negative: it has passed).</summary>
    public static float Distance(float t, float len)
    {
        float s = Mathf.Clamp01(t) * len, a = Mathf.Max(0.01f, Approach(len));
        return Mathf.Lerp(Start, Behind, s / a);
    }

    /// <summary>Dust around the player, 0..1: nothing until the wall is close, full inside, fading at the end.</summary>
    public static float Density(float t, float len)
    {
        float hit = Mathf.Clamp01((90f - Distance(t, len)) / 130f);
        float end = Mathf.Clamp01((1f - Mathf.Clamp01(t)) * len / Mathf.Max(0.01f, Clear(len)));
        return Mathf.SmoothStep(0f, 1f, Mathf.Min(hit, end));
    }

    /// <summary>How solid the wall itself looks (it dissolves once it is behind the player).</summary>
    public static float WallAlpha(float t, float len)
    {
        float d = Distance(t, len);
        return Mathf.Clamp01((d - Behind) / 60f) * Mathf.Clamp01(t * len / 4f);
    }
}

/// <summary>
/// Breathing dust in a haboob: fills in about 75 seconds in the open (slower crouching), empties in 15 under a roof, in a
/// vehicle or after the storm. It slows you down and makes you thirsty; it never kills and never takes anything away.
/// </summary>
public class DustLungs
{
    public const float FillSeconds = 75f, EmptySeconds = 15f, SafeLimit = 0.6f;
    public float Dust { get; private set; }
    public float Worst { get; private set; }
    public bool Sheltered { get; private set; }

    public void Step(float air, bool sheltered, bool crouching, float dt)
    {
        Sheltered = sheltered;
        if (air > 0.25f && !sheltered) Dust = Mathf.Min(1f, Dust + dt / FillSeconds * air * (crouching ? 0.6f : 1f));
        else Dust = Mathf.Max(0f, Dust - dt / EmptySeconds);
        Worst = Mathf.Max(Worst, Dust);
    }

    /// <summary>Walking speed in the dust: 1 .. 0.6.</summary>
    public float Speed => 1f - 0.4f * Mathf.Clamp01((Dust - 0.25f) / 0.75f);
    public bool CanRun => Dust < 0.7f;
    /// <summary>End of the storm: true when the player kept out of the dust. Starts counting afresh.</summary>
    public bool Finish() { bool ok = Worst < SafeLimit; Worst = 0f; return ok; }
    public void Reset() { Dust = Worst = 0f; Sheltered = false; }
}

/// <summary>
/// Thunder far away: a strike every 16-45 seconds of steady rain, 2-8 km off. The light is a soft glow low on the horizon
/// (slow rise, slower fall, never two close together); calm effects leave only the sound event. Sound travels, compressed.
/// </summary>
public class DistantThunder
{
    public const float Rise = 0.35f, Fall = 1.6f, MinGap = 16f, MaxGap = 45f;
    public float Km { get; private set; }
    public float Bearing { get; private set; }
    public int Strikes { get; private set; }
    /// <summary>True for the one step in which the sound arrives.</summary>
    public bool Rumble { get; private set; }
    private float next = 6f, age = 99f, soundIn = -1f;

    public void Step(float rain, float dt, ref uint seed)
    {
        Rumble = false;
        age += dt;
        if (soundIn >= 0f) { soundIn -= dt; if (soundIn < 0f) Rumble = true; }
        if (rain < 0.6f) return;
        next -= dt;
        if (next > 0f) return;
        next = Mathf.Lerp(MinGap, MaxGap, FxRandom.Next(ref seed));
        Km = Mathf.Lerp(2f, 8f, FxRandom.Next(ref seed)); Bearing = FxRandom.Next(ref seed) * 360f;
        age = 0f; soundIn = 1f + Km * 0.9f; Strikes++;
    }

    /// <summary>Glow on the horizon now, 0..1 (always 0 with calm effects).</summary>
    public float Glow(bool calm)
    {
        if (calm || age > Rise + Fall) return 0f;
        float k = age < Rise ? age / Rise : 1f - (age - Rise) / Fall;
        return Mathf.SmoothStep(0f, 1f, k) * Mathf.Lerp(0.7f, 0.25f, (Km - 2f) / 6f);
    }
}

/// <summary>Small random generator of the effects: never touches UnityEngine.Random (game rolls stay the same with effects off).</summary>
public static class FxRandom
{
    public static uint Seed = 0x9E3779B9;
    public static float Next(ref uint s) { if (s == 0) s = 1; s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s & 0xFFFFFF) / 16777216f; }
    public static float Value => Next(ref Seed);
    public static float Range(float a, float b) => a + (b - a) * Next(ref Seed);
    /// <summary>Whole number of events for a rate this frame: the fraction becomes a chance, so no accumulators are kept.</summary>
    public static int Count(float expected) { if (expected <= 0f) return 0; int n = (int)expected; return n + (Next(ref Seed) < expected - n ? 1 : 0); }
    /// <summary>Same place, same number (puddles and drifts stay where they are).</summary>
    public static float Hash(int x, int z, int salt)
    {
        uint h = (uint)(x * 73856093) ^ (uint)(z * 19349663) ^ (uint)(salt * 83492791);
        h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
        return (h & 0xFFFFFF) / 16777216f;
    }
}
