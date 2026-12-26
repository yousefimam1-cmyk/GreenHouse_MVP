using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The sponsor things that stand in the world. The place builders (WorldPlaces, WorldTown) say WHERE: they call Face, Sack,
/// Cooler, Crate... in their own place's frame while they build, so a sign moves with its building; OpenWorld calls Begin
/// before and Emit after each place. Boards are the two or three roadside billboards of a map: at the verge of the asphalt
/// roads, facing the traffic, on open ground (OpenWorld.FreeSpot), never on a road, in a place or in a field.
/// </summary>
public static class SponsorWorld
{
    /// <summary>A finished billboard: its slot, where it stands, the road point it is read from and the traffic's direction there.</summary>
    public struct Board { public string slot; public Vector3 pos, road, dir; public GameObject go; }
    public static readonly List<Board> Boards = new List<Board>();
    /// <summary>Slots placed since the world was built, with their count (tests, SPONSORS.md).</summary>
    public static readonly Dictionary<string, int> Placed = new Dictionary<string, int>();
    /// <summary>One picture in the world: where it hangs and looks (robot photographs, layout checks). Many equal ones in a place count once.</summary>
    public struct Spot { public string slot, place; public Vector3 pos, look; public float w; }
    public static readonly List<Spot> Spots = new List<Spot>();
    private static readonly List<Spot> fresh = new List<Spot>();
    private static SponsorMesh mesh = new SponsorMesh();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Boards.Clear(); Placed.Clear(); Spots.Clear(); fresh.Clear(); mesh = new SponsorMesh(); }

    public static void Clear() => ResetStatics();
    public static void Begin() { mesh = new SponsorMesh(); fresh.Clear(); }
    public static int Emit(Transform parent)
    {
        foreach (var f in fresh) Spots.Add(new Spot { slot = f.slot, place = parent.parent != null ? parent.parent.name : "", pos = parent.TransformPoint(f.pos), look = parent.rotation * f.look, w = f.w });
        fresh.Clear();
        return mesh.Emit(parent, "Sponsor").Count;
    }
    private static void Count(string slot, Vector3 p, Vector3 look, float w)
    {
        Placed.TryGetValue(slot, out int n); Placed[slot] = n + 1;
        foreach (var f in fresh) if (f.slot == slot && Vector3.Distance(f.pos, p) < 12f) return;
        fresh.Add(new Spot { slot = slot, pos = p, look = look, w = w });
    }

    // ------------------------------------------------------------------ pieces (place frame; yaw = where the front looks)

    /// <summary>The slot's picture flat on a wall, centre p. w, h = 0: the size in the table. False = not shown (keep the plain sign).</summary>
    public static bool Face(string slot, Vector3 p, float yaw, float w = 0f, float h = 0f)
    {
        var m = SponsorSlots.Picture(slot); if (m == null) return false;
        var r = SponsorSlots.Active(slot);
        mesh.Face(m, p, Quaternion.Euler(0f, yaw, 0f), w > 0f ? w : r.w, h > 0f ? h : r.h); Count(slot, p, Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, w > 0f ? w : r.w);
        return true;
    }

    /// <summary>A printed sack lying on its back (plain hessian when the slot is off). rot's +z = the head of the print.</summary>
    public static void Sack(string slot, Vector3 p, Quaternion rot, float h = 0.27f)
    {
        var m = SponsorSlots.Picture(slot); var r = SponsorSlots.Row(slot);
        if (m != null) Count(slot, p, rot * new Vector3(0f, 0.8f, -0.6f), 0.8f);   // read from its foot, from above
        mesh.Sack(m ?? LookLibrary.Tinted(LookMat.Hessian, Color.white), p, rot, r != null ? r.w : 0.52f, r != null ? r.h : 0.83f, h);
    }

    private static Material Plastic(Color c) => Build.Mat(c, 0.45f);

    /// <summary>A water bottle with its label going round it, h high.</summary>
    public static void Bottle(Vector3 p, float h = 0.24f, float turn = 0f)
    {
        var label = SponsorSlots.Picture("water.bottle"); var q = Quaternion.Euler(0f, turn, 0f); float r = h * 0.15f;
        var water = Plastic(new Color(0.62f, 0.8f, 0.87f));
        mesh.Round(water, p, q, 10, new Vector2(r * 0.9f, 0f), new Vector2(r, h * 0.05f), new Vector2(r, h * 0.68f), new Vector2(r * 0.42f, h * 0.88f), new Vector2(r * 0.42f, h * 0.9f));
        mesh.Round(Plastic(SponsorSlots.Colour("water.bottle", new Color(0.2f, 0.3f, 0.4f))), p + Vector3.up * h * 0.89f, q, 8, new Vector2(r * 0.46f, 0f), new Vector2(r * 0.46f, h * 0.09f), new Vector2(0f, h * 0.11f));
        if (label == null) return;
        mesh.Round(label, p + Vector3.up * h * 0.26f, q, 12, new Vector2(r * 1.03f, 0f), new Vector2(r * 1.03f, h * 0.34f)); Count("water.bottle", p, q * Vector3.forward, 0.3f);
    }

    /// <summary>Glass-door drinks fridge, 1.9 m, back against a wall (its front looks along yaw), bottles inside.</summary>
    public static void Cooler(Vector3 p, float yaw)
    {
        var q = Quaternion.Euler(0f, yaw, 0f); var body = Plastic(SponsorSlots.Colour("water.cooler", new Color(0.8f, 0.82f, 0.83f))); var dark = Plastic(new Color(0.05f, 0.06f, 0.07f));
        System.Func<float, float, float, Vector3> L = (lx, ly, lz) => p + q * new Vector3(lx, ly, lz);
        const float w = 0.68f, h = 1.95f, d = 0.62f;
        foreach (float s in new[] { -1f, 1f })
        {
            mesh.Box(body, L(s * (w * 0.5f - 0.025f), 0.08f, 0f), new Vector3(0.05f, h - 0.08f, d), q);
            if (SponsorSlots.On("water.cooler")) Face("water.cooler", L(s * (w * 0.5f + 0.004f), 1.1f, 0f), yaw + s * 90f, d - 0.02f, (d - 0.02f) * 2f);
        }
        mesh.Box(body, L(0f, 0f, 0f), new Vector3(w, 0.34f, d), q); mesh.Box(body, L(0f, h - 0.3f, 0f), new Vector3(w, 0.3f, d), q);
        mesh.Box(dark, L(0f, 0.34f, -d * 0.5f + 0.03f), new Vector3(w - 0.1f, h - 0.64f, 0.05f), q);
        mesh.Box(dark, L(0f, 0.06f, d * 0.5f), new Vector3(w - 0.12f, 0.2f, 0.01f), q);   // grille
        Face("water.item", L(0f, h - 0.15f, d * 0.5f + 0.006f), yaw, w - 0.06f, (w - 0.06f) * 0.25f);
        var steel = Plastic(new Color(0.7f, 0.72f, 0.74f));
        for (int s = 0; s < 4; s++)
        {
            float y = 0.36f + s * 0.31f;
            mesh.Box(steel, L(0f, y, 0.02f), new Vector3(w - 0.1f, 0.015f, d - 0.12f), q);
            for (int i = 0; i < 6; i++) Bottle(L(-0.24f + i * 0.096f, y + 0.016f, d * 0.5f - 0.13f), 0.25f, yaw);
        }
        mesh.Box(steel, L(w * 0.5f - 0.075f, 0.8f, d * 0.5f + 0.02f), new Vector3(0.025f, 0.5f, 0.025f), q);   // handle
    }

    /// <summary>Shrink packs of water bottles stacked on the ground: 6 bottles each, nx beside each other, ny high.</summary>
    public static void WaterPacks(Vector3 p, float yaw, int nx, int ny)
    {
        var q = Quaternion.Euler(0f, yaw, 0f);
        for (int y = 0; y < ny; y++)
            for (int i = 0; i < nx - y % 2; i++)
                for (int b = 0; b < 6; b++)
                    Bottle(p + q * new Vector3((i - (nx - 1 - y % 2) * 0.5f) * 0.34f + (b % 3 - 1) * 0.105f, y * 0.33f, (b / 3 - 0.5f) * 0.105f), 0.33f, yaw);
    }

    /// <summary>Plastic milk crates in a stack, the print on both long sides.</summary>
    public static void MilkCrates(Vector3 p, float yaw, int columns, int rows)
    {
        var q = Quaternion.Euler(0f, yaw, 0f); var body = Plastic(SponsorSlots.Colour("dairy.crate", new Color(0.35f, 0.45f, 0.5f))); var milk = Plastic(new Color(0.9f, 0.9f, 0.87f));
        for (int c = 0; c < columns; c++)
            for (int r = 0; r < rows - (c % 3 == 1 ? 1 : 0); r++)
            {
                Vector3 o = p + q * new Vector3(c * 0.47f, r * 0.27f, 0f);
                foreach (float s in new[] { -1f, 1f })
                {
                    mesh.Box(body, o + q * new Vector3(0f, 0f, s * 0.14f), new Vector3(0.44f, 0.25f, 0.02f), q); mesh.Box(body, o + q * new Vector3(s * 0.21f, 0f, 0f), new Vector3(0.02f, 0.25f, 0.28f), q);
                    Face("dairy.crate", o + q * new Vector3(0f, 0.125f, s * 0.156f), yaw + (s > 0f ? 0f : 180f));
                }
                mesh.Box(body, o, new Vector3(0.42f, 0.02f, 0.28f), q);
                if (r == rows - 1 - (c % 3 == 1 ? 1 : 0)) for (int b = 0; b < 8; b++) mesh.Round(milk, o + q * new Vector3((b % 4 - 1.5f) * 0.098f, 0.02f, (b / 4 - 0.5f) * 0.12f), q, 8, new Vector2(0.042f, 0f), new Vector2(0.042f, 0.17f), new Vector2(0.018f, 0.23f), new Vector2(0.018f, 0.25f), new Vector2(0f, 0.251f));
            }
    }

    // ------------------------------------------------------------------ roadside boards

    public const float BoardClear = 9f;
    /// <summary>Is a billboard within r of p? (trees, fields and props keep off)</summary>
    public static bool NearBoard(Vector3 p, float r) { foreach (var b in Boards) { Vector3 d = b.pos - p; d.y = 0f; if (d.sqrMagnitude < r * r) return true; } return false; }

    /// <summary>Stand the map's billboards along the ring highway, spread out, on the right of the traffic they face.</summary>
    public static void BuildBoards(OpenWorld w, Transform parent)
    {
        Boards.Clear();
        var slots = new List<string>();
        foreach (var r in SponsorSlots.Data.table) if (r.id.EndsWith(".board") && SponsorSlots.On(r.id)) slots.Add(r.id);
        var pts = new List<(Vector3 p, Vector3 d, float half)>();
        foreach (var road in w.Layout.Roads)
        {
            if (!road.highway || road.ferry || road.inCore) continue;
            for (int i = 1; i + 1 < road.path.Count; i += 2)
            {
                Vector3 d = road.path[i + 1] - road.path[i - 1]; d.y = 0f;
                if (d.sqrMagnitude > 1f) pts.Add((road.path[i], d.normalized, road.width * 0.5f));
            }
        }
        if (pts.Count == 0) return;
        for (int s = 0; s < slots.Count; s++)
        {
            int start = Mathf.RoundToInt((s + 0.4f) / slots.Count * pts.Count);
            for (int k = 0; k < pts.Count * 2; k++)
            {
                bool first = k < pts.Count;   // first round: only where nothing is sown
                var c = pts[(start + k) % pts.Count];
                Vector3 dir = s % 2 == 0 ? c.d : -c.d, right = Vector3.Cross(Vector3.up, dir);
                Vector3 pos = c.p + right * (c.half + WorldLayout.Shoulder + 6.6f);
                if (first && (Sown(w, pos) || Sown(w, pos + right * 3f))) continue;
                if (!Good(w, pos, dir, right)) continue;
                Boards.Add(Make(w, parent, slots[s], pos, c.p, dir, right));
                Placed[slots[s]] = 1;
                break;
            }
        }
    }

    private static bool Sown(OpenWorld w, Vector3 p) => w.Shape.FieldAt(p.x, p.z, out _) != WorldShape.NoField;

    // Open level ground, no other board in sight, and nothing between the driver and the board on the last 40 m.
    private static bool Good(OpenWorld w, Vector3 pos, Vector3 dir, Vector3 right)
    {
        if (!w.FreeSpot(pos, 2.2f) || NearBoard(pos, 350f)) return false;
        float y = w.GroundY(pos);
        foreach (float s in new[] { -3f, 3f }) if (Mathf.Abs(w.GroundY(pos + right * s) - y) > 0.5f) return false;
        foreach (float back in new[] { 20f, 40f })
        {
            Vector3 q = pos - dir * back;
            if (Mathf.Abs(w.GroundY(q) - y) > 2f || !w.FreeSpot(q, 0f)) return false;
        }
        return true;
    }

    private static Board Make(OpenWorld w, Transform parent, string slot, Vector3 pos, Vector3 road, Vector3 dir, Vector3 right)
    {
        var row = SponsorSlots.Active(slot);
        pos.y = w.GroundY(pos);
        // looks back at the traffic, turned 12 degrees toward the road
        var rot = Quaternion.LookRotation((-dir * Mathf.Cos(12f * Mathf.Deg2Rad) - right * Mathf.Sin(12f * Mathf.Deg2Rad)).normalized);
        var go = new GameObject("Billboard " + slot); go.transform.SetParent(parent, false); go.transform.SetPositionAndRotation(pos, rot);
        const float foot = 2.6f;
        var m = new SponsorMesh(); var frame = LookLibrary.Tinted(LookMat.Metal, new Color(0.42f, 0.43f, 0.45f), 0.4f); var back = LookLibrary.Tinted(LookMat.Metal, new Color(0.72f, 0.72f, 0.7f), 0.3f); var concrete = LookLibrary.Tinted(LookMat.Concrete, Color.white);
        foreach (float s in new[] { -1f, 1f })
        {
            float x = s * row.w * 0.3f, g = w.GroundY(pos + rot * new Vector3(x, 0f, -0.2f)) - pos.y;
            m.Box(concrete, new Vector3(x, g - 0.4f, -0.2f), new Vector3(0.7f, 0.55f, 0.7f), Quaternion.identity);
            m.Box(frame, new Vector3(x, g - 0.3f, -0.2f), new Vector3(0.2f, foot + row.h - g + 0.1f, 0.2f), Quaternion.identity);
            var bc = go.AddComponent<BoxCollider>(); bc.center = new Vector3(x, 1.5f, -0.2f); bc.size = new Vector3(0.35f, 3f, 0.35f);
        }
        m.Box(back, new Vector3(0f, foot, -0.03f), new Vector3(row.w, row.h, 0.06f), Quaternion.identity);
        foreach (float yy in new[] { 0.35f, row.h * 0.5f, row.h - 0.35f }) m.Box(frame, new Vector3(0f, foot + yy, -0.09f), new Vector3(row.w, 0.08f, 0.06f), Quaternion.identity);
        foreach (float s in new[] { -1f, 1f }) m.Box(frame, new Vector3(s * (row.w * 0.5f + 0.04f), foot - 0.08f, 0f), new Vector3(0.08f, row.h + 0.16f, 0.14f), Quaternion.identity);
        m.Box(frame, new Vector3(0f, foot - 0.08f, 0f), new Vector3(row.w, 0.08f, 0.14f), Quaternion.identity); m.Box(frame, new Vector3(0f, foot + row.h, 0f), new Vector3(row.w, 0.08f, 0.14f), Quaternion.identity);
        m.Face(SponsorSlots.Picture(slot) ?? back, new Vector3(0f, foot + row.h * 0.5f, 0.012f), Quaternion.identity, row.w, row.h);
        m.Emit(go.transform, "Board");
        go.layer = DesertProps.PropLayer;
        return new Board { slot = slot, pos = pos, road = road, dir = dir, go = go };
    }
}
