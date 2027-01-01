using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Game-wide state: harvest totals (saved), language switching, help, and "all beds healthy" goal.
/// Created automatically when a scene loads, so nothing needs to be added to the scene by hand.
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    private const string KgKey = "mazraa.harvestKg";
    private const string CountKey = "mazraa.harvestCount";

    public float TotalHarvestKg { get; private set; }
    public int HarvestCount { get; private set; }
    public IReadOnlyList<GreenhouseManager> Greenhouses => greenhouses;

    public event Action OnStatsChanged;
    /// <summary>kg harvested in one action.</summary>
    public event Action<float> OnHarvest;

    private readonly List<GreenhouseManager> greenhouses = new List<GreenhouseManager>();
    private bool allHealthyAnnounced;
    private GameHUD hud;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null || FindAnyObjectByType<GameManager>() != null) return;
        // Only start in scenes that actually contain the greenhouse game.
        if (FindAnyObjectByType<GreenhouseManager>() == null) return;
        new GameObject("GameManager (auto)").AddComponent<GameManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        FarmPlan.ApplyScene();   // greenhouses, well and the start stand on the site plan before anything asks where the farm is
        TotalHarvestKg = SaveData.GetFloat(KgKey, 0f);
        HarvestCount = SaveData.GetInt(CountKey, 0);
        hud = GetComponent<GameHUD>();
        if (hud == null) hud = gameObject.AddComponent<GameHUD>();
        if (GetComponent<ScenarioManager>() == null) gameObject.AddComponent<ScenarioManager>();
        if (GetComponent<EconomyManager>() == null) gameObject.AddComponent<EconomyManager>();
        if (GetComponent<MissionManager>() == null) gameObject.AddComponent<MissionManager>();
        if (GetComponent<VehicleSpawner>() == null) gameObject.AddComponent<VehicleSpawner>();
        if (GetComponent<GraphicsEnhancer>() == null) gameObject.AddComponent<GraphicsEnhancer>();
        if (GetComponent<FeedbackFX>() == null) gameObject.AddComponent<FeedbackFX>();
        if (GetComponent<ShopUI>() == null) gameObject.AddComponent<ShopUI>();
        if (GetComponent<WorldClock>() == null) gameObject.AddComponent<WorldClock>();
        if (GetComponent<FarmFields>() == null) gameObject.AddComponent<FarmFields>();   // FarmCore fields (replaced FieldManager)
        if (GetComponent<MarketManager>() == null) gameObject.AddComponent<MarketManager>();
        if (GetComponent<ObjectiveMarker>() == null) gameObject.AddComponent<ObjectiveMarker>();
        if (GetComponent<StoryIntro>() == null) gameObject.AddComponent<StoryIntro>();
        if (GetComponent<DayNightCycle>() == null) gameObject.AddComponent<DayNightCycle>();
        if (GetComponent<AmbientLife>() == null) gameObject.AddComponent<AmbientLife>();
        AddFeatureSystems();
    }

    private void Start()
    {
        greenhouses.AddRange(FindObjectsByType<GreenhouseManager>(FindObjectsSortMode.None));
        greenhouses.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        foreach (var gh in greenhouses)
            foreach (var bed in gh.Cropbeds)
                if (bed != null) bed.OnStateChanged += HandleBedStateChanged;

        Loc.LoadSaved();
        InvokeRepeating(nameof(SaveBeds), 10f, 10f);
        WorldClock.TimeSkipped += OnTimeSkipped;
    }

    public void SaveBeds() { foreach (var gh in greenhouses) if (gh != null) foreach (var b in gh.Cropbeds) if (b != null) b.SaveGrowth(); }
    private void OnTimeSkipped(float seconds) { foreach (var gh in greenhouses) if (gh != null) foreach (var b in gh.Cropbeds) if (b != null) b.Skip(seconds); }

    private void OnDestroy()
    {
        WorldClock.TimeSkipped -= OnTimeSkipped;
        foreach (var gh in greenhouses)
            if (gh != null)
                foreach (var bed in gh.Cropbeds)
                    if (bed != null) bed.OnStateChanged -= HandleBedStateChanged;
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        var kb = Keyboard.current;
        if (kb == null || NetSession.Typing) return;
        if (Vehicle.Current != null) return;   // at the wheel L is the lights and H the horn
        if (kb.lKey.wasPressedThisFrame) Loc.Toggle();
        if (kb.hKey.wasPressedThisFrame) hud.ToggleHelp();
    }

    public void RegisterHarvest(Cropbed bed, float kg)
    {
        TotalHarvestKg += kg;
        HarvestCount++;
        SaveData.SetFloat(KgKey, TotalHarvestKg);
        SaveData.SetInt(CountKey, HarvestCount);
        SaveData.Save();

        if (AudioManager.Instance != null) AudioManager.Instance.PlayHarvest();
        string crop = bed != null && bed.Crop != null ? Loc.CropName(bed.Crop) : (bed != null ? bed.name : "");
        if (UIManager.Instance != null)
            UIManager.Instance.ShowAlertMessage(Loc.T("Harvested {0} kg of {1}", kg.ToString("F0"), crop));
        OnHarvest?.Invoke(kg);
        GameEvents.RaiseHarvested(bed, kg);
        OnStatsChanged?.Invoke();
    }

    /// <summary>Open-field harvest: counts toward totals and missions (the plot already stored the goods).</summary>
    public void RegisterFieldHarvest(float kg)
    {
        TotalHarvestKg += kg;
        HarvestCount++;
        SaveData.SetFloat(KgKey, TotalHarvestKg);
        SaveData.SetInt(CountKey, HarvestCount);
        if (AudioManager.Instance != null) AudioManager.Instance.PlayHarvest();
        OnHarvest?.Invoke(kg);
        GameEvents.RaiseHarvested(null, kg);
        OnStatsChanged?.Invoke();
    }

    /// <summary>Clear saved harvest totals (e.g. from a reset button or the inspector context menu).</summary>
    [ContextMenu("Reset saved progress")]
    public void ResetProgress()
    {
        allHealthyAnnounced = false;
        TotalHarvestKg = 0f;
        HarvestCount = 0;
        SaveData.DeleteKey(KgKey);
        SaveData.DeleteKey(CountKey);
        foreach (var gh in greenhouses) if (gh != null) gh.ResetForNewFarm();
        foreach (var w in FindObjectsByType<WellController>(FindObjectsSortMode.None)) w.StopWell();
        SaveBeds();
        SaveData.Save();
        OnStatsChanged?.Invoke();
    }

    private void HandleBedStateChanged(Cropbed bed)
    {
        OnStatsChanged?.Invoke();
        if (allHealthyAnnounced) return;
        int total = 0, healthy = 0;
        foreach (var gh in greenhouses) { total += gh.Cropbeds.Count; healthy += gh.HealthyCount; }
        if (total > 0 && healthy == total)
        {
            allHealthyAnnounced = true;
            if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(Loc.T("All crop beds are healthy!"));
        }
    }

    /// <summary>Adds every MonoBehaviour marked [MazraaSystem] (features added in their own files).</summary>
    private void AddFeatureSystems()
    {
        var found = new System.Collections.Generic.List<(int order, System.Type type)>();
        foreach (var t in typeof(GameManager).Assembly.GetTypes())
        {
            if (t.IsAbstract || !typeof(MonoBehaviour).IsAssignableFrom(t)) continue;
            var attr = (MazraaSystemAttribute)System.Attribute.GetCustomAttribute(t, typeof(MazraaSystemAttribute));
            if (attr != null) found.Add((attr.Order, t));
        }
        found.Sort((x, y) => x.order != y.order ? x.order.CompareTo(y.order) : string.CompareOrdinal(x.type.Name, y.type.Name));
        foreach (var f in found) if (GetComponent(f.type) == null) gameObject.AddComponent(f.type);
    }
}
