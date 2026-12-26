#if MAZRAA_URP
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Draw-call budget: meshes that would cover only a few pixels are not drawn (Renderer.forceRenderingOff, which no game
/// code uses, so visibility rules elsewhere are untouched). A slice of the list is checked per frame. LOD groups cull
/// themselves; skinned people and animals are left alone (cheap to miss, ugly to pop).
/// </summary>
public class MobileCuller : MonoBehaviour
{
    private const int PerFrame = 250;
    private struct Item { public MeshRenderer r; public Vector3 center; public float size; public bool moves, off; }
    private readonly List<Item> items = new List<Item>();
    private int cursor;
    private float refresh;
    public int Culled { get; private set; }

    private void Collect()
    {
        for (int i = 0; i < items.Count; i++) if (items[i].off && items[i].r != null) items[i].r.forceRenderingOff = false;
        items.Clear(); Culled = 0; cursor = 0;
        var inLod = new HashSet<Renderer>();
        foreach (var g in FindObjectsByType<LODGroup>(FindObjectsSortMode.None)) foreach (var l in g.GetLODs()) if (l.renderers != null) foreach (var r in l.renderers) if (r != null) inLod.Add(r);
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (inLod.Contains(r)) continue;
            var b = r.bounds;
            float size = b.size.magnitude;
            if (size > 25f) continue;   // ground, roads, big buildings
            if (size < 1.2f && r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.On) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // every caster is drawn twice
            items.Add(new Item { r = r, center = b.center, size = size, moves = r.GetComponentInParent<Rigidbody>() != null || r.GetComponentInParent<Vehicle>() != null });
        }
    }

    /// <summary>The camera on screen (films and the title use their own, untagged ones).</summary>
    private static Camera View()
    {
        Camera best = null;
        foreach (var c in Camera.allCameras) if (c.targetTexture == null && !c.orthographic && (best == null || c.depth > best.depth)) best = c;
        return best;
    }

    private void LateUpdate()
    {
        refresh -= Time.unscaledDeltaTime;
        if (refresh <= 0f) { refresh = 20f; Collect(); }
        var cam = View();
        if (cam == null || items.Count == 0) return;
        Vector3 at = cam.transform.position;
        float min = MobileTier.Limits.minScreenSize * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 2f;
        int n = Mathf.Min(PerFrame, items.Count);
        for (int k = 0; k < n; k++)
        {
            if (cursor >= items.Count) cursor = 0;
            var it = items[cursor];
            if (it.r != null)
            {
                if (it.moves) it.center = it.r.bounds.center;
                float limit = it.size / min;
                if (it.off) limit *= 0.92f;   // comes back a little closer than it left: no flicker at the edge
                bool off = (it.center - at).sqrMagnitude > limit * limit;
                if (off != it.off) { it.r.forceRenderingOff = off; it.off = off; Culled += off ? 1 : -1; }
                items[cursor] = it;
            }
            cursor++;
        }
    }

    private void OnDisable() { foreach (var it in items) if (it.off && it.r != null) it.r.forceRenderingOff = false; items.Clear(); }
}
#endif
