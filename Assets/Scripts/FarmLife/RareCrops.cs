using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Rare crops: now and then a bed or a fruit tree turns golden, giant, striped, moonlit (at night) or storm-touched (after rain
/// or a dust storm). It shows on the plant before harvest and pays a bonus. Care and wet weather raise the chance. Field
/// harvests roll when they come in. The host decides; everyone sees it (section "rare"). Saved as mazraa.fl.rare.
/// Also keeps the book's rare and tree entries, the set prizes and the small surprise every 10-15 minutes of play.
/// </summary>
[MazraaSystem(82)]
public class RareCrops : MonoBehaviour, INetSection
{
    public const string SaveKey = "mazraa.fl.rare";
    public static RareCrops Instance { get; private set; }
    public static System.Random Rng = new System.Random();
    /// <summary>Off in the headless tests (exact money checks).</summary>
    public static bool Chance = true;

    [Serializable] private class Entry { public string k; public int r; }
    [Serializable] private class State { public List<Entry> all = new List<Entry>(); public int stormDay = -9, sets; }
    private State state = new State();
    private readonly Dictionary<string, int> kinds = new Dictionary<string, int>();   // key -> -1 ordinary, else index into Rare
    private readonly Dictionary<string, GameObject> marks = new Dictionary<string, GameObject>();
    private float timer, play, nextSurprise = 660f;
    public int Surprises { get; private set; }

    string INetSection.Id => "rare";
    float INetSection.Every => 1f;

    private static readonly string[] Names = { "Golden", "Giant", "Striped", "Moonlit", "Storm-touched" };
    private static readonly Color[] Colors = { new Color(1f, 0.78f, 0.15f), new Color(0.35f, 0.95f, 0.4f), new Color(1f, 0.35f, 0.55f), new Color(0.55f, 0.7f, 1f), new Color(0.75f, 0.45f, 1f) };
    public static string Name(int kind) => Loc.Raw(Names[Mathf.Clamp(kind, 0, Names.Length - 1)]);

    private void Awake()
    {
        Instance = this;
        Read(SaveData.GetString(SaveKey, ""));
        NetWorld.Register(this);
    }

    private void OnEnable() { GameEvents.Harvested += OnHarvested; GameEvents.Custom += OnCustom; GameEvents.NewGameStarted += OnNewGame; FieldEvents.Harvested += OnField; }
    private void OnDisable() { GameEvents.Harvested -= OnHarvested; GameEvents.Custom -= OnCustom; GameEvents.NewGameStarted -= OnNewGame; FieldEvents.Harvested -= OnField; }
    private void OnDestroy() { if (Instance == this) Instance = null; }
    private void OnNewGame() { state = new State(); kinds.Clear(); ClearMarks(); }
    private void ClearMarks() { foreach (var m in marks.Values) if (m != null) Destroy(m); marks.Clear(); painted.Clear(); }

    private static string BedKey(Cropbed b) => "bed:" + b.ProfileKey;
    private static string TreeKey(TreeSlot t) => "tree:" + t.index;
    public int Kind(string key) => kinds.TryGetValue(key, out var k) ? k : -1;
    public int Kind(Cropbed b) => Kind(BedKey(b));
    public int Kind(TreeSlot t) => Kind(TreeKey(t));

    /// <summary>Tests and the robot: make this bed / tree the given kind.</summary>
    public void Force(Cropbed b, int kind) { Set(BedKey(b), kind); }
    public void Force(TreeSlot t, int kind) { Set(TreeKey(t), kind); }

    private void Set(string key, int kind) { kinds[key] = kind; Save(); }
    private void Forget(string key)
    {
        if (!kinds.Remove(key)) return;
        if (marks.TryGetValue(key, out var m)) { if (m != null) Destroy(m); marks.Remove(key); }
        Save();
    }

    private int RollNow(float care)
    {
        var c = WorldClock.Instance;
        if (!Chance) return -1;
        bool wet = c != null && c.Weather == Weather.Rain, night = c != null && c.IsNight, stormy = c != null && c.Day - state.stormDay <= 1;
        return ComeBackRules.Roll(Rng.NextDouble(), Rng.NextDouble(), care, wet, night, stormy);
    }

    /// <summary>0..1: no pests, well fed, watered.</summary>
    private static float Care(Cropbed b)
    {
        float care = b.Watered ? 0.34f : 0f;
        if (CropCareManager.Instance == null || CropCareManager.Instance.Bed(b).pest == "") care += 0.33f;
        if (b.data.nutrients >= GreenHouseHelper.Threshold(CropAttributeType.Nutrients) * 1.2f) care += 0.33f;
        return care;
    }

    private void Update()
    {
        if ((timer -= Time.deltaTime) > 0f) return;
        play += 1f - timer; timer = 1f;
        var c = WorldClock.Instance;
        if (!NetSession.IsClient && c != null && c.Weather == Weather.Rain && state.stormDay != c.Day) { state.stormDay = c.Day; Save(); }
        var gm = GameManager.Instance;
        if (gm != null)
            foreach (var gh in gm.Greenhouses) if (gh != null) foreach (var b in gh.Cropbeds)
            {
                if (b == null) continue;
                string key = BedKey(b);
                if (!NetSession.IsClient)
                {
                    if (b.IsActive && b.Growth >= 0.5f) { if (!kinds.ContainsKey(key)) { int k = RollNow(Care(b)); Set(key, k); if (k >= 0) Sparkle(k); } }
                    else if (b.Growth > 0f || !b.IsActive) Forget(key);   // a new planting
                }
                Show(key, b.transform, b.meshRenderer != null ? new Vector3(b.meshRenderer.bounds.center.x, b.meshRenderer.bounds.max.y + 1.6f, b.meshRenderer.bounds.center.z) : b.transform.position + Vector3.up * 1.5f);
            }
        var orch = OrchardManager.Instance;
        if (orch != null)
            foreach (var t in orch.Trees)
            {
                if (t == null) continue;
                string key = TreeKey(t);
                if (t.Def != null && CollectionBook.Instance != null && !CollectionBook.Instance.Has("trees", t.Kind)) CollectionBook.Record("trees", t.Kind);
                if (!NetSession.IsClient) { if (t.FruitKg > 0f) { if (!kinds.ContainsKey(key)) { int k = RollNow(t.Pest == "" ? 1f : 0.3f); Set(key, k); if (k >= 0) Sparkle(k); } } else if (t.Def != null) Forget(key); }
                Show(key, t.transform, t.transform.position + Vector3.up * 3.6f);
            }
        SetPrizes();
        if (!NetSession.IsClient && play >= nextSurprise) { play = 0f; nextSurprise = 600f + (float)Rng.NextDouble() * 300f; Surprise(); }
    }

    private static void Sparkle(int kind) => CozyFx.Alert(Loc.Display(Loc.Raw("Something special is growing") + ": " + Name(kind)));

    // ---------------- what it looks like ----------------

    /// <summary>A crown of little gems over the plant, the plants tinted (striped: every second one), a giant one bigger.</summary>
    private void Show(string key, Transform plant, Vector3 over)
    {
        int k = Kind(key);
        marks.TryGetValue(key, out var mark);
        if (k < 0) { if (mark != null) { Destroy(mark); marks.Remove(key); } return; }
        if (mark == null)
        {
            mark = new GameObject("Rare " + ComeBackRules.Rare[k]);
            mark.transform.position = over;
            var mat = Build.Mat(Colors[k], 0.8f, 0.3f, Colors[k] * 0.4f);
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 0.4f, s = i == 0 ? 0.1f : 0.055f;
                var p = Build.Part(PrimitiveType.Cube, mark.transform, i == 0 ? Vector3.up * 0.2f : new Vector3(Mathf.Cos(a) * 0.3f, 0f, Mathf.Sin(a) * 0.3f), Vector3.one * s, mat, "Gem", new Vector3(45f, i * 40f, 45f));
                var col = p.GetComponent<Collider>(); if (col != null) Destroy(col);
            }
            marks[key] = mark;
        }
        mark.transform.Rotate(new Vector3(0f, 25f, 0f));
        Tint(plant, k);
    }

    // multipliers of the plant's own colours (giant only grows)
    private static readonly Color[] Tints = { new Color(2.2f, 1.6f, 0.2f), Color.white, new Color(2f, 0.5f, 1.1f), new Color(0.6f, 1f, 2.6f), new Color(1.3f, 0.55f, 2.2f) };
    private readonly Dictionary<Material, Material>[] tinted = new Dictionary<Material, Material>[5];
    private readonly HashSet<Transform> painted = new HashSet<Transform>();

    /// <summary>Once per planting of the models (CropbedVisuals builds new ones at every stage).</summary>
    private void Tint(Transform bed, int kind)
    {
        Transform plants = null;
        for (int i = 0; i < bed.childCount; i++) if (bed.GetChild(i).name.StartsWith("Plants ")) plants = bed.GetChild(i);
        if (plants == null || !painted.Add(plants)) return;
        var cache = tinted[kind] ?? (tinted[kind] = new Dictionary<Material, Material>());
        for (int i = 0; i < plants.childCount; i++)
        {
            var p = plants.GetChild(i);
            if (kind == 1) p.localScale *= 1.35f;
            if (kind == 1 || (kind == 2 && i % 2 != 0)) continue;
            foreach (var r in p.GetComponentsInChildren<MeshRenderer>(true))
            {
                var ms = r.sharedMaterials; if (ms == null) continue;
                for (int m = 0; m < ms.Length; m++)
                {
                    if (ms[m] == null) continue;
                    if (!cache.TryGetValue(ms[m], out var d) || d == null)
                    {
                        d = new Material(ms[m]); Color c = Rp.GetColor(d), t = Tints[kind];
                        Rp.SetColor(d, new Color(c.r * t.r, c.g * t.g, c.b * t.b, c.a)); cache[ms[m]] = d;
                    }
                    ms[m] = d;
                }
                r.sharedMaterials = ms;
            }
        }
    }

    // ---------------- harvest ----------------

    private void OnHarvested(Cropbed bed, float kg)
    {
        if (bed == null || NetSession.IsClient) return;
        string key = BedKey(bed);
        int k = Kind(key);
        Forget(key);
        if (k >= 0) Pay(k, kg, "crops");
    }

    private void OnCustom(string type, float kg)
    {
        if (type == "surviveDustStorm" && WorldClock.Instance != null) { state.stormDay = WorldClock.Instance.Day; Save(); }
        if (type != "cropsTreeHarvest" || NetSession.IsClient || OrchardManager.Instance == null) return;
        foreach (var t in OrchardManager.Instance.Trees)
            if (t != null && t.Def != null && t.FruitKg <= 0f && kinds.ContainsKey(TreeKey(t))) { int k = Kind(t); string good = t.Def.good; Forget(TreeKey(t)); if (k >= 0) Pay(k, kg, good); }
    }

    private void OnField(FarmField f, string crop, float kg)
    {
        if (NetSession.IsClient || f == null) return;
        int k = RollNow(f.pest == "" ? 1f : 0.3f);
        if (k >= 0) Pay(k, kg, crop);
    }

    /// <summary>The bonus on top of the ordinary harvest: (price factor - 1) of what it is worth.</summary>
    public int Pay(int kind, float kg, string good)
    {
        var eco = EconomyManager.Instance;
        var g = eco != null ? eco.Good(good) : null;
        if (g == null) return 0;
        int sar = Mathf.Max(1, Mathf.RoundToInt(kg * g.price * (ComeBackRules.RareMult[kind] - 1f)));
        using (Ledger.As(Ledger.Sales)) eco.AddMoney(sar);
        Celebrate(kind, sar);
        NetWorld.Event("rare", kind + " " + sar);
        return sar;
    }

    private static void Celebrate(int kind, int sar)
    {
        CollectionBook.Record("rare", ComeBackRules.Rare[kind]);
        FarmLife.Card(Name(kind) + " " + Loc.Raw("harvest") + "!", Loc.Raw("Special price") + ": +" + sar.ToString("N0") + " " + Loc.Raw("SAR"));
        if (CozyFx.Player != null) CozyFx.Hearts(CozyFx.Player.position + CozyFx.Player.forward * 1.2f + Vector3.up * 1.6f);
    }

    // ---------------- set prizes + surprises ----------------

    private static readonly (string cat, int need, string decor, int coins)[] Sets = { ("rare", 3, "decor_lantern", 100), ("rare", 5, "decor_majlis", 300), ("trees", 4, "decor_pot", 100), ("animals", 4, "decor_fence", 150), ("fish", 3, "decor_pot", 100) };

    private void SetPrizes()
    {
        var book = CollectionBook.Instance;
        if (NetSession.IsClient || book == null || Decorations.Instance == null) return;
        for (int i = 0; i < Sets.Length; i++)
        {
            var s = Sets[i];
            if ((state.sets & (1 << i)) != 0 || book.Count(s.cat) < s.need) continue;
            state.sets |= 1 << i; Save();
            Decorations.Instance.AddToStock(s.decor);
            var eco = EconomyManager.Instance; int coins = Prices.Reward(s.coins);
            if (eco != null) using (Ledger.As(Ledger.Rewards)) eco.AddMoney(coins);
            FarmLife.Card(Loc.Raw("Collection set complete"), Loc.Raw("A new decoration is in storage") + ", +" + coins + " " + Loc.Raw("SAR"));
        }
    }

    /// <summary>A set not yet won that is closest to done: (entries still missing, category), or (0, null).</summary>
    public (int left, string cat) NextSet()
    {
        var book = CollectionBook.Instance; (int left, string cat) best = (0, null);
        if (book == null) return best;
        for (int i = 0; i < Sets.Length; i++)
        {
            int left = Sets[i].need - book.Count(Sets[i].cat);
            if ((state.sets & (1 << i)) == 0 && left > 0 && (best.cat == null || left < best.left)) best = (left, Sets[i].cat);
        }
        return best;
    }

    /// <summary>Something nice and small: a buyer stops at the stand early, or a neighbour leaves a little present.</summary>
    public void Surprise()
    {
        Surprises++;
        var stand = RoadsideStand.Instance;
        if (stand != null)
            for (int i = 0; i < RoadsideStand.SlotCount; i++)
                if (!stand.Slots[i].active) { stand.Slots[i].arriveAt = FarmLife.Now; stand.Tick(); CozyFx.Alert(Loc.T("Surprise! A buyer is at your stand")); return; }
        string s = FarmLife.Grant(new FLReward { feed = 3f, money = 20 }, "surprise");
        CozyFx.Alert(Loc.Display(Loc.Raw("Surprise! A neighbour left you a present") + ": " + s));
    }

    // ---------------- save and co-op ----------------

    private string Write()
    {
        state.all.Clear();
        foreach (var kv in kinds) state.all.Add(new Entry { k = kv.Key, r = kv.Value });
        state.all.Sort((a, b) => string.CompareOrdinal(a.k, b.k));
        return JsonUtility.ToJson(state);
    }

    private void Read(string s)
    {
        kinds.Clear(); state = new State();
        try { if (!string.IsNullOrEmpty(s)) state = JsonUtility.FromJson<State>(s) ?? new State(); } catch (Exception) { }
        if (state.all != null) foreach (var e in state.all) if (e != null && e.k != null) kinds[e.k] = Mathf.Clamp(e.r, -1, ComeBackRules.Rare.Length - 1);
    }

    private void Save() { if (NetSession.IsClient) return; SaveData.SetString(SaveKey, Write()); SaveData.Save(); }
    public void Reload() { ClearMarks(); Read(SaveData.GetString(SaveKey, "")); }

    public string Capture() => Write();
    public void Apply(string data) => Read(data);
    public void OnEvent(string data)
    {
        var p = (data ?? "").Split(' ');
        int k, sar;
        if (p.Length == 2 && int.TryParse(p[0], out k) && int.TryParse(p[1], out sar) && k >= 0 && k < ComeBackRules.Rare.Length) Celebrate(k, sar);
    }
    public void RestoreLocal() => Reload();
}
