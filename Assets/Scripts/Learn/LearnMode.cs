using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable] public class LearnQuestion { public string qEn, qAr; public string[] aEn, aAr; public int correct; }
[Serializable] public class LearnCard { public string id, titleEn, titleAr, textEn, textAr, unlock; public int reward = 40; public LearnQuestion[] quiz; }
[Serializable] public class LearnFile { public LearnCard[] cards; }

/// <summary>
/// K = learn mode: tip cards (crops, animals, drip irrigation, crop rotation, water saving, date palm care...) from
/// Resources/Data/Learn/*.json in English and Saudi Arabic. Cards unlock while playing (card.unlock = start,
/// wellStarted, fieldPlanted, harvestField, harvestGreenhouse, animal, animal:&lt;id&gt;, heatwave, day:N, dates,
/// villager:neighbour, sponsor). Each card has a 3-question quiz; 2+ right answers pass and pay a small reward once.
/// It is a page of the farm menu. Saved under mazraa.learn.*.
/// </summary>
[MazraaSystem(68)]
public class LearnMode : MonoBehaviour
{
    public static LearnMode Instance;
    public PagePanel Panel { get; private set; }
    public readonly List<LearnCard> Cards = new List<LearnCard>();

    private HashSet<string> unlocked, passed;
    private LearnCard quizCard;
    private int quizStep, quizRight;
    private Func<string> lastResult;   // re-translated on each refresh

    private void Awake()
    {
        Instance = this;
        foreach (var f in DataPacks.LoadAs<LearnFile>("Learn"))
            if (f.cards != null) foreach (var c in f.cards) if (c != null && !string.IsNullOrEmpty(c.id)) { Cards.RemoveAll(x => x.id == c.id); Cards.Add(c); }
        LoadState();
    }

    private void LoadState()
    {
        unlocked = CozyFx.LoadSet("mazraa.learn.unlocked");
        passed = CozyFx.LoadSet("mazraa.learn.passed");
        foreach (var c in Cards) if (c.unlock == "start") unlocked.Add(c.id);
    }

    private void Start()
    {
        Panel = new PagePanel(FarmInfoScreen.Page.Learn, PlainText);
        GameEvents.WellStarted += OnWell;
        FieldEvents.Planted += OnPlanted;
        FieldEvents.Harvested += OnFieldHarvest;
        GameEvents.Harvested += OnHarvest;
        GameEvents.UpgradeBought += OnBought;
        GameEvents.PurchaseUndone += OnUndone;
        GameEvents.AnimalBorn += OnBorn;
        WorldClock.WeatherChanged += OnWeather;
        WorldClock.DayStarted += OnDay;
        SponsorManager.Purchased += OnSponsor;
        GameEvents.NewGameStarted += OnNewGame;
        OnDay(CozyFx.Today);
    }

    private void OnDestroy()
    {
        GameEvents.WellStarted -= OnWell;
        FieldEvents.Planted -= OnPlanted;
        FieldEvents.Harvested -= OnFieldHarvest;
        GameEvents.Harvested -= OnHarvest;
        GameEvents.UpgradeBought -= OnBought;
        GameEvents.PurchaseUndone -= OnUndone;
        GameEvents.AnimalBorn -= OnBorn;
        WorldClock.WeatherChanged -= OnWeather;
        WorldClock.DayStarted -= OnDay;
        SponsorManager.Purchased -= OnSponsor;
        GameEvents.NewGameStarted -= OnNewGame;
        if (Instance == this) Instance = null;
    }

    private void OnNewGame() { boughtCards.Clear(); quizCard = null; LoadState(); CozyAnalytics.WriteOptIn(); }

    private void OnWell(WellController w) => Trigger("wellStarted");
    private void OnPlanted(FarmField p, string crop) => Trigger("fieldPlanted");
    private void OnFieldHarvest(FarmField p, string crop, float kg) => Trigger("harvestField");
    private void OnHarvest(Cropbed b, float kg) { if (b != null) Trigger("harvestGreenhouse"); }
    private void OnBorn(string id) { Trigger("animal"); Trigger("animal:" + id); }
    private void OnSponsor(string id) => Trigger("sponsor");
    private void OnWeather(Weather w) { if (w == Weather.Heatwave) Trigger("heatwave"); }
    private void OnBought(string id)
    {
        boughtCards.Clear();
        if (EconomyManager.Instance == null || EconomyManager.Instance.Animal(id) == null) return;
        var before = new HashSet<string>(unlocked);
        Trigger("animal"); Trigger("animal:" + id);
        foreach (var c in unlocked) if (!before.Contains(c)) boughtCards.Add(c);
    }
    private readonly List<string> boughtCards = new List<string>();   // cards the last purchase opened: closed again when it is taken back
    private void OnUndone(string id, int refund)
    {
        if (boughtCards.Count == 0) return;
        foreach (var c in boughtCards) if (!passed.Contains(c)) unlocked.Remove(c);
        boughtCards.Clear();
        CozyFx.SaveSet("mazraa.learn.unlocked", unlocked);
    }
    private void OnDay(int day)
    {
        foreach (var c in Cards)
            if (c.unlock != null && c.unlock.StartsWith("day:") && int.TryParse(c.unlock.Substring(4), out var n) && day >= n) Unlock(c);
    }

    /// <summary>Unlock every card waiting for this trigger (other features call this too, e.g. "dates", "villager:neighbour").</summary>
    public static void Trigger(string trigger)
    {
        var m = Instance;
        if (m == null) return;
        foreach (var c in m.Cards) if (c.unlock == trigger) m.Unlock(c);
    }

    private void Unlock(LearnCard c)
    {
        if (!unlocked.Add(c.id)) return;
        CozyFx.SaveSet("mazraa.learn.unlocked", unlocked);
        CozyFx.Alert(Loc.Display(Loc.Raw("New learn card") + ": " + Title(c) + "  (K)"));
    }

    public bool IsUnlocked(string id) => unlocked.Contains(id);
    public bool IsPassed(string id) => passed.Contains(id);
    public int UnlockedCount => unlocked.Count;
    public bool InQuiz => quizCard != null;

    public static string Title(LearnCard c) => Loc.Pick(c.titleEn, c.titleAr);
    public static string Text(LearnCard c) => Loc.Pick(c.textEn, c.textAr);
    private static string Q(LearnQuestion q) => Loc.Pick(q.qEn, q.qAr);
    private static string[] A(LearnQuestion q) => Loc.IsArabic && q.aAr != null && q.aAr.Length == q.aEn.Length ? System.Array.ConvertAll(q.aAr, Loc.Of) : q.aEn;

    // ---------------- quiz ----------------

    public bool StartQuiz(string id)
    {
        var c = Cards.Find(x => x.id == id);
        if (c == null || !IsUnlocked(id) || c.quiz == null || c.quiz.Length == 0) return false;
        quizCard = c; quizStep = 0; quizRight = 0; lastResult = null;
        return true;
    }

    /// <summary>Answer the current question (option 1..n). Returns true when the answer was right.</summary>
    public bool Answer(int option)
    {
        if (quizCard == null) return false;
        var q = quizCard.quiz[quizStep];
        bool right = option - 1 == q.correct;
        if (right) quizRight++;
        lastResult = () => right ? Loc.Raw("Correct!") : Loc.Raw("Not quite. The answer was") + ": " + A(q)[Mathf.Clamp(q.correct, 0, A(q).Length - 1)];
        quizStep++;
        if (quizStep >= quizCard.quiz.Length) FinishQuiz();
        return right;
    }

    private void FinishQuiz()
    {
        var c = quizCard;
        quizCard = null;
        int total = c.quiz.Length, need = Mathf.Max(1, total - 1);
        if (quizRight >= need)
        {
            bool first = passed.Add(c.id);
            CozyFx.SaveSet("mazraa.learn.passed", passed);
            int right = quizRight, paid = first && c.reward > 0 && EconomyManager.Instance != null ? Prices.Reward(c.reward) : 0;
            if (paid > 0) EconomyManager.Instance.AddMoney(paid);
            lastResult = () => Loc.Raw("Quiz passed") + " " + right + "/" + total + (paid > 0 ? "  +" + paid + " " + Loc.Raw("SAR") : "");
            CozyFx.Alert(Loc.Display(lastResult()));
            GameEvents.RaiseCustom("quizPassed", 1f);
        }
        else { int right = quizRight; lastResult = () => Loc.Raw("Quiz not passed") + " " + right + "/" + total + " - " + Loc.Raw("read the card and try again"); }
    }

    // ---------------- panel ----------------

    private void Update()
    {
        if (Panel == null) return;
        if (!Panel.IsOpen) { if (CozyKeys.Free && CozyKeys.Down("k")) Open(); return; }
        if (CozyKeys.Down("k")) { Panel.Close(); return; }
        if (quizCard == null) return;
        int d = MenuNav.Digit() + 1;
        if (d > 0 && d <= quizCard.quiz[quizStep].aEn.Length) Answer(d);
    }

    public void Open() => Panel.Open();
    public void StopQuiz() { quizCard = null; lastResult = null; }

    /// <summary>Rows of the page: the cards, or the answers of the question.</summary>
    public int RowCount => quizCard != null ? quizCard.quiz[quizStep].aEn.Length : Cards.Count;

    /// <summary>Enter on a row: start the questions of the card, or give this answer.</summary>
    public void Act(int row)
    {
        if (quizCard != null) Answer(row + 1);
        else if (row >= 0 && row < Cards.Count) StartQuiz(Cards[row].id);
    }

    /// <summary>The page of the menu: the cards with their state and beside them the text; in a quiz the answers and the question.</summary>
    public void Table(TablePage t, int sel)
    {
        if (quizCard != null)
        {
            var q = quizCard.quiz[quizStep]; var ans = A(q);
            t.widths = new[] { 1f }; for (int i = 0; i < ans.Length; i++) PageTables.Row(t, "", i == 0 ? "medal_gold" : i == 1 ? "medal_silver" : "medal_bronze", Loc.Display(ans[i]));
            t.detail = new TableDetail { eyebrow = Loc.Display(Loc.Raw("Question") + " " + (quizStep + 1) + " / " + quizCard.quiz.Length), title = Loc.Display(Title(quizCard)), words = Loc.Display(Q(q)) + (lastResult != null ? "\n\n" + Loc.Display(lastResult()) : ""), actions = new[] { UiText.T("Answer") } };
            return;
        }
        PageTables.Cols(t, new[] { 4f, 2f }, "Card", "Quiz");
        foreach (var c in Cards) { bool on = IsUnlocked(c.id); PageTables.Row(t, "", on ? "journal" : "lock", on ? Loc.Display(Title(c)) : UiText.T("Not found yet"), !on ? "" : IsPassed(c.id) ? PageTables.Cell(UiText.T("Passed"), UiTheme.Good) : UiText.T("New")).dim = !on; }
        if (sel < 0 || sel >= Cards.Count) return;
        var pick = Cards[sel]; bool open = IsUnlocked(pick.id);
        t.detail = new TableDetail { icon = open ? "journal" : "lock", title = open ? Loc.Display(Title(pick)) : UiText.T("Not found yet"), words = (lastResult != null ? Loc.Display(lastResult()) + "\n\n" : "") + (open ? Loc.Display(Text(pick)) : UiText.T("Keep farming to find this card")) };
        if (open && pick.quiz != null && pick.quiz.Length > 0) t.detail.actions = new[] { UiText.T("Start the quiz") };
    }

    private string PlainText()
    {
        var lines = new List<string>();
        if (lastResult != null) lines.Add(lastResult());
        if (quizCard != null)
        {
            var q = quizCard.quiz[quizStep];
            lines.Insert(0, Loc.Raw("Quiz") + " - " + Title(quizCard));
            lines.Add(Loc.Raw("Question") + " " + (quizStep + 1) + "/" + quizCard.quiz.Length + ": " + Q(q));
            foreach (var a in A(q)) lines.Add(a);
        }
        else
        {
            lines.Insert(0, Loc.Raw("Learn") + "  " + UnlockedCount + "/" + Cards.Count);
            foreach (var c in Cards) if (IsUnlocked(c.id)) lines.Add(Title(c) + "\n" + Text(c));
        }
        return string.Join("\n", lines.ToArray());
    }
}
