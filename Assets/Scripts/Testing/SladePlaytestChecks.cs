#if UNITY_5_3_OR_NEWER
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>Automatic checks of the robot playtester: pictures, UI text, materials, objects on the ground, the player. Suspects, not verdicts: look at the picture.</summary>
public partial class SladePlaytest
{
    // ------------------------------------------------------------------ picture

    private float lastBrightness;
    private void CheckPicture(Texture2D tex)
    {
        double sum = 0;
        var px = tex.GetPixels32();
        int pink = 0, black = 0, white = 0, n = 0;
        for (int i = 0; i < px.Length; i += 7)
        {
            var c = px[i]; n++; sum += c.r + c.g + c.b;
            if (c.r > 200 && c.b > 200 && c.g < 60) pink++;
            if (c.r < 6 && c.g < 6 && c.b < 6) black++;
            if (c.r > 250 && c.g > 250 && c.b > 250) white++;
        }
        lastBrightness = n > 0 ? (float)(sum / n / 3.0) : 0f;
        if (pink > n / 500) AddIssue("pink", "pink pixels " + (100f * pink / n).ToString("F1") + "% in " + lastShot);
        if (black > n * 9 / 10) AddIssue("black-picture", (100f * black / n).ToString("F0") + "% black in " + lastShot);
        if (white > n / 2) AddIssue("white-picture", (100f * white / n).ToString("F0") + "% white in " + lastShot);
        // A picture that is mostly one flat colour is a broken 3D view (white after loading passed every other check). Behind a menu the
        // broken view is a flat light grey, so a bright flat half is wrong there too.
        var bins = new Dictionary<int, int>(); int top = 0, topKey = 0;
        for (int i = 0; i < px.Length; i += 7) { var c = px[i]; int k = (c.r >> 4) << 8 | (c.g >> 4) << 4 | (c.b >> 4); int v; bins.TryGetValue(k, out v); bins[k] = ++v; if (v > top) { top = v; topKey = k; } }
        lastFlat = n > 0 ? (float)top / n : 0f;
        int bright = Mathf.Min(topKey >> 8, Mathf.Min(topKey >> 4 & 15, topKey & 15)) * 16;
        bool film = CutsceneDirector.Busy;   // black bars and fades
        if (!LoadingScreen.Visible && !film && (lastFlat > 0.8f || (lastFlat > 0.45f && bright >= 160)))
            AddIssue("flat-picture", (100f * lastFlat).ToString("F0") + "% one colour in " + lastShot);
    }
    private float lastFlat;

    /// <summary>Is the player's eye inside something, or is the view filled by something right in front of it?</summary>
    private void CheckView()
    {
        var cam = Camera.main; if (cam == null || !cam.isActiveAndEnabled || GameMenu.IsOpen || UiOpen || CutsceneDirector.Busy) return;
        string what = Blocked(cam, 0.45f, 0.7f); if (what != null) AddIssue("camera-inside", "the player's view is filled by " + what + " in " + lastShot);
    }
    private readonly HashSet<string> visibleDone = new HashSet<string>();
    /// <summary>A thing with an [E] prompt that nobody can see is a trap (the well's prompt was shown over empty sand).</summary>
    private void CheckVisible(Component target, string name)
    {
        if (target == null || target is FarmFieldObject || !visibleDone.Add(name)) return;
        var b = new System.Text.StringBuilder(); int shown = 0;
        foreach (var r in target.GetComponentsInChildren<Renderer>(true))
        {
            var mf = r.GetComponent<MeshFilter>(); int v = mf != null ? (mf.sharedMesh != null ? mf.sharedMesh.vertexCount : 0) : r is SkinnedMeshRenderer ? 1 : 0;
            bool on = r.enabled && r.gameObject.activeInHierarchy && !r.forceRenderingOff && v > 0; if (on) shown++;
            if (b.Length < 500) b.Append(" | " + r.name + (on ? "" : " OFF") + " " + v + " verts, size " + V(r.bounds.size) + " at " + V(r.bounds.center) + ", seen " + r.isVisible + ", " + (r.sharedMaterial != null ? r.sharedMaterial.name + " [" + r.sharedMaterial.shader.name + "]" : "no material"));
        }
        if (Vehicle.Current == null) Note(name + " at " + V(target.transform.position) + ", player eye " + (Camera.main != null ? V(Camera.main.transform.position) + " looks " + V(Camera.main.transform.forward) : "") + ": " + shown + " visible parts" + b);
        if (shown == 0) AddIssue("invisible", name + " has a prompt but nothing to see at " + V(target.transform.position));
    }
    /// <summary>A film shot must show its subject: not a wall or a pane right in front of the lens.</summary>
    private void CheckFilmShot(Camera cam, string name)
    {
        if (cam == null) return;
        string what = Blocked(cam, 2.2f, 0.4f); if (what != null) AddIssue("film-blocked", name + " is filled by " + what + " in " + lastShot);
    }
    /// <summary>Name of what covers more than share of the view nearer than metres, or what the camera is inside of; null when free.</summary>
    private string Blocked(Camera cam, float metres, float share)
    {
        var body = Body; int near = 0; string name = null; var hits = new Collider[8];
        int n = Physics.OverlapSphereNonAlloc(cam.transform.position, 0.08f, hits, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if ((body == null || !hits[i].transform.IsChildOf(body)) && !(hits[i] is TerrainCollider)) return "being inside " + PathOf(hits[i].transform);
        for (int y = 0; y < 7; y++)
            for (int x = 0; x < 9; x++)
            {
                RaycastHit h; var ray = cam.ViewportPointToRay(new Vector3((x + 0.5f) / 9f, (y + 0.5f) / 7f, 0f));
                if (!Physics.Raycast(ray, out h, metres, ~0, QueryTriggerInteraction.Ignore) || (body != null && h.transform.IsChildOf(body))) continue;
                near++; name = PathOf(h.transform);
            }
        return near > 63 * share ? name + " (" + (near * 100 / 63) + "% of the view nearer than " + metres + " m)" : null;
    }

    // ------------------------------------------------------------------ UI

    private struct Seen { public TMP_Text t; public Rect r; public Canvas c; }
    private readonly Vector3[] corners = new Vector3[4];

    private static string PathOf(Transform t)
    {
        string s = t.name; int n = 0;
        while (t.parent != null && n++ < 3) { t = t.parent; s = t.name + "/" + s; }
        return s;
    }
    private static string Snip(string s)
    {
        s = System.Text.RegularExpressions.Regex.Replace(s ?? "", "<[^>]+>", "").Replace('\n', ' ').Trim();
        return s.Length > 48 ? s.Substring(0, 48) + "..." : s;
    }

    private void CheckUi()
    {
        var seen = new List<Seen>();
        foreach (var t in FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None))
        {
            if (!t.isActiveAndEnabled || string.IsNullOrEmpty(t.text) || t.canvas == null || !t.canvas.enabled) continue;
            var root = t.canvas.rootCanvas;
            if (root == null || root.renderMode == RenderMode.WorldSpace || t.canvasRenderer.GetInheritedAlpha() * t.color.a < 0.15f || t.canvasRenderer.cull) continue;
            var b = t.textBounds;
            if (b.size.x < 1f || b.size.y < 1f || b.size.x > 100000f) continue;
            Rect r = ScreenRect(t.transform, b.min, b.max, root);
            string id = Snip(t.text) + " (" + PathOf(t.transform) + ")";
            if (Loc.IsArabic && System.Text.RegularExpressions.Regex.IsMatch(System.Text.RegularExpressions.Regex.Replace(t.text, "<[^>]+>|\\b(WASD|Alt|Esc|Enter|Space|Shift|Ctrl|Delete|Backspace|Page|Down|PgUp|PgDn|Plus|Minus|Slash|GPS|CVT|NPK|LAN|UDP|Netcode|Kenney|kenney|Quaternius|CDmir|opengameart|org|SIL|Unity|English|VSync|Tab)\\b", ""), "[A-Za-z]{3,}")) AddIssue("not-translated", id);
            if (r.xMin < -4f || r.yMin < -4f || r.xMax > Screen.width + 4f || r.yMax > Screen.height + 4f)
                AddIssue("ui-off-screen", id + " x " + r.xMin.ToString("F0") + ".." + r.xMax.ToString("F0") + " y " + r.yMin.ToString("F0") + ".." + r.yMax.ToString("F0") + " of " + Screen.width + "x" + Screen.height);
            if (t.isTextTruncated || (t.overflowMode != TextOverflowModes.Overflow && t.isTextOverflowing)) AddIssue("ui-truncated", id);
            else
            {
                var rect = t.rectTransform.rect;
                if (b.size.y > rect.height + 6f && rect.height > 1f) AddIssue("ui-text-taller-than-box", id + " text " + b.size.y.ToString("F0") + " box " + rect.height.ToString("F0"));
                if (b.size.x > rect.width + 6f && rect.width > 1f) AddIssue("ui-text-wider-than-box", id + " text " + b.size.x.ToString("F0") + " box " + rect.width.ToString("F0"));
            }
            float px = t.fontSize * t.transform.lossyScale.y * (720f / Screen.height);
            if (root.renderMode == RenderMode.ScreenSpaceOverlay && px < 10.5f) AddIssue("ui-tiny-text", id + " " + px.ToString("F1") + " px at 720p");
            seen.Add(new Seen { t = t, r = r, c = root });
        }
        for (int i = 0; i < seen.Count; i++)
            for (int j = i + 1; j < seen.Count; j++)
            {
                var a = seen[i]; var b = seen[j];
                if (a.c != b.c && (a.c.sortingOrder != b.c.sortingOrder)) continue;   // a panel above another one hides it on purpose
                float w = Mathf.Min(a.r.xMax, b.r.xMax) - Mathf.Max(a.r.xMin, b.r.xMin), h = Mathf.Min(a.r.yMax, b.r.yMax) - Mathf.Max(a.r.yMin, b.r.yMin);
                if (w < 4f || h < 4f) continue;
                float small = Mathf.Min(a.r.width * a.r.height, b.r.width * b.r.height);
                if (w * h > small * 0.25f) AddIssue("ui-overlap", Snip(a.t.text) + " (" + PathOf(a.t.transform) + ") x " + Snip(b.t.text) + " (" + PathOf(b.t.transform) + ")");
            }
    }

    private static Rect ScreenRect(Transform t, Vector3 min, Vector3 max, Canvas root)
    {
        Vector2 lo = new Vector2(float.MaxValue, float.MaxValue), hi = -lo;
        var cam = root.renderMode == RenderMode.ScreenSpaceCamera ? root.worldCamera : null;
        for (int i = 0; i < 4; i++)
        {
            Vector2 p = RectTransformUtility.WorldToScreenPoint(cam, t.TransformPoint(new Vector3(i % 2 == 0 ? min.x : max.x, i < 2 ? min.y : max.y, 0f)));
            lo = Vector2.Min(lo, p); hi = Vector2.Max(hi, p);
        }
        return Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y);
    }

    // ------------------------------------------------------------------ player

    private void CheckPlayer()
    {
        var p = Body;
        if (p == null) return;
        Vector3 v = p.position;
        if (float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z)) { AddIssue("nan", "position of " + p.name); return; }
        float g;
        if (TerrainHeight(v, out g) && v.y < g - 1.5f) AddIssue("fell-through", p.name + " is " + (g - v.y).ToString("F1") + " m under the terrain at " + V(v));
    }

    private static string V(Vector3 v) => "(" + v.x.ToString("F1") + ", " + v.y.ToString("F1") + ", " + v.z.ToString("F1") + ")";

    private static bool TerrainHeight(Vector3 p, out float y)
    {
        y = 0f;
        foreach (var t in Terrain.activeTerrains)
        {
            if (t == null || t.terrainData == null) continue;
            Vector3 l = p - t.transform.position; var s = t.terrainData.size;
            if (l.x < 0f || l.z < 0f || l.x > s.x || l.z > s.z) continue;
            y = t.SampleHeight(p) + t.transform.position.y;
            return true;
        }
        return false;
    }

    // ------------------------------------------------------------------ world

    /// <summary>Missing materials / pink shaders everywhere; objects hanging above or sunk under what is below them near a point.</summary>
    private void CheckWorld(Vector3 centre, float radius, string where)
    {
        int pink = 0, floating = 0, sunk = 0, checkedN = 0;
        var roots = new Dictionary<Transform, Bounds>();
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
            if (r.GetComponent<TMP_Text>() != null) continue;
            foreach (var m in r.sharedMaterials)
            {
                string bad = m == null ? "no material" : m.shader == null ? "no shader" : m.shader.name.Contains("InternalError") ? "error shader" : !m.shader.isSupported ? "unsupported " + m.shader.name
                    : m.shader.name.StartsWith("Universal Render Pipeline") ? "URP shader " + m.shader.name : null;
                if (bad == null) continue;
                pink++; AddIssue("material", bad + ": " + PathOf(r.transform) + (m != null ? " [" + m.name + "]" : ""));
                break;
            }
            Vector3 d = r.bounds.center - centre; d.y = 0f;
            if (d.magnitude > radius) continue;
            var root = PropRoot(r.transform);
            Bounds b;
            if (roots.TryGetValue(root, out b)) { b.Encapsulate(r.bounds); roots[root] = b; } else roots[root] = r.bounds;
        }
        foreach (var t in Terrain.activeTerrains)
        {
            var m = t.materialTemplate;
            string bad = m == null ? "no material" : m.shader == null ? "no shader" : !m.shader.isSupported || m.shader.name.Contains("InternalError") ? "bad shader " + m.shader.name : null;
            if (bad != null) { pink++; AddIssue("terrain-material", bad + " on terrain " + t.name + (m != null ? " [" + m.name + "]" : "")); }
        }
        var hits = new RaycastHit[24];
        foreach (var kv in roots)
        {
            var b = kv.Value;
            if (b.size.x > 25f || b.size.z > 25f || b.size.y > 20f || b.size.y < 0.15f) continue;   // terrain pieces, decals, whole buildings
            float ground;
            if (!TerrainHeight(b.center, out ground)) continue;
            checkedN++;
            // the highest surface under the object that is not the object itself
            int n = Physics.RaycastNonAlloc(new Vector3(b.center.x, b.max.y + 0.2f, b.center.z), Vector3.down, hits, b.size.y + 60f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (!hits[i].transform.IsChildOf(kv.Key) && hits[i].point.y > ground && hits[i].point.y < b.min.y + 0.6f) ground = hits[i].point.y;
            float gap = b.min.y - ground;
            if (gap > 0.35f && gap < 40f) { floating++; if (floating <= 25) AddIssue("floating", where + ": " + PathOf(kv.Key) + " hangs " + gap.ToString("F2") + " m above the ground at " + V(b.center)); }
            else if (b.max.y < ground - 0.05f) { sunk++; if (sunk <= 25) AddIssue("under-ground", where + ": " + PathOf(kv.Key) + " is " + (ground - b.max.y).ToString("F2") + " m under the ground at " + V(b.center)); }
        }
        Note(where + ": " + checkedN + " objects checked, " + floating + " floating, " + sunk + " under the ground, " + pink + " bad materials (suspects)");
    }

    /// <summary>The whole prop a renderer belongs to: up to the last parent that is still prop sized (LODGroup, Interactable, Rigidbody or 3 levels).</summary>
    private static Transform PropRoot(Transform t)
    {
        var lod = t.GetComponentInParent<LODGroup>(); if (lod != null) t = lod.transform;
        var ia = t.GetComponentInParent<Interactable>(); if (ia != null) t = ia.transform;
        var an = t.GetComponentInParent<Animator>(); if (an != null) t = an.transform;
        for (int i = 0; i < 6 && t.parent != null; i++)
        {
            var p = t.parent;
            if (p.childCount > 40 || p.parent == null) break;
            Vector3 s = p.position - t.position; s.y = 0f;
            if (s.magnitude > 6f) break;
            t = p;
        }
        return t;
    }
}
#endif
