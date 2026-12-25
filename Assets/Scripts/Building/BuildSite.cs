using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>One placed part. pos is the part's base centre (a foundation's walking surface); lengths in metres, yaw in degrees.</summary>
public class BuildPiece
{
    public int uid;
    public PartDef def;
    public int kit, tier;
    public Vector3 pos;
    public float yaw;
    /// <summary>Foundation / steps / tower base: how far the legs go down. Fence: height difference from its left to its right end.</summary>
    public float ext;
    public bool grounded, open;
    public float hp = 100f;
    public string owner = "";
    // worked out, not saved
    public int span;
    internal int mark;

    public Quaternion Rot => Quaternion.Euler(0f, yaw, 0f);
    public Vector3 World(Vector3 local)
    {
        float a = yaw * Mathf.Deg2Rad, s = Mathf.Sin(a), c = Mathf.Cos(a);
        return new Vector3(pos.x + local.x * c + local.z * s, pos.y + local.y, pos.z - local.x * s + local.z * c);
    }
    public Vector3 Local(Vector3 world)
    {
        float a = yaw * Mathf.Deg2Rad, s = Mathf.Sin(a), c = Mathf.Cos(a);
        float x = world.x - pos.x, z = world.z - pos.z;
        return new Vector3(x * c - z * s, world.y - pos.y, x * s + z * c);
    }
    public BuildPiece Copy() => (BuildPiece)MemberwiseClone();
}

/// <summary>
/// The rules of free building, without any scene objects (headless tests run it as is).
/// - Sockets: parts snap on a 3 m module; the first foundation can stand at any place and angle.
/// - Support, in one sentence: everything needs something under it, and a roof or floor reaches only 1 part (palm, mud)
///   or 2 parts (stone, brick) out from a wall or column. When a part is taken away, whatever loses its support comes
///   down with it and is refunded too.
/// - Every change is one operation with undo and redo per player; costs go through BuildWallet.
/// The outside world comes in through the hooks Ground, OwnLand and Obstacle.
/// </summary>
public class BuildSite
{
    public Func<Vector3, float> Ground = p => 0f;
    public Func<Vector3, bool> OwnLand = p => true;
    /// <summary>English Loc key when something of the world is in the way of this part, else null.</summary>
    public Func<BuildPiece, string> Obstacle = p => null;
    /// <summary>A part was added (true), removed (false) or changed (null).</summary>
    public event Action<BuildPiece, bool?> Changed;

    public readonly Dictionary<int, BuildPiece> Pieces = new Dictionary<int, BuildPiece>();
    public int NextUid = 1;
    /// <summary>Bumped by every change (saving, comfort and network checks compare it).</summary>
    public int Version { get; private set; }
    public const float RefundShare = 0.75f, MaxLeg = 4f, Tol = 0.12f;
    public const int UndoSteps = 40, MaxBlueprint = 400;

    // ------------------------------------------------------------------ spatial hash

    private const float HashCell = 4f;
    private readonly Dictionary<long, List<BuildPiece>> grid = new Dictionary<long, List<BuildPiece>>();
    private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
    private static int C(float v) => Mathf.FloorToInt(v / HashCell);

    private void Link(BuildPiece p)
    {
        long k = Key(C(p.pos.x), C(p.pos.z));
        if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<BuildPiece>();
        l.Add(p);
    }
    private void Unlink(BuildPiece p) { if (grid.TryGetValue(Key(C(p.pos.x), C(p.pos.z)), out var l)) l.Remove(p); }

    /// <summary>Parts whose base centre is within r metres (flat) of p, appended to into.</summary>
    public void Near(Vector3 p, float r, List<BuildPiece> into)
    {
        int x0 = C(p.x - r), x1 = C(p.x + r), z0 = C(p.z - r), z1 = C(p.z + r);
        for (int x = x0; x <= x1; x++)
            for (int z = z0; z <= z1; z++)
                if (grid.TryGetValue(Key(x, z), out var l))
                    for (int i = 0; i < l.Count; i++)
                    {
                        float dx = l[i].pos.x - p.x, dz = l[i].pos.z - p.z;
                        if (dx * dx + dz * dz <= r * r) into.Add(l[i]);
                    }
    }

    private readonly Stack<List<BuildPiece>> pool = new Stack<List<BuildPiece>>();
    private List<BuildPiece> Rent() { var l = pool.Count > 0 ? pool.Pop() : new List<BuildPiece>(64); l.Clear(); return l; }
    private void Return(List<BuildPiece> l) => pool.Push(l);

    // ------------------------------------------------------------------ joints: what a part offers and what it needs

    [Flags] public enum Joint { None = 0, Edge = 1, Corner = 2, Middle = 4, Tower = 8, Post = 16, RoofEdge = 32 }
    public struct Point { public Vector3 p; public float yaw; public Joint kind; public Point(float x, float y, float z, float yaw, Joint k) { p = new Vector3(x, y, z); this.yaw = yaw; kind = k; } }

    private static Point[] SlabPoints(Joint edge, bool stand)
    {
        var l = new List<Point> { new Point(0, 0, 1.5f, 0, edge), new Point(1.5f, 0, 0, 90, edge), new Point(0, 0, -1.5f, 180, edge), new Point(-1.5f, 0, 0, 270, edge) };
        if (stand)
        {
            l.Add(new Point(1.5f, 0, 1.5f, 0, Joint.Corner)); l.Add(new Point(1.5f, 0, -1.5f, 90, Joint.Corner));
            l.Add(new Point(-1.5f, 0, -1.5f, 180, Joint.Corner)); l.Add(new Point(-1.5f, 0, 1.5f, 270, Joint.Corner));
            l.Add(new Point(0, 0, 0, 0, Joint.Middle));
        }
        return l.ToArray();
    }
    private static readonly Point[] None = new Point[0], FloorGives = SlabPoints(Joint.Edge, true), RoofGives = SlabPoints(Joint.RoofEdge, false),
        WallGives = { new Point(0, 3f, 0, 0, Joint.Edge) }, ColumnGives = { new Point(0, 3f, 0, 0, Joint.Post) },
        EdgeNeeds = { new Point(0, 0, 0, 0, Joint.Edge) }, StairNeeds = { new Point(0, 0, 0, 0, Joint.Middle) }, TowerNeeds = { new Point(0, 0, 0, 0, Joint.Middle | Joint.Tower) },
        ColumnNeeds = { new Point(0, 0, 0, 0, Joint.Corner | Joint.Post) }, StepNeeds = { new Point(0, 0, -0.75f, 0, Joint.Edge) },
        SlabNeeds =
        {
            new Point(0, 0, 1.5f, 0, Joint.Edge | Joint.RoofEdge), new Point(1.5f, 0, 0, 0, Joint.Edge | Joint.RoofEdge), new Point(0, 0, -1.5f, 0, Joint.Edge | Joint.RoofEdge), new Point(-1.5f, 0, 0, 0, Joint.Edge | Joint.RoofEdge),
            new Point(1.5f, 0, 1.5f, 0, Joint.Post), new Point(1.5f, 0, -1.5f, 0, Joint.Post), new Point(-1.5f, 0, -1.5f, 0, Joint.Post), new Point(-1.5f, 0, 1.5f, 0, Joint.Post),
        };
    private static readonly Dictionary<PartDef, Point[]> towerGives = new Dictionary<PartDef, Point[]>();

    public static Point[] Gives(PartDef d)
    {
        switch (d.type)
        {
            case PartClass.Foundation: case PartClass.Slab: return FloorGives;
            case PartClass.Roof: return RoofGives;
            case PartClass.Wall: return WallGives;
            case PartClass.Column: return ColumnGives;
            case PartClass.Tower:
                if (d.id == "tower_top") return None;
                if (!towerGives.TryGetValue(d, out var t)) towerGives[d] = t = new[] { new Point(0, d.h, 0, 0, Joint.Tower) };
                return t;
            default: return None;
        }
    }

    public static Point[] Needs(PartDef d)
    {
        switch (d.type)
        {
            case PartClass.Wall: case PartClass.Parapet: case PartClass.Gable: return EdgeNeeds;
            case PartClass.Slab: case PartClass.Roof: return SlabNeeds;
            case PartClass.Column: return ColumnNeeds;
            case PartClass.Stairs: return StairNeeds;
            case PartClass.Tower: return TowerNeeds;
            case PartClass.Steps: return StepNeeds;
            default: return None;
        }
    }

    private static bool IsFlat(PartClass c) => c == PartClass.Slab || c == PartClass.Roof;
    /// <summary>Parts that may stand straight on the ground.</summary>
    public static bool OnGround(PartDef d) => d.type == PartClass.Foundation || d.type == PartClass.Fence || d.type == PartClass.Prop || (d.type == PartClass.Tower && d.id == "tower_base");

    private static bool Touch(Vector3 a, Vector3 b) => Mathf.Abs(a.x - b.x) < Tol && Mathf.Abs(a.y - b.y) < Tol && Mathf.Abs(a.z - b.z) < Tol;

    /// <summary>True when a holds b up (or passes support on to it).</summary>
    public static bool Holds(BuildPiece a, BuildPiece b)
    {
        if (a == b) return false;
        if (b.def.type == PartClass.Prop)
        {   // furniture stands on the floor under it
            if (a.def.type != PartClass.Foundation && a.def.type != PartClass.Slab) return false;
            var l = a.Local(b.pos);
            return Mathf.Abs(l.y) < 0.15f && Mathf.Abs(l.x) <= 1.52f && Mathf.Abs(l.z) <= 1.52f;
        }
        if (b.def.type == PartClass.WallProp)
        {
            if (a.def.type != PartClass.Wall && a.def.type != PartClass.Column) return false;
            var l = a.Local(b.pos);
            return l.y > 0.2f && l.y < 2.9f && Mathf.Abs(l.x) <= a.def.w * 0.5f + 0.02f && Mathf.Abs(l.z) <= a.def.d * 0.5f + 0.12f;
        }
        float dx = a.pos.x - b.pos.x, dz = a.pos.z - b.pos.z;
        if (dx * dx + dz * dz > 25f) return false;
        var gives = Gives(a.def); var needs = Needs(b.def);
        for (int i = 0; i < needs.Length; i++)
        {
            Vector3 n = b.World(needs[i].p);
            for (int j = 0; j < gives.Length; j++)
                if ((gives[j].kind & needs[i].kind) != 0 && Touch(n, a.World(gives[j].p))) return true;
        }
        return false;
    }

    private static int Step(BuildPiece from, BuildPiece to) => IsFlat(from.def.type) && IsFlat(to.def.type) ? 1 : 0;

    /// <summary>Span the part would have with the parts standing now: 0 = straight above support, 1.. = parts out from it, int.MaxValue = nothing holds it.</summary>
    public int SpanOf(BuildPiece b)
    {
        if (b.grounded) return 0;
        int best = int.MaxValue;
        var l = Rent();
        Near(b.pos, 4.5f, l);
        foreach (var a in l)
            if (a.uid != b.uid && a.span < int.MaxValue && Holds(a, b)) best = Mathf.Min(best, a.span + Step(a, b));
        Return(l);
        return best;
    }

    private int markNow;
    /// <summary>Work out every span again; parts that nothing holds any more are added to fallen (skip = a part being taken away).</summary>
    public void Resolve(List<BuildPiece> fallen, HashSet<int> skip = null, bool write = true)
    {
        // 0-1 breadth-first search from the ground: vertical joints cost 0, a roof hanging on the next roof costs 1
        int mark = ++markNow;
        var dist = new Dictionary<int, int>(Pieces.Count);
        var layers = new List<List<BuildPiece>> { new List<BuildPiece>() };
        foreach (var p in Pieces.Values) if (p.grounded && (skip == null || !skip.Contains(p.uid))) { dist[p.uid] = 0; layers[0].Add(p); }
        var near = Rent();
        for (int s = 0; s < layers.Count; s++)
            for (int i = 0; i < layers[s].Count; i++)
            {
                var a = layers[s][i];
                if (dist[a.uid] != s || a.mark == mark) continue;
                a.mark = mark;
                near.Clear();
                Near(a.pos, 4.5f, near);
                foreach (var b in near)
                {
                    if (b == a || b.mark == mark || (skip != null && skip.Contains(b.uid))) continue;
                    int d = s + Step(a, b);
                    if (d > BuildData.MaxSpan(b.tier) || (dist.TryGetValue(b.uid, out int old) && old <= d) || !Holds(a, b)) continue;
                    dist[b.uid] = d;
                    while (layers.Count <= d) layers.Add(new List<BuildPiece>());
                    layers[d].Add(b);
                }
            }
        Return(near);
        foreach (var p in Pieces.Values)
        {
            if (skip != null && skip.Contains(p.uid)) continue;
            bool ok = dist.TryGetValue(p.uid, out int s);
            if (write) p.span = ok ? s : int.MaxValue;
            if (!ok && fallen != null) fallen.Add(p);
        }
    }

    /// <summary>Everything that would come down when these parts are taken away (without the parts themselves).</summary>
    public List<BuildPiece> WouldFall(params int[] uids)
    {
        var l = new List<BuildPiece>();
        Resolve(l, new HashSet<int>(uids), false);
        return l;
    }

    // ------------------------------------------------------------------ fitting a part to the ground

    private static readonly Vector2[] Corners = { new Vector2(-0.5f, -0.5f), new Vector2(0.5f, -0.5f), new Vector2(-0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero };

    private void GroundRange(BuildPiece p, out float min, out float max)
    {
        min = float.MaxValue; max = float.MinValue;
        foreach (var c in Corners)
        {
            float g = Ground(p.World(new Vector3(c.x * p.def.w, 0f, c.y * p.def.d)));
            if (g < min) min = g;
            if (g > max) max = g;
        }
    }

    private static float R2(float v) => Mathf.Round(v * 100f) / 100f;

    /// <summary>Set legs / slope / grounded from the terrain under the part.</summary>
    public void Fit(BuildPiece p)
    {
        p.grounded = false; p.ext = 0f;
        switch (p.def.type)
        {
            case PartClass.Foundation: case PartClass.Tower: case PartClass.Steps:
                GroundRange(p, out float min, out float max);
                if (p.def.type == PartClass.Foundation || (p.def.id == "tower_base" && Mathf.Abs(p.pos.y - max) < 0.6f)) p.grounded = p.pos.y - max < MaxLeg;
                if (p.def.type != PartClass.Tower || p.grounded) p.ext = R2(Mathf.Clamp(p.pos.y - min + 0.3f, 0.3f, MaxLeg + 1.5f));
                break;
            case PartClass.Fence:
                float l = Ground(p.World(new Vector3(-1.5f, 0f, 0f))), r = Ground(p.World(new Vector3(1.5f, 0f, 0f)));
                if (Mathf.Abs(p.pos.y - (l + r) * 0.5f) < 0.3f) { p.grounded = true; p.pos.y = R2((l + r) * 0.5f); p.ext = R2(r - l); }
                break;
            case PartClass.Prop:
                p.grounded = Mathf.Abs(p.pos.y - Ground(p.pos)) < 0.12f;
                break;
        }
    }

    // ------------------------------------------------------------------ snapping

    public struct Snap { public Vector3 pos; public float yaw; public int host; }

    private static float Wrap(float a) { a %= 360f; if (a < 0f) a += 360f; return Mathf.Round(a * 10f) / 10f; }

    private Vector3 rayAt, rayDir; private float rayReach;
    private bool NearRay(PartDef d, Vector3 pos, out float score)
    {
        Vector3 v = pos + Anchor(d) - rayAt;
        float along = Vector3.Dot(v, rayDir), off = (v - rayDir * along).magnitude;
        score = off + along * 0.12f;
        return along > 0.3f && along < rayReach && off < 1.9f;
    }

    private void Offer(List<Snap> l, PartDef d, Vector3 pos, float yaw, int host)
    {
        if (!NearRay(d, pos, out _)) return;
        // a slot that already holds the same kind of part is not offered (the ghost jumps to the next free one)
        var near = Rent();
        Near(pos, 0.5f, near);
        bool taken = false;
        foreach (var o in near) if (SameSlot(o, d.type, pos, yaw)) { taken = true; break; }
        Return(near);
        if (!taken) l.Add(new Snap { pos = pos, yaw = Wrap(yaw), host = host });
    }

    private static bool SameSlot(BuildPiece o, PartClass c, Vector3 pos, float yaw)
    {
        if (Mathf.Abs(o.pos.y - pos.y) > 0.5f || Mathf.Abs(o.pos.x - pos.x) > 0.4f || Mathf.Abs(o.pos.z - pos.z) > 0.4f) return false;
        PartClass a = o.def.type;
        if (IsFlat(a) && IsFlat(c)) return true;
        if (IsWallLike(a) && IsWallLike(c)) return Parallel(o.yaw, yaw);
        return a == c && (a == PartClass.Foundation || a == PartClass.Column || a == PartClass.Stairs || a == PartClass.Tower || a == PartClass.Steps || (a == PartClass.Fence && Parallel(o.yaw, yaw)));
    }
    private static bool IsWallLike(PartClass c) => c == PartClass.Wall || c == PartClass.Parapet || c == PartClass.Gable;
    private static bool Parallel(float a, float b) { float d = Mathf.Abs(Mathf.DeltaAngle(a, b)); return d < 20f || d > 160f; }

    private readonly List<Snap> offers = new List<Snap>();

    /// <summary>
    /// Best socket for a part near the view ray, or false when none is close to it. turn: the player's rotation (0..3
    /// quarter turns count for parts that can stand in several ways), lift: extra height steps of a foundation.
    /// </summary>
    public bool FindSnap(PartDef d, Vector3 origin, Vector3 dir, float reach, float turn, float lift, out Snap best)
    {
        best = default;
        offers.Clear();
        rayAt = origin; rayDir = dir; rayReach = reach;
        var near = Rent();
        Vector3 mid = origin + dir * Mathf.Min(reach * 0.5f, 6f);
        Near(mid, reach * 0.5f + 5f, near);
        foreach (var h in near) Sockets(h, d, turn, lift);
        Return(near);
        float score = float.MaxValue;
        foreach (var s in offers) if (NearRay(d, s.pos, out float k) && (k += Wish(d, s.pos)) < score) { score = k; best = s; }
        return score < float.MaxValue;
    }

    private Vector3 rayHit;
    /// <summary>What you most likely mean: the edge whose foot you look at, and a roof over a floor before one over the yard.</summary>
    private float Wish(PartDef d, Vector3 pos)
    {
        float w = 0f;
        if (IsWallLike(d.type) && Mathf.Abs(rayHit.y - pos.y) < 0.5f) { float x = rayHit.x - pos.x, z = rayHit.z - pos.z; if (x * x + z * z < 0.81f) w -= 2f; }
        if (IsFlat(d.type))
        {
            var under = Rent(); Near(pos, 0.6f, under); bool floor = false;
            foreach (var o in under) if ((o.def.type == PartClass.Foundation || IsFlat(o.def.type)) && o.pos.y < pos.y - 1f && o.pos.y > pos.y - 4.5f) { floor = true; break; }
            Return(under); if (!floor) w += 0.9f;
        }
        return w;
    }

    private static Vector3 Anchor(PartDef d) => new Vector3(0f, IsWallLike(d.type) || d.type == PartClass.Column || d.type == PartClass.Tower ? d.h * 0.5f : 0f, 0f);

    private void Sockets(BuildPiece h, PartDef d, float turn, float lift)
    {
        int quarter = ((Mathf.RoundToInt(turn / 90f) % 4) + 4) % 4;
        PartClass c = d.type, a = h.def.type;
        if (c == PartClass.Foundation)
        {
            if (a == PartClass.Foundation) foreach (var e in FloorGives) if (e.kind == Joint.Edge) Offer(offers, d, h.World(e.p * 2f) + Vector3.up * lift, h.yaw, h.uid);
            return;
        }
        if (c == PartClass.Fence)
        {
            if (a != PartClass.Fence) return;
            float yaw = Wrap(h.yaw + quarter * 90f);
            var q = Quaternion.Euler(0f, yaw, 0f);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 end = h.World(new Vector3(1.5f * s, 0f, 0f));
                for (int o = -1; o <= 1; o += 2)
                {
                    Vector3 p = end + q * new Vector3(1.5f * o, 0f, 0f);
                    p.y = (Ground(end) + Ground(end + q * new Vector3(3f * o, 0f, 0f))) * 0.5f;
                    if ((p - h.pos).sqrMagnitude > 1f) Offer(offers, d, p, yaw, h.uid);
                }
            }
            return;
        }
        if (IsFlat(c) && a == PartClass.Wall)
        {
            for (int s = -1; s <= 1; s += 2) Offer(offers, d, h.World(new Vector3(0f, 3f, 1.5f * s)), h.yaw + quarter * 90f, h.uid);
            return;
        }
        if (IsFlat(c) && a == PartClass.Column)
        {
            for (int k = 0; k < 4; k++) Offer(offers, d, h.World(new Vector3(k < 2 ? 1.5f : -1.5f, 3f, k % 2 == 0 ? 1.5f : -1.5f)), h.yaw + quarter * 90f, h.uid);
            return;
        }
        if (IsFlat(c) && IsFlat(a))
        {
            foreach (var e in FloorGives) if (e.kind == Joint.Edge) Offer(offers, d, h.World(e.p * 2f), h.yaw + quarter * 90f, h.uid);
            return;
        }
        var needs = Needs(d);
        if (needs.Length == 0 || IsFlat(c)) return;
        foreach (var g in Gives(h.def))
        {
            if ((g.kind & needs[0].kind) == 0) continue;
            float yaw = h.yaw + g.yaw;
            if (c == PartClass.Stairs || c == PartClass.Column || c == PartClass.Tower) yaw += quarter * 90f;
            else if (IsWallLike(c)) yaw += quarter >= 2 ? 180f : 0f;                     // inside out
            Offer(offers, d, h.World(g.p) - Quaternion.Euler(0f, yaw, 0f) * needs[0].p, yaw, h.uid);
        }
    }

    /// <summary>
    /// Pose of a part for a view ray that meets the world at hit (built parts or ground). Snaps when snap is on and a
    /// socket is near the ray; otherwise the part stands free where you look. Always returns a fitted piece (not placed).
    /// </summary>
    public BuildPiece Aim(PartDef d, int kit, int tier, Vector3 origin, Vector3 dir, Vector3 hit, float reach, float turn, float lift, bool snap, out bool snapped)
    {
        var p = new BuildPiece { def = d, kit = kit, tier = d.Tiered ? tier : Mathf.Min(1, BuildData.Tiers - 1), yaw = Wrap(turn), pos = hit };
        snapped = false; rayHit = hit;
        if (d.type == PartClass.Prop || d.type == PartClass.WallProp) { AimProp(p, dir, turn, snap); }
        else if ((snap || d.type != PartClass.Foundation) && FindSnap(d, origin, dir, reach, turn, lift, out var s)) { p.pos = s.pos; p.yaw = s.yaw; snapped = true; }
        else if (d.type == PartClass.Foundation || d.type == PartClass.Tower) { GroundRange(p, out _, out float max); p.pos.y = R2(max + (d.type == PartClass.Foundation ? 0.2f + lift : 0.05f)); }
        else if (d.type == PartClass.Fence) p.pos.y = (Ground(p.World(new Vector3(-1.5f, 0, 0))) + Ground(p.World(new Vector3(1.5f, 0, 0)))) * 0.5f;
        p.pos = new Vector3(Mathf.Round(p.pos.x * 1000f) / 1000f, Mathf.Round(p.pos.y * 1000f) / 1000f, Mathf.Round(p.pos.z * 1000f) / 1000f);
        Fit(p);
        return p;
    }

    private void AimProp(BuildPiece p, Vector3 dir, float turn, bool snap)
    {
        var near = Rent();
        Near(p.pos, 3f, near);
        if (p.def.type == PartClass.WallProp)
        {
            BuildPiece wall = null; float bd = 0.6f; Vector3 bl = default;
            foreach (var h in near)
            {
                if (h.def.type != PartClass.Wall && h.def.type != PartClass.Column) continue;
                var l = h.Local(p.pos);
                if (l.y < 0.2f || l.y > 2.9f || Mathf.Abs(l.x) > h.def.w * 0.5f + 0.1f || Mathf.Abs(l.z) >= bd) continue;
                bd = Mathf.Abs(l.z); wall = h; bl = l;
            }
            if (wall != null)
            {
                float side = Vector3.Dot(wall.Rot * Vector3.forward, dir) > 0f ? -1f : 1f;   // the face you look at
                bl.x = Mathf.Clamp(snap ? Mathf.Round(bl.x * 4f) / 4f : bl.x, -wall.def.w * 0.5f, wall.def.w * 0.5f);
                bl.y = Mathf.Clamp(snap ? Mathf.Round(bl.y * 4f) / 4f : bl.y, 0.5f, 2.5f);
                bl.z = side * wall.def.d * 0.5f;
                p.pos = wall.World(bl); p.yaw = Wrap(wall.yaw + (side < 0f ? 180f : 0f));
            }
            Return(near);
            return;
        }
        BuildPiece floor = null;
        foreach (var h in near)
        {
            if (h.def.type != PartClass.Foundation && h.def.type != PartClass.Slab) continue;
            var l = h.Local(p.pos);
            if (Mathf.Abs(l.x) <= 1.5f && Mathf.Abs(l.z) <= 1.5f && Mathf.Abs(l.y) < 0.4f && (floor == null || Mathf.Abs(l.y) < Mathf.Abs(floor.Local(p.pos).y))) floor = h;
        }
        Return(near);
        if (floor == null) { p.pos.y = Ground(p.pos); return; }
        var lp = floor.Local(p.pos);
        if (snap) { lp.x = Mathf.Round(lp.x * 8f) / 8f; lp.z = Mathf.Round(lp.z * 8f) / 8f; p.yaw = Wrap(floor.yaw + Mathf.Round(turn / 15f) * 15f); }
        lp.y = 0f;
        p.pos = floor.World(lp);
    }

    // ------------------------------------------------------------------ may it stand here?

    /// <summary>Two turned footprints overlap (separating axes on the ground plane), each shrunk by gap.</summary>
    public static bool Overlap(BuildPiece a, BuildPiece b, float gap)
    {
        float ya0 = a.pos.y, ya1 = a.pos.y + a.def.h, yb0 = b.pos.y, yb1 = b.pos.y + b.def.h;
        if (ya1 - 0.05f <= yb0 || yb1 - 0.05f <= ya0) return false;
        float aw = a.def.w * 0.5f - gap, ad = a.def.d * 0.5f - gap, bw = b.def.w * 0.5f - gap, bd = b.def.d * 0.5f - gap;
        float ar = a.yaw * Mathf.Deg2Rad, br = b.yaw * Mathf.Deg2Rad;
        Vector2 ax = new Vector2(Mathf.Cos(ar), -Mathf.Sin(ar)), az = new Vector2(Mathf.Sin(ar), Mathf.Cos(ar)), bx = new Vector2(Mathf.Cos(br), -Mathf.Sin(br)), bz = new Vector2(Mathf.Sin(br), Mathf.Cos(br));
        Vector2 d = new Vector2(b.pos.x - a.pos.x, b.pos.z - a.pos.z);
        return !Apart(d, ax, aw, ad, ax, az, bw, bd, bx, bz) && !Apart(d, az, aw, ad, ax, az, bw, bd, bx, bz) && !Apart(d, bx, aw, ad, ax, az, bw, bd, bx, bz) && !Apart(d, bz, aw, ad, ax, az, bw, bd, bx, bz);
    }
    private static float Dot(Vector2 a, Vector2 b) => a.x * b.x + a.y * b.y;
    private static bool Apart(Vector2 d, Vector2 n, float aw, float ad, Vector2 ax, Vector2 az, float bw, float bd, Vector2 bx, Vector2 bz)
        => Mathf.Abs(Dot(d, n)) >= aw * Mathf.Abs(Dot(ax, n)) + ad * Mathf.Abs(Dot(az, n)) + bw * Mathf.Abs(Dot(bx, n)) + bd * Mathf.Abs(Dot(bz, n));

    private static bool Clash(BuildPiece a, BuildPiece b)
    {
        PartClass x = a.def.type, y = b.def.type;
        if (SameSlot(b, x, a.pos, a.yaw)) return true;
        if (x == PartClass.WallProp || y == PartClass.WallProp) return x == y && (a.pos - b.pos).sqrMagnitude < 0.12f;
        if (x == PartClass.Foundation && y == PartClass.Foundation) return FootOverlap(a, b, 0.06f);
        if (IsFlat(x) && IsFlat(y)) return Mathf.Abs(a.pos.y - b.pos.y) < 1f && FootOverlap(a, b, 0.06f);
        if ((x == PartClass.Stairs && IsFlat(y)) || (y == PartClass.Stairs && IsFlat(x)))
        {   // the way up stays open
            var st = x == PartClass.Stairs ? a : b; var fl = x == PartClass.Stairs ? b : a;
            float dy = fl.pos.y - st.pos.y;
            return dy > 1f && dy < 3.5f && FootOverlap(st, fl, 0.2f);
        }
        if (x == PartClass.Prop || y == PartClass.Prop)
        {
            var prop = x == PartClass.Prop ? a : b; var other = x == PartClass.Prop ? b : a;
            PartClass o = other.def.type;
            if (o == PartClass.Foundation || IsFlat(o)) return false;
            if (o == PartClass.Prop) return prop.def.flat == other.def.flat && Overlap(a, b, 0.03f);
            if (other.def.id == "wall_arch" || prop.def.flat) return false;
            return Overlap(a, b, 0.04f);
        }
        if (x == PartClass.Tower || y == PartClass.Tower) { PartClass o = x == PartClass.Tower ? y : x; return o != PartClass.Foundation && !IsFlat(o) && Overlap(a, b, 0.1f); }
        return false;
    }
    private static bool FootOverlap(BuildPiece a, BuildPiece b, float gap)
    {
        float keep = a.pos.y; a.pos.y = b.pos.y;
        bool r = Overlap(a, b, gap);
        a.pos.y = keep;
        return r;
    }

    /// <summary>English Loc key (with {0} filled from detail) why the part can't stand here, or null. ignore: a part being moved or replaced.</summary>
    public string BlockReason(BuildPiece p, out string detail, int ignore = 0, bool world = true)
    {
        detail = null;
        if (Pieces.Count >= BuildData.File.maxParts) { detail = BuildData.File.maxParts.ToString(); return "Limit reached: {0} parts"; }
        if (float.IsNaN(p.pos.x) || float.IsNaN(p.pos.y) || float.IsNaN(p.pos.z)) return "Not possible here";
        foreach (var c in Corners) if (!OwnLand(p.World(new Vector3(c.x * p.def.w * 0.96f, 0f, c.y * p.def.d * 0.96f)))) return "Not your land - build on your farm or claim a camp";
        if (p.def.type == PartClass.Foundation || p.def.id == "tower_base" || p.def.type == PartClass.Steps)
        {
            GroundRange(p, out float min, out float max);
            if (p.def.type == PartClass.Foundation && max > p.pos.y + 0.03f) return "The ground is higher than the floor - raise it";
            if (p.pos.y - min > MaxLeg) return p.def.type == PartClass.Foundation ? "Too high above the ground" : "The ground is too steep here";
        }
        if (p.def.type == PartClass.Fence && Mathf.Abs(p.ext) > 2f) return "The ground is too steep here";
        var near = Rent();
        Near(p.pos, 5f, near);
        bool clash = false;
        foreach (var o in near) if (o.uid != ignore && Clash(p, o)) { clash = true; break; }
        Return(near);
        if (clash) return "Something is already built here";
        int span = SpanWithout(p, ignore);
        if (span == int.MaxValue)
            switch (p.def.type)
            {
                case PartClass.Slab: case PartClass.Roof: return "Needs a wall or a column to rest on";
                case PartClass.WallProp: return "Hang it on a wall";
                case PartClass.Foundation: return "Too high above the ground";
                case PartClass.Column: return "Put it on a floor corner or on another column";
                case PartClass.Fence: case PartClass.Prop: return "Put it on the ground or on a floor";
                default: return "Needs a foundation or a floor under it";
            }
        if (span > BuildData.MaxSpan(p.tier)) { detail = BuildData.MaxSpan(p.tier).ToString(); return "Too far from a wall or column (this material reaches {0})"; }
        p.span = span;
        return world ? Obstacle(p) : null;
    }

    private int SpanWithout(BuildPiece p, int ignore)
    {
        int keep = p.uid; p.uid = ignore != 0 ? ignore : p.uid;
        int s = SpanOf(p);
        p.uid = keep;
        return s;
    }

    /// <summary>A wall of another sort in the same slot (put a door where a wall stands): that wall, or null.</summary>
    public BuildPiece Replaceable(PartDef d, Vector3 pos, float yaw)
    {
        if (d.type != PartClass.Wall) return null;
        BuildPiece r = null;
        var near = Rent();
        Near(pos, 0.5f, near);
        foreach (var o in near) if (o.def.type == PartClass.Wall && o.def != d && SameSlot(o, d.type, pos, yaw)) r = o;
        Return(near);
        return r;
    }

    // ------------------------------------------------------------------ operations, undo

    private class Op { public readonly List<BuildPiece> added = new List<BuildPiece>(), removed = new List<BuildPiece>(); public Dictionary<string, int> paid = new Dictionary<string, int>(); public float refunded; public Dictionary<string, int> back = new Dictionary<string, int>(); }
    private readonly Dictionary<string, List<Op>> undo = new Dictionary<string, List<Op>>(), redo = new Dictionary<string, List<Op>>();

    private static void AddBill(Dictionary<string, int> bill, PartDef d, int tier, float share = 1f)
    {
        foreach (var kv in BuildData.Cost(d, tier)) { bill.TryGetValue(kv.Key, out int n); bill[kv.Key] = n + Mathf.Max(1, Mathf.RoundToInt(kv.Value * share)); }
    }
    public static Dictionary<string, int> Bill(PartDef d, int tier) { var b = new Dictionary<string, int>(); AddBill(b, d, tier); return b; }

    private void Insert(BuildPiece p)
    {
        if (p.uid <= 0 || Pieces.ContainsKey(p.uid)) p.uid = NextUid++;
        else NextUid = Mathf.Max(NextUid, p.uid + 1);
        Pieces[p.uid] = p; Link(p); Version++;
        Changed?.Invoke(p, true);
    }
    private void Delete(BuildPiece p)
    {
        if (!Pieces.Remove(p.uid)) return;
        Unlink(p); Version++;
        Changed?.Invoke(p, false);
    }
    private void Touched(BuildPiece p) { Version++; Changed?.Invoke(p, null); }

    /// <summary>State from a save or from the host: no checks, no costs, no undo.</summary>
    public void Put(BuildPiece p)
    {
        if (p.uid > 0 && Pieces.TryGetValue(p.uid, out var old)) Delete(old);
        Insert(p);
    }
    public void Drop(int uid) { if (Pieces.TryGetValue(uid, out var p)) Delete(p); }
    public void Clear()
    {
        foreach (var p in new List<BuildPiece>(Pieces.Values)) Delete(p);
        undo.Clear(); redo.Clear(); NextUid = 1;
    }

    /// <summary>All parts by id: the same farm always gives the same text.</summary>
    public List<BuildPiece> Ordered() { var l = new List<BuildPiece>(Pieces.Values); l.Sort((a, b) => a.uid.CompareTo(b.uid)); return l; }

    private void Record(string who, Op op)
    {
        if (!undo.TryGetValue(who, out var l)) undo[who] = l = new List<Op>();
        l.Add(op);
        if (l.Count > UndoSteps) l.RemoveAt(0);
        redo.Remove(who);
    }
    public int UndoCount(string who) => undo.TryGetValue(who, out var l) ? l.Count : 0;
    public int RedoCount(string who) => redo.TryGetValue(who, out var l) ? l.Count : 0;

    /// <summary>Last refusal with its number or material filled in, translated (not shaped). Empty after a success.</summary>
    public string LastDetail { get; private set; }
    private string Fail(string key, string detail = null) { LastDetail = detail; return key; }

    /// <summary>Build a fitted part: checks, pays, records undo. Null = done, else an English Loc key.</summary>
    public string Place(BuildPiece p, string who)
    {
        LastDetail = null;
        var old = Replaceable(p.def, p.pos, p.yaw);
        string why = BlockReason(p, out string detail, old != null ? old.uid : 0);
        if (why != null) return Fail(why, detail);
        var op = new Op { paid = Bill(p.def, p.tier) };
        string miss = BuildWallet.Missing(op.paid);
        if (miss != null) return Fail("Not enough: {0}", miss);
        if (!BuildWallet.Pay(op.paid)) return Fail("Not enough: {0}", "");
        if (old != null) { op.back = Bill(old.def, old.tier); op.refunded = RefundShare * old.hp / 100f; BuildWallet.Refund(op.back, op.refunded); Delete(old); op.removed.Add(old); }
        p.owner = who; p.uid = 0; p.hp = 100f;
        Insert(p); op.added.Add(p);
        Relax(p);
        Record(who, op);
        return null;
    }

    /// <summary>A new support (a column under a wide roof) shortens the spans around it: only those are worked out again.</summary>
    private void Relax(BuildPiece from)
    {
        var todo = new Queue<BuildPiece>(); todo.Enqueue(from);
        var near = Rent();
        while (todo.Count > 0)
        {
            var a = todo.Dequeue();
            near.Clear(); Near(a.pos, 4.5f, near);
            foreach (var b in near)
                if (b != a && b.span > a.span + Step(a, b) && Holds(a, b)) { b.span = a.span + Step(a, b); todo.Enqueue(b); }
        }
        Return(near);
    }

    /// <summary>Take a part down (and whatever it held up); 75 % of the materials come back, less when it is worn.</summary>
    public string Remove(int uid, string who, out int count)
    {
        count = 0; LastDetail = null;
        if (!Pieces.TryGetValue(uid, out var p)) return Fail("Aim at something you built");
        var all = WouldFall(uid);
        all.Insert(0, p);
        var op = new Op { refunded = RefundShare };
        foreach (var x in all) { AddBill(op.back, x.def, x.tier, Mathf.Max(0.2f, x.hp / 100f)); Delete(x); op.removed.Add(x); }
        BuildWallet.Refund(op.back, op.refunded);
        Resolve(null);
        Record(who, op);
        count = all.Count;
        return null;
    }

    /// <summary>Move a part to a new place for free. Refused while other parts stand on it.</summary>
    public string Move(int uid, BuildPiece to, string who)
    {
        LastDetail = null;
        if (!Pieces.TryGetValue(uid, out var p)) return Fail("Aim at something you built");
        foreach (var f in WouldFall(uid)) if (!Holds(f, p)) return Fail("Other parts stand on it - take them down first");
        var n = p.Copy();
        n.pos = to.pos; n.yaw = to.yaw; n.grounded = to.grounded; n.ext = to.ext;
        string why = BlockReason(n, out string detail, uid);
        if (why != null) return Fail(why, detail);
        // it must not hold itself up
        Delete(p);
        if (SpanOf(n) > BuildData.MaxSpan(n.tier)) { Insert(p); return Fail("Needs a foundation or a floor under it"); }
        n.uid = uid; Insert(n);
        Resolve(null);
        var op = new Op(); op.removed.Add(p); op.added.Add(n);
        Record(who, op);
        return null;
    }

    /// <summary>The next material tier for one part, or for the whole building it belongs to. Pays the new part less half of the old one.</summary>
    public string Upgrade(int uid, bool whole, string who, out int count)
    {
        count = 0; LastDetail = null;
        if (!Pieces.TryGetValue(uid, out var p)) return Fail("Aim at something you built");
        var list = new List<BuildPiece>();
        foreach (var x in whole ? Connected(uid) : new List<BuildPiece> { p }) if (x.def.Tiered && x.tier < BuildData.Tiers - 1 && (!whole || x.tier == p.tier)) list.Add(x);
        if (list.Count == 0) return Fail("This is already the best material");
        var op = new Op();
        foreach (var x in list) foreach (var kv in UpgradeBill(x)) { op.paid.TryGetValue(kv.Key, out int n); op.paid[kv.Key] = n + kv.Value; }
        string miss = BuildWallet.Missing(op.paid);
        if (miss != null) return Fail("Not enough: {0}", miss);
        if (!BuildWallet.Pay(op.paid)) return Fail("Not enough: {0}", "");
        foreach (var x in list)
        {
            var n = x.Copy(); n.tier++; n.hp = 100f;
            Delete(x); Insert(n);
            op.removed.Add(x); op.added.Add(n);
        }
        Resolve(null);
        Record(who, op);
        count = list.Count;
        return null;
    }

    public static Dictionary<string, int> UpgradeBill(BuildPiece x)
    {
        var bill = Bill(x.def, x.tier + 1);
        foreach (var kv in BuildData.Cost(x.def, x.tier)) if (bill.TryGetValue(kv.Key, out int n)) bill[kv.Key] = Mathf.Max(1, n - kv.Value / 2);
        return bill;
    }

    public static Dictionary<string, int> RepairBill(BuildPiece x)
    {
        var b = new Dictionary<string, int>();
        if (x.hp < 99.5f) foreach (var kv in BuildData.Cost(x.def, x.tier)) { int n = Mathf.FloorToInt(kv.Value * (100f - x.hp) / 200f); if (n > 0) b[kv.Key] = n; }
        return b;
    }

    /// <summary>Make a part (or its whole building) like new for half the missing share of its materials. Not undoable.</summary>
    public string Repair(int uid, bool whole, out int count)
    {
        count = 0; LastDetail = null;
        if (!Pieces.TryGetValue(uid, out var p)) return Fail("Aim at something you built");
        var bill = new Dictionary<string, int>(); var list = new List<BuildPiece>();
        foreach (var x in whole ? Connected(uid) : new List<BuildPiece> { p })
        {
            if (x.hp >= 99.5f) continue;
            list.Add(x);
            foreach (var kv in RepairBill(x)) { bill.TryGetValue(kv.Key, out int n); bill[kv.Key] = n + kv.Value; }
        }
        if (list.Count == 0) return Fail("Nothing to repair here");
        string miss = BuildWallet.Missing(bill);
        if (miss != null) return Fail("Not enough: {0}", miss);
        if (!BuildWallet.Pay(bill)) return Fail("Not enough: {0}", "");
        foreach (var x in list) { x.hp = 100f; Touched(x); }
        count = list.Count;
        return null;
    }

    public void Toggle(int uid) { if (Pieces.TryGetValue(uid, out var p) && (p.def.use == "door" || p.def.use == "gate")) { p.open = !p.open; Touched(p); } }

    /// <summary>A day of sun and wind: palm wears fastest, brick not at all. Never below 20 %, so nothing is ever lost.</summary>
    public int Weather(float factor)
    {
        int n = 0;
        foreach (var p in Pieces.Values)
        {
            if (!p.def.Tiered) continue;
            float w = BuildData.File.wear[Mathf.Clamp(p.tier, 0, BuildData.Tiers - 1)] * factor;
            if (w <= 0f || p.hp <= 20f) continue;
            p.hp = Mathf.Max(20f, p.hp - w); n++;
        }
        if (n > 0) Version++;
        return n;
    }

    public string Undo(string who) => Back(who, undo, redo, false);
    public string Redo(string who) => Back(who, redo, undo, true);

    private string Back(string who, Dictionary<string, List<Op>> from, Dictionary<string, List<Op>> to, bool forward)
    {
        LastDetail = null;
        if (!from.TryGetValue(who, out var l) || l.Count == 0) return Fail(forward ? "Nothing to redo" : "Nothing to undo");
        var op = l[l.Count - 1];
        var kill = forward ? op.removed : op.added; var make = forward ? op.added : op.removed;
        // another player may have changed these parts since: then this step can't be taken back
        var ids = new HashSet<int>();
        foreach (var p in kill) { if (!Pieces.ContainsKey(p.uid)) { l.RemoveAt(l.Count - 1); return Fail("That part has changed since"); } ids.Add(p.uid); }
        foreach (var p in make)
        {
            if (Pieces.ContainsKey(p.uid) && !ids.Contains(p.uid)) { l.RemoveAt(l.Count - 1); return Fail("That part has changed since"); }
            var near = Rent(); Near(p.pos, 5f, near); bool clash = false;
            foreach (var o in near) if (!ids.Contains(o.uid) && Clash(p, o)) clash = true;
            Return(near);
            if (clash) { l.RemoveAt(l.Count - 1); return Fail("Something is already built here"); }
        }
        // undo gives everything paid back and takes the refund again; redo the other way round
        var pay = forward ? op.paid : Share(op.back, op.refunded); var get = forward ? Share(op.back, op.refunded) : op.paid;
        string miss = BuildWallet.Missing(Less(pay, get));
        if (miss != null) return Fail("Not enough: {0}", miss);
        if (!BuildWallet.UsesItems)
        {   // riyals: net amount, rounded the same way as the original refund
            int net = (forward ? 1 : -1) * (BuildData.Riyals(op.paid) - Mathf.FloorToInt(BuildData.Riyals(op.back) * op.refunded + 0.001f));
            if (!BuildWallet.Free && EconomyManager.Instance != null)
            {
                if (net > EconomyManager.Instance.Money) return Fail("Not enough: {0}", Loc.Raw("SAR") + " " + EconomyManager.Instance.Money + "/" + net);
                using (Ledger.As(Ledger.Purchases)) EconomyManager.Instance.AddMoney(-net);
            }
        }
        else { BuildWallet.Refund(get, 1f); BuildWallet.Pay(pay); }
        l.RemoveAt(l.Count - 1);
        foreach (var p in kill) Drop(p.uid);
        foreach (var p in make) Insert(p);
        // whatever stood on the parts that went away since (own later steps are undone first, so this is rare)
        var fallen = new List<BuildPiece>();
        Resolve(fallen);
        foreach (var p in fallen) { BuildWallet.Refund(Bill(p.def, p.tier), RefundShare); Delete(p); }
        if (!to.TryGetValue(who, out var t)) to[who] = t = new List<Op>();
        t.Add(op);
        return null;
    }
    private static Dictionary<string, int> Share(Dictionary<string, int> b, float s) { var r = new Dictionary<string, int>(); foreach (var kv in b) { int n = Mathf.FloorToInt(kv.Value * s + 0.001f); if (n > 0) r[kv.Key] = n; } return r; }
    private static Dictionary<string, int> Less(Dictionary<string, int> a, Dictionary<string, int> b) { var r = new Dictionary<string, int>(); foreach (var kv in a) { b.TryGetValue(kv.Key, out int n); if (kv.Value > n) r[kv.Key] = kv.Value - n; } return r; }

    // ------------------------------------------------------------------ whole buildings

    /// <summary>The building a part belongs to: everything joined to it.</summary>
    public List<BuildPiece> Connected(int uid)
    {
        var r = new List<BuildPiece>();
        if (!Pieces.TryGetValue(uid, out var p)) return r;
        int mark = ++markNow;
        p.mark = mark; r.Add(p);
        var near = Rent();
        for (int i = 0; i < r.Count; i++)
        {
            near.Clear(); Near(r[i].pos, 4.5f, near);
            foreach (var o in near)
            {
                if (o.mark == mark) continue;
                bool side = o.def.type == PartClass.Foundation && r[i].def.type == PartClass.Foundation && (o.pos - r[i].pos).sqrMagnitude < 9.3f;
                bool run = o.def.type == PartClass.Fence && r[i].def.type == PartClass.Fence && FenceJoin(o, r[i]);
                if (!side && !run && !Holds(o, r[i]) && !Holds(r[i], o)) continue;
                o.mark = mark; r.Add(o);
            }
        }
        Return(near);
        return r;
    }
    private static bool FenceJoin(BuildPiece a, BuildPiece b)
    {
        for (int s = -1; s <= 1; s += 2) for (int t = -1; t <= 1; t += 2)
        {
            Vector3 d = a.World(new Vector3(1.5f * s, 0, 0)) - b.World(new Vector3(1.5f * t, 0, 0));
            if (d.x * d.x + d.z * d.z < 0.05f) return true;
        }
        return false;
    }

    /// <summary>Parts of a blueprint turned and moved to a place (foundations keep the drawing's heights, legs and fences follow this ground).</summary>
    public List<BuildPiece> Lay(List<BuildPiece> plan, Vector3 at, float yaw, float lift)
    {
        var r = new List<BuildPiece>(plan.Count);
        float up = float.MinValue; bool based = false;
        var pose = new BuildPiece { pos = new Vector3(at.x, 0f, at.z), yaw = yaw };
        foreach (var s in plan)
        {
            var p = s.Copy(); p.pos = pose.World(s.pos); p.yaw = Wrap(s.yaw + yaw); p.uid = 0; r.Add(p);
            if (p.def.type != PartClass.Foundation) continue;
            GroundRange(p, out _, out float max);
            up = Mathf.Max(up, max + 0.2f - p.pos.y); based = true;   // high enough for every floor to clear the ground
        }
        if (!based) up = Ground(at);
        for (int i = 0; i < r.Count; i++)
        {
            var p = r[i];
            p.pos.y = Mathf.Round((p.pos.y + up + lift) * 1000f) / 1000f;
            if (p.def.type == PartClass.Fence) p.pos.y = (Ground(p.World(new Vector3(-1.5f, 0, 0))) + Ground(p.World(new Vector3(1.5f, 0, 0)))) * 0.5f;
            else if (p.def.type == PartClass.Prop && plan[i].grounded) p.pos.y = Ground(p.pos);
            Fit(p);
        }
        return r;
    }

    /// <summary>Check a laid-out plan against the world as one step: null, or the first reason. Works on this site without keeping anything.</summary>
    public string CheckPlan(List<BuildPiece> parts, out string detail, bool world = true)
    {
        detail = null;
        if (parts.Count == 0) return "Not possible here";
        if (Pieces.Count + parts.Count > BuildData.File.maxParts) { detail = BuildData.File.maxParts.ToString(); return "Limit reached: {0} parts"; }
        var bill = PlanBill(parts);
        string miss = BuildWallet.Missing(bill);
        if (miss != null) { detail = miss; return "Not enough: {0}"; }
        // add them quietly in building order, checking each, then take them out again
        var keep = Changed; Changed = null; int uid = NextUid, version = Version;
        var added = new List<BuildPiece>(); string why = null;
        var left = new List<BuildPiece>(parts);
        left.Sort((a, b) => a.pos.y != b.pos.y ? a.pos.y.CompareTo(b.pos.y) : a.def.type.CompareTo(b.def.type));
        while (left.Count > 0 && why == null)
        {
            int before = left.Count; string first = null, firstDetail = null;
            for (int i = 0; i < left.Count; i++)
            {
                var p = left[i];
                string w = BlockReason(p, out string d, 0, world);
                if (w != null) { if (first == null) { first = w; firstDetail = d; } continue; }
                p.uid = 0; Insert(p); added.Add(p); left.RemoveAt(i--);
            }
            if (left.Count == before) { why = first; detail = firstDetail; }
        }
        foreach (var p in added) { Delete(p); p.uid = 0; }
        parts.Clear(); parts.AddRange(added); parts.AddRange(left);   // building order
        NextUid = uid; Version = version; Changed = keep;
        return why;
    }
    public static Dictionary<string, int> PlanBill(List<BuildPiece> parts) { var b = new Dictionary<string, int>(); foreach (var p in parts) AddBill(b, p.def, p.tier); return b; }

    public string PlacePlan(List<BuildPiece> parts, string who)
    {
        LastDetail = null;
        string why = CheckPlan(parts, out string detail);
        if (why != null) return Fail(why, detail);
        var op = new Op { paid = PlanBill(parts) };
        if (!BuildWallet.Pay(op.paid)) return Fail("Not enough: {0}", "");
        foreach (var p in parts) { p.uid = 0; p.owner = who; p.hp = 100f; Insert(p); op.added.Add(p); }
        Resolve(null);
        Record(who, op);
        return null;
    }
}
