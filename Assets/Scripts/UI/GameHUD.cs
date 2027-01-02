using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// On-screen HUD built entirely from code (no scene edits needed): never more than HudText.HudWords (25) words while playing.
/// One line at the top on the far side: weather, clock, money. Under it one goal (a picture, at most six words, a thin bar);
/// in a vehicle the line about the field takes its place. On the reading side a list of at most four keys that work right
/// now (Settings > Game > Help hints switches it off; it gives way when other words need the room). In a vehicle: the speed
/// dial with the gear, the fuel and load bars, the tool as pictures. The minimap is Minimap, messages are ToastView.
/// Everything longer (what the mission asks, what else is open, the date, the first-day list) comes while Alt / D-pad left
/// is held or the goal is tapped. All of it hides while a panel is open and mirrors itself when Arabic is active.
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
    private static float ColumnNow => TouchInput.Available ? 330f : ColumnWidth;
    /// <summary>Width of the vehicle cluster.</summary>
    public const float GaugeWidth = 400f;

    private Canvas canvas;
    private RectTransform statusPanel, infoPanel, hintPanel, trainingPanel, truckPanel, detailPanel, keysPanel;
    private TextMeshProUGUI statusText, infoText, trainingText, truckText, detailText;
    private Image goalIcon, toolIcon, toolState, toolFold;
    private RectTransform toolRow;
    private readonly KeyPrompt[] keyRows = new KeyPrompt[ContextHelp.MostRows];
    private KeyPrompt promptKeys;
    private RectTransform goalBar, goalFill;
    private string shownGoal;
    private RectTransform arrow, clockPanel;
    private TextMeshProUGUI clockText;
    private RectTransform fuelFill, damageFill, loadFill;
    private TextMeshProUGUI loadLabel;
    private GameObject loadRow, damageRow;
    // design-system HUD pieces: speed dial, clock block cells
    private Image speedArc, rpmArc, weatherIcon, moneyIcon;
    private TextMeshProUGUI speedValue, speedUnit, gearValue, timeLabel, weatherLabel, moneyLabel;
    private RectTransform dial, barsBox, clockTop;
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
            RefreshDetails();
            RefreshKeys();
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
        if (kb != null && kb.mKey.wasPressedThisFrame) ToggleTablet(FarmInfoScreen.Page.Prices);
        bool held = Asked();
        if (held != DetailsHeld) { DetailsHeld = held; refreshTimer = 0f; }
        UpdateArrow();
        StackRightColumn();
    }

    /// <summary>Clock block, status and training panels stacked down the right edge (left edge in Arabic).</summary>
    private readonly RectTransform[] column = new RectTransform[4];
    private void StackRightColumn()
    {
        if (clockPanel == null) return;
        float y = -Edge;
        column[0] = clockPanel; column[1] = StepCardShown ? StepCard : statusPanel; column[2] = trainingPanel; column[3] = detailPanel;   // (no array per frame)
        foreach (var rt in column)
        {
            if (rt == null || !rt.gameObject.activeSelf) continue;
            if ((rt == statusPanel || rt == trainingPanel) && rt.sizeDelta.x != ColumnNow) rt.sizeDelta = new Vector2(ColumnNow, rt.sizeDelta.y);
            if (rt.anchoredPosition.y != y) rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);   // no canvas re-layout when nothing moved
            y -= rt.rect.height - 2f * UiTheme.ShadowInset + UiTheme.S3;   // shadows overlap, visible gap 12 px
        }
    }

    // ---------------------------------------------------------------- details on request

    /// <summary>Alt or D-pad left is held (or the goal was tapped): the long texts are on the screen.</summary>
    public static bool DetailsHeld { get; private set; }
    /// <summary>Tests, the phone: show the details for this many seconds.</summary>
    public static float DetailsUntil = -1f;
    public const float TapSeconds = 6f;

    /// <summary>A finger on the goal: the long texts for a few seconds; a second tap puts them away.</summary>
    public void TapGoal(Vector2 screen)
    {
        var rt = DetailsHeld ? detailPanel : On(statusPanel) ? statusPanel : clockPanel;
        if (!On(rt) || !RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screen, null, out Vector2 at)) return;
        var r = rt.rect;
        if (at.x >= r.xMin && at.x <= r.xMax && at.y >= r.yMin && at.y <= r.yMax) DetailsUntil = DetailsHeld ? -1f : Time.unscaledTime + TapSeconds;
    }

    private static bool Asked()
    {
        if (PanelOpen || Time.timeScale == 0f || NetSession.Typing) return false;
        if (Time.unscaledTime < DetailsUntil) return true;
        var kb = Keyboard.current; var pad = Gamepad.current;
        return (kb != null && kb.leftAltKey != null && kb.leftAltKey.isPressed) || (pad != null && Vehicle.Current == null && pad.dpad.left.isPressed && !BuildMode.IsOpen);
    }

    private void RefreshDetails()
    {
        if (detailPanel == null) return;
        bool show = DetailsHeld && !PanelOpen;
        if (detailPanel.gameObject.activeSelf != show) detailPanel.gameObject.SetActive(show);
        if (!show) return;
        var clock = WorldClock.Instance; var ui = UIManager.Instance;
        string s = GoalText(out _);
        if (clock != null) s += "\n\n" + Loc.Display(Loc.Raw("Day") + " " + clock.Day + "  ·  " + clock.SeasonName() + "  ·  " + clock.WeatherName());
        if (ui != null && ui.LastMessage != "") s += "\n<color=" + UiTheme.DimHex + ">" + ui.LastMessage + "</color>";
        Put(detailText, UiKit.Keycaps(Glyphs.Apply(s)));
    }

    // ---------------------------------------------------------------- the keys that work now

    /// <summary>Words on the screen now without the key list.</summary>
    public int WordsShown
    {
        get
        {
            int n = 1;   // the N of the minimap
            if (On(clockPanel)) n += HudText.Words(timeLabel.text) + HudText.Words(weatherLabel.text) + HudText.Words(moneyLabel.text);
            if (On(statusPanel)) n += HudText.Words(statusText.text);
            if (On(trainingPanel)) n += HudText.Words(trainingText.text);
            if (On(hintPanel)) n += HudText.Words(contextRaw);
            if (On(truckPanel)) n += 3 + (loadRow.activeSelf ? HudText.Words(loadLabel.text) : 0) + (truckText.gameObject.activeSelf ? HudText.Words(truckText.text) : 0);
            if (StepCardShown) n += 7;
            n += CelebrationCard.Words;
            var life = PlayerLife.Instance; if (life != null && life.Hud != null && life.Hud.Shown) n += HudText.Words(life.Hud.LastText);
            if (UIManager.Instance != null) n += HudText.Words(UIManager.Instance.MessageShown);
            if (DaySummary.Instance != null && DaySummary.Instance.IsOpen) n += 15;
            return n;
        }
    }
    private static bool On(RectTransform rt) => rt != null && rt.gameObject.activeSelf;
    /// <summary>Rows of the key list on the screen (tests).</summary>
    public int KeyRowsShown { get; private set; }

    /// <summary>At most four keys that do something now; as many as the word limit leaves room for.</summary>
    private void RefreshKeys()
    {
        if (keysPanel == null) return;
        KeyRowsShown = 0;
        if (hintsEnabled && !PanelOpen && !GameMenu.IsOpen && !TouchInput.Active && !StepCardShown && !DetailsHeld && !BuildMode.IsOpen)
        {
            int left = HudText.HudWords - WordsShown;
            bool rtl = Loc.IsArabic;
            foreach (var line in ContextHelp.Now(On(hintPanel) ? contextRaw : null))
            {
                string shown = rtl ? line.key + " " + line.text : line.key + " " + line.text;
                int w = HudText.Words(shown);
                if (w > left || KeyRowsShown >= keyRows.Length) break;
                left -= w;
                keyRows[KeyRowsShown].Set(rtl ? line.text + " " + line.key : shown, rtl ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
                KeyRowsShown++;
            }
        }
        for (int i = 0; i < keyRows.Length; i++) if (keyRows[i].gameObject.activeSelf != i < KeyRowsShown) keyRows[i].gameObject.SetActive(i < KeyRowsShown);
        bool any = KeyRowsShown > 0;
        if (keysPanel.gameObject.activeSelf != any) keysPanel.gameObject.SetActive(any);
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
        if (FuelGuide.Active) targetPos = FuelGuide.Target.pos;
        else if (v is Vehicle truck && !(v is Tractor) && v.CanCarry) { var z = TruckTarget(truck); if (z == null) return; targetPos = z.transform.position; }
        else if (v.Fuel < v.fuelCapacity * 0.2f && DeliveryZone.LoadingBay != null) targetPos = DeliveryZone.LoadingBay.transform.position;
        else if (FarmFields.Instance != null && FarmFields.Instance.Fields.Count > 0) targetPos = FarmFields.Instance.Fields[0].center;
        else return;
        Vector3 to = targetPos - v.transform.position; to.y = 0f;
        float angle = Vector3.SignedAngle(Vector3.ProjectOnPlane(v.transform.forward, Vector3.up), to, Vector3.up);
        arrow.localRotation = Quaternion.Euler(0, 0, -angle);
    }

    private static DeliveryZone TruckTarget(Vehicle truck)
    {
        var eco = EconomyManager.Instance;
        bool loaded = truck.CargoWeight > 0.5f && (eco == null || truck.CargoWeight >= truck.CargoCapacity * 0.98f || eco.StorageWeight < 0.5f);
        return loaded ? DeliveryZone.Market : DeliveryZone.LoadingBay;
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
        string cond = Mathf.Min(eng, tyre) < 50 ? "#FF6B5B" : Mathf.Min(eng, tyre) < 80 ? "#F2B84B" : "#C9C4B6";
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
        // the text says only what no picture can: how far to the next stop, and the cruise speed
        var sb = new StringBuilder();
        var target = v.CanCarry && !(v is Tractor) ? TruckTarget(v) : null;
        if (target != null) sb.Append("<color=").Append(UiTheme.DimHex).Append('>').Append(Loc.Display(Loc.Raw(target == DeliveryZone.Market ? "Market" : "Loading bay") + " " + Vector3.Distance(target.transform.position, v.transform.position).ToString("F0") + " " + Loc.Raw("m"))).Append("</color>");
        string cruise = CruiseLine(v);
        if (cruise != null) { sb.Length = 0; sb.Append(cruise); }
        Put(truckText, sb.ToString());
        bool say = sb.Length > 0 && !TouchInput.Active && (UIManager.Instance == null || UIManager.Instance.MessageShown == "");
        if (truckText.gameObject.activeSelf != say) truckText.gameObject.SetActive(say);
    }

    // ---------------------------------------------------------------- vehicle cluster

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
    /// <summary>The low-fuel bar blinks: lit this half of the beat.</summary>
    public static bool FuelBlinkOn(float time) => (time * 2f) % 1f < 0.5f;
    public static float DamageFraction(Vehicle v) => v == null ? 0f : Mathf.Clamp01(1f - Mathf.Min(v.EngineCondition, v.TyreCondition));
    public static float RpmFraction(Vehicle v) => v == null || !v.Drive.EngineOn ? 0f : Mathf.Clamp01(v.Drive.Rpm / 2400f);

    private void RefreshGauges(Vehicle v)
    {
        if (fuelFill == null) return;
        float fuel = FuelFraction(v), dmg = DamageFraction(v), rpm = RpmFraction(v);
        SetBar(fuelFill, fuel, fuel <= FuelGuide.Low ? (FuelBlinkOn(Time.unscaledTime) ? UiTheme.Bad : UiTheme.TextMuted) : fuel < 0.35f ? UiTheme.Warn : UiTheme.Good);
        SetBar(damageFill, dmg, dmg > 0.5f ? UiTheme.Bad : dmg > 0.2f ? UiTheme.Warn : UiTheme.TextMuted);
        // speed dial: 270 degree arc (top speed of this vehicle = full), rpm on the thin inner ring, gear underneath
        float kmh = Mathf.Abs(v.Speed) * 3.6f, top = Mathf.Max(10f, v.maxSpeed * 3.6f);
        UiKit.SetArc(speedArc, kmh / top);
        UiKit.SetArc(rpmArc, rpm);
        if (rpmArc != null) rpmArc.color = rpm > 0.9f ? UiTheme.Bad : UiTheme.Info;
        if (speedValue != null) speedValue.text = Vehicle.Kmh(v.Speed);
        if (speedUnit != null) { Loc.ApplyFont(speedUnit); speedUnit.text = Loc.T("km/h"); }
        if (gearValue != null) gearValue.text = v.Drive.EngineOn ? v.Drive.GearLabel : "-";
        // a machine in good order has no damage bar
        bool worn = dmg > 0.2f;
        if (damageRow.activeSelf != worn) damageRow.SetActive(worn);
        bool showLoad = v.CanCarry;
        if (loadRow.activeSelf != showLoad) loadRow.SetActive(showLoad);
        if (showLoad)
        {
            float load = Mathf.Clamp01(v.LoadFraction);
            SetBar(loadFill, load, load > 0.98f ? UiTheme.Good : UiTheme.Accent);
            Put(loadLabel, Mathf.RoundToInt(load * 100f) + "%");
        }
        RefreshTool(v as Tractor);
        LayoutBars();
    }

    /// <summary>The tool on the tractor as pictures: which one, up or down, folded, cruise control.</summary>
    private void RefreshTool(Tractor t)
    {
        var kind = t != null ? t.ActiveImplement : Implement.None;
        bool show = kind != Implement.None;
        if (toolRow.gameObject.activeSelf != show) toolRow.gameObject.SetActive(show);
        if (!show) return;
        UiKit.SetIcon(toolIcon, ToolIcon(kind), t.Working ? UiTheme.Good : t.ImplementLowered ? UiTheme.Accent : UiTheme.TextDim);
        UiKit.SetIcon(toolState, t.ImplementLowered ? "arrow_down" : "arrow_up", t.Working ? UiTheme.Good : t.ImplementLowered ? UiTheme.Accent : UiTheme.TextDim);
        UiKit.SetIcon(toolFold, "lock", UiTheme.Warn);
        if (toolFold.enabled != t.ImplementFolded) toolFold.enabled = t.ImplementFolded;
    }

    /// <summary>Picture of an implement (HUD, vehicles page).</summary>
    public static string ToolIcon(Implement k) => k == Implement.Seeder ? "implement_seeder" : k == Implement.Harvester ? "vehicle_harvester" : UiKit.HasIcon("implement_" + k.ToString().ToLowerInvariant()) ? "implement_" + k.ToString().ToLowerInvariant() : "implement_plow";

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

    private struct ClockKey { public int step, day, weather, money; public int voice; public bool Same(ClockKey o) => step == o.step && day == o.day && weather == o.weather && money == o.money && voice == o.voice; }
    private ClockKey clockShown;
    private bool clockStale = true;
    private void RefreshClock()
    {
        if (clockText == null) return;
        bool show = !PanelOpen;
        if (clockPanel.gameObject.activeSelf != show) clockPanel.gameObject.SetActive(show);
        if (!show) return;
        // Four checks a second, but the texts are only built when something they show changed.
        var wc = WorldClock.Instance;
        var key = new ClockKey { step = wc != null ? Mathf.FloorToInt(wc.DayProgress * 288f) : -1, day = wc != null ? wc.Day : 0, weather = wc != null ? (int)wc.Weather : 0,
            money = EconomyManager.Instance != null ? EconomyManager.Instance.Money : -1, voice = Loc.Voice };
        if (!clockStale && key.Same(clockShown)) return;
        clockShown = key; clockStale = false;
        Loc.ApplyFont(clockText);
        clockText.alignment = Loc.IsArabic ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.TopRight;
        clockText.text = ClockText();   // kept (hidden) as the plain-text version; the block shows the cells below
        var clock = WorldClock.Instance; var eco = EconomyManager.Instance;
        foreach (var l in new[] { timeLabel, weatherLabel, moneyLabel }) Loc.ApplyFont(l);
        if (clock != null)
        {
            timeLabel.text = clock.TimeText();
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
        string p = !hintsEnabled || GameMenu.IsOpen || PanelOpen ? null : (StuckRescue.Prompt ?? InteractionController.CurrentPrompt ?? ContextHelp.Prompt());
        if (p != null && !DetailsHeld && !TouchInput.Active) { int nl = p.IndexOf('\n'); if (nl > 0) p = p.Substring(0, nl); }   // the growth, price and need lines: on request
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

    /// <summary>A bar of the gauge cluster with its picture; returns the fill (its anchorMax.x is the value).</summary>
    private RectTransform MakeBar(Transform parent, string name, string icon, out GameObject row, bool number, out TextMeshProUGUI label)
    {
        var r = MenuKit.Rect(name, parent);
        r.sizeDelta = new Vector2(0f, 34f);
        barRows.Add(r);
        var ic = UiKit.IconImage(r, icon, 28f, UiTheme.TextDim); ic.name = "Icon";
        var track = MenuKit.Rect("Track", r, typeof(Image));
        var ti = track.GetComponent<Image>(); ti.raycastTarget = false;
        if (!UiKit.Sliced(ti, "bar_track", Color.white)) ti.color = UiTheme.Track;
        ti.pixelsPerUnitMultiplier = 3f;
        var frt = MenuKit.Rect("Fill", track, typeof(Image));
        frt.pivot = new Vector2(0f, 0.5f); frt.anchorMin = Vector2.zero; frt.anchorMax = new Vector2(1f, 1f); frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;
        var fi = frt.GetComponent<Image>(); fi.raycastTarget = false;
        if (!UiKit.Sliced(fi, "bar_fill_white", Accent)) fi.color = Accent;
        fi.pixelsPerUnitMultiplier = 3f;
        label = null;
        if (number) { label = Cell(r, "Number", UiTheme.Small, UiTheme.Text, true); }
        row = r.gameObject;
        return frt;
    }

    private int barsKey = -1;
    /// <summary>The bars that are on, under each other; the picture on the reading side.</summary>
    private void LayoutBars()
    {
        bool rtl = Loc.IsArabic;
        int key = (rtl ? 1 : 0) + (toolRow.gameObject.activeSelf ? 2 : 0) + (damageRow.activeSelf ? 4 : 0) + (loadRow.activeSelf ? 8 : 0);
        if (key == barsKey) return;
        barsKey = key;
        float side = rtl ? 1f : 0f, dir = rtl ? -1f : 1f; int shown = 0;
        foreach (var r in barRows) if (r.gameObject.activeSelf) shown++;
        float y = (shown * 42f + (toolRow.gameObject.activeSelf ? 58f : 0f)) * 0.5f;
        if (toolRow.gameObject.activeSelf)
        {
            toolRow.anchorMin = toolRow.anchorMax = new Vector2(side, 0.5f); toolRow.pivot = new Vector2(side, 1f);
            toolRow.sizeDelta = new Vector2(150f, 50f); toolRow.anchoredPosition = new Vector2(0f, y);
            Place(toolIcon.rectTransform, side, Vector2.zero, new Vector2(48f, 48f), 0.5f);
            Place(toolState.rectTransform, side, new Vector2(dir * 56f, 0f), new Vector2(30f, 30f), 0.5f);
            Place(toolFold.rectTransform, side, new Vector2(dir * 92f, 0f), new Vector2(28f, 28f), 0.5f);
            y -= 58f;
        }
        foreach (var r in barRows)
        {
            if (!r.gameObject.activeSelf) continue;
            r.anchorMin = new Vector2(0f, 0.5f); r.anchorMax = new Vector2(1f, 0.5f); r.pivot = new Vector2(0.5f, 1f); r.anchoredPosition = new Vector2(0f, y); r.sizeDelta = new Vector2(0f, 34f);
            y -= 42f;
            Place((RectTransform)r.Find("Icon"), side, Vector2.zero, new Vector2(28f, 28f), 0.5f);
            var num = r.Find("Number") as RectTransform; float room = num != null ? 62f : 0f;
            var tr = (RectTransform)r.Find("Track");
            tr.anchorMin = new Vector2(0f, 0.5f); tr.anchorMax = new Vector2(1f, 0.5f); tr.pivot = new Vector2(0.5f, 0.5f);
            tr.offsetMin = new Vector2(rtl ? room : 40f, -5f); tr.offsetMax = new Vector2(rtl ? -40f : -room, 5f);
            if (num != null) { Place(num, 1f - side, Vector2.zero, new Vector2(58f, 30f), 0.5f); loadLabel.alignment = rtl ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.MidlineRight; }
        }
    }

    /// <summary>[H]: the tablet's Help page.</summary>
    public void ToggleHelp() => ToggleTablet(FarmInfoScreen.Page.Help);

    /// <summary>A key that opens a tablet page and closes it again ([H] help, [M] prices).</summary>
    private static void ToggleTablet(FarmInfoScreen.Page page)
    {
        var tab = FarmInfoScreen.Instance;
        if (tab == null || Time.timeScale == 0f) return;
        if (tab.Open == page) tab.Close();
        else if (tab.Open != FarmInfoScreen.Page.None || !PanelOpen) tab.Show(page);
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

        clockPanel = MakePanel("Clock", new Vector2(1, 1), new Vector2(-Edge, -Edge), new Vector2(ColumnWidth, 0), out clockText, UiTheme.Body);
        clockText.gameObject.SetActive(false);
        clockPanel.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(32, 32, 26, 26);
        BuildClock();
        statusPanel = MakePanel("Status", new Vector2(1, 1), new Vector2(-Edge, -84), new Vector2(ColumnWidth, 0), out statusText, UiTheme.Body);
        statusPanel.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(32, 32, 26, 28);
        statusPanel.GetComponent<VerticalLayoutGroup>().spacing = UiTheme.S2 + 2f;
        goalIcon = UiKit.IconImage(statusText.transform, "flag", 32f, UiTheme.Accent, "Goal icon");
        goalBar = MenuKit.Rect("Goal bar", statusPanel, typeof(Image), typeof(LayoutElement));
        goalBar.GetComponent<LayoutElement>().preferredHeight = 6f;
        var gt = goalBar.GetComponent<Image>(); gt.raycastTarget = false;
        if (!UiKit.Sliced(gt, "bar_track", Color.white)) gt.color = UiTheme.Track;
        gt.pixelsPerUnitMultiplier = 4f;
        goalFill = MenuKit.Rect("Fill", goalBar, typeof(Image));
        goalFill.anchorMin = Vector2.zero; goalFill.anchorMax = Vector2.one; goalFill.offsetMin = goalFill.offsetMax = Vector2.zero;
        var gf = goalFill.GetComponent<Image>(); gf.raycastTarget = false;
        if (!UiKit.Sliced(gf, "bar_fill_white", Accent)) gf.color = Accent;
        gf.pixelsPerUnitMultiplier = 4f;
        infoPanel = MakePanel("CropInfo", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620, 0), out infoText, UiTheme.Body);
        // the one button prompt, bottom-centre, as wide as its words
        hintPanel = MakePanel("Context help", new Vector2(0.5f, 0), new Vector2(0, Edge), new Vector2(0, 0), out var unused, UiTheme.Lead);
        unused.gameObject.SetActive(false);
        hintPanel.GetComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        promptKeys = KeyPrompt.Create(hintPanel, UiTheme.Lead);
        hintPanel.gameObject.SetActive(false);
        trainingPanel = MakePanel("Training", new Vector2(1, 1), new Vector2(-Edge, -84), new Vector2(ColumnWidth, 0), out trainingText, UiTheme.Body);
        detailPanel = MakePanel("Details", new Vector2(1, 1), new Vector2(-Edge, -170), new Vector2(520f, 0), out detailText, UiTheme.Body);
        detailPanel.gameObject.SetActive(false);
        // the keys that work now, on the reading side at the top
        keysPanel = MakePanel("Keys", new Vector2(0, 1), new Vector2(Edge, -Edge), new Vector2(0, 0), out var none, UiTheme.Body);
        none.gameObject.SetActive(false);
        keysPanel.GetComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        keysPanel.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(30, 34, 28, 28); keysPanel.GetComponent<VerticalLayoutGroup>().spacing = UiTheme.S2;
        for (int k = 0; k < keyRows.Length; k++) keyRows[k] = KeyPrompt.Create(keysPanel, UiTheme.Body, "Key " + k);
        keysPanel.gameObject.SetActive(false);
        truckPanel = MakePanel("Gauges", new Vector2(1, 0), new Vector2(-Edge, Edge), new Vector2(GaugeWidth, 0), out truckText, UiTheme.Body);   // vehicle cluster in the far bottom corner
        truckText.alignment = TextAlignmentOptions.TopLeft;
        truckPanel.GetComponent<VerticalLayoutGroup>().spacing = UiTheme.S2;
        // speed dial on the outer side, the tool and the bars beside it
        var dialRow = MenuKit.Rect("Dial row", truckPanel, typeof(LayoutElement));
        dialRow.GetComponent<LayoutElement>().preferredHeight = 168f;
        dialRow.SetAsFirstSibling();
        BuildDial(dialRow);
        barsBox = MenuKit.Rect("Bars", dialRow);
        toolRow = MenuKit.Rect("Tool", barsBox);
        toolIcon = UiKit.IconImage(toolRow, "implement_plow", 48f, UiTheme.TextDim, "Tool icon"); toolState = UiKit.IconImage(toolRow, "arrow_up", 30f, UiTheme.TextDim, "Tool state"); toolFold = UiKit.IconImage(toolRow, "lock", 28f, UiTheme.Warn, "Tool folded");
        toolRow.gameObject.SetActive(false);
        fuelFill = MakeBar(barsBox, "Fuel", "fuel", out _, false, out _);
        loadFill = MakeBar(barsBox, "Load", "warehouse", out loadRow, true, out loadLabel);
        damageFill = MakeBar(barsBox, "Damage", "poi_workshop", out damageRow, false, out _);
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
        truckPanel.gameObject.SetActive(false);
        infoPanel.gameObject.SetActive(false);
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
        Mirror(truckPanel, !rtl);
        Mirror(detailPanel, !rtl);
        Mirror(keysPanel, rtl);
        barsKey = -1;
        LayoutCluster(rtl);
        foreach (var t in new[] { statusText, infoText, trainingText, detailText })
        {
            Loc.ApplyFont(t);
            t.alignment = rtl ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft;
        }
        Loc.ApplyFont(truckText);
        truckText.alignment = rtl ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft;
        glyphVersion = GameInput.Version;
        RefreshContext();
        // room for the picture beside the goal
        statusText.margin = rtl ? new Vector4(0f, 0f, 44f, 0f) : new Vector4(44f, 0f, 0f, 0f);
        Place(goalIcon.rectTransform, rtl ? 1f : 0f, Vector2.zero, new Vector2(32f, 32f), 0.5f);
        clockStale = true;
        RefreshClock();
        RefreshStatus();
        RefreshTraining();
        if (infoBed != null) ShowCropInfo(infoBed);
    }

    /// <summary>The urgent line under the goal (storm, bite, power short), hidden most of the time.</summary>
    private void RefreshTraining()
    {
        if (trainingPanel == null) return;
        string line = PanelOpen || CelebrationCard.Showing || (DaySummary.Instance != null && DaySummary.Instance.IsOpen) ? null : HudLines.Top();
        bool show = !string.IsNullOrEmpty(line);
        if (show) Put(trainingText, UiKit.Keycaps(Glyphs.Apply(HudText.Short(line, HudText.LineWords))));
        if (trainingPanel.gameObject.activeSelf != show) trainingPanel.gameObject.SetActive(show);
    }

    /// <summary>Partner brand shown beside a greenhouse module (unshaped), or "".</summary>
    public static string PartnerName(ModuleType module)
    {
        if (sponsors?.slots == null) return "";
        string id = module.ToString();
        foreach (var s in sponsors.slots)
            if (s.module == id && !string.IsNullOrEmpty(s.slot)) return SponsorSlots.Name(s.slot);
            else if (s.module == id) return Loc.Pick(s.nameEn, s.nameAr) ?? "";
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

    /// <summary>One line: weather and temperature, the clock, the money.</summary>
    private void BuildClock()
    {
        clockTop = MenuKit.Rect("Time row", clockPanel, typeof(LayoutElement));
        clockTop.GetComponent<LayoutElement>().preferredHeight = 34f;
        weatherIcon = UiKit.IconImage(clockTop, "weather_sun", 30f, UiTheme.TextDim, "Weather icon");
        weatherLabel = Cell(clockTop, "Temperature", UiTheme.Body, UiTheme.TextDim, false);
        timeLabel = Cell(clockTop, "Time", UiTheme.Lead, UiTheme.Text, true);
        moneyIcon = UiKit.IconImage(clockTop, "coins", 26f, UiTheme.Accent, "Money icon");
        moneyLabel = Cell(clockTop, "Money", UiTheme.Lead, UiTheme.AccentHi, true);
    }

    /// <summary>Place the cells in reading direction, each as wide as its words; the plate is as wide as the line.</summary>
    private void LayoutClock(bool rtl)
    {
        if (clockTop == null) return;
        float side = rtl ? 1f : 0f, dir = rtl ? -1f : 1f, x = 0f;
        var al = rtl ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft;
        System.Action<RectTransform, float, float, float> Next = (rt, w, h, gap) => { Place(rt, side, new Vector2(dir * x, 0f), new Vector2(w, h), 0.5f); x += w + gap; };
        System.Action<TextMeshProUGUI, float> Words = (t, gap) => { t.alignment = al; Next(t.rectTransform, Mathf.Ceil(t.GetPreferredValues(t.text).x) + 4f, 34f, gap); };
        Next(weatherIcon.rectTransform, 30f, 30f, 8f); Words(weatherLabel, 22f); Words(timeLabel, 22f); Next(moneyIcon.rectTransform, 26f, 26f, 8f); Words(moneyLabel, 0f);
        clockPanel.sizeDelta = new Vector2(x + 64f, clockPanel.sizeDelta.y);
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
        barsBox.offsetMin = new Vector2(rtl ? 180f : 0f, 0f); barsBox.offsetMax = new Vector2(rtl ? 0f : -180f, 0f);
    }

    /// <summary>The goal line of the HUD: at most six words, its picture and how far it is (0..1, -1 = no bar).</summary>
    public static string GoalShort(out float progress, out string icon)
    {
        progress = -1f; icon = "flag";
        if (GrowFarm.Climbing)
        {
            var n = GrowFarm.Instance.Core.Next; int have = EconomyManager.Instance != null ? EconomyManager.Instance.Money : 0;
            progress = Mathf.Clamp01(have / (float)n.price);
            return Loc.Display(Loc.Raw(n.name) + "  " + Mathf.Min(have, n.price) + " / " + n.price);
        }
        var sm = ScenarioManager.Instance;
        if (sm != null && sm.Running) { icon = "vehicle_tractor"; return HudText.Short(sm.ProgressText(), HudText.GoalWords); }
        var mm = MissionManager.Instance;
        if (mm == null || mm.Missions.Length == 0 || mm.AllDone || mm.Current == null) { var next = NextUp.Line(out icon, out progress); return next != "" ? HudText.Short(Loc.Display(next), HudText.GoalWords) : ""; }   // free play: the closest reward
        var m = mm.Current;
        if (m.target > 1f) progress = Mathf.Clamp01(mm.Progress / m.target);
        return HudText.Short(Loc.Display(GoalCard.Text(m, out icon)), HudText.GoalWords);
    }

    private static string Title(string s) => "<color=#" + ColorUtility.ToHtmlStringRGB(Accent) + "><b>" + s + "</b></color>";

    /// <summary>The goal in full, for the details card: title, what to do, how far (0..1, -1 = no bar) and what else is open.</summary>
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
        string others = mm.OtherGoalsLine();   // free choice: what else is open, one quiet line
        if (others != null) s += "\n<size=85%><color=" + UiTheme.DimHex + ">" + others + "</color></size>";
        return s;
    }

    private void RefreshStatus()
    {
        if (statusText == null) return;
        string goal = GoalShort(out float progress, out string icon);
        bool line = Vehicle.Current != null && On(trainingPanel);   // at work the line about the field stands here
        bool card = (DaySummary.Instance != null && DaySummary.Instance.IsOpen) || CelebrationCard.Showing, busy = Vehicle.Current != null && UIManager.Instance != null && UIManager.Instance.MessageShown != "";
        bool show = goal != "" && !PanelOpen && !StepCardShown && !line && !card && !busy && !DetailsHeld;   // while the controls are taught, that is the goal
        if (statusPanel.gameObject.activeSelf != show) statusPanel.gameObject.SetActive(show);
        if (!show) return;
        Put(statusText, goal);
        UiKit.SetIcon(goalIcon, icon, UiTheme.Accent);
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
public class SponsorSlot { public string module, slot, nameEn, nameAr, taglineEn, taglineAr; }

[System.Serializable]
public class SponsorFile { public SponsorSlot[] slots; }
