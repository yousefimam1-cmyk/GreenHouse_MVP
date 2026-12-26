using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

/// <summary>Score and world sound: the right piece for the hour, place and weather, long silences, no doubled music, ducking, focus, feet by ground.</summary>
public static class AudioTests
{
    private class Log { public string piece; public float from, to; public MusicCue cue; }

    /// <summary>Plays the brain against a fake clock: 24-minute days. cueAt gives the world at a second.</summary>
    private static List<Log> Play(MusicBrain b, float seconds, Func<float, MusicCue> cueAt, MusicBrain.Often often = MusicBrain.Often.Normal, float length = 128f)
    {
        var log = new List<Log>(); float ends = 0f; const float dt = 0.1f; bool playing = false;
        for (float t = 0f; t < seconds; t += dt)
        {
            var c = cueAt(t);
            string start = b.Step(dt, c, playing && t < ends, often);
            if (start != null)
            {
                T.Check2(!playing, "a piece started while another was playing");
                playing = true; ends = t + length; log.Add(new Log { piece = start, from = t, to = -1f, cue = c });
            }
            else if (playing && b.Now == MusicBrain.State.Silent) { playing = false; log[log.Count - 1].to = t; }
            if (b.Level < 0f || b.Level > 1.0001f) T.Check2(false, "level " + b.Level);
        }
        if (playing) log[log.Count - 1].to = seconds;
        return log;
    }

    private static void NetHostCheck() =>
        T.Check("Alone the game sleeps in the background", !Application.runInBackground);

    private static float HourAt(float t) => (6f + t / 1440f * 24f) % 24f;

    public static void Run()
    {
        Console.WriteLine("Music and sound");
        T.Fails2.Clear();
        // ---------------------------------------------------------------- the score, as logic
        T.Check("Score: hours -> dawn, day, golden hour, night", MusicBrain.PhaseAt(5f) == DayPhase.Dawn && MusicBrain.PhaseAt(12f) == DayPhase.Day && MusicBrain.PhaseAt(18f) == DayPhase.Sunset && MusicBrain.PhaseAt(23f) == DayPhase.Night && MusicBrain.PhaseAt(2f) == DayPhase.Night && MusicBrain.PhaseAt(24f + 12f) == DayPhase.Day);
        bool own = true, named = true;
        foreach (bool delta in new[] { false, true })
            foreach (DayPhase p in Enum.GetValues(typeof(DayPhase)))
                foreach (bool rain in new[] { false, true })
                    foreach (bool town in new[] { false, true })
                    {
                        var pool = MusicBrain.Pool(new MusicCue { delta = delta, phase = p, rain = rain, village = town });
                        string first = town && p != DayPhase.Night ? "village" : rain ? "rain" : (delta ? "delta_" : "najd_") + p.ToString().ToLower();
                        own &= pool[0] == first && pool.Count >= 3 && !pool.Any(x => x.StartsWith(delta ? "najd_" : "delta_"));
                        named &= pool.All(x => MusicBrain.Pieces.Contains(x));
                    }
        T.Check("Score: every place, hour and weather has its own piece first, at least 3 to choose from, never the other map's", own && named);

        for (int seed = 1; seed <= 4; seed++)
        {
            bool delta = seed % 2 == 0;
            var log = Play(new MusicBrain(seed), 3 * 1440f, t => new MusicCue { delta = delta, phase = MusicBrain.PhaseAt(HourAt(t)) });
            float on = log.Sum(l => l.to - l.from) / (3 * 1440f), minGap = 1e9f, maxGap = 0f; bool repeat = false, fits = true;
            for (int i = 0; i < log.Count; i++)
            {
                if (i > 0) { float g = log[i].from - log[i - 1].to; minGap = Math.Min(minGap, g); maxGap = Math.Max(maxGap, g); }
                for (int j = Math.Max(0, i - 2); j < i; j++) repeat |= log[j].piece == log[i].piece;
                fits &= MusicBrain.Pool(log[i].cue).Contains(log[i].piece);
            }
            T.Check("Score: 3 days (" + (delta ? "Delta" : "Najd") + ", seed " + seed + "): music 15-35% of the time, silences of 4-9 minutes, none twice in three, first after 60 s",
                on > 0.15f && on < 0.35f && minGap >= 239f && maxGap <= 541f && !repeat && fits && Math.Abs(log[0].from - 60f) < 1f, on.ToString("P0") + " gaps " + minGap + ".." + maxGap + " " + string.Join(" ", log.Select(l => l.piece)));
        }
        var rare = Play(new MusicBrain(9), 4320f, t => new MusicCue { phase = MusicBrain.PhaseAt(HourAt(t)) }, MusicBrain.Often.Rare);
        var many = Play(new MusicBrain(9), 4320f, t => new MusicCue { phase = MusicBrain.PhaseAt(HourAt(t)) }, MusicBrain.Often.Often);
        var none = Play(new MusicBrain(9), 4320f, t => new MusicCue { title = t < 100f, phase = MusicBrain.PhaseAt(HourAt(t)) }, MusicBrain.Often.Off);
        T.Check("Score: Rare < Often; Off leaves only the title theme", rare.Count < many.Count && none.Count == 1 && none[0].piece == "title", rare.Count + " " + many.Count + " " + none.Count);

        // sunset arrives while it is quiet: its piece comes in, but not before four minutes of rest
        var sun = Play(new MusicBrain(3), 1400f, t => new MusicCue { phase = t < 700f ? DayPhase.Day : DayPhase.Sunset });
        var golden = sun.FirstOrDefault(l => l.piece == "najd_sunset");
        T.Check("Score: the golden-hour piece comes with the golden hour", golden != null && golden.from >= 706f && golden.from < 1100f, golden == null ? "none" : golden.from + "");
        // edge of town: in and out every 3 s must change nothing
        var flick = Play(new MusicBrain(3), 500f, t => new MusicCue { phase = DayPhase.Day, village = (int)(t / 3f) % 2 == 0 });
        T.Check("Score: flickering at the edge of town does not restart anything", flick.Count == 1);
        // nothing starts while someone speaks / drives
        var talk = Play(new MusicBrain(3), 300f, t => new MusicCue { phase = DayPhase.Day, quiet = t < 200f });
        T.Check("Score: no piece starts during talk, a film or beside an engine", talk.Count == 1 && talk[0].from >= 199.9f, talk.Count > 0 ? talk[0].from + "" : "none");
        // map change under a playing piece: wrong piece fades slowly, is not cut
        var b2 = new MusicBrain(5); float lastLevel = 0f, drop = 0f; bool was = false;
        for (float t = 0f; t < 200f; t += 0.1f) { bool on2 = was; string s = b2.Step(0.1f, new MusicCue { phase = DayPhase.Day, delta = t > 90f }, on2); if (s != null) was = true; if (b2.Now == MusicBrain.State.Silent) was = false; drop = Math.Max(drop, lastLevel - b2.Level); lastLevel = b2.Level; }
        T.Check("Score: a piece that no longer fits fades over 10 s, never cut", b2.Now == MusicBrain.State.Silent && drop < 0.02f, "drop " + drop + " " + b2.Now);
        T.Check("Score: never two pieces at once, level always 0..1", T.Fails2.Count == 0, string.Join(",", T.Fails2.Take(3)));

        // ---------------------------------------------------------------- files
        var missing = MusicBrain.Pieces.Concat(new[] { "sting_goal", "sting_harvest", "sting_day" }).Where(n => Resources.Load<AudioClip>("Music/" + n) == null).ToList();
        var lens = MusicBrain.Pieces.Select(n => Resources.Load<AudioClip>("Music/" + n)).Where(c => c != null).Select(c => c.length).ToList();
        T.Check("Score: all 12 pieces and 3 stingers ship, 90-180 s each", missing.Count == 0 && lens.All(l => l >= 90f && l <= 180f), string.Join(",", missing) + " " + string.Join(",", lens));
        var names = new List<string> { "wind", "palms", "crickets", "frogs", "water", "rain_loop", "murmur", "bird_bulbul", "bird_sparrow", "bird_lark", "bird_dove", "dig", "pour", "brush", "cut", "thump", "coins", "harvest", "interact", "ui_move", "ui_click", "ui_back", "ui_open", "ui_error" };
        foreach (var a in new[] { "cow", "sheep", "goat", "camel", "chicken", "donkey", "dog", "rooster" }) names.Add(AmbientAudio.CallFor(a));
        foreach (var g in new[] { "sand", "soil", "straw", "gravel", "stone", "grass" }) for (int i = 0; i < 4; i++) names.Add("step_" + g + i);
        var gone = names.Where(n => Resources.Load<AudioClip>("Sounds/" + n) == null).ToList();
        T.Check("Sounds: every layer, animal, tool, tick and footstep has its file", gone.Count == 0, string.Join(",", gone));
        long bytes = new DirectoryInfo(Path.Combine(FakeEngine.ResourcesRoot, "Music")).GetFiles("*.ogg").Sum(f => f.Length);
        T.Check("Score: at most 30 MB", bytes < 30L << 20, (bytes >> 20) + " MB");

        // ---------------------------------------------------------------- in the game
        Program.BuildWorld();
        Regions.Select("najd");
        FakeEngine.Tick(0.02f);
        for (int i = 0; i < 400 && LoadingScreen.Visible; i++) FakeEngine.Tick(0.1f);
        if (GameMenu.Instance != null) GameMenu.Instance.Close();
        var md = MusicDirector.Instance; var clock = WorldClock.Instance;
        T.Check("Music director runs, one of it", md != null && UnityEngine.Object.FindObjectsByType<MusicDirector>(FindObjectsSortMode.None).Length == 1);
        // the rain you hear is not the piece "rain": when it had just rained, its loop was counted as a second piece of music
        T.SetProp(clock, "Weather", Weather.Rain); FakeEngine.Run(2f, 0.1f);
        T.Check("The sound of rain and the piece for rain are two clips with two names", AmbientAudio.Instance != null && UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Where(s => s.isPlaying && s.clip != null && s.transform.name != "Score").All(s => !MusicBrain.Pieces.Contains(s.clip.name)));
        T.SetProp(clock, "Weather", Weather.Sunny); T.SetProp(clock, "DayProgress", 0.2f);
        for (int i = 0; i < 1200 && md.Brain.Piece != "najd_day"; i++) md.Tick(0.1f);
        T.Check("In game: the day piece starts by itself and sounds", md.Brain.Piece == "najd_day" && md.Sounding, md.Brain.Piece + " " + md.Brain.Now + " gap " + md.Brain.Gap);
        // a save is loaded: a second scene brings its own AmbientAudio and AudioManager
        string before = md.Brain.Piece; int started = md.Brain.Started;
        new GameObject("Second scene").AddComponent<AmbientAudio>();
        FakeEngine.Run(1f, 0.1f);
        var playingScore = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Where(s => s.isPlaying && s.clip != null && MusicBrain.Pieces.Contains(s.clip.name)).ToList();
        T.Check("Loading a save does not double the music", MusicDirector.Ensure() == md && UnityEngine.Object.FindObjectsByType<MusicDirector>(FindObjectsSortMode.None).Length == 1 && playingScore.Count == 1 && md.Brain.Piece == before && md.Brain.Started == started, playingScore.Count + " sources");
        var score = playingScore.FirstOrDefault();
        for (int i = 0; i < 80; i++) md.Tick(0.1f);
        float full = score.volume;
        MazraaAudio.Dialogue(4f); for (int i = 0; i < 10; i++) md.Tick(0.1f);
        float ducked = score.volume;
        for (int i = 0; i < 80; i++) md.Tick(0.1f);
        T.Check("Music steps back while someone speaks, then returns", full > 0.3f && ducked < full * 0.6f && score.volume > full * 0.95f, full + " -> " + ducked + " -> " + score.volume);
        md.Sting("sting_goal", 1); md.Sting("sting_harvest", 2);
        for (int i = 0; i < 8; i++) md.Tick(0.1f);
        T.Check("First harvest that also finishes a goal: one flourish, the harvest's, over ducked music", md.LastStinger == "sting_harvest" && score.volume < full * 0.6f, md.LastStinger + " " + score.volume);

        // volumes, focus
        float m0 = GameSettings.MasterVolume; GameSettings.MasterVolume = 0.5f; MazraaAudio.Apply();
        T.Check("Settings > Master volume survives a scene start (it was reset to 100%)", Math.Abs(AudioListener.volume - 0.5f * MazraaAudio.Master) < 0.001f, AudioListener.volume + "");
        MazraaAudio.SetFocus(false); float away = AudioListener.volume; GameSettings.MuteInBackground = false; MazraaAudio.PushMaster(); float kept = AudioListener.volume;
        GameSettings.MuteInBackground = true; MazraaAudio.SetFocus(true);
        T.Check("Other window in front: silent (unless the setting is off), back at the same level", away == 0f && kept > 0.4f && Math.Abs(AudioListener.volume - 0.5f) < 0.001f);
        GameSettings.MasterVolume = m0; MazraaAudio.PushMaster();

        // world sound
        var aa = AmbientAudio.Instance ?? UnityEngine.Object.FindAnyObjectByType<AmbientAudio>();
        var player = GameObject.Find("PlayerCapsule").transform;
        if (Vehicle.Current != null) Vehicle.Current.Exit();
        int steps0 = aa.Footsteps;
        for (int i = 0; i < 40; i++) { player.position += new Vector3(0.25f, 0, 0); FakeEngine.Tick(0.1f); }
        var stepSource = (AudioSource)T.Get(aa, "steps");
        T.Check("Footsteps can be heard (their source was at volume 0: silent since the first version)", aa.Footsteps > steps0 && stepSource.lastOneShotVolume > 0.05f, stepSource.lastOneShotVolume + "");
        AmbientAudio.Tool("dig");
        T.Check("Hand tools sound", aa.LastTool == "dig" && ((AudioSource)T.Get(aa, "hands")).lastOneShotVolume > 0.3f);
        T.SetProp(clock, "Weather", Weather.Rain); FakeEngine.Run(4f, 0.2f);
        T.Check("Rain is heard when it rains", aa.RainVolume > 0.2f, aa.RainVolume + "");
        T.SetProp(clock, "Weather", Weather.Sunny); FakeEngine.Run(4f, 0.2f);
        T.Check("...and stops after it", aa.RainVolume == 0f, aa.RainVolume + "");
        T.SetProp(clock, "DayProgress", 0.7f); AmbientAudio.AddWater(player.position + new Vector3(5f, 0f, 0f)); FakeEngine.Run(4f, 0.2f);
        T.Check("Water is heard beside water; frogs only in the Delta", aa.WaterVolume > 0.2f && aa.FrogVolume == 0f, aa.WaterVolume + " " + aa.FrogVolume);
        var world = OpenWorld.Instance;
        if (world != null && world.Layout != null)
        {
            var town = world.Layout.Pois.First(p => p.kind == PoiKind.Town); Vector3 home = player.position;
            T.SetProp(clock, "DayProgress", 0.2f); player.position = town.pos; FakeEngine.Run(5f, 0.2f);
            T.Check("Market: a murmur by day, the score knows it is in town, paving underfoot", aa.CrowdVolume > 0.2f && md.Cue.village && AmbientAudio.GroundAt(town.pos + new Vector3(3f, 0f, 3f)) == "stone", aa.CrowdVolume + " " + md.Cue.village + " " + AmbientAudio.GroundAt(town.pos));
            player.position = home; FakeEngine.Run(2f, 0.2f);
        }
        T.Check("Birds belong to the map and the hour", AmbientAudio.BirdFor(false, 6f, 0) == "bird_lark" && AmbientAudio.BirdFor(true, 6f, 0) == "bird_bulbul");
        T.Check("The cock crows at dawn only, egrets call in the Delta only", AmbientAudio.BirdFor(false, 5.5f, 11) == "rooster" && AmbientAudio.BirdFor(false, 13f, 11) != "rooster" && AmbientAudio.BirdFor(true, 12f, 10) == "egret" && Enumerable.Range(0, 12).All(i => AmbientAudio.BirdFor(false, 12f, i) != "egret"));
        T.Check("An animal without a voice stays silent", AmbientAudio.CallFor("stork") == "" && AmbientAudio.CallFor("ibex") == "goat");
        int ui0 = UiSounds.Count; GameMenu.Instance.Open(GameMenu.Mode.Pause); GameMenu.Instance.List.Choose(0); if (GameMenu.IsOpen) GameMenu.Instance.Close();
        T.Check("Menu ticks", UiSounds.Count > ui0 && UiSounds.Last == "ui_click");
        float ui = GameSettings.UiVolume; GameSettings.UiVolume = 0f; int ui1 = UiSounds.Count; UiSounds.Play("ui_click"); GameSettings.UiVolume = ui;
        T.Check("Menus slider at 0 silences them", UiSounds.Count == ui1);
        GameInput.ForceDevice(true, false);
        GameInput.OnDeviceChange(new UnityEngine.InputSystem.Gamepad(), UnityEngine.InputSystem.InputDeviceChange.Disconnected);
        T.Check("Controller unplugged while playing: the game pauses and prompts show keys", GameMenu.IsOpen && !GameInput.UsingGamepad);
        GameMenu.Instance.Close();
        NetHostCheck();
        var am = new GameObject("AM").AddComponent<AudioManager>(); T.Set(am, "sfxAS", am.gameObject.AddComponent<AudioSource>());
        var climb = new List<int>(); for (int i = 0; i < 9; i++) { am.PlayHarvest(); climb.Add(am.PickStep); FakeEngine.Tick(0.3f); } FakeEngine.Run(2f, 0.2f); am.PlayHarvest();
        T.Check("Picking in a row climbs an 8-step scale; a pause starts it again", climb.SequenceEqual(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 7 }) && am.PickStep == 0, string.Join(",", climb) + " then " + am.PickStep);
        UnityEngine.Object.Destroy(am.gameObject); AudioManager.Instance = null;
        Machines(aa, player);
    }

    private static void Machines(AmbientAudio aa, Transform player)
    {
        Console.WriteLine("Machines");
        // the mix, as maths: every class, over the whole rev range
        bool files = true, power = true, pitchOk = true, smooth = true, own = true; string bad = "";
        foreach (var id in EngineClass.Ids)
        {
            var c = EngineClass.Get(id); own &= c.id == id;
            foreach (var l in EngineMix.Loops) if (Resources.Load<AudioClip>("Sounds/eng_" + id + "_" + l) == null) { files = false; bad += id + l + " "; }
            foreach (float load in new[] { 0f, 0.5f, 1f })
            {
                float[] was = null;
                for (float r = 0f; r <= 1.0001f; r += 0.01f)
                {
                    var m = new EngineMix(); m.Step(c, r, load, 0.02f);
                    float sum = m.gain.Sum(g => g * g); power &= sum > 0.98f && sum < 1.02f;
                    for (int k = 0; k < 7; k++)
                        if (m.gain[k] > 0.25f) { float real = EngineMix.RpmOf(c, k) * m.pitch[k]; if (Math.Abs(real / m.Rpm - 1f) > 0.02f) { pitchOk = false; bad += id + " " + r + " "; } }
                    if (was != null) for (int k = 0; k < 7; k++) smooth &= Math.Abs(was[k] - m.gain[k]) < 0.15f;
                    was = (float[])m.gain.Clone();
                }
            }
        }
        T.Check("Engines: 7 classes with 7 own loops each", files && own, bad);
        T.Check("Engines: constant power over all revs and loads, no jumps, pitch is the revs", power && smooth && pitchOk, power + " " + smooth + " " + pitchOk + " " + bad);
        T.Check("Engines: a tuk-tuk is not a pitched tractor; trucks, taxis and bikes have their own", EngineClass.Of(new VehicleDef { kind = "tuktuk" }).id == "small" && EngineClass.Of(new VehicleDef { kind = "truck", engineSound = "diesel" }).id == "truck" && EngineClass.Of(new VehicleDef { kind = "car", engineSound = "petrol" }).id == "petrol" && EngineClass.Of(new VehicleDef { kind = "bike" }).id == "bike" && EngineClass.Of(Tractor.Instance).id == "tractor");
        var extra = new[] { "gear_whine", "cooling_fan", "cab_hum", "cab_rattle", "panel_rattle", "wind_rush", "tyre_asphalt", "tyre_gravel", "tyre_soil", "tyre_sand", "tyre_skid", "work_soil", "work_mow", "work_seed", "work_spray", "work_bale", "work_thresh", "grain_flow", "reverse_beep", "start_diesel", "start_small", "engine_stop", "hydraulic", "hitch_clank", "gear_click", "air_release", "door", "pump", "storm_wind", "sand_hiss", "thunder0", "thunder1", "thunder2", "build_place", "craft_done", "hit_wood", "hit_stone", "hit_metal", "hit_earth", "hit_plant" }
            .Concat(AnimalSpeciesIds().Select(AmbientAudio.CallFor).Where(x => x != "")).Concat(Enum.GetValues(typeof(Implement)).Cast<Implement>().Select(MachineAudio.WorkLoop).Where(x => x != null));
        var gone = extra.Where(n => Resources.Load<AudioClip>("Sounds/" + n) == null).Distinct().ToList();
        T.Check("Machines, storm, animals, hits: every sound has its file", gone.Count == 0, string.Join(",", gone));

        // in the game
        var truck = Tractor.Instance; var ma = aa.Machines;
        T.SetProp(WorldClock.Instance, "Weather", Weather.Sunny);
        truck.Interact(); FakeEngine.Run(2f, 0.05f);
        T.Check("Tractor: you hear its own engine running", Vehicle.Current == truck && ma.EnginePlaying && ma.EngineId == "tractor" && ma.Rpm >= 790f, ma.EngineId + " " + ma.Rpm);
        var sources = ((IEnumerable<AudioSource>)truck_sources(aa)).ToList();
        T.Check("Tractor: at most 4 engine loops at once, silent ones stopped", sources.Count(x => x.isPlaying && x.clip != null && x.clip.name.StartsWith("eng_tractor")) >= 1 && sources.Count(x => x.isPlaying && x.clip != null && x.clip.name.StartsWith("eng_tractor")) <= 4);
        truck.CameraRig.SetView(DriveView.Cab); FakeEngine.Run(1f, 0.05f);
        var filter = UnityEngine.Object.FindObjectsByType<AudioLowPassFilter>(FindObjectsSortMode.None)[0]; float cabCut = filter.cutoffFrequency;
        truck.CameraRig.SetView(DriveView.Chase); FakeEngine.Run(1f, 0.05f);
        T.Check("Cab view: the outside is duller, and clear again outside", cabCut < 2000f && filter.cutoffFrequency > 20000f, cabCut + " " + filter.cutoffFrequency);
        float mast = GameSettings.VehicleVolume; GameSettings.VehicleVolume = 0f; FakeEngine.Run(0.3f, 0.05f);
        T.Check("Vehicles slider at 0: no engine", sources.All(x => x.volume <= 0.001f || x.clip == null || !x.clip.name.StartsWith("eng_"))); GameSettings.VehicleVolume = mast;
        truck.Exit(); FakeEngine.Run(1.5f, 0.05f);
        T.Check("Out of the seat: its loops stop", !ma.EnginePlaying && sources.All(x => !x.isPlaying || x.clip == null || !x.clip.name.StartsWith("eng_tractor")), string.Join(",", sources.Where(x => x.isPlaying && x.clip != null).Select(x => x.clip.name)));

        var car = TrafficVehicle.Create(null, new VehicleDef { id = "t", kind = "tuktuk", model = "none", engineSound = "small" });
        car.transform.position = player.position + new Vector3(12f, 0f, 0f);
        FakeEngine.Run(2f, 0.1f); int heard = ma.OthersHeard;
        UnityEngine.Object.Destroy(car.gameObject); FakeEngine.Run(2f, 0.1f);
        T.Check("Traffic nearby is heard, and gone when it is gone", heard >= 1 && ma.OthersHeard < heard, heard + " -> " + ma.OthersHeard);

        int th = aa.Thunders;
        var ev = typeof(WeatherFX).GetField("Thunder", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null) as Action<float, float>;
        if (ev != null) ev(0.6f, 90f);
        T.Check("Thunder is heard", aa.Thunders == th + 1);
        GameEvents.RaiseCustom("build"); string b = aa.LastTool; GameEvents.RaiseCustom("craft");
        T.Check("Placing a piece and finishing a craft sound", b == "build_place" && aa.LastTool == "craft_done", b + " " + aa.LastTool);
        GameMenu.Instance.Open(GameMenu.Mode.Pause); string open = UiSounds.Last; GameMenu.Instance.Back(); string back = UiSounds.Last; if (GameMenu.IsOpen) GameMenu.Instance.Close();
        T.Check("Menus: open and back have their own sound", open == "ui_open" && back == "ui_back", open + " " + back);
    }

    private static AudioSource[] truck_sources(AmbientAudio aa) => UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Where(x => x.gameObject.name.StartsWith("Machine ")).ToArray();
    private static IEnumerable<string> AnimalSpeciesIds() => new[] { "camel", "horse", "donkey", "cow", "buffalo", "sheep", "goat", "dog", "cat", "fox", "gerbil", "lizard", "chicken", "pigeon", "hoopoe", "egret", "eagle", "fish" };
}
