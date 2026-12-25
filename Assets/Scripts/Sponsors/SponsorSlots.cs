using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable] public class SponsorCategory { public string id, colour; public bool on = true; }
[Serializable] public class SponsorRow { public string id, category, map, texture, nameEn, nameSa, nameEg; public float w, h; public string[] shop; }
[Serializable] public class SponsorBadge { public string model, slot, node; public float x, y, z, nx, ny, nz, size; }
[Serializable] public class SponsorTable { public SponsorCategory[] categories; public SponsorRow[] table; public SponsorBadge[] badges; }

/// <summary>
/// Every place of the game that can carry a sponsor (Resources/Data/sponsor_slots.json): one row = one slot with its picture
/// (Resources/Sponsors) and its names. A real sponsor needs one changed row and one picture, no code. A category that is
/// switched off (or a missing row) leaves the plain, unbranded thing. Until contracts exist all rows are the developer's
/// own placeholder brand, Madarik.
/// </summary>
public static class SponsorSlots
{
    public const string TextureFolder = "Sponsors/";
    private static SponsorTable data;
    private static Dictionary<string, SponsorRow> rows;
    private static Dictionary<string, SponsorCategory> cats;
    private static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { data = null; mats.Clear(); }

    public static SponsorTable Data
    {
        get
        {
            if (data != null) return data;
            var json = Resources.Load<TextAsset>("Data/sponsor_slots");
            try { data = json != null ? JsonUtility.FromJson<SponsorTable>(json.text) : null; }
            catch (Exception e) { Debug.LogError("[Sponsors] Invalid sponsor_slots.json: " + e.Message); }
            data = data ?? new SponsorTable();
            data.table = data.table ?? new SponsorRow[0]; data.categories = data.categories ?? new SponsorCategory[0]; data.badges = data.badges ?? new SponsorBadge[0];
            rows = new Dictionary<string, SponsorRow>(); cats = new Dictionary<string, SponsorCategory>();
            foreach (var r in data.table) rows[r.id] = r;
            foreach (var c in data.categories) cats[c.id] = c;
            return data;
        }
    }

    public static SponsorCategory Category(string id) { var _ = Data; return id != null && cats.TryGetValue(id, out var c) ? c : null; }
    public static SponsorRow Row(string slot) { var _ = Data; return slot != null && rows.TryGetValue(slot, out var r) ? r : null; }

    /// <summary>The row of a slot when it is to be shown on the current map, else null.</summary>
    public static SponsorRow Active(string slot)
    {
        var r = Row(slot);
        if (r == null) return null;
        var c = Category(r.category);
        if (c == null || !c.on) return null;
        return string.IsNullOrEmpty(r.map) || r.map == "both" || r.map == Regions.CurrentId ? r : null;
    }
    public static bool On(string slot) => Active(slot) != null;

    /// <summary>The slot's name in the player's language: English, Saudi on the Najd map, Egyptian on the Delta. "" = not shown.</summary>
    public static string Name(string slot)
    {
        var r = Active(slot);
        if (r == null) return "";
        string n = !Loc.IsArabic ? r.nameEn : Regions.IsEgypt ? r.nameEg : r.nameSa;
        return string.IsNullOrEmpty(n) ? r.nameEn ?? "" : n;
    }

    /// <summary>The brand line of a shop item ("" = none): by its id first ("feed", "seed_wheat"), then by its page.</summary>
    public static string ShopBrand(string itemId, string page)
    {
        string byPage = "";
        foreach (var r in Data.table)
        {
            if (r.shop == null) continue;
            foreach (var s in r.shop)
            {
                if (itemId != null && (s == itemId || (s.EndsWith("_") && itemId.StartsWith(s)))) return Name(r.id);
                if (s == page) byPage = Name(r.id);
            }
        }
        return byPage;
    }

    public static Color Colour(string slot, Color plain)
    {
        var r = Active(slot); var c = r != null ? Category(r.category) : null;
        return c != null && ColorUtility.TryParseHtmlString(c.colour, out var col) ? col : plain;
    }

    /// <summary>The slot's picture as a material (shared by all slots with the same picture), null when it is not shown.</summary>
    public static Material Picture(string slot)
    {
        var r = Active(slot);
        if (r == null || string.IsNullOrEmpty(r.texture)) return null;
        if (mats.TryGetValue(r.texture, out var m) && m != null) return m;
        var tex = Resources.Load<Texture2D>(TextureFolder + r.texture);
        if (tex == null) { Debug.LogWarning("[Sponsors] No picture Resources/" + TextureFolder + r.texture + " for " + slot); return null; }
        m = new Material(Rp.Lit()) { name = "Sponsor " + r.texture };
        Rp.SetColor(m, new Color(0.92f, 0.92f, 0.92f)); Rp.SetBaseMap(m, tex); Rp.SetSmoothness(m, r.texture.StartsWith("badge") ? 0.7f : 0.3f); Rp.SetMetallic(m, 0f);
        mats[r.texture] = m;
        return m;
    }
}
