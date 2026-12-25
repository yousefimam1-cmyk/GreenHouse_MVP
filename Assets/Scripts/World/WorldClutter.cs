using UnityEngine;

/// <summary>What lies about in a yard where people work: pallets, drums, tyres, bales, wheel marks, a shade tree with a stone seat.</summary>
public static partial class WorldPlaces
{
    /// <summary>A heap of lifted sugar beet: a low mound with the roots showing on its skin.</summary>
    private static void BeetHeap(Ctx c, float x, float z, float r, float h, float top)
    {
        var soil = Dye(LookMat.Soil, 0.45f, 0.35f, 0.26f); var beet = Dye(LookMat.Plaster, 0.74f, 0.64f, 0.5f);
        c.m.Cone(V(x, 0, z), r, h, 20, soil, top); Solid(c, x, z, r * 1.2f, h * 0.85f, r * 1.2f);
        int n = Mathf.RoundToInt(r * 26f);
        for (int i = 0; i < n; i++)
        {
            float t = Mathf.Sqrt(c.R), a = c.R * 6.283f, d = Mathf.Lerp(top * 0.5f, r + 0.5f, t), y = Mathf.Clamp01((r - d) / (r - top)) * h;
            Taper(c.m, V(x + Mathf.Cos(a) * d, y - 0.08f, z + Mathf.Sin(a) * d), 0.34f + c.R * 0.16f, 0.3f, 0.3f, 0.09f, Quaternion.Euler(c.R * 70f - 35f, c.R * 360f, c.R * 70f - 35f), beet);
        }
    }

    public static void Drums(Ctx c, float x, float z, int n)
    {
        for (int i = 0; i < n; i++)
        {
            float px = x + (i % 2) * 0.64f, pz = z + (i / 2) * 0.66f; var m = i % 3 == 0 ? Paint(0.2f, 0.36f, 0.5f) : i % 3 == 1 ? SheetRust : Paint(0.24f, 0.38f, 0.24f);
            Cyl(c, px, 0f, pz, 0.29f, 0.88f, m, 14); foreach (float y in new[] { 0.28f, 0.58f, 0.86f }) c.m.Cylinder(V(px, y, pz), 0.305f, 0.03f, 14, Quaternion.identity, m);
        }
        Solid(c, x + 0.32f, z + (n - 1) / 2 * 0.33f, 1.3f, 0.9f, 0.6f + (n - 1) / 2 * 0.66f);
    }

    public static void Pallets(Ctx c, float x, float z, int n, float yaw)
    {
        for (int i = 0; i < n; i++)
        {
            var q = Y(yaw + c.R * 6f - 3f); Vector3 o = V(x, i * 0.145f, z);
            for (int k = 0; k < 3; k++) c.m.Box(o + q * V((k - 1) * 0.5f, 0f, 0f), V(0.1f, 0.1f, 1f), q, Wood);
            for (int k = 0; k < 6; k++) c.m.Box(o + q * V(0f, 0.1f, (k - 2.5f) * 0.18f), V(1.2f, 0.025f, 0.12f), q, WoodPale);
        }
        Solid(c, x, z, 1.25f, n * 0.145f, 1.05f, yaw);
    }

    /// <summary>The working yard of the home farm, world metres (FarmPlan): things stand along its edges and in its quiet corner, the driving lines stay free.</summary>
    public static void YardClutter(Ctx c)
    {
        // west edge, beside the sheds: straw, pallets, drums
        Bales(c, -21.6f, 45.2f, 2, 1, 2, 4f); Pallets(c, -22.3f, 41f, 6, 8f); Drums(c, -23.2f, 37.6f, 3);
        // east edge, between the bays and the shed: tyres, sacks on a pallet, crates
        Tyres(c, 24.8f, 47.6f, 4); Tyres(c, 23.7f, 48.1f, 2); Pallets(c, 24.4f, 44.6f, 4, 88f); Sacks(c, 24.2f, 42.2f, 10, 90f); Solid(c, 24.2f, 42.2f, 1.4f, 0.8f, 2.1f);
        // the quiet corner: a stone ring with the shade tree (planted by FarmSite), a bench, jars and a cart
        for (int i = 0; i < 14; i++) { float a = i * 360f / 14f; c.m.Box(V(TreeX, -0.05f, TreeZ) + Y(a) * V(0f, 0f, 1.75f), V(0.8f, 0.42f + (i % 3) * 0.04f, 0.38f), Y(a), i % 2 == 0 ? Stone : Limestone); }
        c.m.Disc(V(TreeX, 0.2f, TreeZ), 1.7f, 18, Dye(LookMat.Soil, 0.4f, 0.31f, 0.23f)); Solid(c, TreeX, TreeZ, 2.7f, 0.42f, 2.7f);
        Bench(c, TreeX, TreeZ + 2.9f, 0f, Wood); Jar(c, TreeX - 2.4f, TreeZ + 1.7f, 1.2f); Jar(c, TreeX - 2.9f, TreeZ + 1.1f, 1f); Cart(c, TreeX + 4.2f, TreeZ - 3.6f, 74f, Hay);
    }
    public const float TreeX = -10.5f, TreeZ = 23f;
}
