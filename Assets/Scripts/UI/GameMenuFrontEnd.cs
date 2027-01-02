using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Choices of a new farm (Career wizard on an empty slot, or the pause menu's New game).</summary>
public class NewFarm
{
    public GameModes.Mode mode = GameModes.Mode.Campaign;
    public string region = Regions.DefaultId;
    public Career.Start start = Career.Start.NewFarmer;
    public Career.Economy economy = Career.Economy.Normal;
    public bool small;                                   // start small (the developing ladder)
    public int freeMoney = GameModes.DefaultFreeMoney;   // index into GameModes.FreeMoney (free play)
    public string challenge = GameModes.Challenges[0].id;
    public int nameIndex;                                // GameModes.FarmNames
    public int slot;                                     // Career slot 1-3 (0 = pause-menu New game, no slot)
}

/// <summary>
/// The front end, laid out like the menus of big farming sims but in Mazraa's own style (MainMenuScene draws the
/// logo, news / tips, slot details and the wizard summary on the right):
///  Title screen ("Press any key / A to start") -> Main menu: Continue (when a farm exists), Career, Multiplayer,
///  Achievements, Settings, Credits, Quit.
///  Career: the 3 save slots as cards (map + flag colour, farm name, mode, day, money, play time, last saved). An empty
///  slot starts the new-farm wizard: Game mode -> Map -> Start (campaign) / Money (free play) / Challenge -> Economy ->
///  Farm name -> Start farming. A used slot offers Load / Delete (with a confirmation).
///  Multiplayer: Host an online game (Unity Relay join code; options: players 2-4, who can join, chat, name) / Join
///  with a code (character picker, no typing) / Browse public games / LAN host / LAN join (digit picker for the IP
///  address) / Players (friend, block, report; host: remove, ban for the session) / Settings. Without the Netcode
///  backend the page says multiplayer is coming in a future update and everything but the settings is greyed out.
/// Everything works with keyboard, mouse and gamepad: Up / Down, Left / Right, Enter / A, Esc / B, LB / RB.
/// </summary>
public partial class GameMenu
{
    public enum FrontScreen { None, Title, Main, Career, NewFarm, Multiplayer, Other }

    /// <summary>Which part of the front end is shown (MainMenuScene lays out the right side from it).</summary>
    public FrontScreen Front
    {
        get
        {
            if (mode != Mode.Main) return FrontScreen.None;
            switch (page)
            {
                case PageId.Title: return FrontScreen.Title;
                case PageId.Root: return FrontScreen.Main;
                case PageId.Career: case PageId.SlotActions: case PageId.ConfirmDelete: return FrontScreen.Career;
                case PageId.GameModePick: case PageId.Map: case PageId.Start: case PageId.FreeMoney: case PageId.ChallengePick:
                case PageId.Economy: case PageId.FarmName: case PageId.Farmer: return pending.slot > 0 ? FrontScreen.NewFarm : FrontScreen.Other;
                case PageId.Multiplayer: case PageId.MpJoin: case PageId.MpSettings: case PageId.MpHost: case PageId.MpCode:
                case PageId.MpBrowse: case PageId.MpPlayers: case PageId.MpPlayer: return FrontScreen.Multiplayer;
                default: return FrontScreen.Other;
            }
        }
    }

    /// <summary>Name of the page shown (tests, debugging).</summary>
    public string PageName => page.ToString();
    /// <summary>Choices of the new farm being set up.</summary>
    public NewFarm Pending => pending;
    /// <summary>Career slot whose actions (Load / Delete) are shown.</summary>
    public int SelectedSlot => actionSlot;

    private int actionSlot;
    private readonly int[] ip = { 127, 0, 0, 1 };

    /// <summary>Open the front end on the title screen (game start).</summary>
    public void OpenTitle()
    {
        Open(Mode.Main);
        history.Clear();
        ShowPage(PageId.Title);
    }

    /// <summary>Title screen: any key, A / Start or a click goes on to the main menu.</summary>
    private static bool TitleInput()
    {
        if (TouchInput.Active && MenuNav.Back()) { MobileLifecycle.ToBackground(); return false; }   // Android back: home screen
        if (TouchInput.Tapped) return true;
        var kb = Keyboard.current;
        var anyKey = kb != null ? kb.anyKey : null;
        var pad = Gamepad.current;
        var mouse = Mouse.current;
        return MenuNav.Confirm()
            || (anyKey != null && anyKey.wasPressedThisFrame)
            || (pad != null && (pad.startButton.wasPressedThisFrame || pad.buttonSouth.wasPressedThisFrame))
            || (mouse != null && mouse.leftButton.wasPressedThisFrame);
    }

    private string Footer() => CanDelete ? KeyLine("[Enter] Choose", "[F] Delete", "[Esc] Back") : KeyLine("[Enter] Choose", mode == Mode.Pause && history.Count == 0 ? "[Esc] Close" : "[Esc] Back");
    private static string Line2(string small) => "\n<size=70%><color=#FFFFFFAA>" + small + "</color></size>";

    /// <summary>Front-end pages. Returns false for the pages GameMenu.ShowPage builds itself.</summary>
    private bool ShowFrontEndPage(PageId p, int sel, bool fresh)
    {
        switch (p)
        {
            case PageId.Title: list.Show(() => "", new List<MenuRow>(), () => ""); return true;
            case PageId.Career: list.Show(() => MenuKit.Title(UiText.T("Career")), CareerRows(), Footer, sel); return true;
            case PageId.SlotActions: list.Show(() => MenuKit.Title(SlotTitle(actionSlot)), SlotActionRows(), Footer, sel); return true;
            case PageId.ConfirmDelete:
                list.Show(() => MenuKit.Title(UiText.T("Delete this farm?")), new List<MenuRow>
                {
                    MenuRow.Button(() => UiText.T("No, keep it"), Back),
                    MenuRow.Button(() => UiText.T("Yes, delete it for good"), DeleteSlot),
                }, Footer);
                return true;
            case PageId.GameModePick: list.Show(() => MenuKit.Title(UiText.T("Game mode")), ModeRows(), Footer, sel); return true;
            case PageId.FreeMoney: list.Show(() => MenuKit.Title(UiText.T("Start money")), FreeMoneyRows(), Footer, fresh ? GameModes.DefaultFreeMoney : sel); return true;
            case PageId.ChallengePick: list.Show(() => MenuKit.Title(UiText.T("Choose a challenge")), ChallengeRows(), Footer, sel); return true;
            case PageId.FarmName: list.Show(() => MenuKit.Title(UiText.T("Name your farm")), FarmNameRows(), ChangeFooter, sel); return true;
            case PageId.Farmer: list.Show(() => MenuKit.Title(UiText.T("Your farmer")), FarmerRows(), ChangeFooter, sel); return true;
            case PageId.Multiplayer: list.Show(() => MenuKit.Title(UiText.T("Multiplayer")), MultiplayerRows(), MultiplayerFooter, sel); return true;
            case PageId.MpJoin: list.Show(() => MenuKit.Title(UiText.T("Join a game")), JoinRows(), ChangeFooter, sel); return true;
            case PageId.MpSettings: list.Show(() => MenuKit.Title(UiText.T("Multiplayer settings")), MpSettingRows(), ChangeFooter, sel); return true;
            case PageId.MpHost: list.Show(() => MenuKit.Title(UiText.T("Host an online game")), HostOptionRows(), ChangeFooter, sel); return true;
            case PageId.MpCode: list.Show(() => MenuKit.Title(UiText.T("Join with a code")), CodeRows(), ChangeFooter, sel); return true;
            case PageId.MpBrowse: list.Show(() => MenuKit.Title(UiText.T("Public games")), BrowseRows(), MultiplayerFooter, sel); return true;
            case PageId.MpPlayers: list.Show(() => MenuKit.Title(UiText.T("Players")), PlayerRows(), MultiplayerFooter, sel); return true;
            case PageId.MpPlayer: list.Show(() => MenuKit.Title(Mp.Name(MpPlayerName(mpPlayer))), PlayerActionRows(), Footer, sel); return true;
        }
        return false;
    }

    // ------------------------------------------------------------------ main menu

    private List<MenuRow> MainRows()
    {
        var rows = new List<MenuRow>();
        // Quick continue (like FS): the farm that is loaded right now, with its name and day.
        if (HasSave()) rows.Add(MenuRow.Button(ContinueLabel, Close).WithIcon("play"));
        rows.Add(MenuRow.Button(() => UiText.T("Career"), () => Go(PageId.Career)).WithIcon("poi_farm"));
        rows.Add(MenuRow.Button(() => UiText.T("Multiplayer"), () => Go(PageId.Multiplayer)).WithIcon("friends"));
        rows.Add(MenuRow.Button(() => UiText.T("Achievements"), () => Go(PageId.Achievements)).WithIcon("trophy"));
        rows.Add(MenuRow.Button(() => UiText.T("Settings"), () => Go(PageId.Settings)).WithIcon("settings"));
        rows.Add(MenuRow.Button(() => UiText.T("Credits"), () => Go(PageId.Credits)).WithIcon("star"));
        rows.Add(MenuRow.Button(() => UiText.T("Quit"), Quit).WithIcon("quit"));
        return rows;
    }

    private static string ContinueLabel()
    {
        int day = WorldClock.Instance != null ? WorldClock.Instance.Day : SaveData.GetInt("mazraa.day", 1);
        return UiText.T("Continue") + "\n<size=70%><color=#F5F2EB>" + Loc.Display(GameModes.CurrentFarmNameRaw + "  -  " + UiText.Raw("Day") + " " + day) + "</color></size>";
    }

    // ------------------------------------------------------------------ Career: save slot cards

    /// <summary>Flag colour of a map (accent bar of its slot card).</summary>
    public static Color FlagColor(string region)
    {
        switch (region)
        {
            case "najd": return new Color(0f, 0.42f, 0.21f);          // green
            case "nile_delta": return new Color(0.81f, 0.07f, 0.15f); // red
            case "jordan_valley": return new Color(0f, 0.48f, 0.24f);
            case "souss": return new Color(0.76f, 0.15f, 0.18f);
            case "mesopotamia": return new Color(0.16f, 0.16f, 0.16f);
            case "batinah": return new Color(0.86f, 0.09f, 0.11f);
            default: return UiTheme.Accent;
        }
    }

    private static string Currency(RegionDef r, bool arabic)
    {
        if (r == null || string.IsNullOrEmpty(r.currency)) return arabic ? "ريال" : "SAR";
        return arabic && !string.IsNullOrEmpty(r.currencyAr) ? r.currencyAr : r.currency;
    }

    /// <summary>Text of a Career slot card: farm name, map, mode / day, money, play time, last saved (or "Empty slot").</summary>
    public static string SlotCard(int slot)
    {
        SaveSlots.Summary s;
        string head = UiText.Raw("Farm") + " " + slot;
        if (!SaveSlots.Info(slot, out s))
            return "<b>" + Loc.Display(head) + "</b>\n<size=78%><color=#FFFFFFAA>" + UiText.T("Empty slot") + "</color></size>";
        var map = s.Map;
        bool ar = Loc.IsArabic;
        string line1 = head + ":  " + s.FarmNameRaw;
        string line2 = Regions.Name(map) + "  ·  " + UiText.Raw("Day") + " " + s.day + "  ·  " + s.money.ToString("N0") + " " + Currency(map, ar);
        return "<b>" + Loc.Display(line1) + "</b>" + (SaveSlots.ActiveSlot == slot ? "   <size=78%><color=#F6B93B>" + UiText.T("Playing") + "</color></size>" : "")
             + "\n<size=78%><color=#FFFFFFAA>" + Loc.Display(line2) + "</color></size>";
    }

    private static string SlotTitle(int slot)
    {
        SaveSlots.Summary s;
        return Loc.Display(UiText.Raw("Farm") + " " + slot + (SaveSlots.Info(slot, out s) ? ":  " + s.FarmNameRaw : ""));
    }

    private List<MenuRow> CareerRows()
    {
        var rows = new List<MenuRow>();
        for (int i = 1; i <= SaveSlots.Count; i++)
        {
            int slot = i;
            rows.Add(new MenuRow
            {
                photo = () => { SaveSlots.Summary s; return SaveSlots.Info(slot, out s) ? Regions.Picture(s.region) : null; },
                label = () => SlotCard(slot),
                confirm = () => ChooseSlot(slot),
                accent = () => { SaveSlots.Summary s; return SaveSlots.Info(slot, out s) ? FlagColor(s.region) : new Color(1f, 1f, 1f, 0.15f); },
                height = 128f,
            });
        }
        rows.Add(MenuRow.BackRow(Back));
        return rows;
    }

    /// <summary>Career: a used slot opens Load / Delete, an empty slot starts the new-farm wizard.</summary>
    public void ChooseSlot(int slot)
    {
        actionSlot = slot;
        if (SaveSlots.HasSlot(slot)) { Go(PageId.SlotActions); return; }
        pending = new NewFarm { slot = slot };
        Go(PageId.GameModePick);
    }

    private List<MenuRow> SlotActionRows()
    {
        return new List<MenuRow>
        {
            MenuRow.Button(() => UiText.T("Load"), () => LoadSlot(actionSlot)),
            MenuRow.Button(() => UiText.T("Delete"), () => Go(PageId.ConfirmDelete)),
            MenuRow.BackRow(Back),
        };
    }

    private void DeleteSlot()
    {
        bool ok = SaveSlots.Delete(actionSlot);
        if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(ok ? Loc.Display(UiText.Raw("Farm deleted") + " (" + actionSlot + ")") : UiText.T("Could not delete"));
        BackTo(PageId.Career);
    }

    // ------------------------------------------------------------------ new-farm wizard

    private static string TwoLines(string title, string desc) => title + Line2(desc);

    private List<MenuRow> ModeRows()
    {
        var rows = new List<MenuRow>();
        foreach (GameModes.Mode m in Enum.GetValues(typeof(GameModes.Mode)))
        {
            var gm = m;
            rows.Add(MenuRow.Button(() => TwoLines(UiText.T(GameModes.ModeName(gm)), UiText.T(GameModes.ModeDesc(gm))), () => { pending.mode = gm; Go(PageId.Map); }).WithItem(gm == GameModes.Mode.Campaign ? "house" : gm == GameModes.Mode.FreePlay ? "farm_tractor" : "combine"));
        }
        rows.Add(MenuRow.BackRow(Back));
        return rows;
    }

    /// <summary>Page after the map: the campaign picks a start, free play its money, a challenge is chosen.</summary>
    private PageId NextAfterMap()
    {
        if (pending.slot <= 0) return PageId.Start;   // pause-menu New game (campaign)
        return pending.mode == GameModes.Mode.FreePlay ? PageId.FreeMoney : pending.mode == GameModes.Mode.Challenge ? PageId.ChallengePick : PageId.Start;
    }

    private static string MoneyLabel(int money) => money < 0 ? UiText.T("Unlimited money") : Loc.Display(money.ToString("N0") + " " + Loc.Raw("SAR"));

    private List<MenuRow> FreeMoneyRows()
    {
        var rows = new List<MenuRow>();
        for (int i = 0; i < GameModes.FreeMoney.Length; i++)
        {
            int index = i;
            rows.Add(MenuRow.Button(() => MoneyLabel(GameModes.FreeMoney[index]), () => { pending.freeMoney = index; Go(PageId.Economy); }));
        }
        rows.Add(MenuRow.BackRow(Back));
        return rows;
    }

    private List<MenuRow> ChallengeRows()
    {
        var rows = new List<MenuRow>();
        foreach (var ch in GameModes.Challenges)
        {
            var c = ch;
            rows.Add(MenuRow.Button(() => TwoLines(UiText.T(c.name), UiText.T(c.desc)), () => { pending.challenge = c.id; Go(PageId.FarmName); }).WithPicture(c.id == "desert_start" ? "trophy" : "coins"));
        }
        rows.Add(MenuRow.BackRow(Back));
        return rows;
    }

    private List<MenuRow> FarmNameRows()
    {
        return new List<MenuRow>
        {
            // Left / Right picks another generated name; Enter keeps it and starts the farm.
            new MenuRow { label = () => UiText.T("Farm name"), value = () => GameModes.FarmNameOf(pending.nameIndex),
                          adjust = d => pending.nameIndex = ((pending.nameIndex + d) % GameModes.FarmNames.Length + GameModes.FarmNames.Length) % GameModes.FarmNames.Length,
                          confirm = StartPending },
            MenuRow.Button(() => UiText.T("Start farming"), StartPending),
            MenuRow.Button(() => TwoLines(UiText.T("Your farmer"), FarmerSummary()), () => Go(PageId.Farmer)),
            MenuRow.BackRow(Back),
        };
    }

    private static string FarmerSummary() => UiText.T(Appearance.Woman ? "Woman" : "Man") + "  -  " + UiText.T(Appearance.ClothesNames[(int)Appearance.Wears]) + "  -  " + UiText.T(PersonLook.SkinToneNames[Appearance.Skin]);

    /// <summary>Wizard page: man or woman, face, skin tone, clothes, head, beard, hair (the C panel changes them later too).</summary>
    private List<MenuRow> FarmerRows()
    {
        Func<string, Func<string>, Action<int>, MenuRow> row = (label, value, turn) => new MenuRow { label = () => UiText.T(label), value = value, adjust = d => turn(d >= 0 ? 1 : -1), confirm = () => turn(1) };
        var rows = new List<MenuRow>
        {
            row("Farmer", () => UiText.T(Appearance.Woman ? "Woman" : "Man"), d => { Appearance.SetWoman(!Appearance.Woman); ShowPage(PageId.Farmer, false, 0); }),
            row("Face", () => (Appearance.Face + 1).ToString(), Appearance.NextFace),
            row("Skin tone", () => UiText.T(PersonLook.SkinToneNames[Appearance.Skin]), Appearance.NextSkin),
            row("Clothes", () => UiText.T(Appearance.ClothesNames[(int)Appearance.Wears]), Appearance.NextClothes),
            row("Colour", () => UiText.T(Appearance.MainName), d => Appearance.NextMain()),
        };
        if (!Appearance.Woman)
        {
            rows.Add(row("Headwear", () => UiText.T(Appearance.HatNames[(int)Appearance.Headwear]), Appearance.NextHat));
            rows.Add(row("Beard", () => UiText.T(Appearance.BeardNames[Appearance.BeardStyle]), Appearance.NextBeard));
            rows.Add(row("Hair colour", () => UiText.T(PersonLook.HairColorNames[Appearance.HairColor]), Appearance.NextHair));
        }
        rows.Add(MenuRow.BackRow(Back));
        return rows;
    }

    private void StartPending() => StartCareer(pending);

    /// <summary>The steps of the new farm as words beside the page name; returns the one we are on.</summary>
    private int WizardSteps()
    {
        bool story = pending.mode == GameModes.Mode.Campaign, free = pending.mode == GameModes.Mode.FreePlay;
        Sub("Game mode", null); Sub("Map", null); Sub(story ? "Start" : free ? "Start money" : "Challenge", null); if (story || free) Sub("Economy", null); Sub("Farm name", null);
        switch (page) { case PageId.GameModePick: return 0; case PageId.Map: return 1; case PageId.Start: case PageId.FreeMoney: case PageId.ChallengePick: return 2; case PageId.Economy: return 3; default: return subNames.Count - 1; }
    }

    /// <summary>What was chosen so far, beside the last steps: the map as picture, the rest as facts.</summary>
    private TableDetail NewFarmDetail()
    {
        var f = pending; var map = Regions.Find(f.region);
        var d = new TableDetail { photo = Regions.Picture(f.region), eyebrow = UiText.T(GameModes.ModeName(f.mode)), title = page == PageId.FarmName || page == PageId.Farmer ? GameModes.FarmNameOf(f.nameIndex) : Loc.Display(Regions.Name(map)) };
        if (page == PageId.FarmName || page == PageId.Farmer) d.Add("map", Loc.Display(Regions.Name(map)));
        if (f.mode == GameModes.Mode.Challenge) { var c = GameModes.FindChallenge(f.challenge) ?? GameModes.Challenges[0]; d.Add("trophy", UiText.T(c.name)); return d; }
        if (f.mode == GameModes.Mode.FreePlay) { if (page != PageId.FreeMoney) d.Add("coins", MoneyLabel(GameModes.FreeMoneyAt(f.freeMoney)), UiTheme.Accent); }
        else { d.Add("worker", UiText.T(Career.StartName(f.start))); d.Add("coins", Loc.Display(Career.StartMoney(f.start, f.region).ToString("N0") + " " + Currency(map, Loc.IsArabic)), UiTheme.Accent); }
        if (page == PageId.FarmName || page == PageId.Farmer) d.Add("sort", Loc.Display(UiText.Raw("Economy") + ": " + UiText.Raw(Career.EconomyName(f.economy))));
        return d;
    }

    /// <summary>Summary of the new farm being set up (right side of the wizard).</summary>
    public string WizardSummary()
    {
        var f = pending;
        var sb = new System.Text.StringBuilder(256);
        sb.Append("<b><color=#F5F2EB>").Append(Loc.T("New farm")).Append("</color></b>  <size=80%>(").Append(Loc.Display(Loc.Raw("Farm") + " " + f.slot)).Append(")</size>\n\n");
        Line(sb, "Game mode", Loc.Raw(GameModes.ModeName(f.mode)));
        if (page != PageId.GameModePick)
        {
            bool choosing = page == PageId.Map && list.Selected < Regions.Listed.Length;
            var map = choosing ? Regions.Listed[list.Selected] : Regions.Find(f.region);
            Line(sb, "Map", Regions.Name(map));
            if (choosing) { sb.Append("\n<size=90%>").Append(Loc.Display(Regions.Desc(map))).Append("</size>"); return sb.ToString(); }
            if (f.mode == GameModes.Mode.Challenge)
            {
                var c = page == PageId.ChallengePick && list.Selected < GameModes.Challenges.Length ? GameModes.Challenges[list.Selected] : GameModes.FindChallenge(f.challenge) ?? GameModes.Challenges[0];   // the one under the cursor
                Line(sb, "Challenge", Loc.Raw(c.name));
                sb.Append("<size=85%>").Append(GameModes.GoalText(c)).Append("</size>\n");
            }
            else if (f.mode == GameModes.Mode.FreePlay) Line(sb, "Start money", GameModes.FreeMoneyAt(f.freeMoney) < 0 ? Loc.Raw("Unlimited money") : GameModes.FreeMoneyAt(f.freeMoney).ToString("N0") + " " + Loc.Raw("SAR"));
            else Line(sb, "Start", Loc.Raw(Career.StartName(f.start)));
            if (f.mode != GameModes.Mode.Challenge && (page == PageId.Economy || page == PageId.FarmName)) Line(sb, "Economy", Loc.Raw(Career.EconomyName(f.economy)));
            if (page == PageId.FarmName) Line(sb, "Farm name", GameModes.FarmNameRawOf(f.nameIndex));
        }
        return sb.ToString();
    }

    private static void Line(System.Text.StringBuilder sb, string label, string value) => sb.Append(Loc.Display(Loc.Raw(label) + ": " + value)).Append('\n');

    // ------------------------------------------------------------------ Multiplayer

    /// <summary>True when co-op can be played in this build (the Netcode backend is compiled in).</summary>
    public static bool MultiplayerAvailable => NetSession.Backend.Available && MultiplayerManager.Instance != null;
    /// <summary>True when internet play (Unity Relay / Lobby) is compiled in too.</summary>
    public static bool OnlineAvailable => MultiplayerAvailable && MultiplayerManager.OnlineAvailable;

    private static bool MpIdle => MultiplayerManager.Instance != null && MultiplayerManager.Instance.Busy == MultiplayerManager.OnlineStep.Idle;
    private static bool CanStart => MpIdle && !NetSession.IsOnline && !NetSession.Backend.Connecting;

    private readonly char[] joinCode = { 'A', 'A', 'A', 'A', 'A', 'A' };
    private ulong mpPlayer;
    private int mpSeenVersion = -1;
    private bool mpWasClient;
    private int mpWatchFrame = -10;
    private const string LastCodeKey = "mazraa.mp.lastCode";

    /// <summary>Join code picked on the "Join with a code" page.</summary>
    public string PickedCode => new string(joinCode);

    private List<MenuRow> MultiplayerRows()
    {
        var rows = new List<MenuRow>();
        var mp = MultiplayerManager.Instance;
        if (!MultiplayerAvailable)
            rows.Add(new MenuRow { label = () => TwoLines(UiText.T("Multiplayer is coming in a future update"), UiText.T("Farm together with up to 3 friends - stay tuned!")), enabled = () => false });
        else if (mp.Busy != MultiplayerManager.OnlineStep.Idle)
        {
            rows.Add(new MenuRow { label = () => TwoLines(UiText.T("Please wait..."), Mp.Tr(mp.Status)), enabled = () => false });
            rows.Add(MenuRow.Button(() => UiText.T("Cancel"), () => { mp.CancelOnline(); }));
        }
        else if (NetSession.IsHost && mp.JoinCode.Length > 0)
            rows.Add(new MenuRow { label = () => TwoLines(Loc.Display(UiText.Raw("Join code") + ":  <size=130%><b>" + JoinCodes.Pretty(mp.JoinCode) + "</b></size>"), UiText.T("Friends choose Multiplayer > Join with a code")), enabled = () => false, height = 96f });
        if (MultiplayerAvailable && NetSession.IsHost && mp.JoinCode.Length > 0)
            rows.Add(MenuRow.Button(() => UiText.T("Copy the code"), () => { MultiplayerPanel.CopyText(mp.JoinCode); if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(UiText.T("Code copied - send it to your friends")); }));

        bool online = OnlineAvailable;
        var hostOnline = new MenuRow { label = () => UiText.T("Host an online game"), confirm = () => Go(PageId.MpHost), enabled = () => online && CanStart };
        var joinCodeRow = new MenuRow { label = () => UiText.T("Join with a code"), confirm = OpenCode, enabled = () => MultiplayerAvailable && CanStart };   // Relay codes and codes of the same Wi-Fi
        var browse = new MenuRow { label = () => UiText.T("Browse public games"), confirm = OpenBrowse, enabled = () => online && CanStart };
        if (MultiplayerAvailable && !online)
            foreach (var r in new[] { hostOnline, browse }) r.value = () => UiText.T("Not in this version");
        rows.Add(hostOnline);
        rows.Add(joinCodeRow);
        rows.Add(browse);
        rows.Add(new MenuRow { label = () => UiText.T("Host on local network (LAN)"), confirm = HostGame, enabled = () => MultiplayerAvailable && CanStart });
        rows.Add(new MenuRow { label = () => UiText.T("Join on local network (LAN)"), confirm = OpenJoin, enabled = () => MultiplayerAvailable && CanStart });
        if (MultiplayerAvailable && (NetSession.IsOnline || NetSession.Backend.Connecting))
        {
            if (NetSession.IsOnline)
            {
                rows.Add(MenuRow.Button(() => UiText.T("Players"), () => Go(PageId.MpPlayers)));
                rows.Add(MenuRow.Setting(() => UiText.T("Your role"), () => UiText.T(CoopRoles.Label(CoopRoles.Mine)), d => CoopRoles.Set((CoopRole)((((int)CoopRoles.Mine + d) % CoopRoles.Count + CoopRoles.Count) % CoopRoles.Count))));
                rows.Add(MenuRow.Button(() => UiText.T("Come to me"), () => { Close(); if (CoopPing.Instance != null) CoopPing.Instance.Call(CoopPing.Kind.Come); }));
                rows.Add(MenuRow.Button(() => UiText.T("I need help"), () => { Close(); if (CoopPing.Instance != null) CoopPing.Instance.Call(CoopPing.Kind.Help); }));
            }
            rows.Add(MenuRow.Button(() => UiText.T(NetSession.IsHost ? "Stop hosting" : NetSession.IsClient ? "Leave the farm" : "Cancel"), () => { MultiplayerManager.Instance.Leave(); list.Refresh(); }));
            if (NetSession.IsOnline) rows.Add(MenuRow.Button(() => UiText.T("Continue farming"), Close));
        }
        rows.Add(MenuRow.Button(() => UiText.T("Multiplayer settings"), () => Go(PageId.MpSettings)));
        rows.Add(MenuRow.BackRow(Back));
        return rows;
    }

    private static string MultiplayerFooter()
    {
        return KeyLine("[Enter] Choose", "[Esc] Back");
    }

    /// <summary>Multiplayer pages: rebuild when the co-op state changes (connected, code ready, error...); close the
    /// menu once we have joined a farm.</summary>
    private void MpWatch()
    {
        if (Front != FrontScreen.Multiplayer) return;
        var mp = MultiplayerManager.Instance;
        if (mp == null) return;
        if (Time.frameCount - mpWatchFrame > 1) mpWasClient = NetSession.IsClient;   // menu just opened: no transition yet
        mpWatchFrame = Time.frameCount;
        bool client = NetSession.IsClient;
        if (client && !mpWasClient) { mpWasClient = true; Close(); return; }       // joined a farm: play
        mpWasClient = client;
        if (mp.StateVersion != mpSeenVersion) { mpSeenVersion = mp.StateVersion; ShowPage(page, false, page == PageId.MpBrowse ? 0 : list.Selected); }   // new games list: first farm selected
    }

    // ---- online host options

    private List<MenuRow> HostOptionRows()
    {
        return new List<MenuRow>
        {
            MenuRow.Setting(() => UiText.T("Players"), () => UiText.T("Up to {0}", MultiplayerManager.MaxPlayers),
                            d => MultiplayerManager.MaxPlayers = 2 + (((MultiplayerManager.MaxPlayers - 2 + d) % 3) + 3) % 3),
            MenuRow.Setting(() => UiText.T("Who can join"), () => UiText.T(MultiplayerManager.VisibilityLabel(MultiplayerManager.Visibility)), StepVisibility),
            MenuRow.Setting(() => UiText.T("Chat"), () => UiText.T(ChatSafety.ChatModeLabel(ChatSafety.Chat)), StepChat),
            MenuRow.Setting(() => UiText.T("Your name"), () => Mp.Name(PlayerNames.Current), StepName),
            MenuRow.Button(() => UiText.T("Start hosting"), HostOnlineGame),
            MenuRow.BackRow(Back),
        };
    }

    private static void StepVisibility(int d) => MultiplayerManager.Visibility = (OnlineVisibility)((((int)MultiplayerManager.Visibility + d) % 3 + 3) % 3);
    private static void StepChat(int d) => ChatSafety.Chat = (ChatSafety.ChatMode)((((int)ChatSafety.Chat + d) % 3 + 3) % 3);
    private static void StepName(int d)
    {
        PlayerNames.Index = PlayerNames.Index + d;
        if (MultiplayerManager.Instance != null) MultiplayerManager.Instance.UseGeneratedName();
    }

    private void HostOnlineGame()
    {
        var mp = MultiplayerManager.Instance;
        if (mp == null || !OnlineAvailable) return;
        mp.UseGeneratedName();
        mp.HostOnline();
        BackTo(PageId.Multiplayer);   // shows "Please wait", then the join code
    }

    // ---- join with a code (character picker)

    private void OpenCode()
    {
        string last = JoinCodes.Normalize(PlayerPrefs.GetString(LastCodeKey, ""));
        for (int i = 0; i < JoinCodes.Length; i++) joinCode[i] = JoinCodes.IsValid(last) ? last[i] : 'A';
        typedAt = 0;
        Go(PageId.MpCode);
        if (Application.isMobilePlatform && MultiplayerPanel.Instance != null) MultiplayerPanel.Instance.OpenCodeKeyboard();
    }

    private List<MenuRow> CodeRows()
    {
        var rows = new List<MenuRow>();
        for (int i = 0; i < JoinCodes.Length; i++)
        {
            int at = i;
            rows.Add(MenuRow.Setting(() => Loc.Display(UiText.Raw("Character") + " " + (at + 1)), () => "<b>" + joinCode[at] + "</b>", d => joinCode[at] = JoinCodes.Step(joinCode[at], d)));
        }
        if (TouchTyping.Supported) rows.Insert(0, MenuRow.Button(() => UiText.T("Type or paste the code"), () => TouchTyping.Ask("", UiText.T("Join code"), 40, TouchScreenKeyboardType.ASCIICapable, s =>
        {
            string code = TouchTyping.Code(s);
            if (code == null) { if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(UiText.T("That is not a join code")); return; }
            for (int i = 0; i < JoinCodes.Length; i++) joinCode[i] = code[i];
            list.Select(JoinCodes.Length + 1);
        })));
        rows.Add(MenuRow.Button(() => Loc.Display(UiText.Raw("Join") + "  <b>" + JoinCodes.Pretty(PickedCode) + "</b>"), JoinCodeGame));
        rows.Add(MenuRow.BackRow(Back));
        return rows;
    }

    /// <summary>The "Join with a code" page is showing (MultiplayerPanel sends typed characters here).</summary>
    public bool CodePageOpen => IsOpen && page == PageId.MpCode;
    private int typedAt;

    /// <summary>A typed letter or digit fills the next place; false for other characters.</summary>
    public bool TypeCode(char c)
    {
        c = char.ToUpperInvariant(c);
        if (JoinCodes.Alphabet.IndexOf(c) < 0) return false;
        joinCode[typedAt % JoinCodes.Length] = c;
        typedAt = (typedAt + 1) % JoinCodes.Length;
        list.Refresh();
        return true;
    }

    /// <summary>A whole code, as sent by a friend ("abc 123").</summary>
    public bool PasteCode(string text)
    {
        text = JoinCodes.Normalize(text);
        if (!JoinCodes.IsValid(text)) return false;
        for (int i = 0; i < JoinCodes.Length; i++) joinCode[i] = text[i];
        typedAt = 0;
        list.Refresh();
        return true;
    }

    private void JoinCodeGame()
    {
        var mp = MultiplayerManager.Instance;
        if (mp == null || !MultiplayerAvailable) return;
        PlayerPrefs.SetString(LastCodeKey, PickedCode); PlayerPrefs.Save();
        mp.UseGeneratedName();
        if (mp.JoinWithCode(PickedCode)) BackTo(PageId.Multiplayer);
        else list.Refresh();
    }

    // ---- public games

    private void OpenBrowse()
    {
        var mp = MultiplayerManager.Instance;
        if (mp == null || !OnlineAvailable) return;
        mp.BrowsePublic();
        Go(PageId.MpBrowse);
    }

    private List<MenuRow> BrowseRows()
    {
        var rows = new List<MenuRow>();
        var mp = MultiplayerManager.Instance;
        if (mp != null && mp.Busy == MultiplayerManager.OnlineStep.Browsing)
            rows.Add(new MenuRow { label = () => UiText.T("Looking for public farms..."), enabled = () => false });
        else if (mp != null)
        {
            foreach (var g in mp.PublicGames)
            {
                var game = g;
                rows.Add(MenuRow.Button(() => TwoLines(Loc.Display(game.farmName), Loc.Display(Regions.Name(Regions.Find(game.map)) + "  -  " + UiText.Raw("Players") + " " + game.players + "/" + game.maxPlayers)), () => JoinPublic(game)));
            }
            if (mp.PublicGames.Count == 0)
                rows.Add(new MenuRow { label = () => UiText.T("No public farms right now - host one, or join a friend with a code"), enabled = () => false });
        }
        rows.Add(new MenuRow { label = () => UiText.T("Refresh"), confirm = () => { if (MultiplayerManager.Instance != null) MultiplayerManager.Instance.BrowsePublic(); }, enabled = () => MpIdle });
        rows.Add(MenuRow.BackRow(Back));
        return rows;
    }

    private void JoinPublic(LobbyInfo game)
    {
        var mp = MultiplayerManager.Instance;
        if (mp == null || game == null) return;
        mp.UseGeneratedName();
        if (mp.JoinWithCode(game.code)) BackTo(PageId.Multiplayer);
    }

    // ---- players (host tools: kick / ban; everyone: friend, block, report)

    private List<MenuRow> PlayerRows()
    {
        var rows = new List<MenuRow>();
        var mp = MultiplayerManager.Instance;
        if (mp != null)
            foreach (var kv in new List<KeyValuePair<ulong, string>>(mp.Players))
            {
                ulong id = kv.Key; string name = kv.Value;
                bool me = id == NetSession.Backend.LocalId;
                string tag = (id == 0UL ? "  (" + Mp.Tr("host") + ")" : "") + (me ? "  (" + Mp.Tr("you") + ")" : "") + (ChatSafety.IsFriend(name) ? "  *" : "");
                rows.Add(new MenuRow { label = () => Mp.Name(name) + tag, confirm = () => { mpPlayer = id; Go(PageId.MpPlayer); }, enabled = () => !me });
            }
        rows.Add(MenuRow.BackRow(Back));
        return rows;
    }

    private string MpPlayerName(ulong id)
    {
        var mp = MultiplayerManager.Instance;
        string n;
        return mp != null && mp.Players.TryGetValue(id, out n) ? n : "";
    }

    private List<MenuRow> PlayerActionRows()
    {
        var mp = MultiplayerManager.Instance;
        string name = MpPlayerName(mpPlayer);
        var rows = new List<MenuRow>();
        rows.Add(MenuRow.Button(() => UiText.T(ChatSafety.IsFriend(name) ? "Unfriend" : "Friend"), () => ChatSafety.SetFriend(name, !ChatSafety.IsFriend(name))));
        rows.Add(MenuRow.Button(() => UiText.T(ChatSafety.IsBlocked(name) ? "Unblock" : "Block"), () =>
        {
            if (ChatSafety.IsBlocked(name)) ChatSafety.SetBlocked(name, false);
            else if (mp != null) { mp.Block(mpPlayer, name); if (NetSession.IsHost) BackTo(PageId.MpPlayers); }
        }));
        rows.Add(MenuRow.Button(() => UiText.T("Report"), () =>
        {
            if (mp == null) return;
            Application.OpenURL(mp.Report(mpPlayer, name, "Reported from the multiplayer menu"));
            BackTo(PageId.MpPlayers);
        }));
        if (NetSession.IsHost)
        {
            ulong who = mpPlayer;
            if (mp != null) rows.Add(MenuRow.Setting(() => TwoLines(UiText.T("Permission"), UiText.T(CoopRules.Describe(mp.LevelOf(who)))), () => UiText.T(CoopRules.Label(mp.LevelOf(who))),
                d => mp.SetLevel(who, (NetPermission)((((int)mp.LevelOf(who) + d) % 3 + 3) % 3))));
            rows.Add(MenuRow.Button(() => UiText.T("Remove from the farm"), () => { if (mp != null) mp.Kick(mpPlayer); BackTo(PageId.MpPlayers); }));
            rows.Add(MenuRow.Button(() => UiText.T("Ban for this session"), () => { if (mp != null) mp.Ban(mpPlayer); BackTo(PageId.MpPlayers); }));
        }
        rows.Add(MenuRow.BackRow(Back));
        return rows;
    }

    // ---- LAN

    private void HostGame()
    {
        var mp = MultiplayerManager.Instance;
        if (mp == null || !MultiplayerAvailable) return;
        if (mp.Host()) Close();   // play on: friends join this farm
        else list.Refresh();
    }

    private void OpenJoin()
    {
        var mp = MultiplayerManager.Instance;
        string last = mp != null ? mp.LastAddress : "";
        string[] parts = (last ?? "").Split('.');
        for (int i = 0; i < 4; i++)
        {
            int v;
            ip[i] = parts.Length == 4 && int.TryParse(parts[i], out v) ? Mathf.Clamp(v, 0, 255) : (i == 0 ? 192 : i == 1 ? 168 : i == 2 ? 1 : 2);
        }
        Go(PageId.MpJoin);
    }

    /// <summary>IP address picked on the Join page.</summary>
    public string JoinAddress => ip[0] + "." + ip[1] + "." + ip[2] + "." + ip[3];

    private void StepIp(int part, int d) => ip[part] = ((ip[part] + d) % 256 + 256) % 256;

    private List<MenuRow> JoinRows()
    {
        var rows = new List<MenuRow>();
        for (int i = 0; i < 4; i++)
        {
            int part = i;
            rows.Add(MenuRow.Setting(() => Loc.Display(UiText.Raw("Host address, part") + " " + (part + 1)), () => ip[part].ToString(), d => StepIp(part, d)));
        }
        if (TouchTyping.Supported) rows.Add(MenuRow.Button(() => UiText.T("Type the address"), () => TouchTyping.Ask("", "192.168.1.20", 15, TouchScreenKeyboardType.NumbersAndPunctuation, s =>
        {
            int[] typed = TouchTyping.Address(s);
            if (typed == null) { if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(UiText.T("That is not an address")); return; }
            for (int i = 0; i < 4; i++) ip[i] = typed[i];
            list.Select(5);
        })));
        rows.Add(MenuRow.Button(() => Loc.Display(UiText.Raw("Connect") + "  " + JoinAddress), JoinGame));
        rows.Add(MenuRow.BackRow(Back));
        return rows;
    }

    /// <summary>LB / RB (Page Up / Down): +-10 on the selected part of the IP address, +-10 characters on the join code.
    /// Returns true when handled.</summary>
    private bool IpPageInput()
    {
        bool ipPage = page == PageId.MpJoin && list.Selected <= 3;
        int ch = list.Selected - (TouchTyping.Supported ? 1 : 0);   // phones: the first row opens the keyboard
        bool codePage = page == PageId.MpCode && ch >= 0 && ch < JoinCodes.Length;
        if (!ipPage && !codePage) return false;
        int d = PageInput() * 10;
        if (d == 0) return false;
        if (ipPage) StepIp(list.Selected, d);
        else joinCode[ch] = JoinCodes.Step(joinCode[ch], d);
        list.Refresh();
        return true;
    }

    private void JoinGame()
    {
        var mp = MultiplayerManager.Instance;
        if (mp == null || !MultiplayerAvailable) return;
        if (mp.Join(JoinAddress)) Close();
        else list.Refresh();
    }

    // ---- settings

    private List<MenuRow> MpSettingRows()
    {
        return new List<MenuRow>
        {
            MenuRow.Setting(() => UiText.T("Chat"), () => UiText.T(ChatSafety.ChatModeLabel(ChatSafety.Chat)), StepChat),
            MenuRow.Setting(() => UiText.T("Who can join"), () => UiText.T(MultiplayerManager.VisibilityLabel(MultiplayerManager.Visibility)), StepVisibility),
            MenuRow.Setting(() => UiText.T("Players"), () => UiText.T("Up to {0}", MultiplayerManager.MaxPlayers),
                            d => MultiplayerManager.MaxPlayers = 2 + (((MultiplayerManager.MaxPlayers - 2 + d) % 3) + 3) % 3),
            MenuRow.Setting(() => UiText.T("Your name"), () => Mp.Name(PlayerNames.Current), StepName),
            MenuRow.Button(() => UiText.T("New random name"), () => { PlayerNames.Randomize(); if (MultiplayerManager.Instance != null) MultiplayerManager.Instance.UseGeneratedName(); }),
            MenuRow.BackRow(Back),
        };
    }
}
