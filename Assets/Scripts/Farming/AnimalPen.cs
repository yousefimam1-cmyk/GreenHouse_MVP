using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fenced pen with a barn. Animals need feed (bought in the shop), water (fill the trough, the well must run)
/// and a clean pen (clean at the barn door). Good care raises productivity and health; neglect for a whole day
/// makes them sick. Collect products at the crate. Each animal also has its own needs, health, genetics and breeding
/// (HerdManager): production is scaled by the herd's productivity, and births come from HerdManager's pregnancies.
/// </summary>
public class AnimalPen : MonoBehaviour
{
    public static AnimalPen Instance;
    public Vector2 size = new Vector2(18f, 12f);

    private readonly List<FarmAnimal> animals = new List<FarmAnimal>();
    private readonly Dictionary<string, float> timers = new Dictionary<string, float>();
    private readonly Dictionary<string, float> waiting = new Dictionary<string, float>();

    public float WaterLevel { get; private set; }   // 0..1
    public float Cleanliness { get; private set; }  // 0..1
    public float Health { get; private set; }       // 0..1
    private float hungryTime, thirstyTime;

    // ------------------------------------------------------------------ the herd: who goes where (HerdSim, pen space)
    /// <summary>Herd logic of the pen: fence, barn, troughs, feeding places and everyone in it.</summary>
    public HerdSim Herd { get { if (herd == null) BuildHerd(); return herd; } }
    private HerdSim herd;
    private float farOwed; private Vector3 playerLast; private bool playerSeen;
    /// <summary>The player walks around with hay: animals come closer.</summary>
    public bool PlayerHasFeed { get; private set; }

    private void BuildHerd()
    {
        herd = new HerdSim(17) { Half = new Vector2(size.x * 0.5f, size.y * 0.5f), RestPlace = new Vector3(-2f, 0f, 1.6f), RestRadius = 3.6f };
        float hx = size.x * 0.5f, hz = size.y * 0.5f;
        herd.Blocks.Add(new Vector4(hx - 6.5f, -hz, hx, -hz + 5.8f));                     // barn
        herd.Blocks.Add(new Vector4(-1.5f, -hz + 0.85f, 1.5f, -hz + 1.55f));               // hay trough
        herd.Blocks.Add(new Vector4(-hx + 1.1f, -1.2f, -hx + 1.9f, 1.2f));                 // water trough
        foreach (float x in new[] { -1.05f, 0f, 1.05f }) herd.Spots.Add(new HerdSpot { pos = new Vector3(x, 0f, -hz + 1.45f), heading = 180f, height = 0.52f });
        foreach (float z in new[] { -0.95f, 0f, 0.95f }) herd.Spots.Add(new HerdSpot { pos = new Vector3(-hx + 1.8f, 0f, z), heading = -90f, height = 0.56f, water = true });
    }

    public HerdAgent Join(FarmAnimal a)
    {
        var sp = AnimalSpecies.Get(a.animalId) ?? AnimalSpecies.Get("sheep");
        Vector3 p = transform.InverseTransformPoint(a.transform.position); p.y = 0f;
        return Herd.Add(sp, ++joined, p);
    }
    private int joined;
    public void Leave(FarmAnimal a) { if (herd != null && a != null) herd.Remove(a.Agent); }

    private void RunHerd(float dt)
    {
        if (animals.Count == 0 || dt <= 0f) return;
        var h = Herd; var clock = WorldClock.Instance;
        h.HasFeed = HasFeed; h.HasWater = WaterLevel > 0.05f;
        if (clock != null) { h.Hour = (6f + clock.DayProgress * 24f) % 24f; h.DaySeconds = clock.secondsPerDay; h.Heat = Husbandry.HeatLoad(clock.Season, clock.Weather); }
        h.Threats.Clear();
        var veh = Vehicle.Current; var p = veh != null ? veh.transform : CozyFx.Player;
        float dist = 1e6f;
        if (p != null)
        {
            Vector3 at = transform.InverseTransformPoint(p.position); at.y = 0f; dist = at.magnitude;
            Vector3 v = playerSeen ? (at - playerLast) / dt : Vector3.zero; if (v.magnitude > 40f) v = Vector3.zero;
            playerLast = at; playerSeen = true;
            var life = PlayerLife.Instance; PlayerHasFeed = veh == null && life != null && life.Carried != null && life.Carried.kind == "hay_bale";
            if (dist < 45f && !(veh == null && AnimalRide.Riding)) h.Threats.Add(new HerdThreat { pos = at, velocity = v, vehicle = veh != null, feedInHand = PlayerHasFeed, size = veh != null ? 2f : 0.3f });
        }
        // nobody near: the same life in coarser steps
        if (dist > 90f) { farOwed += dt; if (farOwed < 0.2f) return; dt = farOwed; farOwed = 0f; }
        while (dt > 0f) { float s = Mathf.Min(dt, 0.1f); h.Step(s); dt -= s; }
    }

    public bool HasFeed => EconomyManager.Instance != null && EconomyManager.Instance.Feed > 0.01f;
    public IReadOnlyDictionary<string, float> Waiting => waiting;
    public IReadOnlyList<FarmAnimal> Animals => animals;
    public int AnimalCount { get { var e = EconomyManager.Instance; int n = 0; if (e != null) foreach (var a in e.Data.animals) n += e.Owned(a.id); return n; } }

    /// <summary>Production multiplier from care (0.1 .. 1.2).</summary>
    public float Productivity => Mathf.Clamp((WaterLevel > 0.02f ? 1f : 0.25f) * (0.5f + 0.5f * Cleanliness) * (0.3f + 0.9f * Health), 0.1f, 1.2f);

    private void Awake()
    {
        Instance = this;
        WaterLevel = SaveData.GetFloat("mazraa.pen.water", 0.6f);
        Cleanliness = SaveData.GetFloat("mazraa.pen.clean", 1f);
        Health = SaveData.GetFloat("mazraa.pen.health", 1f);
    }

    private void Start()
    {
        SyncAnimals();
        GameEvents.UpgradeBought += OnBought;
        GameEvents.PurchaseUndone += OnUndone;
        WorldClock.DayStarted += OnNewDay;
        WorldClock.TimeSkipped += OnTimeSkipped;
        InvokeRepeating(nameof(SaveState), 5f, 5f);
    }

    private void OnDestroy()
    {
        GameEvents.UpgradeBought -= OnBought;
        GameEvents.PurchaseUndone -= OnUndone;
        WorldClock.DayStarted -= OnNewDay;
        WorldClock.TimeSkipped -= OnTimeSkipped;
    }

    private void OnBought(string id) => SyncAnimals();
    // the animal walks out with the refund (HerdManager takes out the right body when there are herd records)
    private void OnUndone(string id, int refund) { if (HerdManager.Instance == null) SyncAnimals(); }

    public Vector3 RandomPoint()
    {
        Vector3 local = Vector3.zero;
        for (int i = 0; i < 10; i++)
        {
            local = new Vector3(Random.Range(-size.x * 0.42f, size.x * 0.42f), 0, Random.Range(-size.y * 0.42f, size.y * 0.42f));
            // Keep out of the barn (back right corner, about 6 x 5.5 m).
            bool inBarn = local.x > size.x / 2f - 6.5f && local.z < -size.y / 2f + 5.8f;
            if (!inBarn) break;
        }
        return Build.OnGround(transform.TransformPoint(local));
    }

    /// <summary>Match the animals walking in the pen to the number owned (adds newborns small, removes sold ones).</summary>
    public void SyncAnimals(bool newborn = false)
    {
        var eco = EconomyManager.Instance;
        if (eco == null) return;
        animals.RemoveAll(a => a == null);
        foreach (var def in eco.Data.animals)
        {
            var mine = animals.FindAll(a => a.animalId == def.id);
            for (int i = mine.Count - 1; i >= eco.Owned(def.id) && i >= 0; i--) { animals.Remove(mine[i]); Destroy(mine[i].gameObject); }
            int have = Mathf.Min(mine.Count, eco.Owned(def.id));
            for (int i = have; i < eco.Owned(def.id); i++)
            {
                var a = FarmAnimal.Create(def.id, this, RandomPoint());
                if (newborn) a.MakeBaby();
                animals.Add(a);
            }
        }
    }

    /// <summary>Take one animal's body out of the pen (sold or died) before the owned count drops.</summary>
    public void RemoveVisual(int uid, string species)
    {
        var a = animals.Find(x => x != null && x.uid == uid && uid != 0) ?? animals.FindLast(x => x != null && x.animalId == species);
        if (a == null) return;
        animals.Remove(a);
        Destroy(a.gameObject);
    }

    private void Update() { Step(Time.deltaTime); RunHerd(Mathf.Min(Time.deltaTime, 0.5f)); }

    private void OnTimeSkipped(float seconds) { for (float t = 0f; t < seconds; t += 5f) Step(Mathf.Min(5f, seconds - t)); }

    private void Step(float dt)
    {
        var eco = EconomyManager.Instance;
        if (eco == null || AnimalCount == 0) return;
        float day = WorldClock.Instance != null ? WorldClock.Instance.secondsPerDay : 360f;

        // Needs decay over roughly one in-game day.
        WaterLevel = Mathf.Max(0f, WaterLevel - dt / day * (0.6f + AnimalCount * 0.05f) * FarmModifiers.PenWaterUse);
        if (WorldClock.Instance != null && WorldClock.Instance.Weather == Weather.Rain) WaterLevel = Mathf.Min(1f, WaterLevel + dt / day);
        Cleanliness = Mathf.Max(0f, Cleanliness - dt / day * (0.3f + AnimalCount * 0.04f));
        hungryTime = HasFeed ? 0f : hungryTime + dt;
        thirstyTime = WaterLevel > 0.02f ? 0f : thirstyTime + dt;
        bool neglected = hungryTime > day * 0.5f || thirstyTime > day * 0.5f || Cleanliness < 0.1f;
        Health = Mathf.Clamp01(Health + dt / day * (neglected ? -0.8f : 0.5f));

        foreach (var def in eco.Data.animals)
        {
            int count = eco.Owned(def.id);
            if (count == 0) continue;
            float herd = HerdManager.Instance != null ? HerdManager.Instance.ProductionFactor(def.id) : 1f;
            float t = (timers.TryGetValue(def.id, out var v) ? v : 0f) + dt * Productivity * herd;
            if (t >= def.interval * WorldClock.DayScale)
            {
                t = 0f;
                if (eco.ConsumeFeed(def.feedPerCycle * count))
                    waiting[def.id] = (waiting.TryGetValue(def.id, out var w) ? w : 0f) + def.amount * count;
            }
            timers[def.id] = t;
        }
    }

    // Breeding: a well-cared-for pair has a chance to have young each morning (HerdManager does real pregnancies when present).
    private void OnNewDay(int day)
    {
        var eco = EconomyManager.Instance;
        if (eco == null || Productivity < 0.8f || HerdManager.Instance != null) return;
        foreach (var def in eco.Data.animals)
        {
            int n = eco.Owned(def.id);
            if (n >= 2 && n < def.max && Random.value < 0.35f)
            {
                eco.AddAnimal(def.id);
                SyncAnimals(true);
                if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(Loc.Display(Loc.Raw("A new animal was born") + ": " + EconomyManager.AnimalName(def)));
                GameEvents.RaiseAnimalBorn(def.id);
            }
        }
    }

    public string FillWater()
    {
        if (!WellIsRunning()) return Loc.T("Start the well first to get water");
        WaterLevel = 1f; SaveState();
        return Loc.T("Water trough filled");
    }

    /// <summary>Pour water into the trough (watering can, no well needed); negative = animals drinking.</summary>
    public void AddWater(float amount) { WaterLevel = Mathf.Clamp01(WaterLevel + amount); }

    /// <summary>Muck out part of the pen with the shovel.</summary>
    public void CleanPartly(float amount)
    {
        Cleanliness = Mathf.Clamp01(Cleanliness + Mathf.Max(0f, amount));
        if (Cleanliness >= 0.999f) GameEvents.RaisePenCleaned();
    }

    /// <summary>True when the world point lies inside the fence.</summary>
    public bool Contains(Vector3 world)
    {
        Vector3 l = transform.InverseTransformPoint(world);
        return Mathf.Abs(l.x) <= size.x * 0.5f && Mathf.Abs(l.z) <= size.y * 0.5f;
    }

    public string Clean()
    {
        Cleanliness = 1f; SaveState();
        GameEvents.RaisePenCleaned();
        return Loc.T("Pen cleaned");
    }

    private static bool WellIsRunning()
    {
        var wells = FindObjectsByType<WellController>(FindObjectsSortMode.None);
        if (wells.Length == 0) return true;
        foreach (var w in wells) if (w.IsRunning) return true;
        return false;
    }

    public string StatusLine()
    {
        string health = Health > 0.7f ? Loc.Raw("Healthy") : Health > 0.35f ? Loc.Raw("Weak") : Loc.Raw("Sick");
        return Loc.Display(Loc.Raw("Animals") + " " + AnimalCount + ": " + Loc.Raw("Water") + " " + Mathf.RoundToInt(WaterLevel * 100f) + "% - " +
            Loc.Raw("Clean") + " " + Mathf.RoundToInt(Cleanliness * 100f) + "% - " + health + (HasFeed ? "" : " - " + Loc.Raw("No feed")));
    }

    private void SaveState()
    {
        SaveData.SetFloat("mazraa.pen.water", WaterLevel);
        SaveData.SetFloat("mazraa.pen.clean", Cleanliness);
        SaveData.SetFloat("mazraa.pen.health", Health);
        SaveData.Save();
    }

    public void ResetPen()
    {
        foreach (var a in animals) if (a != null) Destroy(a.gameObject);
        animals.Clear(); timers.Clear(); waiting.Clear();
        WaterLevel = 0.6f; Cleanliness = 1f; Health = 1f;
        SaveState();
    }

    /// <summary>Move all waiting products into farm storage. Returns a localized summary.</summary>
    public string Collect()
    {
        var eco = EconomyManager.Instance;
        if (eco == null) return "";
        var parts = new List<string>();
        foreach (var def in eco.Data.animals)
        {
            if (!waiting.TryGetValue(def.id, out var amount) || amount <= 0f) continue;
            eco.AddGood(def.product, amount);
            var g = eco.Good(def.product);
            parts.Add(amount.ToString("F0") + " " + EconomyManager.Unit(g) + " " + EconomyManager.GoodName(g));
            waiting[def.id] = 0f;
        }
        if (parts.Count == 0) return Loc.T(HasFeed ? "Nothing to collect yet" : "No feed - buy feed at the shop");
        GameEvents.RaiseProductsCollected();
        return Loc.Display(Loc.Raw("Collected") + ": " + string.Join(", ", parts));
    }
}
