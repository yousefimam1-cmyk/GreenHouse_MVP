using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Helpers for building simple runtime geometry (placeholder models until real CC0 models are imported)
/// and for finding the ground. If a prefab exists at Resources/Models/&lt;name&gt; it is used instead.
/// </summary>
public static class Build
{
    private static Shader litShader;
    private static readonly Dictionary<MatKey, Material> cache = new Dictionary<MatKey, Material>();

    /// <summary>Layers to ignore when looking for the ground (Outline, Interactable, Player, Ignore Raycast).</summary>
    public const int NotGroundMask = (1 << 2) | (1 << 6) | (1 << 7) | (1 << 8);
    public static int GroundMask => ~NotGroundMask;

    // The key was a text made of hex colours: 2.9 KB of garbage per vehicle and frame, because lamps ask for their material every frame.
    private struct MatKey : System.IEquatable<MatKey>
    {
        public Color c, e; public float smooth, metal; public bool lit;
        public bool Equals(MatKey o) => c.r == o.c.r && c.g == o.c.g && c.b == o.c.b && c.a == o.c.a && e.r == o.e.r && e.g == o.e.g && e.b == o.e.b && smooth == o.smooth && metal == o.metal && lit == o.lit;
        public override bool Equals(object o) => o is MatKey k && Equals(k);
        public override int GetHashCode() => ((((c.r.GetHashCode() * 31 + c.g.GetHashCode()) * 31 + c.b.GetHashCode()) * 31 + c.a.GetHashCode()) * 31 + smooth.GetHashCode()) * 31 + metal.GetHashCode() + (lit ? e.r.GetHashCode() * 7 + e.g.GetHashCode() : 0);
    }

    public static Material Mat(Color c, float smooth = 0.25f, float metal = 0f, Color? emission = null)
    {
        var key = new MatKey { c = c, e = emission ?? default, smooth = smooth, metal = metal, lit = emission.HasValue };
        if (cache.TryGetValue(key, out var m) && m != null) return m;
        if (metal < 0.3f && smooth <= 0.5f) smooth *= 0.5f;   // painted wood, plaster and cloth are matte: the default sheen read as plastic
        if (litShader == null) litShader = Rp.Lit();   // HDRP/Lit (falls back to URP/Lit, then Standard)
        m = new Material(litShader);
        Rp.SetColor(m, c);
        Rp.SetSmoothness(m, smooth);
        Rp.SetMetallic(m, metal);
        if (emission.HasValue) Rp.SetEmission(m, emission.Value);
        cache[key] = m;
        return m;
    }

    /// <summary>A primitive part without a collider.</summary>
    public static GameObject Part(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale, Material mat, string name = null, Vector3? euler = null)
    {
        var go = GameObject.CreatePrimitive(type);
        if (name != null) go.name = name;
        var col = go.GetComponent<Collider>();
        if (col != null) Object.Destroy(col);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        if (euler.HasValue) go.transform.localEulerAngles = euler.Value;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        if (type == PrimitiveType.Cube)
        {
            var soft = SoftBox.Cube(parent != null ? Vector3.Scale(scale, parent.lossyScale) : scale);
            var mf = go.GetComponent<MeshFilter>(); if (soft != null && mf != null) mf.sharedMesh = soft;
        }
        return go;
    }

    /// <summary>Instantiate Resources/Models/name if it exists, else null.</summary>
    public static GameObject TryModel(string name, Transform parent) => TryModel(name, parent, 0f, 0f);

    /// <summary>
    /// Replace materials that HDRP cannot draw (built-in Standard / Legacy / URP shaders, missing or error shaders: they render
    /// bright pink) with HDRP/Lit materials of the same colour and texture. Replacements are cached per source material,
    /// so many copies of a model share one material (low RAM, batching).
    /// </summary>
    public static void FixPinkMaterials(GameObject go)
    {
        if (go == null) return;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            if (mats == null) continue;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (!NeedsFix(m)) continue;
                Material fix;
                if (m == null || !fixedMats.TryGetValue(m, out fix))
                {
                    Color c = m != null && m.HasProperty("_Color") ? m.color : MissingMaterialColor;
                    fix = Mat(c, 0.3f);
                    if (m != null && m.mainTexture != null) { fix = new Material(fix) { name = m.name + " (lit)" }; Rp.SetBaseMap(fix, m.mainTexture); }
                    else if (m != null && VehicleSkin.IsOurs(m.name)) fix = new Material(fix) { name = m.name };   // the name says which skin it gets
                    if (m != null) fixedMats[m] = fix;
                }
                mats[i] = fix;
                changed = true;
            }
            if (changed) r.sharedMaterials = mats;
        }
    }

    /// <summary>Colour used when a model's material is missing entirely (set by the caller before TryModel).</summary>
    public static Color MissingMaterialColor = new Color(0.6f, 0.6f, 0.6f);

    private static readonly System.Collections.Generic.Dictionary<Material, Material> fixedMats = new System.Collections.Generic.Dictionary<Material, Material>();

    private static bool NeedsFix(Material m)
    {
        if (m == null) return true;
        var sh = m.shader;
        if (sh == null || !sh.isSupported) return true;
        string n = sh.name ?? "";
        return n == "Hidden/InternalErrorShader" || n == "Standard" || n.StartsWith("Standard (") || n.StartsWith("Legacy Shaders/")
            || n.StartsWith("Mobile/") || n.StartsWith("Unlit/") || n.StartsWith("Autodesk Interactive")
            || n.StartsWith("Universal Render Pipeline/");
    }

    /// <summary>
    /// Instantiate Resources/Models/name, scaled so its longest horizontal side is fitSize (0 = keep scale),
    /// centred on the parent and with its lowest point at bottomY (parent space). Works whatever units the FBX uses.
    /// </summary>
    public static GameObject TryModel(string name, Transform parent, float fitSize, float bottomY) => TryModel(name, parent, fitSize, bottomY, false);

    /// <summary>Same, but scales so the model is fitSize tall (characters).</summary>
    public static GameObject TryModelHeight(string name, Transform parent, float height) => TryModel(name, parent, height, 0f, true);

    public static GameObject TryModel(string name, Transform parent, float fitSize, float bottomY, bool fitByHeight)
    {
        if (fitByHeight && name.StartsWith("Characters/") && parent != null) { var person = People.Create(name, parent, fitSize); if (person != null) return person; }   // the new people; the old models below stay as the fallback
        // our model catalog (Resources/Models/catalog.json: CC0 placeholder packs in Assets/ThirdParty), then Resources/Models
        var prefab = ModelCatalog.Load(name, out var entry);
        if (prefab == null) return null;
        var go = Object.Instantiate(prefab, parent, false);
        go.name = name;
        if (entry != null)
        {
            if (Mathf.Abs(entry.yaw) > 0.01f) go.transform.localRotation = Quaternion.Euler(0f, entry.yaw, 0f) * go.transform.localRotation;
            if (fitSize <= 0f && entry.fit > 0f) fitSize = entry.fit;   // the pack's own units: scale to real-world size
        }
        FixPinkMaterials(go);
        if (entry != null && entry.path != null && entry.path.StartsWith("Models/Vehicles/")) VehicleSkin.Dress(go, entry.path.Substring(entry.path.LastIndexOf('/') + 1), false);   // our own cars parked or driving in town
        // ---- graphics makeover: matte fur / wool / skin materials and shadows for animals and characters (ModelLook)
        ModelLook.Upgrade(go, name);
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
        if (fitSize <= 0f || parent == null) return go;
        var rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return go;
        // Bounds in parent space
        Bounds b = default; bool first = true;
        foreach (var r in rs)
        {
            var wb = r.bounds;
            foreach (var corner in new[] { wb.min, wb.max, new Vector3(wb.min.x, wb.min.y, wb.max.z), new Vector3(wb.max.x, wb.max.y, wb.min.z) })
            {
                var lp = parent.InverseTransformPoint(corner);
                if (first) { b = new Bounds(lp, Vector3.zero); first = false; } else b.Encapsulate(lp);
            }
        }
        float longest = fitByHeight ? b.size.y : Mathf.Max(b.size.x, b.size.z);
        if (longest < 1e-4f) return go;
        float k = fitSize / longest;
        go.transform.localScale *= k;
        Vector3 c0 = b.center * k, min = b.min * k;
        go.transform.localPosition = go.transform.localPosition * k - new Vector3(c0.x, min.y - bottomY, c0.z) + new Vector3(0, 0, 0);
        return go;
    }

    /// <summary>For vehicle models with child wheels named "wheel-front-*": turn the model to face +Z and return its wheels.</summary>
    public static Transform[] FaceForwardAndFindWheels(GameObject model, Transform vehicleRoot)
    {
        var wheels = new List<Transform>();
        Transform front = null, back = null;
        foreach (var t in model.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLowerInvariant();
            if (!n.StartsWith("wheel")) continue;
            wheels.Add(t);
            if (n.Contains("front") && front == null) front = t;
            if (n.Contains("back") && back == null) back = t;
        }
        if (front != null && back != null)
        {
            float fz = vehicleRoot.InverseTransformPoint(front.position).z, bz = vehicleRoot.InverseTransformPoint(back.position).z;
            if (fz < bz)
            {
                // Rotate 180 degrees about the root's vertical axis, keeping the model centred.
                Vector3 lp = model.transform.localPosition;
                model.transform.localRotation = Quaternion.Euler(0, 180, 0) * model.transform.localRotation;
                model.transform.localPosition = new Vector3(-lp.x, lp.y, -lp.z);
            }
        }
        return wheels.ToArray();
    }

    public static bool GroundAt(Vector3 pos, out RaycastHit hit)
    {
        return Physics.Raycast(new Vector3(pos.x, pos.y + 60f, pos.z), Vector3.down, out hit, 200f, GroundMask, QueryTriggerInteraction.Ignore);
    }

    /// <summary>
    /// Ground height at pos: ground layers (floors, pads, terrain) from above, else the terrain under (x, z)
    /// (GroundSnap: the right open-world tile, not Terrain.activeTerrain), else pos.y. The ray starts above the terrain
    /// there, so open-world hills higher than pos.y + 60 m are still found (they used to fall back to a wrong tile).
    /// </summary>
    public static float GroundY(Vector3 pos)
    {
        bool onTerrain = GroundSnap.TryTerrainY(pos, out float ty);
        Vector3 from = onTerrain && ty > pos.y ? new Vector3(pos.x, ty, pos.z) : pos;
        if (GroundAt(from, out var hit)) return hit.point.y;
        return onTerrain ? ty : pos.y;
    }

    public static Vector3 OnGround(Vector3 pos, float lift = 0f) => new Vector3(pos.x, GroundY(pos) + lift, pos.z);

    /// <summary>
    /// Ground right around pos (a ray from up metres above it, down to down metres below): walking actors stay on the
    /// floor they are on instead of popping onto a roof above them. Falls back to GroundY when nothing is that close.
    /// </summary>
    public static Vector3 GroundNear(Vector3 pos, float up = 1.2f, float down = 6f)
    {
        RaycastHit hit;
        if (Physics.Raycast(new Vector3(pos.x, pos.y + up, pos.z), Vector3.down, out hit, up + down, GroundMask, QueryTriggerInteraction.Ignore))
            return new Vector3(pos.x, hit.point.y, pos.z);
        return OnGround(pos);
    }

    /// <summary>A world-space label that always faces the camera.</summary>
    public static TMPro.TextMeshPro Label(Transform parent, Vector3 localPos, string englishKey, float size, Color color)
    {
        var go = new GameObject("Label");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var t = go.AddComponent<TMPro.TextMeshPro>();
        t.alignment = TMPro.TextAlignmentOptions.Center;
        t.fontSize = size;
        t.color = color;
        t.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
        Loc.ExcludeFromScene(t);
        go.AddComponent<Billboard>();
        var l = go.AddComponent<LocalizedLabel>();
        l.key = englishKey;
        return t;
    }
}

