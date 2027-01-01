using System;
using System.Globalization;
using UnityEngine;

/// <summary>Pure rules of the gentle needs: a rhythm (work, shade, tea, sleep), never a punishment.</summary>
public static class NeedRules
{
    public const float EnergyPerDay = 0.45f, EnergyPerHit = 0.0012f, Rested = 0.6f, Tired = 0.15f, Hot = 0.8f;
    public const float HeatUpSeconds = 150f, CoolDownSeconds = 60f;

    /// <summary>Work per hit: +10% rested and watered, -10% very tired or very hot (the two do not add up).</summary>
    public static float WorkFactor(float energy, float heat, float hydration) => energy < Tired || heat > Hot ? 0.9f : energy >= Rested && hydration >= 0.5f ? 1.1f : 1f;

    /// <summary>Body heat moves towards the heat outside: slowly up in the sun, fast down in the shade.</summary>
    public static float HeatStep(float body, float outside, bool shade, float dt, bool cooled)
    {
        float target = shade ? outside * 0.25f : outside;
        if (target > body) return Mathf.Min(target, body + dt / HeatUpSeconds * (cooled ? 0.5f : 1f));
        return Mathf.Max(target, body - dt / CoolDownSeconds);
    }
}

/// <summary>
/// Energy, heat and food buffs of this player (each player has their own; thirst stays in PlayerLife). Settings > Game >
/// Body needs turns all of it off, including thirst. Food and drink come from the shed; sleeping fills energy.
/// </summary>
[MazraaSystem(74)]
public class PlayerNeeds : MonoBehaviour
{
    public static PlayerNeeds Instance { get; private set; }
    private const string Key = "mazraa.craft.needs";
    public float Energy { get; private set; } = 1f;
    public float Heat { get; private set; }
    public string BuffId { get; private set; } = "";
    public float BuffLeft { get; private set; }
    public bool Shade { get; private set; }

    private float shadeTimer, saveTimer; private bool toldHot, toldTired;
    private static readonly Func<string> Line = () => Instance != null ? Instance.StatusLine() : null;

    public static bool On => GameSettings.BodyNeeds;
    public static bool Buffed(string id) => Instance != null && Instance.BuffLeft > 0f && Instance.BuffId == id;
    /// <summary>Walking speed bonus on foot (PlayerLife): 1, or a little more after coffee. Never slower.</summary>
    public static float SpeedMul => Buffed("swift") ? 1.06f : 1f;
    public static float Hydration => PlayerLife.Instance != null ? PlayerLife.Instance.Model.hydration : 1f;
    /// <summary>Work per hit from needs and buffs.</summary>
    public static float Work => (On && Instance != null ? NeedRules.WorkFactor(Instance.Energy, Instance.Heat, Hydration) : 1f) * (Buffed("strong") ? 1.2f : 1f);

    private void Awake()
    {
        Instance = this;
        Load();
        if (!HudLines.Status.Contains(Line)) HudLines.Status.Add(Line);
    }
    private void Start() { GameEvents.NewGameStarted += ResetAll; WorldClock.TimeSkipped += OnSlept; }
    private void OnDestroy()
    {
        GameEvents.NewGameStarted -= ResetAll; WorldClock.TimeSkipped -= OnSlept;
        HudLines.Status.Remove(Line);
        if (Instance == this) Instance = null;
    }

    public void ResetAll() { Energy = 1f; Heat = 0f; BuffId = ""; BuffLeft = 0f; toldHot = toldTired = false; Save(); }
    private void OnSlept(float seconds) { Energy = 1f; Heat = 0f; toldTired = false; Save(); }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (BuffLeft > 0f) { BuffLeft -= dt / WorldClock.DayScale; if (BuffLeft <= 0f) { BuffLeft = 0f; BuffId = ""; CraftNet.Say("The good meal has worn off"); } }
        if (On) Tick(dt);
        saveTimer -= dt;
        if (saveTimer <= 0f) { saveTimer = 5f; Save(); }
    }

    /// <summary>One step of energy and heat.</summary>
    public void Tick(float dt)
    {
        var clock = WorldClock.Instance;
        float day = clock != null ? Mathf.Max(10f, clock.secondsPerDay) : 1440f;
        Energy = Mathf.Clamp01(Energy - dt / day * NeedRules.EnergyPerDay * (Buffed("calm") ? 0.5f : 1f));
        shadeTimer -= dt;
        if (shadeTimer <= 0f) { shadeTimer = 1f; Shade = InShade(); }
        Heat = NeedRules.HeatStep(Heat, PlayerLife.HeatNow(), Shade || Vehicle.Current != null, dt / WorldClock.DayScale, Buffed("cool"));
        // one friendly line each time, never a nag
        if (Heat > NeedRules.Hot && !toldHot) { toldHot = true; CraftNet.Say("It is getting hot: rest in the shade or have something cool"); }
        else if (Heat < 0.5f) toldHot = false;
        if (Energy < NeedRules.Tired && !toldTired) { toldTired = true; CraftNet.Say("You have worked hard: a meal or a night's sleep will do you good"); }
        else if (Energy > 0.4f) toldTired = false;
    }

    private static bool InShade()
    {
        var p = CozyFx.Player; var sun = RenderSettings.sun;
        if (p == null || (WorldClock.Instance != null && WorldClock.Instance.IsNight)) return true;
        Vector3 to = sun != null ? -sun.transform.forward : Vector3.up;
        if (to.y < 0.05f) return true;
        return Physics.Raycast(new Ray { origin = p.position + Vector3.up * 1.9f, direction = to }, out _, 40f, Build.GroundMask);
    }

    /// <summary>A swing of a tool or a hand.</summary>
    public void SpendHit() { if (On) Energy = Mathf.Clamp01(Energy - NeedRules.EnergyPerHit * (Buffed("calm") ? 0.5f : 1f)); }

    /// <summary>Eat or drink one from the shed. Returns false when there is none (or the host said no).</summary>
    /// <summary>A rest by the road: tea, cold water from a well.</summary>
    public void Refresh(float energy, float cool) { Energy = Mathf.Clamp01(Energy + energy); Heat = Mathf.Clamp01(Heat - cool); Save(); }

    /// <summary>Eat or drink one of what is carried.</summary>
    public bool Consume(string id)
    {
        var f = CraftData.Item(id);
        if (f == null || !(f.IsFood || id == "water") || !CraftStore.Has(id, 1)) { CraftNet.Say("You have none left"); return false; }
        if (!CraftStore.Take(id, 1)) return false;
        Energy = Mathf.Clamp01(Energy + f.energy);
        Heat = Mathf.Clamp01(Heat - f.cool);
        if (PlayerLife.Instance != null) { var m = PlayerLife.Instance.Model; m.hydration = Mathf.Clamp01(m.hydration + (id == "water" ? 0.5f : f.hydration)); }
        if (!string.IsNullOrEmpty(f.buff)) { BuffId = f.buff; BuffLeft = f.buffSeconds; }   // one meal at a time: the newest counts
        Save();
        var b = CraftData.Buff(f.buff);
        CozyFx.Alert(Loc.Display(CraftData.Name(id) + (b != null ? ": " + Loc.Pick(b.nameEn, b.nameAr) + " - " + Loc.Raw(b.textEn) : "")));
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX();
        GameEvents.RaiseCustom("eat_" + id, 1f);
        return true;
    }

    private string StatusLine()
    {
        if (BuffLeft > 0f) { var b = CraftData.Buff(BuffId); if (b != null) return Loc.Display(Loc.Pick(b.nameEn, b.nameAr) + ": " + Mathf.CeilToInt(BuffLeft / 60f) + " " + Loc.Raw("min")); }
        return On ? Loc.Display(Loc.Raw("Energy") + " " + Mathf.RoundToInt(Energy * 100f) + "%") : null;
    }

    private void Save()
    {
        var c = CultureInfo.InvariantCulture;
        SaveData.SetString(Key, Energy.ToString("0.##", c) + ";" + Heat.ToString("0.##", c) + ";" + BuffId + ";" + Mathf.CeilToInt(BuffLeft / 5f) * 5);
        SaveData.Save();
    }
    private void Load()
    {
        var p = SaveData.GetString(Key, "").Split(';');
        if (p.Length < 4) return;   // a farm from before crafting: rested and cool
        Energy = P(p[0], 1f); Heat = P(p[1], 0f);
        if (CraftData.Buff(p[2]) != null) { BuffId = p[2]; BuffLeft = Mathf.Clamp(float.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var s) ? s : 0f, 0f, 1200f); }
    }
    private static float P(string s, float d) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && !float.IsNaN(v) ? Mathf.Clamp01(v) : d;
}
