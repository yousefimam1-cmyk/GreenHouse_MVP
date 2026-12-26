using System.Collections.Generic;
using StarterAssets;
using UnityEngine;

/// <summary>
/// World sound (files in Resources/Sounds made by Tools/audio/sfx.py; synthesised in code if one is missing):
/// engine pitched by the revs, footsteps by ground, wind (stronger in dust, from DesertWeatherFX.Wind01), rain, birds that
/// belong to the map and the hour, crickets at night, frogs and running water where there is water, leaves by the nearest
/// tree, a wordless murmur at the market, animals when you are near, hand tools.
/// Volumes follow MazraaAudio (Master via AudioListener.volume, Ambience, Effects) and Settings > Sound.
/// </summary>
[MazraaSystem(80)]
public class AmbientAudio : MonoBehaviour
{
    public static AmbientAudio Instance { get; private set; }

    public float animalHearingRange = 32f;

    private AudioSource wind, night, oneShot, steps, animal, rain, leaves, water, frogs, crowd, hands, storm, sand;
    private Transform player;
    private Vector3 lastPlayerPos;
    private bool hasLast;
    private float stepTimer, birdTimer = 6f, animalTimer = 4f, scanTimer;
    private int stepIndex;
    private readonly List<FarmAnimal> animals = new List<FarmAnimal>();
    private readonly System.Random rnd = new System.Random(77);

    /// <summary>For tests/debug: what played last and how often.</summary>
    public string LastCall { get; private set; } = "";
    public int Footsteps { get; private set; }
    /// <summary>Ground of the last footstep: sand, soil (field) or straw (pen).</summary>
    public string LastStepSurface { get; private set; } = "sand";
    /// <summary>Revs of the driven machine, in thousands.</summary>
    public float EnginePitch => machines != null ? machines.Rpm / 1000f : 0f;
    public bool EnginePlaying => machines != null && machines.EnginePlaying;
    public float StormVolume => storm != null ? storm.volume : 0f;
    public int Thunders { get; private set; }
    public float WindVolume => wind != null ? wind.volume : 0f;
    public float NightVolume => night != null ? night.volume : 0f;

    /// <summary>Volumes of the placed layers (tests, debugging).</summary>
    public float RainVolume => rain != null ? rain.volume : 0f;
    public float WaterVolume => water != null ? water.volume : 0f;
    public float FrogVolume => frogs != null ? frogs.volume : 0f;
    public float CrowdVolume => crowd != null ? crowd.volume : 0f;
    public float LeavesVolume => leaves != null ? leaves.volume : 0f;
    public string LastTool { get; private set; } = "";

    private void Awake() => Instance = this;
    private void OnDestroy() { GameEvents.Delivered -= OnSold; GameEvents.Custom -= OnCustom; WeatherFX.Thunder -= OnThunder; if (Instance == this) Instance = null; }

    private void Start()
    {
        MazraaAudio.Apply();
        machines = gameObject.AddComponent<MachineAudio>();
        wind = Source("Wind", ProceduralAudio.Get("wind"), true, 0f);
        night = Source("Night", ProceduralAudio.Get("crickets"), true, 0f);
        oneShot = Source("Ambience", null, false, 0f);
        steps = Source("Footsteps", null, false, 0f);
        animal = Source("Animal", null, false, 0.9f);
        animal.minDistance = 4f; animal.maxDistance = 45f;
        rain = Source("Rain", ProceduralAudio.Get("rain_loop"), true, 0f);
        leaves = Placed("Leaves", "palms", 3f, 26f);
        water = Placed("Water", "water", 2f, 20f);
        frogs = Placed("Frogs", "frogs", 4f, 45f);
        crowd = Placed("Market Murmur", "murmur", 14f, 95f);
        hands = Source("Hands", null, false, 0f);
        oneShot.spatialBlend = 1f; oneShot.minDistance = 6f; oneShot.maxDistance = 70f;   // birds sit somewhere
        wind.Play(); night.Play();
        MusicDirector.Ensure();   // music outlives the scene: a loaded save finds the one that already plays
        storm = Source("Storm", ProceduralAudio.Get("storm_wind"), true, 0f);
        sand = Source("Sand", ProceduralAudio.Get("sand_hiss"), true, 0f);
        far = Source("Thunder", null, false, 0.5f); far.minDistance = 60f; far.maxDistance = 400f;
        GameEvents.Delivered += OnSold;
        GameEvents.Custom += OnCustom;
        WeatherFX.Thunder += OnThunder;
        foreach (var n in new[] { "dig", "pour", "cut", "harvest", "interact", "coins", "ui_move", "ui_click" }) ProceduralAudio.Get(n);   // first use must not hitch
    }

    private void OnSold(float kg, int money) { if (money > 0) Hand("coins", 0.7f); }

    private void OnCustom(string what, float amount)
    {
        if (what == "build") Hand("build_place", 0.8f);
        else if (what == "craft") Hand("craft_done", 0.7f);
    }

    private AudioSource far;
    /// <summary>Thunder from its side of the sky (bearing in degrees), softer the farther it is.</summary>
    private void OnThunder(float loud, float bearing)
    {
        Thunders++;
        var clip = ProceduralAudio.Get("thunder" + rnd.Next(3));
        if (clip == null || far == null) return;
        far.transform.position = Listener + Quaternion.Euler(0f, bearing, 0f) * Vector3.forward * 60f;
        far.pitch = 0.85f + (float)rnd.NextDouble() * 0.25f;
        far.PlayOneShot(clip, 0.9f * Mathf.Clamp01(loud) * MazraaAudio.Ambience * GameSettings.AmbientVolume);
    }

    private AudioSource Placed(string name, string clip, float near, float far)
    {
        var s = Source(name, ProceduralAudio.Get(clip), true, 1f);
        s.minDistance = near; s.maxDistance = far; s.spread = 60f;
        return s;
    }

    /// <summary>A hand tool was used: dig, pour, brush, cut (heard at the player, Effects volume).</summary>
    public static void Tool(string sound) { if (Instance != null) Instance.Hand(sound, 0.8f); }

    private void Hand(string sound, float vol)
    {
        LastTool = sound;
        var clip = ProceduralAudio.Get(sound);
        if (clip == null || hands == null) return;
        hands.volume = 1f; hands.pitch = 0.95f + (float)rnd.NextDouble() * 0.1f;
        hands.PlayOneShot(clip, vol * MazraaAudio.Effects * GameSettings.SfxVolume);
    }

    private AudioSource Source(string name, AudioClip clip, bool loop, float spatial)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var s = go.AddComponent<AudioSource>();
        s.clip = clip; s.loop = loop; s.playOnAwake = false; s.spatialBlend = spatial;
        s.volume = loop ? 0f : 1f;   // PlayOneShot is multiplied by this: at 0 every footstep, bird, animal and thump was silent
        s.dopplerLevel = 0f; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 3f; s.maxDistance = 60f;
        return s;
    }

    private float findTimer;
    private void Update()
    {
        float dt = Time.deltaTime;
        if (player == null && (findTimer -= Time.unscaledDeltaTime) <= 0f)
        {
            findTimer = 1f;   // a scene search once a second, not every frame (menus have no player)
            var inputs = FindAnyObjectByType<StarterAssetsInputs>();
            if (inputs != null) player = inputs.transform;
        }
        float amb = MazraaAudio.Ambience, fx = MazraaAudio.Effects;
        // Settings > Sound: vehicles, effects (footsteps), environment, animals
        UpdateEngine(dt, fx * GameSettings.VehicleVolume);
        UpdateSteps(dt, fx * GameSettings.SfxVolume);
        UpdateAmbience(dt, amb * GameSettings.AmbientVolume);
        UpdateAnimals(dt, amb * GameSettings.AnimalVolume);
    }

    // ------------------------------------------------------------------ engine
    private MachineAudio machines;
    public MachineAudio Machines => machines;

    private void UpdateEngine(float dt, float fx)
    {
        if (machines == null) return;
        var v = Vehicle.Current;
        machines.Step(dt, Time.timeScale > 0f ? fx : 0f, v != null ? v.transform.position : Listener);   // the pause menu is quiet
    }

    // ------------------------------------------------------------------ impacts
    private AudioSource impact;
    /// <summary>Thumps played (vehicle hits a fence, wall or someone).</summary>
    public int Thumps { get; private set; }

    /// <summary>A dull thump at a point (strength 0..1 sets loudness and pitch). Vehicles volume.</summary>
    public void PlayThump(Vector3 at, float strength)
    {
        Thumps++;
        var clip = ProceduralAudio.Get("thump");
        if (clip == null) return;
        if (impact == null) { impact = Source("Impact", null, false, 0.85f); impact.minDistance = 4f; impact.maxDistance = 50f; }
        strength = Mathf.Clamp01(strength);
        impact.transform.position = at;
        impact.pitch = 1.1f - 0.3f * strength + (float)rnd.NextDouble() * 0.1f;
        impact.PlayOneShot(clip, (0.35f + 0.65f * strength) * MazraaAudio.Effects * GameSettings.VehicleVolume);
    }

    // ------------------------------------------------------------------ footsteps
    private void UpdateSteps(float dt, float fx)
    {
        if (player == null || !player.gameObject.activeInHierarchy || Vehicle.Current != null || dt <= 0f) { hasLast = false; return; }
        Vector3 p = player.position;
        if (!hasLast) { lastPlayerPos = p; hasLast = true; return; }
        Vector3 d = p - lastPlayerPos;
        lastPlayerPos = p;
        float vertical = Mathf.Abs(d.y) / dt;
        d.y = 0f;
        float speed = d.magnitude / dt;
        if (speed < 0.6f || speed > 12f || vertical > 2.5f) { stepTimer = Mathf.Min(stepTimer, 0.1f); return; }
        stepTimer -= dt;
        if (stepTimer > 0f) return;
        bool sprint = speed > 3.6f;
        stepTimer = sprint ? 0.3f : Mathf.Lerp(0.6f, 0.42f, Mathf.InverseLerp(1f, 3.5f, speed));
        LastStepSurface = GroundAt(p);
        int k = stepIndex++ % 4;
        var clip = ProceduralAudio.Get("step_" + LastStepSurface + k);
        bool own = clip != null;                       // its own recording for this ground; else one step sound, re-pitched
        if (!own) clip = ProceduralAudio.Get("step" + k);
        if (clip == null) return;
        // Soft field soil is lower and duller, pen straw lighter, sand in between; crouching is quiet.
        float pitch = own ? 0.93f : LastStepSurface == "soil" ? 0.78f : LastStepSurface == "straw" ? 1.12f : 0.95f;
        float vol = LastStepSurface == "soil" ? 0.8f : LastStepSurface == "straw" ? 0.65f : 1f;
        if (PlayerLife.Crouching) vol *= 0.45f;
        steps.pitch = pitch + (float)rnd.NextDouble() * 0.15f;
        steps.PlayOneShot(clip, (sprint ? 0.5f : 0.35f) * fx * vol);
        Footsteps++;
    }

    /// <summary>Ground under a point: straw, soil, stone (asphalt, paving), gravel (dirt road), grass (Delta land) or sand.</summary>
    public static string GroundAt(Vector3 p)
    {
        string farm = PlayerLife.SurfaceAt(p);
        if (farm != "sand" || OpenWorld.Instance == null) return farm;
        var s = OpenWorld.Instance.SurfaceAt(p);
        if (s == DriveSurface.Asphalt) return "stone";
        if (s == DriveSurface.DirtRoad) return "gravel";
        return Regions.CurrentId == "nile_delta" ? "grass" : "sand";
    }

    // ------------------------------------------------------------------ places: leaves, water, frogs, market
    private readonly List<Vector3> waters = new List<Vector3>();
    private float spotTimer;
    private Vector3 leafAt, waterAt, crowdAt;
    private bool hasLeaf, hasWater, hasCrowd;

    /// <summary>Water another system built (a canal, a pond, a fountain): it is heard there from now on. Cleared with the scene.</summary>
    public static void AddWater(Vector3 at) { if (Instance != null) Instance.waters.Add(at); }

    /// <summary>Where the player hears from.</summary>
    public Vector3 Listener => player != null && player.gameObject.activeInHierarchy ? player.position : (Camera.main != null ? Camera.main.transform.position : Vector3.zero);

    /// <summary>The nearest of each, looked up every second and a half (not every frame).</summary>
    private void FindSpots(Vector3 at)
    {
        hasLeaf = hasWater = hasCrowd = false;
        var world = OpenWorld.Instance;
        if (world != null && world.Layout != null)
        {
            float best = 40f * 40f;
            var trees = world.TreeBases;
            for (int i = 0; i < trees.Count; i++) { float d = (trees[i] - at).sqrMagnitude; if (d < best) { best = d; leafAt = trees[i] + Vector3.up * 5f; hasLeaf = true; } }
            best = 160f * 160f;
            foreach (var poi in world.Layout.Pois)
                if (poi.kind == PoiKind.Town || poi.kind == PoiKind.VillageSouq) { float d = (poi.pos - at).sqrMagnitude; if (d < best) { best = d; crowdAt = poi.pos + Vector3.up * 1.6f; hasCrowd = true; } }
        }
        float near = 60f * 60f;
        foreach (var w in FindObjectsByType<WellController>(FindObjectsSortMode.None)) if (w.IsRunning) Nearer(w.transform.position, at, ref near);
        foreach (var w in waters) Nearer(w, at, ref near);
        var canals = DesertDressing.CanalLines;
        for (int i = 0; i + 1 < canals.Count; i += 2)
        {   // closest point of each canal: the water walks along with you
            Vector3 a = canals[i], b = canals[i + 1], ab = b - a;
            Nearer(a + ab * Mathf.Clamp01(Vector3.Dot(at - a, ab) / Mathf.Max(0.01f, ab.sqrMagnitude)), at, ref near);
        }
    }

    private void Nearer(Vector3 w, Vector3 at, ref float best)
    {
        float d = (w - at).sqrMagnitude;
        if (d < best) { best = d; waterAt = w; hasWater = true; }
    }

    private static void Fade(AudioSource s, bool here, Vector3 at, float volume, float dt)
    {
        if (s == null || s.clip == null) return;
        if (here && (s.transform.position - at).sqrMagnitude > 0.01f) s.transform.position = s.volume <= 0.01f ? at : Vector3.MoveTowards(s.transform.position, at, dt * 25f);
        s.volume = Mathf.MoveTowards(s.volume, here ? volume : 0f, dt * 0.35f);
        if (s.volume > 0f) { if (!s.isPlaying) s.Play(); } else if (s.isPlaying) s.Stop();   // silent loops cost nothing
    }

    private void UpdatePlaces(float dt, float amb, float wind01, bool isNight, bool raining, float hour)
    {
        if ((spotTimer -= dt) <= 0f) { spotTimer = 1.5f; FindSpots(Listener); }
        Fade(leaves, hasLeaf, leafAt, (0.12f + 0.55f * wind01) * amb, dt);
        Fade(water, hasWater, waterAt, 0.5f * amb, dt);
        Fade(frogs, hasWater && isNight && Regions.CurrentId == "nile_delta", waterAt, 0.45f * amb, dt);
        Fade(crowd, hasCrowd && !raining && hour > 7f && hour < 21f, crowdAt, 0.55f * MazraaAudio.Ambience * GameSettings.VoiceVolume, dt);
        float roof = (WeatherFX.Instance != null && WeatherFX.Instance.Sheltered ? 0.45f : 1f) * WeatherDuck;       // under a roof the weather is outside
        Fade(rain, raining, rain != null ? rain.transform.position : Vector3.zero, 0.6f * amb * roof, dt);
        float dust = WeatherFX.StormDust01;
        Fade(storm, dust > 0.05f, storm != null ? storm.transform.position : Vector3.zero, 0.7f * dust * amb * roof, dt);
        Fade(sand, dust > 0.15f, sand != null ? sand.transform.position : Vector3.zero, 0.5f * dust * amb * roof, dt);
    }

    /// <summary>A bird that lives on this map and sings at this hour (REALISM.md). The cock crows from a yard before and after sunrise.</summary>
    public static string BirdFor(bool delta, float hour, int roll)
    {
        if (roll == 11 && hour >= 4.5f && hour < 8f) return "rooster";
        if (roll == 10 && delta && hour >= 6f) return "egret";                 // behind the plough and in the rice all day
        if (roll == 9) return "hoopoe";
        bool early = hour >= 4.5f && hour < 9f;
        string[] who = delta ? (early ? new[] { "bird_bulbul", "bird_sparrow", "bird_dove", "bird_bulbul" } : new[] { "bird_sparrow", "bird_dove", "bird_sparrow" })
                             : (early ? new[] { "bird_lark", "bird_lark", "bird_dove" } : new[] { "bird_dove", "bird_lark", "bird_sparrow" });
        return who[roll % who.Length];
    }

    /// <summary>A running engine covers part of the weather, so the sum never clips.</summary>
    private float WeatherDuck => machines != null ? 1f - 0.4f * machines.Masking : 1f;

    // ------------------------------------------------------------------ wind, birds, crickets
    private void UpdateAmbience(float dt, float amb)
    {
        float wind01 = DesertWeatherFX.Wind01;
        if (wind != null)
        {
            wind.volume = Mathf.MoveTowards(wind.volume, (0.05f + 0.5f * wind01) * amb * WeatherDuck, dt * 0.2f);
            wind.pitch = 0.85f + wind01 * 0.35f;
        }
        var clock = WorldClock.Instance;
        bool isNight = DayNightCycle.Instance != null ? DayNightCycle.Instance.IsNight : (clock != null && clock.SunHeight < -0.05f);
        bool raining = clock != null && clock.Weather == Weather.Rain;
        float hour = clock != null ? (6f + clock.DayProgress * 24f) % 24f : 12f;
        if (night != null) night.volume = Mathf.MoveTowards(night.volume, isNight && !raining ? 0.22f * amb : 0f, dt * 0.1f);
        UpdatePlaces(dt, amb, wind01, isNight, raining, hour);

        birdTimer -= dt;
        if (birdTimer <= 0f)
        {
            birdTimer = (hour < 9f ? 4f : 10f) + (float)rnd.NextDouble() * (hour < 9f ? 8f : 16f);   // the dawn chorus is busier
            if (!isNight && !raining && wind01 < 0.6f && oneShot != null)
            {
                string bird = BirdFor(Regions.CurrentId == "nile_delta", hour, rnd.Next(12));
                var c = ProceduralAudio.Get(bird) ?? ProceduralAudio.Get("birds");
                if (c != null)
                {
                    float a = (float)rnd.NextDouble() * Mathf.PI * 2f, r = 12f + (float)rnd.NextDouble() * 18f;
                    oneShot.transform.position = Listener + new Vector3(Mathf.Cos(a) * r, 5f, Mathf.Sin(a) * r);
                    oneShot.volume = 1f; oneShot.pitch = 0.92f + (float)rnd.NextDouble() * 0.16f; oneShot.PlayOneShot(c, 0.4f * amb); LastCall = bird;
                }
            }
        }
    }

    // ------------------------------------------------------------------ animals
    private void UpdateAnimals(float dt, float amb)
    {
        scanTimer -= dt;
        if (scanTimer <= 0f)
        {
            scanTimer = 3f;
            animals.Clear();
            animals.AddRange(FindObjectsByType<FarmAnimal>(FindObjectsSortMode.None));
        }
        animalTimer -= dt;
        if (animalTimer > 0f) return;
        animalTimer = 5f + (float)rnd.NextDouble() * 9f;
        Vector3 listener = Listener;
        var near = new List<FarmAnimal>();
        foreach (var a in animals)
            if (a != null && (a.transform.position - listener).magnitude < animalHearingRange) near.Add(a);
        wild.Clear(); wildId.Clear();
        if (Wildlife.Instance != null)
            foreach (var g in Wildlife.Instance.Groups)
                foreach (var m in g.members)
                    if (m.t != null && CallFor(g.species) != "" && (m.t.position - listener).sqrMagnitude < 60f * 60f) { wild.Add(m.t); wildId.Add(g.species); }
        if (near.Count + wild.Count == 0 || animal == null) return;
        int n = rnd.Next(near.Count + wild.Count);
        string id = n < near.Count ? near[n].animalId : wildId[n - near.Count];
        Transform who = n < near.Count ? near[n].transform : wild[n - near.Count];
        var clip = ProceduralAudio.Get(CallFor(id));
        if (clip == null) return;
        animal.transform.position = who.position + Vector3.up;
        animal.pitch = 0.92f + (float)rnd.NextDouble() * 0.16f;
        animal.PlayOneShot(clip, 0.7f * amb);
        LastCall = id;
    }

    private readonly List<Transform> wild = new List<Transform>();
    private readonly List<string> wildId = new List<string>();

    /// <summary>Sound name for an animal id ("" = this animal is not heard).</summary>
    public static string CallFor(string animalId)
    {
        switch (animalId)
        {
            case "cow": case "calf": case "bull": return "cow";
            case "buffalo": case "horse": case "cat": case "pigeon": case "hoopoe": case "egret": case "eagle": case "fox": return animalId;
            case "fish": case "lizard": case "gerbil": return "";   // they make no sound worth hearing
            case "ibex": return "goat";
            case "sheep": case "lamb": case "ram": case "ewe": return "sheep";
            case "goat": return "goat";
            case "camel": return "camel";
            case "donkey": case "mule": return "donkey";
            case "dog": case "saluki": return "dog";
            case "rooster": return "rooster";
            case "chicken": case "hen": case "duck": return "chicken";
            default: return "";   // silence is better than a bleating stork
        }
    }
}
