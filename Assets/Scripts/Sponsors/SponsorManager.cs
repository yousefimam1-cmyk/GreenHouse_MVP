using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable] public class SponsorBrand { public string id, module, slot, nameEn, nameAr, taglineEn, taglineAr; }
[Serializable] public class SponsorProduct { public string id, brand, kind, crop, page, nameEn, nameAr; public int amount, price; public float bonus; }
[Serializable] public class SponsorBrandFile { public SponsorBrand[] brands; public SponsorProduct[] products; }

/// <summary>
/// Sponsor brands from Resources/Data/sponsors.json ("brands" + "products"): branded seed packs, fertilizer and equipment
/// on the shop's normal pages (with bonuses; the brand is the item's second line) and the
/// "buySponsorItem" mission event. Walking or driving past a billboard (or buying) records the sponsor in the
/// collection book. Saved under mazraa.sponsor.*.
/// </summary>
[MazraaSystem(67)]
public class SponsorManager : MonoBehaviour
{
    public static SponsorManager Instance;
    /// <summary>Raised with the product id when a sponsor item is bought (analytics, missions).</summary>
    public static event Action<string> Purchased;

    public readonly List<SponsorBrand> Brands = new List<SponsorBrand>();
    public readonly List<SponsorProduct> Products = new List<SponsorProduct>();

    public int FertilizerCharges => SaveData.GetInt("mazraa.sponsor.fert", 0);
    private float fertBonus = 0.25f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Purchased = null;

    private void Awake()
    {
        Instance = this;
        var json = Resources.Load<TextAsset>("Data/sponsors");
        try
        {
            var f = json != null ? JsonUtility.FromJson<SponsorBrandFile>(json.text) : null;
            if (f != null && f.brands != null) Brands.AddRange(f.brands);
            if (f != null && f.products != null) Products.AddRange(f.products);
        }
        catch (Exception e) { Debug.LogError("[Sponsors] Invalid sponsors.json: " + e.Message); }
        foreach (var p in Products) RegisterShop(p);
    }

    private void Start()
    {
        FieldEvents.Harvested += OnFieldHarvested;
        GameEvents.Harvested += OnHarvested;
        InvokeRepeating(nameof(CheckBillboards), 3f, 1f);
    }

    private void OnDestroy()
    {
        FieldEvents.Harvested -= OnFieldHarvested;
        GameEvents.Harvested -= OnHarvested;
        if (Instance == this) Instance = null;
    }

    public SponsorBrand Brand(string id) => Brands.Find(b => b.id == id);
    public string BrandName(string id) { var b = Brand(id); string n = b != null ? SponsorSlots.Name(b.slot) : ""; return n != "" ? n : b == null ? id : Loc.Pick(b.nameEn, b.nameAr); }
    public static string Tagline(SponsorBrand b) => b == null ? "" : Loc.Pick(b.taglineEn, b.taglineAr);
    public static string ProductName(SponsorProduct p) => p == null ? "" : Loc.Pick(p.nameEn, p.nameAr);
    public bool Owns(string productId) => SaveData.GetInt("mazraa.sponsor.own." + productId, 0) > 0;

    // ---------------- shop ----------------

    private static void RegisterShop(SponsorProduct p)
    {
        string id = p.id;
        ShopCatalog.Register(new ShopEntry
        {
            id = id,
            category = string.IsNullOrEmpty(p.page) ? "Supplies" : p.page,
            name = () => { var m = Instance; var pr = m != null ? m.Products.Find(x => x.id == id) : null; return ProductName(pr); },
            info = () => { var m = Instance; var pr = m != null ? m.Products.Find(x => x.id == id) : null; return pr != null ? m.BrandName(pr.brand) : ""; },
            detail = () => Instance != null ? Instance.Detail(id) : "",
            info = () => { var m = Instance; var pr = m != null ? m.Products.Find(x => x.id == id) : null; return pr != null ? m.BrandName(pr.brand) : ""; },
            price = () => Instance != null ? Instance.PriceOf(id) : -1,
            blockReason = () => Instance != null && Instance.Owns(id) && Instance.IsEquipment(id) ? "Already owned" : null,
            onBought = () => { if (Instance != null) Instance.Bought(id); },
        });
    }

    private bool IsEquipment(string id) { var p = Products.Find(x => x.id == id); return p != null && p.kind == "equipment"; }

    private int PriceOf(string id)
    {
        var p = Products.Find(x => x.id == id);
        if (p == null || (p.kind == "equipment" && Owns(id))) return -1;
        return Prices.Cost(p.price);
    }

    private string Detail(string id)
    {
        var p = Products.Find(x => x.id == id);
        if (p == null) return "";
        if (p.kind == "fertilizer") return "(" + Loc.Raw("charges") + ": " + FertilizerCharges + ")";
        if (p.kind == "seeds" && EconomyManager.Instance != null) return "(" + EconomyManager.Instance.Seeds(p.crop) + ")";
        return "";
    }

    /// <summary>Apply a bought sponsor product (also used by tests).</summary>
    public void Bought(string id)
    {
        var p = Products.Find(x => x.id == id);
        if (p == null) return;
        var eco = EconomyManager.Instance;
        switch (p.kind)
        {
            case "seeds": if (eco != null) eco.AddSeeds(p.crop, Mathf.Max(1, p.amount)); break;
            case "fertilizer":
                fertBonus = p.bonus > 0f ? p.bonus : 0.25f;
                SaveData.SetInt("mazraa.sponsor.fert", FertilizerCharges + Mathf.Max(1, p.amount));
                SaveData.SetFloat("mazraa.sponsor.fertBonus", fertBonus);
                break;
            case "equipment": SaveData.SetInt("mazraa.sponsor.own." + p.id, 1); break;
        }
        int bought = SaveData.GetInt("mazraa.sponsor.purchases", 0) + 1;
        SaveData.SetInt("mazraa.sponsor.purchases", bought);
        SaveData.Save();
        CollectionBook.Record("sponsors", p.brand);
        GameEvents.RaiseCustom("buySponsorItem", 1f);
        if (Purchased != null) Purchased(id);
    }

    // ---------------- bonuses ----------------

    private float EquipmentBonus(string target)
    {
        float b = 0f;
        foreach (var p in Products) if (p.kind == "equipment" && p.crop == target && Owns(p.id)) b += p.bonus;
        return b;
    }

    private void OnFieldHarvested(FarmField plot, string crop, float kg)
    {
        var eco = EconomyManager.Instance;
        if (eco == null || kg <= 0f) return;
        float bonus = EquipmentBonus("field");
        int charges = FertilizerCharges;
        if (charges > 0)
        {
            bonus += SaveData.GetFloat("mazraa.sponsor.fertBonus", fertBonus);
            SaveData.SetInt("mazraa.sponsor.fert", charges - 1);
            SaveData.Save();
        }
        if (bonus > 0f) eco.AddGood(crop, kg * bonus);
    }

    private void OnHarvested(Cropbed bed, float kg)
    {
        if (bed == null || EconomyManager.Instance == null) return;
        float bonus = EquipmentBonus("greenhouse");
        if (bonus > 0f) EconomyManager.Instance.AddGood("crops", kg * bonus);
    }

    // ---------------- roadside boards (SponsorWorld builds them) ----------------

    /// <summary>Passing a roadside board records its brand in the collection book.</summary>
    private void CheckBillboards()
    {
        Transform p = Vehicle.Current != null ? Vehicle.Current.transform : CozyFx.Player;
        if (p == null) return;
        foreach (var bb in SponsorWorld.Boards)
            if (Vector3.Distance(bb.pos, p.position) < 30f)
                foreach (var b in Brands) if (Line(b.slot) == Line(bb.slot)) CollectionBook.Record("sponsors", b.id);
    }

    private static string Line(string slot) { int cut = slot != null ? slot.IndexOf('.') : -1; return cut > 0 ? slot.Substring(0, cut) : slot; }
}
