using System;
using UnityEngine;

/// <summary>The numbers behind "while you were away", rare crops and the travelling trader (pure: tested headless).</summary>
public static class ComeBackRules
{
    public const double AwayCap = 8 * 3600, AwayMin = 5 * 60;

    /// <summary>Real seconds away that count (0..8 h). seen = the latest time this farm was played (UTC seconds).
    /// The highest time seen is kept, so a clock set back gives nothing. trusted = now is online time: a later "seen" was a
    /// wrong clock and is forgotten.</summary>
    public static double Away(double seen, double now, bool trusted, out double newSeen)
    {
        newSeen = now;
        if (seen <= 0) return 0;
        double d = now - seen;
        if (d < 0) { if (!trusted) newSeen = seen; return 0; }
        return d < AwayMin ? 0 : Math.Min(d, AwayCap);
    }

    public static readonly string[] Rare = { "golden", "giant", "striped", "moonlit", "storm" };
    public static readonly float[] RareMult = { 2.6f, 2.4f, 2.1f, 2.5f, 2.5f };
    public const float RareBase = 0.03f, RareMax = 0.055f;

    public static float RareChance(float care, bool wet) => Mathf.Min(RareMax, RareBase * (1f + 0.6f * Mathf.Clamp01(care)) * (wet ? 1.25f : 1f));

    /// <summary>-1 = an ordinary crop, else an index into Rare. roll and pick are 0..1.</summary>
    public static int Roll(double roll, double pick, float care, bool wet, bool night, bool stormy)
    {
        if (roll >= RareChance(care, wet)) return -1;
        int n = 3 + (night ? 1 : 0) + (stormy ? 1 : 0), i = Math.Min(n - 1, (int)(pick * n));
        return i < 3 ? i : i == 3 && night ? 3 : 4;
    }

    /// <summary>The trader comes on every second game day.</summary>
    public static bool TraderDay(int day) => day > 1 && day % 2 == 0;
    public const float TraderLeaves = 0.45f;
    public static int Visit(int day) => day / 2;
    /// <summary>Which of n things slot shows on this visit: every thing comes round again.</summary>
    public static int Stock(int visit, int slot, int n) => n <= 0 ? -1 : (visit + slot * 3) % n;
}
