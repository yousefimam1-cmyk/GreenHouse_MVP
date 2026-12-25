using UnityEngine;

public enum Season { Spring, Summer, Autumn, Winter }
public enum Weather { Sunny, Cloudy, Rain, Heatwave }

/// <summary>
/// In-game calendar: days, four seasons and daily weather (rolled per Saudi climate, Al-Qassim: rare rain, mostly in winter
/// and spring; long hot summers with frequent heatwaves). Rain waters every field; heatwaves dry them twice as fast. Saved.
/// </summary>
public class WorldClock : MonoBehaviour
{
    public static WorldClock Instance;

    [Tooltip("Real seconds per in-game day (set from Settings > Day length)")] public float secondsPerDay = 1440f;
    [Tooltip("Days per season")] public int daysPerSeason = 5;

    public int Day { get; private set; }               // 1-based day of the whole game
    public float DayProgress { get; private set; }     // 0..1 through the current day
    public Weather Weather { get; private set; }
    public Season Season => (Season)(((Day - 1) / Mathf.Max(1, daysPerSeason)) % 4);
    public int DayOfSeason => (Day - 1) % Mathf.Max(1, daysPerSeason) + 1;

    /// <summary>Co-op client: the host's calendar is applied every second (ApplyRemote); the day doesn't roll over here.</summary>
    public bool FollowRemote { get; set; }

    public static event System.Action<int> DayStarted;
    public static event System.Action<Season> SeasonChanged;
    public static event System.Action<Weather> WeatherChanged;
    /// <summary>Real seconds of game time passed at once (sleeping); raised before the new day starts.</summary>
    public static event System.Action<float> TimeSkipped;
    /// <summary>1 at the default 24-minute day. Production timers are multiplied by it, so the day length setting changes the pace, not the income.</summary>
    public static float DayScale => Instance != null ? Mathf.Max(10f, Instance.secondsPerDay) / 1440f : 1f;
    /// <summary>18:00 to 06:00.</summary>
    public bool IsNight => DayProgress >= 0.5f;

    /// <summary>The first evening of a new farm: it starts at 16:30 in low golden light and the sun takes its time (about 25 real
    /// minutes to 18:00), so the first harvest, sale and wall fit into one evening. From 18:00 the clock runs as always.</summary>
    public const float FirstEveningPace = 0.06f;
    private const string EveningKey = "mazraa.firstEvening";
    private bool firstEvening;
    public void BeginFirstEvening()
    {
        if (Day != 1 || FollowRemote) return;
        firstEvening = true; SaveData.SetInt(EveningKey, 1);
        DayProgress = 0.4375f;
        SaveState();
    }

    /// <summary>Sleep until 06:00: the skipped hours pass for beds, animals, fields and the grid, then the new day starts.</summary>
    public bool Sleep()
    {
        if (!SleepSystem.CanSleepNow(this) || FollowRemote) return false;
        float skipped = (1f - DayProgress) * secondsPerDay;
        DayProgress = 0f;
        TimeSkipped?.Invoke(skipped);
        NextDay();
        return true;
    }

    private ParticleSystem rain;
    private Light sun;
    private float sunBaseIntensity = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { DayStarted = null; SeasonChanged = null; WeatherChanged = null; TimeSkipped = null; }

    private void Awake()
    {
        Instance = this;
        secondsPerDay = GameSettings.SecondsPerDay;     // Settings > Game > Time scale / Day length (default 24 real minutes)
        Day = Mathf.Max(1, SaveData.GetInt("mazraa.day", 1));
        DayProgress = SaveData.GetFloat("mazraa.dayProgress", 0.25f);
        Weather = (Weather)SaveData.GetInt("mazraa.weather", 0);
        LoadForecast();
        firstEvening = SaveData.GetInt(EveningKey, 0) == 1;
    }

    // ---------------------------------------------------------------- forecast (FS parity: weather tab of the farm menu)
    public const int ForecastDays = 5;
    private readonly System.Collections.Generic.List<Weather> forecast = new System.Collections.Generic.List<Weather>();

    /// <summary>Weather of the next days (index 0 = tomorrow). Pre-rolled, so the forecast is what will happen; saved.</summary>
    public System.Collections.Generic.IReadOnlyList<Weather> Forecast { get { FillForecast(); return forecast; } }

    /// <summary>Season of a future day.</summary>
    public Season SeasonOf(int day) => (Season)(((Mathf.Max(1, day) - 1) / Mathf.Max(1, daysPerSeason)) % 4);

    /// <summary>Day / night temperature (C) for a season and weather on this map (Najd: hot summers; milder regions cooler).</summary>
    public static Vector2 Temperature(Season s, Weather w)
    {
        // season means of the monthly averages of Buraydah and Kafr El-Sheikh (plan REALISM.md, section 4)
        bool delta = Regions.CurrentId == "nile_delta";
        float hi = delta ? (s == Season.Summer ? 34f : s == Season.Spring ? 27f : s == Season.Autumn ? 30f : 21f) : s == Season.Summer ? 43f : s == Season.Spring ? 33f : s == Season.Autumn ? 34f : 22f;
        float lo = delta ? (s == Season.Summer ? 22f : s == Season.Spring ? 14f : s == Season.Autumn ? 18f : 10f) : s == Season.Summer ? 25f : s == Season.Spring ? 17f : s == Season.Autumn ? 19f : 7f;
        if (w == Weather.Heatwave) { hi += 5f; lo += 3f; }
        else if (w == Weather.Rain) { hi -= 6f; lo -= 2f; }
        else if (w == Weather.Cloudy) { hi -= 3f; }
        var region = Regions.Current;
        if (!delta && region != null && region.heat < 1f) { hi -= (1f - region.heat) * 8f; lo -= (1f - region.heat) * 4f; }
        return new Vector2(Mathf.Round(hi), Mathf.Round(lo));
    }

    private void FillForecast()
    {
        while (forecast.Count < ForecastDays) forecast.Add(RollFor(SeasonOf(Day + forecast.Count + 1)));
    }

    private void LoadForecast()
    {
        forecast.Clear();
        string s = SaveData.GetString("mazraa.forecast", "");
        foreach (var part in s.Split(','))
        {
            int w;
            if (int.TryParse(part, out w) && w >= 0 && w <= 3 && forecast.Count < ForecastDays) forecast.Add((Weather)w);
        }
    }

    private string ForecastText()
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < forecast.Count; i++) { if (i > 0) sb.Append(','); sb.Append((int)forecast[i]); }
        return sb.ToString();
    }

    private void Start()
    {
        sun = RenderSettings.sun;
        if (sun == null) foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) { sun = l; break; }
        if (sun != null) { sunBaseIntensity = sun.intensity; HdrpLook.SetSunReference(sunBaseIntensity); }
        BuildRain();
        ApplyWeatherVisuals();
        InvokeRepeating(nameof(SaveState), 10f, 10f);
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void Update()
    {
        DayProgress += Time.deltaTime / Mathf.Max(10f, secondsPerDay) * (Day == 1 && firstEvening && DayProgress < 0.5f ? FirstEveningPace : 1f);
        if (FollowRemote) DayProgress = Mathf.Min(DayProgress, 0.9999f);
        else if (DayProgress >= 1f)
        {
            DayProgress -= 1f;
            NextDay();
        }
        if (rain != null && Camera.main != null) rain.transform.position = Camera.main.transform.position + Vector3.up * 12f;
        else if (rain != null && Vehicle.Current != null) rain.transform.position = Vehicle.Current.transform.position + Vector3.up * 14f;
    }

    /// <summary>Skip to the next morning (used by beds, and for testing).</summary>
    public void NextDay()
    {
        Season before = Season;
        Day++;
        RollWeather();
        DayStarted?.Invoke(Day);
        if (Season != before) SeasonChanged?.Invoke(Season);
        SaveState();
        if (UIManager.Instance != null)
            UIManager.Instance.ShowAlertMessage(Loc.Display(Loc.Raw("Day") + " " + Day + " - " + SeasonName() + " - " + WeatherName()));
    }

    private void RollWeather()
    {
        FillForecast();
        Weather = forecast[0];
        forecast.RemoveAt(0);
        FillForecast();
        ApplyWeatherVisuals();
        WeatherChanged?.Invoke(Weather);
    }

    private static Weather RollFor(Season season)
    {
        Weather weather;
        float r = Random.value;
        switch (season)
        {
            case Season.Winter: weather = r < 0.15f ? Weather.Rain : r < 0.35f ? Weather.Cloudy : Weather.Sunny; break;
            case Season.Spring: weather = r < 0.10f ? Weather.Rain : r < 0.25f ? Weather.Heatwave : r < 0.40f ? Weather.Cloudy : Weather.Sunny; break;
            case Season.Summer: weather = r < 0.55f ? Weather.Heatwave : r < 0.62f ? Weather.Cloudy : Weather.Sunny; break;
            default: weather = r < 0.05f ? Weather.Rain : r < 0.25f ? Weather.Heatwave : r < 0.40f ? Weather.Cloudy : Weather.Sunny; break;
        }
        // Region climate (Regions): fewer heatwaves in milder regions, a little extra rain in wetter ones.
        var region = Regions.Current;
        if (region != null)
        {
            if (weather == Weather.Heatwave && region.heat < 1f && Random.value > region.heat) weather = Weather.Sunny;
            else if (weather != Weather.Rain && region.rain > 0f && season != Season.Summer && Random.value < region.rain) weather = Weather.Rain;
        }
        return weather;
    }

    private void BuildRain()
    {
        if (MazraaFx.Template() != null) return;   // WeatherFX draws the rain (stops at roofs, splashes, puddles)
        var go = new GameObject("Rain");
        go.transform.SetParent(transform, false);
        rain = go.AddComponent<ParticleSystem>();
        rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = rain.main;
        main.startLifetime = 1.4f; main.startSpeed = 18f; main.startSize = 0.05f; main.maxParticles = 3000;
        main.startColor = new Color(0.75f, 0.82f, 0.9f, 0.6f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0.4f;
        var em = rain.emission; em.rateOverTime = 1500f;
        var shape = rain.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(40f, 40f, 1f);
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.renderMode = ParticleSystemRenderMode.Stretch;
        pr.lengthScale = 6f;
        pr.sharedMaterial = Build.Mat(new Color(0.75f, 0.82f, 0.9f, 1f), 0.3f, 0f, new Color(0.22f, 0.25f, 0.29f));   // lit from inside a little: the streaks were black against the sky
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private void ApplyWeatherVisuals()
    {
        if (rain != null)
        {
            if (Weather == Weather.Rain && !rain.isPlaying) rain.Play();
            else if (Weather != Weather.Rain && rain.isPlaying) rain.Stop();
        }
        if (sun != null && DayNightCycle.Instance == null) sun.intensity = sunBaseIntensity * WeatherLight;
    }

    private void SaveState()
    {
        SaveData.SetInt("mazraa.day", Day);
        SaveData.SetFloat("mazraa.dayProgress", DayProgress);
        SaveData.SetInt("mazraa.weather", (int)Weather);
        SaveData.SetString("mazraa.forecast", ForecastText());
        SaveData.Save();
    }

    /// <summary>Co-op: take the host's day, time and weather (also used to restore your own calendar after leaving).</summary>
    public void ApplyRemote(int day, float progress, Weather weather)
    {
        Season before = Season;
        bool newDay = day > Day;
        Day = Mathf.Max(1, day);
        DayProgress = Mathf.Clamp(progress, 0f, 0.9999f);
        if (weather != Weather) { Weather = weather; ApplyWeatherVisuals(); WeatherChanged?.Invoke(Weather); }
        if (newDay) DayStarted?.Invoke(Day);
        if (Season != before) SeasonChanged?.Invoke(Season);
    }

    public void ResetCalendar()
    {
        Day = 1; DayProgress = 0.25f; Weather = Weather.Sunny;
        forecast.Clear();
        ApplyWeatherVisuals();
        SaveState();
    }

    /// <summary>Sunlight multiplier from the weather.</summary>
    public float WeatherLight => Weather == Weather.Rain ? 0.45f : Weather == Weather.Cloudy ? 0.7f : Weather == Weather.Heatwave ? 1.2f : 1f;

    /// <summary>Clock text for the HUD, e.g. 07:30 (day starts at 06:00).</summary>
    public string TimeText()
    {
        // whole minutes first: hour and minute from two roundings gave "16:-10" just before a full hour
        return ClockText(6f + DayProgress * 24f);
    }

    /// <summary>Hours (any number, also past midnight or below 0) as 00:00 to 23:50 in steps of ten minutes.</summary>
    public static string ClockText(float hours)
    {
        int tens = Mathf.FloorToInt(Mathf.Repeat(hours, 24f) * 6f) % 144;
        return (tens / 6).ToString("00") + ":" + (tens % 6 * 10).ToString("00");
    }

    /// <summary>0 at midnight .. 1 at noon (sun height), from the clock (day starts at 06:00).</summary>
    public float SunHeight => Mathf.Sin(((6f + DayProgress * 24f) % 24f - 6f) / 24f * Mathf.PI * 2f);

    public static string SeasonId(Season s) => s.ToString().ToLowerInvariant();
    public string SeasonName() => Loc.Raw(Season.ToString());
    public string WeatherName() => Loc.Raw(Weather.ToString());
}
