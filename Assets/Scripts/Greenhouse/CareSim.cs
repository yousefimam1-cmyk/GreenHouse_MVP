using System.Globalization;
using UnityEngine;

public enum Care { Water, Air, Light, Bees, Plant }

/// <summary>
/// The stars of a smart greenhouse, without any Unity object: each hands-on care stays good for a while (in game days),
/// an Auto upgrade keeps it good for ever. Water has no timer here, its star is the water kit (GreenhouseWater).
/// Neglect only costs stars; no crop dies of it.
/// </summary>
public class CareSim
{
    public const int Count = 5, AutoPrice = 1200;
    /// <summary>Game days a care lasts: together about 2.6 actions a day.</summary>
    private static readonly float[] Lasts = { 0f, 1.2f, 1.6f, 2f, 1.5f };
    private static readonly float[] Worth = { 1f, 1f, 1.07f, 1.14f, 1.27f, 1.4f };

    private readonly float[] until = new float[Count];
    public int auto;        // bit per care
    public bool byHand;     // somebody cared for this house (the story asks for it)

    public static float Days(Care c) => Lasts[(int)c];
    public bool Auto(Care c) => (auto & (1 << (int)c)) != 0;
    public float Left(Care c, float now) => Auto(c) ? Lasts[(int)c] : Mathf.Clamp(until[(int)c] - now, 0f, Lasts[(int)c]);
    public bool Good(Care c, float now) => Left(c, now) > 0f;
    public void Do(Care c, float now) { if (c != Care.Water) until[(int)c] = now + Lasts[(int)c]; }
    public void Drop(Care c) { until[(int)c] = 0f; auto &= ~(1 << (int)c); }
    public void Clear() { for (int i = 0; i < Count; i++) until[i] = 0f; byHand = false; }
    public void Fill(float now) { for (int i = 1; i < Count; i++) Do((Care)i, now); }

    /// <summary>1..5 stars: one for each good care and one for water, never less than one.</summary>
    public int Stars(float now, bool water)
    {
        int n = water ? 1 : 0;
        for (int i = 1; i < Count; i++) if (Good((Care)i, now)) n++;
        return Mathf.Clamp(n, 1, 5);
    }

    /// <summary>What a picking is worth with so many stars (3 stars stay close to the old tuned house).</summary>
    public static float Multiplier(int stars) => Worth[Mathf.Clamp(stars, 1, 5)];

    public string Write()
    {
        var c = CultureInfo.InvariantCulture; string s = "";
        for (int i = 1; i < Count; i++) s += until[i].ToString("0.###", c) + ",";
        return s + auto + "," + (byHand ? "1" : "0");
    }

    public bool Read(string text)
    {
        var p = (text ?? "").Split(',');
        if (p.Length != Count + 1) return false;
        for (int i = 1; i < Count; i++) until[i] = NetText.PF(p[i - 1]);
        int.TryParse(p[Count - 1], out auto); byHand = p[Count] == "1";
        return true;
    }
}
