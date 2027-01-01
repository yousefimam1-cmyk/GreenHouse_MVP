using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The sound of machines. The one you drive: engine loops by revs and load, gear whine, fan, tyres by ground, wind, cab hum and
/// rattles, the implement at work, start / stop, gear clicks, air brakes, reverse beeper; from the cab view the outside is
/// quieter and duller. The three nearest others (traffic, helpers) get one engine loop each, pumps the nearest one.
/// Made and stepped by AmbientAudio; volume = Settings > Sound > Vehicles.
/// </summary>
public class MachineAudio : MonoBehaviour
{
    public const float CabCut = 1800f, OpenCut = 22000f, CabGain = 0.4f;
    /// <summary>Room left in the sum for weather, music, horn and thunder (Tools/audio/mix_check.py adds everything up).</summary>
    public const float Headroom = 0.8f;
    private const int Others = 3;

    private class Layer { public AudioSource s; public float gain, pitch = 1f; public string clip; }

    private Transform outside, cab;
    private AudioLowPassFilter muffle;
    private readonly Layer[] engine = new Layer[7];
    private Layer whine, fan, tyres, skid, rush, panels, work, extra, beep, hum, rattle;
    private Layer[] outsideLayers;
    private AudioSource events;
    /// <summary>0..1: how much the driven machine covers the weather around it.</summary>
    public float Masking => EnginePlaying ? 1f - 0.4f * inside : 0f;
    private readonly EngineMix mix = new EngineMix();
    private EngineClass cls;
    private Vehicle last;
    private bool wasOn, wasStarting, wasLowered, wasShifting, wasMoving;
    private Implement lastImplement;
    private float inside, sag = 1f, groundTimer;
    private string ground = "sand";
    private readonly System.Random rnd = new System.Random(5);

    /// <summary>For tests and debugging.</summary>
    public string EngineId => last != null && cls != null ? cls.id : "";
    public float Rpm => last != null ? mix.Rpm : 0f;
    public bool EnginePlaying { get; private set; }
    public float Inside => inside;
    public string LastEvent { get; private set; } = "";
    public string TyreClip => tyres != null && tyres.gain > 0.01f ? tyres.clip : "";
    public string WorkClip => work != null && work.gain > 0.01f ? work.clip : "";
    public int OthersHeard { get; private set; }
    public float PumpVolume => pump != null ? pump.volume : 0f;

    private void Awake()
    {
        outside = new GameObject("Machine Outside").transform; outside.SetParent(transform, false);
        cab = new GameObject("Machine Cab").transform; cab.SetParent(transform, false);
        for (int i = 0; i < 7; i++) engine[i] = Make(outside, 48, 3f, 70f);
        whine = Make(outside, 60, 3f, 45f); fan = Make(outside, 60, 3f, 45f); tyres = Make(outside, 96, 2f, 40f); skid = Make(outside, 96, 3f, 60f);
        rush = Make(outside, 96, 3f, 30f); panels = Make(outside, 96, 2f, 35f); work = Make(outside, 64, 4f, 60f); extra = Make(outside, 64, 4f, 60f); beep = Make(outside, 64, 5f, 60f);
        outsideLayers = new[] { whine, fan, tyres, skid, rush, panels, work, extra, beep };
        hum = Make(cab, 96, 1f, 10f, 0f); rattle = Make(cab, 96, 1f, 10f, 0f);
        events = Make(outside, 64, 4f, 60f).s; events.loop = false; events.volume = 1f;
        muffle = outside.gameObject.AddComponent<AudioLowPassFilter>();   // one filter for everything on this object
        muffle.cutoffFrequency = OpenCut;
        for (int i = 0; i < Others; i++) other[i] = Far("Other Machine " + i, 3f, 60f, 128);
        pump = Far("Pump", 3f, 45f, 140); trickle = Far("Greenhouse water", 1.5f, 18f, 150);
        TrafficVehicle.Honked += OnHonk;
        Tractor.ImplementChanged += OnImplement;
    }

    private void OnDestroy() { TrafficVehicle.Honked -= OnHonk; Tractor.ImplementChanged -= OnImplement; }

    private static Layer Make(Transform on, int priority, float near, float far, float spatial = 0.75f)
    {
        var s = on.gameObject.AddComponent<AudioSource>();
        s.playOnAwake = false; s.loop = true; s.volume = 0f; s.spatialBlend = spatial; s.dopplerLevel = 0f; s.priority = priority;
        s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = near; s.maxDistance = far;
        return new Layer { s = s };
    }

    private AudioSource Far(string name, float near, float far, int priority)
    {
        var go = new GameObject(name); go.transform.SetParent(transform, false);
        var s = Make(go.transform, priority, near, far, 1f).s; s.dopplerLevel = 0.5f;
        return s;
    }

    private static void Set(Layer l, string clip, float gain, float pitch, float dt, float seconds = 0.12f)
    {
        l.gain = Mathf.MoveTowards(l.gain, gain, dt / seconds);
        if (gain > 0f && clip != l.clip) { l.clip = clip; l.s.Stop(); l.s.clip = ProceduralAudio.Get(clip); }
        if (l.gain > 0.002f && l.s.clip != null) { l.s.pitch = pitch; if (!l.s.isPlaying) l.s.Play(); }
        else if (l.s.isPlaying) l.s.Stop();     // silent loops cost nothing
    }

    private void Event(string name, float vol)
    {
        LastEvent = name;
        var c = ProceduralAudio.Get(name);
        if (c != null) events.PlayOneShot(c, vol * level * Mathf.Lerp(1f, 0.6f, inside));
    }

    private float level;

    /// <summary>One frame. volume = effects x vehicles slider.</summary>
    public void Step(float dt, float volume, Vector3 listener)
    {
        level = volume;
        StepOwn(dt);
        StepOthers(dt, listener);
        StepPump(dt, listener);
    }

    // ------------------------------------------------------------------ the machine you drive
    private void StepOwn(float dt)
    {
        var v = Vehicle.Current;
        if (v != last)
        {
            last = v; mix.Reset(); inside = 0f;
            if (v != null)
            {
                cls = EngineClass.Of(v);
                for (int i = 0; i < 7; i++) { engine[i].s.Stop(); engine[i].gain = 0f; engine[i].clip = null; }
                wasOn = v.Drive.EngineOn; wasStarting = false; wasShifting = false;
                var t0 = v as Tractor; wasDown = true; if (t0 != null) { wasLowered = t0.ImplementLowered; lastImplement = t0.ActiveImplement; }
                Event("door", cls.open ? 0f : 0.5f);
            }
        }
        if (v == null) { EnginePlaying = false; Silence(dt); return; }

        var d = v.Drive;
        outside.position = v.transform.position;
        float kmh = Mathf.Abs(v.Speed) * 3.6f;
        bool cabView = !cls.open && v.CameraRig != null && v.CameraRig.View == DriveView.Cab;
        inside = Mathf.MoveTowards(inside, cabView ? 1f : 0f, dt / 0.25f);
        muffle.cutoffFrequency = OpenCut * Mathf.Pow(CabCut / OpenCut, inside);

        bool on = d.EngineOn && v.Fuel > 0f;
        if (d.Starting && !wasStarting) Event(cls.diesel ? "start_diesel" : "start_small", 0.7f);
        if (wasOn && !on) Event("engine_stop", 0.7f);
        wasStarting = d.Starting; wasOn = on;
        if (d.Shifting && !wasShifting && kmh > 3f) Event("gear_click", 0.3f);
        wasShifting = d.Shifting;
        bool moving = kmh > 2f;
        if (cls.truck && wasMoving && !moving) Event("air_release", 0.5f);
        wasMoving = moving;

        float rev = Mathf.Clamp01((d.Rpm - d.idleRpm) / Mathf.Max(1f, d.governorRpm - d.idleRpm));
        mix.Step(cls, rev, d.Load, dt);
        EnginePlaying = on;
        for (int i = 0; i < 7; i++)
            Set(engine[i], "eng_" + cls.id + "_" + EngineMix.Loops[i], on ? mix.gain[i] : 0f, mix.pitch[i], dt, on ? 0.06f : 0.35f);
        Set(whine, "gear_whine", on ? cls.whine * Mathf.Clamp01(kmh / 12f) * (1f - 0.35f * d.Load) * (v.Speed < -0.2f ? 1.3f : 1f) : 0f, Mathf.Clamp(0.5f + kmh / 40f, 0.5f, 2.2f) * (v.Speed < -0.2f ? 1.1f : 1f), dt, 0.8f);
        Set(fan, "cooling_fan", on ? cls.fan * (0.45f + 0.35f * rev + 0.3f * d.Load) : 0f, 0.8f + 0.35f * rev, dt, 2f);

        if ((groundTimer -= dt) <= 0f) { groundTimer = 0.2f; ground = AmbientAudio.GroundAt(v.transform.position); }
        string tyre = ground == "stone" ? "tyre_asphalt" : ground == "gravel" ? "tyre_gravel" : ground == "sand" ? "tyre_sand" : "tyre_soil";
        float roll = Mathf.Clamp01(kmh / 45f);
        Set(tyres, tyre, kmh > 1f ? (tyre == "tyre_asphalt" ? 0.35f : 0.5f) * Mathf.Sqrt(roll) : 0f, 0.75f + 0.5f * roll, dt, 0.25f);
        Set(skid, "tyre_skid", ground == "stone" && v.Skid > 0.25f && kmh > 6f ? 0.45f * v.Skid : 0f, 0.9f + 0.2f * v.Skid, dt, 0.1f);
        Set(rush, "wind_rush", kmh > 40f ? Mathf.Clamp01((kmh - 40f) / 90f) * 0.5f : 0f, 0.8f + kmh / 300f, dt, 0.5f);
        Set(panels, "panel_rattle", cls.panels * Mathf.Clamp01(kmh / 25f) * (ground == "stone" ? 0.5f : 1f), 0.9f + 0.3f * roll, dt, 0.2f);
        Set(hum, "cab_hum", on ? 0.5f * inside : 0f, 0.85f + 0.5f * rev, dt, 0.25f);
        Set(rattle, "cab_rattle", inside * Mathf.Clamp01(kmh / 30f) * (ground == "stone" ? 0.12f : 0.4f), 1f, dt, 0.25f);
        Set(beep, "reverse_beep", on && (cls.truck || cls.id == "combine") && v.Speed < -0.3f ? 0.5f : 0f, 1f, dt, 0.02f);
        StepWork(v, kmh, on, d.Load, dt);

        float o = level * Headroom * Mathf.Lerp(1f, CabGain, inside);
        for (int i = 0; i < 7; i++) engine[i].s.volume = engine[i].gain * cls.volume * o;
        foreach (var l in outsideLayers) l.s.volume = l.gain * o;
        hum.s.volume = hum.gain * level; rattle.s.volume = rattle.gain * level;
    }

    /// <summary>The loop an implement makes in the ground (null: silent, like a roller's own weight on soil uses the soil loop).</summary>
    public static string WorkLoop(Implement i)
    {
        switch (i)
        {
            case Implement.None: return null;
            case Implement.Plow: case Implement.Cultivator: case Implement.Roller: return "work_soil";
            case Implement.Seeder: case Implement.Spreader: return "work_seed";
            case Implement.Sprayer: return "work_spray";
            case Implement.Harvester: return "work_thresh";
            case Implement.Forks: return null;
            case Implement.Baler: return "work_bale";
            default: return "work_mow";
        }
    }

    private void StepWork(Vehicle v, float kmh, bool on, float load, float dt)
    {
        string loop = null; float g = 0f; bool grain = false;
        var t = v as Tractor; var c = v as CombineVehicle;
        if (t != null)
        {
            if (t.ActiveImplement != Implement.None && t.ActiveImplement == lastImplement && t.ImplementLowered != wasLowered) Event("hydraulic", 0.6f);
            Landed(t.ActiveImplement != Implement.None && t.ToolDown);
            wasLowered = t.ImplementLowered; lastImplement = t.ActiveImplement;
            if (t.Working) { loop = WorkLoop(t.ActiveImplement); g = Mathf.Clamp01((kmh - 0.5f) / 4.5f); grain = t.ActiveImplement == Implement.Harvester; }
        }
        else if (c != null)
        {
            if (c.HeaderDown != wasLowered) Event("hydraulic", 0.6f);
            Landed(c.HeaderReady);
            wasLowered = c.HeaderDown;
            if (c.Running > 0.02f) { loop = "work_thresh"; g = Mathf.Clamp01(c.Running); grain = c.HeaderDown && kmh > 1f; }
        }
        bool turning = loop == "work_thresh" || loop == "work_mow" || loop == "work_bale";   // driven by the shaft: it sags under load; ground tools follow the speed
        sag = Mathf.MoveTowards(sag, 1f - 0.15f * load, dt * 0.5f);
        Set(work, loop ?? work.clip, on ? 0.7f * g : 0f, turning ? sag * (0.7f + 0.3f * g) : Mathf.Min(1.2f, 0.85f + 0.03f * kmh), dt, 0.5f);
        Set(extra, "grain_flow", on && grain ? 0.3f : 0f, 1f, dt, 0.8f);
    }

    private bool wasDown;
    /// <summary>The tool settles on the ground: a dull knock at the end of the hydraulics' hiss.</summary>
    private void Landed(bool down) { if (down && !wasDown) Event("hit_metal", 0.3f); wasDown = down; }

    private void OnImplement(Tractor t)
    {
        if (t != last || t.ActiveImplement == lastImplement) return;   // lowered, raised, folded: StepWork gives that its own sound
        lastImplement = t.ActiveImplement; wasLowered = t.ImplementLowered;
        Event("hitch_clank", 0.7f);
    }

    private void Silence(float dt)
    {
        muffle.cutoffFrequency = OpenCut;
        foreach (var l in engine) Fade(l, dt);
        foreach (var l in outsideLayers) Fade(l, dt);
        Fade(hum, dt); Fade(rattle, dt);
    }

    private void Fade(Layer l, float dt)
    {
        if (!l.s.isPlaying) { l.gain = 0f; return; }
        l.gain = Mathf.MoveTowards(l.gain, 0f, dt * 3f); l.s.volume = l.gain * level;
        if (l.gain <= 0f) l.s.Stop();
    }

    // ------------------------------------------------------------------ others: traffic and helpers
    private readonly AudioSource[] other = new AudioSource[Others];
    private readonly Transform[] owner = new Transform[Others];
    private readonly EngineClass[] kind = new EngineClass[Others];
    private readonly Vector3[] lastPos = new Vector3[Others];
    private readonly float[] speed = new float[Others];
    private readonly List<KeyValuePair<float, Transform>> near = new List<KeyValuePair<float, Transform>>();
    private readonly Dictionary<Transform, EngineClass> nearKind = new Dictionary<Transform, EngineClass>();
    private float scan;

    private void StepOthers(float dt, Vector3 at)
    {
        if ((scan -= dt) <= 0f) { scan = 0.7f; Scan(at); }
        OthersHeard = 0;
        for (int i = 0; i < Others; i++)
        {
            var s = other[i]; var t = owner[i];
            if (t == null) { Down(s, dt); continue; }
            Vector3 p = t.position;
            float v = dt > 0f ? Mathf.Min((p - lastPos[i]).magnitude / dt, 45f) : 0f;
            lastPos[i] = p; speed[i] = Mathf.Lerp(speed[i], v, dt * 3f);
            s.transform.position = p;
            float k = Mathf.Clamp01(speed[i] / 14f);
            s.pitch = 0.75f + 0.45f * k;                       // one mid loop is enough at a distance
            s.volume = Mathf.MoveTowards(s.volume, (0.35f + 0.4f * k) * kind[i].volume * level, dt * 1.5f);
            if (!s.isPlaying && s.clip != null) s.Play();
            OthersHeard++;
        }
    }

    private static void Down(AudioSource s, float dt)
    {
        if (!s.isPlaying) return;
        s.volume = Mathf.MoveTowards(s.volume, 0f, dt * 1.5f);
        if (s.volume <= 0f) s.Stop();
    }

    private void Scan(Vector3 at)
    {
        near.Clear(); nearKind.Clear();
        foreach (var t in FindObjectsByType<TrafficVehicle>(FindObjectsSortMode.None)) Consider(t.transform, EngineClass.Of(t.Def), at);
        foreach (var v in FindObjectsByType<Vehicle>(FindObjectsSortMode.None)) if (v != Vehicle.Current && (v.Operated || v.RemoteDriven)) Consider(v.transform, EngineClass.Of(v), at);
        near.Sort((a, b) => a.Key.CompareTo(b.Key));
        int n = Mathf.Min(Others, near.Count);
        for (int i = 0; i < Others; i++) if (owner[i] != null && !Among(owner[i], n)) owner[i] = null;
        for (int j = 0; j < n; j++)
        {
            var t = near[j].Value; bool has = false; int free = -1;
            for (int i = 0; i < Others; i++) { if (owner[i] == t) has = true; if (owner[i] == null && free < 0) free = i; }
            if (has || free < 0) continue;
            owner[free] = t; kind[free] = nearKind[t]; lastPos[free] = t.position; speed[free] = 0f;
            other[free].Stop(); other[free].volume = 0f; other[free].clip = ProceduralAudio.Get("eng_" + kind[free].id + "_mid_on");
        }
    }

    private void Consider(Transform t, EngineClass c, Vector3 at)
    {
        float d = (t.position - at).sqrMagnitude;
        if (d > 65f * 65f) return;
        near.Add(new KeyValuePair<float, Transform>(d, t)); nearKind[t] = c;
    }
    private bool Among(Transform t, int n) { for (int i = 0; i < n; i++) if (near[i].Value == t) return true; return false; }

    private void OnHonk(TrafficVehicle t)
    {
        if (t == null || t.Def == null) return;
        for (int i = 0; i < Others; i++)
            if (owner[i] == t.transform) { other[i].PlayOneShot(VehicleHorn.Clip(t.Def.horn), 0.6f / Mathf.Max(0.2f, other[i].volume) * level); LastEvent = "honk"; return; }
    }

    // ------------------------------------------------------------------ pumps
    private AudioSource pump, trickle;
    private Vector3 pumpAt;
    private bool hasPump;
    private float pumpScan;

    private void StepPump(float dt, Vector3 at)
    {
        if ((pumpScan -= dt) <= 0f)
        {
            pumpScan = 1.5f; hasPump = false; float best = 60f * 60f;
            var irr = IrrigationSystem.Instance;
            if (irr != null) foreach (var n in irr.Net.Nodes)
                if (n.IsSource && n.kind != IrrKind.Canal && n.kind != IrrKind.Tank && n.running) { float d = (n.pos - at).sqrMagnitude; if (d < best) { best = d; pumpAt = n.pos; hasPump = true; } }
        }
        // the greenhouse: its pump when it is the nearest one, and water running from the drippers or into the tank
        Vector3 wet = Vector3.zero; bool runs = false; float nearest = 22f * 22f;
        foreach (var g in GreenhouseWaterView.All)
        {
            if (g == null) continue; Vector3 p = g.PumpAt; float d = (p - at).sqrMagnitude; if (d > 45f * 45f) continue;
            if (g.PumpOn && (!hasPump || d < (pumpAt - at).sqrMagnitude)) { hasPump = true; pumpAt = p; pumpScan = Mathf.Min(pumpScan, 0.3f); }
            if (g.WaterNear(at, out var q) && (q - at).sqrMagnitude < nearest) { nearest = (q - at).sqrMagnitude; wet = q; runs = true; }
        }
        if (runs)
        {
            if (trickle.clip == null) trickle.clip = ProceduralAudio.Get("water"); trickle.transform.position = wet; trickle.volume = Mathf.MoveTowards(trickle.volume, 0.35f * level, dt * 0.8f); if (!trickle.isPlaying && trickle.clip != null) trickle.Play();
        }
        else Down(trickle, dt);
        if (!hasPump) { Down(pump, dt); return; }
        if (pump.clip == null) pump.clip = ProceduralAudio.Get("pump");
        pump.transform.position = pumpAt;
        pump.volume = Mathf.MoveTowards(pump.volume, 0.5f * level, dt * 0.7f);
        if (!pump.isPlaying && pump.clip != null) pump.Play();
    }
}
