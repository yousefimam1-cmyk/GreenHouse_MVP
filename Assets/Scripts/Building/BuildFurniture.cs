using UnityEngine;

/// <summary>Procedural furniture, lamps, ovens and wells (front = +z, standing on y = 0).</summary>
public static class BuildFurniture
{
    private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

    public static void Make(PartMesh m, string id, int kit)
    {
        var wood = kit == 0 ? BMat.WoodDark : BMat.WoodBlue;
        switch (id)
        {
            case "majlis_seat": Seat(m, 2f, false); break;
            case "majlis_corner": Seat(m, 0.8f, true); break;
            case "carpet":
                m.Box(BMat.ClothRed, -1.3f, 0f, -0.9f, 1.3f, 0.022f, 0.9f, "d");
                m.Detail = true;
                Flat(m, BMat.ClothBlack, 0f, 0f, 1.18f, 0.78f, 0.024f); Flat(m, BMat.ClothCream, 0f, 0f, 1.12f, 0.72f, 0.026f); Flat(m, BMat.ClothRed, 0f, 0f, 1.04f, 0.64f, 0.028f);
                for (int i = -2; i <= 2; i++) { Rhomb(m, i % 2 == 0 ? BMat.ClothCream : BMat.ClothBlack, i * 0.42f, 0f, 0.2f, 0.34f, 0.030f); Rhomb(m, BMat.ClothRed, i * 0.42f, 0f, 0.1f, 0.17f, 0.032f); }
                for (int s = -1; s <= 1; s += 2) for (int i = 0; i < 14; i++) m.Quad(BMat.ClothCream, V(s * 1.3f, 0.012f, -0.86f + i * 0.13f), V(s * 1.3f, 0.012f, -0.82f + i * 0.13f), V(s * 1.38f, 0.006f, -0.82f + i * 0.13f), V(s * 1.38f, 0.006f, -0.86f + i * 0.13f), Vector3.up);
                break;
            case "coffee_table":
                for (int i = 0; i < 4; i++) { float x = i % 2 == 0 ? -0.24f : 0.24f, z = i < 2 ? -0.24f : 0.24f; m.Rod(wood, V(x, 0, z), V(x * 0.8f, 0.3f, z * 0.8f), 0.03f, 6); }
                m.Lathe(BMat.Brass, V(0, 0.3f, 0), Vector3.up, 20, true, 0.36f, 0f, 0.4f, 0.03f, 0.385f, 0.045f, 0.37f, 0.02f);
                m.Detail = true; Dallah(m, V(0.05f, 0.32f, 0.02f), 0.26f);
                for (int i = 0; i < 4; i++) { float a = 2.2f + i * 0.55f; m.Lathe(BMat.White, V(Mathf.Cos(a) * 0.25f, 0.32f, Mathf.Sin(a) * 0.25f), Vector3.up, 8, false, 0.02f, 0f, 0.035f, 0.05f, 0.03f, 0.05f, 0.015f, 0.01f); }
                m.Lathe(BMat.WoodDark, V(0.2f, 0.32f, -0.16f), Vector3.up, 10, true, 0.06f, 0f, 0.09f, 0.03f);   // plate of dates
                for (int i = 0; i < 6; i++) m.Bevel(BMat.PalmTrunk, V(0.2f + Mathf.Cos(i) * 0.04f, 0.345f, -0.16f + Mathf.Sin(i) * 0.04f), V(0.045f, 0.02f, 0.02f), 0.008f);
                break;
            case "bed":
                m.Bevel(wood, V(0, 0.14f, 0), V(1.16f, 0.16f, 2.06f), 0.02f);
                foreach (float x in new[] { -0.52f, 0.52f }) foreach (float z in new[] { -0.97f, 0.97f }) m.Bevel(wood, V(x, 0, z), V(0.1f, z < 0 ? 0.9f : 0.5f, 0.1f), 0.015f);
                m.Bevel(wood, V(0, 0.36f, -0.97f), V(0.98f, 0.42f, 0.05f), 0.015f);
                m.Bevel(BMat.ClothCream, V(0, 0.3f, 0.02f), V(1.06f, 0.18f, 1.9f), 0.05f);
                m.Bevel(BMat.ClothRed, V(0, 0.42f, 0.32f), V(1.12f, 0.08f, 1.3f), 0.035f);
                m.Detail = true;
                m.Bevel(BMat.ClothCream, V(0, 0.475f, -0.68f), V(0.75f, 0.12f, 0.36f), 0.05f);
                for (int i = 0; i < 3; i++) m.Bevel(i % 2 == 0 ? BMat.ClothBlack : BMat.ClothCream, V(0, 0.492f, 0.1f + i * 0.22f), V(1.125f, 0.013f, 0.05f), 0.004f);
                break;
            case "chest":
                m.Bevel(BMat.WoodDark, V(0, 0.06f, 0), V(1.06f, 0.4f, 0.54f), 0.02f);
                m.Bevel(BMat.WoodDark, V(0, 0.47f, 0), V(1.1f, 0.14f, 0.58f), 0.045f);
                foreach (float x in new[] { -0.48f, 0.48f }) foreach (float z in new[] { -0.22f, 0.22f }) m.Bevel(BMat.WoodDark, V(x, 0, z), V(0.1f, 0.07f, 0.1f), 0.01f);
                m.Detail = true;
                for (int i = 0; i < 9; i++) for (int r = 0; r < 3; r++) m.Lathe(BMat.Brass, V(-0.44f + i * 0.11f, 0.14f + r * 0.12f, 0.268f), Vector3.forward, 6, true, 0.016f, 0f, 0.008f, 0.012f);
                m.Bevel(BMat.Brass, V(0, 0.36f, 0.275f), V(0.14f, 0.17f, 0.02f), 0.006f);
                break;
            case "hearth":
                m.Bevel(BMat.White, V(0, 0, -0.06f), V(1.18f, 0.2f, 0.74f), 0.03f);
                m.Bevel(BMat.White, V(0, 0.2f, -0.37f), V(1.18f, 0.38f, 0.12f), 0.03f);
                m.Box(BMat.Soil, -0.42f, 0.19f, -0.26f, 0.42f, 0.212f, 0.2f, "d");
                m.Detail = true;
                for (int i = 0; i < 7; i++) m.Bevel(i % 3 == 0 ? BMat.WoodDark : BMat.Ember, V(Mathf.Sin(i * 2.4f) * 0.22f, 0.205f, -0.03f + Mathf.Cos(i * 2.4f) * 0.12f), V(0.13f, 0.06f, 0.08f), 0.02f);
                Dallah(m, V(-0.3f, 0.21f, 0.08f), 0.3f); Dallah(m, V(0.3f, 0.21f, 0.06f), 0.24f);
                break;
            case "oven":
                m.Lathe(BMat.Clay, Vector3.zero, Vector3.up, 16, false, 0.84f, 0f, 0.82f, 0.35f, 0.78f, 0.7f, 0.62f, 1.05f, 0.36f, 1.3f, 0.16f, 1.36f);
                m.Lathe(BMat.WoodDark, V(0, 1.345f, 0), Vector3.up, 10, true, 0.15f, 0f, 0.15f, 0.005f);
                m.At(V(0, 0.42f, 0.74f), Quaternion.Euler(-9f, 0, 0));
                m.Lathe(BMat.WoodDark, Vector3.zero, Vector3.forward, 14, true, 0.27f, 0f, 0.27f, 0.075f);
                m.Lathe(BMat.Clay, Vector3.zero, Vector3.forward, 14, false, 0.27f, 0.06f, 0.27f, 0.12f, 0.35f, 0.11f, 0.37f, 0f); m.Home();
                m.Bevel(BMat.MudBrick, V(0, 0, 0.72f), V(0.8f, 0.2f, 0.26f), 0.03f);
                m.Detail = true; m.Lathe(BMat.Ember, V(0, 0.36f, 0.83f), Vector3.forward, 8, true, 0.12f, 0f, 0.1f, 0.01f);
                break;
            case "workbench":
                m.Bevel(BMat.Wood, V(0, 0.82f, 0), V(1.8f, 0.09f, 0.75f), 0.015f);
                foreach (float x in new[] { -0.78f, 0.78f }) foreach (float z in new[] { -0.28f, 0.28f }) m.Bevel(BMat.Wood, V(x, 0, z), V(0.11f, 0.82f, 0.11f), 0.012f);
                m.Bevel(BMat.Wood, V(0, 0.22f, 0), V(1.5f, 0.05f, 0.6f), 0.01f);
                m.Detail = true;
                m.Bevel(BMat.Iron, V(0.62f, 0.91f, 0.2f), V(0.16f, 0.14f, 0.26f), 0.02f);
                m.Rod(BMat.WoodDark, V(-0.45f, 0.94f, -0.05f), V(-0.15f, 0.94f, 0.12f), 0.018f, 6); m.Bevel(BMat.Iron, V(-0.13f, 0.905f, 0.13f), V(0.07f, 0.07f, 0.16f), 0.01f);
                for (int i = 0; i < 3; i++) m.Bevel(BMat.Wood, V(-0.3f + i * 0.02f, 0.27f + i * 0.045f, 0.02f * i), V(0.95f, 0.04f, 0.18f), 0.006f);
                break;
            case "loom":
                m.Bevel(BMat.Wood, V(0, 0.12f, -0.4f), V(1.55f, 0.09f, 0.09f), 0.015f); m.Bevel(BMat.Wood, V(0, 0.12f, 0.4f), V(1.55f, 0.09f, 0.09f), 0.015f);
                foreach (float x in new[] { -0.68f, 0.68f }) { m.Rod(BMat.Wood, V(x, 0, -0.4f), V(x, 1.35f, -0.12f), 0.045f, 7); m.Rod(BMat.Wood, V(x, 0, 0.4f), V(x, 0.4f, 0.36f), 0.045f, 7); }
                m.Rod(BMat.Wood, V(-0.76f, 1.3f, -0.13f), V(0.76f, 1.3f, -0.13f), 0.04f, 7);
                m.Quad(BMat.ClothRed, V(-0.5f, 0.215f, 0.4f), V(0.5f, 0.215f, 0.4f), V(0.5f, 0.72f, 0.12f), V(-0.5f, 0.72f, 0.12f), V(0, 1, 0.7f)); m.Quad(BMat.ClothRed, V(-0.5f, 0.21f, 0.4f), V(0.5f, 0.21f, 0.4f), V(0.5f, 0.715f, 0.12f), V(-0.5f, 0.715f, 0.12f), V(0, -1, -0.7f));
                m.Detail = true;
                for (int i = 0; i < 16; i++) { float x = -0.47f + i * 0.0627f; m.Rod(i % 4 == 0 ? BMat.ClothBlack : BMat.ClothCream, V(x, 0.72f, 0.12f), V(x, 1.28f, -0.13f), 0.006f, 3, false); }
                for (int i = 0; i < 3; i++) { float k = 0.25f + i * 0.25f; Vector3 c = Vector3.Lerp(V(0, 0.22f, 0.4f), V(0, 0.725f, 0.12f), k); m.Quad(i == 1 ? BMat.ClothCream : BMat.ClothBlack, c + V(-0.5f, -0.02f, 0.012f), c + V(0.5f, -0.02f, 0.012f), c + V(0.5f, 0.024f, -0.01f), c + V(-0.5f, 0.024f, -0.01f), V(0, 1, 0.7f)); }
                break;
            case "water_jar":
                foreach (float a in new[] { 0f, 120f, 240f }) { var q = Quaternion.Euler(0, a, 0); m.Rod(BMat.Wood, q * V(0, 0, 0.3f), q * V(0, 0.5f, 0.2f), 0.025f, 6); }
                m.Lathe(BMat.Wood, V(0, 0.4f, 0), Vector3.up, 14, false, 0.21f, 0f, 0.24f, 0f, 0.24f, 0.04f, 0.21f, 0.04f);
                m.Lathe(BMat.Clay, V(0, 0.12f, 0), Vector3.up, 16, false, 0.02f, 0f, 0.14f, 0.12f, 0.25f, 0.36f, 0.29f, 0.56f, 0.24f, 0.72f, 0.17f, 0.8f, 0.2f, 0.87f, 0.18f, 0.88f, 0.14f, 0.8f);
                m.Lathe(BMat.Wood, V(0, 0.985f, 0), Vector3.up, 12, true, 0.21f, 0f, 0.21f, 0.025f); m.Lathe(BMat.Wood, V(0, 1.01f, 0), Vector3.up, 6, true, 0.03f, 0f, 0.025f, 0.04f);
                break;
            case "plant_pot":
                m.Lathe(BMat.Clay, Vector3.zero, Vector3.up, 14, false, 0.2f, 0f, 0.29f, 0.36f, 0.33f, 0.37f, 0.33f, 0.43f, 0.28f, 0.43f, 0.27f, 0.36f);
                m.Lathe(BMat.Soil, V(0, 0.38f, 0), Vector3.up, 12, true, 0.27f, 0f, 0.27f, 0.005f);
                m.Lathe(BMat.PalmTrunk, V(0, 0.38f, 0), Vector3.up, 8, false, 0.08f, 0f, 0.06f, 0.24f, 0.03f, 0.32f);
                m.Detail = true;
                for (int i = 0; i < 11; i++) Frond(m, V(0, 0.68f, 0), i * 137.5f, i < 4 ? 62f : 34f, 0.62f);
                break;
            case "mashrabiya":
                for (int s = -1; s <= 1; s += 2) m.Bevel(BMat.WoodDark, V(s * 0.86f, 0, 0), V(0.08f, 2f, 0.1f), 0.015f);
                foreach (float y in new[] { 0.08f, 0.62f, 1.92f }) m.Bevel(BMat.WoodDark, V(0, y, 0), V(1.66f, 0.07f, 0.08f), 0.012f);
                m.Bevel(BMat.WoodDark, V(0, 0.15f, 0), V(1.64f, 0.47f, 0.03f), 0.008f);
                m.Detail = true;
                for (int i = 0; i < 13; i++) m.Lathe(BMat.WoodDark, V(-0.78f + i * 0.13f, 0.69f, 0), Vector3.up, 5, false, 0.012f, 0f, 0.012f, 0.05f, 0.03f, 0.1f, 0.012f, 0.15f, 0.012f, 0.25f, 0.03f, 0.3f, 0.012f, 0.35f, 0.012f, 0.45f, 0.03f, 0.5f, 0.012f, 0.55f, 0.012f, 0.65f, 0.03f, 0.7f, 0.012f, 0.75f, 0.012f, 0.85f, 0.03f, 0.9f, 0.012f, 0.95f, 0.012f, 1.05f, 0.03f, 1.1f, 0.012f, 1.15f, 0.012f, 1.23f);
                for (int i = 0; i < 6; i++) m.Rod(BMat.WoodDark, V(-0.82f, 0.79f + i * 0.2f, 0), V(0.82f, 0.79f + i * 0.2f, 0), 0.012f, 5, false);
                break;
            case "lamp_stand":
                m.Lathe(BMat.Brass, Vector3.zero, Vector3.up, 12, true, 0.2f, 0f, 0.2f, 0.02f, 0.08f, 0.07f, 0.025f, 0.12f, 0.022f, 0.98f, 0.06f, 1.02f, 0.1f, 1.05f);
                Fanous(m, V(0, 1.05f, 0), 0.5f);
                break;
            case "lamp_wall":
                m.Bevel(BMat.Brass, V(0, 0.1f, 0.015f), V(0.09f, 0.2f, 0.03f), 0.01f);
                m.Rod(BMat.Brass, V(0, 0.24f, 0.02f), V(0, 0.32f, 0.17f), 0.012f, 6); m.Rod(BMat.Brass, V(0, 0.32f, 0.17f), V(0, 0.24f, 0.17f), 0.006f, 4);
                Fanous(m, V(0, -0.12f, 0.17f), 0.36f);
                break;
            case "lamp_post":
                m.Bevel(BMat.Stone, V(0, -0.1f, 0), V(0.34f, 0.3f, 0.34f), 0.03f); m.Bevel(BMat.WoodDark, V(0, 0.2f, 0), V(0.12f, 2.6f, 0.12f), 0.015f);
                m.Rod(BMat.WoodDark, V(0, 2.62f, 0), V(0, 2.72f, 0.42f), 0.035f, 6); m.Rod(BMat.WoodDark, V(0, 2.25f, 0), V(0, 2.67f, 0.26f), 0.025f, 6);
                m.Rod(BMat.Iron, V(0, 2.71f, 0.38f), V(0, 2.62f, 0.38f), 0.006f, 4);
                Fanous(m, V(0, 2.2f, 0.38f), 0.42f);
                m.Solid(-0.12f, 0, -0.12f, 0.12f, 2.8f, 0.12f);
                break;
            case "well":
                m.Lathe(BMat.Stone, V(0, -0.3f, 0), Vector3.up, 18, false, 0.8f, 0f, 0.78f, 1.1f, 0.84f, 1.1f, 0.84f, 1.22f, 0.56f, 1.22f, 0.56f, 0.55f);
                m.Lathe(BMat.Water, V(0, 0.3f, 0), Vector3.up, 14, true, 0.56f, 0f, 0.56f, 0.004f);
                for (int s = -1; s <= 1; s += 2) m.Rod(BMat.PalmTrunk, V(s * 0.72f, 0f, 0), V(s * 0.72f, 2.15f, 0), 0.085f, 8);
                m.Rod(BMat.PalmTrunk, V(-0.92f, 2.1f, 0), V(0.92f, 2.1f, 0), 0.075f, 8);
                m.Detail = true;
                m.Lathe(BMat.Wood, V(-0.07f, 1.86f, 0), Vector3.right, 12, true, 0.17f, 0f, 0.13f, 0.03f, 0.13f, 0.11f, 0.17f, 0.14f);
                m.Rod(BMat.Reed, V(0, 1.99f, 0.13f), V(0, 1.25f, 0.13f), 0.012f, 5, false);
                m.Lathe(BMat.Wood, V(0, 0.98f, 0.13f), Vector3.up, 10, false, 0.1f, 0f, 0.14f, 0.24f, 0.12f, 0.24f, 0.09f, 0.03f); m.Lathe(BMat.Water, V(0, 1.16f, 0.13f), Vector3.up, 8, true, 0.12f, 0f, 0.12f, 0.003f);
                m.Solid(-0.75f, 0, -0.75f, 0.75f, 0.92f, 0.75f);
                break;
            default:
                m.Bevel(BMat.Wood, Vector3.zero, V(0.8f, 0.8f, 0.8f), 0.03f);
                break;
        }
    }

    private static void Flat(PartMesh m, BMat mat, float x, float z, float hx, float hz, float y) => m.Quad(mat, V(x - hx, y, z - hz), V(x + hx, y, z - hz), V(x + hx, y, z + hz), V(x - hx, y, z + hz), Vector3.up);
    private static void Rhomb(PartMesh m, BMat mat, float x, float z, float hx, float hz, float y) => m.Quad(mat, V(x - hx, y, z), V(x, y, z + hz), V(x + hx, y, z), V(x, y, z - hz), Vector3.up);

    /// <summary>Low majlis bench: earth plinth, wool mattress with sadu stripes, back and arm cushions.</summary>
    private static void Seat(PartMesh m, float w, bool corner)
    {
        float x = w * 0.5f;
        m.Bevel(BMat.White, V(0, 0, 0), V(w, 0.12f, 0.8f), 0.02f);
        m.Bevel(BMat.ClothRed, V(0, 0.12f, 0.03f), V(w - 0.01f, 0.2f, 0.74f), 0.05f);
        int n = Mathf.Max(1, Mathf.RoundToInt(w / 0.68f));
        for (int i = 0; i < n; i++) { float c = -x + (i + 0.5f) * w / n; m.At(V(c, 0.3f, -0.29f), Quaternion.Euler(-10f, 0, 0)); m.Bevel(BMat.ClothRed, Vector3.zero, V(w / n - 0.02f, 0.42f, 0.16f), 0.06f); m.Home(); }
        if (corner) { m.At(V(-x + 0.1f, 0.3f, 0.06f), Quaternion.Euler(0, 0, 8f)); m.Bevel(BMat.ClothRed, Vector3.zero, V(0.16f, 0.42f, 0.6f), 0.06f); m.Home(); }
        m.Detail = true;
        for (int i = 0; i < n; i++)
        {
            float c = -x + (i + 0.5f) * w / n; m.At(V(c, 0.3f, -0.29f), Quaternion.Euler(-10f, 0, 0));
            m.Box(BMat.ClothBlack, -w / n * 0.4f, 0.17f, 0.078f, w / n * 0.4f, 0.25f, 0.085f, "b"); m.Box(BMat.ClothCream, -w / n * 0.4f, 0.195f, 0.08f, w / n * 0.4f, 0.225f, 0.089f, "b");
            m.Home();
        }
        m.Box(BMat.ClothBlack, -x + 0.02f, 0.175f, 0.398f, x - 0.02f, 0.255f, 0.405f, "b"); m.Box(BMat.ClothCream, -x + 0.02f, 0.2f, 0.4f, x - 0.02f, 0.23f, 0.409f, "b");
        if (!corner) m.Bevel(BMat.ClothBlack, V(x - 0.16f, 0.32f, 0.08f), V(0.24f, 0.2f, 0.42f), 0.06f);   // elbow rest
    }

    /// <summary>Arabic coffee pot, own simple shape.</summary>
    private static void Dallah(PartMesh m, Vector3 at, float h)
    {
        m.Lathe(BMat.Brass, at, Vector3.up, 12, false, h * 0.3f, 0f, h * 0.36f, h * 0.14f, h * 0.2f, h * 0.46f, h * 0.17f, h * 0.56f, h * 0.24f, h * 0.7f, h * 0.22f, h * 0.73f, h * 0.05f, h * 0.9f, h * 0.05f, h * 0.95f, 0f, h);
        m.Rod(BMat.Brass, at + V(h * 0.15f, h * 0.52f, 0), at + V(h * 0.48f, h * 0.7f, 0), h * 0.06f, 6, true, h * 0.02f);
        m.Rod(BMat.Brass, at + V(-h * 0.2f, h * 0.66f, 0), at + V(-h * 0.42f, h * 0.58f, 0), h * 0.03f, 5); m.Rod(BMat.Brass, at + V(-h * 0.42f, h * 0.58f, 0), at + V(-h * 0.34f, h * 0.2f, 0), h * 0.03f, 5);
    }

    /// <summary>Lantern body: base, glowing panes between ribs, dome and ring.</summary>
    private static void Fanous(PartMesh m, Vector3 at, float h)
    {
        m.Lathe(BMat.Brass, at, Vector3.up, 8, true, h * 0.2f, 0f, h * 0.24f, h * 0.05f, h * 0.2f, h * 0.1f);
        m.Lathe(BMat.Glow, at + V(0, h * 0.1f, 0), Vector3.up, 8, false, h * 0.17f, 0f, h * 0.21f, h * 0.22f, h * 0.17f, h * 0.46f);
        m.Lathe(BMat.Brass, at + V(0, h * 0.55f, 0), Vector3.up, 8, false, h * 0.22f, 0f, h * 0.24f, h * 0.03f, h * 0.18f, h * 0.14f, h * 0.06f, h * 0.24f, h * 0.03f, h * 0.32f, 0f, h * 0.38f);
        for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4f; Vector3 d = V(Mathf.Cos(a), 0, Mathf.Sin(a)); m.Rod(BMat.Brass, at + d * h * 0.18f + V(0, h * 0.09f, 0), at + d * h * 0.22f + V(0, h * 0.32f, 0), h * 0.014f, 4, false); m.Rod(BMat.Brass, at + d * h * 0.22f + V(0, h * 0.32f, 0), at + d * h * 0.18f + V(0, h * 0.56f, 0), h * 0.014f, 4, false); }
    }

    private static void Frond(PartMesh m, Vector3 at, float yaw, float up, float len)
    {
        m.At(at, Quaternion.Euler(0, yaw, 0)); Vector3 p = Vector3.zero; float a = up;
        for (int i = 0; i < 4; i++)
        {
            Vector3 q = p + V(0, Mathf.Sin(a * Mathf.Deg2Rad), Mathf.Cos(a * Mathf.Deg2Rad)) * (len / 4f); float w0 = i == 0 ? 0.02f : 0.075f - (i - 1) * 0.012f, w1 = i == 3 ? 0.008f : 0.075f - i * 0.012f;
            for (int s = -1; s <= 1; s += 2)
            {
                m.Quad(BMat.Leaf, p, q, q + V(s * w1, -0.025f, 0), p + V(s * w0, -0.025f, 0), V(s * -0.3f, 1, 0)); m.Quad(BMat.Leaf, p - V(0, 0.003f, 0), q - V(0, 0.003f, 0), q + V(s * w1, -0.028f, 0), p + V(s * w0, -0.028f, 0), V(s * 0.3f, -1, 0));
            }
            p = q; a -= 26f;
        }
        m.Home();
    }
}
