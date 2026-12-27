using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Look at a tree and read what it is: one short line where the [E] prompts stand (never instead of one), the name people use on this map
/// and one small fact. The name comes from the model that is really there, so nothing is called what it does not look like.
/// </summary>
[MazraaSystem(76)]
public class TreeNames : MonoBehaviour
{
    public const float Reach = 14f, Every = 0.15f;
    public static TreeNames Instance { get; private set; }

    private static readonly Dictionary<string, string> lines = new Dictionary<string, string>
    {
        { "DatePalm", "Date palm · there are male and female palms" }, { "Acacia", "Talh acacia · long white thorns" }, { "Sidr", "Sidr · bees love it" },
        { "Athel", "Athel · stops the wind" }, { "Ghada", "Ghada · its embers last long" }, { "Rimth", "Rimth · camels graze on it" }, { "Arfaj", "Arfaj · yellow flowers in spring" },
        { "Eucalyptus", "River red gum · came from Australia" }, { "Casuarina", "Casuarina · a row of them stops the wind" }, { "Willow", "Willow · likes wet feet" },
        { "Mulberry", "Mulberry · silkworms eat its leaves" }, { "Sycamore", "Sycamore fig · the tree of the pharaohs" }, { "Mango", "Mango · fruit in summer" },
        { "Citrus", "Citrus · its blossom smells sweet" }, { "Banana", "Banana · a giant herb, not a tree" }, { "Tarfa", "Tamarisk · does not mind salt" },
    };
    public static bool Known(string kind) => kind != null && lines.ContainsKey(kind);
    public static IEnumerable<string> Kinds => lines.Keys;
    /// <summary>English key of the line of a kind (Data/Loc), or null.</summary>
    public static string Key(string kind) => Known(kind) ? lines[kind] : null;

    /// <summary>The tree under the crosshair now (kind), or null.</summary>
    public string Seen { get; private set; }
    public static string Line => Instance != null && Instance.Seen != null ? UiText.T(lines[Instance.Seen]) : null;

    private float timer;
    private void Awake() => Instance = this;
    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void Update()
    {
        if (!TreeMark.Index(250)) return;   // a new world's trees are filed over a few frames
        if ((timer -= Time.unscaledDeltaTime) > 0f) return; timer = Every;
        var cam = Vehicle.Current == null && InteractionController.CurrentPrompt == null && Time.timeScale > 0f && !BuildMode.IsOpen && (UIManager.Instance == null || !UIManager.Instance.IsUIOpened) ? Camera.main : null;
        Seen = cam != null ? Find(cam.ViewportPointToRay(new Vector3(0.5f, 0.5f))) : null;
    }

    private static readonly List<TreeMark> near = new List<TreeMark>();

    /// <summary>The nearest named tree on a ray, with nothing solid before it.</summary>
    public static string Find(Ray ray)
    {
        string best = null; float at = Reach + 1f;
        TreeMark.Index(int.MaxValue); TreeMark.Near(ray.origin, 22f, near);
        for (int i = 0; i < near.Count; i++)
        {
            var t = near[i]; Vector3 p = t.transform.position; float dx = p.x - ray.origin.x, dz = p.z - ray.origin.z; if (dx * dx + dz * dz > 22f * 22f) continue;
            float d = Hit(ray, p, t.Size.x, t.Size.y); if (d >= 0f && d < at) { at = d; best = t.species; }
        }
        if (GroundCover.Instance != null) { float d; string s = GroundCover.Instance.Bush(ray, at, out d); if (s != null) { best = s; at = d; } }   // the small bushes that are only drawn (instanced)
        if (best == null) return null;
        RaycastHit h; return Physics.Raycast(ray.origin, ray.direction, out h, at, ~((1 << 8) | (1 << 7) | (1 << 6)), QueryTriggerInteraction.Ignore) && h.distance < at - 0.6f ? null : best;
    }

    /// <summary>Where a ray meets a tree (m), -1: it does not. Below a third of its height only the trunk counts, above that the crown; low shrubs are all crown.</summary>
    public static float Hit(Ray ray, Vector3 foot, float height, float radius)
    {
        bool shrub = height < 2.6f;
        // most trees are nowhere near the line of sight: seen from above, the ray passes them by
        float ox = foot.x - ray.origin.x, oz = foot.z - ray.origin.z, vx = ray.direction.x, vz = ray.direction.z, len = vx * vx + vz * vz, wide = Mathf.Max(0.45f, radius * 0.8f);
        float along = len > 1e-6f ? Mathf.Clamp((ox * vx + oz * vz) / len, 0f, Reach) : 0f, mx = ox - vx * along, mz = oz - vz * along;
        if (mx * mx + mz * mz >= wide * wide) return -1f;
        for (float d = 0.4f; d <= Reach; d += 0.3f)
        {
            Vector3 q = ray.origin + ray.direction * d; float y = q.y - foot.y; if (y < 0f || y > height) continue;
            float dx = q.x - foot.x, dz = q.z - foot.z, r = shrub || y > height * 0.35f ? radius * 0.8f : 0.45f; if (dx * dx + dz * dz < r * r) return d;
        }
        return -1f;
    }
}
