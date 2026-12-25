using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The shop, full screen, in three steps like walking through a real one: the categories as big pictures, then the things
/// of a category as big cards (picture, name, price), and beside them the chosen thing: large picture, at most five facts,
/// what it costs per day, and the buttons Buy and (where there is one) the second offer: sell yours, or buy instead of
/// leasing. Arrows / D-pad walk over the cards, LB / RB or Page Up / Down turn the page, Enter / A chooses and buys.
/// Prices from HoldPrice up need the key HELD for HoldSeconds (a stray press never buys a cow); with the mouse or a finger
/// the buy bar asks for a second click. Animals, feed and seeds can be taken back for UndoSeconds ([Backspace] / Y).
/// Esc / B goes back to the categories and then closes. Opened by a ShopStall; a sign opens its own category.
/// Prices come from EconomyManager (economy.json) and ShopCatalog.
/// </summary>
public class ShopUI : MonoBehaviour
{
    public static ShopUI Instance;
    public bool IsOpen { get; private set; }

    private Canvas canvas;
    private MenuFrame frame;
    private RectTransform holdFill, buyBar, otherBar, grid, side, factBox;
    private TextMeshProUGUI detailTitle, detailPrice, buyLabel, otherLabel, undoLabel;
    private Image detailArt, detailIcon;
    private readonly List<Image> factIcon = new List<Image>(); private readonly List<TextMeshProUGUI> factText = new List<TextMeshProUGUI>(); private readonly List<RectTransform> factTrack = new List<RectTransform>(), factFill = new List<RectTransform>();
    private readonly List<ItemCard> tiles = new List<ItemCard>();   // the categories
    private readonly List<string> cats = new List<string>();
    private int cat;
    /// <summary>The categories are on the screen (first step).</summary>
    public bool Choosing { get; private set; }
    private bool cameFromCategories;
    public const int PageSize = 8;
    private int columns = 4;
    /// <summary>From this price up, buying needs a held key (or a second click).</summary>
    public static int HoldPrice => Prices.Reward(1000);
    public const float HoldSeconds = 0.6f, UndoSeconds = 5f, SideW = 500f;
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
        foreach (var cat in order)
            for (int i = 0; i < byCat[cat].Count; i += PageSize)
                pages.Add((cat, byCat[cat].GetRange(i, Mathf.Min(PageSize, byCat[cat].Count - i))));
        page = Mathf.Clamp(page, 0, Mathf.Max(0, pages.Count - 1));
        cats.Clear(); cats.AddRange(order);
    }

    private List<string> PageIds => page < pages.Count ? pages[page].ids : new List<string>();

    private void Build()
    {
        canvas = MenuKit.Canvas("Shop UI", transform, 60);
        frame = new MenuFrame(canvas.transform, "Shop") { plain = true };
        grid = MenuKit.Rect("Grid", frame.content);
        side = MenuKit.Rect("Side", frame.content, typeof(Image));
        side.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.22f); side.GetComponent<Image>().raycastTarget = false;
        for (int n = 0; n < PageSize; n++) { int captured = n; cards.Add(ItemCard.Create(grid, "Card " + n, new Vector2(280f, 340f), () => ClickCard(captured))); }
        detailArt = ItemCard.ArtImage(side, "Detail art"); detailIcon = UiKit.IconImage(side, "", 150f, UiTheme.AccentHi);
        detailTitle = One(MenuKit.Text(side, UiTheme.Heading, UiTheme.Text, "Detail title"), UiTheme.Heading); detailTitle.fontStyle = FontStyles.Bold;
        detailPrice = One(MenuKit.Text(side, UiTheme.Heading, UiTheme.AccentHi, "Detail price"), UiTheme.Heading); detailPrice.fontStyle = FontStyles.Bold;
        factBox = MenuKit.Rect("Facts", side);
        buyBar = Bar("Buy", ClickBuy, out buyLabel);
        var hf = MenuKit.Rect("Hold", buyBar, typeof(Image));
        hf.anchorMin = new Vector2(0f, 0f); hf.anchorMax = new Vector2(0f, 0.12f); hf.offsetMin = hf.offsetMax = Vector2.zero;
        hf.GetComponent<Image>().color = UiTheme.Ink; hf.GetComponent<Image>().raycastTarget = false;
        holdFill = hf;
        otherBar = Bar("Other", ClickOther, out otherLabel);
        undoLabel = One(MenuKit.Text(frame.content, UiTheme.Body, UiTheme.AccentHi, "Undo"), UiTheme.Body);
        undoLabel.raycastTarget = true; undoLabel.gameObject.AddComponent<MenuClick>().onClick = () => Undo();   // a finger has no Backspace
        canvas.gameObject.SetActive(false);
    }

    private RectTransform Bar(string name, System.Action click, out TextMeshProUGUI label)
    {
        Image bg; var b = MenuKit.Button(frame.content, name, click, out bg);
        label = One(MenuKit.Text(b.transform, UiTheme.Lead, UiTheme.Ink, "Label"), UiTheme.Lead); label.alignment = TextAlignmentOptions.Center; MenuKit.Stretch(label.rectTransform, 10f);
        return (RectTransform)b.transform;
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
        Choosing = cameFromCategories = choosing;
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
        Choosing = false; selectedRow = 0; holdConsumed = true; UiSounds.Play("ui_click");
        Refresh(); UiMotion.Play(grid, 0.98f);
    }

    /// <summary>Back to the categories, or out of the shop.</summary>
    private void Back()
    {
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
        var pad = Gamepad.current;
        bool padConfirm = pad != null && pad.buttonSouth.wasPressedThisFrame;
        // Esc / Tab / B go back; E too (on a gamepad A buys instead)
        if (MenuNav.BackOrTab() || (GameInput.Pressed(GameAction.Interact) && !padConfirm)) { Back(); return; }
        if (UndoPressed()) { Undo(); return; }
        int turn = MenuNav.PageTurn();
        int v = MenuNav.Vertical(), h = MenuNav.Horizontal() * (Loc.IsArabic ? -1 : 1), digit = MenuNav.Digit();   // Arabic: the first card is on the right
        if (Choosing)
        {
            if (turn != 0) { page = 0; Choosing = false; TurnPage(turn); return; }
            int to = cat + h + v * columns;
            if ((h != 0 || v != 0) && to >= 0 && to < cats.Count) { cat = to; UiSounds.Play("ui_move"); Refresh(); }
            if (digit >= 0 && digit < cats.Count) Enter(digit); else if (MenuNav.Confirm()) Enter(cat);
            return;
        }
        int ids = PageIds.Count;
        if (turn != 0) { TurnPage(turn); return; }
        if (digit >= 0 && digit < ids) Select(digit);
        if (v != 0 && ids > 0)
        {
            int to = selectedRow + v * columns;
            if (to >= 0 && to < ids) Select(to);
            else if (v > 0 && selectedRow / columns < (ids - 1) / columns) Select(ids - 1);
        }
        if (h != 0 && ids > 0)
        {   // over the edge: the next page
            int to = selectedRow + h;
            if (to >= 0 && to < ids) Select(to); else { TurnPage(h); if (h < 0) Select(PageIds.Count - 1); }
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

    /// <summary>The name without what is in brackets or behind the dot: the facts beside the cards have it in full.</summary>
    public static string CardName(string raw)
    {
        string s = System.Text.RegularExpressions.Regex.Replace(raw, "\\s*\\([^)]*\\)", ""); int dot = s.IndexOf(" \u00B7 ", System.StringComparison.Ordinal);
        s = (dot > 0 ? s.Substring(0, dot) : s).Trim();
        return s.Length > 0 ? s : raw;
    }

    private void ClickCard(int slot) { if (slot < PageIds.Count) Select(slot); }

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
        selectedRow = 0; hold = 0f; armedUntil = -1f; Choosing = false;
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
            if (own == null || own.vehicle == null) return null;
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
        var car = id.StartsWith("vehicle_") ? VehicleCatalogue.Find(id.Substring(8)) : null;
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
            : Glyphs.Apply(UiText.T(price == 0 ? "[Enter] Choose" : lease ? "[Enter] Lease" : price >= HoldPrice && !TouchInput.Active ? "Hold [Enter] to buy" : "[Enter] Buy"));
        var bg = buyBar.GetComponent<Image>();
        if (!UiKit.Sliced(bg, affordable ? "button_selected" : "button")) bg.color = affordable ? UiTheme.Accent : UiTheme.Row;
        buyLabel.color = affordable ? UiTheme.Ink : UiTheme.TextMuted;
        var o = Choosing ? null : OtherOffer(id);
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
        int inCat = 0, at = 0; for (int i = 0; i < pages.Count; i++) if (pages[i].category == CurrentCategory) { if (i == page) at = inCat; inCat++; }
        string close = UiText.T(Choosing || !cameFromCategories ? "[Esc] Close" : "[Esc] Back"), pageKeys = GameInput.UsingGamepad ? UiText.T("[LB] [RB] Page") : UiText.T("[PgUp] [PgDn] Page");
        string keys = Choosing ? (rtl ? close + "   " + UiText.T("[Enter] Choose") : UiText.T("[Enter] Choose") + "   " + close) : rtl ? close + "   " + pageKeys : pageKeys + "   " + close;
        frame.Layout(MenuFrame.Tab.Settings, Choosing ? Loc.T("Farm Shop") : Loc.Display(Loc.Raw(CurrentCategory) + (inCat > 1 ? "  " + (at + 1) + " / " + inCat : "")), keys);
        float w = frame.Width, h = frame.Height; bool beside = !Choosing && w >= 1150f;
        side.gameObject.SetActive(beside); buyBar.gameObject.SetActive(!Choosing); undoLabel.gameObject.SetActive(!Choosing);
        float low = !Choosing && !beside ? MenuTable.RowH + 10f : 0f, gw = beside ? w - SideW - 32f : w, gh = h - low;
        MenuTable.Place(grid, 0f, 0f, gw, gh, w, rtl);
        if (Choosing) { foreach (var c in cards) c.root.gameObject.SetActive(false); Categories(gw, gh, rtl); RefreshBuyBar(); return; }
        foreach (var t in tiles) t.root.gameObject.SetActive(false);

        var ids = PageIds;
        selectedRow = Mathf.Clamp(selectedRow, 0, Mathf.Max(0, ids.Count - 1));
        columns = Mathf.Clamp(Mathf.FloorToInt((gw + 16f) / (phone ? 190f : 270f)), 2, 4);
        int rows = Mathf.Clamp(Mathf.FloorToInt((gh + 16f) / (phone ? 180f : 300f)), 1, 2), first = RowCards.Window(selectedRow / columns, (ids.Count + columns - 1) / columns, rows) * columns;
        float cw = (gw - 16f * (columns - 1)) / columns, ch = Mathf.Min((gh - 16f * (rows - 1)) / rows, cw * 1.18f);
        for (int i = 0; i < cards.Count; i++)
        {
            int cell = i - first; bool on = i < ids.Count && cell >= 0 && cell < rows * columns;
            if (cards[i].root.gameObject.activeSelf != on) cards[i].root.gameObject.SetActive(on);
            if (!on) continue;
            string id = ids[i]; int price = eco.PriceOf(id);
            MenuTable.Place(cards[i].root, cell % columns * (cw + 16f), cell / columns * (ch + 16f), cw, ch, gw, rtl);
            cards[i].Set(id, ItemCard.IconFor(id), HudText.Short(Loc.Display(CardName(Name(id))), 4), price < 0 ? Loc.T("Fully upgraded") : price == 0 ? "" : Loc.Display(price.ToString("N0") + " " + Loc.Raw("SAR")), Badge(id), i == selectedRow, price < 0 || eco.Money < price);
        }
        string sel = SelectedId; int cost = sel != "" ? eco.PriceOf(sel) : -1;
        float bh = beside ? 68f : MenuTable.RowH, bx = beside ? w - SideW + 24f : 0f, bw = beside ? SideW - 48f : w; bool two = OtherOffer(sel) != null;
        if (beside)
        {
            MenuTable.Place(side, w - SideW, 0f, SideW, h, w, rtl);
            float artH = Mathf.Min(300f, h * (phone ? 0.32f : 0.4f));
            ItemCard.Picture(detailArt, detailIcon, sel, ItemCard.IconFor(sel), UiTheme.AccentHi, false);
            MenuTable.Place(detailArt.rectTransform, 16f, 10f, SideW - 32f, artH - 12f, SideW, rtl); MenuTable.Place(detailIcon.rectTransform, (SideW - 150f) * 0.5f, (artH - 150f) * 0.5f, 150f, 150f, SideW, rtl);
            foreach (var t in new[] { detailTitle, detailPrice }) { Loc.ApplyFont(t); t.alignment = rtl ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft; }
            detailTitle.text = sel != "" ? Loc.Display(Name(sel)) : ""; detailPrice.text = cost > 0 ? Loc.Display(cost.ToString("N0") + " " + Loc.Raw("SAR")) : "";
            MenuTable.Place(detailTitle.rectTransform, 24f, artH, SideW - 48f, 48f, SideW, rtl); MenuTable.Place(detailPrice.rectTransform, 24f, artH + 48f, SideW - 48f, 46f, SideW, rtl);
            MenuTable.Place(factBox, 24f, artH + 104f, SideW - 48f, 250f, SideW, rtl);
            MenuTable.Facts(Facts(sel), factBox, SideW - 48f, 48f, rtl, factIcon, factText, factTrack, factFill, h - artH - 104f - (two ? 2f : 1f) * (bh + 12f) - 24f);
            MenuTable.Place(buyBar, bx, h - bh - 24f, bw, bh, w, rtl);
            MenuTable.Place(otherBar, bx, h - 2f * bh - 36f, bw, bh, w, rtl);
            MenuTable.Place(undoLabel.rectTransform, bx, h - (two ? 3f : 2f) * bh - 32f, bw, 40f, w, rtl);
        }
        else
        {   // a phone: one line of buttons under the cards
            float part = two ? (w - 10f) * 0.5f : w * 0.6f;
            MenuTable.Place(buyBar, 0f, h - bh, part, bh, w, rtl); MenuTable.Place(otherBar, part + 10f, h - bh, w - part - 10f, bh, w, rtl); MenuTable.Place(undoLabel.rectTransform, part + 10f, h - bh, w - part - 10f, bh, w, rtl);
        }
        RefreshBuyBar();
    }

    /// <summary>First step: every category as a big picture with its name.</summary>
    private void Categories(float w, float h, bool rtl)
    {
        bool phone = TouchInput.Available;
        columns = Mathf.Clamp(Mathf.FloorToInt((w + 16f) / (phone ? 170f : 280f)), 3, 6);
        int lines = (cats.Count + columns - 1) / columns, most = Mathf.Max(1, Mathf.FloorToInt((h + 16f) / (phone ? 150f : 190f))), first = RowCards.Window(cat / columns, lines, most) * columns;
        float cw = (w - 16f * (columns - 1)) / columns, ch = Mathf.Min((h - 16f * (Mathf.Min(most, lines) - 1)) / Mathf.Min(most, lines), cw * 0.86f);
        for (int i = 0; i < Mathf.Max(cats.Count, tiles.Count); i++)
        {
            if (i >= tiles.Count) { int k = i; tiles.Add(ItemCard.Create(grid, "Category " + i, new Vector2(cw, ch), () => Enter(k))); tiles[i].OnlyName(); }
            int cell = i - first; bool on = i < cats.Count && cell >= 0 && cell < most * columns;
            if (tiles[i].root.gameObject.activeSelf != on) tiles[i].root.gameObject.SetActive(on);
            if (!on) continue;
            MenuTable.Place(tiles[i].root, cell % columns * (cw + 16f), cell / columns * (ch + 16f), cw, ch, w, rtl);
            tiles[i].Set(CategoryItem(cats[i]), CategoryIcon(cats[i]), Loc.T(cats[i]), "", "", i == cat, false);
            tiles[i].title.alignment = TextAlignmentOptions.Center;
        }
    }
}
