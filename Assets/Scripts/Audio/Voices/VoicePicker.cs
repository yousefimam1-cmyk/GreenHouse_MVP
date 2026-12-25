using System;
using System.Collections.Generic;

[Serializable]
public class VoiceLine
{
    /// <summary>region eg | sa; cat greet, shop, mission, worker, rain, heat, storm, clear, bump; voice elder, man, woman, youth; when "", am or pm.</summary>
    public string id, region, cat, voice, when, ar, en;
}
[Serializable] public class VoiceFile { public VoiceLine[] lines; }

/// <summary>Chooses what someone says: the map's dialect, the speaker's voice, the hour, and no line twice within five minutes.
/// Plain logic without the engine. Nothing left to say = null, then they stay silent.</summary>
public class VoicePicker
{
    public const float RepeatAfter = 300f;   // seconds
    public readonly VoiceLine[] Lines;
    private readonly Dictionary<string, float> said = new Dictionary<string, float>();
    private readonly List<VoiceLine> pool = new List<VoiceLine>();
    private readonly Random rnd;

    public VoicePicker(VoiceLine[] lines, int seed) { Lines = lines ?? new VoiceLine[0]; rnd = new Random(seed); }

    public static bool Fits(string when, float hour) => string.IsNullOrEmpty(when) || (when == "am" ? hour >= 5f && hour < 12f : hour >= 17f || hour < 4f);

    public VoiceLine Pick(bool egypt, string cat, string voice, float hour, float now)
    {
        pool.Clear();
        string region = egypt ? "eg" : "sa";
        foreach (var l in Lines)
            if (l.region == region && l.cat == cat && l.voice == voice && Fits(l.when, hour) && !(said.TryGetValue(l.id, out float t) && now - t < RepeatAfter)) pool.Add(l);
        if (pool.Count == 0) return null;
        var pick = pool[rnd.Next(pool.Count)];
        said[pick.id] = now;
        return pick;
    }
}
