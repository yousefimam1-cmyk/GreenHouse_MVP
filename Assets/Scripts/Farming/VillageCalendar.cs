using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The days that are not like the others, told the evening before: every 7th day a market (Najd: the camel market, Delta: the
/// fair ground) from 08:00 to 12:00 with an auction of three animals, a truck race and better prices; in the Delta the
/// neighbours open the canal gates together on every water turn at 20:00. When the main story has ended, a season commission
/// is always open (feed a wedding, rebuild the fort...), one after the other. Missing any of it costs nothing.
/// </summary>
[MazraaSystem(77)]
public class VillageCalendar : MonoBehaviour
{
    public static VillageCalendar Instance { get; private set; }
    public const int MarketEvery = 7;
    public const float Opens = 2f / 24f, Closes = 6f / 24f;   // 08:00 - 12:00
    public const float MarketPrice = 1.1f, BidStep = 0.05f, MaxValue = 1.3f;
    private const string NextKey = "mazraa.village.next", CountKey = "mazraa.village.count", LotKey = "mazraa.village.lot";

    public CozyPanel Panel { get; private set; }
    public int Lot { get; private set; }             // 0..2, 3 = over
    public int Bid { get; private set; }
    public bool Mine { get; private set; }
    public AnimalDef Animal { get; private set; }
    private GameObject ring; private float slow, answerAt; private int limit; private bool raced;

    private static WorldClock Clock => WorldClock.Instance;
    private static bool Delta => Regions.CurrentId == "nile_delta";

    private void Awake() { Instance = this; Panel = new CozyPanel(transform, "Market day UI", 760f); MarketManager.PriceMultipliers.Remove(Better); MarketManager.PriceMultipliers.Add(Better); }
    private void OnDestroy() { if (Instance == this) Instance = null; MarketManager.PriceMultipliers.Remove(Better); }
    private void OnEnable() { WorldClock.DayStarted += OnDay; StoryManager.SideEnded += OnEnded; GameEvents.NewGameStarted += OnNewGame; GameEvents.RegionChanged += OnRegion; }
    private void OnDisable() { WorldClock.DayStarted -= OnDay; StoryManager.SideEnded -= OnEnded; GameEvents.NewGameStarted -= OnNewGame; GameEvents.RegionChanged -= OnRegion; }
    private void OnNewGame() { SaveData.DeleteKey(NextKey); SaveData.DeleteKey(CountKey); SaveData.DeleteKey(LotKey); OnRegion(""); }
    private void OnRegion(string id) { if (ring != null) Destroy(ring); ring = null; if (Panel != null) Panel.Close(); Lot = 0; }

    // ------------------------------------------------------------------ the calendar

    public static bool IsMarketDay(int day) => day > 1 && day % MarketEvery == 0;
    public static bool IsWaterNight(int day) { var r = Regions.Current; return Delta && r != null && r.canalEvery > 0 && day > 1 && day % EventDirector.CanalEvery(r) == 0; }
    public static string MarketPlace => Delta ? "moulid" : "camel_market";
    public bool MarketOpen => Clock != null && IsMarketDay(Clock.Day) && Clock.DayProgress >= Opens && Clock.DayProgress < Closes;
    private static float Better(string good) => Instance != null && Clock != null && IsMarketDay(Clock.Day) ? MarketPrice : 1f;
    private static string PlaceName()
    {
        var w = OpenWorld.Instance;
        if (w != null && w.IsBuilt) foreach (var p in w.Layout.Pois) if (p.id == MarketPlace) return Loc.IsArabic ? p.nameAr : p.nameEn;
        return Delta ? (Loc.IsArabic ? "ساحة المولد" : "Fair Ground") : Loc.IsArabic ? "سوق الإبل" : "Camel Market";
    }

    /// <summary>What is special tomorrow (translated, not shaped); the evening before it is told.</summary>
    public static List<string> About(int day)
    {
        var l = new List<string>();
        if (IsMarketDay(day)) l.Add(string.Format(Loc.Raw("Market day tomorrow: {0}, 08:00 - 12:00"), PlaceName()));
        if (IsWaterNight(day)) l.Add(Loc.Raw("Water night tomorrow at 20:00"));
        return l;
    }

    private void OnDay(int day)
    {
        if (NetSession.IsClient || Instance != this) return;
        SaveData.SetInt(LotKey, 0); Lot = 0; raced = false; Panel.Close(); if (ring != null) Destroy(ring); ring = null;
        var s = StoryManager.Instance; if (s == null || s.File == null) return;
        if (s.Side != null && s.File.events != null && Array.IndexOf(s.File.events, s.Side) >= 0) s.DropSide();   // yesterday's evening is over
        Commission(day);
    }

    // After the last page of the story: one season job after the other.
    private void Commission(int day)
    {
        var s = StoryManager.Instance;
        if (!s.AllDone || s.Commission != null || s.File.commissions == null || s.File.commissions.Length == 0 || day < SaveData.GetInt(NextKey, 0)) return;
        var m = s.File.commissions[SaveData.GetInt(CountKey, 0) % s.File.commissions.Length];
        if (s.StartSide(m.id)) CozyFx.Alert(Loc.Display(string.Format(Loc.Raw("A new season job: {0}"), Loc.IsArabic ? m.titleAr : m.titleEn)));
    }

    private void OnEnded(string id, bool done)
    {
        var s = StoryManager.Instance; if (Instance != this || s == null || s.File == null || !done) return;
        if (s.File.commissions != null && Array.FindIndex(s.File.commissions, m => m.id == id) >= 0)
        {
            SaveData.SetInt(CountKey, SaveData.GetInt(CountKey, 0) + 1);
            SaveData.SetInt(NextKey, CozyFx.Today + 1);
        }
        if (id == "de_night" && FarmFields.Instance != null)
            foreach (var f in FarmFields.Instance.Fields) for (int i = 0; i < f.Cells; i++) { if (f.Get(FieldLayer.Moisture, i) < 0.95f) f.Set(FieldLayer.Moisture, i, 0.95f); f.Touch(i); }
    }

    private void Update()
    {
        if (Panel.IsOpen) { AuctionInput(); return; }
        slow -= Time.deltaTime;
        if (slow > 0f || Clock == null || NetSession.IsClient) return;
        slow = 1f;
        var s = StoryManager.Instance;
        if (OpenWorld.Instance != null && !OpenWorld.Instance.IsBuilt) return;
        if (IsWaterNight(Clock.Day) && Clock.IsNight && Clock.DayProgress < 0.75f && s != null && s.Side == null && SaveData.GetInt("mazraa.village.night", 0) != Clock.Day && s.StartSide("de_night"))
        {
            SaveData.SetInt("mazraa.village.night", Clock.Day);
            CozyFx.Alert(Loc.Display(Loc.Raw("Water night tonight at 20:00 - meet at your field")));
        }
        bool open = MarketOpen;
        if (!open) { if (ring != null) { Destroy(ring); ring = null; } return; }
        if (ring == null) BuildRing();
        if (!raced && !Delta && s != null && s.Side == null && Near(160f)) raced = s.StartSide("ne_race");
    }
    private bool Near(float m)
    {
        if (ring == null) return false;
        Vector3 at = Vehicle.Current != null ? Vehicle.Current.transform.position : CozyFx.Player != null ? CozyFx.Player.position : Vector3.zero;
        return (at - ring.transform.position).sqrMagnitude < m * m;
    }

    // ------------------------------------------------------------------ the auction

    public GameObject Ring => ring;
    private void BuildRing()
    {
        Lot = SaveData.GetInt(LotKey, 0);
        Vector3 at = FarmProps.Spot(StoryManager.PlaceOf(MarketPlace), 10f, 80f, 6f, 45f);
        ring = FarmProps.Create("ring", at, 0f, transform);
        if (ring == null) return;
        var models = new[] { "character-male-a", "character-male-c", "character-female-d", "character-male-a", "character-male-c", "character-female-b", "character-male-c", "character-male-a" };
        for (int i = 0; i < models.Length; i++)   // people around the ring
        {
            float a = i * Mathf.PI * 2f / models.Length; Vector3 p = Build.OnGround(at + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 6.2f);
            var actor = Actor.Spawn("Characters/" + models[i], 1.6f, true, ActorMode.Stand, p, ring.transform);
            if (actor == null) continue;
            AppearancePanel.DressNpc(actor.gameObject, models[i].Contains("female"), i + 11);
            actor.transform.rotation = Quaternion.LookRotation(new Vector3(at.x - p.x, 0f, at.z - p.z));
        }
        CozyFx.MakeInteractable(ring, new Vector3(0f, 1f, 0f), new Vector3(10f, 2f, 10f), () => Lot < 3 ? Loc.T("[E] Join the auction") : Loc.T("The auction is over for today"), Join);
        ring.GetComponent<BoxCollider>().isTrigger = true;
        CozyFx.DataLabel(ring.transform, new Vector3(0f, 3.4f, 0f), () => Loc.T("Market day"), 3f, new Color(1f, 0.85f, 0.5f));
        MinimapIcon.Add(ring, MinimapIconKind.Custom, new Color(1f, 0.75f, 0.2f), "$", 22f);
        CozyFx.Alert(Loc.Display(Loc.Raw("Market day") + ": " + PlaceName()));
    }

    /// <summary>The three animals of a market day: what the map sells, dearest last.</summary>
    public static List<AnimalDef> Lots(int day)
    {
        var l = new List<AnimalDef>(); var eco = EconomyManager.Instance; if (eco == null) return l;
        foreach (var a in eco.Data.animals) if (Prices.Sold("animal." + a.id) && Regions.Allows(a.regions) && a.id != "chicken") l.Add(a);
        l.Sort((x, y) => x.price.CompareTo(y.price));
        while (l.Count > 3) l.RemoveAt((day / MarketEvery) % (l.Count - 1));
        return l;
    }

    public void Join()
    {
        if (Lot >= 3) { CozyFx.Alert(Loc.T("The auction is over for today")); return; }
        Panel.Open(); NextLot();
    }

    private void NextLot()
    {
        var lots = Lots(Clock.Day);
        if (Lot >= 3 || Lot >= lots.Count) { Lot = 3; SaveData.SetInt(LotKey, 3); Panel.Close(); return; }
        Animal = lots[Lot];
        var rnd = new System.Random(Clock.Day * 31 + Lot * 977);
        limit = Mathf.RoundToInt(Animal.price * Mathf.Lerp(0.6f, MaxValue, (float)rnd.NextDouble()));   // where the other buyer stops
        Bid = Mathf.RoundToInt(Animal.price * 0.5f / 10f) * 10; Mine = false; answerAt = 0f;
        Show();
    }
    public int NextBid => Bid + Mathf.Max(10, Mathf.RoundToInt(Animal.price * BidStep / 10f) * 10);

    private void Show()
    {
        var lines = new List<string>
        {
            string.Format(Loc.Raw("Lot {0} of 3: {1}"), Lot + 1, EconomyManager.AnimalName(Animal)),
            string.Format(Loc.Raw("Highest bid: {0} {1} - {2}"), Bid.ToString("N0"), Loc.Raw("SAR"), Loc.Raw(Mine ? "you" : "another buyer")),
        };
        Panel.Show(Loc.Raw("Market day"), lines, string.Format(Loc.Raw("[1] Bid {0}   [2] Let it go   [Esc] Leave"), NextBid.ToString("N0")));
    }

    private void AuctionInput()
    {
        if (Panel.CloseRequested) { Panel.Close(); return; }
        int d = CozyKeys.Digit();
        if (d == 1) Raise(); else if (d == 2) LetGo();
        if (Mine && Time.unscaledTime >= answerAt) Rival();
    }

    /// <summary>Bid one step more. False when the pen or the purse says no.</summary>
    public bool Raise()
    {
        var eco = EconomyManager.Instance;
        if (Mine || Animal == null || eco == null) return false;
        if (eco.Money < NextBid || eco.Owned(Animal.id) >= Animal.max || NextBid > Animal.price * MaxValue + 10) { CozyFx.Alert(Loc.T("The pen is full or the purse is empty")); return false; }
        Bid = NextBid; Mine = true; answerAt = Time.unscaledTime + 1.2f;
        Show();
        return true;
    }

    /// <summary>The other buyer answers, or lets the hammer fall for you.</summary>
    public void Rival()
    {
        if (!Mine) return;
        if (NextBid <= limit) { Bid = NextBid; Mine = false; Show(); return; }
        var eco = EconomyManager.Instance;
        if (eco.Spend(Bid))
        {
            eco.AddAnimal(Animal.id);
            if (AnimalPen.Instance != null) AnimalPen.Instance.SyncAnimals(true);
            CozyFx.Alert(Loc.Display(EconomyManager.AnimalName(Animal) + ": " + string.Format(Loc.Raw("Sold to you for {0} {1}"), Bid.ToString("N0"), Loc.Raw("SAR"))));
            GameEvents.RaiseCustom("auctionWon", 1f);
        }
        Done();
    }

    public void LetGo()
    {
        if (Mine) return;
        CozyFx.Alert(Loc.Display(EconomyManager.AnimalName(Animal) + ": " + string.Format(Loc.Raw("Another buyer took it for {0} {1}"), Bid.ToString("N0"), Loc.Raw("SAR"))));
        Done();
    }
    private void Done() { Lot++; SaveData.SetInt(LotKey, Lot); NextLot(); }
}
