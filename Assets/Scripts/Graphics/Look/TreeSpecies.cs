using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Where a wild or planted tree stands (which species grow there: TreeSpecies.Pick).</summary>
public enum Habitat { NajdWadi, NajdPlain, NajdSand, NajdRow, NajdStreet, DeltaCanal, DeltaDrain, DeltaRiver, DeltaRoad, DeltaField, DeltaStreet, DeltaOrchard }

/// <summary>
/// The trees and shrubs of each map (plan REALISM.md, section 2): only these grow there. A species without a mesh of its own
/// borrows the nearest shape (kit) with its own proportions and leaf colour; a model Resources/Models/&lt;name&gt; replaces it.
/// </summary>
public static class TreeSpecies
{
    public class Def
    {
        public TreeType type, kit; public string en, ar; public bool najd, delta, shrub;
        public Vector3 scale = Vector3.one; public Color leaf = Color.white;   // on top of the kit's own leaf colour
        public float farHeight = 5f, farRadius = 2.8f; public Color far = new Color(0.3f, 0.38f, 0.2f);
    }

    private static readonly Def[] all =
    {
        new Def { type = TreeType.DatePalm, kit = TreeType.DatePalm, en = "Date palm", ar = "نخلة", najd = true, delta = true },
        new Def { type = TreeType.Acacia, kit = TreeType.Acacia, en = "Talh acacia", ar = "طلح", najd = true },
        new Def { type = TreeType.Sidr, kit = TreeType.Sidr, en = "Sidr", ar = "سدر", najd = true, delta = true, far = new Color(0.26f, 0.36f, 0.18f) },
        new Def { type = TreeType.Athel, kit = TreeType.Eucalyptus, en = "Athel tamarisk", ar = "أثل", najd = true, scale = new Vector3(1.05f, 0.75f, 1.05f), leaf = new Color(0.8f, 0.88f, 0.78f), farHeight = 7f, farRadius = 2.6f, far = new Color(0.4f, 0.46f, 0.36f) },
        new Def { type = TreeType.Ghada, kit = TreeType.Shrub, en = "Ghada", ar = "غضا", najd = true, shrub = true, scale = new Vector3(2f, 2.3f, 2f), leaf = new Color(0.86f, 0.9f, 0.8f), farHeight = 2.4f, farRadius = 1.5f, far = new Color(0.44f, 0.47f, 0.36f) },
        new Def { type = TreeType.Rimth, kit = TreeType.Shrub, en = "Rimth", ar = "رمث", najd = true, shrub = true, scale = new Vector3(0.8f, 0.55f, 0.8f), leaf = new Color(0.82f, 0.84f, 0.72f), far = new Color(0.46f, 0.46f, 0.34f) },
        new Def { type = TreeType.DryShrub, kit = TreeType.DryShrub, en = "Arfaj", ar = "عرفج", najd = true, shrub = true, far = new Color(0.45f, 0.45f, 0.3f) },
        new Def { type = TreeType.Shrub, kit = TreeType.Shrub, en = "Boxthorn", ar = "عوسج", najd = true, delta = true, shrub = true, far = new Color(0.36f, 0.42f, 0.26f) },
        new Def { type = TreeType.Eucalyptus, kit = TreeType.Eucalyptus, en = "River red gum", ar = "كافور", delta = true },
        new Def { type = TreeType.Casuarina, kit = TreeType.Eucalyptus, en = "Casuarina", ar = "كازوارينا", delta = true, scale = new Vector3(0.72f, 1.05f, 0.72f), leaf = new Color(0.62f, 0.74f, 0.62f), farHeight = 11f, farRadius = 1.6f, far = new Color(0.22f, 0.31f, 0.22f) },
        new Def { type = TreeType.Willow, kit = TreeType.Sidr, en = "Willow", ar = "صفصاف", delta = true, scale = new Vector3(1.15f, 1.05f, 1.15f), leaf = new Color(1.05f, 1.15f, 0.8f), farHeight = 6f, farRadius = 3.2f, far = new Color(0.4f, 0.5f, 0.22f) },
        new Def { type = TreeType.Mulberry, kit = TreeType.Sidr, en = "Mulberry", ar = "توت", delta = true, scale = new Vector3(1.05f, 0.95f, 1.05f), leaf = new Color(0.9f, 1.1f, 0.75f), farHeight = 5.5f, farRadius = 3f, far = new Color(0.28f, 0.42f, 0.17f) },
        new Def { type = TreeType.Sycamore, kit = TreeType.Sidr, en = "Sycamore fig", ar = "جميز", delta = true, scale = new Vector3(1.9f, 1.45f, 1.9f), leaf = new Color(0.78f, 0.9f, 0.7f), farHeight = 9f, farRadius = 6f, far = new Color(0.22f, 0.33f, 0.15f) },
        new Def { type = TreeType.Ficus, kit = TreeType.Sidr, en = "Ficus", ar = "فيكس", delta = true, scale = new Vector3(0.9f, 1f, 0.9f), leaf = new Color(0.62f, 0.78f, 0.55f), farHeight = 5.5f, farRadius = 2.6f, far = new Color(0.18f, 0.3f, 0.14f) },
        new Def { type = TreeType.Mango, kit = TreeType.Sidr, en = "Mango", ar = "مانجو", delta = true, scale = new Vector3(1.2f, 1.1f, 1.2f), leaf = new Color(0.62f, 0.8f, 0.5f), farHeight = 6.5f, farRadius = 3.6f, far = new Color(0.17f, 0.29f, 0.12f) },
        // not on Najd or the Delta: the maps to come (Oman)
        new Def { type = TreeType.Ghaf, kit = TreeType.Ghaf, en = "Ghaf", ar = "غاف", far = new Color(0.4f, 0.46f, 0.32f) },
    };

    private static readonly Dictionary<TreeType, Def> byType = Index();
    private static Dictionary<TreeType, Def> Index() { var d = new Dictionary<TreeType, Def>(); foreach (var x in all) d[x.type] = x; return d; }
    public static IReadOnlyList<Def> All => all;
    public static Def Of(TreeType t) => byType[t];
    public static bool GrowsOn(TreeType t, string region) { var d = Of(t); return region == "nile_delta" ? d.delta : region == Regions.DefaultId ? d.najd : true; }

    public struct Share { public TreeType type; public float share; public Share(TreeType t, float s) { type = t; share = s; } }
    private static Share S(TreeType t, float s) => new Share(t, s);

    private static readonly Dictionary<Habitat, Share[]> mixes = new Dictionary<Habitat, Share[]>
    {
        { Habitat.NajdWadi, new[] { S(TreeType.Acacia, 0.68f), S(TreeType.Sidr, 0.1f), S(TreeType.Shrub, 0.16f), S(TreeType.Athel, 0.06f) } },
        { Habitat.NajdPlain, new[] { S(TreeType.Rimth, 0.6f), S(TreeType.DryShrub, 0.28f), S(TreeType.Shrub, 0.05f), S(TreeType.Acacia, 0.07f) } },
        { Habitat.NajdSand, new[] { S(TreeType.Ghada, 0.65f), S(TreeType.DryShrub, 0.35f) } },
        { Habitat.NajdRow, new[] { S(TreeType.Athel, 0.9f), S(TreeType.Sidr, 0.1f) } },
        { Habitat.NajdStreet, new[] { S(TreeType.Sidr, 0.55f), S(TreeType.DatePalm, 0.45f) } },
        { Habitat.DeltaCanal, new[] { S(TreeType.Eucalyptus, 0.3f), S(TreeType.Willow, 0.2f), S(TreeType.Mulberry, 0.18f), S(TreeType.Casuarina, 0.14f), S(TreeType.DatePalm, 0.18f) } },
        { Habitat.DeltaDrain, new[] { S(TreeType.Eucalyptus, 0.45f), S(TreeType.Shrub, 0.4f), S(TreeType.Willow, 0.15f) } },
        { Habitat.DeltaRiver, new[] { S(TreeType.DatePalm, 0.5f), S(TreeType.Willow, 0.22f), S(TreeType.Eucalyptus, 0.28f) } },
        { Habitat.DeltaRoad, new[] { S(TreeType.Casuarina, 0.6f), S(TreeType.Eucalyptus, 0.25f), S(TreeType.DatePalm, 0.15f) } },
        { Habitat.DeltaField, new[] { S(TreeType.DatePalm, 0.7f), S(TreeType.Mulberry, 0.2f), S(TreeType.Sycamore, 0.04f), S(TreeType.Sidr, 0.06f) } },
        { Habitat.DeltaStreet, new[] { S(TreeType.Ficus, 0.75f), S(TreeType.DatePalm, 0.25f) } },
        { Habitat.DeltaOrchard, new[] { S(TreeType.Mango, 0.6f), S(TreeType.DatePalm, 0.4f) } },
    };
    public static Share[] Mix(Habitat h) => mixes[h];

    /// <summary>A species of the habitat for a random number 0..1.</summary>
    public static TreeType Pick(Habitat h, double r)
    {
        var m = mixes[h]; double acc = 0;
        foreach (var x in m) { acc += x.share; if (r < acc) return x.type; }
        return m[0].type;
    }

    /// <summary>The cheap far shape of a tree in a merged mesh.</summary>
    public static void Far(WorldMesh m, TreeType t, Vector3 at, System.Random rnd)
    {
        var d = Of(t);
        if (d.shrub) { if (t == TreeType.Ghada) m.Crown(at, rnd, d.farHeight, d.farRadius, d.far); else m.Shrub(at, rnd, d.far); return; }
        switch (t)
        {
            case TreeType.DatePalm: m.DatePalm(at, rnd); break;
            case TreeType.Acacia: m.Acacia(at, rnd); break;
            case TreeType.Eucalyptus: m.Eucalyptus(at, rnd); break;
            default: m.Crown(at, rnd, d.farHeight, d.farRadius, d.far); break;
        }
    }
}
