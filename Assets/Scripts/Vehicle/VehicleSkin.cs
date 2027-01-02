using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Finishes one of our own vehicle models after loading: materials by name from the vehicle's atlas (VPaint, VTrim, VMetal:
/// albedo + mask map; VGlass see-through; lenses; the map's number plate) and one LOD group from the node names ("..._L1" or
/// "..._LOD1"; no ending = full detail). Materials are shared by all vehicles of a kind. Traffic uses the 1K textures.
/// </summary>
public static class VehicleSkin
{
    private static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => mats.Clear();

    /// <summary>Screen height at which LOD0, 1 and 2 end.</summary>
    public static readonly float[] Screen = { 0.25f, 0.08f, 0.015f };

    public static int LodOf(string name)
    {
        int n = name == null ? 0 : name.Length;
        if (n < 3 || name[n - 1] < '0' || name[n - 1] > '3') return 0;
        return name.EndsWith("_L" + name[n - 1]) || name.EndsWith("_LOD" + name[n - 1]) ? name[n - 1] - '0' : 0;
    }

    /// <summary>Materials and detail levels. detailed = own vehicle (full detail near, its own colour and dirt); else traffic (from LOD1, shared).</summary>
    public static VehicleAtlas Dress(GameObject root, string id, bool detailed, Color? paint = null)
    {
        var atlas = detailed ? VehicleAtlas.Own("Models/Vehicles/" + id + "/" + id, paint) : VehicleAtlas.Shared("Models/Vehicles/" + id + "/" + id, paint);
        Dress(root, id, detailed, atlas);
        return atlas;
    }

    public static void Dress(GameObject root, string id, bool detailed, VehicleAtlas atlas)
    {
        var json = Resources.Load<TextAsset>("Models/Machines/" + id + "/" + id);
        Straighten(root.transform, json != null ? json.text : null);
        var lods = new[] { new List<Renderer>(), new List<Renderer>(), new List<Renderer>() };
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r.name.StartsWith("Col_")) { r.enabled = false; continue; }
            var ms = r.sharedMaterials;
            if (ms != null)
            {
                bool changed = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    var m = Skin(ms[i] != null && IsOurs(ms[i].name) ? Key(ms[i].name) : Guess(r), atlas);
                    if (m == null) continue;
                    ms[i] = m; changed = true;
                }
                if (changed) r.sharedMaterials = ms;
            }
            lods[Mathf.Min(2, LodOf(r.name))].Add(r);
        }
        var marks = SponsorBadges.Put(root, id);   // the maker's mark on grille, tailgate and wheel, the name on the tanker
        if (lods[1].Count == 0 && lods[2].Count == 0) return;
        if (!detailed && lods[1].Count > 0)
        {   // traffic: the middle model close up, with the lamps and glass that only the full one has as parts
            foreach (var r in lods[0]) { if (r.name.StartsWith("Lamp_")) lods[1].Add(r); else r.enabled = false; }
            lods[0].Clear();
        }
        if (lods[0].Count > 0) lods[0].AddRange(marks);
        if (lods[1].Count > 0) lods[1].AddRange(marks);
        foreach (var old in root.GetComponentsInChildren<LODGroup>(true)) if (old.gameObject != root) old.enabled = false;   // made by the importer per part: one group decides for the whole vehicle
        var g = root.GetComponent<LODGroup>();
        if (g == null) g = root.AddComponent<LODGroup>();
        var l = new List<LOD>();
        // phones use the middle model of a remade car until you are right beside it: it is lighter than the old full one
        float near = id == "PickupClassic" && Application.isMobilePlatform ? 0.8f : Screen[0];
        for (int i = 0; i < 3; i++) if (lods[i].Count > 0) l.Add(new LOD(i == 0 ? near : Screen[i], lods[i].ToArray()));
        g.SetLODs(l.ToArray());
        g.RecalculateBounds();
    }

    private static readonly System.Text.RegularExpressions.Regex partRx = new System.Text.RegularExpressions.Regex("\"(\\w+)\":\\s*\\{\\s*\"parent\":\\s*\"\\w+\",\\s*\"pivot\":\\s*\\[\\s*([-\\d.eE+]+),\\s*([-\\d.eE+]+),\\s*([-\\d.eE+]+)");
    private static readonly System.Text.RegularExpressions.Regex anchorRx = new System.Text.RegularExpressions.Regex("\"(Anchor_\\w+|Work_[LR])\":\\s*\\[\\s*([-\\d.eE+]+),\\s*([-\\d.eE+]+),\\s*([-\\d.eE+]+)");

    /// <summary>
    /// The model files have a known fault: a part that hangs under another part came out turned by 90 degrees and moved (its
    /// shape is right). Detail levels and door glass sit exactly on their part; machine parts and anchors stand where the
    /// machine's json says (positions from the root).
    /// </summary>
    public static void Straighten(Transform root, string machineJson)
    {
        var all = root.GetComponentsInChildren<Transform>(true);
        if (!string.IsNullOrEmpty(machineJson))
        {
            var at = new Dictionary<string, Vector3>();
            foreach (var rx in new[] { partRx, anchorRx })
                foreach (System.Text.RegularExpressions.Match m in rx.Matches(machineJson)) at[m.Groups[1].Value] = new Vector3(Num(m.Groups[2].Value), Num(m.Groups[3].Value), Num(m.Groups[4].Value));
            foreach (var t in all)
            {
                if (t == root || !at.TryGetValue(t.name, out var p)) continue;
                Vector3 from = Vector3.zero;
                for (var up = t.parent; up != null && up != root; up = up.parent) if (at.TryGetValue(up.name, out from)) break;
                t.localPosition = p - from; t.localRotation = Quaternion.identity; t.localScale = Vector3.one;
            }
        }
        foreach (var t in all)
            if (t != root && t.parent != root && (LodOf(t.name) > 0 || t.name.EndsWith("_LOD0") || t.name.EndsWith("_Glass"))) { t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; }
    }

    private static float Num(string s) => float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0f;

    /// <summary>A material name of our vehicle and machine models (VPaint, VGlass..., MAtlas).</summary>
    public static bool IsOurs(string name) { string n = Key(name); return n == "MAtlas" || (n.Length > 2 && n[0] == 'V' && n[1] >= 'A' && n[1] <= 'Z'); }

    /// <summary>"PickupClassic-VPaint (Instance)" -> "VPaint": Unity's importer puts the file's name in front.</summary>
    public static string Key(string name)
    {
        if (string.IsNullOrEmpty(name)) return "";
        int cut = name.IndexOfAny(new[] { ' ', '.', '(' });
        if (cut > 0) name = name.Substring(0, cut);
        return name.Substring(name.LastIndexOf('-') + 1);
    }

    /// <summary>The material a part should have when the build carries none for it (it has happened: every slot empty in the player).</summary>
    public static string Guess(Renderer r)
    {
        string n = r.name;
        if (n.StartsWith("Glass") || n.Contains("_Glass")) return "VGlass";
        if (n.StartsWith("Plate_")) return "VPlate";
        if (n.StartsWith("Lamp_"))
            return n.StartsWith("Lamp_Tail") || n.StartsWith("Lamp_Brake") ? "VLampTail" : n.StartsWith("Lamp_Ind") || n.StartsWith("Lamp_Beacon") ? "VLampAmber" : n.StartsWith("Lamp_Rev") ? "VLampWhite" : "VLampHead";
        return "VPaint";
    }

    private static Material Skin(string n, VehicleAtlas atlas)
    {
        if (n == "VPaint" || n == "VTrim" || n == "VMetal" || n == "MAtlas") return atlas != null ? atlas.Material : null;
        if (mats.TryGetValue(n, out var m) && m != null) return m;
        switch (n)
        {
            case "VGlass":
                m = new Material(Rp.Lit());
                Rp.SetColor(m, new Color(0.035f, 0.075f, 0.07f, 0.55f)); Rp.SetSmoothness(m, 0.98f); Rp.SetMetallic(m, 0f); Rp.MakeTransparent(m);
                break;
            case "VLampHead": m = Lens(new Color(0.72f, 0.74f, 0.76f)); Rp.SetMetallic(m, 0.8f); break;   // a reflector behind glass, not white plastic
            case "VLampTail": m = Lens(new Color(0.45f, 0.03f, 0.03f)); break;
            case "VLampAmber": m = Lens(new Color(0.75f, 0.36f, 0.04f)); break;
            case "VLampWhite": m = Lens(new Color(0.7f, 0.72f, 0.74f)); Rp.SetMetallic(m, 0.7f); break;
            case "VPlate":
                var plate = Resources.Load<Texture2D>("Models/Vehicles/Plates/" + (Regions.IsEgypt ? "Plate_Delta" : "Plate_Najd"));
                m = Lens(new Color(0.88f, 0.86f, 0.78f));
                if (plate != null) { Rp.SetColor(m, Color.white); Rp.SetBaseMap(m, plate); }
                Rp.SetSmoothness(m, 0.35f);
                break;
            default: return null;
        }
        m.name = n + " (shared)";
        mats[n] = m;
        return m;
    }

    private static Material Lens(Color c) { var m = new Material(Rp.Lit()); Rp.SetColor(m, c); Rp.SetSmoothness(m, 0.88f); Rp.SetMetallic(m, 0f); return m; }
}
