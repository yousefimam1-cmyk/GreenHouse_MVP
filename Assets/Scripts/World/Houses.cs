using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The finished houses (Tools/blender/build_houses8.py, Resources/Models/Mazraa/House): which one stands on a plot, where its
/// door is and what is solid on it. All are in real metres with the origin in the middle of the walls, face +Z.
/// Without the models (headless tests, stripped builds) Place says false and the caller builds its shape from boxes.
/// </summary>
public static class Houses
{
    public class Kind
    {
        public string id; public bool delta; public int floors; public float w, d, h, door;
        /// <summary>Solid things in front of the walls: x0, z0, x1, z1, height.</summary>
        public float[] more;
    }

    public static readonly Kind[] All =
    {
        new Kind { id = "House/NM1", floors = 1, w = 9.8f, d = 8.4f, h = 4.5f, more = new[] { 1.6f, 4.1f, 3.9f, 4.7f, 0.45f, -2.3f, 4.2f, -1.05f, 4.95f, 1.2f } },
        new Kind { id = "House/DT1", delta = true, floors = 2, w = 8.4f, d = 7.8f, h = 7.1f, door = -0.24f, more = new[] { 1.05f, 3.9f, 3f, 4.3f, 0.45f, 0.2f, 3.9f, 0.9f, 4.65f, 0.9f } },
    };

    public static Kind Find(string id) { foreach (var k in All) if (k.id == id) return k; return null; }

    private static readonly List<Kind> fit = new List<Kind>();
    /// <summary>A house of the region for a plot of w x d metres: the same plot always gets the same one, neighbours get different ones.</summary>
    public static Kind Pick(bool delta, float w, float d, int floors, int style)
    {
        fit.Clear(); float best = float.MaxValue;
        foreach (var k in All)
        {
            if (k.delta != delta || !PlaceModel.Has("m:" + k.id)) continue;
            float off = (Mathf.Min(k.floors, 2) != Mathf.Min(floors, 2) ? 6f : 0f) + Mathf.Max(0f, k.w - w - 0.9f) * 4f + Mathf.Max(0f, k.d - d - 0.9f) * 4f + Mathf.Max(0f, w - k.w - 2.2f) * 1.5f;
            if (off < best - 0.01f) { best = off; fit.Clear(); }
            if (off <= best + 0.01f) fit.Add(k);
        }
        return fit.Count == 0 ? null : fit[((style % fit.Count) + fit.Count) % fit.Count];
    }

    /// <summary>Scale on a plot: real size, a little less or more where the plot asks for it.</summary>
    public static float Scale(Kind k, float w, float d) => Mathf.Clamp(Mathf.Min(w / k.w, (d + 0.6f) / k.d), 0.86f, 1.12f);

    public static bool Place(WorldPlaces.Ctx c, bool delta, float x, float z, float w, float d, int floors, float yaw, int style)
    {
        var k = Pick(delta, w, d, floors, style); if (k == null) return false;
        float s = Scale(k, w, d); if (!c.Model("m:" + k.id, x, z, yaw, s, 0f, Shade(x, z))) return false;
        WorldPlaces.Solid(c, x, z, k.w * s, k.h * s, k.d * s, yaw);
        Vector3 p = new Vector3(x, 0f, z) + Quaternion.Euler(0f, yaw, 0f) * new Vector3(k.door * k.w * s, 0f, k.d * s * 0.5f), at = new Vector3(p.x, yaw, p.z);
        c.doors.Add(at); c.homes.Add(at); return true;
    }

    // Sun, rain and another batch of plaster: four quiet shades, so two of a kind are never the same colour.
    private static readonly Color[] shades = { new Color(0f, 0f, 0f, 0f), new Color(0.9f, 0.88f, 0.86f, 1f), new Color(1f, 0.94f, 0.86f, 1f), new Color(0.86f, 0.9f, 0.92f, 1f) };
    private static Color Shade(float x, float z) => shades[(int)Mathf.Repeat(Mathf.Floor(x * 0.37f + z * 0.53f), 4f)];

    /// <summary>The bench, the jars...: boxes on the model itself (the walls are the caller's).</summary>
    public static void Extras(Transform root, Kind k)
    {
        if (k.more == null) return; var f = k.more;
        for (int i = 0; i + 4 < f.Length; i += 5) Box(root, new Vector3((f[i] + f[i + 2]) * 0.5f, f[i + 4] * 0.5f, (f[i + 1] + f[i + 3]) * 0.5f), new Vector3(f[i + 2] - f[i], f[i + 4], f[i + 3] - f[i + 1]));
    }
    private static void Box(Transform t, Vector3 at, Vector3 size) { var g = new GameObject("Collider") { layer = DesertProps.PropLayer }; g.transform.SetParent(t, false); g.transform.localPosition = at; g.AddComponent<BoxCollider>().size = size; }
}
