using UnityEngine;

/// <summary>What stands between the places of the map: hamlets on the Delta's roads, camps and boulder fields on the Najd plain.</summary>
public static partial class WorldPlaces
{
    /// <summary>A Delta hamlet on a pad of radius ~32 m: a lane of close-standing houses, a pigeon tower, sycamore, bread oven, carts and straw.</summary>
    public static void Hamlet(Ctx c, int k)
    {
        c.m.Disc(V(0f, 0.05f, 0f), 13f, 24, Yard(true));
        c.m.Box(V(0f, -0.02f, 13f), V(5f, 0.08f, 30f), Quaternion.identity, Yard(true));
        int n = 0;
        foreach (float s in new[] { -1f, 1f })
            for (int i = 0; i < 4; i++)
            {
                float z = 21f - i * 11.5f + c.R * 1.2f, x = s * (9.5f + c.R * 1.6f + (i == 2 ? 4f : 0f)); n++;
                if ((n + k) % 4 == 3) MudHouse(c, x, z, 7f, 7f, 3.2f, -s * 90f, n % 3); else DeltaHouse(c, x, z, 8f, 8f, 1 + (n + k) % 3 / 1, -s * 90f, (n + k) % 4, n % 3 != 0);
            }
        DeltaHouse(c, -5f, -24f, 9f, 8f, 2, 0f, k % 4, true); DeltaHouse(c, 7f, -25f, 8f, 8f, 1 + k % 2, 0f, (k + 1) % 4, false);
        PigeonTower(c, k % 2 == 0 ? 20f : -20f, -20f, 2f, 8.5f); Fig(c, k % 2 == 0 ? -2.5f : 2.5f, -6f, 8.5f, 4.8f);
        Bench(c, 1.5f, -2f, 20f, Wood); Jar(c, -4.6f, 2f, 1.3f); Jar(c, -4.9f, 2.9f, 1.1f); Cart(c, 3.6f, 6f, 200f, Hay); Bales(c, k % 2 == 0 ? -19f : 19f, -14f, 2, 2, 2);
        Lamp(c, V(-3.4f, 4f, 14f), Quaternion.identity, true); Lamp(c, V(3.4f, 4f, -10f), Quaternion.identity, true);
        for (int i = 0; i < 5; i++) c.Model("m:DatePalm/DatePalm_" + (i % 2 == 0 ? "Adult" : "Mid"), (i % 2 == 0 ? -1f : 1f) * (23f + c.R * 4f), 18f - i * 10f, c.R * 360f);
    }

    /// <summary>A herders' camp: one or two black tents, rugs, a hearth with stones, water tank and feed.</summary>
    public static void Camp(Ctx c, int k)
    {
        Tent(c, 0f, 0f, 9f, 4.5f, 2.6f, 0f, k % 2 == 0); if (k % 3 != 0) Tent(c, 11.5f, 3f, 6.5f, 4f, 2.3f, 340f, k % 2 == 1);
        Rocks(c.m, V(1.5f, 0f, 6.5f), 0.8f, 7, c.rnd, Stone, c.ground); Cyl(c, 1.5f, 0.02f, 6.5f, 0.45f, 0.06f, Dark, 10);
        Tank(c, -9f, 4f, 2.4f, 1f, 1.4f, SheetBlue); Trough(c, -8f, 9f, 3.4f, 20f, Concrete); Bales(c, -7f, -4f, 2, 1, 2, 12f); Sacks(c, 6f, -3.4f, 7);
        if (k % 2 == 0) c.Model("v:pickup_double", 9f, 11f, 215f); else c.Model("v:water_tanker", -12f, 13f, 130f);
    }

    /// <summary>A group of weathered boulders with gravel round them.</summary>
    public static void Boulders(Ctx c, int k)
    {
        Rocks(c.m, V(0f, -0.2f, 0f), 3.2f + c.R * 2f, 5 + k % 4, c.rnd, k % 3 == 0 ? Limestone : Stone, c.ground);
        for (int i = 0; i < 3; i++) { float s = 1.6f + c.R * 1.8f, a = c.R * 6.28f, d = i * 1.7f; var p = V(Mathf.Sin(a) * d, 0f, Mathf.Cos(a) * d); p.y = c.ground(p) - s * 0.25f; Taper(c.m, p, s * 1.3f, s, s * 0.85f, 0.45f, Quaternion.Euler(c.R * 14f, c.R * 360f, c.R * 14f), k % 3 == 0 ? Limestone : Stone); if (i == 0) Solid(c, p.x, p.z, s, s, s); }
    }
}
