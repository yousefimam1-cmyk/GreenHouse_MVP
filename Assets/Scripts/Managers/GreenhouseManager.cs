using System.Collections.Generic;
using UnityEngine;

public class GreenhouseManager : MonoBehaviour
{
    public const string Action = "greenhouse.care";
    public ConfigurationData configurationData;
    [Tooltip("The story's house starts with one star; the other one is looked after when the farm is new")]
    public bool randomizeModules = true;

    [Tooltip("Name shown in the HUD (defaults to the GameObject name)")]
    [SerializeField] private string displayName = "";

    private Cropbed[] cropbeds = new Cropbed[0];

    public bool HasCustomName => !string.IsNullOrEmpty(displayName);
    public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
    public IReadOnlyList<Cropbed> Cropbeds => cropbeds;
    public int HealthyCount
    {
        get { int n = 0; foreach (var c in cropbeds) if (c != null && c.IsActive) n++; return n; }
    }

    /// <summary>Tank, pump, valves and soil of this house.</summary>
    public GreenhouseWater Water { get; private set; }
    public readonly CareSim Sim = new CareSim();

    /// <summary>Game days since the farm began.</summary>
    public static float Now => WorldClock.Instance != null ? WorldClock.Instance.Day + WorldClock.Instance.DayProgress : 1f;
    public bool Good(Care c) => c == Care.Water ? Water != null && Water.Sim != null && Water.Sim.AllAlive : Sim.Good(c, Now);
    public int Stars => Sim.Stars(Now, Good(Care.Water));
    public float YieldFactor => CareSim.Multiplier(Stars);
    /// <summary>Somebody looked after this house (the first greenhouse is fine from the start: that alone is no achievement).</summary>
    public bool CaredByPlayer => Sim.byHand;

    /// <summary>Raised after a care was done by hand (missions, tutorial, training scenarios).</summary>
    public event System.Action<GreenhouseManager, Care> OnCare;

    private void Awake()
    {
        GreenHouseHelper.Initialize(configurationData);
        if (configurationData == null) configurationData = GreenHouseHelper.Config;
        cropbeds = GetComponentsInChildren<Cropbed>(true);
        Water = GetComponent<GreenhouseWater>(); if (Water == null) Water = gameObject.AddComponent<GreenhouseWater>();
        Water.Setup(this, cropbeds.Length);
        NetActions.Register(Action, NetPermission.Helper, ForGuest);
        if (GreenhouseHouse.Raise(this) != null) { gameObject.AddComponent<GreenhouseWaterView>(); gameObject.AddComponent<CareView>(); }
    }

    private void Start()
    {
        bool known = Sim.Read(SaveData.GetString(Key, ""));
        if (!known) Migrate();
        Water.Restore(!randomizeModules, SaveData.GetInt(Old("Irrigation"), 0) == 1);
        CalculateCropbeds();
    }

    private string Key => "mazraa.gh." + name + ".care";
    private string Old(string module) => "mazraa.gh." + name + "." + module;
    private void Store() { SaveData.SetString(Key, Sim.Write()); SaveData.Save(); }

    // a save from the module days: what was tuned then is a fresh care now, so nobody starts lower than he was
    private static readonly string[] OldModules = { "ClimateControl", "Energy", "YieldProjection", "Nutrient", "Health" };
    private static readonly Care[] NewCares = { Care.Air, Care.Light, Care.Bees, Care.Plant, Care.Plant };
    private void Migrate()
    {
        if (!randomizeModules) Sim.Fill(Now);
        bool any = SaveData.GetInt(Old("Irrigation"), 0) == 1;
        for (int i = 0; i < OldModules.Length; i++)
            if (SaveData.GetInt(Old(OldModules[i]), 0) == 1) { Sim.Do(NewCares[i], Now); any = true; }
        if (any) Sim.byHand = true;
        Store();
    }

    /// <summary>New farm: the greenhouse is as the scene starts it again.</summary>
    public void ResetForNewFarm()
    {
        foreach (var m in OldModules) SaveData.DeleteKey(Old(m));
        SaveData.DeleteKey(Old("Irrigation"));
        Sim.Clear(); Sim.auto = 0; if (!randomizeModules) Sim.Fill(Now);
        Store();
        Water.NewFarm(!randomizeModules);
        CalculateCropbeds();
    }

    /// <summary>Training scenarios: everything off and dry (randomize), or everything good.</summary>
    public void ResetCare(bool randomize)
    {
        Sim.Clear(); Sim.auto = 0;
        if (randomize) Water.Fail(); else { Sim.Fill(Now); Water.MakeReady(); }
        Store();
        foreach (var bed in cropbeds) if (bed != null) bed.ResetGrowth();
        CalculateCropbeds();
    }

    /// <summary>Training scenarios: one thing goes wrong.</summary>
    public void BreakCare(Care c)
    {
        if (c == Care.Water) Water.Fail(); else Sim.Drop(c);
        CalculateCropbeds(); Store();
    }

    /// <summary>One hands-on care. Water is done on its own page; Do(Care.Water) fills and waters everything (worker tests, training).</summary>
    public void Do(Care c, bool byPlayer = true)
    {
        if (c == Care.Water) { Water.MakeReady(); return; }
        Sim.Do(c, Now);
        if (byPlayer) Sim.byHand = true;
        Store();
        if (byPlayer) Raise(c);
    }

    private void Raise(Care c) { OnCare?.Invoke(this, c); GameEvents.RaiseCare(this, c); }

    /// <summary>The player's press: null when done or sent to the host, else the reason in English.</summary>
    public string Press(Care c, bool buyAuto = false)
    {
        if (NetSession.IsClient) { NetActions.Do(Action, name, buyAuto ? "auto" : "do", ((int)c).ToString()); return null; }
        if (c == Care.Water) return null;
        var ed = EventDirector.Instance;   // dust storm coming (or windows still shut): Air opens and closes them
        if (c == Care.Air && !buyAuto && ed != null && (ed.StormSoon || ed.IsClosed(this))) { ed.SetClosed(this, !ed.IsClosed(this)); return null; }
        if (buyAuto)
        {
            if (Sim.Auto(c)) return null;
            if (EconomyManager.Instance != null && !EconomyManager.Instance.Spend(CareSim.AutoPrice)) return "Not enough money";
            Sim.auto |= 1 << (int)c; Store();
            return null;
        }
        if (c == Care.Bees && HealthyCount == 0) return "The bees need living plants: water the beds";
        Do(c);
        return null;
    }

    private static string ForGuest(NetActor who, string[] a)
    {
        int c;
        if (a.Length < 3 || !int.TryParse(a[2], out c) || c < 0 || c >= CareSim.Count) return "This can't be done here";
        foreach (var gh in FindObjectsByType<GreenhouseManager>(FindObjectsSortMode.None))
            if (gh.name == a[0]) return gh.Press((Care)c, a[1] == "auto");
        return "This can't be done here";
    }

    /// <summary>GreenhouseWater: a bed came to life or dried up; first = every bed has water now.</summary>
    public void WaterChanged(bool all)
    {
        CalculateCropbeds();
        if (!all || NetSession.IsClient || SaveData.GetInt(Old("Irrigation"), 0) == 1) return;
        SaveData.SetInt(Old("Irrigation"), 1); Sim.byHand = true; Store();
        Raise(Care.Water);
    }

    /// <summary>Co-op: the cares as the host has them.</summary>
    public string CaptureCare() => Sim.Write();
    public void ApplyCare(string text) { if (!string.IsNullOrEmpty(text) && text != Sim.Write()) Sim.Read(text); }

    private void CalculateCropbeds()
    {
        foreach (var cropbed in cropbeds)
            if (cropbed != null) cropbed.CalculateData();
    }
}
