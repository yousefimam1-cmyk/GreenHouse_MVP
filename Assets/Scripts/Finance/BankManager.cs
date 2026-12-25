using System;
using UnityEngine;

/// <summary>
/// Farm bank: fixed loans (10k / 25k / 50k SAR) up to a credit limit based on farm value, daily interest,
/// repayment with E at the bank sign (next to the market) or the Bank shop page, and an auto-repay toggle
/// that pays an instalment every morning. The debt is kept here (EconomyManager money never goes negative).
/// Saved under mazraa.fin.bank.*; cleared on a new game.
/// </summary>
[MazraaSystem(43)]
public class BankManager : MonoBehaviour
{
    public static BankManager Instance;

    /// <summary>Small, middle and large farm loan of this map (Najd: development fund, no interest; Delta: 5% a year farm loan).</summary>
    public static int[] LoanSizes => Prices.Money.loans != null && Prices.Money.loans.Length == 3 ? Prices.Money.loans : new[] { 10000, 25000, 50000 };
    public static float DailyInterest => Prices.Money.interest;   // per in-game day (20 days are a year)
    public const float AutoRepayShare = 0.1f;      // auto-repay pays 10% of the debt (min 500) each morning
    public static int RepayChunk => LoanSizes[0] / 5;

    public int Debt { get; private set; }
    public bool AutoRepay { get; private set; }
    public int InterestPaid { get; private set; }
    /// <summary>Part of the debt that is interest (already booked as loan interest in the ledger when it was added).</summary>
    public int UnpaidInterest { get; private set; }

    private BankSign sign;
    private static readonly Func<string> Line = () => Instance != null ? Instance.HudLine() : null;

    private void Awake()
    {
        Instance = this;
        Load();
        for (int i = 0; i < 3; i++) RegisterLoan(i);
        ShopCatalog.Register(new ShopEntry
        {
            id = "bank_repay", category = "Bank",
            name = () => FinText.R("Repay loan") + " " + FinText.Sar(RepayChunk),
            detail = () => Instance != null && Instance.Debt > 0 ? "(" + FinText.R("Debt") + " " + FinText.Sar(Instance.Debt) + ")" : "",
            price = () => Instance == null ? -1 : Mathf.Min(RepayChunk, Instance.Debt),
            blockReason = () => Instance == null || Instance.Debt <= 0 ? "You have no loan" : null,
            onBought = () => { if (Instance != null) Instance.Paid(Mathf.Min(RepayChunk, Instance.Debt)); }
        });
        ShopCatalog.Register(new ShopEntry
        {
            id = "bank_repay_all", category = "Bank",
            name = () => FinText.R("Repay the whole loan"),
            price = () => Instance == null ? -1 : Instance.Debt,
            blockReason = () => Instance == null || Instance.Debt <= 0 ? "You have no loan" : null,
            onBought = () => { if (Instance != null) Instance.Paid(Instance.Debt); }
        });
        ShopCatalog.Register(new ShopEntry
        {
            id = "bank_autorepay", category = "Bank",
            name = () => FinText.R(Instance != null && Instance.AutoRepay ? "Auto-repay: ON (turn off)" : "Auto-repay: OFF (turn on)"),
            price = () => 0,
            onBought = () => { if (Instance != null) Instance.SetAutoRepay(!Instance.AutoRepay); }
        });
        if (!HudLines.Status.Contains(Line)) HudLines.Status.Add(Line);
    }

    private static void RegisterLoan(int step)
    {
        ShopCatalog.Register(new ShopEntry
        {
            id = "bank_loan_" + (step == 0 ? "10k" : step == 1 ? "25k" : "50k"), category = "Bank",
            name = () => FinText.R("Loan") + " " + FinText.Sar(LoanSizes[step]),
            detail = () => Instance != null ? "(" + FinText.R("Credit left") + " " + FinText.Sar(Instance.CreditLeft) + ")" : "",
            price = () => 0,
            blockReason = () => Instance == null ? "Not available" : Instance.LoanBlock(LoanSizes[step]),
            onBought = () => { if (Instance != null) Instance.TakeLoan(LoanSizes[step]); }
        });
    }

    private void OnEnable() { WorldClock.DayStarted += OnNewDay; GameEvents.NewGameStarted += OnNewGame; }
    private void OnDisable() { WorldClock.DayStarted -= OnNewDay; GameEvents.NewGameStarted -= OnNewGame; }
    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void Update()
    {
        if (sign == null && DeliveryZone.Market != null)
        {
            var m = DeliveryZone.Market.transform;
            sign = BankSign.Create(m.position + m.forward * 9f - m.right * 7f, Quaternion.LookRotation(-m.forward));
        }
    }

    // ---------------- credit ----------------

    /// <summary>What the bank thinks the farm is worth: cash, stock at base prices, animals, land, upgrades and greenhouses.</summary>
    public int FarmValue
    {
        get
        {
            var eco = EconomyManager.Instance;
            if (eco == null) return 0;
            float v = eco.Money;
            foreach (var g in eco.Data.goods) v += eco.Stored(g.id) * g.price;
            foreach (var a in eco.Data.animals) v += eco.Owned(a.id) * a.price;
            v += (eco.CapacityLevel + eco.GrowthLevel) * Prices.Of("truck.0", 6500f);
            if (FarmFields.Instance != null) v += FarmFields.Instance.TotalHectares * 10f * Prices.LandScale * Prices.Of("land.dunam", 20000f);
            if (GameManager.Instance != null) v += GameManager.Instance.Greenhouses.Count * Prices.Reward(10000);
            return Mathf.RoundToInt(v);
        }
    }

    public int CreditLimit => Prices.Money.loanFloor + Mathf.RoundToInt(Mathf.Max(0, FarmValue - Debt) * 0.8f / 1000f)   /* borrowed cash is not collateral */ * 1000;
    public int CreditLeft => Mathf.Max(0, CreditLimit - Debt);

    /// <summary>English key why a loan can't be taken, or null.</summary>
    public string LoanBlock(int size)
    {
        var mm = MissionManager.Instance;
        // A loan must not finish the "have X SAR" mission for you.
        if (mm != null && mm.Current != null && string.Equals(mm.Current.type, "haveMoney", StringComparison.OrdinalIgnoreCase)) return "The bank won't lend during a savings goal";
        if (size > CreditLeft) return "Over your credit limit";
        return null;
    }

    public bool TakeLoan(int size)
    {
        if (LoanBlock(size) != null || EconomyManager.Instance == null || NetSession.GuestBlocked()) return false;
        Debt += size;
        Save();
        using (Ledger.As(Ledger.Loans)) EconomyManager.Instance.AddMoney(size);
        GameEvents.RaiseCustom("takeLoan", 1f);
        FinText.Alert(FinText.T(DailyInterest > 0f ? "Farm loan approved: {0} SAR. Interest 5% a year" : "Farm loan approved: {0} SAR, without interest", size.ToString("N0")));
        return true;
    }

    /// <summary>Money already taken from the player (shop) - reduce the debt.</summary>
    private void Paid(int amount)
    {
        if (amount <= 0 || Debt <= 0) return;
        // Farm accounts: interest was booked daily when it was added, so a repayment books only its principal as Loans.
        int interestPart = Mathf.Min(amount, UnpaidInterest);
        UnpaidInterest -= interestPart;
        int principal = Mathf.Min(amount, Debt) - interestPart;
        if (principal > 0 && FinanceLedger.Instance != null) FinanceLedger.Instance.Add(Ledger.Loans, -principal);
        Debt = Mathf.Max(0, Debt - amount);
        if (Debt == 0) UnpaidInterest = 0;
        Save();
        if (Debt == 0)
        {
            GameEvents.RaiseCustom("repayLoan", 1f);
            FinText.Alert(FinText.T("Loan fully repaid!"));
        }
        else FinText.Alert(FinText.T("Repaid {0} SAR. Still owed: {1} SAR", amount.ToString("N0"), Debt.ToString("N0")));
    }

    /// <summary>Pay as much of the debt as the cash allows (bank sign). Returns the amount paid.</summary>
    public int RepayWhatYouCan(int max = int.MaxValue)
    {
        var eco = EconomyManager.Instance;
        if (eco == null || Debt <= 0) return 0;
        int pay = Mathf.Min(Mathf.Min(Debt, max), eco.Money);
        bool ok; using (Ledger.As(Ledger.Skip)) ok = pay > 0 && eco.Spend(pay);   // booked in Paid (principal only)
        if (!ok) return 0;
        Paid(pay);
        return pay;
    }

    public void SetAutoRepay(bool on)
    {
        AutoRepay = on; Save();
        FinText.Alert(FinText.T(on ? "Auto-repay on: an instalment is paid every morning" : "Auto-repay off"));
    }

    private void OnNewDay(int day)
    {
        if (NetSession.IsClient) return; // co-op: the host runs daily costs and events
        if (Debt <= 0) return;
        int interest = Mathf.CeilToInt(Debt * DailyInterest);
        Debt += interest; InterestPaid += interest; UnpaidInterest += interest;
        Save();
        if (FinanceLedger.Instance != null) FinanceLedger.Instance.Add(Ledger.Interest, -interest);   // accrued on the loan, booked daily
        if (AutoRepay) RepayWhatYouCan(Mathf.Max(500, Mathf.CeilToInt(Debt * AutoRepayShare)));
    }

    private string HudLine()
    {
        if (Debt <= 0) return null;
        return Loc.Display(FinText.R("Loan") + ": " + FinText.Sar(Debt) + " (1.5%/" + FinText.R("day") + ")" + (AutoRepay ? " - " + FinText.R("auto-repay") : ""));
    }

    private void OnNewGame() { Debt = 0; AutoRepay = false; InterestPaid = 0; UnpaidInterest = 0; Save(); }

    private void Load()
    {
        Debt = SaveData.GetInt("mazraa.fin.bank.debt", 0);
        AutoRepay = SaveData.GetInt("mazraa.fin.bank.auto", 0) == 1;
        InterestPaid = SaveData.GetInt("mazraa.fin.bank.interest", 0);
        UnpaidInterest = Mathf.Clamp(SaveData.GetInt("mazraa.fin.bank.unpaidInterest", 0), 0, Debt);
    }

    private void Save()
    {
        SaveData.SetInt("mazraa.fin.bank.debt", Debt);
        SaveData.SetInt("mazraa.fin.bank.auto", AutoRepay ? 1 : 0);
        SaveData.SetInt("mazraa.fin.bank.interest", InterestPaid);
        SaveData.SetInt("mazraa.fin.bank.unpaidInterest", UnpaidInterest);
        SaveData.Save();
    }
}
