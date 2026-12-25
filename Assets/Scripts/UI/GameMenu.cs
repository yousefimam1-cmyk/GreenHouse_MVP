using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Front end (title screen, main menu, Career save slots and new-farm wizard, Multiplayer - GameMenuFrontEnd.cs),
/// pause menu (P / Start), save slots, settings and key rebinding, all built in code.
/// Keyboard, mouse and gamepad: Up/Down select, Left/Right change a setting, Enter / A choose, Esc / B back.
/// The game is paused (timeScale 0) while the menu is open. Autosaves every in-game day (SaveSlots).
/// </summary>
[MazraaSystem(60)]
public partial class GameMenu : MonoBehaviour   // settings hub and pages: GameMenuSettings.cs
{
    public enum Mode { Closed, Main, Pause }
    private enum PageId { Farmer = 1000, Root = 0, Save, Load, Settings, Controls, ConfirmNew, Campaign, Map, Start, Economy, Credits, Achievements, SettingsPage,
                          Title, Career, SlotActions, ConfirmDelete, GameModePick, FreeMoney, ChallengePick, FarmName, Multiplayer, MpJoin, MpSettings,
                          MpHost, MpCode, MpBrowse, MpPlayers, MpPlayer }

    /// <summary>Show the main menu when the game starts (headless tests turn this off).</summary>
    public static bool ShowOnStart = true;
    public static GameMenu Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.mode != Mode.Closed;
    /// <summary>The title / main menu is showing (not the in-game pause menu).</summary>
    public static bool OnTitle => Instance != null && Instance.mode == Mode.Main;

    public Mode CurrentMode => mode;
    public MenuList List => list;
    /// <summary>The "press any key" page is up (a tap anywhere starts).</summary>
    public bool TitlePage => mode != Mode.Closed && page == PageId.Title;
    public Canvas MenuCanvas => canvas;

    private Mode mode = Mode.Closed;
    private PageId page = PageId.Root;
    private readonly Stack<KeyValuePair<PageId, int>> history = new Stack<KeyValuePair<PageId, int>>();   // page + selected row to return to
    private Canvas canvas;
    private MenuList list;
    private int openedFrame, rebindEndFrame = -10;
    private float timeScaleBefore = 1f;
    private bool waitingForKey;
    private NewFarm pending = new NewFarm();   // new-farm wizard / pause-menu New game choices
    private UnityEngine.UI.Image backdrop;

    private void Awake() => Instance = this;

    private void OnEnable() { WorldClock.DayStarted += OnDay; GameEvents.NewGameStarted += OnNewGame; }
    private void OnDisable() { WorldClock.DayStarted -= OnDay; GameEvents.NewGameStarted -= OnNewGame; }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        Loc.OnLanguageChanged -= OnLanguage;
        GameInput.CancelRebind();
        if (mode != Mode.Closed) Time.timeScale = 1f;
    }

    private void Start()
    {
        canvas = MenuKit.Canvas("Game Menu UI", transform, 90);
        backdrop = MenuKit.Backdrop(canvas.transform, 0.7f);
        list = new MenuList(canvas.transform, 860);
        canvas.gameObject.SetActive(false);
        Loc.OnLanguageChanged += OnLanguage;
        bool skip = SaveSlots.JustLoaded;
        SaveSlots.JustLoaded = false;
        // A moment after start, so UIManager has found the player's input (cursor / look) first.
        if (ShowOnStart && !skip) Invoke(nameof(OpenMainMenu), 0.05f);
        else if (skip && UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(UiText.T("Game loaded"));
    }

    private void OpenMainMenu() { if (mode == Mode.Closed) OpenTitle(); }

    private void OnLanguage() { if (mode != Mode.Closed) list.Refresh(); }

    private void OnNewGame() { SaveSlots.ActiveSlot = 0; }

    // Autosave a moment after midnight, once the other systems have rolled the day over.
    private void OnDay(int day) { if (GameSettings.AutosaveMinutes != -1) return; CancelInvoke(nameof(Autosave)); Invoke(nameof(Autosave), 0.5f); }   // Settings > Game > Autosave

    private void Autosave()
    {
        SaveSlots.Autosave();
        if (UIManager.Instance != null && !IsOpen) UIManager.Instance.ShowAlertMessage(UiText.T("Autosaved"));
    }

    // ------------------------------------------------------------------ open / close

    public void Open(Mode m)
    {
        if (canvas == null || m == Mode.Closed) return;
        if (mode == Mode.Closed)
        {
            timeScaleBefore = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            canvas.gameObject.SetActive(true);
            if (m == Mode.Pause) UiSounds.Play("ui_open");
            if (UIManager.Instance != null) UIManager.Instance.SetExternalPanel(true);
        }
        mode = m;
        ApplyLayout();
        openedFrame = Time.frameCount;
        history.Clear();
        ShowPage(PageId.Root);
    }

    /// <summary>Main and pause menu: list on the left (main: over the moving farm; pause: over the frozen game, lightly dimmed).</summary>
    private void ApplyLayout()
    {
        var p = list.Panel;
        bool main = mode == Mode.Main;
        // Both menus: column on the left (MainMenuScene draws the farm cards / overview on the right).
        if (backdrop != null) { var sc = UiTheme.Scrim; sc.a = main ? 0.05f : 0.45f; backdrop.color = sc; }
        p.anchorMin = p.anchorMax = new Vector2(0f, 0.5f);
        p.pivot = new Vector2(0f, 0.5f);
        p.anchoredPosition = new Vector2(48f, -60f);   // room for the logo above the longest list
        p.sizeDelta = new Vector2(700f, p.sizeDelta.y);
        TouchUi.MenuPanel(p);
    }

    public void Close()
    {
        if (mode == Mode.Closed) return;
        GameInput.CancelRebind();
        waitingForKey = false;
        mode = Mode.Closed;
        canvas.gameObject.SetActive(false);
        Time.timeScale = timeScaleBefore;
        if (UIManager.Instance != null) UIManager.Instance.SetExternalPanel(false);
    }

    private void Update()
    {
        if (canvas == null) return;
        if (mode == Mode.Closed)
        {
            if (GameInput.Pressed(GameAction.Pause)) Open(Mode.Pause);
            return;
        }
        // waiting for a keyboard key: without a keyboard B / Circle gets you out again
        if (GameInput.Rebinding && UnityEngine.InputSystem.Gamepad.current != null && UnityEngine.InputSystem.Gamepad.current.buttonEast.wasPressedThisFrame) { GameInput.CancelRebind(); rebindEndFrame = Time.frameCount; return; }
        if (Time.frameCount == openedFrame || GameInput.Rebinding || Time.frameCount - rebindEndFrame < 3) return;
        if (page == PageId.Title) { if (TitleInput()) ShowPage(PageId.Root); return; }   // "Press any key / A to start"
        if (mode == Mode.Pause && page == PageId.Root && GameInput.Pressed(GameAction.Pause)) { Close(); return; }
        if (MenuNav.Back()) { Back(); return; }
        MpWatch();
        if (mode == Mode.Closed) return;
        if (SettingsTabInput() || IpPageInput()) return;
        list.HandleInput();
    }

    public void Back()
    {
        UiSounds.Play("ui_back");
        if (history.Count > 0) { var h = history.Pop(); ShowPage(h.Key, false, h.Value); return; }
        if (mode == Mode.Pause) Close();
        else if (mode == Mode.Main && page == PageId.Root) ShowPage(PageId.Title);   // B on the main menu: back to the title screen
    }

    private void Go(PageId p) { history.Push(new KeyValuePair<PageId, int>(page, list.Selected)); ShowPage(p); }

    /// <summary>Go back several pages at once, to the given page (e.g. after deleting a farm: back to Career).</summary>
    private void BackTo(PageId target)
    {
        while (history.Count > 0)
        {
            var h = history.Pop();
            if (h.Key == target) { ShowPage(h.Key, false, h.Value); return; }
        }
        ShowPage(target);
    }

    private void ShowPage(PageId p, bool fresh = true, int returnSel = 0)
    {
        page = p;
        int sel = fresh ? 0 : returnSel;
        list.Panel.gameObject.SetActive(p != PageId.Title);   // the title screen is only the logo and "press any key"
        if (ShowFrontEndPage(p, sel, fresh)) return;
        switch (p)
        {
            case PageId.Root: list.Show(() => MenuKit.Title(Loc.T(mode == Mode.Main ? "Mazraa" : "Paused")), RootRows(), () => UiText.T("[Enter] Choose   [Esc] Back"), sel); break;
            case PageId.Save: list.Show(() => MenuKit.Title(UiText.T("Save game")), SlotRows(true), () => UiText.T("[Enter] Choose   [Esc] Back")); break;
            case PageId.Load: list.Show(() => MenuKit.Title(UiText.T("Load game")), SlotRows(false), () => UiText.T("[Enter] Choose   [Esc] Back")); break;
            case PageId.Settings: ShowSettingsHub(fresh ? 0 : (int)settingsTab); break;
            case PageId.SettingsPage: ShowSettingsPage(sel); break;
            case PageId.Controls: list.Show(() => MenuKit.Title(UiText.T("Controls")), ControlRows(), ControlsFooter, sel); break;
            case PageId.Campaign: list.Show(() => MenuKit.Title(UiText.T("Campaign")), CampaignRows(), () => UiText.T("[Enter] Replay chapter story   [Esc] Back"), sel); break;
            case PageId.Map: list.Show(() => MenuKit.Title(UiText.T("Choose your map")), MapRows(), () => UiText.T("[Enter] Choose   [Esc] Back"), sel); break;
            case PageId.Start: list.Show(() => MenuKit.Title(UiText.T("How do you want to start?")), StartRows(), () => UiText.T("[Enter] Choose   [Esc] Back"), sel); break;
            case PageId.Economy: list.Show(() => MenuKit.Title(UiText.T("Economy difficulty")), EconomyRows(), () => UiText.T("[Enter] Start farming   [Esc] Back"), fresh ? 1 : sel); break;
            case PageId.Credits: list.Show(() => MenuKit.Title(UiText.T("Credits")), CreditRows(), () => UiText.T("[Esc] Back"), sel); break;
            case PageId.Achievements: list.Show(() => MenuKit.Title(Loc.Display(UiText.Raw("Achievements") + "  " + AchievementManager.UnlockedCount + "/" + AchievementManager.All.Length)), AchievementRows(), () => UiText.T("[Esc] Back"), sel); break;
            case PageId.ConfirmNew:
                list.Show(() => MenuKit.Title(UiText.T("Start a new game?")), new List<MenuRow>
                {
                    MenuRow.Button(() => UiText.T("No, go back"), Back),
                    MenuRow.Button(() => UiText.T("Yes, clear the current save (slots are kept)"), () => { pending = new NewFarm(); Go(PageId.Map); }),
                }, () => UiText.T("[Enter] Choose   [Esc] Back"));
                break;
        }
    }

    private List<MenuRow> CampaignRows()
    {
        var rows = new List<MenuRow>();
        var cm = CampaignManager.Instance;
        if (cm == null) return rows;
        string[] lines = cm.Overview().TrimEnd('\n').Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            int ch = i;
            string line = lines[i];
            rows.Add(new MenuRow
            {
                label = () => line,
                confirm = () => { Close(); cm.Show(cm.ChapterCard(ch, true, 0), 30f); },
                enabled = () => ch <= cm.CurrentChapter || (MissionManager.Instance != null && MissionManager.Instance.AllDone),
            });
        }
        return rows;
    }

    private static bool HasSave() => SaveData.HasKey("mazraa.introSeen") || SaveData.HasKey("mazraa.money") || SaveData.HasKey("mazraa.mission");

    // ------------------------------------------------------------------ pages

    private List<MenuRow> RootRows()
    {
        if (mode == Mode.Main) return MainRows();   // front end: Continue, Career, Multiplayer, Achievements, Settings, Credits, Quit
        var rows = new List<MenuRow>();   // pause menu
        rows.Add(MenuRow.Button(() => UiText.T("Resume"), Close).WithIcon("play"));
        rows.Add(MenuRow.Button(() => UiText.T("Map"), () => { Close(); if (Minimap.Instance != null) Minimap.Instance.SetFull(true); }).WithIcon("map"));
        // FS parity: the tabbed farm menu (Map, Calendar, Weather, Vehicles, Animals, Help + the pages below; Q / E or LB / RB switch tabs)
        rows.Add(MenuRow.Button(() => UiText.T("Farm menu (all tabs)"), () => { Close(); if (FarmInfoScreen.Instance != null) FarmInfoScreen.Instance.Show(FarmInfoScreen.Page.Map); }).WithIcon("home_menu"));
        rows.Add(MenuRow.Button(() => UiText.T("Farm overview"), () => { Close(); if (FarmInfoScreen.Instance != null) FarmInfoScreen.Instance.Show(FarmInfoScreen.Page.Stats); }).WithIcon("info"));
        rows.Add(MenuRow.Button(() => UiText.T("Inventory"), () => { Close(); if (FarmInfoScreen.Instance != null) FarmInfoScreen.Instance.Show(FarmInfoScreen.Page.Inventory); }).WithIcon("warehouse"));
        rows.Add(MenuRow.Button(() => UiText.T("Fields (precision farming)"), () => { Close(); if (FarmInfoScreen.Instance != null) FarmInfoScreen.Instance.Show(FarmInfoScreen.Page.Fields); }).WithIcon("poi_field"));
        rows.Add(MenuRow.Button(() => UiText.T("Market prices"), () => { Close(); if (FarmInfoScreen.Instance != null) FarmInfoScreen.Instance.Show(FarmInfoScreen.Page.Prices); }).WithIcon("coins"));
        rows.Add(MenuRow.Button(() => UiText.T("Contracts"), () => { Close(); if (FarmInfoScreen.Instance != null) FarmInfoScreen.Instance.Show(FarmInfoScreen.Page.Contracts); }).WithIcon("contract"));
        rows.Add(MenuRow.Button(() => UiText.T("Production"), () => { Close(); if (FarmInfoScreen.Instance != null) FarmInfoScreen.Instance.Show(FarmInfoScreen.Page.Production); }).WithIcon("poi_barn"));
        rows.Add(MenuRow.Button(() => UiText.T("Finances"), () => { Close(); if (FarmInfoScreen.Instance != null) FarmInfoScreen.Instance.Show(FarmInfoScreen.Page.Finances); }).WithIcon("money"));
        // farm life (FarmLife/*.cs): journal (level, stand orders, friends, festivals) and photo mode
        rows.Add(MenuRow.Button(() => UiText.T("Farm life journal"), () => { Close(); if (FarmLifeScreen.Instance != null) FarmLifeScreen.Instance.Show(FarmLifeScreen.Tab.Overview); }).WithIcon("journal"));
        // these had only a key on the keyboard (K, J, U, C): here they are for a controller as well
        rows.Add(MenuRow.Button(() => UiText.T("Learn"), () => { Close(); if (LearnMode.Instance != null) LearnMode.Instance.Open(); }).WithIcon("search"));
        rows.Add(MenuRow.Button(() => UiText.T("Collection book"), () => { Close(); if (CollectionBook.Instance != null) CollectionBook.Instance.Open(); }).WithIcon("star"));
        rows.Add(MenuRow.Button(() => UiText.T("Power and water"), () => { Close(); if (UtilitiesUI.Instance != null) UtilitiesUI.Instance.Open(); }).WithIcon("electricity"));
        rows.Add(MenuRow.Button(() => UiText.T("Farmer look"), () => { Close(); if (AppearancePanel.Instance != null) AppearancePanel.Instance.Open(); }).WithIcon("worker"));
        rows.Add(MenuRow.Button(() => UiText.T("Sleep until morning"), () => { Close(); if (SleepSystem.Instance != null) SleepSystem.Instance.TrySleep(); }).WithIcon("home_menu"));
        rows.Add(MenuRow.Button(() => UiText.T("Build"), () => { Close(); if (BuildMode.Instance != null) BuildMode.Instance.Open(); }).WithIcon("home_menu"));
        if (MultiplayerAvailable) rows.Add(MenuRow.Button(() => UiText.T("Multiplayer"), () => Go(PageId.Multiplayer)).WithIcon("friends"));
        rows.Add(MenuRow.Button(() => UiText.T("Photo mode"), () => { Close(); if (PhotoMode.Instance != null) PhotoMode.Instance.Enter(); }).WithIcon("photo"));
        if (CampaignManager.Instance != null && CampaignManager.Instance.Chapters.Length > 0)
            rows.Add(MenuRow.Button(() => UiText.T("Campaign"), () => Go(PageId.Campaign)).WithIcon("flag"));
        rows.Add(MenuRow.Button(() => UiText.T("Save game"), () => Go(PageId.Save)).WithIcon("save"));
        rows.Add(MenuRow.Button(() => UiText.T("Load game"), () => Go(PageId.Load)).WithIcon("load"));
        rows.Add(MenuRow.Button(() => UiText.T("Controls tutorial"), StartControls).WithIcon("controls"));
        rows.Add(MenuRow.Button(() => UiText.T("Tutorial"), StartTutorial).WithIcon("help"));
        rows.Add(MenuRow.Button(() => UiText.T("Settings"), () => Go(PageId.Settings)).WithIcon("settings"));
        rows.Add(MenuRow.Button(() => UiText.T("Achievements"), () => Go(PageId.Achievements)).WithIcon("trophy"));
        rows.Add(MenuRow.Button(() => UiText.T("New game"), () => { pending = new NewFarm(); Go(PageId.ConfirmNew); }).WithIcon("plus"));
        // Main menu: the front end (main menu column, Career, Multiplayer) over the cinematic farm
        rows.Add(MenuRow.Button(() => UiText.T("Main menu"), () => { mode = Mode.Main; ApplyLayout(); history.Clear(); ShowPage(PageId.Root); }).WithIcon("home_menu"));
        rows.Add(MenuRow.Button(() => UiText.T("Quit"), Quit).WithIcon("quit"));
        return rows;
    }

    // ------------------------------------------------------------------ new career: map -> start -> economy

    /// <summary>"Save to slot 1" with what is in it on a second, smaller line.</summary>
    private static string SlotLine(string key, int slot)
        => Loc.Display(UiText.Raw(key) + " " + slot + (SaveSlots.ActiveSlot == slot ? "  *" : "")) + "\n<size=78%>" + Loc.Display(SaveSlots.Describe(slot)) + "</size>";

    private List<MenuRow> MapRows()
    {
        var rows = new List<MenuRow>();
        foreach (var r in Regions.Listed)
        {
            var region = r;
            rows.Add(new MenuRow
            {
                label = () => Loc.Display(Regions.Name(region) + " - " + Regions.Country(region)),   // the description of the selected map is on the right (WizardSummary)
                value = () => Dlc.AllMapsFree || !region.dlc ? "" : UiText.T(Dlc.Owns(region.id) ? "DLC" : "DLC - not owned"),
                confirm = () => { if (!Regions.IsPlayable(region)) return; pending.region = region.id; pending.nameIndex = GameModes.DefaultFarmName(region.id); Go(NextAfterMap()); },
                enabled = () => Regions.IsPlayable(region),
            });
        }
        rows.Add(MenuRow.Button(() => UiText.T("Back"), Back));
        return rows;
    }

    private List<MenuRow> StartRows()
    {
        var rows = new List<MenuRow>();
        foreach (Career.Start st in Enum.GetValues(typeof(Career.Start)))
        {
            var start = st;
            rows.Add(new MenuRow
            {
                label = () => UiText.T(Career.StartName(start)) + "\n<size=70%><color=#FFFFFFAA>" + UiText.T(Career.StartDesc(start)) + "</color></size>",
                value = () => Career.StartMoney(start, pending.region).ToString("N0") + " " + Loc.Display(Currency(Regions.Find(pending.region), Loc.IsArabic)),   // in the money of the chosen map
                confirm = () => { pending.start = start; Go(PageId.Economy); },
            });
        }
        rows.Add(MenuRow.Button(() => UiText.T("Back"), Back));
        return rows;
    }

    private List<MenuRow> EconomyRows()
    {
        var rows = new List<MenuRow>();
        foreach (Career.Economy ec in Enum.GetValues(typeof(Career.Economy)))
        {
            var econ = ec;
            rows.Add(new MenuRow
            {
                label = () => UiText.T(Career.EconomyName(econ)),
                value = () => UiText.T(Career.EconomyDesc(econ)),
                confirm = () => { pending.economy = econ; if (pending.slot > 0) Go(PageId.FarmName); else StartCareer(pending.region, pending.start, econ); },
            });
        }
        rows.Add(MenuRow.Button(() => UiText.T("Back"), Back));
        return rows;
    }

    /// <summary>Start a new campaign farm with the chosen map, start and economy (pause menu New game; also used by tests).</summary>
    public void StartCareer(string region, Career.Start start, Career.Economy economy)
    {
        StartCareer(new NewFarm { region = region, start = start, economy = economy, mode = GameModes.Mode.Campaign, nameIndex = GameModes.DefaultFarmName(region) });
    }

    /// <summary>Start a new farm from the wizard: play mode, map, start / money / challenge, economy, name, save slot.</summary>
    public void StartCareer(NewFarm f)
    {
        if (NetSession.IsOnline && MultiplayerManager.Instance != null) MultiplayerManager.Instance.Leave(false);   // a new farm is never made inside a shared one
        if (f == null) return;
        string region = Regions.IsPlayable(Regions.Find(f.region)) ? f.region : Regions.DefaultId;   // locked / coming-soon map: the base map
        var start = f.start; var economy = f.economy;
        if (f.mode == GameModes.Mode.Challenge)
        {
            var c = GameModes.FindChallenge(f.challenge) ?? GameModes.Challenges[0];
            start = c.start; economy = c.economy;
        }
        // Starting a farm in another Career slot: keep the running farm's progress in its own slot first.
        if (f.slot > 0 && SaveSlots.ActiveSlot > 0 && SaveSlots.ActiveSlot != f.slot && SaveSlots.HasSlot(SaveSlots.ActiveSlot)) SaveSlots.Save(SaveSlots.ActiveSlot);
        if (GameHUD.Instance != null) GameHUD.Instance.StartNewGame();
        GameModes.Begin(f.mode, f.challenge, f.freeMoney);   // before the map: missions and story rebuild for the mode
        var name = GameModes.FarmNamePair(f.nameIndex);
        GameModes.SetFarmName(name[0], name[1]);
        Regions.Select(region);   // raises RegionChanged: crops, story, events, quests, market and look switch to this map
        Career.Apply(start, economy);
        GameModes.AfterCareer(f.freeMoney);
        if (f.slot >= 1 && f.slot <= SaveSlots.Count) SaveSlots.Save(f.slot);   // the farm takes its Career slot (autosaves go there)
        Close();
        LoadingScreen.Show();
    }

    private static readonly string[] Credits =
    {
        "<b>MAZRAA</b>  -  Almadarek Games",
        "Game design, programming and art direction: Almadarek Games",
        "Original greenhouse prototype: Omar Latif",
        "Music and sounds: made for Mazraa with computer tools and AI help",
        "Made with AI help: code, art, music. Character voices are computer generated (VoxCPM2, Chatterbox, NAMAA, Wittify Fasee7)",
        "Vehicles, crops and characters: Kenney (kenney.nl) - CC0",
        "Farm animals: Quaternius - CC0",
        "Chicken: CDmir (opengameart.org) - CC0",
        "Arabic font: Tajawal by Boutros Fonts - SIL Open Font License",
        "Crop growth stages, well and first-person controller: Unity Asset Store packages",
        "Madarik names, logos and signs in the game are placeholder brands of the developer: the places are free for sponsors",
        "Made with Unity",
        "Thank you for playing!",
    };

    private List<MenuRow> CreditRows()
    {
        var rows = new List<MenuRow>();
        foreach (var c in Credits) { string line = c; rows.Add(MenuRow.Button(() => UiText.T(line), () => { })); }
        rows.Add(MenuRow.Button(() => UiText.T("Back"), Back));
        return rows;
    }

    private List<MenuRow> AchievementRows()
    {
        var rows = new List<MenuRow>();
        foreach (var a in AchievementManager.All) { var def = a; rows.Add(MenuRow.Button(() => AchievementManager.Line(def), () => { })); }
        rows.Add(MenuRow.Button(() => UiText.T("Back"), Back));
        return rows;
    }

    private List<MenuRow> SlotRows(bool saving)
    {
        var rows = new List<MenuRow>();
        for (int i = 1; i <= SaveSlots.Count; i++)
        {
            int slot = i;
            if (saving)
                rows.Add(MenuRow.Button(() => SlotLine("Save to slot", slot), () => SaveSlot(slot)));
            else
                rows.Add(new MenuRow { label = () => SlotLine("Load slot", slot), confirm = () => LoadSlot(slot), enabled = () => SaveSlots.HasSlot(slot) });
        }
        rows.Add(MenuRow.Button(() => UiText.T("Back"), Back));
        return rows;
    }

    private static string Pct(float v) => Mathf.RoundToInt(v * 100f) + "%";
    private static string Mult(float v) => "×" + v.ToString("0.0");
    private static string OnOff(bool v) => UiText.T(v ? "On" : "Off");

    private static float Step(float v, float d, float min, float max) => Mathf.Clamp(Mathf.Round((v + d) * 10f) / 10f, min, max);

    private List<MenuRow> ControlRows()
    {
        var rows = new List<MenuRow>();
        for (int i = 0; i < GameInput.Count; i++)
        {
            var a = (GameAction)i;
            rows.Add(new MenuRow
            {
                label = () => UiText.T(GameInput.Label(a)),
                value = () => waitingForKey && rebinding == a ? UiText.T("Press a key...") : GameInput.KeyName(a) + PadSuffix(a),
                confirm = () => Rebind(a),
            });
        }
        rows.Add(MenuRow.Button(() => UiText.T("Reset to defaults"), () => { GameInput.ResetBindings(); list.Refresh(); }));
        rows.Add(MenuRow.Button(() => UiText.T("Back"), Back));
        return rows;
    }

    private static string PadSuffix(GameAction a)
    {
        string pad = GameInput.GamepadPath(a);
        if (string.IsNullOrEmpty(pad)) return "";
        string label = Glyphs.PadFor(a, GameInput.IsPlayStation);
        return string.IsNullOrEmpty(label) ? "" : "  /  " + label;
    }

    private string ControlsFooter() => waitingForKey ? UiText.T("Press the new key ([Esc] cancels)") : UiText.T("[Enter] Change key   [Esc] Back");

    private GameAction rebinding;

    private void Rebind(GameAction a)
    {
        if (waitingForKey) return;
        waitingForKey = true;
        rebinding = a;
        list.Refresh();
        GameInput.StartRebind(a, ok =>
        {
            waitingForKey = false;
            rebindEndFrame = Time.frameCount;
            if (list != null) list.Refresh();
        });
    }

    // ------------------------------------------------------------------ actions

    private void SaveSlot(int slot)
    {
        if (NetSession.HostOnly()) return;   // a friend's farm is saved by the friend
        bool ok = SaveSlots.Save(slot);
        if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(ok ? Loc.Display(UiText.Raw("Saved to slot") + " " + slot) : UiText.T("Could not save"));
        list.Refresh();
    }

    internal void LoadSlot(int slot)
    {
        if (!SaveSlots.HasSlot(slot)) return;
        Close();
        SaveSlots.Load(slot);
    }

    private void StartControls()
    {
        Close();
        if (ControlsTutorial.Instance != null) ControlsTutorial.Instance.Begin();
    }

    private void StartTutorial()
    {
        Close();
        if (TutorialOverlay.Instance != null) TutorialOverlay.Instance.Begin();
    }

    private static void Quit()
    {
        SaveData.Flush(true);
        Application.Quit();
    }
}
