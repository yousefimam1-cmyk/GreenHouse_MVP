using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The shop, full screen, built like the shop of a big farming sim (plan MENU_MAP.md): groups as words on top (machines,
/// fields, animals, buildings, home, office), under them the kinds of the group as one row of pictures, then the things as
/// big cards, and a page of its own for the chosen thing: large picture, facts, and the buttons Buy / Lease and, where
/// there is one, the second offer (sell yours, or buy instead of leasing). It opens on the row of kinds; Enter goes down
/// to the cards and then into the thing, Esc / B the same way back. LB / RB, Q / E or Page Up / Down: the next kind.
/// Prices from HoldPrice up need the key HELD for HoldSeconds (a stray press never buys a cow); with the mouse or a finger
/// the buy button asks for a second click. Animals, feed and seeds can be taken back for UndoSeconds ([Backspace] / Y).
/// Opened by a ShopStall; a sign opens its own kind. Prices come from EconomyManager (economy.json) and ShopCatalog.
/// </summary>
public class ShopUI : MonoBehaviour
{
    public static ShopUI Instance;
    public bool IsOpen { get; private set; }

    private Canvas canvas;
    private MenuFrame frame;
    private RectTransform holdFill, buyBar, otherBar, grid, kinds, thing;
    private TextMeshProUGUI detailTitle, detailPrice, buyLabel, otherLabel, undoLabel;
    private Image detailArt, detailIcon, detailPlate, detailGlow;
    private RectTransform factBox;
    private readonly List<Image> factIcon = new List<Image>(); private readonly List<TextMeshProUGUI> factText = new List<TextMeshProUGUI>(); private readonly List<RectTransform> factTrack = new List<RectTransform>(), factFill = new List<RectTransform>();
    private readonly List<ItemCard> tiles = new List<ItemCard>();   // the categories
    private readonly List<string> cats = new List<string>();
    private int cat;
    /// <summary>The page of one thing is open (third step).</summary>
    public bool Detailed { get; private set; }
    /// <summary>The focus is on the row of kinds (first step).</summary>
    public bool Choosing { get; private set; }
    private bool cameFromCategories;
    public const int PageSize = 8;
    private int columns = 4;
    /// <summary>From this price up, buying needs a held key (or a second click).</summary>
    public static int HoldPrice => Prices.Reward(1000);
    public const float HoldSeconds = 0.6f, UndoSeconds = 5f;
    private readonly List<ItemCard> cards = new List<ItemCard>();
    private float hold, armedUntil = -1f, undoUntil = -1f;
    private string undoId = "";
    private int undoPaid;
    private int undoShown;   // the seconds on the undo line now: the bar is rebuilt only when this changes
    private bool holdConsumed;

    /// <summary>0..1 while the buy key is held on an expensive item (tests, the bar).</summary>
    public float HoldProgress => Mathf.Clamp01(hold / HoldSeconds);
    /// <summary>The last purchase can still be taken back.</summary>
    public bool CanUndo => undoId != "" && Time.unscaledTime < undoUntil && EconomyManager.Instance != null && EconomyManager.Instance.CanUndoBuy(undoId);
    public string SelectedId { get { var ids = PageIds; return selectedRow >= 0 && selectedRow < ids.Count ? ids[selectedRow] : ""; } }
    private readonly List<(string category, List<string> ids)> pages = new List<(string, List<string>)>();
    private int page;
    private int openedFrame;
    private int selectedRow;

    /// <summary>Row highlighted for D-pad / Enter buying.</summary>
    public int SelectedRow => selectedRow;

    private void Awake() => Instance = this;

    private void Start()
    {
        Build();
        Loc.OnLanguageChanged += Refresh;
        GameEvents.MoneyChanged += OnMoney;
        GameEvents.NewGameStarted += ClearUndo;
    }

    private void OnDestroy()
    {
        Loc.OnLanguageChanged -= Refresh;
        GameEvents.MoneyChanged -= OnMoney;
        GameEvents.NewGameStarted -= ClearUndo;
    }

    private void ClearUndo() { undoId = ""; undoUntil = -1f; }   // a purchase of the old farm is never refunded to the new one
    private void OnMoney(int m) { if (IsOpen) Refresh(); }

    /// <summary>All items grouped by category, in shop order.</summary>
    private List<(string category, string id)> Items()
    {
        var items = new List<(string, string)> { ("Supplies", "feed") };
        var eco = EconomyManager.Instance;
        if (eco != null) foreach (var c in eco.AvailableFieldCrops()) items.Add(("Seeds", "seed_" + c.id));   // this map's crops only
        if (eco != null) foreach (var a in eco.Data.animals) if (Regions.Allows(a.regions) || eco.Owned(a.id) > 0) items.Add(("Animals", a.id));
        items.Add(("Upgrades", "capacity"));
        items.Add(("Upgrades", "growth"));
        foreach (var e in ShopCatalog.Entries) if (e.hidden == null || !e.hidden()) items.Add((string.IsNullOrEmpty(e.category) ? "Other" : e.category, e.id));
        return items;
    }

    private void BuildPages()
    {
        pages.Clear();
        var order = new List<string>(); var byCat = new Dictionary<string, List<string>>();
        foreach (var item in Items())
        {
            string cat = item.category, id = item.id;
            if (!byCat.ContainsKey(cat)) { byCat[cat] = new List<string>(); order.Add(cat); }
            if (!byCat[cat].Contains(id)) byCat[cat].Add(id);
        }
        var place = new Dictionary<string, int>(); for (int i = 0; i < order.Count; i++) place[order[i]] = Rank(order[i]) * 100 + i;
        order.Sort((x, y) => place[x].CompareTo(place[y]));
        foreach (var cat in order)
            for (int i = 0; i < byCat[cat].Count; i += PageSize)
                pages.Add((cat, byCat[cat].GetRange(i, Mathf.Min(PageSize, byCat[cat].Count - i))));
        page = Mathf.Clamp(page, 0, Mathf.Max(0, pages.Count - 1));
        cats.Clear(); cats.AddRange(order);
    }

    // ---------------------------------------------------------------- groups: the words on top

    private static readonly string[] Groups = { "Machines", "Fields", "Animals", "Buildings", "Home", "Farm office" };
    private static readonly string[][] GroupKinds =
    {
        new[] { "Vehicles", "Field jobs", "Leasing", "Upgrades" }, new[] { "Supplies", "Seeds", "Soil", "Crop care", "Orchard" }, new[] { "Animals", "Fishing" },
        new[] { "Processing", "Power", "Water", "Projects", "Land" }, new[] { "Decor", "Farm decor", "Pantry", "Cafe" }, new[] { "Workers", "Bank", "Sponsors" },
    };
    /// <summary>The group of a kind; anything a feature adds later stands in the office, so nothing gets lost.</summary>
    public static int GroupOf(string kind) { for (int g = 0; g < GroupKinds.Length; g++) if (System.Array.IndexOf(GroupKinds[g], kind) >= 0) return g; return GroupKinds.Length - 1; }
    private List<int> InGroup(int g) { var l = new List<int>(); for (int i = 0; i < cats.Count; i++) if (GroupOf(cats[i]) == g) l.Add(i); return l; }
    private int Group => cat < cats.Count ? GroupOf(cats[cat]) : 0;
    // kinds stand in the order of the groups, so the next kind is always the next picture
    private static int Rank(string kind) { int g = GroupOf(kind), k = System.Array.IndexOf(GroupKinds[g], kind); return g * 100 + (k < 0 ? 50 : k); }


    private List<string> PageIds => page < pages.Count ? pages[page].ids : new List<string>();

    private void Build()
    {
        canvas = MenuKit.Canvas("Shop UI", transform, 60);
        frame = new MenuFrame(canvas.transform, "Shop") { plain = true, onKey = KeyClicked };
        kinds = MenuKit.Rect("Kinds", frame.content);
        grid = MenuKit.Rect("Grid", frame.content);
        for (int n = 0; n < PageSize; n++) { int captured = n; cards.Add(ItemCard.Create(grid, "Card " + n, new Vector2(280f, 340f), () => ClickCard(captured))); }
        // the page of one thing
        thing = MenuKit.Rect("Thing", frame.content);
        detailPlate = UiKit.Plate(thing, "Plate", UiTheme.Raised);
        detailGlow = MenuKit.Rect("Glow", thing, typeof(Image)).GetComponent<Image>(); detailGlow.raycastTarget = false; detailGlow.sprite = UiKit.Kit("glow"); detailGlow.color = new Color(1f, 1f, 1f, 0.12f); detailGlow.enabled = detailGlow.sprite != null;
        detailArt = ItemCard.ArtImage(thing, "Detail art"); detailIcon = UiKit.IconImage(thing, "", 220f, UiTheme.TextDim);
        detailTitle = One(MenuKit.Text(thing, UiTheme.Display, UiTheme.Text, "Detail title"), UiTheme.Display); detailTitle.fontStyle = FontStyles.Bold;
        detailPrice = One(MenuKit.Text(thing, UiTheme.Heading, UiTheme.Accent, "Detail price"), UiTheme.Heading); detailPrice.fontStyle = FontStyles.Bold;
        factBox = MenuKit.Rect("Facts", thing);
        buyBar = Bar("Buy", ClickBuy, out buyLabel);
        var hf = MenuKit.Rect("Hold", buyBar, typeof(Image));
        hf.anchorMin = new Vector2(0f, 0f); hf.anchorMax = new Vector2(0f, 0.12f); hf.offsetMin = hf.offsetMax = Vector2.zero;
        hf.GetComponent<Image>().color = UiTheme.Ink; hf.GetComponent<Image>().raycastTarget = false;
        holdFill = hf;
        otherBar = Bar("Other", ClickOther, out otherLabel);
        undoLabel = One(MenuKit.Text(thing, UiTheme.Body, UiTheme.Text, "Undo"), UiTheme.Body);
        undoLabel.raycastTarget = true; undoLabel.gameObject.AddComponent<MenuClick>().onClick = () => Undo();   // a finger has no Backspace
        canvas.gameObject.SetActive(false);
    }

    private RectTransform Bar(string name, System.Action click, out TextMeshProUGUI label)
    {
        Image bg; var b = MenuKit.Button(thing, name, click, out bg);
        label = One(MenuKit.Text(b.transform, UiTheme.Body, UiTheme.Ink, "Label"), UiTheme.Body); label.fontStyle = FontStyles.Bold; label.alignment = TextAlignmentOptions.Center; MenuKit.Stretch(label.rectTransform, 10f);
        return (RectTransform)b.transform;
    }

    // the bar at the bottom, clicked
    private void KeyClicked(string key)
    {
        if (key == "Esc") Back();
        else if (key == "Enter") { if (Choosing) Enter(cat); else if (!Detailed) OpenThing(); else ClickBuy(); }
        else if (key == "PgDn" || key == "RB") TurnPage(1);
        else if (key == "PgUp" || key == "LB") TurnPage(-1);
    }

    /// <summary>Third step: the page of the chosen thing.</summary>
    public void OpenThing()
    {
        if (SelectedId == "") return;
        Detailed = true; holdConsumed = true; hold = 0f; armedUntil = otherArmed = -1f; UiSounds.Play("ui_click");
        Refresh(); UiMotion.Play(thing, 0.985f);
    }

    private static TextMeshProUGUI One(TextMeshProUGUI t, float size)
    {
        t.textWrappingMode = TextWrappingModes.NoWrap; t.enableAutoSizing = true; t.fontSizeMax = size; t.fontSizeMin = UiTheme.Caption; t.overflowMode = TextOverflowModes.Ellipsis;
        return t;
    }

    /// <summary>Picture of a category: the thing you think of first.</summary>
    private static string CategoryItem(string c)
    {
        switch (c)
        {
            case "Supplies": return "feed"; case "Seeds": return "seed_wheat"; case "Animals": return "cow"; case "Upgrades": return "capacity"; case "Soil": return ""; case "Orchard": return "sapling_lemon";
            case "Workers": return ""; case "Land": return "project_house"; case "Fishing": return "fish"; case "Processing": return "crates"; case "Decor": return "decor_majlis"; case "Farm decor": return "fl_bench"; case "Pantry": return "clay_jar";
            case "Projects": return "util_deepwell"; case "Power": return "util_generator"; case "Water": return "util_tank"; case "Vehicles": return "vehicle_suv"; case "Field jobs": return "farm_tractor"; case "Leasing": return "plow"; default: return "";
        }
    }
    private static string CategoryIcon(string c)
    {
        switch (c)
        {
            case "Soil": return "shop_sack_npk"; case "Crop care": return "shop_pesticide"; case "Workers": return "worker"; case "Bank": return "poi_bank"; case "Cafe": return "shop_cup"; case "Sponsors": return "star"; default: return "poi_shop";
        }
    }

    /// <summary>The whole shop: the categories first.</summary>
    public void Open()
    {
        if (IsOpen || canvas == null) return;
        Show(true);
    }

    private void Show(bool choosing)
    {
        if (!IsOpen)
        {
            IsOpen = true;
            UiSounds.Play("ui_open");
            canvas.gameObject.SetActive(true);
            if (UIManager.Instance != null) UIManager.Instance.SetExternalPanel(true);
            page = 0; cat = 0;
        }
        Choosing = cameFromCategories = choosing; Detailed = false;
        openedFrame = Time.frameCount;
        selectedRow = 0; hold = 0f; armedUntil = -1f; holdConsumed = true;   // the key that opened the shop never buys
        BuildPages();
        Refresh();
        UiMotion.Play(frame.content, 0.99f);
    }

    /// <summary>Second step: the things of the chosen category.</summary>
    private void Enter(int category)
    {
        if (category < 0 || category >= cats.Count) return;
        cat = category; page = Mathf.Max(0, pages.FindIndex(p => p.category == cats[category]));
        Choosing = Detailed = false; selectedRow = 0; holdConsumed = true; UiSounds.Play("ui_click");
        Refresh(); UiMotion.Play(grid, 0.98f);
    }

    /// <summary>Back to the categories, or out of the shop.</summary>
    private void Back()
    {
        if (Detailed) { Detailed = false; hold = 0f; armedUntil = otherArmed = -1f; UiSounds.Play("ui_back"); Refresh(); return; }
        if (Choosing || !cameFromCategories) { Close(); return; }
        Choosing = true; cat = Mathf.Max(0, cats.IndexOf(CurrentCategory)); hold = 0f; armedUntil = -1f; UiSounds.Play("ui_back");
        Refresh();
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        UiSounds.Play("ui_back");
        undoId = ""; undoUntil = -1f;   // leaving the stall ends the take-back window
        canvas.gameObject.SetActive(false);
        if (UIManager.Instance != null) UIManager.Instance.SetExternalPanel(false);
    }

    private static bool ConfirmHeld()
    {
        var kb = Keyboard.current; var pad = Gamepad.current;
        return (kb != null && ((kb.enterKey != null && kb.enterKey.isPressed) || (kb.numpadEnterKey != null && kb.numpadEnterKey.isPressed) || (kb.spaceKey != null && kb.spaceKey.isPressed)))
            || (pad != null && pad.buttonSouth.isPressed);
    }

    private static bool UndoPressed()
    {
        var kb = Keyboard.current; var pad = Gamepad.current;
        return (kb != null && kb.backspaceKey != null && kb.backspaceKey.wasPressedThisFrame) || (pad != null && pad.buttonNorth.wasPressedThisFrame);
    }

    private void Update()
    {
        if (!IsOpen || Time.timeScale == 0f) return;
        if (Time.frameCount == openedFrame) return;
        if (MenuNav.BackOrTab()) { Back(); return; }
        if (UndoPressed()) { Undo(); return; }
        int turn = MenuNav.PageTurn(); if (turn == 0) turn = MenuFrame.TurnPressed();
        int v = MenuNav.Vertical(), h = MenuNav.Horizontal() * (Loc.IsArabic ? -1 : 1), digit = MenuNav.Digit();   // Arabic: the first card is on the right
        if (Choosing)
        {   // left and right along the kinds, over the end into the next group; down or Enter to the things
            if (h == 0) h = turn;
            if (h != 0) { cat = (cat + h + cats.Count) % cats.Count; page = Mathf.Max(0, pages.FindIndex(x => x.category == cats[cat])); UiSounds.Play("ui_move"); Refresh(); return; }
            var here = InGroup(Group);
            if (digit >= 0 && digit < here.Count) Enter(here[digit]); else if (MenuNav.Confirm() || v > 0) Enter(cat);
            return;
        }
        int ids = PageIds.Count;
        if (turn != 0) { if (Detailed) Step(turn); else TurnPage(turn); return; }
        if (Detailed && (h != 0 || v != 0)) { Step(h != 0 ? h : v); return; }   // the next thing, without going back
        if (digit >= 0 && digit < ids) Select(digit);
        if (v != 0 && ids > 0)
        {
            int to = selectedRow + v * columns;
            if (to >= 0 && to < ids) Select(to);
            else if (v < 0 && cameFromCategories) { Back(); return; }   // up from the first line: the kinds
            else if (v > 0 && selectedRow / columns < (ids - 1) / columns) Select(ids - 1);
        }
        if (h != 0 && ids > 0)
        {   // over the edge: the next page
            int to = selectedRow + h;
            if (to >= 0 && to < ids) Select(to); else { TurnPage(h); if (h < 0) Select(PageIds.Count - 1); }
        }
        if (!Detailed)
        {
            if (MenuNav.Confirm()) OpenThing();
            if (undoId != "" && Time.unscaledTime >= undoUntil) { undoId = ""; Refresh(); }
            return;
        }
        if (OtherPressed()) { ClickOther(); return; }

        // buying: a press for small prices, a hold for big ones
        string id = SelectedId;
        var eco = EconomyManager.Instance;
        int price = eco != null && id != "" ? eco.PriceOf(id) : -1;
        bool held = ConfirmHeld();
        if (!held) { holdConsumed = false; if (hold > 0f) { hold = 0f; ShowHold(); } }
        if (price >= HoldPrice)
        {
            if (held && !holdConsumed && eco.Money >= price)
            {
                hold += Mathf.Min(Time.unscaledDeltaTime, 0.1f);   // one long frame never turns a tap into a hold
                if (hold >= HoldSeconds) { hold = 0f; holdConsumed = true; Buy(id); }
                else ShowHold();
            }
            else if (MenuNav.Confirm() && eco != null && eco.Money < price) Buy(id);   // says why it cannot be bought
        }
        else if (MenuNav.Confirm()) { holdConsumed = true; BuySlot(selectedRow); }
        if (otherArmed > 0f && Time.unscaledTime > otherArmed) { otherArmed = -1f; RefreshBuyBar(); }
        if (armedUntil > 0f && Time.unscaledTime > armedUntil) { armedUntil = -1f; RefreshBuyBar(); }   // "Click again" is over
        if (undoId != "" && Time.unscaledTime >= undoUntil) { undoId = ""; Refresh(); }
        else if (undoId != "" && UndoSecondsLeft != undoShown) RefreshBuyBar();   // once a second, not every frame (strings)
    }

    private void Select(int slot)
    {
        if (slot == selectedRow) return;
        selectedRow = slot; hold = 0f; armedUntil = otherArmed = -1f; UiSounds.Play("ui_move");
        Refresh();
    }

    // the next thing of this kind on its own page
    private void Step(int dir)
    {
        int n = PageIds.Count, to = selectedRow + dir; if (n == 0) return;
        if (to >= 0 && to < n) { Select(to); return; }
        string kind = CurrentCategory; TurnPage(dir); if (dir < 0) Select(PageIds.Count - 1);
        Detailed = true; if (kind != CurrentCategory) Detailed = false; Refresh();
    }

    /// <summary>The name without what is in brackets or behind the dot: the facts beside the cards have it in full.</summary>
    public static string CardName(string raw)
    {
        string s = System.Text.RegularExpressions.Regex.Replace(raw, "\\s*\\([^)]*\\)", ""); int dot = s.IndexOf(" \u00B7 ", System.StringComparison.Ordinal);
        s = (dot > 0 ? s.Substring(0, dot) : s).Trim();
        return s.Length > 0 ? s : raw;
    }

    private void ClickCard(int slot) { if (slot >= PageIds.Count) return; Choosing = false; Select(slot); OpenThing(); }

    // mouse: small prices buy on the click; big ones ask for a second click within 3 s
    private void ClickBuy()
    {
        string id = SelectedId; var eco = EconomyManager.Instance;
        if (id == "" || eco == null) return;
        int price = eco.PriceOf(id);
        if (price >= HoldPrice && eco.Money >= price && Time.unscaledTime > armedUntil) { armedUntil = Time.unscaledTime + 3f; RefreshBuyBar(); return; }
        armedUntil = -1f;
        Buy(id);
    }

    /// <summary>Take back the last purchase (animals, feed, seeds) while its window is open.</summary>
    public bool Undo()
    {
        if (!CanUndo) return false;
        string id = undoId; undoId = "";
        if (!EconomyManager.Instance.UndoBuy(id, undoPaid)) { Refresh(); return false; }
        if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(Loc.Display(string.Format(UiText.Raw("Undone: {0}"), Name(id))));
        Refresh();
        return true;
    }

    /// <summary>Change page (tests, gamepad).</summary>
    public void TurnPage(int dir)
    {
        if (pages.Count == 0) return;
        page = (page + dir + pages.Count) % pages.Count;
        selectedRow = 0; hold = 0f; armedUntil = -1f; Choosing = Detailed = false; cat = Mathf.Max(0, cats.IndexOf(CurrentCategory));
        UiSounds.Play("ui_move");
        Refresh();
    }

    public int Page => page;
    public int PageCount => pages.Count;
    public string CurrentCategory => page < pages.Count ? pages[page].category : "";

    private void BuySlot(int slot) { var ids = PageIds; if (slot >= 0 && slot < ids.Count) Buy(ids[slot]); }

    /// <summary>Go straight to a category (a feature's own stall or sign).</summary>
    public void OpenCategory(string category)
    {
        if (canvas == null) return;
        Show(false);
        int i = pages.FindIndex(p => p.category == category);
        if (i >= 0) { page = i; cat = Mathf.Max(0, cats.IndexOf(category)); Refresh(); }
    }

    // ---------------------------------------------------------------- the second offer: sell yours, or buy instead of leasing

    private struct Offer { public string key; public int price; public System.Action act; }
    private Offer? OtherOffer(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        if (id.StartsWith("vehicle_"))
        {
            var g = VehicleGarage.Instance; string def = id.Substring(8);
            var own = g != null ? g.LastOf(def) : null;
            if (own == null || own.vehicle == null || own.leased) return null;
            return new Offer { key = "Sell yours", price = g.SellValue(own), act = () =>
            {
                string why = g.SellBlock(own.vehicle);
                Say(why != null ? Loc.T(why) : Loc.Display(Loc.Raw("Sold") + " +" + g.Sell(own.vehicle).ToString("N0")));
            } };
        }
        Implement tool;
        if (id.StartsWith("lease_") && System.Enum.TryParse(id.Substring(6), out tool) && ImplementYard.IsSold(tool) && !FieldLeases.Leased(tool) && System.Array.IndexOf(MenuPages.Implements, tool) >= 0)
            return new Offer { key = "Buy it", price = ImplementYard.Price(tool), act = () => MenuPages.Confirm(FarmInfoScreen.Page.Vehicles, VehicleSwitcher.All().Count + System.Array.IndexOf(MenuPages.Implements, tool), 2) };
        return null;
    }
    private static void Say(string s) { if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(s); }

    private static bool OtherPressed()
    {
        var kb = Keyboard.current; var pad = Gamepad.current;
        return (kb != null && kb.rKey != null && kb.rKey.wasPressedThisFrame) || (pad != null && pad.buttonWest.wasPressedThisFrame);
    }

    // always asks once more: a sold car is gone
    private float otherArmed = -1f;
    private void ClickOther()
    {
        var o = OtherOffer(SelectedId);
        if (o == null) return;
        if (Time.unscaledTime > otherArmed) { otherArmed = Time.unscaledTime + 3f; RefreshBuyBar(); return; }
        otherArmed = -1f; o.Value.act(); Refresh();
    }

    /// <summary>Buy now (the hold / second click already happened). Public for tests and feature stalls.</summary>
    public void Buy(string id)
    {
        var eco = EconomyManager.Instance;
        if (eco == null) return;
        int paid = eco.PriceOf(id);
        var missionBefore = MissionManager.Instance != null ? MissionManager.Instance.Current : null;
        if (eco.TryBuy(id))
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX();
            if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(Loc.Display(Loc.Raw("Bought") + ": " + Name(id)));
            // no undo when the purchase just finished a mission, a farm level or an achievement: its reward is already given
            bool finishedMission = MissionManager.Instance != null && MissionManager.Instance.Current != missionBefore;
            if (!finishedMission && !eco.LastBuyFinal && eco.CanUndoBuy(id)) { undoId = id; undoPaid = Mathf.Max(0, paid - eco.LastRebate); undoUntil = Time.unscaledTime + UndoSeconds; } else undoId = "";
            if (selectedRow < cards.Count) UiTween.Pop(cards[selectedRow].root, 0.05f, 0.3f);
        }
        else if (UIManager.Instance != null)
        {
            var a = eco.Animal(id);
            var extra = a == null ? ShopCatalog.Find(id) : null;
            UiSounds.Play("ui_error");
            string block = extra != null && extra.blockReason != null ? extra.blockReason() : null;
            string why = !string.IsNullOrEmpty(block) ? block : eco.PriceOf(id) < 0 ? "Fully upgraded" : (a != null && eco.Owned(id) >= a.max) ? "The pen is full for this animal" : "Not enough money";
            UIManager.Instance.ShowAlertMessage(Loc.T(why));
        }
        Refresh();
    }

    private string Name(string id)
    {
        var eco = EconomyManager.Instance;
        if (id == "feed") return Loc.Pick(eco.Data.feed.nameEn, eco.Data.feed.nameAr);
        if (id == "capacity") return Loc.Raw("Bigger truck bed");
        if (id == "growth") return Loc.Raw("Faster growth");
        if (id.StartsWith("seed_")) return Loc.Raw("Seeds") + ": " + FieldCropText.Name(eco.FieldCrop(id.Substring(5)));
        var animal = eco.Animal(id);
        if (animal != null) return EconomyManager.AnimalName(animal);
        var extra = ShopCatalog.Find(id);
        return extra != null && extra.name != null ? extra.name() : id;
    }

    /// <summary>The short "(4/12)"-style note of an item: owned / in stock / level.</summary>
    private string Detail(string id)
    {
        var eco = EconomyManager.Instance;
        var a = eco.Animal(id);
        var extra = a == null ? ShopCatalog.Find(id) : null;
        if (a != null) return Note("(" + eco.Owned(id) + "/" + a.max + ")");
        if (id == "feed") return string.Format(UiText.Raw("You have {0}"), eco.Feed.ToString("F0"));
        if (id.StartsWith("seed_")) return Note("(" + eco.Seeds(id.Substring(5)) + ")");
        if (id == "capacity") return eco.TruckCapacity.ToString("F0") + " " + Loc.Raw("kg");
        if (id == "growth") return "×" + EconomyManager.GrowthSpeed.ToString("F2");
        return Note(extra != null && extra.detail != null ? extra.detail() : "");
    }

    /// <summary>The card shows the first part of a note; the column beside the cards has all of it.</summary>
    public static string FirstPart(string note) { int cut = note.IndexOf("  ·  ", System.StringComparison.Ordinal); return cut > 0 ? note.Substring(0, cut) : note; }

    /// <summary>"(3)" -> "You have 3", "(0/12)" -> "You have 0 / 12", "(180 SAR/day)" -> "180 SAR/day": the features' short notes in words.</summary>
    public static string Note(string raw)
    {
        if (string.IsNullOrEmpty(raw) || raw[0] != '(') return raw ?? "";
        int close = raw.IndexOf(')');
        if (close < 0) return raw;
        string inner = raw.Substring(1, close - 1), rest = raw.Substring(close + 1).Trim();
        bool count = inner.Length > 0;
        foreach (char ch in inner) if (!char.IsDigit(ch) && ch != '/' && ch != ' ') count = false;
        if (count) inner = string.Format(UiText.Raw("You have {0}"), inner.Replace("/", " / "));
        return rest == "" ? inner : inner + "  ·  " + rest;
    }

    /// <summary>The detail column for the selected item, unshaped lines (tests read it).</summary>
    public List<string> DetailLines(string id)
    {
        var lines = new List<string>();
        var eco = EconomyManager.Instance;
        if (eco == null || string.IsNullOrEmpty(id)) return lines;
        int price = eco.PriceOf(id);
        string d = Detail(id);
        if (d != "") lines.Add(d);
        var extra = ShopCatalog.Find(id);
        string brand = SponsorSlots.ShopBrand(id, extra != null ? extra.category : id.StartsWith("seed_") ? "Seeds" : "");
        if (brand != "" && !id.StartsWith("sp_")) lines.Add(brand);   // the branded products name theirs themselves
        string info = extra != null && extra.info != null ? extra.info() : null;
        if (!string.IsNullOrEmpty(info)) lines.AddRange(info.Split('\n'));
        float earns = eco.EarnsPerMinute(id);
        if (earns > 0f)
        {
            lines.Add(string.Format(UiText.Raw("Earns about {0} a minute"), earns.ToString("N0")));
            lines.Add(string.Format(UiText.Raw("Pays for itself in {0} min"), Mathf.CeilToInt(price / earns)));
        }
        if (price == 0) return lines;
        if (price >= 0 && eco.Money >= price) lines.Add(string.Format(UiText.Raw("Left after buying: {0}"), (eco.Money - price).ToString("N0")));
        else if (price >= 0) lines.Add(string.Format(UiText.Raw("You need {0} more"), (price - eco.Money).ToString("N0")));
        return lines;
    }

    /// <summary>At most five facts of an item, each a picture and a few words: what it can do, what it gives, what it costs per day.</summary>
    public List<TableDetail.Fact> Facts(string id)
    {
        var d = new TableDetail(); var eco = EconomyManager.Instance;
        if (eco == null || string.IsNullOrEmpty(id)) return d.facts;
        int price = eco.PriceOf(id); var a = eco.Animal(id); var extra = a == null ? ShopCatalog.Find(id) : null;
        var car = id.StartsWith("vehicle_") ? VehicleCatalogue.Find(id.Substring(8)) : id.StartsWith("lease_vehicle_") ? VehicleCatalogue.Find(id.Substring(14)) : null;
        if (car != null)
        {
            if (FarmLevel.Instance != null && FarmLevel.Instance.Level < car.level) d.Add("lock", Loc.Display(string.Format(Loc.Raw("Needs farm level {0}"), car.level)), UiTheme.Bad);
            if (!car.IsTrailer) d.Add("compass", Loc.Display(Mathf.RoundToInt(car.top) + " " + Loc.Raw("km/h")));
            if (car.cargo > 0f) d.Add("warehouse", Loc.Display(car.cargo.ToString("N0") + " " + Loc.Raw("kg")));
            if (!car.IsTrailer) { d.Add("fuel", Loc.Display(car.fuel.ToString("N0") + " " + Loc.Raw("L"))); d.Add("friends", Loc.Display(car.seats + " " + Loc.Raw("seats"))); }
        }
        else if (a != null)
        {
            var g = eco.Good(a.product);
            d.Add(ItemCard.IconFor(a.product), Loc.Display(g != null ? EconomyManager.GoodName(g) : a.product));
            float earns = eco.EarnsPerMinute(id);
            if (earns > 0f) { d.Add("coins", Loc.Display(string.Format(Loc.Raw("+{0} a minute"), earns.ToString("N0"))), UiTheme.Good); d.Add("clock", Loc.Display(string.Format(Loc.Raw("Pays back in {0} min"), Mathf.CeilToInt(price / earns)))); }
        }
        else
        {
            string note = Detail(id); if (note != "" && Badge(id) == "") d.Add(note.Contains("/") ? "calendar" : "info", HudText.Short(Loc.Display(FirstPart(note)), 5));
            string info = extra != null && extra.info != null ? extra.info() : null;
            if (!string.IsNullOrEmpty(info)) foreach (var l in info.Split('\n')) if (d.facts.Count < 2) d.Add("info", HudText.Short(Loc.Display(l), 5));
            Implement tool; if (id.StartsWith("lease_") && System.Enum.TryParse(id.Substring(6), out tool)) d.Add("sort", Loc.Display(Tractor.ImplementWidth(tool).ToString("0.0") + " " + Loc.Raw("m")));
            float earns = eco.EarnsPerMinute(id); if (earns > 0f) d.Add("coins", Loc.Display(string.Format(Loc.Raw("+{0} a minute"), earns.ToString("N0"))), UiTheme.Good);
        }
        string why = extra != null && extra.blockReason != null ? extra.blockReason() : null;
        if (!string.IsNullOrEmpty(why) && d.facts.Count < 5) d.Add("lock", HudText.Short(Loc.T(why), 7), UiTheme.Bad);
        else if (price > eco.Money) d.Add("money", Loc.Display(string.Format(Loc.Raw("{0} short"), (price - eco.Money).ToString("N0"))), UiTheme.Bad);
        if (d.facts.Count > 5) d.facts.RemoveRange(5, d.facts.Count - 5);
        return d.facts;
    }

    /// <summary>The badge of a card: how many you have ("3", "1 / 12"), or "".</summary>
    private string Badge(string id)
    {
        var eco = EconomyManager.Instance; var a = eco.Animal(id);
        if (a != null) return eco.Owned(id) > 0 ? eco.Owned(id) + " / " + a.max : "";
        if (id == "feed") return eco.Feed >= 1f ? eco.Feed.ToString("N0") : "";
        string raw = id.StartsWith("seed_") ? eco.Seeds(id.Substring(5)).ToString() : null;
        var extra = ShopCatalog.Find(id);
        if (raw == null && extra != null && extra.detail != null)
        {   // "(3)", "(0/12) more"
            string d = extra.detail() ?? ""; int close = d.IndexOf(')');
            if (d.Length > 2 && d[0] == '(' && close > 1) { raw = d.Substring(1, close - 1); foreach (char c in raw) if (!char.IsDigit(c) && c != '/' && c != ' ') return ""; }
        }
        return string.IsNullOrEmpty(raw) || raw == "0" || raw.StartsWith("0/") ? "" : raw.Replace("/", " / ");
    }

    private int UndoSecondsLeft => Mathf.CeilToInt(undoUntil - Time.unscaledTime);
    private void ShowHold() { if (holdFill != null) holdFill.anchorMax = new Vector2(HoldProgress, 0.12f); }

    private void RefreshBuyBar()
    {
        var eco = EconomyManager.Instance;
        if (eco == null || buyLabel == null) return;
        string id = SelectedId;
        int price = id != "" ? eco.PriceOf(id) : -1;
        bool affordable = price >= 0 && eco.Money >= price, lease = id.StartsWith("lease") && price > 0;
        Loc.ApplyFont(buyLabel); Loc.ApplyFont(undoLabel); Loc.ApplyFont(otherLabel);
        buyLabel.text = price < 0 ? Loc.T("Fully upgraded") : !affordable ? Loc.T("Not enough money")
            : Time.unscaledTime <= armedUntil ? UiText.T("Sure?")
            : price >= HoldPrice && !lease && !TouchInput.Active ? Glyphs.Apply(UiText.T("Hold [Enter] to buy")) : UiText.T(price == 0 ? "[Enter] Choose" : lease ? "[Enter] Lease" : "[Enter] Buy").Replace("[Enter]", "").Trim();   // the key itself stands in the bar below
        var bg = buyBar.GetComponent<Image>();
        MenuKit.ButtonStyle(bg, buyLabel, true, affordable);
        var o = Detailed ? OtherOffer(id) : null;
        if (otherBar.gameObject.activeSelf != (o != null)) otherBar.gameObject.SetActive(o != null);
        if (o != null) { otherLabel.color = UiTheme.Text; otherLabel.text = Time.unscaledTime <= otherArmed ? UiText.T("Sure?") : Glyphs.Apply("[R] ") + Loc.Display(Loc.Raw(o.Value.key) + "  " + o.Value.price.ToString("N0")); }
        ShowHold();
        undoShown = UndoSecondsLeft;
        undoLabel.alignment = TextAlignmentOptions.Center;
        undoLabel.text = CanUndo ? Glyphs.Apply(UiText.T(TouchInput.Active ? "Undo ({0} s)" : "[Backspace] Undo ({0} s)", undoShown)) : "";
    }

    private void Refresh()
    {
        var eco = EconomyManager.Instance;
        if (eco == null || frame == null || !IsOpen) return;
        bool rtl = Loc.IsArabic, phone = TouchInput.Available;
        if (!Choosing) cat = Mathf.Max(0, cats.IndexOf(CurrentCategory));
        int inCat = 0, at = 0; for (int i = 0; i < pages.Count; i++) if (pages[i].category == CurrentCategory) { if (i == page) at = inCat; inCat++; }
        string keys = GameMenu.KeyLine(Detailed ? "[Enter] Buy" : "[Enter] Choose", Choosing ? null : GameInput.UsingGamepad ? "[LB] [RB] Page" : "[PgUp] [PgDn] Page", Detailed || (!Choosing && cameFromCategories) ? "[Esc] Back" : "[Esc] Close");
        var names = new List<string>(); var clicks = new List<System.Action>(); int lit = -1;
        for (int g = 0; g < Groups.Length; g++) { var l = InGroup(g); if (l.Count == 0) continue; if (g == Group) lit = names.Count; int first = l[0]; names.Add(UiText.T(Groups[g])); clicks.Add(() => { cat = first; page = Mathf.Max(0, pages.FindIndex(x => x.category == cats[first])); Choosing = cameFromCategories = true; Detailed = false; selectedRow = 0; Refresh(); }); }
        frame.Layout(MenuFrame.Tab.Settings, Loc.T("Farm Shop"), keys, names, lit, clicks);
        float w = frame.Width, h = frame.Height;
        thing.gameObject.SetActive(Detailed); kinds.gameObject.SetActive(!Detailed); grid.gameObject.SetActive(!Detailed);
        if (Detailed) { Thing(eco, w, h, rtl, phone); RefreshBuyBar(); return; }
        float kh = Kinds(w, phone ? Mathf.Min(96f, h * 0.24f) : 132f, rtl), top = kh + UiTheme.S5, gh = h - top;
        MenuTable.Place(grid, 0f, top, w, gh, w, rtl);
        var ids = PageIds;
        selectedRow = Mathf.Clamp(selectedRow, 0, Mathf.Max(0, ids.Count - 1));
        bool dots = inCat > 1; float gw = w - (dots ? 20f : 0f);
        columns = phone ? Mathf.Clamp(Mathf.FloorToInt((gw + 16f) / 190f), 2, 4) : 4; const float gap = UiTheme.S4;
        int rows = Mathf.Clamp(Mathf.FloorToInt((gh + gap) / (phone ? 170f : 250f)), 1, 2), firstRow = RowCards.Window(selectedRow / columns, (ids.Count + columns - 1) / columns, rows) * columns;
        float cw = (gw - gap * (columns - 1)) / columns, ch = Mathf.Min((gh - gap * (rows - 1)) / rows, cw * 0.95f);
        for (int i = 0; i < cards.Count; i++)
        {
            int cell = i - firstRow; bool on = i < ids.Count && cell >= 0 && cell < rows * columns;
            if (cards[i].root.gameObject.activeSelf != on) cards[i].root.gameObject.SetActive(on);
            if (!on) continue;
            string id = ids[i]; int price = eco.PriceOf(id);
            MenuTable.Place(cards[i].root, cell % columns * (cw + gap), cell / columns * (ch + gap), cw, ch, w, rtl);
            cards[i].Set(id, ItemCard.IconFor(id), HudText.Short(Loc.Display(CardName(Name(id))), 4), price < 0 ? Loc.T("Fully upgraded") : price == 0 ? "" : Loc.Display(price.ToString("N0") + " " + Loc.Raw("SAR")), Badge(id), !Choosing && i == selectedRow, price < 0 || eco.Money < price);
        }
        // which page of this kind: small marks at the far side
        for (int i = 0; i < Mathf.Max(marks.Count, dots ? inCat : 0); i++)
        {
            if (i >= marks.Count) marks.Add(UiKit.Plate(grid, "Mark " + i, UiTheme.Track));
            bool on = dots && i < inCat; if (marks[i].gameObject.activeSelf != on) marks[i].gameObject.SetActive(on); if (!on) continue;
            marks[i].color = i == at ? UiTheme.Accent : UiTheme.Track; float mh = Mathf.Min(48f, gh / inCat - 6f); MenuTable.Place(marks[i].rectTransform, w - 4f, i * (mh + 6f), 4f, mh, w, rtl);
        }
        RefreshBuyBar();
    }
    private readonly List<Image> marks = new List<Image>();

    /// <summary>The page of one thing: its picture as large as the screen gives, facts and price beside it, the buttons under them.</summary>
    private void Thing(EconomyManager eco, float w, float h, bool rtl, bool phone)
    {
        string sel = SelectedId; int cost = sel != "" ? eco.PriceOf(sel) : -1; bool two = OtherOffer(sel).HasValue;
        MenuTable.Place(thing, 0f, 0f, w, h, w, rtl);
        float pw = Mathf.Round(w * (phone ? 0.42f : 0.58f)), x = pw + (phone ? UiTheme.S5 : UiTheme.S8), tw = w - x, bh = phone ? MenuTable.RowH : UiTheme.ButtonH;
        MenuTable.Place(detailPlate.rectTransform, 0f, 0f, pw, h, w, rtl); float gl = Mathf.Min(pw, h) * 1.3f; MenuTable.Place(detailGlow.rectTransform, (pw - gl) * 0.5f, (h - gl) * 0.5f, gl, gl, w, rtl);
        ItemCard.Picture(detailArt, detailIcon, sel, ItemCard.IconFor(sel), UiTheme.TextDim, false);
        MenuTable.Place(detailArt.rectTransform, pw * 0.06f, h * 0.08f, pw * 0.88f, h * 0.84f, w, rtl); float s = Mathf.Min(220f, h * 0.4f); MenuTable.Place(detailIcon.rectTransform, (pw - s) * 0.5f, (h - s) * 0.5f, s, s, w, rtl);
        foreach (var t in new[] { detailTitle, detailPrice }) { Loc.ApplyFont(t); t.alignment = rtl ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft; }
        detailTitle.text = sel != "" ? Loc.Display(Name(sel)) : ""; detailPrice.text = cost > 0 ? Loc.Display(cost.ToString("N0") + " " + Loc.Raw("SAR")) : "";
        float ty = phone ? 0f : UiTheme.S4;
        MenuTable.Place(detailTitle.rectTransform, x, ty, tw, 60f, w, rtl); MenuTable.Place(detailPrice.rectTransform, x, ty + 60f, tw, 46f, w, rtl);
        float fy = ty + 60f + 46f + (phone ? 6f : UiTheme.S5), low = (two ? 2f : 1f) * (bh + 12f) + 44f, room = Mathf.Max(0f, h - fy - low);
        MenuTable.Place(factBox, x, fy, tw, room, w, rtl);
        MenuTable.Facts(Facts(sel), factBox, tw, phone ? 40f : 54f, rtl, factIcon, factText, factTrack, factFill, room);
        MenuTable.Place(undoLabel.rectTransform, x, h - low, tw, 40f, w, rtl);
        MenuTable.Place(otherBar, x, h - 2f * bh - 12f, tw, bh, w, rtl);
        MenuTable.Place(buyBar, x, h - bh, tw, bh, w, rtl);
    }

    /// <summary>The kinds of the group as one row of pictures; returns its height.</summary>
    private float Kinds(float w, float h, bool rtl)
    {
        MenuTable.Place(kinds, 0f, 0f, w, h, w, rtl);
        var here = InGroup(Group); const float gap = UiTheme.S4; float kw = Mathf.Min((w - gap * (Mathf.Max(4, here.Count) - 1)) / Mathf.Max(4, here.Count), 420f);
        for (int i = 0; i < Mathf.Max(cats.Count, tiles.Count); i++)
        {
            if (i >= tiles.Count) { int k = i; tiles.Add(ItemCard.Create(kinds, "Category " + i, new Vector2(kw, h), () => { cameFromCategories = true; Enter(k); })); tiles[i].Side(); }
            int cell = here.IndexOf(i); bool on = cell >= 0;
            if (tiles[i].root.gameObject.activeSelf != on) tiles[i].root.gameObject.SetActive(on);
            if (!on) continue;
            MenuTable.Place(tiles[i].root, cell * (kw + gap), 0f, kw, h, w, rtl);
            tiles[i].PlaceSide(kw, h, rtl);
            tiles[i].Set(CategoryItem(cats[i]), CategoryIcon(cats[i]), Loc.T(cats[i]), "", "", Choosing && i == cat, false);
            tiles[i].Under(i == cat && !Choosing);
        }
        return h;
    }
}
