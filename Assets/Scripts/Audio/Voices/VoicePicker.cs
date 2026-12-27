using System;
using System.Collections.Generic;

[Serializable]
public class VoiceLine
{
    /// <summary>region eg | sa; cat greet, shop, mission, worker, rain ... (Tools/voice/lines.py and talk.txt); voice elder, man, woman, youth, kid; when "", am or pm; rec: there is a recording.</summary>
    public string id, region, cat, voice, when, ar, en; public bool rec;
}
[Serializable] public class VoiceFile { public VoiceLine[] lines; }

/// <summary>Chooses what someone says: the map's dialect, the speaker's voice, the hour, and no line twice within five minutes.
/// Plain logic without the engine. Pick: nothing left to say = null. PickFor: somebody was asked and always answers; each person
/// remembers their last lines and never says the same one twice in a row.</summary>
public class VoicePicker
{
    public const float RepeatAfter = 300f;   // seconds
    public const int Remembers = 12;         // lines per person
    public const float RecordedWeight = 5f;  // a line with a recording is chosen more often than a silent one
    public readonly VoiceLine[] Lines;
    private readonly Dictionary<string, float> said = new Dictionary<string, float>();
    private readonly Dictionary<string, List<string>> memory = new Dictionary<string, List<string>>();
    private readonly Dictionary<string, List<VoiceLine>> index = new Dictionary<string, List<VoiceLine>>();
    private readonly List<VoiceLine> pool = new List<VoiceLine>();
    private static readonly List<VoiceLine> none = new List<VoiceLine>();
    private readonly Random rnd;

    public VoicePicker(VoiceLine[] lines, int seed)
    {
        Lines = lines ?? new VoiceLine[0]; rnd = new Random(seed);
        foreach (var l in Lines) { string k = Key(l.region == "eg", l.cat, l.voice); List<VoiceLine> a; if (!index.TryGetValue(k, out a)) index[k] = a = new List<VoiceLine>(); a.Add(l); }
    }
    private static string Key(bool egypt, string cat, string voice) => (egypt ? "eg|" : "sa|") + cat + "|" + voice;
    public List<VoiceLine> Of(bool egypt, string cat, string voice) { List<VoiceLine> a; return index.TryGetValue(Key(egypt, cat, voice), out a) ? a : none; }

    public static bool Fits(string when, float hour) => string.IsNullOrEmpty(when) || (when == "am" ? hour >= 5f && hour < 12f : hour >= 17f || hour < 4f);

    public VoiceLine Pick(bool egypt, string cat, string voice, float hour, float now)
    {
        pool.Clear();
        foreach (var l in Of(egypt, cat, voice)) if (Fits(l.when, hour) && !Fresh(l, now)) pool.Add(l);
        return pool.Count == 0 ? null : Take(Weighted(), null, now);
    }
    private bool Fresh(VoiceLine l, float now) { float t; return said.TryGetValue(l.id, out t) && now - t < RepeatAfter; }
    private VoiceLine Weighted()
    {
        float all = 0f; foreach (var l in pool) all += l.rec ? RecordedWeight : 1f;
        float r = (float)rnd.NextDouble() * all; foreach (var l in pool) if ((r -= l.rec ? RecordedWeight : 1f) <= 0f) return l;
        return pool[pool.Count - 1];
    }
    private VoiceLine Take(VoiceLine l, List<string> mem, float now)
    {
        said[l.id] = now; if (mem != null) { mem.Remove(l.id); mem.Add(l.id); if (mem.Count > Remembers) mem.RemoveAt(0); }
        return l;
    }

    /// <summary>A silent line only when nothing of these kinds, nor anything in "spare", was recorded for this voice (or a child's older brother).</summary>
    public VoiceLine PickHeard(string person, bool egypt, List<KeyValuePair<string, float>> kinds, List<KeyValuePair<string, float>> spare, string voice, float hour, float now)
    {
        onlyHeard = true;
        try
        {
            var l = PickFor(person, egypt, kinds, voice, hour, now); if (l == null && voice == "kid") l = PickFor(person, egypt, kinds, "youth", hour, now);
            if (l == null && spare != null) { l = PickFor(person, egypt, spare, voice, hour, now); if (l == null && voice == "kid") l = PickFor(person, egypt, spare, "youth", hour, now); }
            if (l != null) return l;
        }
        finally { onlyHeard = false; }
        return PickFor(person, egypt, kinds, voice, hour, now);
    }
    private bool onlyHeard;
    /// <summary>Is there a recording of this kind for this voice?</summary>
    public bool Heard(bool egypt, string cat, string voice) { foreach (var l in Of(egypt, cat, voice)) if (l.rec) return true; return voice == "kid" && Heard(egypt, cat, "youth"); }

    /// <summary>One line of the wanted kinds (kind, weight) for this person. First what nobody said lately, then what this person did
    /// not say lately, at worst the one they said longest ago; null only when this voice has no line of these kinds, or just the last one again.</summary>
    public VoiceLine PickFor(string person, bool egypt, List<KeyValuePair<string, float>> kinds, string voice, float hour, float now)
    {
        List<string> mem; if (!memory.TryGetValue(person, out mem)) memory[person] = mem = new List<string>();
        for (int pass = 0; pass < 3; pass++)
        {
            var left = new List<KeyValuePair<string, float>>(kinds);
            while (left.Count > 0)
            {
                float all = 0f; foreach (var k in left) all += k.Value;
                float r = (float)rnd.NextDouble() * all; int at = left.Count - 1; for (int i = 0; i < left.Count; i++) if ((r -= left[i].Value) <= 0f) { at = i; break; }
                pool.Clear();
                foreach (var l in Of(egypt, left[at].Key, voice)) if ((l.rec || !onlyHeard) && Fits(l.when, hour) && (pass == 0 ? !Fresh(l, now) && !mem.Contains(l.id) : pass == 1 ? !mem.Contains(l.id) : mem.Count == 0 || mem[mem.Count - 1] != l.id)) pool.Add(l);
                if (pool.Count > 0 && pass == 2) { pool.Sort((x, y) => mem.IndexOf(x.id).CompareTo(mem.IndexOf(y.id))); return Take(pool[0], mem, now); }
                if (pool.Count > 0) return Take(Weighted(), mem, now);
                left.RemoveAt(at);
            }
        }
        return null;
    }
}
