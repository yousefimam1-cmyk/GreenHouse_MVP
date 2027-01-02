using UnityEngine;

/// <summary>
/// The weather you see (one system, one update): rain that stops at roofs, splashes, puddles, thunder far away, the haboob
/// wall and the sand it leaves, heat haze, mist over the canals, pollen and leaves in the light, fireflies, stars.
/// The numbers come from WeatherModel (tested without an engine); everything is drawn from MazraaFx's fixed pool.
/// It never writes exposure, sky, sun or fog: the look (HdrpLook, DayNightCycle, DesertWeatherFX) owns those. It only tells the
/// effect shaders what light there is. For audio: Thunder(loudness 0..1, bearing) and StormDust01 / Rain01.
/// </summary>
[MazraaSystem(73)]
public class WeatherFX : MonoBehaviour
{
    public static WeatherFX Instance { get; private set; }
    /// <summary>A far thunder rolls in: loudness 0..1 and compass bearing in degrees (audio plays it).</summary>
    public static event System.Action<float, float> Thunder;
    public static float Rain01 => Instance != null ? Instance.Model.Rain : 0f;
    public static float StormDust01 => Instance != null ? Instance.Model.StormDust : 0f;
    /// <summary>Walking speed and running in a dust storm (PlayerLife multiplies / asks; 1 and true without one).</summary>
    public static float WalkFactor => Instance != null ? Instance.Lungs.Speed : 1f;
    public static bool CanRun => Instance == null || Instance.Lungs.CanRun;

    public const string WallPath = "Look/Fx/DustWall", HazePath = "Look/Fx/Haze", SaveKey = "mazraa.weather.";
    public static readonly Color RainColor = new Color(0.8f, 0.88f, 0.95f, 0.72f), SandColor = new Color(0.8f, 0.63f, 0.42f, 0.34f);

    public WeatherModel Model { get; private set; } = new WeatherModel();
    public DustLungs Lungs { get; private set; } = new DustLungs();
    public DistantThunder Bolt { get; private set; } = new DistantThunder();
    public bool WallVisible => wall != null && wall.activeSelf;
    public int PuddleCount => puddles != null ? puddles.Used : 0;
    public int DriftCount => drifts != null ? drifts.Used : 0;
    public bool Sheltered { get; private set; }

    private readonly RainGrid grid = new RainGrid();
    private GroundScatter puddles, drifts;
    private GameObject wall, veil, haze, stars, glow;
    private Material wallMat, veilMat, hazeMat, starMat, glowMat;
    private float shelterTimer, saveTimer, hintTimer, savedDust = -1f;
    private uint thunderSeed = 77;
    private bool calmNow, wasStorm; private int presetNow = -1;
    private string hint;
    private static readonly Vector3 WindDir = new Vector3(-0.6f, 0f, -0.8f);   // as DesertWeatherFX: from the north-west
    private static readonly int SunId = Shader.PropertyToID("_MazraaSun"), SunDirId = Shader.PropertyToID("_MazraaSunDir"), AmbientId = Shader.PropertyToID("_MazraaAmbient"),
        WetId = Shader.PropertyToID("_MazraaWet"), ColorId = Shader.PropertyToID("_BaseColor"), DensityId = Shader.PropertyToID("_Density"), StrengthId = Shader.PropertyToID("_Strength");
    private static readonly System.Func<string> Line = () => Instance != null ? Instance.hint : null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; Thunder = null; }

    private void Awake()
    {
        Instance = this;
        Model.DustLeft = Mathf.Clamp01(SaveData.GetFloat(SaveKey + "dust", 0f));
        Model.Puddles = Mathf.Clamp01(SaveData.GetFloat(SaveKey + "puddles", 0f));
        MazraaFx.Build(transform);
        if (!HudLines.Status.Contains(Line)) HudLines.Status.Add(Line);
        HudLines.Now(Line, 60);
    }

    private void OnEnable() => GameEvents.NewGameStarted += OnNewGame;
    private void OnDisable() => GameEvents.NewGameStarted -= OnNewGame;
    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void OnNewGame()
    {
        Model = new WeatherModel(); Lungs.Reset(); hint = null; wasStorm = false;
        if (puddles != null) puddles.Clear();
        if (drifts != null) drifts.Clear();
        Save(true);
    }

    private void Start()
    {
        puddles = new GroundScatter(transform, "Puddle", FxMeshes.Disc(), WaterLook.PuddleMaterial(), 36, 6f, 34f, 1.6f, 4.2f, 0.02f, 11, PuddleChance);
        drifts = new GroundScatter(transform, "Sand drift", FxMeshes.Mound(), LookLibrary.Get(LookMat.Sand), 30, 9f, 48f, 1.4f, 3.6f, -0.02f, 41, DriftChance);
        BuildWall(); BuildHaze(); BuildStars(); BuildGlow();
    }

    // ------------------------------------------------------------------ frame
    private void Update()
    {
        float dt = Time.deltaTime;
        if (GraphicsEnhancer.Preset != presetNow || calmNow != MazraaFx.Calm) { presetNow = GraphicsEnhancer.Preset; calmNow = MazraaFx.Calm; MazraaFx.ApplyBudget(); }
        var clock = WorldClock.Instance;
        var ed = EventDirector.Instance;
        bool storm = ed != null && ed.Running && ed.Active != null && ed.Active.type == "haboob";
        var look = Regions.Look;
        var i = new WeatherIn
        {
            weather = clock != null ? clock.Weather : Weather.Sunny, sun = clock != null ? clock.SunHeight : 0.7f, dayProgress = clock != null ? clock.DayProgress : 0.25f,
            daySeconds = clock != null ? clock.secondsPerDay : 1440f, wind = DesertWeatherFX.Wind01, heat = DesertWeatherFX.Heat01, humidity = look.humidity, green = look.canals,
            storm = storm, stormT = storm ? ed.StormProgress : 0f, stormSeconds = storm ? ed.StormSeconds : 1f, calm = calmNow
        };
        Model.Step(i, dt);
        Light();
        var cam = FoliageGrass.ViewCamera();
        if (cam == null || dt <= 0f) return;
        Vector3 eye = cam.transform.position;
        CheckCamera(cam);
        if (warm > 0) Warm(cam, eye);
        Overcast();
        Survive(eye, storm, dt);
        Bolt.Step(Model.Rain, dt, ref thunderSeed);
        if (Bolt.Rumble) Thunder?.Invoke(Mathf.Lerp(0.8f, 0.25f, (Bolt.Km - 2f) / 6f), Bolt.Bearing);
        Rain(eye, dt);
        Ground(eye);
        Air(eye, i, dt);
        Wall(eye, i, dt);
        Sky(cam, eye);
        saveTimer -= dt;
        if (saveTimer <= 0f) { saveTimer = 15f; Save(false); }
    }

    private UnityEngine.Rendering.HighDefinition.VolumetricClouds clouds;
    private float clearShape, clearDensity, cover = -1f;
    /// <summary>Rain needs a closed grey sky: the clouds grow together while it starts, in 20 small steps (every change redraws the sky).</summary>
    private void Overcast()
    {
        var h = HdrpLook.Instance; if (h == null || h.Environment == null || h.Environment.sharedProfile == null) return;
        if (clouds == null)
        {
            if (!h.Environment.sharedProfile.TryGet(out clouds)) return;
            clearShape = clouds.shapeFactor.value; clearDensity = clouds.densityMultiplier.value; cover = -1f;
        }
        float k = Mathf.Round(Model.Rain * 20f) / 20f; if (k == cover) return;
        if (cover < 0f && k <= 0f) { cover = 0f; return; }
        cover = k;
        clouds.shapeFactor.Override(Mathf.Lerp(clearShape, 0.5f, k)); clouds.densityMultiplier.Override(Mathf.Lerp(clearDensity, 0.4f, k));
    }

    private int warm = 6;
    /// <summary>First frames of a farm, behind the loading screen: every effect is drawn once, almost invisible, so its shader is
    /// ready and the first drop of rain or the first fire does not stop the game (or, on slow drivers, lose a picture).</summary>
    private void Warm(Camera cam, Vector3 eye)
    {
        warm--;
        Vector3 at = eye + cam.transform.forward * 3f;
        for (int k = 0; k < MazraaFx.Kinds; k++) MazraaFx.Emit((FxKind)k, at, Vector3.zero, new Color(0.5f, 0.5f, 0.5f, 0.03f), 0.3f, 0.2f);
        if (warm == 5)
        {
            warmFire = new GameObject("Warm-up").AddComponent<FxSource>(); warmFire.kind = FxSourceKind.Torch; warmFire.size = 0.05f;
            warmFire.transform.SetParent(transform, false);
        }
        if (warmFire != null) { warmFire.transform.position = at; if (warm == 0) { Destroy(warmFire.gameObject); warmFire = null; } }
    }
    private FxSource warmFire;

    private float lookTimer; private int seeThrough = 3;
    /// <summary>Highest water quality and heat haze this camera can show: without HDRP's Refraction setting there is no picture of the
    /// scene to look through, and reading it would show an old or empty one.</summary>
    private void CheckCamera(Camera cam)
    {
        lookTimer -= Time.unscaledDeltaTime; if (lookTimer > 0f) return; lookTimer = 1f;
        var hd = cam.GetComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData>();
        const UnityEngine.Rendering.HighDefinition.FrameSettingsField f = UnityEngine.Rendering.HighDefinition.FrameSettingsField.Refraction;
        bool off = hd != null && hd.customRenderingSettings && hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)f] && !hd.renderingPathCustomFrameSettings.IsEnabled(f);
        seeThrough = off ? 1 : 3;
    }

    /// <summary>Tell the effect shaders what light the scene has. Reads the sun and the sky colours, changes neither.</summary>
    private void Light()
    {
        var sun = RenderSettings.sun;
        Vector3 to = sun != null ? -sun.transform.forward : Vector3.up;
        Color c = sun != null && sun.enabled ? sun.color.linear * sun.intensity : Color.black;
        if (sun == null) c = Color.white * HdrpLook.SunReference;
        else if (PhysicalSky.On) c *= PhysicalSky.Transmittance;   // HDRP takes this off its own lights by itself
        Shader.SetGlobalVector(SunId, new Vector4(c.r, c.g, c.b, 1f));
        Shader.SetGlobalVector(SunDirId, new Vector4(to.x, to.y, to.z, Time.time % 3600f));
        Color a = HdrpLook.SkyZenith * 0.35f + HdrpLook.SkyHorizon * 0.45f + HdrpLook.SkyGround * 0.2f; if (PhysicalSky.On) a *= 0.7f;
        TreeModels.SunThrough(c, to.y, a);
        Shader.SetGlobalVector(AmbientId, new Vector4(a.r, a.g, a.b, calmNow ? 1f : 0f));
        Shader.SetGlobalVector(WetId, new Vector4(Model.Rain, Model.Puddles, Mathf.Min(WaterLook.Quality, seeThrough), Model.StormDust));
    }

    // ------------------------------------------------------------------ rain, puddles, drifts
    private void Rain(Vector3 eye, float dt)
    {
        if (Model.Rain < 0.02f) return;
        grid.Refresh(eye, 5);
        const float fall = 17f;
        Vector3 vel = WindDir * (1.2f + 4f * DesertWeatherFX.Wind01) + Vector3.down * fall;
        int n = FxRandom.Count(MazraaFx.Budget(FxKind.Rain) / 0.75f * Model.Rain * dt);
        float r = RainGrid.Half - 0.5f;
        for (int k = 0; k < n; k++)
        {
            // more drops near the eye: they are the ones you see
            float a = FxRandom.Value * 6.2832f, d = r * Mathf.Sqrt(FxRandom.Value) * (0.35f + 0.65f * FxRandom.Value);
            float x = eye.x + Mathf.Cos(a) * d, z = eye.z + Mathf.Sin(a) * d;
            if (!grid.Top(x, z, out float ground)) continue;
            float h = Mathf.Max(ground, eye.y - 6f) + 3f + 9f * FxRandom.Value;
            float life = (h - ground) / fall;
            if (life <= 0.05f) continue;
            MazraaFx.Emit(FxKind.Rain, new Vector3(x, h, z), vel, new Color(RainColor.r * (0.9f + 0.2f * FxRandom.Value), RainColor.g, RainColor.b, RainColor.a), 0.8f + 0.5f * FxRandom.Value, Mathf.Min(life, 1.2f) / MazraaFx.Life(FxKind.Rain));
        }
        n = FxRandom.Count(MazraaFx.Budget(FxKind.Splash) / MazraaFx.Life(FxKind.Splash) * 0.8f * Model.Rain * dt);
        for (int k = 0; k < n; k++)
        {
            float x = eye.x + FxRandom.Range(-9f, 9f), z = eye.z + FxRandom.Range(-9f, 9f);
            if (grid.Top(x, z, out float y)) MazraaFx.Emit(FxKind.Splash, new Vector3(x, y + 0.03f, z), new Vector3(0f, 0.25f, 0f), RainColor, 0.7f + 0.7f * FxRandom.Value);
        }
    }

    private static float PuddleChance(Vector3 p)
    {
        if (FarmFields.Instance != null && FarmFields.Instance.OnField(p)) return 0f;
        var s = OpenWorld.Instance != null ? OpenWorld.Instance.SurfaceAt(p) : null;
        return s == null ? 0.4f : s == DriveSurface.Sand ? 0.1f : 0.55f;   // sand drinks the rain, roads and yards keep it
    }

    private static float DriftChance(Vector3 p) => FarmFields.Instance != null && FarmFields.Instance.OnField(p) ? 0f : 0.55f;

    private void Ground(Vector3 eye)
    {
        int p = presetNow;
        if (puddles != null)
        {
            if (Model.Puddles > 0.06f && p >= 1) puddles.Step(eye, p == 1 ? 14 : p == 2 ? 26 : 36);
            else puddles.Clear();
        }
        if (drifts != null)
        {
            if (Model.DustLeft > 0.04f)
            {
                float h = Mathf.Lerp(0.06f, 0.34f, Model.DustLeft);
                if (Mathf.Abs(h - drifts.Flatten) > 0.01f) { drifts.Flatten = h; drifts.ApplyFlatten(); }
                drifts.Step(eye, p == 0 ? 12 : p == 1 ? 20 : 30);
            }
            else drifts.Clear();
        }
    }

    // ------------------------------------------------------------------ air
    private void Air(Vector3 eye, WeatherIn i, float dt)
    {
        Vector3 wind = WindDir * (0.4f + 3.5f * DesertWeatherFX.Wind01);
        // blowing sand: low sheets over open ground on windy days, thick in the storm
        float sand = Mathf.Max(Model.StormDust, DesertWeatherFX.Instance != null ? Mathf.Clamp01(DesertWeatherFX.Instance.DustRate / 420f) : 0f);
        int n = FxRandom.Count(sand * MazraaFx.Budget(FxKind.Sand) / MazraaFx.Life(FxKind.Sand) * dt);
        for (int k = 0; k < n; k++)
        {
            Vector3 q = Around(eye, 5f, 32f) - WindDir * 8f;
            q.y = Build.GroundY(q) + FxRandom.Value * FxRandom.Value * 4f + 0.2f;
            MazraaFx.Emit(FxKind.Sand, q, WindDir * (5f + 9f * sand) + Vector3.up * FxRandom.Range(-0.1f, 0.4f), SandColor, 0.6f + 1.2f * FxRandom.Value);
        }
        n = FxRandom.Count(Model.Mist * MazraaFx.Budget(FxKind.Mist) / MazraaFx.Life(FxKind.Mist) * dt);
        for (int k = 0; k < n; k++)
            if (WaterLook.ShoreNear(eye, 110f, out var w))
                MazraaFx.Emit(FxKind.Mist, w + new Vector3(FxRandom.Range(-4f, 4f), 0.7f + FxRandom.Value, FxRandom.Range(-4f, 4f)), wind * 0.25f, new Color(0.95f, 0.97f, 1f, 0.5f), 0.7f + 0.8f * FxRandom.Value);
        n = FxRandom.Count(Model.Motes * MazraaFx.Budget(FxKind.Mote) / MazraaFx.Life(FxKind.Mote) * dt);
        for (int k = 0; k < n; k++)
            MazraaFx.Emit(FxKind.Mote, Around(eye, 1f, 13f) + Vector3.up * FxRandom.Range(-1.4f, 3f), wind * 0.12f, new Color(1f, 0.93f, 0.72f, 0.55f), 0.6f + FxRandom.Value);
        n = FxRandom.Count(Model.Leaves * MazraaFx.Budget(FxKind.Leaf) / MazraaFx.Life(FxKind.Leaf) * 0.6f * dt);
        for (int k = 0; k < n; k++)
        {
            Vector3 q = Around(eye, 4f, 22f) - WindDir * 5f; q.y = Build.GroundY(q) + 2f + 4f * FxRandom.Value;
            MazraaFx.Emit(FxKind.Leaf, q, wind * 0.8f, Color.Lerp(new Color(0.42f, 0.46f, 0.16f, 1f), new Color(0.68f, 0.5f, 0.2f, 1f), FxRandom.Value), 0.7f + 0.7f * FxRandom.Value);
        }
        n = FxRandom.Count(Model.Fireflies * MazraaFx.Budget(FxKind.Firefly) / MazraaFx.Life(FxKind.Firefly) * dt);
        for (int k = 0; k < n; k++)
        {
            Vector3 q;
            if (FxRandom.Value < 0.6f && WaterLook.ShoreNear(eye, 45f, out q)) q += new Vector3(FxRandom.Range(-6f, 6f), 0.4f + 1.6f * FxRandom.Value, FxRandom.Range(-6f, 6f));
            else { q = Around(eye, 3f, 28f); q.y = Build.GroundY(q) + 0.3f + 1.5f * FxRandom.Value; }   // over the fields and the grass too
            MazraaFx.Emit(FxKind.Firefly, q, wind * 0.05f, new Color(0.75f, 1f, 0.3f, 0.9f), 0.8f + 0.5f * FxRandom.Value);
        }
    }

    private static Vector3 Around(Vector3 c, float min, float max)
    {
        float a = FxRandom.Value * 6.2832f, d = Mathf.Lerp(min, max, Mathf.Sqrt(FxRandom.Value));
        return new Vector3(c.x + Mathf.Cos(a) * d, c.y, c.z + Mathf.Sin(a) * d);
    }

    // ------------------------------------------------------------------ haboob
    private void Survive(Vector3 eye, bool storm, float dt)
    {
        if (!storm && !wasStorm && Lungs.Dust <= 0f) { hint = null; return; }
        shelterTimer -= dt;
        if (shelterTimer <= 0f) { shelterTimer = 0.25f; Sheltered = Vehicle.Current != null || UnderRoof(eye); }
        Lungs.Step(Model.StormDust, Sheltered, PlayerLife.Crouching, dt);
        if (storm && Lungs.Dust > 0.3f && PlayerLife.Instance != null && !Sheltered) PlayerLife.Instance.Model.hydration = Mathf.Max(0.05f, PlayerLife.Instance.Model.hydration - dt * 0.0015f);
        hintTimer -= dt;
        if (hintTimer <= 0f)
        {
            hintTimer = 0.5f;
            var ed = EventDirector.Instance;
            bool coming = storm && ed != null && HaboobFront.Distance(ed.StormProgress, ed.StormSeconds) > 60f;
            string key = !storm ? null : coming ? "Dust wall coming: get under a roof or into a vehicle" : Model.StormDust < 0.25f ? null
                : Sheltered ? "You are sheltered. Wait for the storm to pass" : Lungs.Dust > 0.6f ? "You are breathing dust! Find a roof or a vehicle" : "Dust storm: find shelter, or crouch and go slowly";
            hint = key == null ? null : "<color=#FFB347>" + Loc.Display(Loc.Raw(key)) + "</color>";
        }
        if (wasStorm && !storm)
        {
            bool ok = Lungs.Finish();
            if (Model.StormDust > 0f || Model.DustLeft > 0.3f)
            {
                FinText.Alert(FinText.T(ok ? "The storm has passed and you kept out of the dust" : "The storm has passed. You breathed a lot of dust: rest and drink"));
                if (ok) GameEvents.RaiseCustom("shelterHaboob", 1f);
            }
        }
        wasStorm = storm;
    }

    /// <summary>Something solid above the head (a ray down from 14 m up: it meets roofs, not the ground below you).</summary>
    public static bool UnderRoof(Vector3 head)
    {   // five rays: a palm crown, a sign or a wire over the head is not a roof
        int n = 0;
        for (int i = 0; i < 5; i++)
        {
            Vector3 o = i == 0 ? head : head + new Vector3(i == 1 ? 1.4f : i == 2 ? -1.4f : 0f, 0f, i == 3 ? 1.4f : i == 4 ? -1.4f : 0f);
            if (Covered(o)) n++; else if (i == 0) return false;
        }
        return n >= 4;
    }
    private static bool Covered(Vector3 o) => Physics.Raycast(o + Vector3.up * 14f, Vector3.down, out var hit, 13.7f, ~0, QueryTriggerInteraction.Ignore) && hit.point.y > o.y + 0.6f;   // the player's own body ends 0.4 m above the eyes

    private void BuildWall()
    {
        var src = Resources.Load<Material>(WallPath);
        if (src == null || src.shader == null || !src.shader.isSupported) return;   // no shader: the storm is fog and blowing sand only
        wallMat = new Material(src) { name = "Dust wall (runtime)" };
        wallMat.SetTexture("_NoiseMap", MazraaFx.Noise());
        wall = FxMeshes.Holder("Haboob wall", transform, FxMeshes.Curtain(900f, 80f, 150f, 3), wallMat);
        wall.SetActive(false);
        veilMat = new Material(wallMat) { name = "Storm air (runtime)", renderQueue = 3040 };
        veilMat.SetFloat("_Veil", 1f);
        veil = FxMeshes.Holder("Storm air", transform, FxMeshes.Box(1.1f), veilMat);
        veil.SetActive(false);
    }

    private void Wall(Vector3 eye, WeatherIn i, float dt)
    {
        if (wall == null) return;
        bool air = Model.StormDust > 0.01f;
        if (veil.activeSelf != air) veil.SetActive(air);
        if (air) { veil.transform.position = eye; veilMat.SetFloat(DensityId, Model.StormDust); }
        float a = i.storm ? HaboobFront.WallAlpha(i.stormT, i.stormSeconds) : 0f;
        if (wall.activeSelf != a > 0.01f) wall.SetActive(a > 0.01f);
        if (a <= 0.01f) return;
        float d = HaboobFront.Distance(i.stormT, i.stormSeconds);
        Vector3 at = eye - WindDir * d;
        wall.transform.SetPositionAndRotation(new Vector3(at.x, eye.y - 14f, at.z), Quaternion.LookRotation(WindDir));
        wallMat.SetFloat(DensityId, a);
        // the foot of the wall kicks up sand just before it arrives
        if (d < 120f && d > -20f)
        {
            int n = FxRandom.Count(MazraaFx.Budget(FxKind.Sand) * 0.5f * dt);
            for (int k = 0; k < n; k++)
            {
                Vector3 q = eye - WindDir * Mathf.Max(6f, d) + new Vector3(-WindDir.z, 0f, WindDir.x) * FxRandom.Range(-35f, 35f); q.y = Build.GroundY(q) + FxRandom.Value * 5f;
                MazraaFx.Emit(FxKind.Sand, q, WindDir * 14f + Vector3.up * 1.5f, new Color(SandColor.r, SandColor.g, SandColor.b, 0.5f), 2f + 2f * FxRandom.Value);
            }
        }
    }

    // ------------------------------------------------------------------ haze, stars, thunder light
    private void BuildHaze()
    {
        var src = Resources.Load<Material>(HazePath);
        if (src == null || src.shader == null || !src.shader.isSupported) return;
        hazeMat = new Material(src) { name = "Heat haze (runtime)" };
        hazeMat.SetTexture("_NoiseMap", MazraaFx.Noise());
        haze = FxMeshes.Holder("Heat haze ring", transform, FxMeshes.Ring(60f, -5f, 4.5f, 48), hazeMat);
        haze.SetActive(false);
    }

    private Material Additive(string name, float shape, float emit, float twinkle)
    {
        var t = MazraaFx.Template();
        if (t == null) return null;
        var m = new Material(t) { name = name };
        MazraaFx.Set(m, shape, 0f, 1f, emit, 0f, 0f, 0.01f, 0f, 0f);
        m.SetFloat("_Twinkle", twinkle);
        return m;
    }

    private void BuildStars()
    {
        starMat = Additive("Stars (runtime)", 1f, 1.6f, 0.5f);
        if (starMat == null) return;
        starMat.renderQueue = 2950;
        stars = FxMeshes.Holder("Stars", transform, StarDome.Build(900f, 1100), starMat);
        stars.SetActive(false);
    }

    private void BuildGlow()
    {
        glowMat = Additive("Far lightning (runtime)", 1f, 1f, 0f);
        if (glowMat == null) return;
        glow = FxMeshes.Holder("Far lightning", transform, FxMeshes.Quad(), glowMat);
        glow.SetActive(false);
    }

    private void Sky(Camera cam, Vector3 eye)
    {
        float far = Mathf.Max(200f, cam.farClipPlane);
        if (haze != null)
        {
            float h = presetNow >= 2 && seeThrough > 1 && GameSettings.FogHaze && !GameSettings.ReduceMotion ? Model.Haze : 0f;
            if (haze.activeSelf != h > 0.02f) haze.SetActive(h > 0.02f);
            if (h > 0.02f) { haze.transform.position = eye; hazeMat.SetFloat(StrengthId, h); }
        }
        if (stars != null)
        {
            if (stars.activeSelf != Model.Stars > 0.01f) stars.SetActive(Model.Stars > 0.01f);
            if (Model.Stars > 0.01f)
            {
                stars.transform.SetPositionAndRotation(eye, StarDome.Turn(WorldClock.Instance != null ? WorldClock.Instance.DayProgress : 0.75f, Regions.Look.canals ? 30.8f : 26.3f));
                stars.transform.localScale = Vector3.one * Mathf.Min(1f, far * 0.9f / 900f);
                starMat.SetColor(ColorId, new Color(1f, 1f, 1f, Model.Stars));
            }
        }
        if (glow != null)
        {
            float g = Bolt.Glow(calmNow || GameSettings.ReduceMotion);
            if (glow.activeSelf != g > 0.01f) glow.SetActive(g > 0.01f);
            if (g > 0.01f)
            {
                float a = Bolt.Bearing * Mathf.Deg2Rad, d = Mathf.Min(1400f, far * 0.85f);
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                glow.transform.SetPositionAndRotation(eye + dir * d + Vector3.up * d * 0.06f, Quaternion.LookRotation(dir));
                glow.transform.localScale = new Vector3(d * 0.7f, d * 0.22f, 1f);
                glowMat.SetColor(ColorId, new Color(0.62f, 0.7f, 1f, g * 0.55f));
            }
        }
    }

    // ------------------------------------------------------------------ save
    private void Save(bool force)
    {
        float d = Model.DustLeft + Model.Puddles;
        if (!force && Mathf.Abs(d - savedDust) < 0.02f) return;
        savedDust = d;
        SaveData.SetFloat(SaveKey + "dust", Model.DustLeft);
        SaveData.SetFloat(SaveKey + "puddles", Model.Puddles);
    }
}
