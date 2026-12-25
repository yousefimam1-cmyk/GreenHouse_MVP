using System.Collections.Generic;
using UnityEngine;

/// <summary>A box collider of a place, in the place's local frame (one GameObject per place carries all of them).</summary>
public struct WorldCollider
{
    public Vector3 center, size;
    /// <summary>Turn of the box about its centre (degrees, in the place's frame); 0 = aligned with the place.</summary>
    public float yaw;
    public WorldCollider(Vector3 center, Vector3 size, float yaw = 0f) { this.center = center; this.size = size; this.yaw = yaw; }
}

/// <summary>
/// The town's mesh and the stakes of the land for sale, written into a WorldMesh (merged per material). Every other place
/// is made by WorldPlaces.
/// </summary>
public static class WorldBuildings
{
    public static readonly Color Mud = new Color(0.78f, 0.62f, 0.44f), MudDark = new Color(0.64f, 0.49f, 0.34f), Plaster = new Color(0.9f, 0.87f, 0.8f);
    public static readonly Color Brick = new Color(0.6f, 0.34f, 0.25f), DeltaPlaster = new Color(0.85f, 0.79f, 0.66f), Concrete = new Color(0.68f, 0.67f, 0.64f);
    public static readonly Color Door = new Color(0.22f, 0.38f, 0.34f), Dark = new Color(0.16f, 0.16f, 0.17f), Steel = new Color(0.62f, 0.63f, 0.65f);
    public static readonly Color Asphalt = new Color(0.2f, 0.2f, 0.21f), Glass = new Color(0.3f, 0.45f, 0.55f);
    private static readonly Color[] Awnings = { new Color(0.85f, 0.3f, 0.2f), new Color(0.95f, 0.75f, 0.25f), new Color(0.25f, 0.5f, 0.75f), new Color(0.9f, 0.9f, 0.85f), new Color(0.3f, 0.6f, 0.35f) };

    private class Ctx
    {
        public WorldMesh m; public List<WorldCollider> cols; public Vector3 o; public Quaternion rot; public bool delta; public System.Random rnd;
        public Vector3 W(float x, float z, float y = 0f) => o + rot * new Vector3(x, y, z);
        public Quaternion R(float yaw) => rot * Quaternion.Euler(0f, yaw, 0f);
    }

    /// <summary>Build a place. o = pad centre on the (flattened) ground, yaw = facing of its road.</summary>
    public static void Build(WorldMesh m, List<WorldCollider> cols, WorldPoi p, bool delta, int seed)
    {
        var c = new Ctx { m = m, cols = cols, o = p.pos, rot = Quaternion.Euler(0f, p.yaw, 0f), delta = delta, rnd = new System.Random(seed) };
        if (p.kind == PoiKind.Town) WorldTown.BuildMesh(m, cols, delta, seed);
        else if (p.kind == PoiKind.Land) Land(c, p);
        if (p.Sells) SellPad(c, 0f, 0f, 7f, p.color);
    }

    private static void SellPad(Ctx c, float x, float z, float r, Color color)
    {
        Vector3 p = c.W(x, z);
        c.m.Disc(p + Vector3.up * 0.06f, r, 20, Asphalt);
        c.m.Ring(p + Vector3.up * 0.08f, r - 0.35f, r, 24, color * 0.85f);
        Vector3 pole = c.W(x + r + 0.6f, z);
        c.m.Cylinder(pole, 0.15f, 8f, 6, Quaternion.identity, color * 0.8f);
        c.m.Dome(pole + Vector3.up * 8.3f, 0.6f, color, false);
    }

    private static void Land(Ctx c, WorldPoi p)
    {
        var l = p.parcel;
        if (l == null) return;
        var hx = l.HalfExtents;
        var wood = new Color(0.5f, 0.36f, 0.22f);
        // corner stakes and a low fence line along the back
        foreach (var s in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
            c.m.Box(l.center + l.rot * new Vector3(s.x * hx.x, 0f, s.y * hx.y), new Vector3(0.18f, 1.3f, 0.18f), l.rot, wood);
        for (float x = -hx.x; x < hx.x; x += 3f)
            c.m.Box(l.center + l.rot * new Vector3(x + 1.5f, 0.7f, -hx.y), new Vector3(3f, 0.08f, 0.06f), l.rot, wood);
    }
}
