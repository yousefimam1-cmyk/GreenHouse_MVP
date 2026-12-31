using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A travelling trader at the farm gate every second game day until dusk, with four things (a decoration, two bags of seeds
/// or feed, a cure). The stock moves on each visit and comes round again, so nothing is ever missed for good.
/// Farm money only. The host sells; bought things are saved as mazraa.fl.trader.
/// </summary>
[MazraaSystem(83)]
public class TravellingTrader : MonoBehaviour
{
    public const string SaveKey = "mazraa.fl.trader";
    public static TravellingTrader Instance { get; private set; }
    public struct Good { public string label; public int price; public Action give; }

    public GameObject Person { get; private set; }
    public bool Here { get { var c = WorldClock.Instance; return c != null && ComeBackRules.TraderDay(c.Day) && c.DayProgress < ComeBackRules.TraderLeaves; } }
    private float timer;
    private int announced = -1;

    private void Awake()
    {
        Instance = this;
        NetActions.Register("trader.buy", NetPermission.Partner, OnBuy, 4f);
        NetWorld.Register(new SaveKeysSection("trader", 1f, () => { }, SaveKey));
    }
    private void OnDestroy() { if (Instance == this) Instance = null; }

    // "visit:mask" of what was bought on this visit
    private static int Bought(int visit)
    {
        var p = SaveData.GetString(SaveKey, "").Split(':');
        int v, m;
        return p.Length == 2 && int.TryParse(p[0], out v) && int.TryParse(p[1], out m) && v == visit ? m : 0;
    }
    public static bool Sold(int slot) => WorldClock.Instance != null && (Bought(ComeBackRules.Visit(WorldClock.Instance.Day)) & (1 << slot)) != 0;

    /// <summary>The four things of a visit.</summary>
    public List<Good> Stock(int visit)
    {
        var list = new List<Good>();
        var eco = EconomyManager.Instance;
        if (eco == null) return list;
        var decor = FarmLife.Data.decor;
        if (decor.Length > 0)
        {
            var d = decor[ComeBackRules.Stock(visit, 0, decor.Length)];
            list.Add(new Good { label = FarmLife.Pick(d.en, d.ar), price = Prices.Cost(Mathf.Max(50, d.price * 4 / 5)), give = () => { if (Decorations.Instance != null) Decorations.Instance.AddToStock(d.id); } });
        }
        var seeds = eco.AvailableFieldCrops();
        if (seeds.Count > 0)
        {
            var s = seeds[ComeBackRules.Stock(visit, 1, seeds.Count)];
            list.Add(new Good { label = Loc.Raw("Seeds") + ": " + FieldCropText.Name(s) + " x2", price = Mathf.Max(1, s.seedPrice * 9 / 5), give = () => eco.AddSeeds(s.id, 2) });
        }
        list.Add(new Good { label = Loc.Raw("Feed") + " +" + eco.Data.feed.units.ToString("0"), price = Mathf.Max(1, eco.Data.feed.price * 9 / 10), give = () => eco.AddFeed(eco.Data.feed.units) });
        var cures = CropsData.Data.cures;
        if (cures.Length > 0)
        {
            var c = cures[ComeBackRules.Stock(visit, 3, cures.Length)];
            list.Add(new Good { label = CropsData.Name(c), price = Mathf.Max(1, c.price * 9 / 10), give = () => { if (CropCareManager.Instance != null) CropCareManager.Instance.AddItem(c.id); } });
        }
        return list;
    }

    private string OnBuy(NetActor who, string[] args)
    {
        int slot;
        var eco = EconomyManager.Instance;
        if (!Here || eco == null || args.Length < 1 || !int.TryParse(args[0], out slot)) return "The trader has left";
        int visit = ComeBackRules.Visit(WorldClock.Instance.Day), mask = Bought(visit);
        var stock = Stock(visit);
        if (slot < 0 || slot >= stock.Count || (mask & (1 << slot)) != 0) return "Already bought";
        if (eco.Money < stock[slot].price) return "Not enough money";
        using (Ledger.As(Ledger.Other)) eco.AddMoney(-stock[slot].price);
        stock[slot].give();
        SaveData.SetString(SaveKey, visit + ":" + (mask | (1 << slot))); SaveData.Save();
        CozyFx.Alert(Loc.Display(Loc.Raw("Bought") + ": " + stock[slot].label));
        return null;
    }

    public void Open()
    {
        if (!Here) return;
        var stock = Stock(ComeBackRules.Visit(WorldClock.Instance.Day));
        var labels = new List<string>(); var acts = new List<Action>();
        for (int i = 0; i < stock.Count; i++)
        {
            int slot = i;
            string label = stock[i].label + "  -  " + (Sold(i) ? Loc.Raw("Sold") : stock[i].price.ToString("N0") + " " + Loc.Raw("SAR"));
            labels.Add(label); acts.Add(() => { if (!Sold(slot)) NetActions.Do("trader.buy", slot.ToString()); });
        }
        labels.Add(Loc.Raw("Goodbye")); acts.Add(null);
        ChoiceCard.Get().Show(Loc.Raw("Travelling trader"), Loc.Raw("New things every visit, and old ones come round again"), labels.ToArray(), acts.ToArray());
    }

    private void Update()
    {
        if ((timer -= Time.deltaTime) > 0f) return;
        timer = 1f;
        bool here = Here;
        if (!here) { if (Person != null) { Destroy(Person); Person = null; } return; }
        if (Person == null) Arrive();
    }

    private static Vector3 Gate()
    {
        Vector3 at = FarmPlan.On ? FarmPlan.Flat("gate") + new Vector3(3.5f, 0f, -2f) : CozyFx.FarmStart + new Vector3(-6f, 0f, 3f);
        return Build.OnGround(at);
    }

    private void Arrive()
    {
        var actor = Actor.Spawn("Characters/character-male-c", 1.7f, false, ActorMode.Wander, Gate());
        if (actor != null) { Person = actor.gameObject; actor.radius = 0.5f; actor.speed = 0.3f; }
        else { Person = new GameObject("Trader"); Person.transform.position = Gate(); CozyFx.PrimitivePerson(Person.transform, Appearance.ThobeColors[3]); }
        Person.name = "Travelling trader";
        AppearancePanel.DressNpc(Person, false, 2);
        var wood = Build.Mat(new Color(0.5f, 0.32f, 0.18f), 0.15f);
        Build.Part(PrimitiveType.Cube, Person.transform, new Vector3(1.1f, 0.45f, 0f), new Vector3(1f, 0.5f, 0.7f), wood, "Cart");
        Build.Part(PrimitiveType.Cube, Person.transform, new Vector3(1.1f, 0.85f, 0f), new Vector3(0.7f, 0.3f, 0.5f), Build.Mat(new Color(0.75f, 0.2f, 0.45f), 0.3f), "Cloth");
        CozyFx.DataLabel(Person.transform, new Vector3(0, 2.3f, 0), () => Loc.Raw("Travelling trader"), 2f, new Color(1f, 0.85f, 0.4f));
        CozyFx.MakeInteractable(Person, new Vector3(0, 0.9f, 0), new Vector3(0.9f, 1.8f, 0.9f), () => Loc.T("[E] See the trader's goods"), Open);
        int day = WorldClock.Instance.Day;
        if (announced == day) return;
        announced = day;
        var clip = VehicleHorn.Clip(294f);
        if (clip != null) { var a = Person.AddComponent<AudioSource>(); a.spatialBlend = 0.5f; a.maxDistance = 80f; a.PlayOneShot(clip, 0.6f); }
        WorldBark.Say(Person.transform, ("Come and see, good people!", "حياكم شوفوا البضاعة"));
        CozyFx.Alert(Loc.T("The travelling trader is at your gate until evening"));
    }
}
