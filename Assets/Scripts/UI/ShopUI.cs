using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Shop sheet built in code (docs/ux/DESIGN.md): one page per category, six art cards a page (3 x 2), a detail column
/// that says what the item does and what is left after buying. A number key or a click chooses a card; Enter / A buys.
/// Prices from HoldPrice up need the key HELD for HoldSeconds (a stray press never buys a cow); with the mouse, the
/// buy bar asks for a second click. Animals, feed and seeds can be taken back for UndoSeconds ([Backspace] / Y).
/// Left / Right (or LB / RB) change page, Up / Down walk through the cards, Esc / B closes.
/// Opened by a ShopStall. Prices come from EconomyManager (economy.json) and ShopCatalog.
/// </summary>
public class ShopUI : MonoBehaviour
{
    public static ShopUI Instance;
    public bool IsOpen { get; private set; }

    private Canvas canvas;
    private RectTransform panel, holdFill, buyBar;
    private TextMeshProUGUI title, wallet, footer, detailTitle, detailBody, buyLabel, undoLabel;
    public const int PageSize = 6, Columns = 3;
    /// <summary>From this price up, buying needs a held key (or a second click).</summary>
    public static int HoldPrice => Prices.Reward(1000);
    public const float HoldSeconds = 0.6f, UndoSeconds = 5f, PanelW = 1560f, PanelH = 880f;
    private readonly List<ItemCard> cards = new List<ItemCard>();
    private readonly List<RectTransform> placed = new List<RectTransform>();
    private readonly List<Rect> placedAt = new List<Rect>();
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
    }

    private List<string> PageIds => page < pages.Count ? pages[page].ids : new List<string>();

    private void Build()
    {
        canvas = MenuKit.Canvas("Shop UI", transform, 60);
        var scrim = MenuKit.Backdrop(canvas.transform, 0.6f);
        scrim.color = new Color(0.29f, 0.12f, 0.1f, 0.6f);   // dusk, not black: the sheet keeps the sunset warmth

        panel = MenuKit.Rect("Panel", canvas.transform, typeof(Image));
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(PanelW, PanelH);
        var pimg = panel.GetComponent<Image>();
        if (!UiKit.Sliced(pimg, "panel")) pimg.color = UiTheme.GlassStrong;

        const float pad = 44f, top = 40f, cardW = 318f, cardH = 300f, gap = 18f, gridTop = 138f;
        float detailX = pad + Columns * cardW + (Columns - 1) * gap + 34f, detailW = PanelW - detailX - pad;
        title = Put(MenuKit.Text(panel, UiTheme.Heading + 4f, UiTheme.Text, "Title"), pad, top, 900f, 50f);
        wallet = Put(MenuKit.Text(panel, UiTheme.Heading, UiTheme.Accent, "Wallet"), PanelW - pad - 420f, top, 420f, 50f);
        var rule = MenuKit.Rect("Rule", panel, typeof(Image));
        rule.GetComponent<Image>().color = UiTheme.Accent; rule.GetComponent<Image>().raycastTarget = false;
        Put(rule, pad, top + 62f, PanelW - 2f * pad, 3f);

        for (int n = 0; n < PageSize; n++)
        {
            int captured = n;
            var card = ItemCard.Create(panel, "Card " + n, new Vector2(cardW, cardH), () => ClickCard(captured));
            Put(card.root, pad + (n % Columns) * (cardW + gap), gridTop + (n / Columns) * (cardH + gap), cardW, cardH);
            cards.Add(card);
        }

        detailTitle = Put(MenuKit.Text(panel, UiTheme.Heading + 4f, UiTheme.Text, "Detail title"), detailX, gridTop, detailW, 50f);
        detailTitle.enableAutoSizing = true; detailTitle.fontSizeMin = UiTheme.Small; detailTitle.fontSizeMax = UiTheme.Heading + 4f;
        detailBody = Put(MenuKit.Text(panel, UiTheme.Body, UiTheme.TextDim, "Detail"), detailX, gridTop + 64f, detailW, 330f);
        detailBody.lineSpacing = 18f;

        buyBar = MenuKit.Rect("Buy", panel, typeof(Image), typeof(MenuClick));
        Put(buyBar, detailX, gridTop + 2f * cardH + gap - 150f, detailW, 72f);
        var bimg = buyBar.GetComponent<Image>();
        if (!UiKit.Sliced(bimg, "button_selected")) bimg.color = UiTheme.Accent;
        bimg.raycastTarget = true;
        buyBar.GetComponent<MenuClick>().onClick = ClickBuy;
        var hf = MenuKit.Rect("Hold", buyBar, typeof(Image));
        hf.anchorMin = new Vector2(0f, 0f); hf.anchorMax = new Vector2(0f, 0.12f); hf.offsetMin = hf.offsetMax = Vector2.zero;
        hf.GetComponent<Image>().color = UiTheme.Ink; hf.GetComponent<Image>().raycastTarget = false;
        holdFill = hf;
        buyLabel = MenuKit.Text(buyBar, UiTheme.Lead, UiTheme.Ink, "Label");
        var blrt = (RectTransform)buyLabel.transform; MenuKit.Stretch(blrt); blrt.offsetMin = new Vector2(20f, 0f); blrt.offsetMax = new Vector2(-20f, 0f);
        buyLabel.alignment = TextAlignmentOptions.Center;
        undoLabel = Put(MenuKit.Text(panel, UiTheme.Small, UiTheme.TextDim, "Undo"), detailX, gridTop + 2f * cardH + gap - 66f, detailW, 60f);

        footer = Put(MenuKit.Text(panel, UiTheme.Small, UiTheme.TextDim, "Footer"), pad, PanelH - 70f, PanelW - 2f * pad, 40f);
        canvas.gameObject.SetActive(false);
    }

    // Everything is placed from the top-left corner of the sheet; Arabic mirrors the x positions (Relayout).
    private T Put<T>(T c, float x, float y, float w, float h) where T : Component
    {
        var rt = (RectTransform)c.transform;
        placed.Add(rt); placedAt.Add(new Rect(x, y, w, h));
        return c;
    }

    private bool laidOutRtl, laidOut;
    private void Relayout()
    {
        bool rtl = Loc.IsArabic;
        if (laidOut && rtl == laidOutRtl) return;
        laidOut = true; laidOutRtl = rtl;
        for (int i = 0; i < placed.Count; i++)
        {
            var r = placedAt[i]; var rt = placed[i];
            float x = rtl ? PanelW - r.x - r.width : r.x;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(r.width, r.height);
            rt.anchoredPosition = new Vector2(x, -r.y);
        }
    }

    public void Open()
    {
        if (IsOpen || canvas == null) return;
        IsOpen = true;
        UiSounds.Play("ui_open");
        openedFrame = Time.frameCount;
        selectedRow = 0; hold = 0f; armedUntil = -1f; holdConsumed = true;   // the key that opened the shop never buys
        canvas.gameObject.SetActive(true);
        if (UIManager.Instance != null) UIManager.Instance.SetExternalPanel(true);
        BuildPages();
        Refresh();
        UiMotion.Play(panel, 0.985f);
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
        // Esc / Tab / B close; E closes too (on a gamepad A buys instead).
        if (MenuNav.BackOrTab() || (GameInput.Pressed(GameAction.Interact) && !padConfirm)) { Close(); return; }
        if (UndoPressed()) { Undo(); return; }
        int ids = PageIds.Count;
        int digit = MenuNav.Digit();
        if (digit >= 0 && digit < ids) { Select(digit); }
        int v = MenuNav.Vertical();
        if (v != 0 && ids > 0) Select((selectedRow + v + ids) % ids);   // Up / Down walk through the cards in reading order
        if (pages.Count > 1)
        {
            int h = MenuNav.Horizontal();
            if (MenuNav.PageNext()) h = 1;
            if (MenuNav.PagePrev()) h = -1;
            if (h != 0) { page = (page + h + pages.Count) % pages.Count; selectedRow = 0; hold = 0f; armedUntil = -1f; Refresh(); }
        }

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
        if (armedUntil > 0f && Time.unscaledTime > armedUntil) { armedUntil = -1f; RefreshBuyBar(); }   // "Click again" is over
        if (undoId != "" && Time.unscaledTime >= undoUntil) { undoId = ""; Refresh(); }
        else if (undoId != "" && UndoSecondsLeft != undoShown) RefreshBuyBar();   // once a second, not every frame (strings)
    }

    private void Select(int slot)
    {
        if (slot == selectedRow) return;
        selectedRow = slot; hold = 0f; armedUntil = -1f;
        Refresh();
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
        selectedRow = 0;
        Refresh();
    }

    public int Page => page;
    public int PageCount => pages.Count;
    public string CurrentCategory => page < pages.Count ? pages[page].category : "";

    private void BuySlot(int slot) { var ids = PageIds; if (slot >= 0 && slot < ids.Count) Buy(ids[slot]); }

    /// <summary>Show the page that holds this category (e.g. a feature's own stall opening its items).</summary>
    public void OpenCategory(string category)
    {
        Open(); BuildPages();
        int i = pages.FindIndex(p => p.category == category);
        if (i >= 0) { page = i; Refresh(); }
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

    private int UndoSecondsLeft => Mathf.CeilToInt(undoUntil - Time.unscaledTime);
    private void ShowHold() { if (holdFill != null) holdFill.anchorMax = new Vector2(HoldProgress, 0.12f); }

    private void RefreshBuyBar()
    {
        var eco = EconomyManager.Instance;
        if (eco == null || buyLabel == null) return;
        string id = SelectedId;
        int price = id != "" ? eco.PriceOf(id) : -1;
        bool affordable = price >= 0 && eco.Money >= price;
        Loc.ApplyFont(buyLabel); Loc.ApplyFont(undoLabel);
        string label = price < 0 ? Loc.T("Fully upgraded") : !affordable ? Loc.T("Not enough money")
            : Time.unscaledTime <= armedUntil ? UiText.T("Click again to confirm")
            : Glyphs.Apply(UiText.T(price == 0 ? "[Enter] Choose" : price >= HoldPrice ? "Hold [Enter] to buy" : "[Enter] Buy"));
        buyLabel.text = label + (affordable && price > 0 ? "   <b>" + price.ToString("N0") + "</b>" : "");
        buyBar.GetComponent<Image>().color = affordable ? Color.white : new Color(1f, 1f, 1f, 0.35f);
        ShowHold();
        undoShown = UndoSecondsLeft;
        undoLabel.alignment = Loc.IsArabic ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft;
        undoLabel.text = CanUndo ? Glyphs.Apply(UiText.T("[Backspace] Undo ({0} s)", undoShown)) : "";
    }

    private void Refresh()
    {
        var eco = EconomyManager.Instance;
        if (eco == null || title == null) return;
        Relayout();
        bool rtl = Loc.IsArabic;
        foreach (var t in new[] { title, footer, wallet, detailTitle, detailBody }) Loc.ApplyFont(t);
        string cat = page < pages.Count ? pages[page].category : "";
        title.text = Loc.Display(Loc.Raw("Farm Shop") + (cat != "" ? " - " + Loc.Raw(cat) : "") + (pages.Count > 1 ? "  (" + (page + 1) + "/" + pages.Count + ")" : ""));
        title.alignment = rtl ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
        wallet.alignment = rtl ? TextAlignmentOptions.Left : TextAlignmentOptions.Right;
        wallet.text = Loc.Display(eco.Money.ToString("N0") + " " + Loc.Raw("SAR"));   // the map's currency
        var ids = PageIds;
        selectedRow = Mathf.Clamp(selectedRow, 0, Mathf.Max(0, ids.Count - 1));
        for (int i = 0; i < cards.Count; i++)
        {
            cards[i].root.gameObject.SetActive(i < ids.Count);
            if (i >= ids.Count) continue;
            string id = ids[i];
            int price = eco.PriceOf(id);
            bool affordable = price >= 0 && eco.Money >= price;
            string priceText = price < 0 ? Loc.T("Fully upgraded") : price == 0 ? "" : price.ToString("N0");   // a loan or a switch has no price
            cards[i].Set(ItemCard.IconFor(id), Loc.Display(Name(id)), "<color=" + UiTheme.AccentHex + ">" + (i + 1) + "</color>   " + Loc.Display(FirstPart(Detail(id))), priceText, i == selectedRow, !affordable);
        }
        string sel = SelectedId;
        detailTitle.alignment = detailBody.alignment = rtl ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft;
        detailTitle.text = sel != "" ? Loc.Display(Name(sel)) : "";
        var sb = new System.Text.StringBuilder();
        foreach (var l in DetailLines(sel)) { if (sb.Length > 0) sb.Append('\n'); sb.Append(Loc.Display(l)); }
        detailBody.text = sb.ToString();
        RefreshBuyBar();
        string keys = GameInput.UsingGamepad
            ? Glyphs.Apply(UiText.T(pages.Count > 1 ? "[Enter] Buy   [LB] [RB] Page   [Esc] Close" : "[Enter] Buy   [Esc] Close"))
            : UiText.T(pages.Count > 1 ? "[1-6] Choose   [Enter] Buy   [<- ->] Page   [Esc] Close" : "[1-6] Choose   [Enter] Buy   [Esc] Close");
        footer.text = UiKit.Keycaps(keys);
        footer.alignment = title.alignment;
    }
}
