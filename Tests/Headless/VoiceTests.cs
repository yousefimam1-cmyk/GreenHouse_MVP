using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

/// <summary>Spoken lines: the right dialect, voice and hour, nothing twice within five minutes, one speaker, text when there is no recording.</summary>
public static class VoiceTests
{
    public static void Run()
    {
        Console.WriteLine("Voices");
        int e0 = FakeEngine.Errors.Count;
        var file = JsonUtility.FromJson<VoiceFile>(Resources.Load<TextAsset>("Data/Voices/lines").text);
        var lines = file.lines;
        string[] cats = { "greet", "shop", "mission", "worker", "rain", "heat", "storm", "clear", "bump" };
        T.Check("Voices: every kind of line in both dialects, ids unique, Arabic and English text", lines.Select(l => l.id).Distinct().Count() == lines.Length
            && cats.All(c => lines.Any(l => l.cat == c && l.region == "eg") && lines.Any(l => l.cat == c && l.region == "sa")) && lines.All(l => l.ar.Length > 3 && l.en.Length > 3 && !l.en.StartsWith("@")));
        string dir = Path.Combine("../../Assets/Resources/Voices");
        var clips = Directory.Exists(dir) ? Directory.GetFiles(dir, "*.ogg").Select(Path.GetFileNameWithoutExtension).ToList() : new List<string>();
        T.Check("Voices: every recording belongs to a line", clips.All(c => lines.Any(l => l.id == c)), clips.Count + " of " + lines.Length + " lines recorded");

        if (clips.Count > 0) T.Check("Voices: at least 3 recorded greetings and all four voices on each map", new[] { "eg", "sa" }.All(r => clips.Count(c => c.StartsWith(r + "_greet")) >= 3 && new[] { "elder", "man", "woman", "youth" }.All(v => clips.Any(c => c.StartsWith(r + "_") && c.Contains("_" + v)))));
        bool right = true, fresh = true; var last = new Dictionary<string, float>(); int said = 0;
        var p = new VoicePicker(lines, 5);
        for (float t = 0f; t < 3600f; t += 7f)
        {
            float hour = t / 60f % 24f; bool egypt = t < 1800f;
            var l = p.Pick(egypt, "greet", "man", hour, t);
            if (l == null) continue;
            said++;
            right &= l.region == (egypt ? "eg" : "sa") && l.voice == "man" && VoicePicker.Fits(l.when, hour);
            if (last.TryGetValue(l.id, out float was)) fresh &= t - was >= 300f;
            last[l.id] = t;
        }
        T.Check("Voices: the map's dialect, the speaker's voice, the hour", right && said > 10, said + "");
        T.Check("Voices: no line twice within five minutes", fresh);

        var host = new GameObject("voice test"); var vl = host.AddComponent<VoiceLines>();
        var a = new GameObject("a character-male"); var b = new GameObject("b character-female");
        FakeEngine.Tick(0.02f);
        var one = VoiceLines.Say("shop", a);
        T.Check("Voices: a man at the stall speaks, a second person waits", one != null && one.voice == "man" && vl.Talking && VoiceLines.Say("greet", b) == null);
        T.Check("Voices: heard from where they stand", vl.Source.spatialBlend == 1f && vl.Source.maxDistance <= 25f);
        var hit = VoiceLines.Say("bump", b);
        T.Check("Voices: a bump is answered at once, in a woman's voice", hit != null && hit.voice == "woman");
        for (int i = 0; i < 600; i++) FakeEngine.Tick(0.02f);
        T.Check("Voices: then it is quiet again", !vl.Talking);
        T.Check("Voices: volume and subtitles are settings", GameSettings.Subtitles && GameSettings.VoiceVolume == 1f);
        UnityEngine.Object.Destroy(host); UnityEngine.Object.Destroy(a); UnityEngine.Object.Destroy(b);
        FakeEngine.Tick(0.02f);
        T.Check("Voices: no errors", FakeEngine.Errors.Count == e0, string.Join(" | ", FakeEngine.Errors.Skip(e0).Take(3)));
    }
}
