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
            Barrel(c, x + (i % 2) * 0.64f, z + (i / 2) * 0.66f, i % 3 == 0 ? SheetBlue : i % 3 == 1 ? SheetRust : SteelGreen);
        }
        Solid(c, x + 0.32f, z + (n - 1) / 2 * 0.33f, 1.3f, 0.9f, 0.6f + (n - 1) / 2 * 0.66f);
    }

    public static void Pallets(Ctx c, float x, float z, int n, float yaw)
    {
        for (int i = 0; i < n; i++)
        {
            float turn = yaw + c.R * 6f - 3f; var q = Y(turn); Vector3 o = V(x, i * 0.145f, z);
            if (c.Model("m:Props/Pallet", x, z, turn, 0f, o.y)) continue;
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
        c.m.Disc(V(TreeX, 0.2f, TreeZ), 1.7f, 18, Dye(LookMat.Soil, 0.4f, 0.31f, 0.23f)); Solid(c, TreeX, TreeZ, 2.7f, 0.95f, 2.7f);   // higher than a jump: at its own 0.42 one got hung up on the stones
        Bench(c, TreeX, TreeZ + 2.9f, 0f, Wood); Jar(c, TreeX - 2.4f, TreeZ + 1.7f, 1.2f); Jar(c, TreeX - 2.9f, TreeZ + 1.1f, 1f); Cart(c, TreeX + 3.6f, TreeZ - 3.9f, 74f, Hay);
    }
    public const float TreeX = -10.5f, TreeZ = 23f;

    // ------------------------------------------------------------------ sheds of the service places
    /// <summary>The splash of dust and rain at the foot of a wall, in the wall's own family of colour.</summary>
    private static Material Grime(Material wall) => wall == Sheet || wall == SheetCream || wall == SheetBlue || wall == SheetRust ? Dye(LookMat.Corrugated, 0.47f, 0.41f, 0.34f) : wall == Brick || wall == BrickOld ? Dye(LookMat.MudBrick, 0.36f, 0.24f, 0.18f) : Dye(LookMat.Plaster, 0.62f, 0.55f, 0.45f);

    /// <summary>The store behind an open shed door (z = its back wall, room = how deep): lit back wall, a rack with goods, a pallet, tubes under the roof.</summary>
    private static void Interior(Ctx c, Vector3 o, Quaternion q, float u, float z, float dw, float dh, float room, int k)
    {
        System.Action<float, float, float, float, float, float, Material> B = (x, y, dz, w, h, d, m) => c.m.Box(o + q * V(u + x, y, z + dz), V(w, h, d), q, m);
        var wall = LitWall(0.42f, 0.36f, 0.28f, 0.16f); B(0f, 0f, 0.03f, dw, dh, 0.05f, wall); foreach (float s in new[] { -1f, 1f }) B(s * (dw * 0.5f - 0.02f), 0f, room * 0.5f, 0.05f, dh, room - 0.1f, wall);
        B(0f, 0.01f, room * 0.5f, dw, 0.05f, room, LitWall(0.4f, 0.37f, 0.33f, 0.07f)); B(0f, dh - 0.05f, room * 0.5f, dw, 0.05f, room - 0.1f, LitWall(0.3f, 0.27f, 0.23f, 0.06f));
        foreach (float s in new[] { -0.22f, 0.22f }) B(s * dw, dh - 0.16f, room * 0.55f, 0.1f, 0.06f, Mathf.Min(1.6f, room * 0.6f), Glow(1f, 0.92f, 0.75f));
        float rack = dw * 0.86f, step = Mathf.Min(0.95f, (dh - 0.8f) / 3f); foreach (float s in new[] { -0.5f, 0f, 0.5f }) foreach (float dz in new[] { 0.12f, 0.72f }) B(s * rack, 0.05f, dz, 0.07f, step * 3f + 0.2f, 0.07f, SheetBlue);
        for (int l = 0; l < 3; l++)
        {
            float y = 0.2f + l * step; B(0f, y, 0.42f, rack + 0.1f, 0.06f, 0.7f, WoodPale); int n = Mathf.Max(3, Mathf.RoundToInt(rack / 0.75f));
            for (int b = 0; b < n; b++)
            {
                int m = (k * 5 + l * 3 + b * 7) % 6; if (m == 5) continue; float bh = step * (0.45f + 0.09f * (m % 4)), bx = -rack * 0.5f + rack * (b + 0.5f) / n;
                Goods(c, o + q * V(u + bx, y + 0.06f, z + 0.44f), q, m, rack / n * 0.8f, bh, m == 0 ? LitWall(0.5f, 0.34f, 0.2f, 0.08f) : m == 1 ? Sack : m == 2 ? LitWall(0.2f, 0.33f, 0.45f, 0.08f) : m == 3 ? LitWall(0.56f, 0.45f, 0.3f, 0.08f) : LitWall(0.52f, 0.2f, 0.13f, 0.08f));
            }
        }
        float px = (k % 2 == 0 ? 0.25f : -0.2f) * dw; B(px, 0.05f, room * 0.62f, 1.15f, 0.13f, 0.95f, WoodPale); for (int i = 0; i < 6; i++) B(px + (i % 2 - 0.5f) * 0.52f, 0.18f + i / 2 * 0.24f, room * 0.62f, 0.5f, 0.23f, 0.85f, i % 3 == 0 ? Sack : Dye(LookMat.Hessian, 0.72f, 0.62f, 0.44f));
        foreach (float s in new[] { -1f, 1f }) B(s * (dw * 0.5f + 0.07f), 0f, room + 0.06f, 0.14f, dh + 0.06f, 0.2f, SteelDark); B(0f, dh, room + 0.06f, dw + 0.28f, 0.14f, 0.2f, SteelDark);   // frame
    }

    /// <summary>One shelf place in a lit store: a tied sack, a row of jars or a banded carton.</summary>
    private static void Goods(Ctx c, Vector3 at, Quaternion q, int m, float w, float h, Material mat)
    {
        if (m == 1) { float r = Mathf.Min(w, 0.5f) * 0.5f; c.m.Cone(at, r * 0.9f, h * 0.55f, 10, mat, r); c.m.Cone(at + Vector3.up * h * 0.55f, r, h * 0.3f, 10, mat, r * 0.25f); c.m.Cone(at + Vector3.up * h * 0.85f, r * 0.18f, h * 0.15f, 8, mat, r * 0.4f); return; }
        if (m == 2 || m == 3)
        {
            float r = Mathf.Min(0.12f, w * 0.15f);
            for (int i = -1; i <= 1; i++)
            {
                Vector3 p = at + q * V(i * r * 2.15f, 0, -0.1f); c.m.Cylinder(p, r, h * 0.72f, 10, Quaternion.identity, mat); c.m.Cone(p + Vector3.up * h * 0.72f, r, h * 0.12f, 10, mat, r * 0.55f);
                c.m.Cylinder(p + Vector3.up * h * 0.84f, r * 0.6f, h * 0.09f, 10, Quaternion.identity, SteelDark);
            }
            return;
        }
        c.m.Box(at, V(w, h, 0.5f), q, mat); c.m.Box(at + q * V(0, h * 0.35f, -0.255f), V(w * 0.7f, h * 0.3f, 0.01f), q, Cream);
    }

    /// <summary>What hangs on and leans against a shed that is used: meter box and conduit, a tap with its wet spot, pallets and drums at the ends.</summary>
    private static void WallKit(Ctx c, Vector3 o, Quaternion q, float w, float d, float h)
    {
        float f = d * 0.5f, s = w * 0.5f;
        c.m.Box(o + q * V(s - 1.15f, 1.35f, f + 0.12f), V(0.5f, 0.75f, 0.2f), q, Steel); c.m.Box(o + q * V(s - 1.15f, 2.1f, f + 0.08f), V(0.06f, h - 2.2f, 0.06f), q, SteelDark);
        c.m.Box(o + q * V(-s + 1.1f, 0.7f, f + 0.12f), V(0.07f, 0.45f, 0.1f), q, SteelDark); c.m.Box(o + q * V(-s + 1.1f, 1.05f, f + 0.22f), V(0.06f, 0.06f, 0.22f), q, SteelDark);
        c.m.Box(o + q * V(-s + 1.1f, 0.03f, f + 0.6f), V(0.9f, 0.03f, 0.8f), q, Dye(LookMat.Concrete, 0.3f, 0.29f, 0.27f, 0.7f));
        if (w < 13f) return;
        var side = q * Quaternion.Euler(0f, 90f, 0f); Vector3 a = o + q * V(s + 0.75f, 0f, f - 1.6f);
        for (int i = 0; i < 5; i++) c.m.Box(a + Vector3.up * (i * 0.14f), V(1f, 0.1f, 1.2f), side, i % 2 == 0 ? WoodPale : Wood);
        for (int i = 0; i < 2; i++) { Vector3 p = o + q * V(s + 0.6f, 0f, f - 3.2f - i * 0.7f); Barrel(c, p.x, p.z, i == 0 ? SheetRust : SheetBlue); }
    }
}
