using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// People speak: short recorded lines in the dialect of the map (Cairo on the Delta map, Najdi on the Najd map), heard from where
/// they stand (Sound > Voices), with the words over their head (Sound > Subtitles). They greet you when you walk up, call
/// you over when they have a job, welcome you at a stall, talk about their work and the weather, and complain when bumped.
/// One person speaks at a time. A line without a recording is shown as text only. Lines: Resources/Data/Voices/lines.json,
/// recordings: Resources/Voices/{id}, both made by Tools/voice (licences: Tools/voice/LICENCES.md).
/// </summary>
[MazraaSystem(83)]
public class VoiceLines : MonoBehaviour
{
    public static VoiceLines Instance { get; private set; }

    public const float Near = 4.5f, Far = 22f;       // walk up this close and they speak; heard this far
    public const float QuietBetween = 14f;           // seconds between two remarks nobody asked for
    public const float SamePerson = 240f;            // seconds before the same person greets again

    public VoicePicker Picker { get; private set; }
    public VoiceLine Last { get; private set; }
    public GameObject LastSpeaker { get; private set; }
    public AudioSource Source { get; private set; }
    public bool LastHadSound { get; private set; }
    public bool Talking => busy > 0f;

    private readonly Dictionary<GameObject, float> greeted = new Dictionary<GameObject, float>();
    private float busy, quiet = 6f, look, remarkIn = -1f;
    private string remark;
    private bool stormSoon;
    private Weather lastWeather = Weather.Sunny;
    private Transform player, speaker;
    private GameObject bubble;

    private void Awake()
    {
        Instance = this;
        var file = Resources.Load<TextAsset>("Data/Voices/lines");
        var data = file != null ? JsonUtility.FromJson<VoiceFile>(file.text) : null;
        Picker = new VoicePicker(data?.lines, System.Environment.TickCount);
        var go = new GameObject("Voice");
        go.transform.SetParent(transform, false);
        Source = go.AddComponent<AudioSource>();
        Source.playOnAwake = false; Source.spatialBlend = 1f; Source.dopplerLevel = 0f; Source.priority = 40;
        Source.rolloffMode = AudioRolloffMode.Linear; Source.minDistance = 2.5f; Source.maxDistance = Far;
    }
    private void OnEnable() { WorldClock.WeatherChanged += OnWeather; GameEvents.Custom += OnCustom; }
    private void OnDisable() { WorldClock.WeatherChanged -= OnWeather; GameEvents.Custom -= OnCustom; }
    private void OnDestroy() { if (Instance == this) Instance = null; }

    // ------------------------------------------------------------------ who sounds like what
    /// <summary>elder, man, woman, youth or kid (boys and girls), from the body they wear.</summary>
    public static string VoiceOf(GameObject who)
    {
        var body = who != null ? who.GetComponentInChildren<PersonBody>() : null;
        string b = body != null ? body.Look.body : null;
        if (string.IsNullOrEmpty(b)) return who != null && who.name.Contains("female") ? "woman" : "man";
        if (b == "girl" || b == "boy") return "kid";
        if (b.StartsWith("woman")) return "woman";
        if (b.StartsWith("man_young")) return "youth";
        return b.StartsWith("man_old") ? "elder" : "man";
    }

    // ------------------------------------------------------------------ speaking
    /// <summary>Let someone say a line of this kind. Returns what was said, or null (someone else speaks, or nothing new to say).</summary>
    public static VoiceLine Say(string cat, GameObject who, string voice = null) => Instance != null && who != null ? Instance.Speak(cat, who, voice) : null;

    /// <summary>The kinds that belong together: a greeting may be any way to say hello.</summary>
    private static string[] Kin(string cat) => cat == "greet" ? new[] { "hello", "greet" } : cat == "shop" ? new[] { "shop", "keeper" } : new[] { cat };
    public static float Hour { get { var c = WorldClock.Instance; return c != null ? (6f + c.DayProgress * 24f) % 24f : 12f; } }

    private VoiceLine Speak(string cat, GameObject who, string voice)
    {
        if (Talking && cat != "bump") return null;
        voice = voice ?? VoiceOf(who);
        var kin = Kin(cat); int first = Random.Range(0, kin.Length); VoiceLine line = null;
        for (int i = 0; i < kin.Length && line == null; i++) line = Picker.Pick(Regions.IsEgypt, kin[(first + i) % kin.Length], voice, Hour, Time.unscaledTime);
        if (line == null) return null;
        then.Clear(); Play(line, who);
        return line;
    }

    private struct Next { public VoiceLine line; public GameObject who; }
    private readonly Queue<Next> then = new Queue<Next>();
    /// <summary>What was said last, with the names filled in, in the language of the game.</summary>
    public string LastText { get; private set; } = "";
    public bool Waiting => then.Count > 0;

    private static readonly List<KeyValuePair<string, float>> Spare = TalkTopics.Just("chat", "hello", "greet", "known", "bye");
    /// <summary>One line of these kinds for this person, who always answers, with a recording if there is any that fits (exact: the words matter, then rather silent). later: after what is being said now; else it interrupts.</summary>
    public VoiceLine Ask(GameObject who, List<KeyValuePair<string, float>> kinds, bool later = false, bool exact = false)
    {
        if (who == null) return null;
        var line = Picker.PickHeard(who.GetInstanceID().ToString(), Regions.IsEgypt, kinds, exact ? null : Spare, VoiceOf(who), Hour, Time.unscaledTime); if (line == null) return null;
        if (later && (Talking || then.Count > 0)) then.Enqueue(new Next { line = line, who = who }); else { then.Clear(); Play(line, who); }
        return line;
    }

    /// <summary>Set by PeopleTalk: puts a family, a place or a crop of this map into {home}, {place}, {good}.</summary>
    public static System.Func<string, string> Fill;

    private void Play(VoiceLine line, GameObject who)
    {
        var clip = line.rec ? Resources.Load<AudioClip>("Voices/" + line.id) : null;
        var old = Source.clip;
        Last = line; LastSpeaker = who; LastHadSound = clip != null; speaker = who.transform;
        busy = (clip != null ? clip.length : 1.2f + line.ar.Length * 0.05f) + 0.35f;
        quiet = QuietBetween;
        Source.Stop();
        Source.clip = clip;
        if (old != null && old != clip) Resources.UnloadAsset(old);   // hundreds of clips: only the one that is heard stays in memory
        if (clip != null)
        {
            Source.transform.position = Mouth;
            Source.pitch = (line.voice == "youth" && VoiceOf(who) == "kid" ? 1.18f : 1f) * (0.97f + 0.06f * ((who.name.GetHashCode() & 255) / 255f));   // two men with one voice are not the same man
            Source.volume = GameSettings.VoiceVolume;
            Source.Play();
            MazraaAudio.Dialogue(busy);
        }
        PersonFace.Speak(who, busy);
        if (bubble != null) Destroy(bubble);
        string ar = line.ar, en = line.en;
        if (ar.IndexOf('{') >= 0) { string both = Fill != null ? Fill(ar + "\n" + en) : ar + "\n" + en; int cut = both.IndexOf('\n'); ar = both.Substring(0, cut); en = both.Substring(cut + 1); }
        LastText = Loc.IsArabic ? ar : en;
        if (GameSettings.Subtitles || clip == null)
        {
            var label = CozyFx.DataLabel(null, who.transform.position + new Vector3(0f, 2.55f, 0f), () => Broken(Loc.IsArabic ? ar : en), 2.2f, Color.white); bubble = label.gameObject;
            PlaceBubble();
            Destroy(bubble, busy + 0.8f);
        }
    }

    /// <summary>Did this person speak a moment ago (then nobody else puts words over their head)?</summary>
    public static bool Heard(GameObject who) => Instance != null && who != null && (Instance.LastSpeaker == who && Instance.Talking || Instance.greeted.TryGetValue(who, out float t) && Time.unscaledTime - t < SamePerson);

    /// <summary>In lines of about 30 letters.</summary>
    public static string Broken(string t)
    {
        var b = new System.Text.StringBuilder(); int n = 0;
        foreach (var w in t.Split(' ')) { if (n > 0 && n + w.Length > 32) { b.Append('\n'); n = 0; } else if (n > 0) { b.Append(' '); n++; } b.Append(w); n += w.Length; }
        return b.ToString();
    }

    /// <summary>Over their head; close up it comes down into the picture and gets smaller, so that what they say can always be read.</summary>
    private void PlaceBubble()
    {
        Vector3 p = speaker.position + new Vector3(0f, 2.55f, 0f); float size = 1f; var cam = Camera.main;
        if (cam != null)
        {
            Vector3 v = cam.WorldToViewportPoint(p);
            if (v.z > 0.3f && v.z < 9f) { size = Mathf.Clamp(v.z * 0.5f, 0.3f, 1.6f); if (v.y > 0.8f) p = cam.ViewportToWorldPoint(new Vector3(Mathf.Clamp(v.x, 0.25f, 0.75f), 0.8f, v.z)); }
        }
        bubble.transform.position = p; bubble.transform.localScale = Vector3.one * size;
    }

    private Vector3 Mouth => speaker.position + new Vector3(0f, 1.5f, 0f);

    // ------------------------------------------------------------------ remarks nobody asked for
    private void OnWeather(Weather w)
    {
        string about = w == Weather.Rain ? "rain" : w == Weather.Heatwave ? "heat" : w == Weather.Sunny && lastWeather == Weather.Rain ? "clear" : null;
        lastWeather = w;
        if (about != null) Remark(about, 5f);
    }
    public void MarkGreeted(GameObject who) { if (who != null) greeted[who] = Time.unscaledTime; }
    private void OnCustom(string type, float amount) { if (type == "hireWorker") Remark("worker", 2f); }
    private void Remark(string cat, float after) { remark = cat; remarkIn = after; }

    /// <summary>What a person you walk up to talks about.</summary>
    private static string Subject(GameObject who)
    {
        if (StoryManager.Instance != null && StoryManager.Instance.Things.Contains(who)) return "mission";
        var a = who.GetComponent<Actor>();
        return a != null && a.mode == ActorMode.Worker ? "worker" : "greet";
    }

    /// <summary>The person standing at a stall, or null.</summary>
    public static GameObject Keeper(Vector3 stall) => Instance != null ? Instance.ClosestTo(stall, 7f, false, false) : null;

    private GameObject Closest(float range, bool worker, bool fresh) => player == null ? null : ClosestTo(player.position, range, worker, fresh);
    private GameObject ClosestTo(Vector3 from, float range, bool worker, bool fresh)
    {
        if (NpcBump.Instance == null) return null;
        GameObject best = null; float d2 = range * range;
        foreach (var t in NpcBump.Instance.Targets)
        {
            if (t == null) continue;
            float d = (t.position - from).sqrMagnitude;
            if (d >= d2 || NpcBump.IsAnimal(t.gameObject) || !t.gameObject.activeInHierarchy) continue;
            if (fresh && greeted.TryGetValue(t.gameObject, out float when) && Time.unscaledTime - when < SamePerson) continue;
            if (worker) { var a = t.GetComponent<Actor>(); if (a == null || a.mode != ActorMode.Worker) continue; }
            d2 = d; best = t.gameObject;
        }
        return best;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (busy > 0f)
        {
            busy -= dt;
            if (speaker != null)
            {
                if (Source.isPlaying) { Source.transform.position = Mouth; Source.volume = GameSettings.VoiceVolume; }
                if (bubble != null) PlaceBubble();
            }
            if (busy <= 0f && then.Count > 0) { var n = then.Dequeue(); if (n.who != null && n.who.activeInHierarchy) Play(n.line, n.who); }
            return;
        }
        quiet -= dt;
        if (remarkIn > 0f) remarkIn -= dt;
        if ((look -= dt) > 0f) return;
        look = 0.5f;
        if (CutsceneDirector.Busy) return;
        if (player == null) { var p = GameObject.FindGameObjectWithTag("Player"); if (p == null) return; player = p.transform; }

        bool storm = EventDirector.Instance != null && EventDirector.Instance.StormSoon;
        if (storm && !stormSoon) Remark("storm", 3f);
        stormSoon = storm;

        if (remark != null && remarkIn <= 0f)
        {
            var who = Closest(Far * 0.7f, remark == "worker", false);
            string cat = remark; remark = null;
            if (who != null && Speak(cat, who, null) != null) return;
        }
        if (quiet > 0f || (Vehicle.Current != null && Mathf.Abs(Vehicle.Current.Speed) > 5f)) return;   // driving slowly past people: they have an opinion
        var near = Closest(Vehicle.Current != null ? Near * 2f : Near, false, true);
        if (near == null) return;
        greeted[near] = Time.unscaledTime;
        string about = Subject(near);
        if (about == "greet" && PeopleTalk.Instance != null) PeopleTalk.Instance.Hail(near); else Speak(about, near, null);
    }
}
