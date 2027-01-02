using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The menu: front end (title screen, main menu, Career save slots and new-farm wizard, Multiplayer - GameMenuFrontEnd.cs),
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
                          MpHost, MpCode, MpBrowse, MpPlayers, MpPlayer, FarmActions }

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
    private MenuFrame frame;   // every page but the title and the main menu stands in the same frame as the farm pages
    private DetailCard side;   // beside the list: the farm, the slot, the map under the cursor
    private RectTransform column;   // the words of the main menu over the live farm
    /// <summary>The words of the main menu stand on the right (MainMenuScene sets it when its shade is there).</summary>
    public static bool ColumnOnRight;
    public const float ColumnW = 640f;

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
        column = MenuKit.Rect("Main Menu Column", canvas.transform);
        frame = new MenuFrame(canvas.transform, "Pause Menu") { onKey = KeyClicked }; frame.SetActive(false);
        side = new DetailCard(frame.content); side.Hide();
        list = new MenuList(canvas.transform, 860) { onRefresh = LayoutFrame };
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
        openedFrame = Time.frameCount;
        history.Clear();
        ShowPage(PageId.Root);
    }

    /// <summary>The main menu is a column of words over the moving farm; every other page is the full-screen frame, in the
    /// game with the page icons, before the game without them and with the map behind it.</summary>
    private void ApplyLayout()
    {
        bool main = mode == Mode.Main, scene = main && (page == PageId.Title || page == PageId.Root);
        var home = scene ? column : frame.content;
        if (list.Panel.parent != home) { list.Panel.SetParent(home, false); shownStyle = -1; }
        frame.plain = main; frame.Behind(main ? Regions.Picture(BehindRegion()) : null);
        frame.SetActive(!scene);
        if (backdrop != null) { var sc = UiTheme.Scrim; sc.a = scene ? 0.02f : 0f; backdrop.color = sc; }
    }
    private int shownStyle = -1;

    private string BehindRegion()
    {
        SaveSlots.Summary s; int slot = page == PageId.Career ? list.Selected + 1 : actionSlot;
        if (Front == FrontScreen.NewFarm) return page == PageId.Map && list.Selected < Regions.Listed.Length ? Regions.Listed[list.Selected].id : pending.region;
        return Front == FrontScreen.Career && SaveSlots.Info(slot, out s) ? s.region : Regions.CurrentId;
    }

    private bool layingOut;
    /// <summary>Name, sub pages and buttons of the page in the frame, the list on the reading side, the card beside it.</summary>
    private void LayoutFrame()
    {
        if (mode == Mode.Closed || frame == null || layingOut) return;
        layingOut = true;
        ApplyLayout();
        if (mode == Mode.Main && (page == PageId.Title || page == PageId.Root)) { LayoutColumn(); layingOut = false; return; }
        subNames.Clear(); subClicks.Clear(); int lit = -1; var tab = MenuFrame.Tab.Settings; string name = list.TitlePlain;
        if (page == PageId.SettingsPage) { foreach (SettingsTab t in Enum.GetValues(typeof(SettingsTab))) { var st = t; subNames.Add(UiText.T(SettingsTabNames[(int)st])); subClicks.Add(() => { settingsTab = st; ShowSettingsPage(0); }); } lit = (int)settingsTab; name = UiText.T("Settings"); }
        else if (mode == Mode.Pause && (page == PageId.Root || page == PageId.FarmActions))
        {
            Sub("Menu", () => { history.Clear(); ShowPage(PageId.Root); }); Sub("On the farm", () => { history.Clear(); ShowPage(PageId.FarmActions); }); Sub("Settings", () => OpenTab(SettingsTab.Game)); Sub("Help", () => { Close(); if (FarmInfoScreen.Instance != null) FarmInfoScreen.Instance.Show(FarmInfoScreen.Page.Help); });
            lit = page == PageId.Root ? 0 : 1; name = UiText.T("Menu");
        }
        else if (mode == Mode.Pause && (page == PageId.Achievements || page == PageId.Campaign)) { tab = MenuFrame.Tab.Book; FarmInfoScreen.BookSubs(subNames, subClicks); lit = page == PageId.Achievements ? 3 : 4; name = UiText.T("Farm book"); }
        else if (Front == FrontScreen.NewFarm) lit = WizardSteps();
        frame.Layout(tab, name, list.FooterText, subNames, lit, subClicks, mode == Mode.Pause);
        var d = CardPage ? null : Beside(); float w = frame.Width, h = frame.Height; bool beside = d != null && w >= 1150f;
        var style = CardPage ? MenuStyle.Cards : mode == Mode.Pause && page == PageId.Root ? MenuStyle.Entries : MenuStyle.Rows;
        int cols = 1; if (style == MenuStyle.Cards) { foreach (var r in list.Rows) if (!r.back) cols++; int n = cols - 1; cols = Mathf.Clamp(n, 1, page != PageId.Root && (TouchInput.Available || w < 1150f) ? 3 : 4); if (h > w) cols = Mathf.Min(cols, n > 4 ? 2 : 1); }   // an upright phone: cards under each other
        float lw = style == MenuStyle.Cards ? h > w ? w : Mathf.Min(w, cols * 560f + (cols - 1) * UiTheme.S5) : beside ? Mathf.Round(w * (page == PageId.Root ? 0.38f : 0.52f)) : Mathf.Min(w, 1240f);
        if (beside) side.Show(d, lw + UiTheme.S8, w - lw - UiTheme.S8, h, w, 0f, Loc.IsArabic); else side.Hide();
        if (list.SetFrame(true, lw, h, style, cols)) list.Refresh();   // cards or lines, for this screen
        layingOut = false;
    }
    private void Sub(string key, Action click) { subNames.Add(UiText.T(key)); subClicks.Add(click); }
    private readonly List<string> subNames = new List<string>();
    private readonly List<Action> subClicks = new List<Action>();

    private void LayoutColumn()
    {
        bool right = ColumnOnRight || Loc.IsArabic; float h = 0f; foreach (var r in list.Rows) h += MenuList.EntryH(r.label().Contains("\n")) + 4f;
        float x = right ? 1f : 0f; h = Mathf.Min(h, MenuFrame.ScreenUnits().y - 40f);
        MenuFrame.Box(column, new Vector2(x, 0.5f), new Vector2(x, 0.5f), new Vector2(x, 0.5f), new Vector2(right ? -UiTheme.PageSide : UiTheme.PageSide, -60f), new Vector2(ColumnW, h));
        TouchUi.MenuPanel(column);
        if (list.SetFrame(true, column.sizeDelta.x, h, MenuStyle.Entries)) list.Refresh();
    }

    /// <summary>Pages where every choice is a picture card.</summary>
    private bool CardPage => page == PageId.Map || page == PageId.GameModePick || page == PageId.Start || page == PageId.ChallengePick || page == PageId.FarmActions
        || (TouchInput.Available && mode == Mode.Pause && page == PageId.Root);   // on a phone the words do not fit under each other

    // the bar at the bottom, clicked
    private void KeyClicked(string key)
    {
        if (waitingForKey) return;
        if (key == "Enter") list.Choose(list.Selected);
        else if (key == "Esc") { if (mode == Mode.Pause && history.Count == 0) Close(); else Back(); }
        else if (key == "F") SideKey();
        else if ((key == "A" || key == "D-pad") && list.Selected < list.Rows.Count && list.Rows[list.Selected].adjust != null) { list.Rows[list.Selected].adjust(1); list.Refresh(); }
    }

    /// <summary>"[Enter] Choose   [Esc] Back" from its pieces, in the order they stand on the screen.</summary>
    public static string KeyLine(params string[] keys)
    {
        var t = new List<string>(); foreach (var k in keys) if (!string.IsNullOrEmpty(k)) t.Add(UiText.T(k));
        if (Loc.IsArabic) t.Reverse();
        return string.Join("   ", t.ToArray());
    }

    // ------------------------------------------------------------------ the card beside the list

    /// <summary>What stands beside the list on this page (null = nothing).</summary>
    private TableDetail Beside()
    {
        int sel = list.Selected;
        switch (page)
        {
            case PageId.Root: return FarmNow();
            case PageId.Career: case PageId.Save: case PageId.Load: return SlotDetail(Mathf.Clamp(sel + 1, 1, SaveSlots.Count));
            case PageId.SlotActions: case PageId.ConfirmDelete: return SlotDetail(actionSlot);
            case PageId.Economy: case PageId.FreeMoney: case PageId.FarmName: case PageId.Farmer: return NewFarmDetail();
            case PageId.Achievements: { var all = AchievementManager.All; return sel < all.Length ? new TableDetail { icon = "trophy", title = UiText.T(all[sel].title), words = UiText.T(all[sel].desc) } : null; }
            case PageId.Campaign: { var cm = CampaignManager.Instance; return cm == null || sel >= cm.Chapters.Length ? null : new TableDetail { photo = Regions.Picture(Regions.CurrentId), eyebrow = Loc.Display(UiText.Raw("Chapter") + " " + (sel + 1)), title = Loc.Display(CampaignManager.Title(cm.Chapters[sel])), words = KeyPrompt.Plain("") }; }
        }
        if (Front == FrontScreen.Multiplayer && MainMenuScene.Instance != null && MainMenuScene.Instance.InfoText != "") return new TableDetail { icon = "friends", words = MainMenuScene.Instance.InfoText };
        return null;
    }

    /// <summary>The farm being played: its map, name, day, money, time and what comes next.</summary>
    private static TableDetail FarmNow()
    {
        var clock = WorldClock.Instance; var eco = EconomyManager.Instance; var mm = MissionManager.Instance; var cm = CampaignManager.Instance;
        var d = new TableDetail { photo = Regions.Picture(Regions.CurrentId), eyebrow = Loc.Display(UiText.Raw(GameModes.ModeName(GameModes.Current)) + "  ·  " + Regions.Name(Regions.Find(Regions.CurrentId))), title = GameModes.CurrentFarmName };
        if (clock != null) d.Add("calendar", Loc.Display(UiText.Raw("Day") + " " + clock.Day + "  ·  " + clock.SeasonName() + "  ·  " + clock.WeatherName()));
        if (eco != null) d.Add("coins", Loc.Display(eco.Money.ToString("N0") + " " + Loc.Raw("SAR")), UiTheme.Accent);
        d.Add("clock", Loc.Display(UiText.Raw("Play time") + "  " + GameModes.PlayTimeRaw(GameModes.PlaySeconds)));
        if (SaveSlots.ActiveSlot > 0) { SaveSlots.Summary s; if (SaveSlots.Info(SaveSlots.ActiveSlot, out s) && s.saved != "") d.Add("save", Loc.Display(UiText.Raw("Last saved") + "  " + s.saved)); }
        var ch = GameModes.CurrentChallenge;
        if (ch != null) d.Add("flag", Loc.T(ch.name));
        else if (mm != null && mm.Current != null) d.Add("flag", Loc.Display(MissionManager.Title(mm.Current)));
        if (cm != null && cm.Chapters.Length > 0) d.Bar("journal", cm.ChapterProgress(cm.CurrentChapter), UiTheme.Accent);
        return d;
    }

    /// <summary>A save slot: picture of its map, name and numbers; an empty one says what it is for.</summary>
    public static TableDetail SlotDetail(int slot)
    {
        SaveSlots.Summary s;
        if (!SaveSlots.Info(slot, out s)) return new TableDetail { icon = "plus", eyebrow = Loc.Display(UiText.Raw("Farm") + " " + slot), title = UiText.T("Empty slot"), words = UiText.T("Start a new farm here") };
        var map = s.Map;
        var d = new TableDetail { photo = Regions.Picture(s.region), eyebrow = Loc.Display(UiText.Raw(GameModes.ModeName(s.mode)) + "  ·  " + Regions.Name(map)), title = s.FarmName };
        d.Add("calendar", Loc.Display(UiText.Raw("Day") + " " + s.day)); d.Add("coins", Loc.Display(s.money.ToString("N0") + " " + Currency(map, Loc.IsArabic)), UiTheme.Accent);
        d.Add("clock", Loc.Display(UiText.Raw("Play time") + "  " + GameModes.PlayTimeRaw(s.playSeconds))); if (!string.IsNullOrEmpty(s.saved)) d.Add("save", Loc.Display(UiText.Raw("Last saved") + "  " + s.saved));
        return d;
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
        if (mode == Mode.Pause && TurnTab()) return;
        if (MenuNav.Extra()) { SideKey(); return; }
        MpWatch();
        if (mode == Mode.Closed) return;
        if (SettingsTabInput() || IpPageInput()) return;
        list.HandleInput();
    }

    // Q / E, LB / RB: the pages of the menu one after the other, before the first and after the last the farm pages
    private int PauseIndex() => page == PageId.Achievements ? 0 : page == PageId.Campaign ? 1 : page == PageId.Root ? 2 : page == PageId.FarmActions ? 3 : page == PageId.SettingsPage ? 4 + (int)settingsTab : -1;
    private static bool HasStoryPage => CampaignManager.Instance != null && CampaignManager.Instance.Chapters.Length > 0;
    private bool TurnTab()
    {
        int at = PauseIndex(); if (at < 0) return false;
        int d = MenuFrame.TurnPressed(); if (d == 0 && page == PageId.SettingsPage) d = PageInput();
        if (d == 0) return false;
        TurnPause(at + d, d);
        return true;
    }
    private void TurnPause(int to, int dir)
    {
        if (to == 1 && !HasStoryPage) to += dir;
        var info = FarmInfoScreen.Instance; int last = 3 + SettingsTabNames.Length; if (page != PageId.SettingsPage || to < 4 || to > last) history.Clear();
        if (to < 0) { Close(); if (info != null) info.Show(FarmInfoScreen.Page.Learn); }
        else if (to > last) { Close(); if (info != null) info.Show(FarmInfoScreen.Page.Help); }
        else if (to >= 4) { settingsTab = (SettingsTab)(to - 4); ShowPage(PageId.SettingsPage); }
        else ShowPage(to == 0 ? PageId.Achievements : to == 1 ? PageId.Campaign : to == 2 ? PageId.Root : PageId.FarmActions);
        UiSounds.Play("ui_move");
    }
    private void OpenPause(int at, int dir) { if (mode != Mode.Pause) { if (mode != Mode.Closed) Close(); Open(Mode.Pause); } openedFrame = Time.frameCount; TurnPause(at, dir); }
    /// <summary>The menu's first page, its achievements, the end of the book and the last settings page, from the farm pages.</summary>
    public void OpenPauseRoot() => OpenPause(2, 1);
    public void OpenFarmActions() => OpenPause(3, 1);
    public void OpenAchievements() => OpenPause(0, 1);
    public void OpenStory() => OpenPause(1, -1);
    public void OpenBookEnd() => OpenPause(1, -1);
    public void OpenSettingsEnd() => OpenPause(3 + SettingsTabNames.Length, -1);

    // F / Y on a used save slot: delete it (asks first)
    private bool CanDelete => mode == Mode.Main && page == PageId.Career && SaveSlots.HasSlot(list.Selected + 1);
    private void SideKey() { if (!CanDelete) return; actionSlot = list.Selected + 1; Go(PageId.ConfirmDelete); }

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
        list.MostRows = p == PageId.Credits || p == PageId.Achievements ? 6 : MenuList.MaxVisible;   // two lines a row: fewer at once
        int sel = fresh ? 0 : returnSel;
        ApplyLayout();
        list.Panel.gameObject.SetActive(p != PageId.Title);   // the title screen is only the logo and "press any key"
        if (ShowFrontEndPage(p, sel, fresh)) return;
        switch (p)
        {
            case PageId.Root: list.Show(() => MenuKit.Title(Loc.T(mode == Mode.Main ? "Mazraa" : "Paused")), RootRows(), Footer, sel); break;
            case PageId.Save: list.Show(() => MenuKit.Title(UiText.T("Save game")), SlotRows(true), Footer); break;
            case PageId.Load: list.Show(() => MenuKit.Title(UiText.T("Load game")), SlotRows(false), Footer); break;
            case PageId.Settings: ShowSettingsHub(fresh ? 0 : (int)settingsTab); break;
            case PageId.FarmActions: list.Show(() => MenuKit.Title(UiText.T("On the farm")), FarmRows(), Footer, sel); break;
            case PageId.SettingsPage: ShowSettingsPage(sel); break;
            case PageId.Controls: list.Show(() => MenuKit.Title(UiText.T("Controls")), ControlRows(), ControlsFooter, sel); break;
            case PageId.Campaign: list.Show(() => MenuKit.Title(UiText.T("Campaign")), CampaignRows(), () => KeyLine("[Enter] Replay chapter story", "[Esc] Back"), sel); break;
            case PageId.Map: list.Show(() => MenuKit.Title(UiText.T("Choose your map")), MapRows(), Footer, sel); break;
            case PageId.Start: list.Show(() => MenuKit.Title(UiText.T("How do you want to start?")), StartRows(), Footer, sel); break;
            case PageId.Economy: list.Show(() => MenuKit.Title(UiText.T("Economy difficulty")), EconomyRows(), Footer, fresh ? 1 : sel); break;
            case PageId.Credits: list.Show(() => MenuKit.Title(UiText.T("Credits")), CreditRows(), () => UiText.T("[Esc] Back"), sel); break;
            case PageId.Achievements: list.Show(() => MenuKit.Title(Loc.Display(UiText.Raw("Achievements") + "  " + AchievementManager.UnlockedCount + "/" + AchievementManager.All.Length)), AchievementRows(), () => UiText.T("[Esc] Back"), sel); break;
            case PageId.ConfirmNew:
                list.Show(() => MenuKit.Title(UiText.T("Start a new game?")), new List<MenuRow>
                {
                    MenuRow.Button(() => UiText.T("No, go back"), Back),
                    MenuRow.Button(() => UiText.T("Yes, clear the current save (slots are kept)"), () => { pending = new NewFarm(); Go(PageId.Map); }),
                }, Footer);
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

    // the town on the first line, its distance and fee on the second, so neither wraps
    private static string TownRow()
    {
        string line = WorldMap.Instance.TownLine(); int cut = line.IndexOf(" - ", System.StringComparison.Ordinal);
        string name = cut < 0 ? line : line.Substring(0, cut), rest = cut < 0 ? "" : line.Substring(cut + 3);
        return Loc.Display(Loc.Raw("Go to nearest town") + ": " + name) + "\n" + Loc.Display(rest);
    }

    private List<MenuRow> RootRows()
    {
        if (mode == Mode.Main) return MainRows();   // front end: Continue, Career, Multiplayer, Achievements, Settings, Credits, Quit
        var rows = new List<MenuRow>();   // pause menu: the game itself. What you do on the farm is the next page, the farm's pages are the icons on top
        rows.Add(MenuRow.Button(() => UiText.T("Resume"), Close).WithIcon("play"));
        rows.Add(MenuRow.Button(() => UiText.T("Save game"), () => Go(PageId.Save)).WithIcon("save"));
        rows.Add(MenuRow.Button(() => UiText.T("Load game"), () => Go(PageId.Load)).WithIcon("load"));
        var town = WorldMap.Instance != null ? WorldMap.Instance.TownLine() : "";
        if (town != "") rows.Add(MenuRow.Button(() => TownRow(), () => { Close(); WorldMap.Instance.GoToTown(); }).WithIcon("poi_town"));
        rows.Add(MenuRow.Button(() => UiText.T("Settings"), () => Go(PageId.Settings)).WithIcon("settings"));
        if (MultiplayerAvailable) rows.Add(MenuRow.Button(() => UiText.T("Multiplayer"), () => Go(PageId.Multiplayer)).WithIcon("friends"));
        rows.Add(MenuRow.Button(() => UiText.T("New game"), () => { pending = new NewFarm(); Go(PageId.ConfirmNew); }).WithIcon("plus"));
        // Main menu: the front end (main menu column, Career, Multiplayer) over the cinematic farm
        rows.Add(MenuRow.Button(() => UiText.T("Main menu"), () => { mode = Mode.Main; history.Clear(); ShowPage(PageId.Root); }).WithIcon("home_menu"));
        rows.Add(MenuRow.Button(() => UiText.T("Quit"), Quit).WithIcon("quit"));
        return rows;
    }

    // things to do right now, each a picture card (these had only a key on the keyboard: here they are for a controller too)
    private List<MenuRow> FarmRows()
    {
        return new List<MenuRow>
        {
            MenuRow.Button(() => UiText.T("Build"), () => { Close(); if (BuildMode.Instance != null) BuildMode.Instance.Open(); }).WithItem("house"),
            MenuRow.Button(() => UiText.T("Sleep"), () => { Close(); if (SleepSystem.Instance != null) SleepSystem.Instance.TrySleep(); }).WithItem("cushions"),
            MenuRow.Button(() => UiText.T("Neighbours"), () => { Close(); if (HomeMissions.Instance != null) HomeMissions.Instance.OpenList(); }).WithPicture("friends"),
            MenuRow.Button(() => UiText.T("Farmer look"), () => { Close(); if (AppearancePanel.Instance != null) AppearancePanel.Instance.Open(); }).WithPicture("worker"),
            MenuRow.Button(() => UiText.T("Photo mode"), () => { Close(); if (PhotoMode.Instance != null) PhotoMode.Instance.Enter(); }).WithPicture("photo"),
            MenuRow.Button(() => UiText.T("Learn the keys"), StartControls).WithPicture("controls"),
            MenuRow.Button(() => UiText.T("Tour"), StartTutorial).WithPicture("help"),
            MenuRow.Button(() => TouchInput.Active || GameInput.UsingGamepad ? UiText.T("Unstuck") : Loc.Display(UiText.Raw("Unstuck") + " (" + Glyphs.For(GameAction.Unstuck) + ")"), () => { Close(); StuckRescue.Unstuck(); }).WithPicture("compass"),   // here, not on the first page: that one stays short (it has a key, and the game frees you by itself too)
        };
    }

    // ------------------------------------------------------------------ new career: map -> start -> economy

    /// <summary>"Save to slot 1" with what is in it on a second, smaller line.</summary>
    private static string SlotLine(string key, int slot)
        => Loc.Display(UiText.Raw(key) + " " + slot + (SaveSlots.ActiveSlot == slot ? "  *" : "")) + "\n<size=78%>" + Loc.Display(HudText.Short(SaveSlots.Describe(slot), 9)) + "</size>";

    private List<MenuRow> MapRows()
    {
        var rows = new List<MenuRow>();
        foreach (var r in Regions.Listed)
        {
            var region = r;
            rows.Add(new MenuRow
            {
                label = () => Loc.Display(Regions.Name(region)) + Line2(Loc.Display(Regions.Country(region))),
                photo = () => Regions.Picture(region.id),
                value = () => Dlc.AllMapsFree || !region.dlc ? "" : UiText.T(Dlc.Owns(region.id) ? "DLC" : "DLC - not owned"),
                confirm = () => { if (!Regions.IsPlayable(region)) return; pending.region = region.id; pending.nameIndex = GameModes.DefaultFarmName(region.id); Go(NextAfterMap()); },
                enabled = () => Regions.IsPlayable(region),
            });
        }
        rows.Add(MenuRow.BackRow(Back));
        return rows;
    }

    private List<MenuRow> StartRows()
    {
        var rows = new List<MenuRow>();
        rows.Add(new MenuRow   // first, so it is what a new player gets
        {
            label = () => UiText.T("Start small") + Line2(UiText.T("One bed and your hands, then build it all up")),
            item = "sacks",
            confirm = () => { pending.start = Career.Start.NewFarmer; pending.small = true; Go(PageId.Economy); },
        });
        foreach (Career.Start st in Enum.GetValues(typeof(Career.Start)))
        {
            var start = st;
            rows.Add(new MenuRow
            {
                label = () => UiText.T(Career.StartName(start)) + Line2(UiText.T(Career.StartDesc(start))),
                item = start == Career.Start.NewFarmer ? "farm_tractor" : start == Career.Start.FarmManager ? "combine" : "sacks",
                value = () => Loc.Display(Career.StartMoney(start, pending.region).ToString("N0") + " " + Currency(Regions.Find(pending.region), Loc.IsArabic)),   // in the money of the chosen map
                confirm = () => { pending.start = start; pending.small = false; Go(PageId.Economy); },
            });
        }
        rows.Add(MenuRow.BackRow(Back));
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
        rows.Add(MenuRow.BackRow(Back));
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
        if (f.small && f.mode == GameModes.Mode.Campaign && GrowFarm.Instance != null) GrowFarm.Instance.BeginSmall();
        if (f.slot >= 1 && f.slot <= SaveSlots.Count) SaveSlots.Save(f.slot);   // the farm takes its Career slot (autosaves go there)
        Close();
        LoadingScreen.Show();
    }

    private static readonly string[] Credits =
    {
        "<b>MAZRAA</b>  -  Almadarek Games",
        "Game design, programming and art direction: Almadarek Games",
        "Music and sounds: made for Mazraa with AI help",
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
        rows.Add(MenuRow.BackRow(Back));
        return rows;
    }

    private List<MenuRow> AchievementRows()
    {
        var rows = new List<MenuRow>();
        foreach (var a in AchievementManager.All) { var def = a; rows.Add(new MenuRow { label = () => UiText.T(def.title), value = () => AchievementManager.State(def), confirm = () => { } }); }
        rows.Add(MenuRow.BackRow(Back));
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
        rows.Add(MenuRow.BackRow(Back));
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
        rows.Add(MenuRow.BackRow(Back));
        return rows;
    }

    private static string PadSuffix(GameAction a)
    {
        string pad = GameInput.GamepadPath(a);
        if (string.IsNullOrEmpty(pad)) return "";
        string label = Glyphs.PadFor(a, GameInput.IsPlayStation);
        return string.IsNullOrEmpty(label) ? "" : "  /  " + label;
    }

    private string ControlsFooter() => waitingForKey ? UiText.T("Press the new key ([Esc] cancels)") : KeyLine("[Enter] Change key", "[Esc] Back");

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
