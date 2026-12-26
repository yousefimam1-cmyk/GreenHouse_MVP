using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class GreenhouseState
{
    public float water;
    public float nutrients;
    public float energy;
    public float climate;
    public float health;
    public float yieldProjection;
}

public class GreenhouseManager : MonoBehaviour
{
    public ConfigurationData configurationData;
    public GreenhouseState currentState;
    public Module[] modules;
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

    private static readonly ModuleType[] RequiredModules =
        { ModuleType.Irrigation, ModuleType.Nutrient, ModuleType.Energy, ModuleType.ClimateControl };

    private void Awake()
    {
        GreenHouseHelper.Initialize(configurationData);
        if (configurationData == null) configurationData = GreenHouseHelper.Config;
        PrepareModules();
        GatherCropbeds();
        GreenhouseShell.Raise(this);
    }

    private void Start()
    {
        if (randomizeModules)
            RandomizeModules();
        else
            OptimizeAllModules();
        // an untuned greenhouse keeps the values it started with (every load rolled new ones: a broken bed was fine after loading, or the other way round)
        string was = SaveData.GetString(ValuesKey, "");
        if (randomizeModules) { if (was.Length > 0) SetModules(was); else StoreModules(); }
        // modules the player tuned stay tuned after a restart
        foreach (ModuleType t in System.Enum.GetValues(typeof(ModuleType))) if (SaveData.GetInt(TunedKey(t), 0) == 1) SetOptimized(t);
        RefreshCurrentState();
        CalculateCropbeds();
    }

    private string ValuesKey => "mazraa.gh." + name + ".values";
    private void StoreModules() { SaveData.SetString(ValuesKey, CaptureModules()); SaveData.Save(); }

    private string TunedKey(ModuleType t) => "mazraa.gh." + name + "." + t;

    /// <summary>The player tuned something here (the first greenhouse is healthy from the start: that alone is no achievement).</summary>
    public bool TunedByPlayer { get { foreach (ModuleType t in System.Enum.GetValues(typeof(ModuleType))) if (SaveData.GetInt(TunedKey(t), 0) == 1) return true; return false; } }

    /// <summary>New farm: the greenhouse is as the scene starts it again (untuned where the story asks to tune it).</summary>
    public void ResetForNewFarm()
    {
        foreach (ModuleType t in System.Enum.GetValues(typeof(ModuleType))) SaveData.DeleteKey(TunedKey(t));
        ResetModules(randomizeModules);
        if (randomizeModules) StoreModules();
    }

    /// <summary>
    /// Work on runtime copies of the module assets. The original code wrote random values straight into
    /// the .asset files, so every Play session in the editor permanently changed the project data,
    /// and two greenhouses sharing an asset would overwrite each other. Missing modules are created
    /// so the greenhouse still works if an asset reference is broken.
    /// </summary>
    private void PrepareModules()
    {
        var list = new List<Module>();
        if (modules != null)
            foreach (var m in modules)
                if (m != null) list.Add(Instantiate(m));

        foreach (var type in RequiredModules)
        {
            if (list.Exists(m => m.moduleType == type)) continue;
            var created = ScriptableObject.CreateInstance<Module>();
            created.moduleType = type;
            created.name = type + " (auto)";
            list.Add(created);
            Debug.LogWarning($"[{name}] No {type} module assigned - created a default one.");
        }
        modules = list.ToArray();
    }

    private void RandomizeModules()
    {
        var c = configurationData;
        foreach (var module in modules)
        {
            switch (module.moduleType)
            {
                case ModuleType.Irrigation: module.water = Rand(c.initWaterRandomization); break;
                case ModuleType.Nutrient: module.nutrient = Rand(c.initNutrientRandomization); break;
                case ModuleType.Energy: module.energy = Rand(c.initEnergyRandomization); break;
                case ModuleType.ClimateControl: module.climate = Rand(c.initClimateRandomization); break;
            }
            module.health = Rand(c.initHealthRandomization);
            module.yieldProjection = Rand(c.initYieldRandomization);
        }
    }

    private static float Rand(Vector2 range) => Random.Range(Mathf.Min(range.x, range.y), Mathf.Max(range.x, range.y));

    private void OptimizeAllModules()
    {
        foreach (var type in RequiredModules) SetOptimized(type);
        SetOptimized(ModuleType.Health);
        SetOptimized(ModuleType.YieldProjection);
    }

    public GreenhouseState ComputeTotals()
    {
        var s = new GreenhouseState();
        foreach (var module in modules)
        {
            if (module == null) continue;
            s.water += module.water;
            s.nutrients += module.nutrient;
            s.energy += module.energy;
            s.climate += module.climate;
            s.health += module.health;
            s.yieldProjection += module.yieldProjection;
        }
        return s;
    }

    public void RefreshCurrentState() => currentState = ComputeTotals();

    public bool IsModuleOptimized(ModuleType moduleType)
    {
        if (currentState == null) RefreshCurrentState();
        CropAttributeType attr = ToAttribute(moduleType);
        return GreenHouseHelper.IsValueSatisfied(GetModuleValue(moduleType), attr);
    }

    /// <summary>Raised after the player optimizes a module (used by training scenarios).</summary>
    public event System.Action<GreenhouseManager, ModuleType> OnModuleOptimized;

    /// <summary>Re-roll (or fully optimize) all modules and recalculate the beds. Used by training scenarios.</summary>
    public void ResetModules(bool randomize)
    {
        if (randomize) RandomizeModules(); else OptimizeAllModules();
        RefreshCurrentState();
        foreach (var bed in cropbeds) if (bed != null) bed.ResetGrowth();
        CalculateCropbeds();
    }

    /// <summary>Co-op: every module's values as the host has them (an untuned greenhouse starts with random ones on every machine).</summary>
    public string CaptureModules()
    {
        var c = System.Globalization.CultureInfo.InvariantCulture; var list = new List<string>();
        foreach (var type in RequiredModules)
        {
            var m = GetModule(type);
            if (m != null) list.Add(string.Join(",", new[] { m.water.ToString("0.##", c), m.nutrient.ToString("0.##", c), m.energy.ToString("0.##", c), m.climate.ToString("0.##", c), m.health.ToString("0.##", c), m.yieldProjection.ToString("0.##", c) }));
            else list.Add("");
        }
        return string.Join("/", list.ToArray());
    }

    public void ApplyModules(string text)
    {
        if (string.IsNullOrEmpty(text) || text == CaptureModules()) return;
        SetModules(text);
        RefreshCurrentState();
        CalculateCropbeds();
    }

    private void SetModules(string text)
    {
        var p = text.Split('/'); int i = 0;
        foreach (var type in RequiredModules)
        {
            var m = GetModule(type); var v = i < p.Length ? p[i].Split(',') : new string[0]; i++;
            if (m == null || v.Length != 6) continue;
            m.water = NetText.PF(v[0]); m.nutrient = NetText.PF(v[1]); m.energy = NetText.PF(v[2]); m.climate = NetText.PF(v[3]); m.health = NetText.PF(v[4]); m.yieldProjection = NetText.PF(v[5]);
        }
    }

    /// <summary>Simulate a failure: the module's main value drops to 0.</summary>
    public void BreakModule(ModuleType moduleType)
    {
        Module m = GetModule(moduleType);
        if (m == null) return;
        switch (moduleType)
        {
            case ModuleType.Irrigation: m.water = 0f; break;
            case ModuleType.Nutrient: m.nutrient = 0f; break;
            case ModuleType.Energy: m.energy = 0f; break;
            case ModuleType.ClimateControl: m.climate = 0f; break;
        }
        RefreshCurrentState();
        CalculateCropbeds();
        if (randomizeModules) StoreModules();
    }

    public void OptimizeModule(ModuleType moduleType, bool invokeAction = true)
    {
        SetOptimized(moduleType);
        if (invokeAction)
        {
            SaveData.SetInt(TunedKey(moduleType), 1); SaveData.Save();
            OnModuleOptimized?.Invoke(this, moduleType);
            GameEvents.RaiseModuleOptimized(this, moduleType);
        }
        // Totals must be refreshed BEFORE the beds recalculate (the original order was reversed).
        RefreshCurrentState();
        if (invokeAction)
            CalculateCropbeds();
    }

    private void SetOptimized(ModuleType moduleType)
    {
        var c = configurationData;
        Module m;
        switch (moduleType)
        {
            case ModuleType.Irrigation: if ((m = GetModule(moduleType)) != null) m.water = c.activeWaterRange; break;
            case ModuleType.Nutrient: if ((m = GetModule(moduleType)) != null) m.nutrient = c.activeNutrientsRange; break;
            case ModuleType.Energy: if ((m = GetModule(moduleType)) != null) m.energy = c.activeEnergyRange; break;
            case ModuleType.ClimateControl: if ((m = GetModule(moduleType)) != null) m.climate = c.activeClimateRange; break;
            case ModuleType.Health: SetUniversalAttribute(CropAttributeType.Health); break;
            case ModuleType.YieldProjection: SetUniversalAttribute(CropAttributeType.Yield); break;
        }
    }

    public float GetModuleValue(ModuleType moduleType)
    {
        if (currentState == null) RefreshCurrentState();
        switch (moduleType)
        {
            case ModuleType.Irrigation: return currentState.water;
            case ModuleType.Nutrient: return currentState.nutrients;
            case ModuleType.Energy: return currentState.energy;
            case ModuleType.ClimateControl: return currentState.climate;
            case ModuleType.Health: return currentState.health;
            case ModuleType.YieldProjection: return currentState.yieldProjection;
        }
        return 0f;
    }

    public static CropAttributeType ToAttribute(ModuleType t)
    {
        switch (t)
        {
            case ModuleType.Irrigation: return CropAttributeType.Water;
            case ModuleType.Nutrient: return CropAttributeType.Nutrients;
            case ModuleType.Energy: return CropAttributeType.Energy;
            case ModuleType.ClimateControl: return CropAttributeType.Climate;
            case ModuleType.Health: return CropAttributeType.Health;
            default: return CropAttributeType.Yield;
        }
    }

    private Module GetModule(ModuleType moduleType)
    {
        foreach (var module in modules)
            if (module != null && module.moduleType == moduleType)
                return module;
        return null;
    }

    // Health and yield have no module of their own: split the target evenly across all modules.
    private void SetUniversalAttribute(CropAttributeType attributeType)
    {
        if (modules.Length == 0) return;
        float target = GreenHouseHelper.Threshold(attributeType);
        float share = target / modules.Length;
        foreach (var module in modules)
        {
            if (attributeType == CropAttributeType.Health) module.health = share;
            else module.yieldProjection = share;
        }
    }

    private void GatherCropbeds()
    {
        cropbeds = GetComponentsInChildren<Cropbed>(true);
    }

    private void CalculateCropbeds()
    {
        foreach (var cropbed in cropbeds)
            if (cropbed != null) cropbed.CalculateData();
    }
}
