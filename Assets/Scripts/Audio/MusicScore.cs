using System;
using System.Collections.Generic;

/// <summary>Part of the day, for the score: first light, working day, golden hour, night.</summary>
public enum DayPhase { Dawn, Day, Sunset, Night }

/// <summary>Everything the score reacts to, sampled each frame by MusicDirector.</summary>
public struct MusicCue
{
    public bool title;        // title screen / main menu (and the first loading screen)
    public bool hold;         // a save is loading: keep what plays, start nothing
    public bool quiet;        // someone speaks, a film runs or an engine is near: start nothing new
    public bool delta;        // Nile Delta map (else Najd)
    public bool village;      // the player is in a town or souq
    public bool rain;
    public DayPhase phase;
}

/// <summary>
/// Decides what plays and when (pure logic, tested headless; MusicDirector owns the one AudioSource). A piece of about two
/// minutes, then 4 to 9 minutes of world sound only; a new hour or place may bring its piece in as soon as the 4 minutes are
/// over. No piece comes back within three. All pieces are original (Tools/audio/score.py): Resources/Music/&lt;name&gt;.
/// </summary>
public class MusicBrain
{
    public enum State { Silent, Playing, Fading }
    /// <summary>Settings > Sound > Music plays.</summary>
    public enum Often { Off, Rare, Normal, Often }

    /// <summary>Seconds: a new place / hour must last this long to count; how long a piece that no longer fits plays on; fades.</summary>
    public const float Settle = 6f, Grace = 45f, FadeIn = 6f, FadeOut = 10f, TitleFade = 2.5f, FirstPiece = 60f, TitleGap = 20f, AfterChange = 8f;

    public static readonly string[] Pieces =
    {
        "title", "najd_dawn", "najd_day", "najd_sunset", "najd_night", "delta_dawn", "delta_day", "delta_sunset", "delta_night", "rain", "village", "fields",
    };

    public static float GapMin(Often o) => o == Often.Rare ? 540f : o == Often.Often ? 90f : 240f;
    public static float GapMax(Often o) => o == Often.Rare ? 960f : o == Often.Often ? 240f : 540f;

    public State Now { get; private set; }
    /// <summary>Piece playing or fading ("" in the silences).</summary>
    public string Piece { get; private set; } = "";
    /// <summary>Fade envelope 0..1 (the music volume setting comes on top).</summary>
    public float Level { get; private set; }
    /// <summary>Seconds of silence left before the next piece.</summary>
    public float Gap { get; private set; } = 0.2f;
    /// <summary>Seconds since the last piece ended in the game (large when none has).</summary>
    public float Rest { get; private set; } = 9999f;
    public int Started { get; private set; }

    private readonly Random rnd;
    private readonly List<string> recent = new List<string>();   // the last two pieces heard in the game
    private string key = "", candidate = "";
    private float held, wrong, fadeSeconds = FadeOut;
    private MusicCue settled;

    public MusicBrain(int seed) { rnd = new Random(seed); }

    public static DayPhase PhaseAt(float hour)
    {
        hour = ((hour % 24f) + 24f) % 24f;
        return hour < 4.5f ? DayPhase.Night : hour < 8f ? DayPhase.Dawn : hour < 16.5f ? DayPhase.Day : hour < 19.25f ? DayPhase.Sunset : DayPhase.Night;
    }

    public static string KeyOf(MusicCue c) =>
        c.title ? "title" : (c.delta ? "delta" : "najd") + (c.village && c.phase != DayPhase.Night ? "|village" : "") + (c.rain ? "|rain" : "") + "|" + c.phase;

    /// <summary>Pieces that fit, best first: the souq (by day), the rain, this hour on this map, then two that also suit it.</summary>
    public static List<string> Pool(MusicCue c)
    {
        var p = new List<string>();
        if (c.title) { p.Add("title"); return p; }
        string map = c.delta ? "delta_" : "najd_";
        if (c.village && c.phase != DayPhase.Night) p.Add("village");      // the souq sleeps at night
        if (c.rain) p.Add("rain");
        switch (c.phase)
        {
            case DayPhase.Dawn: p.Add(map + "dawn"); p.Add("fields"); p.Add(map + "day"); break;
            case DayPhase.Day: p.Add(map + "day"); p.Add("fields"); p.Add("title"); break;
            case DayPhase.Sunset: p.Add(map + "sunset"); p.Add("title"); p.Add(map + "night"); break;
            default: p.Add(map + "night"); p.Add(map + "sunset"); p.Add("title"); break;
        }
        return p;
    }

    /// <summary>One frame. sounding = the source still has something to play. Returns the piece to start now, or null.</summary>
    public string Step(float dt, MusicCue cue, bool sounding, Often often = Often.Normal)
    {
        if (!cue.hold) Follow(dt, cue, often);
        switch (Now)
        {
            case State.Playing:
                Level = Math.Min(1f, Level + dt / (settled.title ? 1f : FadeIn));
                if (!sounding) { Finish(often); break; }
                if (cue.hold) break;
                bool off = often == Often.Off && !settled.title;
                if (!off && !leavingTitle && Pool(settled).Contains(Piece)) { wrong = 0f; break; }
                wrong += dt;
                if (off || leavingTitle || wrong >= Grace) { Now = State.Fading; fadeSeconds = off || settled.title || leavingTitle ? TitleFade : FadeOut; }
                break;
            case State.Fading:
                Level -= dt / fadeSeconds;
                if (Level <= 0f || !sounding) Finish(often);
                break;
            default:
                Rest += dt;
                Gap = Math.Max(0f, Gap - dt);
                if (Gap <= 0f && key != "" && !cue.hold && !cue.quiet && (settled.title || often != Often.Off)) return Begin();
                break;
        }
        return null;
    }

    private bool leavingTitle;

    /// <summary>Notice a new hour, place, weather or menu once it has lasted a moment.</summary>
    private void Follow(float dt, MusicCue cue, Often often)
    {
        string k = KeyOf(cue);
        if (k != candidate) { candidate = k; held = 0f; } else held += dt;
        if (k == key || !(cue.title || key == "title" || key == "" || held >= Settle)) return;
        bool fromTitle = key == "title";
        leavingTitle = fromTitle && Now != State.Silent;
        if (cue.title) Gap = 0.2f;
        else if (fromTitle || key == "") Gap = FirstPiece;                                            // let the farm be heard first
        else if (Now == State.Silent && Started > 0) Gap = Math.Min(Gap, Math.Max(AfterChange, GapMin(often) - Rest));   // the new hour's piece, but never before the rest is over
        key = k; settled = cue;
        wrong = cue.title || fromTitle ? Grace : 0f;
    }

    private string Begin()
    {
        var pool = Pool(settled);
        string pick = null;
        foreach (var p in pool) if (!recent.Contains(p)) { pick = p; break; }
        if (pick == null) pick = pool[rnd.Next(pool.Count)];
        if (!settled.title) { recent.Add(pick); if (recent.Count > 2) recent.RemoveAt(0); }
        wrong = 0f; Level = 0f;
        Now = State.Playing; Piece = pick; Started++;
        return pick;
    }

    private void Finish(Often often)
    {
        bool title = settled.title, wasTitle = leavingTitle;
        Now = State.Silent; Piece = ""; Level = 0f; leavingTitle = false;
        if (title) Gap = wrong >= Grace ? 0.2f : TitleGap;     // straight on when a game piece just made room
        else if (wasTitle) Gap = FirstPiece;
        else { Rest = 0f; Gap = GapMin(often) + (float)rnd.NextDouble() * (GapMax(often) - GapMin(often)); }
    }

    /// <summary>The piece could not be played (file missing): stay silent instead of trying every frame.</summary>
    public void Failed() { Finish(Often.Normal); if (Gap < 60f) Gap = 60f; }
}
