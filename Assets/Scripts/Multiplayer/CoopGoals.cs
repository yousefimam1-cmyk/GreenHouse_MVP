using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One farm goal a day for everybody on a shared farm (deliver, harvest or work the land), chosen from the day number so it
/// is the same after a reload. The host counts what every player does, pays the reward into the farm once and saves it;
/// guests see it through the "goal" section. Never needed for anything: single player has none.
/// </summary>
[MazraaSystem(72)]
public class CoopGoals : MonoBehaviour, INetSection
{
    public enum Kind { Deliver, Harvest, Work }

    public static CoopGoals Instance { get; private set; }
    private const string Key = "mazraa.coop.goal";

    public int Day { get; private set; }
    public Kind Type { get; private set; }
    public int Target { get; private set; }
    public float Progress { get; private set; }
    public bool Done => Target > 0 && Progress >= Target;
    public int Reward { get; private set; }
    /// <summary>Player name -> how much of the progress is theirs.</summary>
    public readonly Dictionary<string, float> By = new Dictionary<string, float>();
    private bool announced;

    string INetSection.Id => "goal";
    float INetSection.Every => 1f;

    private static readonly System.Func<string> Line = () => Instance != null ? Instance.HudLine() : null;

    private void Awake()
    {
        Instance = this;
        NetWorld.Register(this);
        if (!HudLines.Status.Contains(Line)) HudLines.Status.Add(Line);
    }

    private void OnEnable() { GameEvents.Delivered += OnDelivered; FieldEvents.Harvested += OnHarvested; FieldEvents.Worked += OnWorked; }
    private void OnDisable() { GameEvents.Delivered -= OnDelivered; FieldEvents.Harvested -= OnHarvested; FieldEvents.Worked -= OnWorked; }
    private void OnDestroy() { if (Instance == this) Instance = null; HudLines.Status.Remove(Line); }

    private void OnDelivered(float kg, int money) => Add(Kind.Deliver, kg);
    private void OnHarvested(FarmField f, string crop, float kg) => Add(Kind.Harvest, kg);
    private void OnWorked(FarmField f, FieldTool t, int cells) => Add(Kind.Work, cells);

    private void Update()
    {
        if (!NetSession.IsHost || WorldClock.Instance == null) return;
        if (Day != WorldClock.Instance.Day)
        {
            if (Day == 0) Read(SaveData.GetString(Key, ""));
            if (Day != WorldClock.Instance.Day) New(WorldClock.Instance.Day);
        }
    }

    /// <summary>Host: today's goal. The same day always gives the same goal.</summary>
    public void New(int day)
    {
        Day = day;
        uint h = NetWire.Hash("goal" + NetText.I(day));
        Type = (Kind)(h % 3);
        int step = (int)(h / 3 % 4);
        Target = Type == Kind.Deliver ? 100 + 50 * step : Type == Kind.Harvest ? 80 + 40 * step : 200 + 100 * step;
        Reward = Prices.Reward(300 + 100 * step);
        Progress = 0f; announced = false;
        By.Clear();
        Store();
    }

    /// <summary>Work done outside the fields (sweeping, digging) counts for the shared goal too.</summary>
    public static void Report(Kind kind, float amount) { if (Instance != null) Instance.Add(kind, amount); }

    private void Add(Kind kind, float amount)
    {
        if (!NetSession.IsHost || kind != Type || amount <= 0f || Target <= 0 || Done) return;
        var mp = MultiplayerManager.Instance;
        string who = mp != null ? mp.ActingName() : "";
        float take = Mathf.Min(amount, Target - Progress), old;
        Progress += take;
        By[who] = (By.TryGetValue(who, out old) ? old : 0f) + take;
        if (Target - Progress < 0.01f) Progress = Target;
        if (Done)
        {
            if (EconomyManager.Instance != null) using (Ledger.As(Ledger.Rewards)) EconomyManager.Instance.AddMoney(Reward);
            Announce();
        }
        Store();
        NetWorld.MarkDirty("goal");
    }

    private void Announce()
    {
        if (announced) return;
        announced = true;
        if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(Mp.Tr("Farm goal reached together! +{0} SAR for the farm", NetText.I(Reward)));
    }

    /// <summary>Already translated: "Farm goal: deliver 150 kg (60)".</summary>
    public string Text()
    {
        if (Target <= 0) return "";
        string n = NetText.I(Target);
        string what = Type == Kind.Deliver ? Mp.Tr("Farm goal today: sell {0} kg together", n) : Type == Kind.Harvest ? Mp.Tr("Farm goal today: harvest {0} kg together", n) : Mp.Tr("Farm goal today: work {0} patches of land together", n);
        return what + "  " + (Done ? "100%" : Mathf.FloorToInt(100f * Progress / Target) + "%");
    }

    private string HudLine() => NetSession.IsOnline && Target > 0 ? Text() : null;

    // ------------------------------------------------------------ save (host) and sync

    private void Store() { if (NetSession.IsHost) { SaveData.SetString(Key, Write()); SaveData.Save(); } }

    private string Write()
        => NetProtocol.Make(NetText.I(Day), NetText.I((int)Type), NetText.I(Target), Progress.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture), NetText.I(Reward), announced ? "1" : "0", NetProtocol.EncodeGoods(By));

    private void Read(string s)
    {
        var p = NetProtocol.Split(s);
        if (p.Length < 7) { Day = 0; Target = 0; Progress = 0f; By.Clear(); return; }
        Day = NetText.PI(p[0]); Type = (Kind)Mathf.Clamp(NetText.PI(p[1]), 0, 2); Target = Mathf.Max(0, NetText.PI(p[2]));
        Progress = Mathf.Clamp(NetText.PF(p[3]), 0f, Target); Reward = NetText.PI(p[4]); announced = p[5] == "1";
        By.Clear();
        foreach (var kv in NetProtocol.DecodeGoods(p[6])) By[kv.Key] = kv.Value;
    }

    public string Capture() => Target > 0 ? Write() : "";
    public void Apply(string data)
    {
        bool sameDay = Day == NetText.PI(NetProtocol.Split(data)[0]), was = Done && sameDay;
        Read(data);
        if (Done && !was && sameDay) { announced = false; Announce(); }
    }
    public void OnEvent(string data) { }
    public void RestoreLocal() { Day = 0; Target = 0; Progress = 0f; By.Clear(); }
}
