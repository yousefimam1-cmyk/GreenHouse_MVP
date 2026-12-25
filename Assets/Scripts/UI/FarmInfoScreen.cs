using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The farm pages of the menu, in the one MenuFrame: every tab has one to three pages (Fields: fields, calendar, weather;
/// Prices: prices, store, production; Finances: accounts, farm numbers; Menu: help and the pause menu), and a page is ONE
/// table with the chosen row beside it (PageTables, MenuTable). Q / E or LB / RB go through all pages, 1-8 jump to a tab,
/// Up / Down pick a row, Left / Right change its value or action, Enter / A acts, F / Y shows the long text of a page that
/// has one, Esc / B closes. I opens the store, O the farm numbers, M the prices, H the help. Also tracks "money earned"
/// (every increase of the balance), saved as "mazraa.ui.moneyEarned" in the save file, so a New Game resets it.
/// </summary>
[MazraaSystem(55)]
public class FarmInfoScreen : MonoBehaviour
{
    public const string EarnedKey = "mazraa.ui.moneyEarned";
    public enum Page { None, Inventory, Stats, Fields, Prices, Contracts, Production, Finances, Map, Calendar, Weather, Vehicles, Animals, Help }
    public const int PageCount = 13;
    /// <summary>The pages of every tab, in reading order.</summary>
    private static readonly Page[][] TabPages =
    {
        new[] { Page.Map }, new[] { Page.Fields, Page.Calendar, Page.Weather }, new[] { Page.Animals }, new[] { Page.Prices, Page.Inventory, Page.Production },
        new[] { Page.Contracts }, new[] { Page.Finances, Page.Stats }, new[] { Page.Vehicles }, new[] { Page.Help },
    };
    public static Page FirstPage(MenuFrame.Tab t) => TabPages[(int)t][0];
    public static MenuFrame.Tab TabOf(Page p) { for (int i = 0; i < TabPages.Length; i++) if (System.Array.IndexOf(TabPages[i], p) >= 0) return (MenuFrame.Tab)i; return MenuFrame.Tab.Map; }
    /// <summary>The page after (dir 1) or before (-1) this one in reading order; None = past the end (the pause menu).</summary>
    public static Page Neighbour(Page p, int dir)
    {
        int t = (int)TabOf(p), i = System.Array.IndexOf(TabPages[t], p) + dir;
        if (i >= 0 && i < TabPages[t].Length) return TabPages[t][i];
        t += dir;
        if (t < 0 || t >= TabPages.Length) return Page.None;
        return dir > 0 ? TabPages[t][0] : TabPages[t][TabPages[t].Length - 1];
    }
    public static Page LastPage => TabPages[TabPages.Length - 1][0];

    public static FarmInfoScreen Instance { get; private set; }
    public Page Open { get; private set; }
    public int MoneyEarned { get; private set; }

    private Canvas canvas;
    private MenuFrame frame;
    private MenuTable table;
    private RowCards cards;              // the calendar's cells
    private TextMeshProUGUI more;        // the long text of a page, on request
    private bool moreOpen;
    private readonly List<string> subNames = new List<string>();
    private readonly List<System.Action> subClicks = new List<System.Action>();
    private int lastMoney = -1;
    private int openedFrame;
    private float refreshTimer;

    private void Awake()
    {
        Instance = this;
        MoneyEarned = SaveData.GetInt(EarnedKey, 0);
    }

    private void OnEnable()
    {
        GameEvents.MoneyChanged += OnMoney;
        GameEvents.PurchaseUndone += OnUndone;
        GameEvents.NewGameStarted += OnNewGame;
    }

    private void OnDisable()
    {
        GameEvents.MoneyChanged -= OnMoney;
        GameEvents.PurchaseUndone -= OnUndone;
        GameEvents.NewGameStarted -= OnNewGame;
    }

    private void OnDestroy() { if (Instance == this) Instance = null; Loc.OnLanguageChanged -= Refresh; }

    private void Start()
    {
        if (EconomyManager.Instance != null) lastMoney = EconomyManager.Instance.Money;
        canvas = MenuKit.Canvas("Farm Info UI", transform, 62);
        frame = new MenuFrame(canvas.transform, "Farm Menu");
        table = new MenuTable(frame.content) { onRow = CardClicked, onAction = ActionClicked, onTurn = Turned };
        cards = new RowCards(frame.content, "Calendar", 1400f, 64f) { onClick = CardClicked };
        cards.root.anchorMin = cards.root.anchorMax = cards.root.pivot = new Vector2(0f, 1f);
        more = MenuKit.Text(frame.content, UiTheme.Body, UiTheme.Text, "Long text");
        MenuKit.Stretch(more.rectTransform);
        more.lineSpacing = 12f;
        canvas.gameObject.SetActive(false);
        Loc.OnLanguageChanged += Refresh;
    }

    // a refund is not income
    private void OnUndone(string id, int refund) { MoneyEarned = Mathf.Max(0, MoneyEarned - refund); SaveData.SetInt(EarnedKey, MoneyEarned); }

    private void OnMoney(int balance)
    {
        if (lastMoney >= 0 && balance > lastMoney)
        {
            MoneyEarned += balance - lastMoney;
            SaveData.SetInt(EarnedKey, MoneyEarned);
        }
        lastMoney = balance;
    }

    private void OnNewGame()
    {
        MoneyEarned = 0;
        SaveData.SetInt(EarnedKey, 0);
        lastMoney = EconomyManager.Instance != null ? EconomyManager.Instance.Money : -1;
    }

    private void Update()
    {
        if (canvas == null || GameMenu.IsOpen) return;
        if (Open != Page.None)
        {
            if (Time.frameCount == openedFrame) return;
            Page key = GameInput.Pressed(GameAction.Inventory) ? Page.Inventory : GameInput.Pressed(GameAction.Stats) ? Page.Stats : Page.None;
            int digit = MenuNav.Digit(), turn = MenuNav.PageNext() || KeyTab(1) ? 1 : MenuNav.PagePrev() || KeyTab(-1) ? -1 : 0;
            if (digit >= 0 && digit < MenuFrame.TabCount) { MenuFrame.Go((MenuFrame.Tab)digit); return; }
            if (turn != 0) { key = Neighbour(Open, turn); if (key == Page.None) { MenuFrame.Go(MenuFrame.Tab.Settings); return; } }
            if (MenuNav.Back() && moreOpen && Open != Page.Stats) { moreOpen = false; Refresh(); return; }
            if (MenuNav.Back() || (key == Open && turn == 0 && (key == Page.Inventory || key == Page.Stats))) Close();
            else if (key != Page.None && key != Open) Show(key);
            else if (MorePressed() && HasMore) { moreOpen = !moreOpen; UiSounds.Play("ui_move"); Refresh(); }
            else if (Open == Page.Fields) FieldsInput();
            else if (Open >= Page.Prices) EconomyInput();
            else Tick();
            return;
        }
        bool blocked = Time.timeScale == 0f || (UIManager.Instance != null && UIManager.Instance.IsUIOpened) || UIManager.PanelClosedFrame == Time.frameCount;
        if (blocked) return;
        if (GameInput.Pressed(GameAction.Inventory)) Show(Page.Inventory);
        else if (GameInput.Pressed(GameAction.Stats)) Show(Page.Stats);
    }

    /// <summary>Q / E (keyboard) switch tabs like Farming Simulator's menu.</summary>
    private static bool KeyTab(int dir)
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb == null) return false;
        var k = dir > 0 ? kb.eKey : kb.qKey;
        return k != null && k.wasPressedThisFrame;
    }

    private static bool MorePressed()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current; var pad = UnityEngine.InputSystem.Gamepad.current;
        return (kb != null && kb.fKey != null && kb.fKey.wasPressedThisFrame) || (pad != null && pad.buttonNorth.wasPressedThisFrame);
    }
    /// <summary>The open page has a long text ([F] / Y).</summary>
    public bool HasMore => PageTables.More(Open, ShownRow) != null;
    /// <summary>The long text is on the screen (tests).</summary>
    public bool MoreOpen => moreOpen;

    private void Tick()
    {
        refreshTimer -= Time.unscaledDeltaTime;
        if (refreshTimer <= 0f) { refreshTimer = 1f; Refresh(); }
    }

    // FarmCore Fields page (FieldsPage): Up / Down rows, Left / Right settings, Enter = irrigation planner on a field
    private void FieldsInput()
    {
        int h = MenuNav.Horizontal(), v = MenuNav.Vertical();
        if (h != 0 && FieldsPage.Adjust(h)) Refresh();
        if (v != 0) { PickField(ShownRow + v); Refresh(); }
        if (MenuNav.Confirm() && FieldsPage.Confirm()) { if (Open != Page.None) Refresh(); return; }
        Tick();
    }

    // the table shows the fields first, then the tool settings
    private static void PickField(int shown) => FieldsPage.Move(PageTables.FieldRow(Mathf.Clamp(shown, 0, Mathf.Max(0, FieldsPage.RowCount - 1))) - FieldsPage.Row);

    // ---------------- economy pages (EconomyPages): Up / Down rows, Left / Right value, A / Enter acts ----------------
    private readonly int[] econRow = new int[PageCount + 1];
    public int EconAction { get; private set; }
    public int Row => econRow[(int)Open];

    private void EconomyInput()
    {
        int v = MenuNav.Vertical(), h = MenuNav.Horizontal();
        bool parity = MenuPages.Handles(Open);
        if (v != 0) { MoveRow(v); if (parity && Open == Page.Vehicles) { EconAction = 0; Refresh(); } }
        if (h != 0) { int a = EconAction; if (parity ? MenuPages.Adjust(Open, Row, ref a, h) : EconomyPages.Adjust(Open, Row, ref a, h)) { EconAction = a; Refresh(); } }
        if (MenuNav.Confirm()) { if (parity) MenuPages.Confirm(Open, Row, EconAction); else EconomyPages.Confirm(Open, Row, EconAction); Refresh(); }
        Tick();
    }

    /// <summary>Move the selected row of an economy page.</summary>
    public void MoveRow(int dir)
    {
        int n = RowCountOf(Open);
        econRow[(int)Open] = Mathf.Clamp(Row + dir, 0, Mathf.Max(0, n - 1));
        Refresh();
    }

    private static int RowCountOf(Page p) => MenuPages.Handles(p) ? MenuPages.RowCount(p) : EconomyPages.RowCount(p);

    public void Show(Page page)
    {
        if (canvas == null || page == Page.None) return;
        if (Open == Page.None)
        {
            UiSounds.Play("ui_open");
            canvas.gameObject.SetActive(true);
            if (UIManager.Instance != null) UIManager.Instance.SetExternalPanel(true);
        }
        bool changed = Open != page;
        if (changed) { moreOpen = false; if (page == Page.Fields && FieldsPage.Row < FieldsPage.SettingRows) FieldsPage.Move(FieldsPage.SettingRows - FieldsPage.Row); }
        Open = page;
        Minimap.PictureWanted = page == Page.Map;
        openedFrame = Time.frameCount;
        Refresh();
        if (changed) UiMotion.Play(frame.content, 0.99f);
    }

    public void Close()
    {
        if (Open == Page.None) return;
        Open = Page.None; moreOpen = false; Minimap.PictureWanted = false;
        UiSounds.Play("ui_back");
        canvas.gameObject.SetActive(false);
        if (UIManager.Instance != null) UIManager.Instance.SetExternalPanel(false);
    }

    // ---------------- the page as a table (PageTables) ----------------
    /// <summary>Rows on screen now (tests).</summary>
    public int CardsShown => Open == Page.None ? 0 : Open == Page.Calendar ? cards.Shown : table.Shown;
    /// <summary>The chosen row as the table counts (the Fields page has its own row numbers).</summary>
    public int ShownRow => Open == Page.Fields ? PageTables.ShownFieldRow(FieldsPage.Row) : RowCountOf(Open) > 0 ? Row : -1;

    // a click picks the row, a click on the picked row acts (like Enter)
    private void CardClicked(int row)
    {
        if (Open == Page.Fields) { if (row != ShownRow) PickField(row); else FieldsPage.Confirm(); if (Open != Page.None) Refresh(); return; }
        if (RowCountOf(Open) == 0) return;
        if (row != Row) { econRow[(int)Open] = row; EconAction = 0; Refresh(); return; }
        Act();
    }

    private void ActionClicked(int action)
    {
        if (Open == Page.Fields) { FieldsPage.Confirm(); if (Open != Page.None) Refresh(); return; }
        if (Open == Page.Prices) { Turned(1); return; }
        if (Open == Page.Production || Open == Page.Vehicles) { var d = PageTables.Build(Open, Row, EconAction).detail; if (d != null && d.actions != null && d.actions.Length <= 3) EconAction = action; }
        Act();
    }

    private void Turned(int dir)
    {
        if (Open == Page.Fields) FieldsPage.Adjust(dir);
        else { int a = EconAction; if (MenuPages.Handles(Open) ? MenuPages.Adjust(Open, Row, ref a, dir) : EconomyPages.Adjust(Open, Row, ref a, dir)) EconAction = a; }
        Refresh();
    }

    private void Act()
    {
        if (Open == Page.Help) { moreOpen = !moreOpen; Refresh(); return; }
        if (MenuPages.Handles(Open)) MenuPages.Confirm(Open, Row, EconAction); else EconomyPages.Confirm(Open, Row, EconAction);
        Refresh();
    }

    private void Refresh()
    {
        if (frame == null || Open == Page.None) return;
        econRow[(int)Open] = Mathf.Clamp(Row, 0, Mathf.Max(0, RowCountOf(Open) - 1));
        bool rtl = Loc.IsArabic; var tab = TabOf(Open);
        var pages = TabPages[(int)tab]; subNames.Clear(); subClicks.Clear();
        if (tab == MenuFrame.Tab.Settings) { subNames.Add(UiText.T("Menu")); subClicks.Add(() => MenuFrame.Go(MenuFrame.Tab.Settings)); }
        if (pages.Length > 1 || tab == MenuFrame.Tab.Settings) foreach (var p in pages) { var q = p; subNames.Add(UiText.T(PageName(q))); subClicks.Add(() => Show(q)); }
        if (Open != Page.Help && HasMore) { subNames.Add(UiText.T("Details")); subClicks.Add(() => { moreOpen = !moreOpen; Refresh(); }); }
        string text = moreOpen ? PageTables.More(Open, ShownRow) : null;
        var data = text == null && PageTables.Has(Open) ? PageTables.Build(Open, ShownRow, EconAction) : null;
        frame.Layout(tab, UiText.T(PageName(Open)), Keys(data, text != null), subNames, text != null && Open != Page.Help ? subNames.Count - 1 : System.Array.IndexOf(pages, Open) + (tab == MenuFrame.Tab.Settings ? 1 : 0), subClicks);
        if (more.gameObject.activeSelf != (text != null)) more.gameObject.SetActive(text != null);
        if (text != null)
        {
            table.Hide(); cards.Hide();
            Loc.ApplyFont(more); more.alignment = rtl ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft; more.text = text;
            more.rectTransform.offsetMin = new Vector2(rtl ? Mathf.Max(0f, frame.Width - 1200f) : 0f, 0f); more.rectTransform.offsetMax = new Vector2(rtl ? 0f : -Mathf.Max(0f, frame.Width - 1200f), 0f);   // lines short enough to read
            return;
        }
        if (Open == Page.Calendar)
        {
            table.Hide();
            var list = new List<RowCard>();
            foreach (var r in FarmMenuData.Calendar.Rows()) list.Add(new RowCard { icon = string.IsNullOrEmpty(r.id) ? "crop_generic" : ItemCard.IconFor("seed_" + r.id), title = Loc.Display(r.name), left = r.sow, right = r.harvest });
            cards.SetWidth(Mathf.Min(frame.Width, 1500f));
            cards.Show(list, Row, Mathf.Max(2, Mathf.FloorToInt((frame.Height - 40f) / (cards.RowHeight + 6f))), 1, new[] { Loc.T("Spring"), Loc.T("Summer"), Loc.T("Autumn"), Loc.T("Winter") }, WorldClock.Instance != null ? (int)WorldClock.Instance.Season : -1);
            cards.root.anchorMin = cards.root.anchorMax = cards.root.pivot = new Vector2(rtl ? 1f : 0f, 1f); cards.root.anchoredPosition = Vector2.zero;
            return;
        }
        cards.Hide();
        table.Show(data, ShownRow, Open == Page.Stats || Open == Page.Help || Open == Page.Weather ? Mathf.Min(frame.Width, 1200f) : frame.Width, frame.Height);
    }

    // only the keys that do something on this page
    private string Keys(TablePage p, bool text)
    {
        var s = new StringBuilder();
        bool turn = p != null && p.detail != null && p.detail.actions != null && (p.detail.turn || p.detail.actions.Length > 1);
        if (turn) s.Append(UiText.T(GameInput.UsingGamepad ? "[D-pad] Change" : "[A] [D] Change")).Append("   ");
        if (p != null && p.detail != null && p.detail.actions != null && Open != Page.Prices || Open == Page.Help) s.Append(UiText.T(Open == Page.Help ? "[Enter] Read" : "[Enter] OK")).Append("   ");
        if (HasMore && Open != Page.Help) s.Append(UiText.T(text ? "[F] Back" : "[F] Details")).Append("   ");
        string close = UiText.T("[Esc] Close");
        return Loc.IsArabic ? close + "   " + string.Join("   ", Reverse(s.ToString())) : s + close;
    }
    // the pieces are shaped one by one: in Arabic they stand from right to left
    private static string[] Reverse(string s) { var a = s.Split(new[] { "   " }, System.StringSplitOptions.RemoveEmptyEntries); System.Array.Reverse(a); return a; }

    private static readonly string[] TabNames = { "Inventory", "Stats", "Fields", "Prices", "Contracts", "Production", "Finances", "Map", "Calendar", "Weather", "Vehicles", "Animals", "Help" };
    private static string PageName(Page p) => p == Page.Inventory ? "Store" : p == Page.Stats ? "Farm numbers" : TabNames[(int)p - 1];

    /// <summary>Tab strip across the top (FS-style): the open tab highlighted.</summary>
    public string TabStrip()
    {
        var sb = new StringBuilder("<size=60%>");
        for (int i = 0; i < TabNames.Length; i++)
        {
            if (i > 0) sb.Append("  ");
            string n = UiText.T(TabNames[i]);
            sb.Append((int)Open == i + 1 ? "<color=#F2A93B><b>" + n + "</b></color>" : "<color=#9A968C>" + n + "</color>");
        }
        return sb.Append("</size>").ToString();
    }

    private static string Line(string s) => "\n" + Loc.Display(s);

    /// <summary>Goods of the store on the screen right now (tests).</summary>
    public int StorageCardsShown => Open == Page.Inventory ? StoredGoods().Count : 0;

    /// <summary>The goods in storage, most valuable first: id, amount, today's value (tests and the cards).</summary>
    public static List<KeyValuePair<string, float>> StoredGoods()
    {
        var list = new List<KeyValuePair<string, float>>();
        var eco = EconomyManager.Instance;
        if (eco == null) return list;
        foreach (var g in eco.Data.goods) { float n = eco.Stored(g.id); if (n >= 0.05f) list.Add(new KeyValuePair<string, float>(g.id, n)); }
        list.Sort((a, b) => (b.Value * GoodPrice(b.Key)).CompareTo(a.Value * GoodPrice(a.Key)));
        return list;
    }

    private static float GoodPrice(string id)
    {
        if (MarketManager.Instance != null) return MarketManager.Instance.Price(id);
        var g = EconomyManager.Instance != null ? EconomyManager.Instance.Good(id) : null;
        return g != null ? g.price : 0f;
    }

    /// <summary>Inventory page text (also used by tests).</summary>
    public static string InventoryText()
    {
        var sb = new StringBuilder();
        sb.Append(MenuKit.Title(UiText.T("Inventory")));
        var eco = EconomyManager.Instance;
        if (eco == null) return sb.ToString();
        sb.Append("\n\n").Append(MenuKit.Title(UiText.T("Goods in storage")));
        bool any = false;
        foreach (var g in eco.Data.goods)
        {
            float n = eco.Stored(g.id);
            if (n < 0.05f) continue;
            any = true;
            sb.Append(Line(EconomyManager.GoodName(g) + ": " + n.ToString("F1") + " " + EconomyManager.Unit(g)));
        }
        if (!any) sb.Append(Line(UiText.Raw("Nothing stored")));
        var truck = FarmTruck.Instance;
        if (truck != null && truck.CargoWeight > 0.05f)
            sb.Append(Line(UiText.Raw("Truck cargo") + ": " + truck.CargoWeight.ToString("F0") + " kg"));

        sb.Append("\n\n").Append(MenuKit.Title(UiText.T("Seeds")));
        any = false;
        foreach (var c in eco.Data.fieldCrops)
        {
            int n = eco.Seeds(c.id);
            if (n <= 0) continue;
            any = true;
            sb.Append(Line(FieldCropText.Name(c) + ": " + n));
        }
        if (!any) sb.Append(Line(UiText.Raw("No seeds")));

        sb.Append("\n\n").Append(MenuKit.Title(UiText.T("Feed"))).Append(Line(UiText.Raw("Feed") + ": " + eco.Feed.ToString("F1")));

        sb.Append("\n\n").Append(MenuKit.Title(UiText.T("Animals")));
        any = false;
        foreach (var a in eco.Data.animals)
        {
            int n = eco.Owned(a.id);
            if (n <= 0) continue;
            any = true;
            sb.Append(Line(EconomyManager.AnimalName(a) + ": " + n + " / " + a.max));
        }
        if (!any) sb.Append(Line(UiText.Raw("No animals yet")));
        return sb.ToString();
    }

    /// <summary>What used to fill the HUD: storage, greenhouse beds and every feature's status line.</summary>
    private static void AppendDuties(StringBuilder sb)
    {
        sb.Append("\n\n").Append(MenuKit.Title(UiText.T("On the farm now")));
        var eco = EconomyManager.Instance; var gm = GameManager.Instance;
        if (eco != null) sb.Append('\n').Append(Loc.T("Storage: {0} kg   Feed: {1}", eco.StorageWeight.ToString("F0"), eco.Feed.ToString("F1")));
        if (gm != null)
            for (int i = 0; i < gm.Greenhouses.Count; i++)
            {
                var gh = gm.Greenhouses[i];
                if (gh == null) continue;
                int healthy = gh.HealthyCount, total = gh.Cropbeds.Count;
                sb.Append("\n<color=").Append(healthy == total ? UiTheme.GoodHex : UiTheme.WarnHex).Append('>')
                  .Append(Loc.T("{0}: {1}/{2} beds healthy", gh.HasCustomName ? gh.DisplayName : Loc.Raw("Greenhouse") + " " + (i + 1), healthy, total)).Append("</color>");
            }
        var pen = AnimalPen.Instance;
        if (pen != null && pen.AnimalCount > 0) sb.Append('\n').Append(pen.StatusLine());
        foreach (var line in HudLines.Status)
        {
            string l = null; try { l = line(); } catch (System.Exception e) { Debug.LogException(e); }
            if (!string.IsNullOrEmpty(l)) sb.Append('\n').Append(UiKit.Keycaps(Glyphs.Apply(l)));
        }
    }

    /// <summary>Farm stats page text (also used by tests).</summary>
    public static string StatsText()
    {
        var sb = new StringBuilder();
        sb.Append(MenuKit.Title(UiText.T("Farm stats")));
        var info = Instance;
        var eco = EconomyManager.Instance;
        var gm = GameManager.Instance;
        var mm = MissionManager.Instance;
        var clock = WorldClock.Instance;
        sb.Append("\n");
        if (info != null) sb.Append(Line(UiText.Raw("Money earned") + ": " + info.MoneyEarned.ToString("N0") + " " + Loc.Raw("SAR")));
        if (eco != null) sb.Append(Line(UiText.Raw("Money now") + ": " + eco.Money.ToString("N0") + " " + Loc.Raw("SAR")));
        if (gm != null) sb.Append(Line(UiText.Raw("Harvested") + ": " + gm.TotalHarvestKg.ToString("F0") + " kg (" + gm.HarvestCount + ")"));
        if (clock != null) sb.Append(Line(UiText.Raw("Days played") + ": " + clock.Day));
        var sw = VehicleSwitcher.Instance;
        if (sw != null) sb.Append(Line(UiText.Raw("Distance driven") + ": " + (sw.TotalDistance / 1000f).ToString("0.0") + " " + Loc.Raw("km")));
        if (mm != null) sb.Append(Line(UiText.Raw("Missions done") + ": " + Mathf.Min(mm.DoneCount, mm.Missions.Length) + " / " + mm.Missions.Length));
        if (eco != null)
        {
            int animals = 0; foreach (var a in eco.Data.animals) animals += eco.Owned(a.id);
            sb.Append(Line(UiText.Raw("Animals") + ": " + animals));
        }
        AppendDuties(sb);
        return sb.ToString();
    }

    /// <summary>The lines under the cards of the Stats page.</summary>
    public static string DutiesText() { var sb = new StringBuilder(); AppendDuties(sb); return sb.ToString().TrimStart('\n'); }
}
