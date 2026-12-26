using System;
using System.Collections.Generic;
using UnityEngine;

public enum FishState { Idle, Waiting, Bite }

/// <summary>
/// Farm reservoir fishing. E at the water casts; after a random wait the bobber dips (HUD + alert) and E within the
/// bite window reels the fish in. Species, weights, seasons and time-of-day rules come from Resources/Data/fish.json;
/// rods and bait (shop page "Fishing") raise the catch chance, the shrimp bait + carbon rod reach the coast fish
/// (hamour, najil). Caught fish go to farm storage as market goods (fish_*), so the truck sells them.
/// </summary>
[MazraaSystem(60)]
public class FishingManager : MonoBehaviour
{
    public static FishingManager Instance;
    public const float PondRadius = 7f;

    public FishFile Data { get; private set; }
    public FishState State { get; private set; }
    public float Timer { get; private set; }
    public int RodLevel { get; private set; }
    public int CaughtTotal { get; private set; }
    public FishSpecies LastCatch { get; private set; }
    public float LastKg { get; private set; }
    public Transform Pond { get; private set; }

    private readonly Dictionary<string, int> baits = new Dictionary<string, int>();
    private FishBait castBait;
    private FishSpecies hooked;
    private Transform bobber;
    private float waterY;

    private void Awake()
    {
        Instance = this;
        Data = LoadData();
        Load();
        RegisterShop();
    }

    public static FishFile LoadData()
    {
        FishFile f = null;
        var json = Resources.Load<TextAsset>("Data/fish");
        try { if (json != null) f = JsonUtility.FromJson<FishFile>(json.text); }
        catch (Exception e) { Debug.LogError("[Fishing] Invalid fish.json: " + e.Message); }
        if (f == null) f = new FishFile();
        if (f.species == null || f.species.Length == 0)
            f.species = new[] { new FishSpecies { id = "tilapia", good = "fish_tilapia", nameEn = "Tilapia", nameAr = "بلطي", minKg = 0.3f, maxKg = 1.2f } };
        if (f.rods == null) f.rods = new FishRod[0];
        if (f.baits == null) f.baits = new FishBait[0];
        if (f.tank == null) f.tank = new FishTankDef();
        for (int i = 0; i < f.rods.Length; i++) f.rods[i].priceId = "rod." + i;
        for (int i = 0; i < f.baits.Length; i++) f.baits[i].priceId = "bait." + i;
        Prices.Bind("rods", f.rods, r => r.price, (r, v) => r.price = Mathf.RoundToInt(v), r => r.priceId);
        Prices.Bind("baits", f.baits, b => b.price, (b, v) => b.price = Mathf.RoundToInt(v), b => b.priceId);
        Prices.Bind("fingerling", new[] { f.tank }, t => t.fingerlingPrice, (t, v) => t.fingerlingPrice = Mathf.RoundToInt(v), t => "fingerling");
        return f;
    }

    private void Start()
    {
        BuildPond(FishSite.At("FishPondSpot", 22f, -18f), FishSite.Facing());
        if (!HudLines.Status.Contains(HudLine)) HudLines.Status.Add(HudLine);
        HudLines.Now(HudLine, 100);
        GameEvents.NewGameStarted += ResetAll;
    }

    private void OnDestroy()
    {
        GameEvents.NewGameStarted -= ResetAll;
        if (Instance == this) Instance = null;
    }

    // ---------------- gear ----------------

    public FishRod Rod => Data.rods == null ? null : Array.Find(Data.rods, r => r.level == RodLevel);
    /// <summary>A rod made by hand (Crafting) counts like the bought one of its level.</summary>
    public void GiveRod(int level) { if (level <= RodLevel) return; RodLevel = level; Save(); }
    public int Bait(string id) => baits.TryGetValue(id, out var n) ? n : 0;

    /// <summary>Best bait the player has (highest bonus), or null.</summary>
    public FishBait BestBait()
    {
        FishBait best = null;
        foreach (var b in Data.baits) if (Bait(b.id) > 0 && (best == null || b.chanceBonus > best.chanceBonus)) best = b;
        return best;
    }

    private void RegisterShop()
    {
        foreach (var rod in Data.rods)
        {
            var r = rod;
            ShopCatalog.Register(new ShopEntry
            {
                id = r.id, category = "Fishing",
                name = () => FishRules.Name(r.nameEn, r.nameAr),
                detail = () => Instance != null && Instance.RodLevel >= r.level ? "(" + FishText.Raw("Owned") + ")" : "",
                price = () => r.price,
                blockReason = () => Instance != null && Instance.RodLevel >= r.level ? "Already owned" : null,
                onBought = () => { if (Instance != null) { Instance.RodLevel = Mathf.Max(Instance.RodLevel, r.level); Instance.Save(); } }
            });
        }
        foreach (var bait in Data.baits)
        {
            var b = bait;
            ShopCatalog.Register(new ShopEntry
            {
                id = b.id, category = "Fishing",
                name = () => FishRules.Name(b.nameEn, b.nameAr),
                detail = () => Instance != null ? "(" + Instance.Bait(b.id) + ")" : "",
                price = () => b.price,
                onBought = () => { if (Instance != null) { Instance.baits[b.id] = Instance.Bait(b.id) + b.count; Instance.Save(); } }
            });
        }
    }

    // ---------------- casting minigame ----------------

    /// <summary>E at the water: cast / reel in. Returns the localized message (also shown as an alert).</summary>
    public string Use()
    {
        string msg;
        if (State == FishState.Idle) msg = Cast();
        else if (State == FishState.Waiting) { msg = FishText.T("Too early - the fish got away"); EndCast(); }
        else msg = Reel();
        if (!string.IsNullOrEmpty(msg) && UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(msg);
        return msg;
    }

    private string Cast()
    {
        castBait = BestBait();
        string tag = castBait != null ? castBait.tag : "";
        if (FishRules.Eligible(Data, FishRules.SeasonNow(), FishRules.Band(FishRules.Hour()), RodLevel, tag).Count == 0)
            return FishText.T("Nothing is biting right now - try another time of day");
        if (castBait != null) { baits[castBait.id] = Bait(castBait.id) - 1; Save(); }
        State = FishState.Waiting;
        Timer = UnityEngine.Random.Range(Data.waitMin, Data.waitMax) * (castBait != null ? Mathf.Max(0.2f, castBait.waitFactor) : 1f);
        hooked = null;
        ShowBobber(true);
        return FishText.T("Line cast - wait for the bobber to dip, then press E");
    }

    private string Reel()
    {
        var fish = hooked;
        float chance = FishRules.CatchChance(Data, Rod, castBait);
        EndCast();
        if (fish == null || UnityEngine.Random.value > chance) return FishText.T("It slipped off the hook");
        float kg = Mathf.Round(UnityEngine.Random.Range(fish.minKg, fish.maxKg) * 10f) / 10f;
        kg = Mathf.Max(0.1f, kg);
        var eco = EconomyManager.Instance;
        if (eco != null) eco.AddGood(fish.good, kg);
        LastCatch = fish; LastKg = kg;
        CaughtTotal++;
        Save();
        GameEvents.RaiseCustom("catchFish", 1f);
        GameEvents.RaiseCustom("catchFishKg", kg);
        if (fish.coast) GameEvents.RaiseCustom("catchCoastFish", 1f);
        if (AudioManager.Instance != null) AudioManager.Instance.PlayHarvest();
        return Loc.Display(FishText.Raw("You caught a fish") + ": " + FishRules.Name(fish) + " " + kg.ToString("F1") + " " + FishText.Raw("kg"));
    }

    private void EndCast()
    {
        State = FishState.Idle; Timer = 0f; hooked = null;
        ShowBobber(false);
    }

    private void Update()
    {
        if (State == FishState.Waiting)
        {
            Timer -= Time.deltaTime;
            if (Timer <= 0f)
            {
                string tag = castBait != null ? castBait.tag : "";
                hooked = FishRules.Pick(FishRules.Eligible(Data, FishRules.SeasonNow(), FishRules.Band(FishRules.Hour()), RodLevel, tag), UnityEngine.Random.value);
                if (hooked == null) { EndCast(); return; }
                State = FishState.Bite;
                Timer = FishRules.Window(Data, Rod);
                if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(FishText.T("BITE! Press E to reel in"));
                if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX();
            }
        }
        else if (State == FishState.Bite)
        {
            Timer -= Time.deltaTime;
            if (Timer <= 0f)
            {
                EndCast();
                if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(FishText.T("Too slow - the fish got away"));
            }
        }
        if (bobber != null && bobber.gameObject.activeSelf)
        {
            float t = Time.time;
            float y = State == FishState.Bite ? -0.16f + Mathf.Sin(t * 22f) * 0.05f : Mathf.Sin(t * 2.5f) * 0.03f;
            var p = bobber.localPosition; p.y = waterY + y; bobber.localPosition = p;
        }
    }

    private string Prompt()
    {
        if (State == FishState.Bite) return FishText.T("[E] BITE! Reel in now!");
        if (State == FishState.Waiting) return FishText.T("Waiting for a bite... ([E] reel in)");
        var bait = BestBait();
        string gear = bait != null ? FishRules.Name(bait.nameEn, bait.nameAr) + " " + Bait(bait.id) : FishText.Raw("no bait");
        return Loc.Display(FishText.Raw("[E] Cast line") + " (" + gear + ")");
    }

    private static string HudLine()
    {
        var f = Instance;
        if (f == null || f.State == FishState.Idle) return null;
        if (f.State == FishState.Bite) return "<color=#FF6B4A>" + FishText.T("BITE! Press E to reel in") + "</color>";
        return FishText.T("Fishing: waiting for a bite...");
    }

    // ---------------- world ----------------

    /// <summary>Top of the reservoir water above the root (the bobber floats here).</summary>
    public const float WaterTop = 0.24f;
    /// <summary>The water renderer of the reservoir (tests / diagnostics).</summary>
    public Renderer WaterRenderer { get; private set; }

    private void BuildPond(Vector3 pos, Quaternion rot)
    {
        // The ground under a 14 m pond is rarely flat (dunes, slopes): the old 4 cm water slab sat at the centre's height
        // and was buried wherever the ground rose. Sit the reservoir on the highest ground under it and run its stone
        // basin wall down to the lowest point, so the water is always above the terrain and never floats.
        float lo = pos.y, hi = pos.y;
        for (int ring = 1; ring <= 2; ring++)
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI / 8f;
                Vector3 q = pos + rot * new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * ((PondRadius + 1.2f) * ring * 0.5f);
                var t = Terrain.activeTerrain;   // terrain first: a raycast can land on a nearby building or fence
                float gy = t != null ? t.SampleHeight(q) + t.transform.position.y : Build.GroundY(q);
                if (float.IsNaN(gy) || float.IsInfinity(gy) || Mathf.Abs(gy - pos.y) > 20f) continue;
                lo = Mathf.Min(lo, gy); hi = Mathf.Max(hi, gy);
            }
        float lift = Mathf.Clamp(hi - pos.y, 0f, 2.5f);
        var root = new GameObject("Fish Reservoir");
        root.transform.SetPositionAndRotation(pos + Vector3.up * lift, rot);
        Pond = root.transform;
        float bottom = (lo - pos.y) - lift - 0.25f;   // local y of the lowest ground, a little below it
        var sand = Build.Mat(new Color(0.82f, 0.71f, 0.5f), 0.1f);
        var stone = Build.Mat(new Color(0.62f, 0.58f, 0.52f), 0.2f);
        var floor = Build.Mat(new Color(0.07f, 0.16f, 0.15f), 0.3f);
        var water = MaxLook.TintedWater(MaxLook.StillWaterColor);   // HDRP/Lit transparent, blue-green, alpha 0.8
        var reed = Build.Mat(new Color(0.35f, 0.55f, 0.22f), 0.1f);
        var wood = Build.Mat(new Color(0.5f, 0.34f, 0.2f), 0.15f);
        float d = PondRadius * 2f;
        System.Func<float, float, Vector3> span = (y0, y1) => new Vector3(0f, (y0 + y1) * 0.5f, 0f);
        Build.Part(PrimitiveType.Cylinder, root.transform, span(bottom, 0.06f), new Vector3(d + 2.4f, (0.06f - bottom) * 0.5f, d + 2.4f), sand, "Bank");
        Build.Part(PrimitiveType.Cylinder, root.transform, span(bottom, 0.12f), new Vector3(d + 0.6f, (0.12f - bottom) * 0.5f, d + 0.6f), stone, "Rim");
        // dark basin floor seen through the water (depth), then the coping stones that hold the water in
        Build.Part(PrimitiveType.Cylinder, root.transform, span(0.1f, 0.13f), new Vector3(d - 0.2f, 0.015f, d - 0.2f), floor, "Basin floor");
        for (int i = 0; i < 28; i++)
        {
            float a = i * Mathf.PI * 2f / 28f;
            var c = Build.Part(PrimitiveType.Cube, root.transform, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (PondRadius + 0.16f) + new Vector3(0f, 0.21f, 0f),
                new Vector3(0.34f, 0.2f, PondRadius * 2f * Mathf.PI / 28f + 0.06f), stone, "Coping", new Vector3(0f, -a * Mathf.Rad2Deg, 0f));
            c.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // The water is the interactable: look at it from the bank and press E.
        var spot = FishSpot.Create("Reservoir Water", root.transform, Vector3.zero, new Vector3(0, 0.3f, 0), new Vector3(d * 0.9f, 0.6f, d * 0.9f), Prompt, () => Use());
        var w = Build.Part(PrimitiveType.Cylinder, spot.transform, span(0.14f, WaterTop), new Vector3(d, (WaterTop - 0.14f) * 0.5f, d), water, "Water");
        WaterRenderer = w.GetComponent<Renderer>();
        WaterRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // see-through water casts no shadow on its own floor
        FishSite.SetLayer(spot.gameObject, 7);

        for (int i = 0; i < 14; i++)
        {
            float a = i * 0.45f + (i % 3) * 0.2f;
            var p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (PondRadius + 0.5f);
            Build.Part(PrimitiveType.Cylinder, root.transform, p + new Vector3(0, 0.55f, 0), new Vector3(0.06f, 0.55f + (i % 4) * 0.1f, 0.06f), reed, "Reed");
        }
        // Small jetty on the farm side.
        for (int i = 0; i < 5; i++)
            Build.Part(PrimitiveType.Cube, root.transform, new Vector3(0, 0.3f, -PondRadius - 0.6f + i * 0.55f), new Vector3(1.4f, 0.08f, 0.45f), wood, "Jetty plank");
        Build.Part(PrimitiveType.Cube, root.transform, new Vector3(0.9f, 0.7f, -PondRadius - 1.4f), new Vector3(0.12f, 1.4f, 0.12f), wood, "Sign post");
        string label = "Farm reservoir";
        Build.Label(root.transform, new Vector3(0, 3f, 0), label, 3f, Color.white);

        bobber = new GameObject("Bobber").transform;
        bobber.SetParent(root.transform, false);
        waterY = WaterTop + 0.01f;
        bobber.localPosition = new Vector3(0, waterY, 0);
        Build.Part(PrimitiveType.Sphere, bobber, Vector3.zero, Vector3.one * 0.18f, Build.Mat(new Color(0.9f, 0.12f, 0.1f), 0.6f), "Float");
        Build.Part(PrimitiveType.Sphere, bobber, new Vector3(0, 0.07f, 0), Vector3.one * 0.1f, Build.Mat(Color.white, 0.6f), "Float top");
        bobber.gameObject.SetActive(false);
    }

    private void ShowBobber(bool on)
    {
        if (bobber == null) return;
        if (on)
        {
            Vector2 c = UnityEngine.Random.insideUnitCircle * PondRadius * 0.5f;
            bobber.localPosition = new Vector3(c.x, waterY, c.y);
        }
        bobber.gameObject.SetActive(on);
    }

    // ---------------- save ----------------

    private void Load()
    {
        RodLevel = SaveData.GetInt("mazraa.fish.rod", 0);
        CaughtTotal = SaveData.GetInt("mazraa.fish.caught", 0);
        foreach (var b in Data.baits) baits[b.id] = SaveData.GetInt("mazraa.fish.bait." + b.id, 0);
    }

    private void Save()
    {
        SaveData.SetInt("mazraa.fish.rod", RodLevel);
        SaveData.SetInt("mazraa.fish.caught", CaughtTotal);
        foreach (var kv in baits) SaveData.SetInt("mazraa.fish.bait." + kv.Key, kv.Value);
        SaveData.Save();
    }

    public void ResetAll()
    {
        RodLevel = 0; CaughtTotal = 0; LastCatch = null; LastKg = 0f;
        foreach (var b in Data.baits) baits[b.id] = 0;
        EndCast();
        Save();
    }
}
