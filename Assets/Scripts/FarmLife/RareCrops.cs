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
                    if (b.IsActive && b.Growth >= 0.5f) { if (!kinds.ContainsKey(key)) { int k = RollNow(Care(b)); Set(key, k); if (k >= 0) Sparkle(k, b.Crop != null ? Loc.CropName(b.Crop) : ""); } }
                    else if (b.Growth > 0f || !b.IsActive) Forget(key);   // a new planting
                }
                Show(key, b.transform, b);
            }
        var orch = OrchardManager.Instance;
        if (orch != null)
            foreach (var t in orch.Trees)
            {
                if (t == null) continue;
                string key = TreeKey(t);
                if (t.Def != null && CollectionBook.Instance != null && !CollectionBook.Instance.Has("trees", t.Kind)) CollectionBook.Record("trees", t.Kind);
                if (!NetSession.IsClient) { if (t.FruitKg > 0f) { if (!kinds.ContainsKey(key)) { int k = RollNow(t.Pest == "" ? 1f : 0.3f); Set(key, k); if (k >= 0) Sparkle(k, t.Def != null ? CropsData.Name(t.Def) : ""); } } else if (t.Def != null) Forget(key); }
                Show(key, t.transform, null);
            }
        ScanField();
        SetPrizes();
        if (!NetSession.IsClient && play >= nextSurprise) { play = 0f; nextSurprise = 600f + (float)Rng.NextDouble() * 300f; Surprise(); }
    }

    /// <summary>Two short lines: the news, then what is growing.</summary>
    private static void Sparkle(int kind, string what) => CozyFx.Alert(Loc.Display(Loc.Raw("Something special is growing")) + "\n" + Loc.Display(what));

    // ---------------- what it looks like ----------------

    private readonly HashSet<Transform> painted = new HashSet<Transform>();
    private readonly List<Transform> glints = new List<Transform>();
    private static readonly Color[] Warm = { new Color(1f, 0.8f, 0.25f), new Color(1f, 0.6f, 0.2f), new Color(1f, 0.45f, 0.4f), new Color(0.75f, 0.85f, 1f), new Color(0.7f, 0.55f, 1f) };

    private static Transform Plants(Transform bed)
    {
        for (int i = bed.childCount - 1; i >= 0; i--) if (bed.GetChild(i).name.StartsWith("Plants ")) return bed.GetChild(i);
        return null;
    }

    /// <summary>The fruit of the bed's plants changes (a giant bed: bigger plants and prize fruit on the soil), a few small glints above.</summary>
    private void Show(string key, Transform plant, Cropbed bed)
    {
        int k = Kind(key);
        marks.TryGetValue(key, out var mark);
        if (k < 0) { if (mark != null) { Destroy(mark); marks.Remove(key); } return; }
        var plants = bed != null ? Plants(plant) : null;
        if (bed != null && plants == null) return;
        if (plants != null && painted.Add(plants))
        {
            if (mark != null) { Destroy(mark); mark = null; }   // new models (next stage): the glints and prize fruit move with them
            for (int i = 0; i < plants.childCount; i++)
            {
                var p = plants.GetChild(i);
                if (k == FruitLook.Giant) p.localScale *= 1.25f; else FruitLook.Apply(p.gameObject, k);
            }
        }
        if (mark != null) return;
        mark = new GameObject("Rare " + ComeBackRules.Rare[k]);
        marks[key] = mark;
        if (plants == null) { for (int i = 0; i < 10; i++) Glint(mark.transform, plant.position + new Vector3(Off(i, 1) * 3f, 2.2f + Off(i, 2) * 1.6f, Off(i, 3) * 3f), k); return; }
        for (int i = 0; i < plants.childCount; i++)
        {
            var p = plants.GetChild(i);
            var rs = p.GetComponentInChildren<Renderer>();
            float high = rs != null ? Mathf.Clamp(rs.bounds.max.y - p.position.y, 0.25f, 1.8f) : 0.6f;
            if (i % 2 == 0) Glint(mark.transform, p.position + new Vector3(Off(i, 1) * 0.35f, high * (0.6f + 0.5f * Mathf.Abs(Off(i, 2))), Off(i, 3) * 0.35f), k);
            if (k == FruitLook.Giant && i % 3 == 1 && bed.Crop != null) Prize(mark.transform, p.position, bed.Crop.id);
        }
    }

    private static float Off(int i, int salt) => ((i * 73 + salt * 151) % 101) / 101f - 0.5f;

    private void Glint(Transform parent, Vector3 at, int kind)
    {
        var mat = Build.Mat(Warm[kind], 0.2f, 0f, Warm[kind]);
        mat.SetFloat("_EmissiveExposureWeight", 0f); mat.SetColor("_EmissiveColor", Warm[kind]);
        var g = Build.Part(PrimitiveType.Sphere, parent, Vector3.zero, Vector3.one * 0.035f, mat, "Glint");
        g.transform.position = at;
        var col = g.GetComponent<Collider>(); if (col != null) Destroy(col);
        glints.Add(g.transform);
    }

    /// <summary>One huge fruit of the crop lying at the foot of a plant.</summary>
    private static void Prize(Transform parent, Vector3 foot, string crop)
    {
        Color c; Vector3 size;
        switch (crop)
        {
            case "cucumber": c = new Color(0.2f, 0.45f, 0.14f); size = new Vector3(0.16f, 0.16f, 0.5f); break;
            case "eggplant": c = new Color(0.22f, 0.07f, 0.24f); size = new Vector3(0.24f, 0.24f, 0.42f); break;
            case "melon": c = new Color(0.72f, 0.66f, 0.36f); size = new Vector3(0.42f, 0.38f, 0.42f); break;
            case "beans": c = new Color(0.4f, 0.6f, 0.22f); size = new Vector3(0.09f, 0.09f, 0.5f); break;
            case "lettuce": c = new Color(0.56f, 0.75f, 0.28f); size = new Vector3(0.38f, 0.28f, 0.38f); break;
            default: c = new Color(0.8f, 0.1f, 0.07f); size = new Vector3(0.3f, 0.28f, 0.3f); break;   // tomato, pepper, strawberry
        }
        var f = Build.Part(PrimitiveType.Sphere, parent, Vector3.zero, size, Build.Mat(c, 0.6f), "Giant fruit");
        f.transform.position = foot + new Vector3(0.16f, size.y * 0.5f, 0f);
        var stem = Build.Part(PrimitiveType.Cylinder, parent, Vector3.zero, new Vector3(0.035f, 0.05f, 0.035f), Build.Mat(new Color(0.25f, 0.4f, 0.12f), 0.2f), "Stem");
        stem.transform.position = f.transform.position + Vector3.up * (size.y * 0.5f + 0.03f);
    }

    private void LateUpdate()
    {
        if (glints.Count == 0) return;
        float t = Time.time;
        for (int i = glints.Count - 1; i >= 0; i--)
        {
            if (glints[i] == null) { glints.RemoveAt(i); continue; }
            float s = Mathf.Max(0f, Mathf.Sin(t * 2.6f + i * 1.9f));
            glints[i].localScale = Vector3.one * (0.012f + 0.04f * s * s);
        }
        FruitLook.Shimmer(t, WorldClock.Instance != null && WorldClock.Instance.IsNight);
    }

    // ---------------- fields ----------------

    private int nextField;
    private static string FieldKey(FarmField f) => "field:" + f.id;
    public int Kind(FarmField f) => Kind(FieldKey(f));
    public void Force(FarmField f, int kind) { Set(FieldKey(f), kind); }

    /// <summary>One field a second: a planting that is half grown rolls once; a rare one has a few special plants among the rest.</summary>
    private void ScanField()
    {
        var ff = FarmFields.Instance;
        if (ff == null || ff.Fields.Count == 0) return;
        ShowField(ff.Fields[nextField++ % ff.Fields.Count]);
    }

    public void ShowField(FarmField f)
    {
        if (f == null || f.IsJob) return;
        var sown = new List<int>(); float most = 0f;
        for (int i = 0; i < f.ground.Length; i++)
        {
            if (f.ground[i] != (byte)Ground.Sown || f.crop[i] == 0 || f.Has(i, CellFlags.Withered)) continue;
            sown.Add(i); most = Mathf.Max(most, f.Get(FieldLayer.Growth, i));
        }
        string key = FieldKey(f);
        if (!NetSession.IsClient && sown.Count > 0)
        {
            if (most < 0.5f) Forget(key);   // a new planting
            else if (!kinds.ContainsKey(key)) { int k = RollNow(f.pest == "" ? 1f : 0.3f); Set(key, k); celebrated.Remove(key); if (k >= 0) Sparkle(k, FcText.CropName(f.plantedCrop)); }
        }
        int kind = Kind(key);
        marks.TryGetValue(key, out var mark);
        if (mark != null && (kind < 0 || sown.Count == 0 || mark.name != "Rare " + ComeBackRules.Rare[Mathf.Max(0, kind)])) { Destroy(mark); marks.Remove(key); mark = null; }
        if (kind < 0 || sown.Count == 0 || mark != null) return;
        mark = new GameObject("Rare " + ComeBackRules.Rare[kind]);
        marks[key] = mark;
        for (int n = 0; n < Mathf.Min(8, sown.Count); n++)
        {
            Vector3 at = f.CellCenter(sown[(n * sown.Count / 8 + n * 7) % sown.Count]);
            var holder = new GameObject("Rare plant").transform; holder.SetParent(mark.transform, false); holder.position = at;
            var go = CropVisuals.Spawn(f.plantedCrop, 1f, holder, 0.7f, 0.9f);
            holder.localScale = Vector3.one * (kind == FruitLook.Giant ? 1.7f : 1.15f);
            if (go != null) FruitLook.Apply(go, kind);
            for (int i = 0; i < 3; i++) Glint(mark.transform, at + new Vector3(Off(n * 3 + i, 1) * 0.5f, 0.5f + i * 0.25f, Off(n * 3 + i, 3) * 0.5f), kind);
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

    private readonly HashSet<string> celebrated = new HashSet<string>();

    private void OnField(FarmField f, string crop, float kg)
    {
        if (NetSession.IsClient || f == null) return;
        int k = Kind(f);
        if (k >= 0) Pay(k, kg, crop, celebrated.Add(FieldKey(f)));   // every pass of the harvest pays, one card
    }

    /// <summary>The bonus on top of the ordinary harvest: (price factor - 1) of what it is worth.</summary>
    public int Pay(int kind, float kg, string good, bool card = true)
    {
        var eco = EconomyManager.Instance;
        var g = eco != null ? eco.Good(good) : null;
        if (g == null) return 0;
        int sar = Mathf.Max(1, Mathf.RoundToInt(kg * g.price * (ComeBackRules.RareMult[kind] - 1f)));
        using (Ledger.As(Ledger.Sales)) eco.AddMoney(sar);
        if (card) { Celebrate(kind, sar); NetWorld.Event("rare", kind + " " + sar); }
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
