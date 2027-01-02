using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// J = collection book: crops harvested (greenhouse + fields), animals owned, fish caught (GameEvents.Custom "catchFish",
/// or "catchFish:&lt;species&gt;"), sponsors met, plus feats. Shows a percentage complete. Saved under mazraa.cozy.book.*.
/// </summary>
[MazraaSystem(65)]
public class CollectionBook : MonoBehaviour
{
    public static CollectionBook Instance;
    public PagePanel Panel { get; private set; }

    public static readonly string[] Categories = { "crops", "animals", "fish", "sponsors", "feats", "rare", "trees", "finds", "chicks" };
    private readonly Dictionary<string, HashSet<string>> found = new Dictionary<string, HashSet<string>>();
    private readonly List<CropProfile> greenhouseCrops = new List<CropProfile>();
    public int FishCaught { get; private set; }

    private void Awake()
    {
        Instance = this;
        Load();
        var json = Resources.Load<TextAsset>("Data/crop_profiles");
        try { var f = json != null ? JsonUtility.FromJson<CropDatabaseFile>(json.text) : null; if (f != null && f.crops != null) greenhouseCrops.AddRange(f.crops); }
        catch (System.Exception) { }
    }

    private void Load()
    {
        found.Clear();
        foreach (var c in Categories) found[c] = CozyFx.LoadSet("mazraa.cozy.book." + c);
        FishCaught = SaveData.GetInt("mazraa.cozy.book.fishCount", 0);
    }

    private void Start()
    {
        Panel = new PagePanel(FarmInfoScreen.Page.Book, PlainText);
        GameEvents.Harvested += OnHarvested;
        FieldEvents.Harvested += OnFieldHarvested;
        GameEvents.Custom += OnCustom;
        GameEvents.AnimalBorn += OnAnimal;
        GameEvents.UpgradeBought += OnBought;
        GameEvents.PurchaseUndone += OnUndone;
        GameEvents.NewGameStarted += OnNewGame;
        InvokeRepeating(nameof(CheckAnimals), 3f, 5f);
    }

    private void OnDestroy()
    {
        GameEvents.Harvested -= OnHarvested;
        FieldEvents.Harvested -= OnFieldHarvested;
        GameEvents.Custom -= OnCustom;
        GameEvents.AnimalBorn -= OnAnimal;
        GameEvents.UpgradeBought -= OnBought;
        GameEvents.PurchaseUndone -= OnUndone;
        GameEvents.NewGameStarted -= OnNewGame;
        if (Instance == this) Instance = null;
    }

    private void OnNewGame() { boughtNew = ""; Load(); }

    /// <summary>Add an entry (category: crops, animals, fish, sponsors, feats). Returns true when it is new.</summary>
    public static bool Record(string category, string id)
    {
        var b = Instance;
        if (b == null || string.IsNullOrEmpty(id) || !b.found.ContainsKey(category)) return false;
        if (!b.found[category].Add(id)) return false;
        CozyFx.SaveSet("mazraa.cozy.book." + category, b.found[category]);
        CozyFx.Alert(Loc.Display(Loc.Raw("New in your collection book") + ": " + b.EntryName(category, id)));
        return true;
    }

    public bool Has(string category, string id) => found.ContainsKey(category) && found[category].Contains(id);
    public int Count(string category) => found.ContainsKey(category) ? found[category].Count : 0;

    private void OnHarvested(Cropbed bed, float kg) { if (bed != null && bed.Crop != null) Record("crops", bed.Crop.id); }
    private void OnFieldHarvested(FarmField p, string crop, float kg) => Record("crops", crop);
    private void OnAnimal(string id) => CheckAnimals();

    private string boughtNew = "";   // the entry the last purchase opened: taking the purchase back closes it again
    private void OnBought(string id)
    {
        bool had = Has("animals", id);
        CheckAnimals();
        boughtNew = !had && Has("animals", id) ? id : "";
    }
    private void OnUndone(string id, int refund)
    {
        if (boughtNew == "" || boughtNew != id) return;
        boughtNew = "";
        if (EconomyManager.Instance != null && EconomyManager.Instance.Owned(id) > 0) return;
        found["animals"].Remove(id);
        CozyFx.SaveSet("mazraa.cozy.book.animals", found["animals"]);
    }

    private void OnCustom(string type, float amount)
    {
        if (type == null) return;
        if (type == "catchFish" || type.StartsWith("catchFish:"))
        {
            FishCaught += Mathf.Max(1, Mathf.RoundToInt(amount));
            SaveData.SetInt("mazraa.cozy.book.fishCount", FishCaught);
            SaveData.Save();
            Record("fish", type == "catchFish" ? "fish" : type.Substring("catchFish:".Length));
        }
    }

    private void CheckAnimals()
    {
        var eco = EconomyManager.Instance;
        if (eco == null) return;
        foreach (var a in eco.Data.animals) if (eco.Owned(a.id) > 0) Record("animals", a.id);
    }

    // ---------------- totals ----------------

    public int Total(string category)
    {
        var eco = EconomyManager.Instance;
        switch (category)
        {
            case "crops": return greenhouseCrops.Count + (eco != null ? eco.AvailableFieldCrops().Count + (eco.Good("dates") != null ? 1 : 0) : 0);
            case "animals": return eco != null ? eco.Data.animals.Length : 0;
            case "fish":
                int fishGoods = 0;
                if (eco != null) foreach (var g in eco.Data.goods) if (g.id.Contains("fish")) fishGoods++;
                return Mathf.Max(Count("fish"), fishGoods);     // 0 when no fishing in this build: not counted
            case "sponsors": return SponsorManager.Instance != null ? SponsorManager.Instance.Brands.Count : 0;
            case "feats": return 2;   // falconer, Mazraa Academy
            case "rare": return ComeBackRules.Rare.Length;
            case "finds": return Count("finds");   // open ended: shows what you have
            case "chicks": return GrowCore.Breeds.Length;
            case "trees": int trees = 0; foreach (var t in CropsData.Data.trees) if (Regions.Allows(t.regions)) trees++; return trees;
        }
        return 0;
    }

    /// <summary>0..100 over every entry that can be collected in this build.</summary>
    public float Percent
    {
        get
        {
            int have = 0, total = 0;
            foreach (var c in Categories) { int t = Total(c); if (t <= 0) continue; total += t; have += Mathf.Min(Count(c), t); }
            return total == 0 ? 0f : 100f * have / total;
        }
    }

    private string EntryName(string category, string id)
    {
        var eco = EconomyManager.Instance;
        switch (category)
        {
            case "crops":
                var fc = eco != null ? eco.FieldCrop(id) : null;
                if (fc != null) return FieldCropText.Name(fc);
                if (id == "dates" && eco != null && eco.Good("dates") != null) return EconomyManager.GoodName(eco.Good("dates"));
                var gc = greenhouseCrops.Find(c => c.id == id);
                return gc != null ? Loc.CropName(gc) : id;
            case "animals": return eco != null && eco.Animal(id) != null ? EconomyManager.AnimalName(eco.Animal(id)) : id;
            case "fish":
                var g = eco != null ? eco.Good(id) : null;
                return g != null ? EconomyManager.GoodName(g) : (id == "fish" ? Loc.Raw("Fish") : id);
            case "sponsors": return SponsorManager.Instance != null ? SponsorManager.Instance.BrandName(id) : id;
            case "feats": return Loc.Raw(id == "falconer" ? "Falconer" : id);
            case "rare": return RareCrops.Name(System.Array.IndexOf(ComeBackRules.Rare, id));
            case "finds": return id.StartsWith("rank") ? Loc.Raw(ComeBackRules.Ranks[Mathf.Clamp(id[4] - '0', 0, 4)]) : id.StartsWith("graft ") ? Loc.Raw("Grafted") + " " + Loc.Raw(id.Substring(6)) : Loc.Raw(id);
            case "chicks": return Loc.Raw(id);
            case "trees": return CropsData.Tree(id) != null ? CropsData.Name(CropsData.Tree(id)) : id;
        }
        return id;
    }

    // ---------------- panel ----------------

    private void Update()
    {
        if (Panel == null || !CozyKeys.Down("j")) return;
        if (Panel.IsOpen) Panel.Close();
        else if (CozyKeys.Free && Vehicle.Current == null) Open();   // driving: J calls the hired driver
    }

    public void Open() => Panel.Open();

    private static readonly string[] Names = { "Crops harvested", "Animals raised", "Fish caught", "Sponsors met", "Feats", "Rare harvests", "Trees planted", "Finds", "Chicks" }, Icons = { "crop_wheat", "animal_cow", "animal_fish", "friends", "medal_gold", "medal_gold", "crop_dates", "sacks", "animal_chicken" };

    /// <summary>The page of the menu: a line per kind with how much of it is found, beside it the things themselves.</summary>
    public void Table(TablePage t, int sel)
    {
        PageTables.Cols(t, new[] { 4f, 1.8f, 3f }, "Collection", "Found", "");
        for (int i = 0; i < Categories.Length; i++)
        {
            int have = Count(Categories[i]), all = Total(Categories[i]);
            PageTables.Row(t, "", Icons[i], UiText.T(Names[i]), have + " / " + all, all > 0 ? PageTables.Bar(have / (float)all, UiTheme.Accent) : "");
        }
        if (sel < 0 || sel >= Categories.Length) return;
        string c = Categories[sel]; var d = t.detail = new TableDetail { eyebrow = UiText.T(Names[sel]), title = Loc.Display(Loc.Raw("Collection book") + "  " + Mathf.FloorToInt(Percent) + "%"), gallery = new List<TableDetail.Shown>() };
        if (c == "fish") { d.icon = "animal_fish"; d.Add("animal_fish", Loc.Display(FishCaught.ToString("N0"))); }
        var eco = EconomyManager.Instance;
        if (c == "crops")
        {
            foreach (var g in greenhouseCrops) d.gallery.Add(new TableDetail.Shown { item = g.id, icon = ItemCard.IconFor("seed_" + g.id), have = Has(c, g.id) });
            if (eco != null) foreach (var f in eco.AvailableFieldCrops()) d.gallery.Add(new TableDetail.Shown { item = f.id, icon = ItemCard.IconFor("seed_" + f.id), have = Has(c, f.id) });
            if (eco != null && eco.Good("dates") != null) d.gallery.Add(new TableDetail.Shown { item = "dates", icon = "crop_dates", have = Has(c, "dates") });
        }
        else if (c == "animals" && eco != null) foreach (var a in eco.Data.animals) d.gallery.Add(new TableDetail.Shown { item = a.id, icon = ItemCard.IconFor(a.id), have = Has(c, a.id) });
        else if (c == "rare") foreach (var r in ComeBackRules.Rare) d.gallery.Add(new TableDetail.Shown { item = r, icon = "medal_gold", have = Has(c, r) });
        else if (c == "trees") foreach (var tr in CropsData.Data.trees) { if (Regions.Allows(tr.regions)) d.gallery.Add(new TableDetail.Shown { item = tr.id, icon = "crop_dates", have = Has(c, tr.id) }); }
        else if (c == "fish" && eco != null) foreach (var g in eco.Data.goods) { if (g.id.Contains("fish")) d.gallery.Add(new TableDetail.Shown { item = g.id, icon = "animal_fish", have = Has(c, g.id) }); }
        else foreach (var id in found[c]) d.Add(Icons[sel], Loc.Display(EntryName(c, id)));
    }

    private string PlainText()
    {
        var lines = new List<string>();
        var eco = EconomyManager.Instance;
        lines.Add(Section("crops", "Crops harvested"));
        var crops = new List<string>();
        foreach (var c in greenhouseCrops) crops.Add((Has("crops", c.id) ? "+ " : "- ") + Loc.CropName(c));
        if (eco != null) foreach (var c in eco.AvailableFieldCrops()) crops.Add((Has("crops", c.id) ? "+ " : "- ") + FieldCropText.Name(c));
        if (eco != null && eco.Good("dates") != null) crops.Add((Has("crops", "dates") ? "+ " : "- ") + EconomyManager.GoodName(eco.Good("dates")));
        lines.Add("   " + string.Join("   ", crops.ToArray()));
        lines.Add(Section("animals", "Animals raised"));
        var animals = new List<string>();
        if (eco != null) foreach (var a in eco.Data.animals) animals.Add((Has("animals", a.id) ? "+ " : "- ") + EconomyManager.AnimalName(a));
        lines.Add("   " + string.Join("   ", animals.ToArray()));
        lines.Add(Total("fish") > 0 ? Section("fish", "Fish caught") + "   (" + FishCaught + ")" : Loc.Raw("Fish caught") + ": " + Loc.Raw("none yet"));
        lines.Add(Section("sponsors", "Sponsors met"));
        var sp = new List<string>();
        foreach (var id in found["sponsors"]) sp.Add(EntryName("sponsors", id));
        if (sp.Count > 0) lines.Add("   " + string.Join("   ", sp.ToArray()));
        lines.Add(Section("feats", "Feats"));
        return Loc.Raw("Collection book") + "  " + Mathf.FloorToInt(Percent) + "%\n" + string.Join("\n", lines.ToArray());
    }

    private string Section(string category, string key) => Loc.Raw(key) + ": " + Count(category) + "/" + Total(category);
}
