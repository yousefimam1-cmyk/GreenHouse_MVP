using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// On-screen HUD built entirely from code (no scene edits needed), laid out like Farming Simulator's HUD:
/// top-right clock block (time, day / season, weather + temperature, money) with one goal card under it (the mission, or
/// the running training) and at most one urgent line (HudLines.Top); one button prompt bottom-centre that nothing covers;
/// bottom-right vehicle gauge cluster (or the tool in hand, LifeHud); minimap bottom-left. Farm details (storage, beds,
/// duties) are on the tablet's Stats page. All of it hides while a panel is open; the crop bed card shows then.
/// Everything mirrors left / right when Arabic is active. Key hints follow the device in use (Glyphs).
/// Pausing is done by GameMenu (P / Start); NewGame() is called from its menus.
/// </summary>
public class GameHUD : MonoBehaviour
{
    public static GameHUD Instance { get; private set; }

    private static readonly Color PanelColor = UiTheme.Glass;
    private static readonly Color Accent = UiTheme.Accent;
    /// <summary>A tutorial step card that takes the place of the goal card while it is on screen (one goal at a time).</summary>
    public static RectTransform StepCard;
    public static bool StepCardShown => StepCard != null && StepCard.gameObject.activeInHierarchy;
    /// <summary>Anchor offset of HUD panels: the screen margin minus the shadow margin baked into the panel sprite.</summary>
    public const float Edge = UiTheme.Margin - UiTheme.ShadowInset;
    /// <summary>Width of everything in the right column (clock, goal, tutorial step).</summary>
    public const float ColumnWidth = 400f;

    private Canvas canvas;
    private RectTransform statusPanel, infoPanel, hintPanel, helpPanel, trainingPanel, truckPanel;
    private TextMeshProUGUI statusText, infoText, helpText, trainingText, truckText;
    private KeyPrompt promptKeys;
    private RectTransform goalBar, goalFill;
    private string shownGoal;
    private RectTransform arrow, pricePanel, clockPanel;
    private TextMeshProUGUI priceText, clockText, gaugeDetail;
    private RectTransform fuelFill, damageFill, loadFill, rpmFill;
    private TextMeshProUGUI fuelLabel, damageLabel, loadLabel, rpmLabel;
    private GameObject loadRow;
    // design-system HUD pieces: speed dial, clock block cells
    private Image speedArc, rpmArc, weatherIcon, moneyIcon;
    private TextMeshProUGUI speedValue, speedUnit, gearValue, timeLabel, dayLabel, weatherLabel, moneyLabel;
    private RectTransform dial, barsBox, clockTop, clockMoney;
    private readonly List<RectTransform> barRows = new List<RectTransform>();
    private string contextRaw = "";
    private int glyphVersion = -1;
    private static SponsorFile sponsors;
    private Cropbed infoBed;
    private float refreshTimer;

    private void Awake() => Instance = this;

    private void Start()
    {
        BuildCanvas();
        Loc.OnLanguageChanged += RefreshAll;
        if (GameManager.Instance != null) GameManager.Instance.OnStatsChanged += RefreshStatus;
        if (UIManager.Instance != null)
        {
            UIManager.Instance.OnCropbedPanelChanged += ShowCropInfo;
        }
        TextAsset sj = Resources.Load<TextAsset>("Data/sponsors");
        if (sj != null) { try { sponsors = JsonUtility.FromJson<SponsorFile>(sj.text); } catch { sponsors = null; } }
        RefreshAll();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        Loc.OnLanguageChanged -= RefreshAll;
        if (GameManager.Instance != null) GameManager.Instance.OnStatsChanged -= RefreshStatus;
        if (UIManager.Instance != null)
        {
            UIManager.Instance.OnCropbedPanelChanged -= ShowCropInfo;
        }
    }

    /// <summary>A panel (shop, tablet, station, map) is open: the HUD steps aside.</summary>
    private static bool PanelOpen => UIManager.Instance != null && UIManager.Instance.IsUIOpened;
    private bool panelWasOpen;

    private void Update()
    {
        if (PanelOpen != panelWasOpen) { panelWasOpen = !panelWasOpen; refreshTimer = 0f; }
        refreshTimer -= Time.unscaledDeltaTime;
        if (refreshTimer <= 0f)
        {
            refreshTimer = 0.25f;
            RefreshTraining();
            RefreshStatus();
            RefreshClock();
            RefreshContext();
            RefreshTruck();
            RefreshPrices();
            if (infoBed != null) ShowCropInfo(infoBed);
            if (glyphVersion != GameInput.Version) RefreshAll();   // keyboard <-> gamepad, rebound keys
        }
    }

    /// <summary>Settings > Game > Help hints: show or hide the key hints box.</summary>
    private bool hintsEnabled = true;
    public void SetHintsVisible(bool on) { hintsEnabled = on; RefreshContext(); }
    /// <summary>The button prompt is switched on (it still only shows while something can be used).</summary>
    public bool HintsVisible => hintsEnabled;
    /// <summary>The prompt is on screen now.</summary>
    public bool PromptShown => hintPanel != null && hintPanel.gameObject.activeSelf;

    private void LateUpdate()
    {
        var kb = Keyboard.current;
        if (NetSession.Typing) kb = null;   // typing a co-op chat line / name
        if (kb != null && kb.mKey.wasPressedThisFrame && pricePanel != null && Time.timeScale > 0f) { pricePanel.gameObject.SetActive(!pricePanel.gameObject.activeSelf); RefreshPrices(); }
        UpdateArrow();
        StackRightColumn();
    }

    /// <summary>Clock block, status and training panels stacked down the right edge (left edge in Arabic).</summary>
    private readonly RectTransform[] column = new RectTransform[3];
    private void StackRightColumn()
    {
        if (clockPanel == null) return;
        float y = -Edge;
        column[0] = clockPanel; column[1] = StepCardShown ? StepCard : statusPanel; column[2] = trainingPanel;   // (no array per frame)
        foreach (var rt in column)
        {
            if (rt == null || !rt.gameObject.activeSelf) continue;
            if (rt.anchoredPosition.y != y) rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);   // no canvas re-layout when nothing moved
            y -= rt.rect.height - 2f * UiTheme.ShadowInset + UiTheme.S3;   // shadows overlap, visible gap 12 px
        }
    }

    /// <summary>Wipe the save and reset every system in place (main menu / pause menu "New game").</summary>
    public void StartNewGame() => NewGame();

    private void NewGame()
    {
        SaveData.DeleteAll();
        if (EconomyManager.Instance != null) EconomyManager.Instance.ResetAll();
        if (MissionManager.Instance != null) MissionManager.Instance.ResetChain();
        if (GameManager.Instance != null) GameManager.Instance.ResetProgress();
        if (WorldClock.Instance != null) WorldClock.Instance.ResetCalendar();
        // FarmCore fields reset themselves on GameEvents.NewGameStarted (FarmFields.OnNewGame)
        if (MarketManager.Instance != null) MarketManager.Instance.ResetMarket();
        if (AnimalPen.Instance != null) AnimalPen.Instance.ResetPen();
        if (FarmTruck.Instance != null) FarmTruck.Instance.ClearCargo();
        foreach (var v in FindObjectsByType<Vehicle>(FindObjectsSortMode.None)) v.Refuel(v.fuelCapacity);
        GameEvents.RaiseNewGameStarted();
        if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(Loc.T("New game started"));
    }

    // Points the HUD arrow at the next stop: loading bay when empty, market when loaded.
    private void UpdateArrow()
    {
        var v = Vehicle.Current;
        if (arrow == null || v == null) return;
        Vector3 targetPos;
        if (v is FarmTruck truck) { var z = TruckTarget(truck); if (z == null) return; targetPos = z.transform.position; }
        else if (v.Fuel < v.fuelCapacity * 0.2f && DeliveryZone.LoadingBay != null) targetPos = DeliveryZone.LoadingBay.transform.position;
        else if (FarmFields.Instance != null && FarmFields.Instance.Fields.Count > 0) targetPos = FarmFields.Instance.Fields[0].center;
        else return;
        Vector3 to = targetPos - v.transform.position; to.y = 0f;
        float angle = Vector3.SignedAngle(Vector3.ProjectOnPlane(v.transform.forward, Vector3.up), to, Vector3.up);
        arrow.localRotation = Quaternion.Euler(0, 0, -angle);
    }

    private static DeliveryZone TruckTarget(FarmTruck truck)
    {
        var eco = EconomyManager.Instance;
        bool loaded = truck.CargoWeight > 0.5f && (eco == null || truck.CargoWeight >= eco.TruckCapacity * 0.98f || eco.StorageWeight < 0.5f);
        return loaded ? DeliveryZone.Market : DeliveryZone.LoadingBay;
    }

    private void RefreshPrices()
    {
        if (pricePanel == null || !pricePanel.gameObject.activeSelf) return;
        var eco = EconomyManager.Instance; var market = MarketManager.Instance;
        if (eco == null) return;
        Loc.ApplyFont(priceText);
        priceText.alignment = Loc.IsArabic ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft;
        var sb = new StringBuilder();
        sb.Append(Title(Loc.T("Market prices today")));
        foreach (var g in eco.Data.goods)
        {
            float p = market != null ? market.Price(g.id) : g.price;
            string arrowColor = p > g.price * 1.05f ? "#8CD95A" : p < g.price * 0.95f ? "#FF7B6B" : "#DDDDDD";
            sb.Append('\n').Append("<color=").Append(arrowColor).Append('>')
              .Append(Loc.Display(EconomyManager.GoodName(g) + ": " + p.ToString("F1") + " " + Loc.Raw("SAR") + " / " + EconomyManager.Unit(g)))
              .Append("</color>");
        }
        if (market != null && market.Contracts.Count > 0)
        {
            sb.Append("\n\n").Append(Title(Loc.T("Contracts")));
            foreach (var c in market.Contracts)
            {
                var g = eco.Good(c.good);
                string what = c.Field() ? Loc.Raw(c.task) : EconomyManager.Unit(g) + " " + EconomyManager.GoodName(g);
                sb.Append('\n').Append(Loc.Display(MarketManager.BuyerName(c) + ": " + c.delivered.ToString("F0") + "/" + c.amount.ToString("F0") + " " + what));
                string pay = c.unitPrice > 0f ? c.unitPrice.ToString("F1") + " " + Loc.Raw("SAR") : c.Field() ? c.reward.ToString("N0") + " " + Loc.Raw("SAR") : "+" + Mathf.RoundToInt((c.bonus - 1f) * 100f) + "%";
                sb.Append("\n<size=80%><color=#BBBBBB>").Append(Loc.Display(pay + " - " + Loc.Raw("due day") + " " + c.dueDay)).Append("</color></size>");
            }
        }
        sb.Append("\n<size=80%>").Append(Loc.T("[M] close")).Append(" · ").Append(Loc.T("Pause menu: Market prices, Contracts, Production, Finances")).Append("</size>");
        priceText.text = sb.ToString();
    }

    private static string FuelLine(Vehicle v)
    {
        float pct = v.Fuel / Mathf.Max(1f, v.fuelCapacity);
        string c = pct < 0.15f ? "#FF6B5B" : pct < 0.35f ? "#F2B84B" : "#DDDDDD";
        return "<color=" + c + ">" + Loc.T("Fuel {0}%", Mathf.RoundToInt(pct * 100f)) + (pct <= 0.001f ? " - " + Loc.T("Out of fuel - press R to tow (150 SAR)") : "") + "</color>";
    }

    private static readonly List<string> hudFlags = new List<string>();

    /// <summary>Drivetrain, traction, assists and condition lines of the vehicle panel (plus the driving key hints).</summary>
    public static void DriveLines(Vehicle v, StringBuilder sb)
    {
        var d = v.Drive;
        if (!d.EngineOn) sb.Append('\n').Append("<color=#F2B84B>").Append(Glyphs.Apply(Loc.T("Engine off - press [F] to start"))).Append("</color>");
        else sb.Append('\n').Append(Loc.T("Gear {0}   {1} rpm", d.GearLabel, Mathf.RoundToInt(d.Rpm / 10f) * 10));
        int slip = Mathf.RoundToInt(d.Slip * 100f);
        string slipColor = slip >= 25 ? "#FF6B5B" : slip >= 12 ? "#F2B84B" : "#DDDDDD";
        sb.Append('\n').Append("<color=").Append(slipColor).Append('>')
          .Append(Loc.T("Slip {0}%   {1}", slip, DriveSurfaces.Name(d.Surface, d.Wet))).Append("</color>");
        var flags = hudFlags; flags.Clear();
        if (d.FourWD) flags.Add(Loc.Raw("4WD"));
        if (d.DiffLock) flags.Add(Loc.Raw("Diff lock"));
        if (d.LowPressure) flags.Add(Loc.Raw("Low tyre pressure"));
        if (v.Assist.Cruise == CruiseMode.Cruise) flags.Add(string.Format(Loc.Raw("Cruise {0} km/h"), Vehicle.Kmh(v.Assist.CruiseSpeed)));
        if (v.Assist.Cruise == CruiseMode.Limiter) flags.Add(string.Format(Loc.Raw("Limiter {0} km/h"), Vehicle.Kmh(v.Assist.CruiseSpeed)));
        if (v.Assist.LaneAssist) flags.Add(Loc.Raw("GPS line"));
        if (d.WorkSpeedLimit > 0f) flags.Add(string.Format(Loc.Raw("Working max {0} km/h"), Vehicle.Kmh(d.WorkSpeedLimit)));
        if (flags.Count > 0) sb.Append('\n').Append("<color=#8CD95A>").Append(Loc.Display(string.Join("  ·  ", flags))).Append("</color>");
        int eng = Mathf.RoundToInt(v.EngineCondition * 100f), tyre = Mathf.RoundToInt(v.TyreCondition * 100f);
        string cond = Mathf.Min(eng, tyre) < 50 ? "#FF6B5B" : Mathf.Min(eng, tyre) < 80 ? "#F2B84B" : "#BBBBBB";
        sb.Append('\n').Append("<color=").Append(cond).Append('>').Append(Loc.T("Engine {0}%   Tyres {1}%   {2} t", eng, tyre, (v.TotalMass / 1000f).ToString("F1"))).Append("</color>");
        if (v.AtWorkshop && v.NeedsRepair) sb.Append('\n').Append(Glyphs.Apply(Loc.T("[R] Repair for {0} SAR", v.RepairCost.ToString("N0"))));
    }

    private void RefreshTruck()
    {
        var v = Vehicle.Current;
        if (truckPanel == null) return;
        bool show = v != null && !PanelOpen;
        if (truckPanel.gameObject.activeSelf != show) truckPanel.gameObject.SetActive(show);
        if (!show) return;
        RefreshGauges(v);
        if (v is Tractor tractor)
        {
            // speed, gear, rpm, fuel and damage are on the dial and bars: the text says only what they cannot
            var tb = new StringBuilder();
            tb.Append(Loc.Display(Tractor.ImplementName(tractor.ActiveImplement) + ImplementState(tractor)));
            string cruise = CruiseLine(tractor);
            if (cruise != null) tb.Append('\n').Append(cruise);
            Put(truckText, tb.ToString());
            var db = new StringBuilder();
            DriveLines(tractor, db);
            gaugeDetail.text = db.ToString().TrimStart('\n');
            return;
        }
        var truck = (FarmTruck)v;
        var eco = EconomyManager.Instance;
        var target = TruckTarget(truck);
        float dist = target != null ? Vector3.Distance(target.transform.position, truck.transform.position) : 0f;
        string where = target == DeliveryZone.Market ? Loc.Raw("Market") : Loc.Raw("Loading bay");
        var sb = new StringBuilder();
        sb.Append(Loc.T("Cargo {0}/{1} kg", truck.CargoWeight.ToString("F0"), (eco != null ? eco.TruckCapacity : 0f).ToString("F0")));
        if (target != null) sb.Append('\n').Append("<color=").Append(UiTheme.DimHex).Append('>').Append(Loc.Display(where + ": " + dist.ToString("F0") + " m")).Append("</color>");
        string tc = CruiseLine(truck);
        if (tc != null) sb.Append('\n').Append(tc);
        Put(truckText, sb.ToString());
        var detail = new StringBuilder();
        DriveLines(truck, detail);
        gaugeDetail.text = detail.ToString().TrimStart('\n');
    }

    // ---------------------------------------------------------------- FS-style gauge cluster + clock block + context help

    /// <summary>Big speed readout with the cruise / limiter setting beside it.</summary>
    public static string SpeedLine(Vehicle v)
    {
        string kmh = "<size=170%><b>" + Vehicle.Kmh(v.Speed) + "</b></size> " + Loc.T("km/h");
        if (v.Assist.Cruise == CruiseMode.Cruise) kmh += "   <color=#8CD95A>" + Loc.T("Cruise {0} km/h", Vehicle.Kmh(v.Assist.CruiseSpeed)) + "</color>";
        else if (v.Assist.Cruise == CruiseMode.Limiter) kmh += "   <color=#8CD95A>" + Loc.T("Limiter {0} km/h", Vehicle.Kmh(v.Assist.CruiseSpeed)) + "</color>";
        return kmh;
    }

    /// <summary>Cruise / limiter setting in the accent colour, or null when off.</summary>
    private static string CruiseLine(Vehicle v)
    {
        if (v.Assist.Cruise == CruiseMode.Cruise) return "<color=" + UiTheme.AccentHex + ">" + Loc.T("Cruise {0} km/h", Vehicle.Kmh(v.Assist.CruiseSpeed)) + "</color>";
        if (v.Assist.Cruise == CruiseMode.Limiter) return "<color=" + UiTheme.AccentHex + ">" + Loc.T("Limiter {0} km/h", Vehicle.Kmh(v.Assist.CruiseSpeed)) + "</color>";
        return null;
    }

    /// <summary>" (lowered)", " (raised, folded)" ... for the attached implement (translated, unshaped).</summary>
    public static string ImplementState(Tractor t)
    {
        if (t == null || t.ActiveImplement == Implement.None) return "";
        string s = Loc.Raw(t.ImplementLowered ? "lowered" : "raised");
        if (t.ImplementFolded) s += ", " + Loc.Raw("folded");
        if (t.Working) s += ", " + Loc.Raw("working");
        return " (" + s + ")";
    }

    /// <summary>Gauge values 0..1 shown by the bars (tests read them too).</summary>
    public static float FuelFraction(Vehicle v) => v == null ? 0f : Mathf.Clamp01(v.Fuel / Mathf.Max(1f, v.fuelCapacity));
    public static float DamageFraction(Vehicle v) => v == null ? 0f : Mathf.Clamp01(1f - Mathf.Min(v.EngineCondition, v.TyreCondition));
    public static float RpmFraction(Vehicle v) => v == null || !v.Drive.EngineOn ? 0f : Mathf.Clamp01(v.Drive.Rpm / 2400f);

    private void RefreshGauges(Vehicle v)
    {
        if (fuelFill == null) return;
        float fuel = FuelFraction(v), dmg = DamageFraction(v), rpm = RpmFraction(v);
        SetBar(fuelFill, fuel, fuel < 0.15f ? UiTheme.Bad : fuel < 0.35f ? UiTheme.Warn : UiTheme.Good);
        SetBar(damageFill, dmg, dmg > 0.5f ? UiTheme.Bad : dmg > 0.2f ? UiTheme.Warn : UiTheme.TextMuted);
        SetBar(rpmFill, rpm, rpm > 0.9f ? UiTheme.Bad : UiTheme.Info);
        // speed dial: 270 degree arc (top speed of this vehicle = full), rpm on the thin inner ring, gear underneath
        float kmh = Mathf.Abs(v.Speed) * 3.6f, top = Mathf.Max(10f, v.maxSpeed * 3.6f);
        UiKit.SetArc(speedArc, kmh / top);
        UiKit.SetArc(rpmArc, rpm);
        if (rpmArc != null) rpmArc.color = rpm > 0.9f ? UiTheme.Bad : UiTheme.Info;
        if (speedValue != null) speedValue.text = Vehicle.Kmh(v.Speed);
        if (speedUnit != null) { Loc.ApplyFont(speedUnit); speedUnit.text = Loc.T("km/h"); }
        if (gearValue != null) gearValue.text = v.Drive.EngineOn ? v.Drive.GearLabel : "-";
        fuelLabel.text = Loc.T("Fuel {0}%", Mathf.RoundToInt(fuel * 100f));
        damageLabel.text = Loc.Display(Loc.Raw("Damage") + " " + Mathf.RoundToInt(dmg * 100f) + "%");
        rpmLabel.text = v.Drive.EngineOn ? Loc.Display(Loc.Raw("Gear") + " " + v.Drive.GearLabel + "   " + Mathf.RoundToInt(v.Drive.Rpm / 10f) * 10 + " rpm") : Loc.T("Engine off");
        var truck = v as FarmTruck; var eco = EconomyManager.Instance;
        bool showLoad = truck != null && eco != null && eco.TruckCapacity > 0f;
        if (loadRow.activeSelf != showLoad) loadRow.SetActive(showLoad);
        if (showLoad)
        {
            float load = Mathf.Clamp01(truck.CargoWeight / eco.TruckCapacity);
            SetBar(loadFill, load, UiTheme.Accent);
            loadLabel.text = Loc.Display(Loc.Raw("Load") + " " + Mathf.RoundToInt(load * 100f) + "%");
        }
        foreach (var l in new[] { fuelLabel, damageLabel, rpmLabel, loadLabel })
        {
            Loc.ApplyFont(l);
            l.alignment = Loc.IsArabic ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
        }
    }

    private static void SetBar(RectTransform fill, float frac, Color c)
    {
        fill.anchorMax = new Vector2(Mathf.Clamp01(frac), 1f);
        var img = fill.GetComponent<Image>();
        if (img != null) img.color = c;
    }

    /// <summary>Clock block: 24 h time, day and season, weather with temperature, money.</summary>
    public static string ClockText()
    {
        var sb = new StringBuilder();
        var clock = WorldClock.Instance;
        if (clock != null)
        {
            var t = WorldClock.Temperature(clock.Season, clock.Weather);
            sb.Append("<size=150%><b>").Append(clock.TimeText()).Append("</b></size>");
            sb.Append('\n').Append(Loc.Display(Loc.Raw("Day") + " " + clock.Day + " - " + clock.SeasonName() + " " + clock.DayOfSeason + "/" + clock.daysPerSeason));
            sb.Append('\n').Append("<color=#9FD3FF>").Append(Loc.Display(clock.WeatherName() + "  " + t.x + " C")).Append("</color>");
        }
        var eco = EconomyManager.Instance;
        if (eco != null) sb.Append('\n').Append("<color=#FFC24D><b>").Append(Loc.Display(eco.Money.ToString("N0") + " " + Loc.Raw("SAR"))).Append("</b></color>");
        return sb.ToString();
    }

    private void RefreshClock()
    {
        if (clockText == null) return;
        bool show = !PanelOpen;
        if (clockPanel.gameObject.activeSelf != show) clockPanel.gameObject.SetActive(show);
        if (!show) return;
        Loc.ApplyFont(clockText);
        clockText.alignment = Loc.IsArabic ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.TopRight;
        clockText.text = ClockText();   // kept (hidden) as the plain-text version; the block shows the cells below
        var clock = WorldClock.Instance; var eco = EconomyManager.Instance;
        foreach (var l in new[] { timeLabel, dayLabel, weatherLabel, moneyLabel }) Loc.ApplyFont(l);
        if (clock != null)
        {
            timeLabel.text = clock.TimeText();
            dayLabel.text = Loc.Display(Loc.Raw("Day") + " " + clock.Day + "  " + clock.SeasonName());
            weatherLabel.text = Mathf.RoundToInt(WorldClock.Temperature(clock.Season, clock.Weather).x) + "\u00B0";
            UiKit.SetIcon(weatherIcon, clock.Weather == Weather.Rain ? "weather_rain" : clock.Weather == Weather.Cloudy ? "weather_cloud" : clock.Weather == Weather.Heatwave ? "weather_heat" : "weather_sun", UiTheme.TextDim);
        }
        moneyLabel.text = eco != null ? Loc.Display(eco.Money.ToString("N0") + " " + Loc.Raw("SAR")) : "";
        LayoutClock(Loc.IsArabic);
    }

    private void RefreshContext()
    {
        if (promptKeys == null) return;
        // one short prompt, only while something can be used (looked at, or the vehicle's next action)
        string p = !hintsEnabled || GameMenu.IsOpen || PanelOpen ? null : (InteractionController.CurrentPrompt ?? ContextHelp.Prompt());
        bool show = !string.IsNullOrEmpty(p);
        if (show) SetContext(Glyphs.Apply(p)); else contextRaw = "";
        if (hintPanel.gameObject.activeSelf == show) return;
        hintPanel.gameObject.SetActive(show);
        if (show) UiTween.Pop(hintPanel, 0.04f, 0.16f);
    }

    /// <summary>Context help text shown now (tests).</summary>
    public string ContextText => contextRaw;

    /// <summary>The prompt: real key caps next to the action (KeyPrompt).</summary>
    private void SetContext(string raw)
    {
        contextRaw = raw ?? "";
        promptKeys.Set(contextRaw);
    }

    /// <summary>Set a text only when it changed (an unchanged text costs no mesh rebuild).</summary>
    private static void Put(TMP_Text t, string s) { if (t.text != s) t.text = s; }
    /// <summary>The gauge cluster is showing (in a vehicle).</summary>
    public bool GaugesVisible => truckPanel != null && truckPanel.gameObject.activeSelf;
    /// <summary>Fuel bar fill now (0..1).</summary>
    public float FuelBar => fuelFill != null ? fuelFill.anchorMax.x : 0f;
    public RectTransform ClockPanel => clockPanel;
    public RectTransform ContextPanel => hintPanel;
    public RectTransform GaugePanel => truckPanel;

    /// <summary>A labelled bar row of the gauge cluster; returns the fill (its anchorMax.x is the value).</summary>
    private RectTransform MakeBar(Transform parent, string name, out TextMeshProUGUI label, out GameObject row)
    {
        // one row of the bar stack beside the dial: small label on top, a thin pill bar underneath
        var r = MenuKit.Rect(name, parent);
        r.anchorMin = new Vector2(0f, 1f); r.anchorMax = new Vector2(1f, 1f); r.pivot = new Vector2(0.5f, 1f);
        r.sizeDelta = new Vector2(0f, 36f);
        r.anchoredPosition = new Vector2(0f, -barRows.Count * 40f - 6f);
        barRows.Add(r);
        var track = MenuKit.Rect("Track", r, typeof(Image));
        track.anchorMin = new Vector2(0f, 0f); track.anchorMax = new Vector2(1f, 0f); track.pivot = new Vector2(0.5f, 0f);
        track.sizeDelta = new Vector2(0f, 6f); track.anchoredPosition = Vector2.zero;
        var ti = track.GetComponent<Image>(); ti.raycastTarget = false;
        if (!UiKit.Sliced(ti, "bar_track", Color.white)) ti.color = UiTheme.Track;
        ti.pixelsPerUnitMultiplier = 4f;   // 6 px tall: keep the pill ends round
        var frt = MenuKit.Rect("Fill", track, typeof(Image));
        frt.anchorMin = Vector2.zero; frt.anchorMax = new Vector2(1f, 1f); frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero; frt.pivot = new Vector2(0f, 0.5f);
        var fi = frt.GetComponent<Image>(); fi.raycastTarget = false;
        if (!UiKit.Sliced(fi, "bar_fill_white", Accent)) fi.color = Accent;
        fi.pixelsPerUnitMultiplier = 4f;
        label = MenuKit.Text(r, UiTheme.Caption, UiTheme.TextDim, "Label");
        var lrt = label.rectTransform;
        lrt.anchorMin = new Vector2(0f, 0f); lrt.anchorMax = new Vector2(1f, 1f); lrt.offsetMin = new Vector2(0f, 10f); lrt.offsetMax = Vector2.zero;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.alignment = TextAlignmentOptions.Left;
        row = r.gameObject;
        return frt;
    }

    public void ToggleHelp()
    {
        if (helpPanel == null) return;
        helpPanel.gameObject.SetActive(!helpPanel.gameObject.activeSelf);
    }

    // ---------------------------------------------------------------- build

    private void BuildCanvas()
    {
        var go = new GameObject("Mazraa HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        go.transform.SetParent(transform, false);
        canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        // Layout (1920x1080 reference, scaled 1280x720 .. 4K): clock + money top-right with the farm status under it, key
        // help top-left, vehicle cluster bottom-right, minimap bottom-left (Minimap). Small type, few words.
        clockPanel = MakePanel("Clock", new Vector2(1, 1), new Vector2(-Edge, -Edge), new Vector2(ColumnWidth, 0), out clockText, UiTheme.Body);
        clockText.gameObject.SetActive(false);
        BuildClock();
        statusPanel = MakePanel("Status", new Vector2(1, 1), new Vector2(-Edge, -170), new Vector2(ColumnWidth, 0), out statusText, UiTheme.Small);
        goalBar = MenuKit.Rect("Goal bar", statusPanel, typeof(Image), typeof(LayoutElement));
        goalBar.GetComponent<LayoutElement>().preferredHeight = 8f;
        var gt = goalBar.GetComponent<Image>(); gt.raycastTarget = false;
        if (!UiKit.Sliced(gt, "bar_track", Color.white)) gt.color = UiTheme.Track;
        gt.pixelsPerUnitMultiplier = 4f;
        goalFill = MenuKit.Rect("Fill", goalBar, typeof(Image));
        goalFill.anchorMin = Vector2.zero; goalFill.anchorMax = Vector2.one; goalFill.offsetMin = goalFill.offsetMax = Vector2.zero;
        var gf = goalFill.GetComponent<Image>(); gf.raycastTarget = false;
        if (!UiKit.Sliced(gf, "bar_fill_white", Accent)) gf.color = Accent;
        gf.pixelsPerUnitMultiplier = 4f;
        statusPanel.GetComponent<VerticalLayoutGroup>().spacing = UiTheme.S2;
        infoPanel = MakePanel("CropInfo", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620, 0), out infoText, UiTheme.Body);
        // the one button prompt, bottom-centre, as wide as its words
        hintPanel = MakePanel("Context help", new Vector2(0.5f, 0), new Vector2(0, Edge), new Vector2(0, 0), out var unused, UiTheme.Lead);
        unused.gameObject.SetActive(false);
        hintPanel.GetComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        promptKeys = KeyPrompt.Create(hintPanel, UiTheme.Lead);
        hintPanel.gameObject.SetActive(false);
        helpPanel = MakePanel("Help", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 0), out helpText, UiTheme.Lead);
        trainingPanel = MakePanel("Training", new Vector2(1, 1), new Vector2(-Edge, -84), new Vector2(ColumnWidth, 0), out trainingText, UiTheme.Small);
        truckPanel = MakePanel("Gauges", new Vector2(1, 0), new Vector2(-Edge, Edge), new Vector2(440, 0), out truckText, UiTheme.Body);   // bottom-right vehicle cluster
        truckText.alignment = TextAlignmentOptions.TopLeft;
        truckPanel.GetComponent<VerticalLayoutGroup>().spacing = UiTheme.S2;
        // dial row: speed dial on the outer side, bar stack (rpm, fuel, damage, load) beside it
        var dialRow = MenuKit.Rect("Dial row", truckPanel, typeof(LayoutElement));
        dialRow.GetComponent<LayoutElement>().preferredHeight = 168f;
        dialRow.SetAsFirstSibling();
        BuildDial(dialRow);
        barsBox = MenuKit.Rect("Bars", dialRow);
        rpmFill = MakeBar(barsBox, "Rpm", out rpmLabel, out _);
        fuelFill = MakeBar(barsBox, "Fuel", out fuelLabel, out _);
        damageFill = MakeBar(barsBox, "Damage", out damageLabel, out _);
        loadFill = MakeBar(barsBox, "Load", out loadLabel, out loadRow);
        var dgo = new GameObject("Detail", typeof(RectTransform), typeof(TextMeshProUGUI));
        dgo.transform.SetParent(truckPanel, false);
        gaugeDetail = dgo.GetComponent<TextMeshProUGUI>();
        gaugeDetail.fontSize = UiTheme.Caption; gaugeDetail.color = UiTheme.TextDim; gaugeDetail.raycastTarget = false; gaugeDetail.richText = true;
        gaugeDetail.textWrappingMode = TextWrappingModes.Normal;
        Loc.ExcludeFromScene(gaugeDetail);
        dgo.SetActive(false);   // minimal text: slip / tyres / key list stay out of the cluster (context help has the keys)
        // Direction arrow (two bars forming a chevron) above the truck panel.
        var holder = new GameObject("Arrow", typeof(RectTransform));
        holder.transform.SetParent(canvas.transform, false);
        arrow = (RectTransform)holder.transform;
        arrow.anchorMin = arrow.anchorMax = new Vector2(0.5f, 0); arrow.anchoredPosition = new Vector2(0, 230); arrow.sizeDelta = new Vector2(80, 80);
        foreach (float a in new[] { 40f, -40f })
        {
            var bar = new GameObject("Bar", typeof(RectTransform), typeof(Image));
            bar.transform.SetParent(arrow, false);
            var rt = (RectTransform)bar.transform;
            rt.sizeDelta = new Vector2(12, 46);
            rt.anchoredPosition = new Vector2(a > 0 ? -14 : 14, 0);
            rt.localRotation = Quaternion.Euler(0, 0, a);
            var img = bar.GetComponent<Image>(); img.color = UiTheme.Accent; img.raycastTarget = false;
        }
        arrow.SetParent(truckPanel, false);
        arrow.anchorMin = arrow.anchorMax = new Vector2(0.5f, 1f); arrow.anchoredPosition = new Vector2(0, 40);
        holder.AddComponent<LayoutElement>().ignoreLayout = true;
        pricePanel = MakePanel("Prices", new Vector2(1, 0.5f), new Vector2(-Edge, 0), new Vector2(440, 0), out priceText, UiTheme.Small);
        pricePanel.gameObject.SetActive(false);
        truckPanel.gameObject.SetActive(false);
        infoPanel.gameObject.SetActive(false);
        helpPanel.gameObject.SetActive(false);
    }

    private RectTransform MakePanel(string name, Vector2 anchor, Vector2 offset, Vector2 size, out TextMeshProUGUI text, float fontSize)
    {
        var panel = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        panel.transform.SetParent(canvas.transform, false);
        var rt = (RectTransform)panel.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = offset;
        rt.sizeDelta = size;
        var pimg = panel.GetComponent<Image>();
        if (!UiKit.Sliced(pimg, "panel")) pimg.color = PanelColor;
        pimg.raycastTarget = false;
        var layout = panel.GetComponent<VerticalLayoutGroup>();
        int padX = (int)(UiTheme.ShadowInset + UiTheme.S4), padY = (int)(UiTheme.ShadowInset + UiTheme.S3);
        layout.padding = new RectOffset(padX, padX, padY, padY);
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        var fitter = panel.GetComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var tgo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        tgo.transform.SetParent(panel.transform, false);
        text = tgo.GetComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        text.color = UiTheme.Text;
        text.raycastTarget = false;
        text.richText = true;
        text.textWrappingMode = TextWrappingModes.Normal;
        Loc.ExcludeFromScene(text);
        return rt;
    }

    // ---------------------------------------------------------------- content

    private void RefreshAll()
    {
        if (canvas == null) return;
        bool rtl = Loc.IsArabic;
        Mirror(statusPanel, !rtl);
        Mirror(clockPanel, !rtl);
        Mirror(trainingPanel, !rtl);
        Mirror(pricePanel, !rtl);
        Mirror(truckPanel, !rtl);
        LayoutCluster(rtl);
        foreach (var t in new[] { statusText, infoText, helpText, trainingText, gaugeDetail })
        {
            Loc.ApplyFont(t);
            t.alignment = rtl ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft;
        }
        Loc.ApplyFont(truckText);
        truckText.alignment = rtl ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft;
        glyphVersion = GameInput.Version;
        RefreshContext();
        RefreshClock();
        helpText.text = Title(Loc.T("HELP")) + "\n" + Loc.T("HELP_BODY");
        RefreshStatus();
        RefreshTraining();
        if (infoBed != null) ShowCropInfo(infoBed);
    }

    /// <summary>The urgent line under the goal (storm, bite, power short), hidden most of the time.</summary>
    private void RefreshTraining()
    {
        if (trainingPanel == null) return;
        string line = PanelOpen ? null : HudLines.Top();
        bool show = !string.IsNullOrEmpty(line);
        if (show) Put(trainingText, UiKit.Keycaps(Glyphs.Apply(line)));
        if (trainingPanel.gameObject.activeSelf != show) trainingPanel.gameObject.SetActive(show);
    }

    /// <summary>Partner brand shown beside a greenhouse module (unshaped), or "".</summary>
    public static string PartnerName(ModuleType module)
    {
        if (sponsors?.slots == null) return "";
        string id = module.ToString();
        foreach (var s in sponsors.slots)
            if (s.module == id) return (Loc.IsArabic && !string.IsNullOrEmpty(s.nameAr) ? s.nameAr : s.nameEn) ?? "";
        return "";
    }

    // Move a corner panel to the opposite side for right-to-left reading.
    private static void Mirror(RectTransform rt, bool rtl)
    {
        float x = rtl ? 1f : 0f;
        rt.anchorMin = new Vector2(x, rt.anchorMin.y);
        rt.anchorMax = new Vector2(x, rt.anchorMax.y);
        rt.pivot = new Vector2(x, rt.pivot.y);
        rt.anchoredPosition = new Vector2(rtl ? -Edge : Edge, rt.anchoredPosition.y);
    }

    // ---------------------------------------------------------------- clock block and speed dial

    private TextMeshProUGUI Cell(RectTransform parent, string name, float size, Color color, bool bold)
    {
        var t = MenuKit.Text(parent, size, color, name);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        if (bold) t.fontStyle = FontStyles.Bold;
        return t;
    }

    /// <summary>Clock block: big time with day / season under it, weather icon + temperature, then money.</summary>
    private void BuildClock()
    {
        clockTop = MenuKit.Rect("Time row", clockPanel, typeof(LayoutElement));
        clockTop.GetComponent<LayoutElement>().preferredHeight = 64f;
        timeLabel = Cell(clockTop, "Time", UiTheme.Heading + 4f, UiTheme.Text, true);
        dayLabel = Cell(clockTop, "Day", UiTheme.Caption, UiTheme.TextDim, false);
        weatherIcon = UiKit.IconImage(clockTop, "weather_sun", 30f, UiTheme.TextDim, "Weather icon");
        weatherLabel = Cell(clockTop, "Temperature", UiTheme.Body, UiTheme.Text, false);
        var rule = MenuKit.Rect("Hairline", clockPanel, typeof(Image), typeof(LayoutElement));
        rule.GetComponent<LayoutElement>().preferredHeight = 1f;
        var ri = rule.GetComponent<Image>(); ri.color = UiTheme.Stroke; ri.raycastTarget = false;
        clockMoney = MenuKit.Rect("Money row", clockPanel, typeof(LayoutElement));
        clockMoney.GetComponent<LayoutElement>().preferredHeight = 34f;
        moneyIcon = UiKit.IconImage(clockMoney, "coins", 24f, UiTheme.Accent, "Money icon");
        moneyLabel = Cell(clockMoney, "Money", UiTheme.Lead, UiTheme.AccentHi, true);
    }

    /// <summary>Place the clock cells for the reading direction (time on the outer edge side, weather inside).</summary>
    private void LayoutClock(bool rtl)
    {
        if (clockTop == null) return;
        float outer = rtl ? 0f : 1f, inner = 1f - outer;
        var al = rtl ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.TopRight;
        Place(timeLabel.rectTransform, outer, new Vector2(0f, 0f), new Vector2(170f, 40f), 1f);
        Place(dayLabel.rectTransform, outer, new Vector2(0f, -42f), new Vector2(200f, 22f), 1f);
        timeLabel.alignment = dayLabel.alignment = al;
        Place(weatherIcon.rectTransform, inner, new Vector2(rtl ? -60f : 60f, -4f), new Vector2(30f, 30f), 1f);
        Place(weatherLabel.rectTransform, inner, new Vector2(rtl ? -60f : 60f, -36f), new Vector2(60f, 26f), 1f);
        weatherLabel.alignment = TextAlignmentOptions.Top;
        weatherIcon.rectTransform.pivot = weatherLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
        Place(moneyLabel.rectTransform, outer, Vector2.zero, new Vector2(230f, 34f), 0.5f);
        moneyLabel.alignment = rtl ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.MidlineRight;
        Place(moneyIcon.rectTransform, inner, Vector2.zero, new Vector2(24f, 24f), 0.5f);
    }

    /// <summary>Anchor a cell to one side (x 0 or 1) at a vertical anchor y, offset by pos.</summary>
    private static void Place(RectTransform rt, float side, Vector2 pos, Vector2 size, float y)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(side, y);
        rt.pivot = new Vector2(side, y);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
    }

    /// <summary>Speed dial: dark disc, 270 degree speed arc (accent), thin rpm ring inside, km/h in the middle, gear below.</summary>
    private void BuildDial(RectTransform row)
    {
        dial = MenuKit.Rect("Dial", row);
        dial.sizeDelta = new Vector2(164f, 164f);
        var disc = MenuKit.Rect("Disc", dial, typeof(Image));
        MenuKit.Stretch(disc);
        var di = disc.GetComponent<Image>(); di.raycastTarget = false;
        var ds = UiKit.Kit("disc");
        if (ds != null) { di.sprite = ds; di.color = Color.white; } else di.color = new Color(0f, 0f, 0f, 0f);
        var track = UiKit.Arc(dial, "Speed track", 138f, UiTheme.Track);
        UiKit.SetArc(track, 1f);
        speedArc = UiKit.Arc(dial, "Speed", 138f, UiTheme.Accent);
        rpmArc = UiKit.Arc(dial, "Rpm ring", 112f, UiTheme.Info, 0.3f);
        speedValue = Cell(dial, "Speed value", UiTheme.Display + 4f, UiTheme.Text, true);
        speedValue.alignment = TextAlignmentOptions.Center;
        Place(speedValue.rectTransform, 0.5f, new Vector2(0f, 6f), new Vector2(120f, 56f), 0.5f);
        speedValue.rectTransform.anchorMin = speedValue.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        speedUnit = Cell(dial, "Unit", UiTheme.Caption, UiTheme.TextDim, false);
        speedUnit.alignment = TextAlignmentOptions.Center;
        Place(speedUnit.rectTransform, 0.5f, new Vector2(0f, -26f), new Vector2(100f, 20f), 0.5f);
        speedUnit.rectTransform.anchorMin = speedUnit.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        gearValue = Cell(dial, "Gear", UiTheme.Lead, UiTheme.Accent, true);
        gearValue.alignment = TextAlignmentOptions.Center;
        Place(gearValue.rectTransform, 0.5f, new Vector2(0f, 4f), new Vector2(60f, 30f), 0f);
        gearValue.rectTransform.anchorMin = gearValue.rectTransform.anchorMax = new Vector2(0.5f, 0f);
    }

    /// <summary>Dial on the outer side, bars on the inner side (mirrors in Arabic).</summary>
    private void LayoutCluster(bool rtl)
    {
        if (dial == null) return;
        float side = rtl ? 0f : 1f;
        dial.anchorMin = dial.anchorMax = dial.pivot = new Vector2(side, 0.5f);
        dial.anchoredPosition = Vector2.zero;
        barsBox.anchorMin = Vector2.zero; barsBox.anchorMax = Vector2.one;
        barsBox.offsetMin = new Vector2(rtl ? 184f : 0f, 0f); barsBox.offsetMax = new Vector2(rtl ? 0f : -184f, 0f);
    }

    private static string Title(string s) => "<color=#" + ColorUtility.ToHtmlStringRGB(Accent) + "><b>" + s + "</b></color>";

    /// <summary>The one next goal: the running training, else the mission. Two short lines and how far it is (0..1, -1 = no bar).</summary>
    public static string GoalText(out float progress)
    {
        progress = -1f;
        var sm = ScenarioManager.Instance;
        if (sm != null && sm.Running) return Title(Loc.T("Training")) + "\n" + sm.ProgressText();
        var mm = MissionManager.Instance;
        if (mm == null) return "";
        if (mm.Missions.Length == 0) return Title(Loc.T(GameModes.Current == GameModes.Mode.Challenge ? "Challenge" : "Free play"));   // no mission chain outside the campaign
        if (mm.AllDone) return Title(Loc.T("All missions complete - free play"));
        var m = mm.Current;
        string s = Title(Loc.Display(MissionManager.Title(m))) + "\n" + Loc.Display(MissionManager.Desc(m));
        if (m.target > 1f)
        {
            float have = Mathf.Min(mm.Progress, m.target);
            progress = Mathf.Clamp01(have / m.target);
            s += "\n<size=85%><color=" + UiTheme.DimHex + ">" + have.ToString("N0") + " / " + m.target.ToString("N0") + "</color></size>";
        }
        return s;
    }

    private void RefreshStatus()
    {
        if (statusText == null) return;
        string goal = GoalText(out float progress);
        bool show = goal != "" && !PanelOpen && !StepCardShown;   // while the controls are taught, that is the goal
        if (statusPanel.gameObject.activeSelf != show) statusPanel.gameObject.SetActive(show);
        if (!show) return;
        Put(statusText, goal);
        if (goalBar.gameObject.activeSelf != progress >= 0f) goalBar.gameObject.SetActive(progress >= 0f);
        if (progress >= 0f)
        {
            bool rtl = Loc.IsArabic;   // fills towards the reading direction
            goalFill.anchorMin = new Vector2(rtl ? 1f - progress : 0f, 0f); goalFill.anchorMax = new Vector2(rtl ? 1f : progress, 1f);
        }
        var mm = MissionManager.Instance;
        string id = mm != null && mm.Current != null ? mm.Current.id : "";
        if (shownGoal != null && shownGoal != id) UiTween.Pop(statusPanel, 0.05f, 0.25f);   // a new goal catches the eye once
        shownGoal = id;
    }

    private static readonly CropAttributeType[] Attributes = { CropAttributeType.Water, CropAttributeType.Nutrients, CropAttributeType.Energy, CropAttributeType.Climate, CropAttributeType.Health, CropAttributeType.Yield };
    private static readonly string[] AttributeNames = { "Water", "Nutrient", "Energy", "Climate Control", "Health", "Yield Projection" };

    private void ShowCropInfo(Cropbed bed)
    {
        infoBed = bed;
        if (infoPanel == null) return;
        if (bed == null) { infoPanel.gameObject.SetActive(false); return; }

        var sb = new StringBuilder();
        var p = bed.Crop;
        sb.Append(Title(Loc.Display(p != null ? Loc.CropName(p) : bed.name)));
        sb.Append('\n').Append(bed.StatusText()).Append('\n');
        if (bed.data != null)
            for (int i = 0; i < Attributes.Length; i++)
            {
                bool ok = GreenHouseHelper.IsValueSatisfied(GreenHouseHelper.Get(bed.data, Attributes[i]), Attributes[i]);
                sb.Append('\n').Append("<color=").Append(ok ? UiTheme.GoodHex : UiTheme.BadHex).Append('>')
                  .Append(Loc.Display(Loc.Raw(AttributeNames[i]) + ": " + Loc.Raw(ok ? "Good" : "Low"))).Append("</color>");
            }
        if (p != null)
        {
            sb.Append("\n\n").Append(Title(Loc.T("Ideal growing conditions")));
            Row(sb, "Day temp", p.dayTempC, " C");
            Row(sb, "Night temp", p.nightTempC, " C");
            Row(sb, "Humidity", p.humidity, "");
            Row(sb, "EC", p.ec, " mS/cm");
            Row(sb, "pH", p.ph, "");
            Row(sb, "Water / plant", p.waterPerPlant, "/day");
            Row(sb, "Crop cycle", p.cycleDays, " d");
            sb.Append("\n<size=80%><i>").Append(Loc.T("Reference ranges - confirm with your agronomist.")).Append("</i></size>");
        }
        sb.Append("\n\n").Append(UiKit.Keycaps(Glyphs.Apply(Loc.T("[Esc] Close"))));
        Put(infoText, sb.ToString());
        if (!infoPanel.gameObject.activeSelf) { infoPanel.gameObject.SetActive(true); UiMotion.Play(infoPanel); }
    }

    private static void Row(StringBuilder sb, string label, string value, string unit)
    {
        if (string.IsNullOrEmpty(value)) return;
        // Build the logical line first, then shape once so Arabic order stays correct.
        sb.Append('\n').Append(Loc.Display(Loc.Raw(label) + ": " + value + unit));
    }
}

[System.Serializable]
public class SponsorSlot { public string module, nameEn, nameAr, taglineEn, taglineAr; }

[System.Serializable]
public class SponsorFile { public SponsorSlot[] slots; }
