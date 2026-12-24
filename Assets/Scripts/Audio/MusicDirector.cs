using UnityEngine;

/// <summary>
/// The one place music comes from (title theme, both maps, rain, village, stingers). It lives outside the scene, so loading a
/// save never starts a second copy, and it has a single AudioSource, so two pieces can never overlap. MusicBrain decides.
/// </summary>
public class MusicDirector : MonoBehaviour
{
    public static MusicDirector Instance { get; private set; }
    /// <summary>Loudness of the score at 100% music volume (pieces are mastered at -20 LUFS).</summary>
    public const float Loudness = 0.85f;

    public MusicBrain Brain { get; private set; }
    /// <summary>What the score sees now, for tests and debugging.</summary>
    public MusicCue Cue { get; private set; }
    public string LastStinger { get; private set; } = "";
    public bool TitlePlaying => Brain != null && Brain.Piece == "title" && Cue.title;
    /// <summary>The source really has sound.</summary>
    public bool Sounding => music != null && music.isPlaying;

    private AudioSource music, sting;
    private Transform player;
    private float findTimer, stingLeft, stingDuck = 1f, pendingTimer;
    private string pending;
    private int pendingRank;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; online = false; }

    /// <summary>Make it if it does not exist yet. Safe to call from every scene, every time.</summary>
    public static MusicDirector Ensure()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("Mazraa Music");
        DontDestroyOnLoad(go);
        return go.AddComponent<MusicDirector>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        Brain = new MusicBrain(System.Environment.TickCount);
        music = Source("Score"); sting = Source("Stinger");
        GameEvents.MissionCompleted += OnGoal;
        GameEvents.Harvested += OnHarvest;
        WorldClock.DayStarted += OnDay;
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        Instance = null;
        GameEvents.MissionCompleted -= OnGoal;
        GameEvents.Harvested -= OnHarvest;
        WorldClock.DayStarted -= OnDay;
    }

    private AudioSource Source(string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var s = go.AddComponent<AudioSource>();
        s.playOnAwake = false; s.loop = false; s.spatialBlend = 0f; s.volume = 0f; s.priority = 0; s.dopplerLevel = 0f;
        return s;
    }

    // Losing the window mutes the game (Settings > Sound > Mute in the background).
    private void OnApplicationFocus(bool focused) => MazraaAudio.SetFocus(focused);

    /// <summary>In co-op the game goes on in the background (a host that stands still freezes everyone); alone it pauses.</summary>
    private static void KeepRunning()
    {
        if (NetSession.IsOnline == online) return;
        online = NetSession.IsOnline;
        Application.runInBackground = online;
    }
    private static bool online;

    // ------------------------------------------------------------------ stingers
    private void OnGoal(MissionDef m) => Sting("sting_goal", 1);
    private void OnHarvest(Cropbed bed, float kg) { if (GameManager.Instance != null && GameManager.Instance.HarvestCount == 1) Sting("sting_harvest", 2); }
    private void OnDay(int day) => Sting("sting_day", 0);

    /// <summary>Ask for a short flourish. Of requests in the same moment (the first harvest also finishes a goal) only the most important plays.</summary>
    public void Sting(string name, int rank)
    {
        if (GameSettings.MusicOften == MusicBrain.Often.Off || (stingLeft > 0f && rank <= 1) || (pending != null && rank <= pendingRank)) return;
        pending = name; pendingRank = rank; pendingTimer = 0.15f;
    }

    private void UpdateStinger(float dt)
    {
        stingLeft -= dt;
        if (pending != null && (pendingTimer -= dt) <= 0f)
        {
            var clip = Resources.Load<AudioClip>("Music/" + pending);
            if (clip != null && !Cue.title && !Cue.hold)
            {
                sting.Stop(); sting.clip = clip; sting.Play();
                stingLeft = clip.length; LastStinger = pending;
            }
            pending = null;
        }
        stingDuck = Mathf.MoveTowards(stingDuck, stingLeft > 1.2f ? 0.15f : 1f, dt * (stingLeft > 1.2f ? 4f : 0.7f));
        sting.volume = Loudness * GameSettings.MusicVolume;
    }

    // ------------------------------------------------------------------ score
    private void Update() => Tick(Mathf.Min(Time.unscaledDeltaTime, 0.25f));

    /// <summary>One step (real seconds: the score goes on under the pause menu).</summary>
    public void Tick(float dt)
    {
        KeepRunning();
        MazraaAudio.StepDuck(dt);
        Cue = Read(dt);
        string start = Brain.Step(dt, Cue, music.isPlaying, GameSettings.MusicOften);
        if (start != null)
        {
            var clip = Resources.Load<AudioClip>("Music/" + start);   // streamed from disk: only the header is read here
            if (clip == null) Brain.Failed();
            else { music.Stop(); music.clip = clip; music.volume = 0f; music.Play(); }
        }
        else if (Brain.Now == MusicBrain.State.Silent && music.isPlaying) music.Stop();
        UpdateStinger(dt);
        float env = Brain.Level * Brain.Level * (3f - 2f * Brain.Level);
        music.volume = env * Loudness * GameSettings.MusicVolume * stingDuck * Mathf.Lerp(1f, 0.45f, MazraaAudio.Ducked);
    }

    private MusicCue Read(float dt)
    {
        bool loading = LoadingScreen.Visible;
        var c = new MusicCue
        {
            title = GameMenu.OnTitle || (loading && (Brain.Started == 0 || TitlePlaying)),
            delta = Regions.CurrentId == "nile_delta",
        };
        c.hold = loading && !c.title;
        c.quiet = !c.title && (CutsceneDirector.Busy || MazraaAudio.Speaking || EngineNear());
        var clock = WorldClock.Instance;
        if (clock == null) { if (!c.title) c.hold = true; return c; }   // between two scenes
        c.phase = MusicBrain.PhaseAt(6f + clock.DayProgress * 24f);
        c.rain = clock.Weather == Weather.Rain;
        c.village = InVillage(dt, Cue.village);
        return c;
    }

    private static bool EngineNear()
    {
        var v = Vehicle.Current;
        return v != null && v.Fuel > 0f && v.Drive != null && v.Drive.EngineOn;
    }

    /// <summary>In a town or souq (leaving needs a third more distance than entering, so its edge does not flicker).</summary>
    private bool InVillage(float dt, bool was)
    {
        if (player == null && (findTimer -= dt) <= 0f)
        {
            findTimer = 1f;
            var inputs = FindAnyObjectByType<StarterAssets.StarterAssetsInputs>();
            if (inputs != null) player = inputs.transform;
        }
        var world = OpenWorld.Instance;
        if (world == null || world.Layout == null) return false;
        Vector3 p = Vehicle.Current != null ? Vehicle.Current.transform.position : player != null ? player.position : Vector3.zero;
        foreach (var poi in world.Layout.Pois)
        {
            if (poi.kind != PoiKind.Town && poi.kind != PoiKind.VillageSouq) continue;
            Vector3 d = p - poi.pos; d.y = 0f;
            if (d.magnitude < poi.radius * (was ? 1.6f : 1.2f)) return true;
        }
        return false;
    }
}
