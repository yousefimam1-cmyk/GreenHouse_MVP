using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One art card of the shop and the storage page (docs/ux/DESIGN.md): a dusk-sky art window with the item's icon as a
/// silhouette, then a title, one line and a price / amount line. Built in code, placed by its owner. The art window is
/// the kit sprite "art_dusk" (flat terracotta when the kit is missing); a rendered thumbnail of the real model can
/// replace the icon later without touching the layout.
/// </summary>
public class ItemCard
{
    public RectTransform root;
    public Image bg, art, icon;
    public TextMeshProUGUI title, line, price;
    public const float ArtShare = 0.46f;

    public static ItemCard Create(Transform parent, string name, Vector2 size, Action onClick)
    {
        var c = new ItemCard();
        c.root = MenuKit.Rect(name, parent, typeof(Image), typeof(MenuClick));
        c.root.sizeDelta = size;
        c.bg = c.root.GetComponent<Image>();
        c.bg.color = UiTheme.Row; c.bg.raycastTarget = true;
        c.root.GetComponent<MenuClick>().onClick = onClick;

        var art = MenuKit.Rect("Art", c.root, typeof(Image));
        art.anchorMin = new Vector2(0f, 1f - ArtShare); art.anchorMax = Vector2.one; art.offsetMin = new Vector2(3f, 0f); art.offsetMax = new Vector2(-3f, -3f);
        c.art = art.GetComponent<Image>(); c.art.raycastTarget = false;
        var dusk = UiKit.Kit("art_dusk");
        if (dusk != null) { c.art.sprite = dusk; c.art.color = Color.white; } else c.art.color = new Color(0.91f, 0.41f, 0.29f);
        c.icon = UiKit.IconImage(art, "", size.y * ArtShare * 0.72f, UiTheme.Ink);
        var irt = (RectTransform)c.icon.transform;
        irt.anchorMin = irt.anchorMax = new Vector2(0.5f, 0.2f); irt.pivot = new Vector2(0.5f, 0f); irt.anchoredPosition = Vector2.zero;   // stands on the field strip

        float textTop = 1f - ArtShare;
        c.title = Line(c.root, "Title", UiTheme.Lead, UiTheme.Text, textTop - 0.19f, textTop - 0.01f);
        c.line = Line(c.root, "Line", UiTheme.Small, UiTheme.TextDim, textTop - 0.35f, textTop - 0.19f);
        c.price = Line(c.root, "Price", UiTheme.Lead, UiTheme.Accent, 0.02f, textTop - 0.36f);
        return c;
    }

    private static TextMeshProUGUI Line(Transform parent, string name, float size, Color color, float y0, float y1)
    {
        var t = MenuKit.Text(parent, size, color, name);
        var rt = (RectTransform)t.transform;
        rt.anchorMin = new Vector2(0f, y0); rt.anchorMax = new Vector2(1f, y1); rt.offsetMin = new Vector2(16f, 0f); rt.offsetMax = new Vector2(-16f, 0f);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.enableAutoSizing = true; t.fontSizeMin = UiTheme.Caption - 1f; t.fontSizeMax = size; t.overflowMode = TextOverflowModes.Ellipsis;   // long names shrink a little, then end in dots
        return t;
    }

    /// <summary>Fill the card. Texts are already translated and shaped; dim = cannot be bought / empty.</summary>
    public void Set(string iconName, string titleText, string lineText, string priceText, bool selected, bool dim)
    {
        bool rtl = Loc.IsArabic;
        UiKit.SetIcon(icon, iconName, UiTheme.Ink);
        foreach (var t in new[] { title, line, price })
        {
            Loc.ApplyFont(t);
            t.alignment = rtl ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft;
        }
        title.text = titleText; line.text = lineText; price.text = priceText;
        title.color = dim ? UiTheme.TextMuted : UiTheme.Text;
        price.color = dim ? UiTheme.Bad : UiTheme.Accent;
        art.color = dim ? new Color(0.55f, 0.5f, 0.5f, 0.7f) : Color.white;
        bg.color = selected ? new Color(UiTheme.Accent.r, UiTheme.Accent.g, UiTheme.Accent.b, 0.32f) : UiTheme.Row;
    }

    /// <summary>Kit icon for a shop / storage id (animal_cow, crop_wheat, ...), with a generic fallback.</summary>
    public static string IconFor(string id)
    {
        if (string.IsNullOrEmpty(id)) return "coins";
        if (id == "feed") return "warehouse";
        if (id == "capacity") return "vehicle_pickup";
        if (id == "growth") return "season";
        if (id == "eggs") return "egg";
        if (id == "crops") return "crop_tomato";
        if (id.StartsWith("seed_")) { string c = "crop_" + id.Substring(5); return UiKit.HasIcon(c) ? c : "seed_bag"; }
        foreach (string prefix in new[] { "animal_", "crop_", "vehicle_", "implement_", "" })
            if (UiKit.HasIcon(prefix + id)) return prefix + id;
        return "star";
    }
}
