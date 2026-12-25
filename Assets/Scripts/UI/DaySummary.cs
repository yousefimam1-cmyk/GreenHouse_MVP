using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>What happened on one in-game day (kept in the save so quitting mid-day loses nothing).</summary>
public class DayStats
{
    public int day, earned, spent, missions, born, deliveries;
    public float harvestKg, soldKg;
    public int Net => earned - spent;
    public bool Empty => earned == 0 && spent == 0 && missions == 0 && born == 0 && deliveries == 0 && harvestKg <= 0f && soldKg <= 0f;
}

/// <summary>
/// End-of-day summary: when a new day starts, a card at the top of the screen shows yesterday's income, spending,
/// net (counted up), harvest, sales, missions and births, then today's season / weather and the next mission.
/// It never pauses or takes the controls (the player may be driving): it closes by itself after a few seconds or with
/// [Backspace] / D-pad down (not while a panel such as the shop is open on top of it: the key belongs to that panel). Settings > Game > Day summary turns it off. Not shown to co-op guests.
/// </summary>
[MazraaSystem(69)]
public class DaySummary : MonoBehaviour
{
    private const string K = "mazraa.daysum.";
    public const float ShowSeconds = 12f;
    /// <summary>Show the card by itself on a new day (suites that simulate many days turn it off).</summary>
    public static bool AutoShow = true;

    public static DaySummary Instance { get; private set; }
    public DayStats Today { get; private set; } = new DayStats();
    public DayStats Last { get; private set; }
    public bool IsOpen { get; private set; }

    private Canvas canvas;
    private RectTransform panel;
    private TextMeshProUGUI body, netText;
    private int lastBalance = int.MinValue;
    private bool pending;
    private float closeAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { AutoShow = true; }

    private void Awake() => Instance = this;
    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void OnEnable()
    {
        GameEvents.MoneyChanged += OnMoney;
        GameEvents.PurchaseUndone += OnUndone;
        GameEvents.Harvested += OnHarvested;
        GameEvents.Delivered += OnDelivered;
        GameEvents.MissionCompleted += OnMission;
        GameEvents.AnimalBorn += OnBorn;
        GameEvents.NewGameStarted += OnNewGame;
        WorldClock.DayStarted += OnDay;
        Loc.OnLanguageChanged += Refresh;
    }

    private void OnDisable()
    {
        GameEvents.MoneyChanged -= OnMoney;
        GameEvents.PurchaseUndone -= OnUndone;
        GameEvents.Harvested -= OnHarvested;
        GameEvents.Delivered -= OnDelivered;
        GameEvents.MissionCompleted -= OnMission;
        GameEvents.AnimalBorn -= OnBorn;
        GameEvents.NewGameStarted -= OnNewGame;
        WorldClock.DayStarted -= OnDay;
        Loc.OnLanguageChanged -= Refresh;
    }

    private void Start()
    {
        Today = new DayStats
        {
            day = WorldClock.Instance != null ? WorldClock.Instance.Day : 1,
            earned = SaveData.GetInt(K + "earned", 0), spent = SaveData.GetInt(K + "spent", 0), missions = SaveData.GetInt(K + "missions", 0),
            born = SaveData.GetInt(K + "born", 0), deliveries = SaveData.GetInt(K + "deliveries", 0),
            harvestKg = SaveData.GetFloat(K + "kg", 0f), soldKg = SaveData.GetFloat(K + "sold", 0f),
        };
        if (EconomyManager.Instance != null) lastBalance = EconomyManager.Instance.Money;
    }

    private void Store()
    {
        SaveData.SetInt(K + "earned", Today.earned); SaveData.SetInt(K + "spent", Today.spent); SaveData.SetInt(K + "missions", Today.missions);
        SaveData.SetInt(K + "born", Today.born); SaveData.SetInt(K + "deliveries", Today.deliveries);
        SaveData.SetFloat(K + "kg", Today.harvestKg); SaveData.SetFloat(K + "sold", Today.soldKg);
    }

    private void OnMoney(int balance) => Track(balance);
    // a refund is not income: it takes the spending back (bought just before midnight: only the part booked today)
    private void OnUndone(string id, int refund) { int n = Mathf.Min(refund, Mathf.Min(Today.earned, Today.spent)); Today.earned -= n; Today.spent -= n; Store(); }

    /// <summary>Book the change since the last known balance (from the money event, or the per-frame check below).</summary>
    private void Track(int balance)
    {
        if (lastBalance != int.MinValue && Ledger.Current != Ledger.Skip)   // starting capital and free-play top-ups are not income
        {
            int d = balance - lastBalance;
            if (d > 0) Today.earned += d; else Today.spent -= d;
            if (d != 0) Store();
        }
        lastBalance = balance;
    }
    private void OnHarvested(Cropbed bed, float kg) { Today.harvestKg += kg; Store(); }
    private void OnDelivered(float kg, int money) { Today.soldKg += kg; Today.deliveries++; Store(); }
    private void OnMission(MissionDef m) { Today.missions++; Store(); }
    private void OnBorn(string id) { Today.born++; Store(); }
    private void OnNewGame()
    {
        Today = new DayStats { day = 1 }; Last = null; pending = false;
        lastBalance = EconomyManager.Instance != null ? EconomyManager.Instance.Money : int.MinValue;
        Close();
    }

    private void OnDay(int day)
    {
        Last = Today; Last.day = Mathf.Max(1, day - 1);
        Today = new DayStats { day = day };
        Store();
        if (AutoShow && GameSettings.DaySummary && !SaveData.InSession && day > 1) pending = true;
    }

    private void Update()
    {
        // some systems change the balance without the money event (loans, co-op sync): one int compare a frame catches them
        if (EconomyManager.Instance != null && EconomyManager.Instance.Money != lastBalance) Track(EconomyManager.Instance.Money);
        if (pending && !IsOpen && !GameMenu.IsOpen && !LoadingScreen.Visible && !CutsceneDirector.Busy && Time.timeScale > 0f) { pending = false; Open(); }
        if (!IsOpen) return;
        // panels are drawn over this card (shop 60, farm menu 62, pause 90; the card is 46) and Backspace there means "Undo"
        bool covered = GameMenu.IsOpen || (UIManager.Instance != null && UIManager.Instance.IsUIOpened);
        if (Time.unscaledTime >= closeAt || (!covered && (MenuNav.TutorialClose() || MenuNav.TutorialNext()))) Close();
    }

    /// <summary>Show the card for the last finished day (does nothing before the first night).</summary>
    public void Open()
    {
        if (Last == null) return;
        Build();
        IsOpen = true;
        closeAt = Time.unscaledTime + ShowSeconds * GameSettings.NotificationScale;
        canvas.gameObject.SetActive(true);
        Refresh();
        UiMotion.Play(panel);
        string cur = Loc.Raw("SAR");
        UiTween.Count(netText, 0, Last.Net, 0.9f, v => NetLine(v, cur));
        UiTween.Pop(netText.transform, 0.06f, 0.4f);
    }

    public void Close()
    {
        if (IsOpen) UiSounds.Play("ui_back");
        IsOpen = false;
        if (canvas != null) canvas.gameObject.SetActive(false);
    }

    private static string NetLine(int v, string currency)
    {
        string hex = v >= 0 ? UiTheme.GoodHex : UiTheme.BadHex;
        return "<color=" + hex + "><b>" + (v >= 0 ? "+" : "-") + Mathf.Abs(v).ToString("N0") + "</b></color> <size=60%>" + Loc.Display(currency) + "</size>";
    }

    /// <summary>The rows of the card as (label key, value) pairs; zero rows are left out except income and spending.</summary>
    public static List<KeyValuePair<string, string>> Rows(DayStats s)
    {
        var rows = new List<KeyValuePair<string, string>>();
        if (s == null) return rows;
        rows.Add(new KeyValuePair<string, string>("Income", "+" + s.earned.ToString("N0")));
        rows.Add(new KeyValuePair<string, string>("Expenses", "-" + s.spent.ToString("N0")));
        if (s.harvestKg > 0f) rows.Add(new KeyValuePair<string, string>("Harvested", s.harvestKg.ToString("N0") + " " + Loc.Raw("kg")));
        if (s.soldKg > 0f) rows.Add(new KeyValuePair<string, string>("Sold", s.soldKg.ToString("N0") + " " + Loc.Raw("kg")));
        if (s.missions > 0) rows.Add(new KeyValuePair<string, string>("Missions done", s.missions.ToString()));
        if (s.born > 0) rows.Add(new KeyValuePair<string, string>("Animals born", s.born.ToString()));
        return rows;
    }

    /// <summary>What today is good for: always three different things that can be done or nearly bought (translated, not shaped).</summary>
    public static List<string> Plan()
    {
        var l = new List<string>();
        var eco = EconomyManager.Instance; var story = StoryManager.Instance; var mm = MissionManager.Instance; var gm = GameManager.Instance;
        System.Action<string> Add = x => { if (!string.IsNullOrEmpty(x) && l.Count < 3 && !l.Contains(x)) l.Add(x); };
        // 1. what is ripe or waiting on the farm
        if (FarmFields.Instance != null)
            foreach (var f in FarmFields.Instance.Fields) { var s = FarmSim.Summarize(f); if (s.ripe > s.cells / 3) { Add(string.Format(Loc.Raw("{0} is ripe - {1}"), FcText.CropName(s.mainCrop), FarmFields.FieldName(f))); break; } }
        int beds = 0; if (gm != null) foreach (var g in gm.Greenhouses) if (g != null) foreach (var b in g.Cropbeds) if (b.IsReadyToHarvest) beds++;
        if (l.Count == 0 && beds > 0) Add(string.Format(Loc.Raw("{0} greenhouse beds are ripe"), beds));
        if (l.Count == 0 && FarmProjects.Instance != null && FarmProjects.Instance.Flowers > 0f) Add(Loc.Raw("The flowers are open - pick them"));
        // 2. who waits
        if (WorldClock.Instance != null && VillageCalendar.IsMarketDay(WorldClock.Instance.Day)) Add(Loc.Raw("Market day") + ": 08:00 - 12:00");
        if (FazaManager.Instance != null && FazaManager.Instance.Job != "") Add(Loc.Raw("The neighbours come at 07:00"));
        if (story != null && story.WhoWaits() != null) Add(story.WhoWaits());
        // 3. what is nearly yours
        Add(NextWant());
        // always three
        if (mm != null) foreach (var m in mm.Open) if (!MissionManager.Waits(m)) Add(MissionManager.Title(m));
        if (eco != null && eco.StorageWeight > 40f) Add(string.Format(Loc.Raw("{0} kg wait in the store - drive to the market"), eco.StorageWeight.ToString("N0")));
        if (MarketManager.Instance != null && MarketManager.Instance.Offers.Count > 0) Add(Loc.Raw("New contracts on the board"));
        Add(Loc.Raw("Look around: something may have grown wild near the farm"));
        Add(Loc.Raw("Visit a neighbour"));
        Add(Loc.Raw("Tune the greenhouse"));
        return l;
    }

    /// <summary>The cheapest thing worth saving for: a project stage or an upgrade, with what is missing.</summary>
    public static string NextWant()
    {
        var eco = EconomyManager.Instance; if (eco == null) return null;
        string best = null; int price = int.MaxValue;
        foreach (var e in ShopCatalog.Entries)
        {
            if (e.category != "Projects" && e.category != "Land") continue;
            int p = e.price(); if (p <= 0 || p >= price || (e.blockReason != null && e.blockReason() != null)) continue;
            price = p; best = e.name();
        }
        if (best == null) return null;
        int short_ = price - eco.Money;
        return short_ > 0 ? string.Format(Loc.Raw("{0}: {1} {2} short"), best, short_.ToString("N0"), Loc.Raw("SAR")) : string.Format(Loc.Raw("You can pay for: {0}"), best);
    }

    /// <summary>The card text (rich text, shaped for the current language).</summary>
    public string BodyText()
    {
        var s = Last ?? new DayStats();
        var sb = new StringBuilder();
        sb.Append(UiKit.Eyebrow(UiText.T("Day {0} done", s.day)));
        if (s.Empty) sb.Append('\n').Append(UiText.T("A quiet day - nothing sold or harvested"));
        else
            foreach (var r in Rows(s))
                sb.Append('\n').Append("<color=").Append(UiTheme.DimHex).Append('>').Append(UiText.T(r.Key)).Append("</color>   ").Append(Loc.Display(r.Value));
        var wc = WorldClock.Instance;
        if (wc != null)
            sb.Append("\n<size=85%><color=").Append(UiTheme.MutedHex).Append('>').Append(UiText.T("Today")).Append("</color>   ")
              .Append(UiText.T(wc.Season.ToString())).Append("  ").Append(UiText.T(wc.Weather.ToString())).Append("</size>");
        var plan = Plan();
        for (int i = 0; i < plan.Count; i++)
            sb.Append("\n<size=85%><color=").Append(UiTheme.AccentHex).Append('>').Append(i == 0 ? UiText.T("Next job") : "-").Append("</color>   ").Append(Loc.Display(plan[i])).Append("</size>");
        return sb.ToString();
    }

    private void Build()
    {
        if (canvas != null) return;
        canvas = MenuKit.Canvas("Day Summary UI", transform, 46);
        panel = MenuKit.Panel("Day Summary", canvas.transform, 620);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 1f);
        panel.anchoredPosition = new Vector2(0f, -(UiTheme.Margin - UiTheme.ShadowInset));
        var img = panel.GetComponent<Image>();
        if (img != null) img.raycastTarget = false;   // never eats a click meant for the world
        TopStack.Add(panel, 0);
        netText = MenuKit.Text(panel, UiTheme.Display, UiTheme.Text, "Net");
        body = MenuKit.Text(panel, UiTheme.Body, UiTheme.Text, "Rows");
        canvas.gameObject.SetActive(false);
    }

    private void Refresh()
    {
        if (!IsOpen || body == null) return;
        bool rtl = Loc.IsArabic;
        Loc.ApplyFont(body); Loc.ApplyFont(netText);
        body.alignment = rtl ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft;
        netText.alignment = rtl ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft;
        body.text = BodyText();
        netText.text = NetLine(Last != null ? Last.Net : 0, Loc.Raw("SAR"));
    }
}
