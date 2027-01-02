using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One big card of the shop and the store: a large picture of the thing itself (rendered from the game's own models,
/// Resources/UI/Items, made by Tools/blender/build_item_pictures.py) on a warm plate, its name, its price, and a small
/// badge with how many you have. Things without a model show their icon. Built in code, placed by its owner.
/// </summary>
public class ItemCard
{
    public RectTransform root;
    public Image bg, art, icon, badge, plate, glow, ring, under;
    public TextMeshProUGUI title, price, count;
    public const float ArtShare = 0.66f;

    public static ItemCard Create(Transform parent, string name, Vector2 size, Action onClick)
    {
        var c = new ItemCard();
        c.root = MenuKit.Rect(name, parent, typeof(Image), typeof(MenuClick));
        c.root.sizeDelta = size;
        c.bg = c.root.GetComponent<Image>();
        UiKit.Plate(c.bg, UiTheme.Row); c.bg.raycastTarget = true;
        c.root.GetComponent<MenuClick>().onClick = onClick;
        c.plate = UiKit.Plate(c.root, "Plate", UiTheme.Raised); var prt = c.plate.rectTransform; prt.anchorMin = new Vector2(0f, 1f - ArtShare); prt.anchorMax = Vector2.one; prt.offsetMin = prt.offsetMax = Vector2.zero;
        c.glow = MenuKit.Rect("Glow", c.root, typeof(Image)).GetComponent<Image>(); c.glow.raycastTarget = false; c.glow.sprite = UiKit.Kit("glow"); c.glow.color = new Color(1f, 1f, 1f, 0.09f); c.glow.enabled = c.glow.sprite != null;
        var grt = c.glow.rectTransform; grt.anchorMin = new Vector2(0.05f, 1f - ArtShare); grt.anchorMax = new Vector2(0.95f, 1f); grt.offsetMin = grt.offsetMax = Vector2.zero;
        c.art = ArtImage(c.root, "Art");
        var art = c.art.rectTransform; art.anchorMin = new Vector2(0f, 1f - ArtShare); art.anchorMax = Vector2.one; art.offsetMin = new Vector2(10f, 0f); art.offsetMax = new Vector2(-10f, -8f);
        c.icon = UiKit.IconImage(c.root, "", 96f, UiTheme.TextDim);
        var irt = c.icon.rectTransform; irt.anchorMin = new Vector2(0f, 1f - ArtShare); irt.anchorMax = Vector2.one; irt.offsetMin = new Vector2(40f, 12f); irt.offsetMax = new Vector2(-40f, -26f);
        float top = 1f - ArtShare;
        c.title = Line(c.root, "Title", UiTheme.Lead, UiTheme.Text, top * 0.5f, top);
        c.price = Line(c.root, "Price", UiTheme.Body, UiTheme.Accent, 0.03f, top * 0.5f);
        c.title.fontStyle = c.price.fontStyle = FontStyles.Bold;
        var b = MenuKit.Rect("Badge", c.root, typeof(Image)); c.badge = b.GetComponent<Image>(); c.badge.raycastTarget = false; UiKit.Plate(c.badge, new Color(UiTheme.Ink.r, UiTheme.Ink.g, UiTheme.Ink.b, 0.75f));
        c.count = MenuKit.Text(b, UiTheme.Small, UiTheme.Text, "Count"); c.count.textWrappingMode = TextWrappingModes.NoWrap; c.count.alignment = TextAlignmentOptions.Center; MenuKit.Stretch(c.count.rectTransform);
        c.ring = UiKit.Ring(c.root);
        return c;
    }

    /// <summary>A low card (a kind of the shop): the picture on the reading side, the name beside it.</summary>
    public void Side() { price.gameObject.SetActive(false); plate.enabled = false; glow.enabled = false; under = MenuKit.Rect("Under", root, typeof(Image)).GetComponent<Image>(); under.raycastTarget = false; under.color = UiTheme.Accent; Under(false); }
    public void PlaceSide(float w, float h, bool rtl)
    {
        float pic = Mathf.Min(h * 1.25f, w * 0.5f);
        MenuTable.Place(art.rectTransform, 10f, 8f, pic - 12f, h - 16f, w, rtl); float s = Mathf.Min(56f, h * 0.5f); MenuTable.Place(icon.rectTransform, (pic - s) * 0.5f + 4f, (h - s) * 0.5f, s, s, w, rtl);
        MenuTable.Place(title.rectTransform, pic + 8f, 0f, w - pic - 20f, h, w, rtl);
        MenuTable.Place(under.rectTransform, 0f, h - 3f, w, 3f, w, rtl);
    }
    /// <summary>The open kind while the focus is on its things.</summary>
    public void Under(bool on) { if (under != null && under.gameObject.activeSelf != on) under.gameObject.SetActive(on); }

    private static TextMeshProUGUI Line(Transform parent, string name, float size, Color color, float y0, float y1)
    {
        var t = MenuKit.Text(parent, size, color, name);
        var rt = (RectTransform)t.transform;
        rt.anchorMin = new Vector2(0f, y0); rt.anchorMax = new Vector2(1f, y1); rt.offsetMin = new Vector2(14f, 0f); rt.offsetMax = new Vector2(-14f, 0f);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.enableAutoSizing = true; t.fontSizeMin = UiTheme.Caption; t.fontSizeMax = size; t.overflowMode = TextOverflowModes.Ellipsis;
        return t;
    }

    /// <summary>Fill the card. Texts are already translated and shaped; dim = cannot be bought / empty; have = the badge ("" = none).</summary>
    public void Set(string id, string iconName, string titleText, string priceText, string have, bool selected, bool dim)
    {
        bool rtl = Loc.IsArabic;
        Picture(art, icon, id, iconName, dim ? UiTheme.TextMuted : UiTheme.TextDim, dim);
        foreach (var t in new[] { title, price, count }) Loc.ApplyFont(t);
        title.alignment = price.alignment = rtl ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft;
        title.text = titleText; price.text = priceText;
        bool hc = GameSettings.HighContrast;
        title.color = hc && selected ? Color.black : dim && !selected ? UiTheme.TextMuted : UiTheme.Text;
        price.color = hc && selected ? Color.black : dim ? UiTheme.TextMuted : UiTheme.Accent;
        UiKit.Plate(bg, hc ? (selected ? MenuKit.RowSelectedHighContrast : MenuKit.RowHighContrast) : selected ? UiTheme.Raised : UiTheme.Row);
        if (ring.gameObject.activeSelf != selected) ring.gameObject.SetActive(selected);
        bool b = !string.IsNullOrEmpty(have);
        if (badge.gameObject.activeSelf != b) badge.gameObject.SetActive(b);
        if (!b) return;
        count.text = have;
        var r = badge.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(rtl ? 0f : 1f, 1f); r.anchoredPosition = new Vector2(rtl ? 8f : -8f, -8f);
        r.sizeDelta = new Vector2(Mathf.Max(44f, count.GetPreferredValues(have).x + 20f), 34f);
    }

    // ---------------------------------------------------------------- pictures of the things themselves

    private static readonly System.Collections.Generic.Dictionary<string, Sprite> pictures = new System.Collections.Generic.Dictionary<string, Sprite>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetPictures() => pictures.Clear();

    // id (without seed_, sapling_, craft_ ...) -> picture, where they differ
    private static readonly System.Collections.Generic.Dictionary<string, string> Same = new System.Collections.Generic.Dictionary<string, string>
    {
        { "vegetables", "crates" }, { "crops", "crates" }, { "watermelon", "watermelon" }, { "field_tomato", "tomato" }, { "corn", "maize" }, { "alfalfa", "berseem" }, { "clover", "berseem" }, { "barley", "wheat" }, { "sorghum", "maize" }, { "millet", "wheat" }, { "melon", "watermelon" },
        { "feed", "sacks" }, { "flour", "sacks" }, { "straw", "straw" }, { "hay", "straw" }, { "soil_mulch", "straw" }, { "silage", "straw" }, { "white_rice", "rice" }, { "cotton_lint", "cotton" },
        { "palm_sukkari", "palm" }, { "palm_khalas", "palm" }, { "palm_ajwa", "palm" }, { "dates", "palm" }, { "dates_sukkari", "palm" }, { "dates_khalas", "palm" }, { "dates_ajwa", "palm" }, { "dates_zaghloul", "palm" }, { "lemon", "citrus" }, { "orange", "citrus" }, { "lemons", "citrus" }, { "packed_dates", "crates" },
        { "fence", "fence" }, { "decor_fence", "fence" }, { "decor_majlis", "tent" }, { "fl_bench", "bench" }, { "fl_zir", "jars" }, { "clay_jar", "jars" }, { "decor_pot", "jars" }, { "fl_dovecote", "pigeon_tower" }, { "dovecote", "pigeon_tower" }, { "pigeon_pair", "pigeon" }, { "squab", "pigeon" },
        { "vehicle_tractor", "farm_tractor" }, { "vehicle_truck", "farm_pickup" }, { "capacity", "farm_pickup" }, { "sedan_old", "sedan" }, { "sedan_family", "sedan" }, { "taxi", "sedan" }, { "hatchback", "sedan" }, { "school_bus", "microbus" },
        { "util_diesel", "jerrycan" }, { "util_generator", "generator" }, { "util_solar", "solar" }, { "sp_solar", "solar" }, { "util_tank", "watertank" }, { "util_biogas", "biogas" }, { "util_deepwell", "well" }, { "util_tanker", "water_tanker" }, { "project_n_well", "well" }, { "project_house", "house" },
        { "worker_herder", "goat" }, { "worker_driver", "farm_pickup" }, { "wood", "log" }, { "palm_trunk", "log" }, { "stone", "stone" }, { "gravel", "stone" }, { "tilapia", "fish" }, { "sp_wheat_pack", "wheat" }, { "sp_melon_pack", "watermelon" }, { "basket", "crates" }, { "rice_sack", "sacks" }, { "proc_dates", "crates" },
        { "tractor_ballast", "farm_tractor" }, { "Harvester", "combine" }, { "harvester", "combine" }, { "leaseland", "" },
    };

    /// <summary>The picture of a shop item, good, animal, vehicle or crop, or null when there is no model of it.</summary>
    public static Sprite PictureOf(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        Sprite s;
        if (pictures.TryGetValue(id, out s)) return s;
        string n = id, to;
        for (int k = 0; k < 3; k++)
        {
            if (Same.TryGetValue(n, out to)) { n = to; break; }
            string cut = null; foreach (string p in new[] { "seed_", "sapling_", "craft_", "pantry_", "lease_", "vehicle_", "implement_", "fish_" }) if (n.StartsWith(p)) { cut = n.Substring(p.Length); break; }
            if (cut == null) break;
            n = cut;
        }
        n = n.ToLowerInvariant();
        var tex = n == "" ? null : Resources.Load<Texture2D>("UI/Items/" + n);
        s = tex == null ? null : Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        if (s != null) s.name = "UI/Items/" + n;
        pictures[id] = s;
        return s;
    }

    public static Image ArtImage(Transform parent, string name)
    {
        var img = MenuKit.Rect(name, parent, typeof(Image)).GetComponent<Image>();
        img.raycastTarget = false; img.preserveAspect = true; img.enabled = false;
        return img;
    }

    /// <summary>Show the thing itself, or its icon when there is no picture of it.</summary>
    public static void Picture(Image art, Image icon, string id, string iconName, Color tint, bool dim)
    {
        var s = PictureOf(id);
        art.enabled = s != null;
        if (s != null) { art.sprite = s; art.color = dim ? new Color(0.62f, 0.6f, 0.58f, 0.8f) : Color.white; if (icon != null) icon.enabled = false; }
        else if (icon != null) UiKit.SetIcon(icon, string.IsNullOrEmpty(iconName) ? IconFor(id) : iconName, tint);
    }

    // shop item or good -> its picture (tests: nothing in the shop falls back to the star)
    private static readonly System.Collections.Generic.Dictionary<string, string> Icons = new System.Collections.Generic.Dictionary<string, string>
    {
        { "feed", "shop_feed" }, { "pesticide", "shop_pesticide" }, { "care_pesticide", "shop_pesticide" }, { "care_neem", "shop_neem" }, { "care_ladybugs", "shop_ladybug" },
        { "care_weevil_trap", "shop_trap" }, { "care_fertilizer", "shop_sack_npk" }, { "care_manure", "shop_manure" }, { "manure", "shop_manure" },
        { "soil_kit", "shop_lab" }, { "soil_urea", "shop_sack_n" }, { "soil_superphosphate", "shop_sack_p" }, { "soil_potash", "shop_sack_k" }, { "soil_compost", "shop_compost" },
        { "soil_gypsum", "shop_sack_ca" }, { "soil_sulfur", "shop_sack_s" }, { "soil_lime", "shop_sack_lime" }, { "soil_herbicide", "shop_herbicide" }, { "soil_mulch", "shop_straw" },
        { "soil_fertilizer", "shop_sack_npk" }, { "soil_manure", "shop_manure" }, { "soil_pesticide", "shop_pesticide" }, { "soil_neem", "shop_neem" },
        { "bee_hive", "animal_bee" }, { "dovecote", "poi_pigeon_tower" }, { "pigeon_pair", "shop_pigeon" }, { "squab", "shop_pigeon" }, { "animal_medicine", "shop_medicine" },
        { "pen_shade", "shop_canopy" }, { "pen_fans", "shop_fan" }, { "tractor_ballast", "shop_weight" }, { "growth", "mazraa_leaf" },
        { "sapling_palm_sukkari", "crop_dates" }, { "sapling_palm_khalas", "crop_dates" }, { "sapling_palm_ajwa", "crop_dates" }, { "sapling_olive", "shop_olive" },
        { "sapling_pomegranate", "shop_pomegranate" }, { "sapling_grape", "shop_grape" }, { "sapling_lemon", "shop_lemon" },
        { "worker_ghworker", "poi_greenhouse" }, { "worker_herder", "animal_goat" }, { "worker_driver", "vehicle_truck" }, { "land_next", "poi_field" },
        { "bank_repay", "coins" }, { "bank_repay_all", "check" }, { "bank_autorepay", "calendar" },
        { "rod_bamboo", "shop_rod" }, { "rod_carbon", "shop_rod_reel" }, { "bait_worms", "shop_worm" }, { "bait_shrimp", "shop_shrimp" },
        { "proc_dates", "shop_crate" }, { "proc_dairy", "milk" }, { "proc_mill", "shop_mill" }, { "proc_juice", "shop_juice" }, { "proc_olive", "shop_oil" }, { "proc_tomato", "shop_can" },
        { "decor_majlis", "shop_tent" }, { "decor_lantern", "shop_lantern" }, { "decor_fence", "shop_fence" }, { "decor_pot", "shop_flowerpot" },
        { "fl_zir", "shop_jar" }, { "fl_bench", "shop_bench" }, { "fl_shade", "shop_canopy" }, { "fl_roses", "shop_rose" }, { "fl_fountain", "shop_fountain" }, { "fl_dovecote", "poi_pigeon_tower" },
        { "fl_door", "shop_arch" }, { "fl_trophy_palm", "trophy" }, { "fl_rosette", "medal_gold" }, { "fl_melon_statue", "crop_watermelon" }, { "fl_flower_arch", "shop_flower_arch" },
        { "fl_crescent", "shop_crescent" }, { "fl_gold_lantern", "shop_lantern" },
        { "sp_wheat_pack", "crop_wheat" }, { "sp_melon_pack", "crop_watermelon" }, { "sp_fert", "shop_sack_npk" }, { "sp_drip", "irrigation" }, { "sp_solar", "solar" },
        { "util_grid", "electricity" }, { "util_solar", "solar" }, { "util_wind", "shop_turbine" }, { "util_biogas", "shop_biogas" }, { "util_generator", "shop_generator" }, { "util_diesel", "fuel" },
        { "util_deepwell", "poi_well" }, { "util_tank", "shop_watertank" }, { "util_tanker", "shop_tanker" }, { "util_tse", "shop_pipe" },
        { "seed_sorghum", "crop_wheat" }, { "seed_millet", "crop_wheat" }, { "sorghum", "crop_wheat" }, { "millet", "crop_wheat" },
        { "wool", "shop_wool" }, { "laban", "milk" }, { "camel_milk", "milk" }, { "goat_milk", "milk" }, { "cheese", "shop_cheese" }, { "flour", "shop_flour" }, { "juice", "shop_juice" },
        { "honey", "shop_honey" }, { "packed_dates", "shop_crate" }, { "olives", "shop_olive" }, { "pomegranate", "shop_pomegranate" }, { "grapes", "shop_grape" }, { "lemons", "shop_lemon" }, { "orange", "shop_orange" }, { "mango", "shop_mango" }, { "guava", "shop_guava" },
        { "olive_oil", "shop_oil" }, { "tomato_paste", "shop_can" }, { "truffles", "shop_truffle" }, { "khuzama", "shop_lavender" }, { "khobeza", "mazraa_leaf" },
        { "straw", "shop_straw" }, { "silage", "shop_feed" }, { "cotton_lint", "crop_cotton" }, { "white_rice", "crop_rice" }, { "rose", "shop_rose" }, { "jasmine", "shop_rose" }, { "ful", "shop_bowl" }, { "garlic", "crop_onion" }, { "okra", "crop_generic" },
        { "buffalo", "animal_cow" }, { "donkey", "animal_horse" },
        // crafting (Resources/Data/Crafting/items.json)
        { "palm_trunk", "shop_log" }, { "palm_fibre", "shop_rope" }, { "palm_frond", "mazraa_leaf" }, { "wood", "shop_log" }, { "reed", "shop_straw" }, { "stone", "shop_stone" }, { "clay", "shop_compost" }, { "sand", "shop_compost" }, { "gypsum", "shop_sack_ca" }, { "salt", "shop_sack_s" }, { "iron_scrap", "shop_ingot" }, { "copper_scrap", "shop_ingot" }, { "herbs", "shop_neem" }, { "rice_sack", "shop_flour" }, { "beans", "shop_jar" }, { "coffee_beans", "shop_jar" }, { "tea_leaves", "shop_neem" }, { "spices", "shop_jar" }, { "rope", "shop_rope" }, { "wood_plank", "shop_plank" }, { "iron", "shop_ingot" }, { "copper", "shop_ingot" }, { "charcoal", "shop_stone" }, { "yarn", "shop_wool" }, { "glass", "shop_jar" }, { "lime", "shop_sack_lime" }, { "mud_brick", "shop_brick" }, { "fired_brick", "shop_brick" }, { "gravel", "shop_stone" }, { "mat", "shop_straw" }, { "basket", "shop_basket" }, { "clay_jar", "shop_jar" }, { "cloth", "shop_cloth" }, { "lantern", "shop_lantern" }, { "coffee_pot", "shop_coffee_pot" }, { "date_syrup", "shop_honey" }, { "bread", "shop_bread" }, { "ful_medames", "shop_bowl" }, { "kabsa", "shop_bowl" }, { "fish_rice", "shop_bowl" }, { "greens_stew", "shop_bowl" }, { "truffle_rice", "shop_bowl" }, { "stuffed_dates", "crop_dates" }, { "coffee", "shop_cup" }, { "tea", "shop_cup" }, { "lavender_tea", "shop_cup" }, { "herb_tea", "shop_cup" }, { "salted_laban", "milk" }, { "cool_date_drink", "shop_juice" }, { "axe_1", "shop_axe" }, { "axe_2", "shop_axe" }, { "axe_3", "shop_axe" }, { "pick_1", "shop_pick" }, { "pick_2", "shop_pick" }, { "pick_3", "shop_pick" }, { "sickle_1", "shop_sickle" }, { "sickle_2", "shop_sickle" }, { "sickle_3", "shop_sickle" }, { "shovel_1", "shop_shovel" }, { "shovel_2", "shop_shovel" }, { "shovel_3", "shop_shovel" }, { "bucket_1", "shop_bucket" }, { "rod_1", "shop_rod" }, { "bucket_2", "shop_bucket" }, { "rod_2", "shop_rod" },
    };

    /// <summary>Kit icon for a shop / storage id (animal_cow, crop_wheat, ...), with a generic fallback.</summary>
    public static string IconFor(string id)
    {
        if (string.IsNullOrEmpty(id)) return "coins";
        if (Icons.TryGetValue(id, out string own)) return own;
        if (id.StartsWith("craft_") || id.StartsWith("pantry_") || id.StartsWith("lease_")) { string part = IconFor(id.Substring(id.IndexOf('_') + 1)); if (part != "star") return part; }
        if (id.StartsWith("lease_")) id = id.Substring(6).ToLowerInvariant();
        if (id.StartsWith("leaseland_")) return "poi_field";
        if (id == "spreader" || id == "sprayer") return "implement_sprayer";
        if (id == "plow" || id == "seeder" || id == "cultivator") return "implement_" + id;
        if (id == "roller" || id == "mulcher" || id == "mower" || id == "baler" || id == "stonepicker" || id == "forks") return "implement_cultivator";
        if (id.StartsWith("fieldjob_")) return "implement_plow";
        if (id == "water") return "water";
        if (id == "capacity") return "vehicle_pickup";
        if (id == "growth") return "season";
        if (id == "eggs") return "egg";
        if (id == "crops") return "crop_tomato";
        if (id.StartsWith("lease_vehicle_")) id = id.Substring(6);
        if (id == "vehicle_combine") return "vehicle_harvester";
        if (id.StartsWith("vehicle_") && !UiKit.HasIcon(id)) return "vehicle_pickup";
        if (id.StartsWith("bank_loan")) return "loan";
        if (id.StartsWith("worker_")) return "worker";
        if (id.StartsWith("dates")) return "crop_dates";
        if (id.StartsWith("fish_")) return "animal_fish";
        if (id.StartsWith("seed_")) { string c = "crop_" + id.Substring(5); return UiKit.HasIcon(c) ? c : "seed_bag"; }
        foreach (string prefix in new[] { "animal_", "crop_", "vehicle_", "implement_", "" })
            if (UiKit.HasIcon(prefix + id)) return prefix + id;
        if (id.StartsWith("sapling_")) return id.StartsWith("sapling_palm") ? "crop_dates" : IconFor("sapling_lemon");
        switch (id)
        {
            case "buffalo": return "animal_cow";
            case "donkey": return UiKit.HasIcon("animal_horse") ? "animal_horse" : "animal_goat";
            case "proc_gin": return "crop_cotton";
            case "proc_rice": return "crop_rice";
            case "pantry_rice_sack": return "shop_flour";
            case "pantry_beans": case "pantry_coffee_beans": case "pantry_spices": return "shop_jar";
            case "pantry_tea_leaves": return "shop_neem";
            case "pantry_gypsum": return "shop_sack_ca";
            case "project_house": return "poi_home";
            case "project_shed": return "poi_barn";
            case "project_n_well": return "poi_well";
            case "project_n_lights": return "shop_lantern";
            case "project_n_clinic": return "shop_medicine";
            case "project_n_pitch": return "flag";
            case "project_flower": case "project_n_garden": return "shop_flowerpot";
            case "vehicle_trailer_flat": return "implement_trailer";
        }
        if (id.StartsWith("vehicle_truck")) return "vehicle_truck";
        if (id.StartsWith("vehicle_")) return "vehicle_pickup";
        if (id.StartsWith("project_")) return "poi_workshop";
        if (id.StartsWith("pantry_") || id.StartsWith("proc_")) return "shop_crate";
        return "star";
    }
}
