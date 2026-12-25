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
    /// <summary>elder, man, woman or youth, from the body they wear. Little girls have no recorded voice: null.</summary>
    public static string VoiceOf(GameObject who)
    {
        var body = who != null ? who.GetComponentInChildren<PersonBody>() : null;
        string b = body != null ? body.Look.body : null;
        if (string.IsNullOrEmpty(b)) return who != null && who.name.Contains("female") ? "woman" : "man";
        if (b == "girl") return null;
        if (b.StartsWith("woman")) return "woman";
        if (b == "boy" || b.StartsWith("man_young")) return "youth";
        return b.StartsWith("man_old") ? "elder" : "man";
    }

    // ------------------------------------------------------------------ speaking
    /// <summary>Let someone say a line of this kind. Returns what was said, or null (someone else speaks, or nothing new to say).</summary>
    public static VoiceLine Say(string cat, GameObject who, string voice = null) => Instance != null && who != null ? Instance.Speak(cat, who, voice) : null;

    private VoiceLine Speak(string cat, GameObject who, string voice)
    {
        if (Talking && cat != "bump") return null;
        voice = voice ?? VoiceOf(who);
        var clock = WorldClock.Instance;
        float hour = clock != null ? (6f + clock.DayProgress * 24f) % 24f : 12f;
        var line = voice == null ? null : Picker.Pick(Regions.IsEgypt, cat, voice, hour, Time.unscaledTime);
        if (line == null) return null;
        var clip = Resources.Load<AudioClip>("Voices/" + line.id);
        Last = line; LastSpeaker = who; LastHadSound = clip != null; speaker = who.transform;
        busy = (clip != null ? clip.length : 1.2f + line.ar.Length * 0.05f) + 0.5f;
        quiet = QuietBetween;
        Source.Stop();
        Source.clip = clip;
        if (clip != null)
        {
            Source.transform.position = Mouth;
            Source.pitch = 0.97f + 0.06f * ((who.name.GetHashCode() & 255) / 255f);   // two men with one voice are not the same man
            Source.volume = GameSettings.VoiceVolume;
            Source.Play();
            MazraaAudio.Dialogue(busy);
        }
        if (bubble != null) Destroy(bubble);
        if (GameSettings.Subtitles || clip == null)
        {
            string ar = line.ar, en = line.en;
            bubble = CozyFx.DataLabel(null, who.transform.position + new Vector3(0f, 2.55f, 0f), () => Loc.IsArabic ? ar : en, 2.2f, Color.white).gameObject;
            Destroy(bubble, busy + 0.8f);
        }
        return line;
    }

    private Vector3 Mouth => speaker.position + new Vector3(0f, 1.5f, 0f);

    // ------------------------------------------------------------------ remarks nobody asked for
    private void OnWeather(Weather w)
    {
        string about = w == Weather.Rain ? "rain" : w == Weather.Heatwave ? "heat" : w == Weather.Sunny && lastWeather == Weather.Rain ? "clear" : null;
        lastWeather = w;
        if (about != null) Remark(about, 5f);
    }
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
                if (bubble != null) bubble.transform.position = speaker.position + new Vector3(0f, 2.55f, 0f);
            }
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
        if (quiet > 0f || Vehicle.Current != null) return;
        var near = Closest(Near, false, true);
        if (near == null) return;
        greeted[near] = Time.unscaledTime;
        Speak(Subject(near), near, null);
    }
}
