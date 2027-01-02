using UnityEngine;

/// <summary>
/// The first ten minutes of a new story farm: the tractor waits on the headland with the plough on, and three plots are at
/// three stages: a stubble strip to plough and a ploughed strip to sow (the two halves of field 2) and a field of ripe wheat
/// (field 1). The first goals (Data/Missions/05_start.json) lead over them in that order; when one is done the next implement
/// is hitched for you, then you haul and sell. Only then come the well and the greenhouse.
/// A farm that began without these plots (an old save, free play, another start) has no such goals: its chain stays as it was.
/// </summary>
[MazraaSystem(47)]
public class StartPlots : MonoBehaviour
{
    public const string Key = "mazraa.startplots";
    /// <summary>Switched off by tests that need bare fields.</summary>
    public static bool On = true;
    /// <summary>This farm was started with the three plots.</summary>
    public static bool Active => SaveData.GetInt(Key, 0) == 1;
    public static StartPlots Instance { get; private set; }

    public const string Ripe = "wheat";
    private bool pending; private float wait; private string told = "";
    private Transform spot;

    private void Awake() => Instance = this;
    private void OnDestroy() { if (Instance == this) Instance = null; }
    private void OnEnable()
    {
        GameEvents.NewGameStarted += OnNew;
        MissionManager.StateMissions["start_plough"] = () => Share(0); MissionManager.StateMissions["start_sow"] = () => Share(1); MissionManager.StateMissions["start_cut"] = () => Share(2);
        MissionManager.StateMissions["start_tractor"] = () => Vehicle.Current is Tractor ? 1f : 0f;
        ObjectiveMarker.TargetHooks.Add(Marker);
    }
    private void OnDisable()
    {
        GameEvents.NewGameStarted -= OnNew; ObjectiveMarker.TargetHooks.Remove(Marker);
        foreach (var k in new[] { "start_plough", "start_sow", "start_cut", "start_tractor" }) MissionManager.StateMissions.Remove(k);
    }

    private void OnNew() { SaveData.DeleteKey(Key); pending = true; }   // the map, the mode and the start are chosen in the same frame: prepare in the next

    private static FarmField Field(int id) => FarmFields.Instance != null ? FarmFields.Instance.Find(id) : null;
    /// <summary>Field and half (-1 left, 1 right, 0 all) of a plot: 0 to plough, 1 to sow, 2 to cut.</summary>
    private static FarmField Plot(int k, out int half) { half = k == 0 ? -1 : k == 1 ? 1 : 0; return Field(k == 2 ? 1 : 2); }
    private static bool In(FarmField f, int i, int half) => half == 0 || (i % f.cols < f.cols / 2) == (half < 0);

    /// <summary>Percent of a plot that is done.</summary>
    public static float Share(int k)
    {
        var f = Plot(k, out int half); if (f == null || !Active) return 0f; int n = 0, all = 0;
        for (int i = 0; i < f.Cells; i++)
        {
            if (!In(f, i, half)) continue; all++; var g = (Ground)f.ground[i];
            if (k == 0 ? g == Ground.Ploughed || g == Ground.Cultivated || g == Ground.Sown : k == 1 ? g == Ground.Sown : g != Ground.Sown) n++;
        }
        return all > 0 ? 100f * n / all : 0f;
    }

    private void Update()
    {
        if (pending) { pending = false; if (Wanted()) Prepare(); return; }
        if (!Active || (wait -= Time.deltaTime) > 0f) return;
        wait = 0.5f; Helper();
    }

    private static bool Wanted() => On && !GrowFarm.Climbing && GameModes.HasStory && Career.CurrentStart == Career.Start.NewFarmer && !NetSession.IsOnline && FarmFields.Instance != null && FarmFields.Instance.Ready && Field(1) != null && Field(2) != null;

    /// <summary>Set the plots, the tractor and the seed, and put the first goals before the rest.</summary>
    public void Prepare()
    {
        byte wheat = FcData.CropIndex(Ripe); if (wheat == 0) return;
        var ripe = Field(1); var strip = Field(2);
        for (int i = 0; i < ripe.Cells; i++)
        {
            ripe.ground[i] = (byte)Ground.Sown; ripe.crop[i] = wheat; ripe.stones[i] = 0;
            ripe.Set(FieldLayer.Growth, i, 1f); ripe.Set(FieldLayer.Yield, i, 1f); ripe.Set(FieldLayer.Moisture, i, 0.35f); ripe.Set(FieldLayer.Weeds, i, 0.04f); ripe.SetFlag(i, CellFlags.Withered, false); ripe.Touch(i);
        }
        ripe.plantedCrop = Ripe;
        for (int i = 0; i < strip.Cells; i++)
        {
            bool plough = In(strip, i, -1); strip.crop[i] = 0; strip.stones[i] = 0; strip.Set(FieldLayer.Growth, i, 0f); strip.Set(FieldLayer.Moisture, i, plough ? 0.3f : 0.42f); strip.Set(FieldLayer.Weeds, i, plough ? 0.12f : 0.02f);
            strip.ground[i] = (byte)(plough ? Ground.Stubble : Ground.Ploughed); strip.Touch(i);
        }
        var eco = EconomyManager.Instance; string seed = "";
        if (eco != null)
        {
            foreach (var c in eco.Data.fieldCrops) if (EconomyManager.Available(c) && FarmFields.InSeasonNow(c.id) && (seed == "" || eco.Seeds(c.id) > eco.Seeds(seed))) seed = c.id;
            if (seed != "" && eco.Seeds(seed) < 8) eco.AddSeeds(seed, 8 - eco.Seeds(seed));   // enough for the strip, whatever the bag held
        }
        SaveData.SetInt(Key, 1); told = "";
        var t = Tractor.Instance;
        if (t != null && Vehicle.Current != null) Vehicle.Current.Exit();
        if (t != null)
        {   // on the headland, in line with the strip to plough
            Vector3 row = strip.Rotation * Vector3.forward, across = strip.Rotation * Vector3.right, head = FarmPlan.On ? new Vector3(0f, 0f, 3f) : strip.center - row * (strip.depth * 0.5f + 5f);
            Vector3 at = strip.center - across * (strip.width * 0.25f); if (FarmPlan.On) at.z = head.z + 1.2f; else at -= row * (strip.depth * 0.5f + 5f);
            Vector3 to = strip.center - across * (strip.width * 0.25f) - at; at.y = strip.center.y; t.RescueTo(at, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
        }
        if (MissionManager.Instance != null) MissionManager.Instance.ResetChain();
        Debug.Log("[StartPlots] ripe " + ripe.name + ", strips on " + strip.name + ", seed " + seed);
    }

    /// <summary>The goal changed and the tractor stands: the implement for the next plot comes on.</summary>
    private void Helper()
    {
        var m = MissionManager.Instance != null ? MissionManager.Instance.Current : null; if (m == null || m.type == told) return;
        Implement need = m.type == "start_sow" ? Implement.Seeder : m.type == "start_cut" ? Implement.Harvester : Implement.None; if (need == Implement.None) return;
        var t = Tractor.Instance; if (t == null || NetSession.IsClient || Mathf.Abs(t.Speed) > 0.6f || FieldDriver.Instance != null && FieldDriver.Instance.Active) return;
        told = m.type; if (t.ActiveImplement == need || ImplementYard.IsSold(need)) return;
        t.Attach(need);
        if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(Glyphs.Apply(Loc.T(need == Implement.Seeder ? "The seed drill is on - press [V] to lower it" : "The harvester is on - press [V] to lower it")));
    }

    private Transform Marker(MissionDef m, out float h)
    {
        h = 3.5f; if (m == null || m.type == null || !m.type.StartsWith("start_")) return null;
        var t = Tractor.Instance; if (t == null) return null; if (Vehicle.Current != t) return t.transform;
        var f = Plot(m.type == "start_sow" ? 1 : m.type == "start_cut" ? 2 : 0, out int half); if (f == null) return null;
        if (spot == null) { spot = new GameObject("Start plot").transform; spot.SetParent(transform, false); }
        spot.position = f.center + f.Rotation * new Vector3(half * f.width * 0.25f, 0f, 0f); h = 2.5f; return spot;
    }
}
