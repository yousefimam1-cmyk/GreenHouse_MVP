using System.Collections.Generic;
using UnityEngine;

/// <summary>What a person looks like: body (face, age), parts worn and colours. A plain value: two people with the same parts share meshes.</summary>
public struct PersonLook
{
    public string body;
    public Color skin, main, head, hair;
    public List<string> parts;
    /// <summary>Woven stripes / flower print instead of plain cloth, for the robe and for the scarf.</summary>
    public bool printMain, printHead;

    public static readonly Color[] SkinTones =
    {
        new Color(1f, 0.97f, 0.93f), new Color(0.95f, 0.91f, 0.86f), new Color(0.84f, 0.77f, 0.70f), new Color(0.66f, 0.57f, 0.50f), new Color(0.47f, 0.39f, 0.34f),
    };
    public static readonly string[] SkinToneNames = { "Light", "Olive", "Tan", "Brown", "Dark" };
    public static readonly Color[] HairColors = { new Color(0.17f, 0.15f, 0.14f), new Color(0.36f, 0.25f, 0.18f), new Color(1f, 0.98f, 0.95f) };
    public static readonly string[] HairColorNames = { "Black", "Brown", "Grey" };
    /// <summary>Everyday galabeya and gown colours seen on the Delta besides the ones of NpcWardrobe.</summary>
    public static readonly Color[] GownColors = { new Color(0.42f, 0.10f, 0.16f), new Color(0.10f, 0.33f, 0.38f), new Color(0.36f, 0.20f, 0.34f), new Color(0.14f, 0.18f, 0.32f), new Color(0.10f, 0.10f, 0.11f), new Color(0.55f, 0.36f, 0.20f) };
    public static readonly Color[] TarhaColors = { new Color(0.93f, 0.90f, 0.84f), new Color(0.11f, 0.11f, 0.12f), new Color(0.74f, 0.66f, 0.54f), new Color(0.52f, 0.55f, 0.62f) };
    public static readonly Color[] ChildColors = { new Color(0.72f, 0.40f, 0.44f), new Color(0.36f, 0.52f, 0.62f), new Color(0.78f, 0.62f, 0.34f), new Color(0.44f, 0.56f, 0.42f) };

    private static readonly string[] YoungMen = { "man_young", "man_lean", "man_broad", "man_slim", "man_round" }, Men = { "man_broad", "man_stout", "man_young", "man_tall", "man_lean", "man_round", "man_old_tan", "man_slim" }, OldMen = { "man_old", "man_old_tan" };
    private static readonly string[] Women = { "woman_mid", "woman_young", "woman_strong", "woman_slim", "woman_round" };

    public static PersonLook Base(string body)
    {
        var l = new PersonLook { body = body, skin = SkinTones[1], main = Color.white, head = Color.white, hair = HairColors[0], parts = new List<string> { "head", "hands", "eyes" } };
        return l;
    }

    private void Add(params string[] p) { foreach (var x in p) if (!parts.Contains(x)) parts.Add(x); }

    /// <summary>0 clean shaven, 1 moustache, 2 short beard, 3 full beard.</summary>
    public void Beard(int style)
    {
        parts.RemoveAll(p => p.StartsWith("beard") || p.StartsWith("stache"));
        if (style == 1) Add("stache0", "stache1");
        else if (style == 2) Add("beard0", "beard1", "beard2");
        else if (style == 3) Add("beardl0", "beardl1", "beardl2");
    }

    /// <summary>Dress for an outfit of the wardrobe. The feet are only modelled where sandals show them.</summary>
    public void Wear(Outfit o, Color robe, Color cloth)
    {
        main = robe; head = cloth;
        switch (o)
        {
            case Outfit.Thobe:
                Add("thobe", "collar", "agal", "feet", "sandals");
                Add(cloth.r > 0.5f && cloth.g < 0.5f ? "shemagh" : "ghutra");
                break;
            case Outfit.Galabeya: Add("galabeya", "emma", "emmacap", "feet", "sandals"); break;
            case Outfit.Abaya: Add("abaya", "hijab", "lashes", "shoes04"); break;
            case Outfit.Tarha: Add("abaya", "tarha", "lashes", "shoes04"); break;
        }
    }

    /// <summary>Shirt, trousers and shoes for field work, with the shemagh wound round the head.</summary>
    public void WearWork(int variant, bool egypt = false)
    {
        Add(variant % 2 == 0 ? "suit01" : "suit03", "shoes01");
        if (egypt) { Add(variant % 3 == 0 ? "taqiyah" : "emma"); if (variant % 3 != 0) Add("emmacap"); head = NpcWardrobe.EmmaColors[0]; } else Add("wrap", "emmacap");   // a cap under the wound cloth, no bare scalp
    }

    private static int Mix(int s, int k) { unchecked { uint h = (uint)s * 2654435761u + (uint)k * 40503u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16; return (int)(h & 0x7fffffu); } }

    /// <summary>Someone of this region. role: "worker", "child", "elder", "sheikh" or null; the seed picks face, tone and colours.</summary>
    public static PersonLook Regional(bool egypt, bool female, int seed, string role = null)
    {
        int s = seed < 0 ? -seed : seed;
        // neighbouring seeds land far apart in every list
        int a = Mix(s, 1), b = Mix(s, 2), c = Mix(s, 3);
        PersonLook l;
        if (role == "child")
        {
            l = Base(female ? "girl" : "boy"); l.skin = SkinTones[(egypt ? 1 : 0) + a % 3];
            if (female) { l.Add("abaya", "braid01", "lashes", "feet", "sandals"); l.main = ChildColors[b % ChildColors.Length]; l.printMain = c % 2 == 0; }
            else
            {
                l.Add(egypt ? "galabeya" : "thobe", "feet", "sandals"); if (!egypt) l.Add("collar");
                l.main = egypt ? NpcWardrobe.GalabeyaColors[b % NpcWardrobe.GalabeyaColors.Length] : Appearance.ThobeColors[0];
                if (c % 2 == 0) l.Add("taqiyah"); else l.Add("short01");
            }
            return l;
        }
        if (female)
        {
            l = Base(role == "elder" ? "woman_old" : Women[a % Women.Length]); l.skin = SkinTones[(egypt ? 1 : 0) + b % 3];
            if (egypt)
            {   // country gowns: flower prints and plain colours for the young, black for the old
                l.Wear(Outfit.Tarha, role == "elder" ? GownColors[4] : GownColors[b % GownColors.Length], TarhaColors[role == "elder" ? c % 2 : c % TarhaColors.Length]);
                if (role != "elder") { l.printMain = a % 5 < 3; l.printHead = !l.printMain && b % 3 == 0 && l.head.r > 0.4f; }
            }
            else l.Wear(Outfit.Abaya, Appearance.AbayaColors[role == "elder" ? 0 : a % 2], Appearance.ScarfColors[0]);
            return l;
        }
        bool old = role == "elder" || role == "sheikh";
        l = Base(old ? OldMen[a % 2] : role == "worker" ? YoungMen[a % YoungMen.Length] : Men[a % Men.Length]);
        old |= l.body.StartsWith("man_old");
        l.skin = SkinTones[(egypt || role == "worker" ? 1 : 0) + b % 3]; l.hair = HairColors[old ? 2 : 0];
        if (role == "worker" && (egypt ? c % 3 == 0 : c % 4 != 0)) l.WearWork(s, egypt);   // on the Delta most work the field in a galabeya
        else if (egypt) l.Wear(Outfit.Galabeya, NpcWardrobe.GalabeyaColors[b % NpcWardrobe.GalabeyaColors.Length], NpcWardrobe.EmmaColors[c % NpcWardrobe.EmmaColors.Length]);
        else l.Wear(Outfit.Thobe, Appearance.ThobeColors[b % 4 == 3 ? 1 : 0], Appearance.ShemaghColors[c % 2]);
        if (egypt) l.printMain = a % 5 < 2;                                    // striped galabeyas
        else l.printMain = !old && role == null && a % 7 == 0;                // now and then a finely striped thobe
        // not everybody wears the full head cloth: a taqiyah on its own, on the Delta also bare headed young men
        if (role != "sheikh" && l.parts.Contains(egypt ? "galabeya" : "thobe") && c % 4 == 1)
        { l.parts.RemoveAll(x => x == "shemagh" || x == "ghutra" || x == "agal" || x == "emma" || x == "emmacap"); l.head = Color.white; l.Add(egypt && !old && s % 2 == 0 ? "short01" : "taqiyah"); }
        if (role == "sheikh" && !egypt) l.Add("bisht");
        l.Beard(old ? 3 : egypt ? (b % 3 == 0 ? 0 : 1) : 1 + c % 2);
        return l;
    }

    /// <summary>Key of the shape (not the colours): one set of meshes per key.</summary>
    public string MeshKey { get { var p = new List<string>(parts); p.Sort(string.CompareOrdinal); return body + "|" + string.Join(",", p.ToArray()); } }
}
