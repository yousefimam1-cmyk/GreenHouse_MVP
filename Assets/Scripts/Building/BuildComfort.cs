using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// How good a place is to live in. Around a bed (or a majlis seat): a roof overhead, walls on most sides, then the
/// furniture inside; each second and third piece of the same sort counts less, better materials and good repair count
/// more. 0-100. A comfortable home gives a rested day (walking speed, no thirst in the morning), faster workers, and
/// one more visitor at the roadside stand.
/// </summary>
public static class BuildComfort
{
    public class Report
    {
        public int score;
        public bool roof, walls, door, light, seat, carpet, coffee, bed, water;
        public Vector3 at;
        public string Level => score >= 80 ? "Guest palace" : score >= 60 ? "Welcoming home" : score >= 40 ? "Comfortable home" : score >= 20 ? "Simple shelter" : "Bare camp";
    }

    public static Report Home { get; private set; } = new Report();
    /// <summary>Set after a night at home: 0 = not rested .. 1.</summary>
    public static float Rested { get; private set; }
    public static float RestedSpeed => 1f + 0.1f * Rested;
    /// <summary>Workers' time between jobs is divided by this (up to 1.2).</summary>
    public static float WorkerPace => Home.score >= 20 ? 1f + 0.2f * Mathf.Clamp01(Home.score / 80f) : 1f;
    public static int ExtraVisitors => Home.score >= 60 ? 1 : 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void ResetStatics() { Home = new Report(); Rested = 0f; }

    public static void Slept(bool atHome) => Rested = atHome ? Mathf.Clamp01(Home.score / 80f) : 0f;

    private static readonly List<BuildPiece> near = new List<BuildPiece>();

    /// <summary>The best home on the farm: every bed and majlis seat is looked at.</summary>
    public static Report Update(BuildSite site)
    {
        var best = new Report();
        int looked = 0;
        foreach (var p in site.Pieces.Values)
        {
            if (p.def.tag != "bed" && p.def.tag != "seat") continue;
            if (++looked > 60) break;
            var r = Evaluate(site, p.pos);
            if (r.score > best.score) best = r;
        }
        return Home = best;
    }

    /// <summary>Does the flat segment from a to b cross this wall's line?</summary>
    private static bool Crosses(Vector3 a, Vector3 b, BuildPiece w)
    {
        Vector3 l = w.Local(a), m = w.Local(b);
        if (l.z * m.z > 0f || Mathf.Abs(l.z - m.z) < 1e-5f) return false;
        float x = Mathf.Lerp(l.x, m.x, l.z / (l.z - m.z));
        return Mathf.Abs(x) <= 1.55f;
    }

    private static bool Wallish(BuildPiece p) => p.def.type == PartClass.Wall && p.def.id != "wall_arch";

    public static Report Evaluate(BuildSite site, Vector3 at)
    {
        var r = new Report { at = at };
        near.Clear(); site.Near(at, 14f, near);
        float quality = 0f; int built = 0, hit = 0;
        foreach (var p in near)
        {
            if (p.def.type != PartClass.Slab && p.def.type != PartClass.Roof) continue;
            var l = p.Local(at);
            if (Mathf.Abs(l.x) <= 1.5f && Mathf.Abs(l.z) <= 1.5f && l.y < -1.5f && l.y > -6.5f) r.roof = true;
        }
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.PI / 6f + 0.13f; Vector3 to = at + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 12f;
            foreach (var p in near) if (Wallish(p) && Mathf.Abs(p.pos.y - at.y) < 0.6f && Crosses(at, to, p)) { hit++; break; }
        }
        r.walls = hit >= 9;
        var count = new Dictionary<string, int>(); float furniture = 0f;
        foreach (var p in near)
        {
            if (Mathf.Abs(p.pos.y - at.y) > 2.6f) continue;
            float dx = p.pos.x - at.x, dz = p.pos.z - at.z; if (dx * dx + dz * dz > 81f) continue;
            if (p.def.Tiered) { quality += (0.55f + 0.15f * p.tier) * p.hp / 100f; built++; if (p.def.use == "door" && !p.def.id.StartsWith("gate")) r.door = true; }
            if (p.def.comfort <= 0) continue;
            bool same = true;   // in the same room: no wall between
            foreach (var w in near) if (Wallish(w) && Mathf.Abs(w.pos.y - at.y) < 0.6f && p.def.type != PartClass.WallProp && Crosses(at, p.pos, w)) { same = false; break; }
            if (!same) continue;
            count.TryGetValue(p.def.id, out int n); count[p.def.id] = n + 1;
            if (n < 4) furniture += p.def.comfort / (1f + n);
            switch (p.def.tag) { case "light": case "fire": r.light = true; break; case "seat": r.seat = true; break; case "carpet": r.carpet = true; break; case "coffee": r.coffee = true; break; case "bed": r.bed = true; break; case "water": r.water = true; break; }
            if (p.def.station == "hearth") r.coffee = true;
        }
        float shell = (r.roof ? 12f : 0f) + (r.walls ? 12f : 0f) + (r.door ? 6f : 0f);
        float k = built > 0 ? Mathf.Clamp01(quality / built) : 0.4f;
        // without a roof and walls furniture is a camp: it helps a little
        r.score = Mathf.Clamp(Mathf.RoundToInt(shell * (0.6f + 0.6f * k) + furniture * (r.roof && r.walls ? 0.65f + 0.25f * k : 0.2f)), 0, 100);
        return r;
    }
}
