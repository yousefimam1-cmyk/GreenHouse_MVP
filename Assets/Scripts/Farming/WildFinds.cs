using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class WildFindDef
{
    public string id, good, needs, model, newsEn, newsAr;
    public string[] regions, seasons;
    public int perDay = 3;
    public float chance = 1f, minKg = 1f, maxKg = 2f, near = 50f, far = 200f;
}
[Serializable] public class KeepsakeDef { public string en, ar; public string[] regions; }
[Serializable] public class WildFindFile { public WildFindDef[] finds; public KeepsakeDef[] keepsakes; }

/// <summary>
/// A reason to leave the farm: every morning the land around it has a few things to gather with [E] - desert truffles
/// after rain and wild lavender in Najd, mallow on the canal banks after a water turn in the Delta, and now and then an
/// old box with money and a line of family history. The finds of a day follow from the farm and the day, so loading the
/// game does not roll new ones, and what was taken stays taken. The HUD tells how far the nearest one is within 60 m.
/// Data: Resources/Data/wildfinds.json. Co-op: every player finds things for the shared farm on the host; clients do not.
/// </summary>
[MazraaSystem(72)]
public class WildFinds : MonoBehaviour
{
    public static WildFinds Instance { get; private set; }
    private const string SeedKey = "mazraa.wild.seed", TakenKey = "mazraa.wild.taken", DayKey = "mazraa.wild.day", RainKey = "mazraa.wild.wetDay", CountKey = "mazraa.wild.count";
    public const float HintRange = 60f;

    public class Find { public WildFindDef def; public int index; public float amount; public GameObject go; public Vector3 pos; }
    public readonly List<Find> Finds = new List<Find>();
    public WildFindFile Data { get; private set; }
    public int Total => SaveData.GetInt(CountKey, 0);

    private float hintTimer; private string hint; private Transform player;
    private static readonly Func<string> Line = () => Instance != null ? Instance.hint : null;

    private void Awake()
    {
        Instance = this;
        var ta = Resources.Load<TextAsset>("Data/wildfinds");
        try { if (ta != null) Data = JsonUtility.FromJson<WildFindFile>(ta.text); }
        catch (Exception e) { Debug.LogError("[WildFinds] Invalid wildfinds.json: " + e.Message); }
        if (Data == null) Data = new WildFindFile();
        if (Data.finds == null) Data.finds = new WildFindDef[0];
        if (Data.keepsakes == null) Data.keepsakes = new KeepsakeDef[0];
        if (!HudLines.Status.Contains(Line)) HudLines.Status.Add(Line);
    }

    private void Start()
    {
        WorldClock.DayStarted += OnDay;
        GameEvents.NewGameStarted += OnNewGame;
        GameEvents.RegionChanged += OnRegion;
        GameEvents.Custom += OnCustom;
        Invoke(nameof(SpawnToday), 2f);   // after the world has its ground
    }

    private void OnDestroy()
    {
        WorldClock.DayStarted -= OnDay;
        GameEvents.NewGameStarted -= OnNewGame;
        GameEvents.RegionChanged -= OnRegion;
        GameEvents.Custom -= OnCustom;
        HudLines.Status.Remove(Line);
        if (Instance == this) Instance = null;
    }

    private static int Today => WorldClock.Instance != null ? WorldClock.Instance.Day : 1;

    private void OnNewGame()
    {
        foreach (var k in new[] { SeedKey, TakenKey, DayKey, RainKey, CountKey }) SaveData.DeleteKey(k);
        SpawnToday();
    }
    private void OnRegion(string id) => SpawnToday();
    private void OnDay(int day) { SpawnToday(); News(); }
    private void OnCustom(string type, float amount)
    {
        if (type != "event_canal_turn") return;
        SaveData.SetInt(RainKey, Today);
        SpawnToday(); News();
    }

    /// <summary>Rain (Najd) or a canal turn (Delta) today or yesterday.</summary>
    private bool WetGround(string needs)
    {
        if (string.IsNullOrEmpty(needs)) return true;
        var c = WorldClock.Instance;
        if (needs == "rain" && c != null && c.Weather == Weather.Rain && SaveData.GetInt(RainKey, 0) != Today) SaveData.SetInt(RainKey, Today);
        int wet = SaveData.GetInt(RainKey, 0);
        return wet > 0 && Today - wet <= 1;
    }

    private bool Fits(WildFindDef d)
    {
        if (d == null || !Regions.Allows(d.regions)) return false;
        if (d.seasons != null && d.seasons.Length > 0 && WorldClock.Instance != null && Array.IndexOf(d.seasons, WorldClock.SeasonId(WorldClock.Instance.Season)) < 0) return false;
        return WetGround(d.needs);
    }

    /// <summary>Lay out today's finds (same farm + same day = same finds, minus the ones taken).</summary>
    public void SpawnToday()
    {
        foreach (var f in Finds) if (f.go != null) Destroy(f.go);
        Finds.Clear(); hint = null;
        if (NetSession.IsClient) return;
        int seed = SaveData.GetInt(SeedKey, 0);
        if (seed == 0) { seed = UnityEngine.Random.Range(1, 1000000); SaveData.SetInt(SeedKey, seed); }
        if (SaveData.GetInt(DayKey, 0) != Today) { SaveData.SetInt(DayKey, Today); SaveData.SetString(TakenKey, ""); }
        var taken = new HashSet<string>(SaveData.GetString(TakenKey, "").Split(','));
        for (int k = 0; k < Data.finds.Length; k++)
        {
            var d = Data.finds[k];
            if (!Fits(d)) continue;
            var rnd = new System.Random(seed + Today * 7919 + k * 104729);
            if (rnd.NextDouble() > d.chance) continue;
            for (int i = 0; i < d.perDay; i++)
            {
                Vector3 pos = Spot(rnd, d.near, d.far, out bool ok);
                float amount = Mathf.Round(Mathf.Lerp(d.minKg, d.maxKg, (float)rnd.NextDouble()) * 2f) / 2f;
                if (!ok || taken.Contains(d.id + i)) continue;
                var f = new Find { def = d, index = i, amount = amount, pos = pos };
                f.go = Show(f);
                Finds.Add(f);
            }
        }
        SaveData.Save();
    }

    // Open ground around the farm: not on a field, a road or inside something, and with land under it.
    private static Vector3 Spot(System.Random rnd, float near, float far, out bool ok)
    {
        var world = FindAnyObjectByType<OpenWorld>();
        Vector3 c = CozyFx.FarmStart;
        for (int t = 0; t < 14; t++)
        {
            double a = rnd.NextDouble() * Math.PI * 2.0; float r = Mathf.Lerp(near, far, (float)rnd.NextDouble());
            Vector3 p = c + new Vector3((float)Math.Cos(a) * r, 0f, (float)Math.Sin(a) * r);
            if (FarmFields.Instance != null && FarmFields.Instance.FieldAt(p, 3f) != null) continue;
            if (world != null && world.IsBuilt && (!world.HasGroundAt(p) || !world.FreeSpot(p, 2f))) continue;
            ok = true;
            return Build.OnGround(p);
        }
        ok = false;
        return c;
    }

    private GameObject Show(Find f)
    {
        var root = new GameObject("Wild find " + f.def.id);
        root.transform.SetParent(transform, false);
        root.transform.position = f.pos;
        bool box = string.IsNullOrEmpty(f.def.good);
        if (box || Build.TryModelHeight("FarmCrops/" + f.def.model, root.transform, 0.45f) == null)
            Build.Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.12f, 0f), new Vector3(0.45f, 0.24f, 0.3f), Build.Mat(box ? new Color(0.45f, 0.36f, 0.26f) : new Color(0.55f, 0.45f, 0.3f), 0.15f), "Find");
        CozyFx.MakeInteractable(root, new Vector3(0f, 0.5f, 0f), new Vector3(1.6f, 1.2f, 1.6f), () => Prompt(f), () => Take(f));
        return root;
    }

    private static string Prompt(Find f) => string.IsNullOrEmpty(f.def.good) ? Loc.T("[E] Open the old box")
        : Loc.Display("[E] " + Loc.Raw("Gather") + " " + EconomyManager.GoodName(EconomyManager.Instance != null ? EconomyManager.Instance.Good(f.def.good) : null));

    /// <summary>Gather a find: goods go to the farm store, a box pays money and tells its story.</summary>
    public bool Take(Find f)
    {
        var eco = EconomyManager.Instance;
        if (f == null || eco == null || !Finds.Remove(f)) return false;
        string taken = SaveData.GetString(TakenKey, "");
        SaveData.SetString(TakenKey, taken + (taken == "" ? "" : ",") + f.def.id + f.index);
        SaveData.SetInt(CountKey, Total + 1);
        string text;
        if (string.IsNullOrEmpty(f.def.good))
        {
            int money = Prices.Reward(Mathf.RoundToInt(f.amount / 10f) * 10);
            using (Ledger.As(Ledger.Rewards)) eco.AddMoney(money);
            var lines = new List<KeepsakeDef>();
            foreach (var k in Data.keepsakes) if (Regions.Allows(k.regions)) lines.Add(k);
            var line = lines.Count > 0 ? lines[Total % lines.Count] : null;
            text = Loc.Display((line != null ? (Loc.IsArabic ? line.ar : line.en) + "\n" : "") + "+" + money.ToString("N0") + " " + Loc.Raw("SAR"));
        }
        else
        {
            eco.AddGood(f.def.good, f.amount);
            var g = eco.Good(f.def.good);
            text = Loc.Display(Loc.Raw("Gathered") + " " + f.amount.ToString("0.#") + " " + EconomyManager.Unit(g) + " " + EconomyManager.GoodName(g));
        }
        if (AudioManager.Instance != null) AudioManager.Instance.PlayHarvest();
        CozyFx.Alert(text);
        if (FarmLevel.Instance != null) FarmLevel.Instance.AddXp(5f);
        GameEvents.RaiseCustom("wildFind", 1f);
        if (f.go != null) Destroy(f.go);
        hintTimer = 0f;
        return true;
    }

    private void News()
    {
        foreach (var d in Data.finds)
            if (!string.IsNullOrEmpty(d.newsEn) && Finds.Exists(f => f.def == d)) { CozyFx.Alert(Loc.Display(Loc.IsArabic ? d.newsAr : d.newsEn)); return; }
    }

    // The nearest find, twice a second (no allocation while nothing is near).
    private void Update()
    {
        hintTimer -= Time.deltaTime;
        if (hintTimer > 0f) return;
        hintTimer = 0.5f;
        if (Finds.Count == 0) { hint = null; return; }
        if (player == null) { var go = GameObject.FindGameObjectWithTag("Player"); if (go != null) player = go.transform; }
        Vector3 at = Vehicle.Current != null ? Vehicle.Current.transform.position : player != null ? player.position : CozyFx.FarmStart;
        float best = HintRange * HintRange;
        foreach (var f in Finds) { float dx = f.pos.x - at.x, dz = f.pos.z - at.z, d2 = dx * dx + dz * dz; if (d2 < best) best = d2; }
        hint = best < HintRange * HintRange ? Loc.T("Something to gather nearby: {0} m", (Mathf.RoundToInt(Mathf.Sqrt(best) / 5f) * 5).ToString()) : null;
    }
}
