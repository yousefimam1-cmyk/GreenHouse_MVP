using System;
using UnityEngine;
using UnityEngine.InputSystem;

public enum LightMode { Auto, Low, High, Off }

/// <summary>Built-in two-tone horn until the audio system brings its own (set External and listen to Vehicle.HornChanged).</summary>
public static class VehicleHorn
{
    public static bool External;
    private static readonly System.Collections.Generic.Dictionary<int, AudioClip> clips = new System.Collections.Generic.Dictionary<int, AudioClip>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { External = false; clips.Clear(); }

    /// <summary>A loop of exactly whole waves (no click at the seam).</summary>
    public static AudioClip Clip(float hz)
    {
        int key = Mathf.Clamp(Mathf.RoundToInt(hz / 10f) * 10, 120, 900);
        if (clips.TryGetValue(key, out var c) && c != null) return c;
        const int rate = 22050;
        int n = rate / 2;                                          // half a second: every multiple of 10 Hz closes on itself
        float second = Mathf.Round(key * 1.25f / 10f) * 10f;
        var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate, v = 0f;
            for (int h = 1; h <= 6; h++) v += (Mathf.Sin(2f * Mathf.PI * key * h * t) + 0.8f * Mathf.Sin(2f * Mathf.PI * second * h * t)) / (h + 0.5f);
            d[i] = Mathf.Clamp(v * 0.28f, -0.8f, 0.8f);
        }
        c = AudioClip.Create("horn " + key, n, 1, rate, false);
        c.SetData(d, 0);
        clips[key] = c;
        return c;
    }
}

/// <summary>What the radio offers; the audio system fills this in.</summary>
public static class VehicleRadio
{
    public static int Stations;
    public static Func<int, string> StationName;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Stations = 0; StationName = null; }
}

/// <summary>Vehicle: horn, lamp modes, doors, radio hook and the driving view key (H, L, U, C; on a gamepad with an automatic
/// gearbox LB is the horn and RB the camera, because there is nothing to shift).</summary>
public abstract partial class Vehicle
{
    public static event Action<Vehicle, bool> HornChanged;
    public static event Action<Vehicle, int> RadioChanged;
    public static event Action<Vehicle, bool> DoorMoved;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetExtraStatics() { HornChanged = null; RadioChanged = null; DoorMoved = null; Current = null; }

    /// <summary>Catalogue entry (null for the farm's first truck and tractor with their old models).</summary>
    public VehicleDef Def { get; set; }
    public VehicleModel Look { get; private set; }
    public virtual string DisplayName => Def != null ? Def.Name : Loc.Raw(Id);

    [HideInInspector] public Transform steeringWheel;
    private Quaternion steeringBase = Quaternion.identity;

    /// <summary>Called by the builder with the parts of the model.</summary>
    public void SetLook(VehicleModel m)
    {
        Look = m;
        steeringWheel = m != null ? m.steeringWheel : null;
        if (steeringWheel != null) steeringBase = steeringWheel.localRotation;
        doorBase = null;
        if (m != null && m.root != null) OnLook();
    }
    /// <summary>The model is there: find moving parts of special vehicles.</summary>
    protected virtual void OnLook() { }

    // ---------------------------------------------------------------- controls
    private static bool PadShoulder
    {
        get { var p = Gamepad.current; return p != null && (p.leftShoulder.wasPressedThisFrame || p.rightShoulder.wasPressedThisFrame); }
    }

    private void ExtraControls()
    {
        var pad = Gamepad.current;
        bool free = pad != null && drive.Mode != GearboxMode.Manual;
        if (GameInput.Pressed(GameAction.VehicleCamera) || (free && pad.rightShoulder.wasPressedThisFrame)) { rig.Next(); Alert(Loc.T(VehicleCamera.Name(rig.View))); }
        SetHorn(GameInput.Held(GameAction.Horn) || (free && pad.leftShoulder.isPressed));
        if (GameInput.Pressed(GameAction.VehicleLights)) { Lights = (LightMode)(((int)Lights + 1) % 4); Alert(Loc.T(LightName(Lights))); }
        if (GameInput.Pressed(GameAction.Radio)) NextStation();
        if (GameInput.Pressed(GameAction.HitchTrailer)) ToggleTrailer();
    }

    public LightMode Lights { get; set; } = LightMode.Auto;
    public static string LightName(LightMode m) => m == LightMode.Low ? "Lights: low beam" : m == LightMode.High ? "Lights: high beam" : m == LightMode.Off ? "Lights: off" : "Lights: automatic";

    // ---------------------------------------------------------------- horn
    public bool HornOn { get; private set; }
    private AudioSource hornSource;

    public void SetHorn(bool on)
    {
        if (on == HornOn) return;
        HornOn = on;
        HornChanged?.Invoke(this, on);
        if (VehicleHorn.External) { if (hornSource != null) hornSource.Stop(); return; }
        if (hornSource == null)
        {
            if (!on) return;
            hornSource = gameObject.AddComponent<AudioSource>();
            hornSource.playOnAwake = false; hornSource.loop = true; hornSource.spatialBlend = 0.8f; hornSource.dopplerLevel = 0f; hornSource.minDistance = 6f; hornSource.maxDistance = 120f;
            hornSource.clip = VehicleHorn.Clip(Def != null ? Def.horn : 330f);
        }
        hornSource.volume = 0.5f * MazraaAudio.Effects * GameSettings.VehicleVolume;
        if (on) hornSource.Play(); else hornSource.Stop();
    }

    // ---------------------------------------------------------------- radio
    public int RadioStation { get; private set; }

    public void SetRadio(int station)
    {
        station = Mathf.Clamp(station, 0, VehicleRadio.Stations);
        if (station == RadioStation) return;
        RadioStation = station;
        RadioChanged?.Invoke(this, station);
    }

    private void NextStation()
    {
        if (VehicleRadio.Stations <= 0) { Alert(Loc.T("No radio signal here")); return; }
        SetRadio((RadioStation + 1) % (VehicleRadio.Stations + 1));
        string name = RadioStation > 0 && VehicleRadio.StationName != null ? VehicleRadio.StationName(RadioStation) : null;
        Alert(RadioStation == 0 ? Loc.T("Radio off") : Loc.Display(Loc.Raw("Radio") + ": " + (name ?? RadioStation.ToString())));
    }

    // ---------------------------------------------------------------- doors: the driver's door swings open and shut when you get in or out
    public const float DoorAngle = 58f, DoorOpenSeconds = 0.28f, DoorShutSeconds = 0.42f;
    private Quaternion[] doorBase;
    private float doorTime = -1f;
    private Transform driverDoor;
    /// <summary>0 shut .. 1 open.</summary>
    public float DoorOpen { get; private set; }
    public bool TailgateOpen { get; set; }
    private float tailgate; private Quaternion tailgateBase; private bool tailgateKnown;

    private void MoveDriverDoor()
    {
        if (Look == null || Look.doors.Count == 0) return;
        if (driverDoor == null)
            foreach (var d in Look.doors) if (driverDoor == null || d.name.ToLowerInvariant().Contains("_fl")) driverDoor = d;
        doorTime = 0f;
        DoorMoved?.Invoke(this, true);
    }

    private void UpdateDoors(float dt)
    {
        if (Look == null || dt <= 0f) return;
        if (Look.tailgate != null)
        {
            if (!tailgateKnown) { tailgateKnown = true; tailgateBase = Look.tailgate.localRotation; }
            float want = TailgateOpen ? 1f : 0f;
            if (tailgate != want) { tailgate = Mathf.MoveTowards(tailgate, want, 1.6f * dt); Look.tailgate.localRotation = tailgateBase * Quaternion.AngleAxis(-88f * tailgate * tailgate * (3f - 2f * tailgate), Vector3.right); }
        }
        if (doorTime < 0f || driverDoor == null) return;
        if (doorBase == null) doorBase = new[] { driverDoor.localRotation };
        doorTime += dt;
        const float hold = 0.12f;
        float k = doorTime < DoorOpenSeconds ? doorTime / DoorOpenSeconds : doorTime < DoorOpenSeconds + hold ? 1f : 1f - (doorTime - DoorOpenSeconds - hold) / DoorShutSeconds;
        bool done = k <= 0f;
        k = Mathf.Clamp01(k);
        DoorOpen = k * k * (3f - 2f * k);
        float side = transform.InverseTransformPoint(driverDoor.position).x < 0f ? 1f : -1f;   // hinge at the front edge: a left door swings to the left
        driverDoor.localRotation = doorBase[0] * Quaternion.AngleAxis(side * DoorAngle * DoorOpen, Vector3.up);
        if (!done) return;
        doorTime = -1f; DoorOpen = 0f; driverDoor.localRotation = doorBase[0];
        DoorMoved?.Invoke(this, false);
    }
}
