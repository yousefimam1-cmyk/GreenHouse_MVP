using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Delta train, built here piece by piece: a road-switcher diesel (short nose, cab, long hood with grilles and walkways) and coaches
/// with a domed roof, set-in windows (some with their shutters down), doors with steps, bogies and couplings. Palm green, bone and a
/// clay line: a livery of our own, of no real railway. Everything lies inside the box WorldTrain gives each car (2.9 x 3.8 x 14.8 m),
/// only the bellows and buffers reach the next car. The nose looks along +z.
/// </summary>
public static class WorldTrainModel
{
    private static readonly Quaternion Q = Quaternion.identity;
    private static Material Green => WorldPlaces.Paint(0.10f, 0.25f, 0.17f, 0.42f);
    private static Material Bone => WorldPlaces.Paint(0.78f, 0.72f, 0.58f, 0.36f);
    private static Material Clay => WorldPlaces.Paint(0.66f, 0.27f, 0.12f, 0.38f);
    private static Material Dust => WorldPlaces.Paint(0.34f, 0.30f, 0.24f, 0.1f);
    private static Material Roof => WorldPlaces.Paint(0.52f, 0.51f, 0.47f, 0.25f);
    private static Material Black => WorldPlaces.Paint(0.05f, 0.05f, 0.055f, 0.2f);
    private static Material Shutter => WorldPlaces.Paint(0.45f, 0.47f, 0.44f, 0.3f);
    private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
    private static readonly float[] Sides = { -1f, 1f };

    /// <summary>A box by its middle, bottom and size: both sides of the car when side is given.</summary>
    private static void B(WorldMesh m, float x, float y, float z, float w, float h, float d, Material c) => m.Box(V(x, y, z), V(w, h, d), Q, c);

    /// <summary>A shape drawn across the car (right foot, over the top, left foot), pulled from z0 to z1 and closed at both ends.</summary>
    private static void Pull(WorldMesh m, IList<Vector2> p, float z0, float z1, Material c)
    {
        for (int i = 0; i + 1 < p.Count; i++) m.AddQuad(c, V(p[i].x, p[i].y, z0), V(p[i + 1].x, p[i + 1].y, z0), V(p[i + 1].x, p[i + 1].y, z1), V(p[i].x, p[i].y, z1));
        for (int i = 1; i + 1 < p.Count; i++) { m.AddTri(c, V(p[0].x, p[0].y, z1), V(p[i].x, p[i].y, z1), V(p[i + 1].x, p[i + 1].y, z1)); m.AddTri(c, V(p[0].x, p[0].y, z0), V(p[i + 1].x, p[i + 1].y, z0), V(p[i].x, p[i].y, z0)); }
    }

    /// <summary>A flat arch of half width w from height y, rising by rise.</summary>
    private static List<Vector2> Arch(float w, float y, float rise, int n, float lip = 0f)
    {
        var p = new List<Vector2>(); if (lip > 0f) p.Add(new Vector2(w, y - lip));
        for (int i = 0; i <= n; i++) { float a = Mathf.PI * i / n; p.Add(new Vector2(Mathf.Sign(Mathf.Cos(a)) * Mathf.Pow(Mathf.Abs(Mathf.Cos(a)), 0.72f) * w, y + Mathf.Sin(a) * rise)); }
        if (lip > 0f) p.Add(new Vector2(-w, y - lip)); return p;
    }

    private static void Wheel(WorldMesh m, float side, float z)
    {
        var turn = Quaternion.Euler(0f, 0f, side > 0f ? -90f : 90f);
        m.Cylinder(V(side * 0.67f, 0.46f, z), 0.50f, 0.035f, 16, turn, WorldPlaces.SteelDark); m.Cylinder(V(side * 0.70f, 0.46f, z), 0.46f, 0.12f, 16, turn, WorldPlaces.Steel);
        m.Cylinder(V(side * 0.67f, 0.46f, z), 0.50f, 0.01f, 16, Quaternion.Euler(0f, 0f, side > 0f ? 90f : -90f), WorldPlaces.SteelDark);   // its back, seen under the car
        m.Cylinder(V(side * 0.815f, 0.46f, z), 0.34f, 0.012f, 16, turn, WorldPlaces.SteelDark); m.Cylinder(V(side * 0.82f, 0.46f, z), 0.12f, 0.06f, 8, turn, WorldPlaces.Steel);
    }

    /// <summary>A bogie: side frames with springs and axle boxes, the wheels, the brake gear between them.</summary>
    private static void Bogie(WorldMesh m, float z, float[] axles)
    {
        float reach = axles[axles.Length - 1];
        foreach (float s in Sides)
        {
            B(m, s * 0.98f, 0.62f, z, 0.12f, 0.2f, reach * 2f + 0.9f, Black);
            foreach (float a in axles)
            {
                Wheel(m, s, z + a); B(m, s * 1.02f, 0.32f, z + a, 0.16f, 0.32f, 0.28f, WorldPlaces.SteelDark);
                m.Cylinder(V(s * 1.10f, 0.47f, z + a), 0.085f, 0.03f, 8, Quaternion.Euler(0f, 0f, s > 0f ? -90f : 90f), WorldPlaces.Steel);
            }
            for (int i = 0; i + 1 < axles.Length; i++)
            {
                float c = z + (axles[i] + axles[i + 1]) * 0.5f;
                foreach (float o in Sides) m.Cylinder(V(s * 1.0f, 0.38f, c + o * 0.15f), 0.075f, 0.25f, 8, Q, WorldPlaces.Steel);
                B(m, s * 1.0f, 0.3f, c, 0.2f, 0.07f, 0.56f, Black);
            }
        }
        foreach (float a in axles) m.Cylinder(V(-0.7f, 0.46f, z + a), 0.08f, 1.4f, 8, Quaternion.Euler(0f, 0f, -90f), WorldPlaces.SteelDark);
        B(m, 0f, 0.55f, z, 1.9f, 0.18f, 0.5f, Black);
    }

    /// <summary>Buffers, hook and brake hose on an end beam; dir = the way it looks.</summary>
    private static void Coupling(WorldMesh m, float z, float dir)
    {
        var out_ = Quaternion.Euler(dir * 90f, 0f, 0f);
        foreach (float s in Sides) { m.Cylinder(V(s * 0.86f, 0.92f, z), 0.09f, 0.26f, 8, out_, Black); m.Cylinder(V(s * 0.86f, 0.92f, z + dir * 0.26f), 0.2f, 0.04f, 12, out_, WorldPlaces.Steel); }
        B(m, 0f, 0.84f, z + dir * 0.14f, 0.12f, 0.16f, 0.3f, WorldPlaces.SteelDark); m.Box(V(0.3f, 0.42f, z + dir * 0.05f), V(0.05f, 0.45f, 0.05f), Quaternion.Euler(0f, 0f, 12f), Black);
    }

    private static void Rail(WorldMesh m, Vector3 a, Vector3 b, float r = 0.02f) { Vector3 d = b - a; m.Cylinder(a, r, d.magnitude, 6, Quaternion.FromToRotation(Vector3.up, d.normalized), Bone); }

    // ------------------------------------------------------------------ coach

    /// <summary>One coach. n = its place in the train (other shutters are down), last = red lamps at its back end.</summary>
    public static void Coach(WorldMesh m, int n, bool last)
    {
        const float half = 7.15f, w = 1.36f, low = 1.02f, sill = 1.98f, head = 2.82f, eave = 3.12f; var rnd = new System.Random(77 + n * 13);
        B(m, 0f, 0.8f, 0f, 2.5f, 0.24f, half * 2f - 0.1f, Dust);
        Bogie(m, -4.9f, new[] { -1.15f, 1.15f }); Bogie(m, 4.9f, new[] { -1.15f, 1.15f }); Coupling(m, half, 1f); Coupling(m, -half, -1f);
        // under the floor: battery boxes, air tank, dynamo
        foreach (float s in Sides) B(m, s * 0.92f, 0.34f, s * 0.9f, 0.55f, 0.46f, 1.5f, Black); m.Cylinder(V(0.6f, 0.58f, -2.4f), 0.2f, 1.5f, 10, Quaternion.Euler(90f, 0f, 0f), WorldPlaces.SteelDark);
        // the dark inside, and the skin around the windows
        B(m, 0f, 1.03f, 0f, w * 2f - 0.16f, eave - 1.05f, half * 2f - 0.16f, WorldPlaces.Glass);
        const float door = 5.95f, doorW = 0.86f, first = -4.62f, step = 1.32f; const int windows = 8;
        foreach (float s in Sides)
        {
            float x = s * (w - 0.04f), body = (door - doorW * 0.5f) * 2f, end = half - door - doorW * 0.5f, ez = door + doorW * 0.5f + end * 0.5f;
            B(m, x, low, 0f, 0.08f, sill - low, body, Green); B(m, x, head, 0f, 0.08f, eave - head, half * 2f, Bone);
            B(m, s * (w + 0.005f), sill - 0.17f, 0f, 0.03f, 0.13f, body - 0.02f, Clay); B(m, s * (w + 0.002f), low - 0.03f, 0f, 0.05f, 0.14f, body - 0.04f, Dust);
            foreach (float e in Sides) { B(m, x, low, e * ez, 0.08f, sill - low, end, Green); B(m, x, sill, e * ez, 0.08f, head - sill, end, Bone); }
            for (int i = 0; i <= windows; i++)
            {   // the posts between the windows
                float a = i == 0 ? -(door - doorW * 0.5f) : first + (i - 1) * step + 0.5f, b = i == windows ? door - doorW * 0.5f : first + i * step - 0.5f; B(m, x, sill, (a + b) * 0.5f, 0.08f, head - sill, b - a, Bone);
            }
            for (int i = 0; i < windows; i++)
            {
                float z = first + i * step; B(m, s * (w + 0.012f), sill - 0.005f, z, 0.05f, 0.05f, 1.06f, WorldPlaces.Steel); B(m, s * (w - 0.05f), sill, z, 0.03f, head - sill, 0.035f, WorldPlaces.Steel);
                int k = rnd.Next(6); if (k > 2) continue; float down = k == 0 ? 0.80f : k == 1 ? 0.46f : 0.24f;   // a shutter, pulled down against the sun
                B(m, s * (w - 0.045f), head - down, z, 0.04f, down, 0.98f, Shutter); for (float y = 0.08f; y < down - 0.02f; y += 0.115f) B(m, s * (w - 0.022f), head - y, z, 0.02f, 0.03f, 0.96f, WorldPlaces.SteelDark);
            }
            foreach (float e in Sides)
            {   // doors, set in, with a window, rails and two steps
                float z = e * door; B(m, s * (w - 0.09f), low, z, 0.05f, head - low, doorW, Green); B(m, s * (w - 0.055f), sill - 0.02f, z, 0.03f, 0.62f, 0.5f, WorldPlaces.Glass); B(m, s * (w - 0.05f), 1.86f, z + 0.3f * e, 0.05f, 0.05f, 0.14f, WorldPlaces.Steel);
                foreach (float o in Sides) Rail(m, V(s * (w + 0.045f), 1.25f, z + o * (doorW * 0.5f + 0.06f)), V(s * (w + 0.045f), 2.25f, z + o * (doorW * 0.5f + 0.06f)));
                B(m, s * (w - 0.1f), 0.72f, z, 0.3f, 0.05f, doorW, WorldPlaces.SteelDark); B(m, s * (w - 0.02f), 0.42f, z, 0.26f, 0.05f, doorW, WorldPlaces.SteelDark); foreach (float o in Sides) B(m, s * (w - 0.1f), 0.44f, z + o * (doorW * 0.5f - 0.02f), 0.05f, 0.5f, 0.04f, WorldPlaces.SteelDark);
            }
            B(m, s * (w + 0.02f), eave - 0.01f, 0f, 0.07f, 0.05f, half * 2f + 0.02f, Roof);   // gutter
        }
        // ends with the bellows to the next coach
        foreach (float e in Sides)
        {
            B(m, 0f, low, e * (half - 0.03f), w * 2f - 0.17f, eave - low, 0.07f, Green);
            for (int i = 0; i < 4; i++) B(m, 0f, 1.04f, e * (half + 0.06f + i * 0.125f), i % 2 == 0 ? 1.12f : 0.98f, i % 2 == 0 ? 2.02f : 1.92f, 0.07f, Black);
            if (e < 0f && last) foreach (float s in Sides) { m.Cylinder(V(s * 1.05f, 2.55f, -half), 0.1f, 0.06f, 10, Quaternion.Euler(-90f, 0f, 0f), WorldPlaces.SteelDark); m.Cylinder(V(s * 1.05f, 2.55f, -half - 0.06f), 0.075f, 0.02f, 10, Quaternion.Euler(-90f, 0f, 0f), WorldPlaces.Glow(0.85f, 0.05f, 0.03f)); }
        }
        Pull(m, Arch(w + 0.02f, eave + 0.02f, 0.5f, 12), -half - 0.03f, half + 0.03f, Roof);
        for (int i = 0; i < 6; i++) { float z = -5.4f + i * 2.16f; m.Cylinder(V(0f, eave + 0.48f, z), 0.17f, 0.1f, 10, Q, WorldPlaces.SteelDark); m.Cylinder(V(0f, eave + 0.58f, z), 0.25f, 0.05f, 10, Q, Roof); }
        for (int i = 1; i < 8; i++) Pull(m, Arch(w + 0.035f, eave + 0.03f, 0.507f, 12), -half + i * (half * 0.25f) - 0.02f, -half + i * (half * 0.25f) + 0.02f, WorldPlaces.SteelDark);
    }

    // ------------------------------------------------------------------ engine

    public static void Engine(WorldMesh m)
    {
        const float deck = 1.14f, half = 7.2f; var glass = WorldPlaces.Glass;
        B(m, 0f, 0.84f, 0f, 2.72f, 0.3f, half * 2f, Green); foreach (float s in Sides) B(m, s * 1.37f, 0.9f, 0f, 0.03f, 0.1f, half * 2f - 0.3f, Clay);
        Bogie(m, -4.5f, new[] { -1.55f, 0f, 1.55f }); Bogie(m, 4.5f, new[] { -1.55f, 0f, 1.55f }); Coupling(m, half, 1f); Coupling(m, -half, -1f);
        // fuel tank and air tanks between the bogies
        Pull(m, new[] { new Vector2(0.75f, 0.28f), new Vector2(1.22f, 0.45f), new Vector2(1.22f, 0.85f), new Vector2(-1.22f, 0.85f), new Vector2(-1.22f, 0.45f), new Vector2(-0.75f, 0.28f) }, -1.7f, 1.7f, Black);
        foreach (float s in Sides) m.Cylinder(V(s * 1.27f, 0.72f, -1.2f), 0.1f, 2.4f, 8, Quaternion.Euler(90f, 0f, 0f), WorldPlaces.SteelDark);
        // plough in front
        foreach (float s in Sides) { Vector3 a = V(0f, 0.22f, half + 0.42f), b = V(s * 1.25f, 0.22f, half + 0.05f), c = V(s * 1.25f, 0.82f, half + 0.02f), d = V(0f, 0.82f, half + 0.1f); if (s > 0f) { m.AddQuad(Clay, b, c, d, a); m.AddQuad(Clay, a, d, c, b); } else { m.AddQuad(Clay, a, d, c, b); m.AddQuad(Clay, b, c, d, a); } }
        // long hood: rounded shoulders, grilles, doors, the roof with fan and exhaust
        const float hw = 0.98f, top = 3.02f; float back = -6.75f, cabBack = 2.75f, cabFront = 5.15f;
        var hood = new[] { new Vector2(hw, deck), new Vector2(hw, top - 0.2f), new Vector2(hw - 0.2f, top), new Vector2(-hw + 0.2f, top), new Vector2(-hw, top - 0.2f), new Vector2(-hw, deck) };
        Pull(m, hood, back, cabBack + 0.05f, Green);
        foreach (float s in Sides)
        {
            B(m, s * (hw + 0.008f), 2.1f, (back + cabBack) * 0.5f, 0.03f, 0.16f, cabBack - back - 0.1f, Bone);
            foreach (float z in new[] { -5.7f, -4.1f }) { B(m, s * (hw + 0.01f), 2.32f, z, 0.05f, 0.42f, 1.3f, WorldPlaces.SteelDark); for (int i = 0; i < 9; i++) B(m, s * (hw + 0.03f), 2.34f, z - 0.56f + i * 0.14f, 0.04f, 0.38f, 0.03f, WorldPlaces.Steel); }
            for (int i = 0; i < 8; i++) { float z = -6.2f + i * 1.12f; B(m, s * (hw + 0.006f), 1.22f, z, 0.025f, 0.82f, 0.98f, Green); B(m, s * (hw + 0.022f), 1.6f, z + 0.38f, 0.03f, 0.14f, 0.04f, WorldPlaces.Steel); if (i > 4) for (int k = 0; k < 4; k++) B(m, s * (hw + 0.02f), 1.72f + k * 0.07f, z, 0.03f, 0.03f, 0.6f, Black); }
        }
        foreach (float z in new[] { -5.75f, -4.35f }) { m.Cylinder(V(0f, top, z), 0.6f, 0.12f, 18, Q, WorldPlaces.SteelDark); m.Cylinder(V(0f, top + 0.12f, z), 0.5f, 0.015f, 18, Q, Black); for (int i = 0; i < 6; i++) m.Box(V(0f, top + 0.13f, z), V(0.05f, 0.03f, 1.06f), Quaternion.Euler(0f, i * 30f, 0f), WorldPlaces.Steel); }
        B(m, 0f, top, -1.6f, 0.4f, 0.3f, 0.9f, WorldPlaces.SteelDark); B(m, 0f, top + 0.3f, -1.6f, 0.26f, 0.12f, 0.74f, Black); B(m, 0f, top, 0.8f, 1.1f, 0.14f, 1.5f, Green);
        // cab: posts and set-in windows all round, a roof that stands over
        const float cw = 1.36f, cTop = 3.36f, cs = 2.32f; float cm = (cabBack + cabFront) * 0.5f, cl = cabFront - cabBack;
        B(m, 0f, deck, cm, cw * 2f - 0.14f, cTop - deck - 0.02f, cl - 0.14f, glass); B(m, 0f, deck, cm, cw * 2f, cs - deck, cl, Green); B(m, 0f, cTop - 0.14f, cm, cw * 2f, 0.14f, cl, Bone);
        foreach (float s in Sides)
        {
            foreach (float z in new[] { cabBack + 0.09f, cm, cabFront - 0.09f }) B(m, s * (cw - 0.05f), cs, z, 0.1f, cTop - 0.14f - cs, 0.18f, Bone);
            B(m, s * (cw + 0.008f), cs - 0.2f, cm, 0.03f, 0.14f, cl - 0.02f, Clay); B(m, s * (cw + 0.02f), cs - 0.01f, cm, 0.06f, 0.05f, cl - 0.3f, WorldPlaces.Steel);
            foreach (float z in new[] { cabFront - 0.05f, cabBack + 0.05f }) B(m, s * 0.62f, cs, z, 0.1f, cTop - 0.14f - cs, 0.1f, Bone);
            B(m, s * (cw + 0.09f - 0.1f), 2.5f, cabFront + 0.1f, 0.05f, 0.34f, 0.16f, Black);   // mirror
        }
        B(m, 0f, cs, cabFront - 0.05f, 0.1f, cTop - 0.14f - cs, 0.1f, Bone); Pull(m, Arch(cw + 0.04f, cTop, 0.2f, 8, 0.03f), cabBack - 0.14f, cabFront + 0.22f, Roof);
        foreach (float s in Sides) m.Cylinder(V(s * 0.16f, cTop + 0.27f, cabFront - 0.75f), 0.055f, 0.5f, 8, Quaternion.Euler(90f, 0f, 0f), WorldPlaces.Steel);   // horns
        // short nose with the lamps and a bone chevron
        float nose = 6.72f; Pull(m, new[] { new Vector2(0.86f, deck), new Vector2(0.86f, 2.02f), new Vector2(0.66f, 2.22f), new Vector2(-0.66f, 2.22f), new Vector2(-0.86f, 2.02f), new Vector2(-0.86f, deck) }, cabFront - 0.05f, nose, Green);
        foreach (float s in Sides)
        {
            m.Box(V(s * 0.38f, 1.42f, nose + 0.012f), V(0.84f, 0.13f, 0.03f), Quaternion.Euler(0f, 0f, s * 24f), Bone);
            m.Cylinder(V(s * 0.3f, 1.98f, nose), 0.15f, 0.07f, 12, Quaternion.Euler(90f, 0f, 0f), WorldPlaces.SteelDark); m.Cylinder(V(s * 0.3f, 1.98f, nose + 0.07f), 0.12f, 0.02f, 12, Quaternion.Euler(90f, 0f, 0f), WorldPlaces.Glow(1f, 0.92f, 0.7f));
            m.Cylinder(V(s * 1.12f, 1.0f, half), 0.08f, 0.05f, 10, Quaternion.Euler(90f, 0f, 0f), WorldPlaces.Glow(0.85f, 0.05f, 0.03f));
            // walkway rails, steps at the corners
            float rx = s * 1.3f; foreach (var z in new[] { back + 0.1f, -4.7f, -2.6f, -0.5f, 1.6f, cabFront + 0.6f, nose + 0.2f }) Rail(m, V(rx, deck, z), V(rx, 2.02f, z)); Rail(m, V(rx, 2.02f, back + 0.1f), V(rx, 2.02f, cabBack - 0.1f)); Rail(m, V(rx, 1.6f, back + 0.1f), V(rx, 1.6f, cabBack - 0.1f)); Rail(m, V(rx, 2.02f, cabFront + 0.02f), V(rx, 2.02f, nose + 0.2f)); Rail(m, V(rx, 2.02f, nose + 0.2f), V(s * 0.5f, 2.02f, nose + 0.36f)); Rail(m, V(s * 0.5f, deck, nose + 0.36f), V(s * 0.5f, 2.02f, nose + 0.36f));
            foreach (float e in Sides) for (int i = 0; i < 2; i++) B(m, s * 1.2f, 0.3f + i * 0.3f, e * (half - 0.22f), 0.32f, 0.05f, 0.4f, WorldPlaces.SteelDark);
        }
    }
}
