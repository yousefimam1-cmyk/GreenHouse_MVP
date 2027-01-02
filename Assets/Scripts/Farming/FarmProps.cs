using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Finds open, flat ground near the farm (not on a field, a road, a building or a place) and builds the props that story
/// rewards and farm projects leave behind. Everything is made of the project's own look materials (LookLibrary).
/// </summary>
public static class FarmProps
{
    private static readonly List<Vector4> taken = new List<Vector4>();   // spots handed out this session (xyz + radius)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Reset() => taken.Clear();

    public static void Take(Vector3 p, float r) => taken.Add(new Vector4(p.x, p.y, p.z, r));

    public static bool Free(Vector3 p, float r)
    {
        var yard = FarmYard.Instance;   // nobody else builds in the farm's own yard or before its gate
        if (yard != null && ((yard.transform.position - p).sqrMagnitude < (FarmYard.Radius + r) * (FarmYard.Radius + r) || (yard.View - p).sqrMagnitude < (4f + r) * (4f + r))) return false;
        foreach (var t in taken) if (Flat(p - new Vector3(t.x, 0f, t.z)) < r + t.w) return false;
        var ff = FarmFields.Instance;
        if (ff != null)
        {
            if (ff.FieldAt(p, r + 2f) != null) return false;
            if (ff.Ready && Flat(p - ff.GridCenter) < 42f + r) return false;   // land the land office still sells
        }
        var gm = GameManager.Instance;
        if (gm != null) foreach (var g in gm.Greenhouses) if (g != null && Flat(p - g.transform.position) < 16f + r) return false;
        if (AnimalPen.Instance != null && Flat(p - AnimalPen.Instance.transform.position) < 14f + r) return false;
        if (DeliveryZone.Market != null && Flat(p - DeliveryZone.Market.transform.position) < 14f + r) return false;
        var w = OpenWorld.Instance;
        if (w != null && w.IsBuilt)
        {
            if (!w.HasGroundAt(p) || w.RoadNear(p, r + 3f)) return false;
            foreach (var poi in w.Layout.Pois) if (poi.kind != PoiKind.Farm && Flat(p - poi.pos) < poi.radius + r) return false;
        }
        float lo = float.MaxValue, hi = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI * 0.25f, y = Build.GroundY(p + new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r));
            lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y);
        }
        if (hi - lo > 0.6f + r * 0.08f) return false;
        foreach (var c in Physics.OverlapSphere(Build.OnGround(p, r + 0.4f), r)) if (!(c is TerrainCollider) && !c.isTrigger) return false;
        return true;
    }

    private static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

    /// <summary>The nearest free spot in a ring around a point (deterministic). The centre when nothing is free.</summary>
    public static Vector3 Spot(Vector3 centre, float min, float max, float r, float startAngle = 0f)
    {
        for (float d = min; d <= max; d += Mathf.Max(3f, r * 0.6f))
            for (int i = 0; i < 16; i++)
            {
                float a = (startAngle + i * 22.5f) * Mathf.Deg2Rad;
                var p = centre + new Vector3(Mathf.Sin(a) * d, 0f, Mathf.Cos(a) * d);
                if (Free(p, r)) return Build.OnGround(p);
            }
        return Build.OnGround(centre);
    }

    /// <summary>A spot that is found once and then stays where it is for this farm (saved).</summary>
    public static Vector3 Remembered(string key, Vector3 centre, float min, float max, float r, float startAngle = 0f)
    {
        string k = "mazraa.spot." + key; Vector3 p;
        if (SaveData.HasKey(k + ".x")) p = Build.OnGround(new Vector3(SaveData.GetFloat(k + ".x"), 0f, SaveData.GetFloat(k + ".z")));
        else { p = Spot(centre, min, max, r, startAngle); SaveData.SetFloat(k + ".x", p.x); SaveData.SetFloat(k + ".z", p.z); }
        Take(p, r);
        return p;
    }

    public static void Forget(string key) { SaveData.DeleteKey("mazraa.spot." + key + ".x"); SaveData.DeleteKey("mazraa.spot." + key + ".z"); }

    // ------------------------------------------------------------------ building blocks

    private static Material M(LookMat m, float r = 1f, float g = 1f, float b = 1f) => LookLibrary.Tinted(m, new Color(r, g, b));
    private static bool Delta => Regions.CurrentId == "nile_delta";
    private static Material Wall => Delta ? M(LookMat.Plaster, 0.95f, 0.88f, 0.72f) : M(LookMat.MudBrick, 1.04f, 1f, 0.95f);
    private static Material Trim => M(LookMat.Plaster, 0.98f, 0.94f, 0.86f);
    private static Material Wood => M(LookMat.Wood, 0.9f, 0.75f, 0.6f);
    private static Material White => Build.Mat(new Color(0.95f, 0.95f, 0.93f), 0.3f);
    private static Material Glow => Build.Mat(new Color(1f, 0.82f, 0.5f), 0.2f, 0f, new Color(1.6f, 1.05f, 0.45f));
    private static Material Paint => Build.Mat(Delta ? new Color(0.16f, 0.42f, 0.55f) : new Color(0.22f, 0.4f, 0.36f), 0.35f);

    private static void Box(Transform t, float x, float y, float z, float sx, float sy, float sz, Material m) => Build.Part(PrimitiveType.Cube, t, new Vector3(x, y, z), new Vector3(sx, sy, sz), m);
    private static void Tilted(Transform t, float x, float y, float z, float sx, float sy, float sz, Material m, float rx, float rz) => Build.Part(PrimitiveType.Cube, t, new Vector3(x, y, z), new Vector3(sx, sy, sz), m, "Panel", new Vector3(rx, 0f, rz));
    private static void Drum(Transform t, float x, float y, float z, float d, float h, Material m) => Build.Part(PrimitiveType.Cylinder, t, new Vector3(x, y, z), new Vector3(d, h * 0.5f, d), m);
    private static void Pole(Transform t, float x, float z, float h, float w, Material m) => Drum(t, x, h * 0.5f, z, w, h, m);
    private static void Ball(Transform t, float x, float y, float z, float d, Material m) => Build.Part(PrimitiveType.Sphere, t, new Vector3(x, y, z), Vector3.one * d, m);

    private static void Lantern(Transform t, float x, float z, float h = 2.2f) { Pole(t, x, z, h, 0.07f, Wood); Box(t, x, h + 0.12f, z, 0.24f, 0.3f, 0.24f, Glow); Box(t, x, h + 0.31f, z, 0.3f, 0.06f, 0.3f, Paint); }

    private static void Lights(Transform t, Vector3 a, Vector3 b, int n)
    {
        for (int i = 0; i <= n; i++) { float k = i / (float)n; var p = Vector3.Lerp(a, b, k); p.y -= Mathf.Sin(k * Mathf.PI) * 0.5f; Ball(t, p.x, p.y, p.z, 0.12f, Glow); }
    }

    private static void Bed(Transform t, float x, float z, float w, float d, Color flower, int plants)
    {
        Box(t, x, 0.3f, z, w, 0.6f, d, Wood); Box(t, x, 0.61f, z, w - 0.15f, 0.04f, d - 0.15f, M(LookMat.Soil));
        var leaf = Build.Mat(new Color(0.24f, 0.42f, 0.2f), 0.2f); var petal = Build.Mat(flower, 0.3f);
        for (int i = 0; i < plants; i++)
        {
            float pz = z - d * 0.5f + d * (i + 0.5f) / plants;
            Ball(t, x, 0.85f, pz, 0.5f, leaf); Ball(t, x + 0.14f, 1.06f, pz + 0.08f, 0.17f, petal); Ball(t, x - 0.16f, 1f, pz - 0.1f, 0.15f, petal);
        }
    }

    private static void House(Transform t, float x, float z, float w, float h, float d)
    {
        Box(t, x, h * 0.5f, z, w, h, d, Wall); Box(t, x, h + 0.1f, z, w + 0.2f, 0.22f, d + 0.2f, Trim);
        Box(t, x, 1.05f, z + d * 0.5f + 0.03f, 1.1f, 2.1f, 0.08f, Paint);
        for (int i = -1; i <= 1; i += 2) { Box(t, x + i * w * 0.3f, h * 0.55f, z + d * 0.5f + 0.03f, 0.8f, 1f, 0.06f, Glow); Box(t, x + i * w * 0.3f, h * 0.55f, z + d * 0.5f + 0.07f, 0.08f, 1f, 0.05f, Wood); }
        for (float px = -w * 0.5f + 0.4f; px <= w * 0.5f - 0.3f; px += 0.9f) Box(t, x + px, h + 0.38f, z + d * 0.5f, 0.42f, 0.4f, 0.24f, Trim);
    }

    private static void FlowerBay(Transform t, float x)
    {
        var frame = M(LookMat.Metal); var net = Build.Mat(new Color(0.85f, 0.88f, 0.82f), 0.2f);
        for (int k = 0; k <= 4; k++)
        {
            float z = -5f + k * 2.5f;
            Pole(t, x - 3f, z, 2.6f, 0.1f, frame); Pole(t, x + 3f, z, 2.6f, 0.1f, frame);
            Tilted(t, x - 1.5f, 3.15f, z, 3.3f, 0.08f, 0.08f, frame, 0f, 20f); Tilted(t, x + 1.5f, 3.15f, z, 3.3f, 0.08f, 0.08f, frame, 0f, -20f);
        }
        for (int k = 0; k < 7; k++) { float z = -4.7f + k * 1.56f; Tilted(t, x - 1.5f, 3.22f, z, 3.3f, 0.03f, 0.5f, net, 0f, 20f); Tilted(t, x + 1.5f, 3.22f, z, 3.3f, 0.03f, 0.5f, net, 0f, -20f); }
        var c = Delta ? new Color(0.98f, 0.97f, 0.9f) : new Color(0.93f, 0.35f, 0.52f);
        Bed(t, x - 1.7f, 0f, 1.1f, 9f, c, 9); Bed(t, x + 1.7f, 0f, 1.1f, 9f, c, 9);
    }

    /// <summary>Build a prop by its id under a root (front faces +Z). False when the id is unknown.</summary>
    public static bool Make(string id, Transform t)
    {
        switch (id)
        {
            // ---- the farmhouse grows (each stage is added to the ones before)
            case "house0":   // the first room: a roof, a door and a lamp
                Box(t, 5.2f, 1.4f, -1.2f, 3.4f, 2.8f, 3.4f, Wall); Box(t, 5.2f, 2.9f, -1.2f, 3.7f, 0.2f, 3.7f, M(LookMat.PalmBark)); Box(t, 5.2f, 1f, 0.53f, 1f, 2f, 0.08f, Paint);
                Lantern(t, 3.6f, 1.2f);
                return true;
            case "house1":   // guest majlis under a woven roof
                for (int i = -1; i <= 1; i += 2) for (int k = -1; k <= 1; k += 2) Pole(t, i * 3f, k * 2f, 2.6f, 0.16f, Wood);
                Box(t, 0f, 2.68f, 0f, 6.8f, 0.1f, 4.8f, M(LookMat.Hessian, 1.1f, 0.95f, 0.8f)); Box(t, 0f, 0.05f, 0f, 6f, 0.1f, 4f, M(LookMat.Wool, 0.72f, 0.2f, 0.16f));
                Box(t, 0f, 0.28f, -1.7f, 5.6f, 0.36f, 0.6f, M(LookMat.Wool, 0.85f, 0.32f, 0.2f)); Box(t, -2.6f, 0.28f, 0f, 0.6f, 0.36f, 3f, M(LookMat.Wool, 0.85f, 0.32f, 0.2f));
                Box(t, 0f, 0.25f, 0f, 1.1f, 0.3f, 0.7f, Wood); Drum(t, 0f, 0.55f, 0f, 0.2f, 0.32f, Build.Mat(new Color(0.8f, 0.62f, 0.25f), 0.7f, 0.8f));
                Lantern(t, 3.7f, 2.6f); Lantern(t, -3.7f, 2.6f);
                return true;
            case "house2":   // the new wing
                House(t, 0f, -8f, 9f, 3.6f, 6f); Box(t, 0f, 0.08f, -4.2f, 9.4f, 0.16f, 1.6f, Trim);
                for (int i = -1; i <= 1; i += 2) Bed(t, i * 3.6f, -3.8f, 1f, 1f, new Color(0.85f, 0.25f, 0.4f), 1);
                return true;
            case "house3":   // upper floor with a wooden screen and a stair
                Box(t, -1.2f, 5.3f, -8.4f, 6f, 3f, 4.8f, Wall); Box(t, -1.2f, 6.9f, -8.4f, 6.2f, 0.22f, 5f, Trim); Box(t, -1.2f, 5.3f, -5.8f, 2.4f, 1.9f, 0.5f, Wood);
                for (int i = 0; i < 6; i++) Box(t, -2.2f + i * 0.4f, 5.3f, -5.52f, 0.07f, 1.7f, 0.05f, Glow);
                for (int i = 0; i < 12; i++) Box(t, 5.1f, 0.15f + i * 0.3f, -5.4f - i * 0.38f, 1.2f, 0.3f, 0.4f, Trim);
                Lights(t, new Vector3(-4.3f, 7.4f, -6f), new Vector3(1.9f, 7.4f, -6f), 12);
                return true;
            case "house4":   // wind tower, fountain court and garden walls
                Box(t, 3.4f, 5.2f, -10f, 2.2f, 10.4f, 2.2f, Wall); Box(t, 3.4f, 10.5f, -10f, 2.5f, 0.25f, 2.5f, Trim);
                for (int i = -1; i <= 1; i++) { Box(t, 3.4f + i * 0.62f, 8.9f, -8.87f, 0.3f, 2.2f, 0.06f, Paint); Box(t, 2.27f, 8.9f, -10f + i * 0.62f, 0.06f, 2.2f, 0.3f, Paint); }
                Drum(t, 6.6f, 0.3f, 0f, 2.6f, 0.6f, Trim); Drum(t, 6.6f, 0.56f, 0f, 2.2f, 0.1f, Build.Mat(new Color(0.2f, 0.5f, 0.55f), 0.9f)); Pole(t, 6.6f, 0f, 1.3f, 0.3f, Trim);
                Box(t, -3.6f, 0.6f, 4.6f, 4f, 1.2f, 0.3f, Wall); Box(t, 5f, 0.6f, 4.6f, 7.4f, 1.2f, 0.3f, Wall); Box(t, 8.7f, 0.6f, 0f, 0.3f, 1.2f, 9f, Wall); Box(t, -5.6f, 0.6f, 0f, 0.3f, 1.2f, 9f, Wall);
                Lights(t, new Vector3(-3.7f, 2.6f, 2.6f), new Vector3(8.6f, 2.6f, 2.6f), 18);
                return true;

            // ---- packing shed
            case "shed1":
                for (int i = -1; i <= 1; i += 2) for (int k = -1; k <= 1; k += 2) Pole(t, i * 4f, k * 2.6f, 3.4f, 0.2f, M(LookMat.Metal));
                Tilted(t, 0f, 3.55f, 0f, 9f, 0.1f, 6.4f, M(LookMat.Corrugated), 4f, 0f); Box(t, 0f, 0.06f, 0f, 9f, 0.12f, 6f, M(LookMat.Concrete));
                for (int i = 0; i < 3; i++)
                {
                    float x = -2.8f + i * 2.6f; Box(t, x, 0.22f, -1f, 1.6f, 0.16f, 1.2f, Wood);
                    for (int k = 0; k < 4 - i; k++) Box(t, x + (k % 2) * 0.7f - 0.35f, 0.5f + (k / 2) * 0.42f, -1f, 0.62f, 0.4f, 0.9f, Build.Mat(k % 2 == 0 ? new Color(0.8f, 0.25f, 0.18f) : new Color(0.35f, 0.55f, 0.25f), 0.3f));
                }
                return true;
            case "shed2":   // cold room for the co-op lorry
                Box(t, 0f, 1.5f, -5.2f, 7f, 3f, 3.6f, White); Box(t, 0f, 1.3f, -3.35f, 2f, 2.4f, 0.1f, M(LookMat.Metal)); Box(t, 2.6f, 3.3f, -5.2f, 1.2f, 0.6f, 1f, M(LookMat.Metal, 0.8f, 0.8f, 0.8f));
                return true;
            case "flower1": FlowerBay(t, 0f); return true;
            case "flower2": FlowerBay(t, 6.6f); return true;
            case "flower3": FlowerBay(t, -6.6f); return true;

            // ---- village projects
            case "v_well":
                Drum(t, 0f, 0.45f, 0f, 2.4f, 0.9f, Wall); Drum(t, 0f, 0.88f, 0f, 1.9f, 0.08f, Build.Mat(new Color(0.12f, 0.3f, 0.34f), 0.9f));
                Pole(t, -1.35f, 0f, 2.7f, 0.18f, Wood); Pole(t, 1.35f, 0f, 2.7f, 0.18f, Wood); Box(t, 0f, 2.7f, 0f, 3f, 0.18f, 0.2f, Wood); Box(t, 0f, 2.05f, 0f, 0.3f, 0.35f, 0.3f, Wood); Box(t, 0f, 0.35f, 2.2f, 3f, 0.5f, 0.8f, Wall);
                return true;
            case "v_lights":
                for (int i = -2; i <= 2; i++) { Pole(t, i * 4f, 0f, 4.4f, 0.12f, M(LookMat.Metal)); Box(t, i * 4f, 4.4f, 0.4f, 0.3f, 0.1f, 0.9f, Glow); Tilted(t, i * 4f, 4.75f, -0.2f, 0.9f, 0.05f, 0.6f, Build.Mat(new Color(0.08f, 0.12f, 0.28f), 0.8f), 25f, 0f); }
                return true;
            case "v_garden":
                for (int i = 0; i < 4; i++) Bed(t, -4.5f + i * 3f, 1.5f, 1.4f, 5f, i % 2 == 0 ? new Color(0.9f, 0.6f, 0.15f) : new Color(0.75f, 0.2f, 0.2f), 5);
                House(t, 0f, -5f, 8f, 3.2f, 4f); return true;
            case "v_pitch":
                Box(t, 0f, 0.04f, 0f, 18f, 0.06f, 11f, M(LookMat.Grass)); Box(t, 0f, 0.08f, 0f, 0.14f, 0.02f, 11f, White); Box(t, 0f, 0.08f, 5.4f, 18f, 0.02f, 0.14f, White); Box(t, 0f, 0.08f, -5.4f, 18f, 0.02f, 0.14f, White);
                for (int i = -1; i <= 1; i += 2) { Pole(t, i * 8.8f, -1.6f, 2.1f, 0.12f, White); Pole(t, i * 8.8f, 1.6f, 2.1f, 0.12f, White); Box(t, i * 8.8f, 2.1f, 0f, 0.12f, 0.12f, 3.3f, White); }
                Ball(t, 1.2f, 0.22f, 0.8f, 0.3f, White); return true;
            case "v_clinic":
                House(t, 0f, 0f, 11f, 3.8f, 7f); Box(t, 0f, 3.2f, 3.6f, 3f, 0.8f, 0.1f, White); Box(t, 0f, 3.2f, 3.68f, 1.4f, 0.5f, 0.06f, Build.Mat(new Color(0.2f, 0.6f, 0.4f), 0.3f)); Lantern(t, 4.5f, 5f); Lantern(t, -4.5f, 5f); return true;

            // ---- what the stories need and leave behind
            case "bench": Box(t, 0f, 0.45f, 0f, 1.8f, 0.08f, 0.45f, Wood); Box(t, -0.7f, 0.22f, 0f, 0.1f, 0.44f, 0.4f, Wood); Box(t, 0.7f, 0.22f, 0f, 0.1f, 0.44f, 0.4f, Wood); Box(t, 0f, 0.8f, -0.2f, 1.8f, 0.4f, 0.06f, Wood); return true;
            case "lantern": Lantern(t, 0f, 0f); Lantern(t, 1.8f, 0f); return true;
            case "flag": Pole(t, 0f, 0f, 5f, 0.1f, Wood); Box(t, 0.75f, 4.5f, 0f, 1.4f, 0.8f, 0.03f, Build.Mat(new Color(0.95f, 0.5f, 0.15f), 0.2f)); return true;
            case "scarecrow": Pole(t, 0f, 0f, 1.9f, 0.09f, Wood); Box(t, 0f, 1.35f, 0f, 1.5f, 0.1f, 0.1f, Wood); Box(t, 0f, 1.15f, 0f, 0.6f, 0.8f, 0.28f, M(LookMat.Linen, 0.9f, 0.85f, 0.7f)); Ball(t, 0f, 1.85f, 0f, 0.36f, M(LookMat.Hessian)); Box(t, 0f, 2.03f, 0f, 0.6f, 0.05f, 0.6f, M(LookMat.Hessian, 0.8f, 0.6f, 0.4f)); return true;
            case "boat": Box(t, 0f, 0.35f, 0f, 1.3f, 0.5f, 3.6f, Paint); Box(t, 0f, 0.62f, 0f, 1f, 0.06f, 3.2f, Wood); Pole(t, 0f, 0.4f, 3.2f, 0.09f, Wood); Box(t, 0f, 2.2f, -0.35f, 0.04f, 1.7f, 1.4f, M(LookMat.Linen)); return true;
            case "swing": Pole(t, -1.4f, 0f, 2.6f, 0.13f, Wood); Pole(t, 1.4f, 0f, 2.6f, 0.13f, Wood); Box(t, 0f, 2.6f, 0f, 3f, 0.13f, 0.13f, Wood); Box(t, 0f, 0.6f, 0f, 0.9f, 0.06f, 0.35f, Wood); Box(t, -0.4f, 1.6f, 0f, 0.03f, 2f, 0.03f, Wood); Box(t, 0.4f, 1.6f, 0f, 0.03f, 2f, 0.03f, Wood); return true;
            case "oven": Ball(t, 0f, 0.6f, 0f, 1.7f, M(LookMat.MudBrick)); Box(t, 0f, 0.55f, 0.8f, 0.6f, 0.5f, 0.2f, Glow); Box(t, 1.3f, 0.45f, 0f, 0.8f, 0.9f, 1f, M(LookMat.MudBrick)); return true;
            case "coop": if (MazraaModels.Spawn("Props/Coop", t) != null) return true; Box(t, 0f, 0.95f, 0f, 1.8f, 1f, 1.2f, Wood); Tilted(t, 0f, 1.6f, 0f, 2.1f, 0.08f, 1.6f, M(LookMat.Corrugated), 12f, 0f); Pole(t, -0.8f, 0f, 0.5f, 0.1f, Wood); Pole(t, 0.8f, 0f, 0.5f, 0.1f, Wood); return true;
            case "sign": Pole(t, 0f, 0f, 1.6f, 0.1f, Wood); Box(t, 0f, 1.6f, 0f, 1.6f, 0.7f, 0.08f, Wood); return true;
            case "crates": { var k = MazraaModels.Spawn("Props/Crates", t); if (k != null) { k.transform.localPosition = new Vector3(0.5f, 0f, 0f); return true; } } Box(t, 0f, 0.3f, 0f, 0.9f, 0.6f, 0.6f, Wood); Box(t, 1f, 0.3f, 0.1f, 0.9f, 0.6f, 0.6f, Wood); Box(t, 0.5f, 0.9f, 0f, 0.9f, 0.6f, 0.6f, Wood); return true;
            case "tent": Tilted(t, -0.98f, 1f, 0f, 2.8f, 0.06f, 3.4f, M(LookMat.Wool, 0.25f, 0.2f, 0.18f), 0f, 45f); Tilted(t, 0.98f, 1f, 0f, 2.8f, 0.06f, 3.4f, M(LookMat.Wool, 0.25f, 0.2f, 0.18f), 0f, -45f); Box(t, 0f, 0.04f, 0f, 2.6f, 0.06f, 3.2f, M(LookMat.Wool, 0.7f, 0.2f, 0.15f)); return true;
            case "fire": if (MazraaModels.Spawn("Props/FirePit", t) != null) { Ball(t, 0f, 0.15f, 0f, 0.35f, Glow); return true; } for (int i = 0; i < 6; i++) { float a = i * 1.047f; Ball(t, Mathf.Sin(a) * 0.6f, 0.1f, Mathf.Cos(a) * 0.6f, 0.28f, M(LookMat.Rock)); } Ball(t, 0f, 0.25f, 0f, 0.5f, Glow); return true;
            case "pipe": Build.Part(PrimitiveType.Cylinder, t, new Vector3(0f, 0.35f, 0f), new Vector3(0.35f, 1.6f, 0.35f), M(LookMat.Metal), "Pipe", new Vector3(0f, 0f, 90f)); Pole(t, 0f, 0f, 0.9f, 0.1f, M(LookMat.Metal)); Drum(t, 0f, 0.92f, 0f, 0.5f, 0.06f, Build.Mat(new Color(0.75f, 0.2f, 0.12f), 0.4f)); return true;
            case "car":
                Box(t, 0f, 0.7f, 0f, 1.8f, 0.7f, 4.2f, Build.Mat(new Color(0.88f, 0.86f, 0.8f), 0.6f)); Box(t, 0f, 1.3f, -0.3f, 1.6f, 0.6f, 1.9f, Build.Mat(new Color(0.2f, 0.25f, 0.28f), 0.8f));
                for (int i = -1; i <= 1; i += 2) for (int k = -1; k <= 1; k += 2) Build.Part(PrimitiveType.Cylinder, t, new Vector3(i * 0.85f, 0.35f, k * 1.3f), new Vector3(0.7f, 0.12f, 0.7f), Build.Mat(new Color(0.08f, 0.08f, 0.08f), 0.2f), "Wheel", new Vector3(0f, 0f, 90f));
                return true;
            case "board": Pole(t, -0.9f, 0f, 1.8f, 0.09f, Wood); Pole(t, 0.9f, 0f, 1.8f, 0.09f, Wood); Box(t, 0f, 1.4f, 0f, 2f, 1f, 0.07f, Wood); Box(t, 0f, 1.4f, 0.05f, 1.7f, 0.75f, 0.02f, M(LookMat.Linen)); return true;
            case "chest": Box(t, 0f, 0.3f, 0f, 1f, 0.55f, 0.6f, Wood); Box(t, 0f, 0.62f, 0f, 1.04f, 0.12f, 0.64f, Paint); return true;
            case "tracks": for (int i = 0; i < 6; i++) Build.Part(PrimitiveType.Sphere, t, new Vector3(i % 2 == 0 ? 0.14f : -0.14f, 0.02f, -0.9f + i * 0.36f), new Vector3(0.17f, 0.04f, 0.24f), M(LookMat.Soil, 0.5f, 0.42f, 0.36f)); return true;
            case "cloth": Tilted(t, 0f, 0.12f, 0f, 0.9f, 0.1f, 0.6f, M(LookMat.Wool, 0.75f, 0.25f, 0.2f), 8f, 4f); Tilted(t, 0.25f, 0.2f, 0.1f, 0.6f, 0.08f, 0.5f, M(LookMat.Linen, 0.6f, 0.75f, 0.85f), -6f, 10f); return true;
            case "egg": Build.Part(PrimitiveType.Sphere, t, new Vector3(0f, 0.16f, 0f), new Vector3(0.24f, 0.32f, 0.24f), Build.Mat(new Color(0.95f, 0.45f, 0.35f), 0.5f)); Ball(t, -0.2f, 0.06f, 0.1f, 0.3f, M(LookMat.GrassDry)); return true;
            case "rocks": Ball(t, 0f, 0.25f, 0f, 0.8f, M(LookMat.Rock)); Ball(t, 0.6f, 0.18f, 0.2f, 0.55f, M(LookMat.Rock, 1.1f, 1.05f, 0.95f)); Ball(t, -0.4f, 0.15f, 0.4f, 0.45f, M(LookMat.Rock, 0.9f, 0.85f, 0.8f)); return true;
            case "tray": Box(t, 0f, 0.7f, 0f, 0.7f, 0.7f, 0.5f, Wood); Drum(t, 0f, 1.08f, 0f, 0.62f, 0.04f, Build.Mat(new Color(0.8f, 0.62f, 0.25f), 0.7f, 0.8f)); Drum(t, -0.1f, 1.24f, 0f, 0.16f, 0.28f, Build.Mat(new Color(0.8f, 0.62f, 0.25f), 0.7f, 0.8f)); for (int i = 0; i < 4; i++) Drum(t, 0.12f + (i % 2) * 0.11f, 1.13f, -0.1f + (i / 2) * 0.16f, 0.07f, 0.07f, White); return true;
            case "mat": Box(t, 0f, 0.03f, 0f, 3.2f, 0.05f, 3.2f, WorldPlaces.Carpet); Drum(t, 0f, 0.1f, 0f, 1.3f, 0.08f, Build.Mat(new Color(0.75f, 0.76f, 0.78f), 0.7f, 0.7f)); Build.Part(PrimitiveType.Sphere, t, new Vector3(0f, 0.18f, 0f), new Vector3(1f, 0.3f, 1f), Build.Mat(new Color(0.93f, 0.78f, 0.45f), 0.2f)); for (int i = 0; i < 6; i++) { float a = i * 1.047f; Drum(t, Mathf.Sin(a) * 1.1f, 0.09f, Mathf.Cos(a) * 1.1f, 0.3f, 0.05f, M(LookMat.Hessian, 1.1f, 0.95f, 0.75f)); } return true;
            case "ring":
                for (int i = 0; i < 16; i++) { float a = i * 0.3927f; if (i == 0) continue; Pole(t, Mathf.Sin(a) * 4.8f, Mathf.Cos(a) * 4.8f, 1.3f, 0.09f, M(LookMat.Metal)); var b = Build.Part(PrimitiveType.Cube, t, new Vector3(Mathf.Sin(a + 0.196f) * 4.75f, 1.1f, Mathf.Cos(a + 0.196f) * 4.75f), new Vector3(1.9f, 0.06f, 0.06f), M(LookMat.Metal), "Rail", new Vector3(0f, (a + 0.196f) * Mathf.Rad2Deg, 0f)); }
                Drum(t, 0f, 0.03f, 0f, 9f, 0.05f, M(LookMat.Sand)); Box(t, 0f, 0.5f, -3.6f, 1.6f, 1f, 1f, Wood); Lights(t, new Vector3(-5f, 3f, 0f), new Vector3(5f, 3f, 0f), 14); return true;
            case "sack": if (MazraaModels.Spawn("Props/Sack", t) != null) return true; Ball(t, 0f, 0.35f, 0f, 0.75f, M(LookMat.Hessian)); Ball(t, 0f, 0.75f, 0f, 0.25f, M(LookMat.Hessian)); return true;
            case "fence": for (int i = -1; i <= 1; i++) Pole(t, i * 1.3f, 0f, 1.2f, 0.12f, Wood); Tilted(t, 0f, 0.95f, 0f, 2.7f, 0.1f, 0.06f, Wood, 0f, 5f); Tilted(t, -0.5f, 0.5f, 0f, 1.7f, 0.1f, 0.06f, Wood, 0f, -16f); return true;
            case "hole": Drum(t, 0f, 0.03f, 0f, 1.1f, 0.06f, M(LookMat.Soil, 0.5f, 0.38f, 0.28f)); Drum(t, 0f, 0.05f, 0f, 0.55f, 0.06f, M(LookMat.Soil, 0.3f, 0.22f, 0.16f)); Pole(t, 0.62f, 0f, 0.9f, 0.05f, Wood); return true;
            case "jars": if (MazraaModels.Has(MazraaModels.Zir)) { for (int i = 0; i < 3; i++) { var j = MazraaModels.Spawn(MazraaModels.Zir, t); j.transform.localPosition = new Vector3((i - 1) * 0.74f, 0f, 0f); MazraaModels.TintZir(j, i, 0f); } return true; } for (int i = 0; i < 3; i++) { float a = i * 2.1f; Ball(t, Mathf.Sin(a) * 0.45f, 0.36f, Mathf.Cos(a) * 0.45f, 0.62f, M(LookMat.Plaster, 0.72f, 0.45f, 0.32f)); Drum(t, Mathf.Sin(a) * 0.45f, 0.72f, Mathf.Cos(a) * 0.45f, 0.26f, 0.2f, M(LookMat.Plaster, 0.72f, 0.45f, 0.32f)); } return true;
            case "sapling": { var leaf = Build.Mat(new Color(0.27f, 0.42f, 0.16f), 0.2f); Drum(t, 0f, 0.2f, 0f, 0.2f, 0.4f, M(LookMat.Bark)); for (int i = 0; i < 9; i++) { float a = i * 40f, up = i % 3 == 0 ? 30f : i % 3 == 1 ? 52f : 68f; var q = Quaternion.Euler(-up, a, 0f); Vector3 c = new Vector3(0f, 0.38f, 0f) + q * Vector3.forward * 0.42f; Build.Part(PrimitiveType.Cube, t, c, new Vector3(0.09f, 0.02f, 0.85f), leaf, "Frond", new Vector3(-up, a, 0f)); } Drum(t, 0f, 0.03f, 0f, 1.1f, 0.06f, M(LookMat.Soil, 0.4f, 0.3f, 0.2f)); return true; }
            case "palm": DesertProps.DatePalm(t, t.position, new System.Random(7)); return true;
            case "site":   // a project being built
                for (int i = -1; i <= 1; i += 2) for (int k = -1; k <= 1; k += 2) Pole(t, i * 2.6f, k * 2f, 3f, 0.1f, Wood);
                Box(t, 0f, 1.5f, 2f, 5.4f, 0.1f, 0.5f, Wood); Box(t, 0f, 2.9f, 2f, 5.4f, 0.1f, 0.5f, Wood); Box(t, 0f, 0.4f, -0.5f, 1.8f, 0.8f, 1.2f, M(LookMat.MudBrick)); return true;
        }
        return false;
    }

    /// <summary>Walls, posts and tables stop you; carpets, roofs and lamps do not.</summary>
    public static void Solid(GameObject root)
    {
        foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
        {
            var s = f.transform.localScale;
            if (f.GetComponent<Collider>() != null || f.transform.localPosition.y - s.y > 1.2f) continue;
            if (f.name == "Cube" && s.y >= 0.5f) f.gameObject.AddComponent<BoxCollider>();
        }
    }

    /// <summary>A new object with the prop on it, standing on the ground.</summary>
    public static GameObject Create(string id, Vector3 pos, float yaw, Transform parent)
    {
        var go = new GameObject("Farm prop " + id);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(Build.OnGround(pos), Quaternion.Euler(0f, yaw, 0f));
        if (!Make(id, go.transform)) { UnityEngine.Object.Destroy(go); Debug.LogWarning("[FarmProps] Unknown prop " + id); return null; }
        Solid(go);
        return go;
    }
}
