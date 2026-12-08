using UnityEngine;

/// <summary>
/// One place that answers "where is the ground here?" for everything the game spawns into the world (props, models,
/// trees, crops, signs, billboards). Order: the terrain whose rectangle holds (x, z) (scene terrain or any open-world
/// tile; never just Terrain.activeTerrain, which is an arbitrary tile once the open world exists), then a downward ray
/// from high above against the ground layers, then 0. Snap() moves an object so the bottom of its renderers
/// (bounds.min.y) sits on that ground, optionally tilted to the slope.
/// </summary>
public static class GroundSnap
{
    /// <summary>Ray start above the point / ray length (the open world spans about -30..+140 m around its base).</summary>
    public const float RayTop = 1500f, RayLength = 3000f;
    /// <summary>A prop's bottom counts as "on the ground" within this distance (tests).</summary>
    public const float Tolerance = 0.25f;

    private static Terrain[] cache;
    private static int cacheFrame = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Invalidate();

    /// <summary>Forget the terrain list (call after creating or destroying terrains within a frame).</summary>
    public static void Invalidate() { cache = null; cacheFrame = -1; }

    private static Terrain[] Terrains()
    {
        int f = Time.frameCount;
        if (cache == null || f != cacheFrame) { cache = Terrain.activeTerrains ?? new Terrain[0]; cacheFrame = f; }
        return cache;
    }

    /// <summary>The terrain whose rectangle holds (x, z), null if none.</summary>
    public static Terrain TerrainAt(Vector3 p)
    {
        foreach (var t in Terrains())
        {
            if (t == null || t.terrainData == null || !t.isActiveAndEnabled) continue;
            Vector3 o = t.transform.position, s = t.terrainData.size;
            if (p.x >= o.x && p.x <= o.x + s.x && p.z >= o.z && p.z <= o.z + s.z) return t;
        }
        return null;
    }

    /// <summary>Height of the terrain under (x, z) as drawn (false when no terrain is there).</summary>
    public static bool TryTerrainY(Vector3 p, out float y)
    {
        var t = TerrainAt(p);
        if (t == null) { y = 0f; return false; }
        y = t.SampleHeight(p) + t.transform.position.y;
        return true;
    }

    /// <summary>Ground layers straight down from high above (x, z).</summary>
    public static bool TryRaycastY(Vector3 p, out float y)
    {
        if (Physics.Raycast(new Vector3(p.x, Mathf.Max(p.y, 0f) + RayTop, p.z), Vector3.down, out RaycastHit hit, RayLength, Build.GroundMask, QueryTriggerInteraction.Ignore))
        { y = hit.point.y; return true; }
        y = 0f;
        return false;
    }

    /// <summary>Ground height at (x, z): terrain, else ground raycast, else 0.</summary>
    public static float GroundY(Vector3 p)
    {
        if (TryTerrainY(p, out float y)) return y;
        if (TryRaycastY(p, out y)) return y;
        return 0f;
    }

    /// <summary>Lowest ground under a round footprint (centre + 8 points on the rim): a trunk or a wall never floats on a slope.</summary>
    public static float GroundY(Vector3 p, float radius)
    {
        float y = GroundY(p);
        if (radius <= 0.01f) return y;
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI * 0.25f;
            y = Mathf.Min(y, GroundY(new Vector3(p.x + Mathf.Sin(a) * radius, p.y, p.z + Mathf.Cos(a) * radius)));
        }
        return y;
    }

    public static Vector3 OnGround(Vector3 p, float lift = 0f) => new Vector3(p.x, GroundY(p) + lift, p.z);
    public static Vector3 OnGround(Vector3 p, float radius, float lift) => new Vector3(p.x, GroundY(p, radius) + lift, p.z);

    /// <summary>Ground normal from the heights around p (central differences).</summary>
    public static Vector3 Normal(Vector3 p, float step = 0.75f)
    {
        float hx = GroundY(p + new Vector3(step, 0f, 0f)) - GroundY(p - new Vector3(step, 0f, 0f));
        float hz = GroundY(p + new Vector3(0f, 0f, step)) - GroundY(p - new Vector3(0f, 0f, step));
        var n = new Vector3(-hx, 2f * step, -hz);
        return n.sqrMagnitude > 1e-8f ? n.normalized : Vector3.up;
    }

    /// <summary>World bounds of the visible renderers under go (text and particles left out). False when there are none.</summary>
    public static bool RenderBounds(GameObject go, out Bounds b)
    {
        b = default;
        if (go == null) return false;
        bool any = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>(false))
        {
            if (r == null || !r.enabled || r is ParticleSystemRenderer || r.GetComponent<TMPro.TMP_Text>() != null) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        return any;
    }

    /// <summary>
    /// Put go on the ground: its lowest rendered point sits sink metres into the lowest ground under its footprint
    /// (no floating corner on a slope). alignToSlope tilts it to the ground normal first (at most maxTilt degrees, crops,
    /// small props; not buildings). Objects without renderers get their pivot on the ground. Returns the vertical move.
    /// </summary>
    public static float Snap(GameObject go, float sink = 0.02f, bool alignToSlope = false, float maxTilt = 20f)
    {
        if (go == null) return 0f;
        var tr = go.transform;
        if (alignToSlope)
        {
            Vector3 n = Normal(tr.position);
            float ang = Vector3.Angle(Vector3.up, n);
            if (ang > 0.01f)
            {
                Vector3 axis = Vector3.Cross(Vector3.up, n).normalized;
                Vector3 fwd = Quaternion.Euler(0f, tr.eulerAngles.y, 0f) * Vector3.forward;
                tr.rotation = Quaternion.AngleAxis(Mathf.Min(ang, maxTilt), axis) * Quaternion.LookRotation(fwd);
            }
        }
        float move;
        if (RenderBounds(go, out Bounds b))
        {
            float radius = Mathf.Min(Mathf.Max(b.size.x, b.size.z) * 0.3f, 6f);
            Vector3 c = new Vector3(b.center.x, b.min.y, b.center.z);
            move = GroundY(c, radius) - sink - b.min.y;
        }
        else move = GroundY(tr.position) - tr.position.y;
        tr.position += new Vector3(0f, move, 0f);
        return move;
    }

    /// <summary>Gap between go's rendered bottom and the ground under its centre (+ floats, - sunk). 0 without renderers.</summary>
    public static float BottomGap(GameObject go)
    {
        if (!RenderBounds(go, out Bounds b)) return go != null ? go.transform.position.y - GroundY(go.transform.position) : 0f;
        return b.min.y - GroundY(new Vector3(b.center.x, b.min.y, b.center.z));
    }
}
