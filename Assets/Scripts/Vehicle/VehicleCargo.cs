using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Vehicle: farm goods on board and the trailer. Every vehicle with room can be loaded at the loading bay and sold from
/// (DeliveryZone, the world's selling points); a hitched trailer adds its room, weight and length. The goods belong to the
/// vehicle, so a trailer only comes off when what is left fits.
/// </summary>
public abstract partial class Vehicle
{
    public readonly Dictionary<string, float> Cargo = new Dictionary<string, float>();
    [Tooltip("Middle of the load floor: crates appear here.")] public Transform cargoRoot;

    protected virtual string CargoKey => "mazraa.cargo." + SaveId;
    /// <summary>Farm goods this vehicle carries by itself (kg).</summary>
    protected virtual float OwnCapacity => Def != null && Def.cargo > 0f ? Def.cargo + CapacityUpgrade : 0f;
    /// <summary>The shop's bigger-bed upgrade counts for every vehicle.</summary>
    protected static float CapacityUpgrade => EconomyManager.Instance != null ? Mathf.Max(0f, EconomyManager.Instance.TruckCapacity - 150f) : 0f;
    /// <summary>Real weight of a full load without the trailer (kg): a loaded vehicle accelerates, brakes and climbs slower.</summary>
    protected virtual float PayloadMass => Def != null ? Def.payload : 0f;

    public float CargoCapacity => OwnCapacity + (Trailer != null ? Trailer.Def.cargo : 0f);
    public bool CanCarry => CargoCapacity > 0f;

    public float CargoWeight
    {
        get
        {
            float w = 0f;
            var eco = EconomyManager.Instance;
            foreach (var kv in Cargo) { var g = eco != null ? eco.Good(kv.Key) : null; w += kv.Value * (g != null ? FarmProjects.RoomOf(g.id, g.weight) : 1f); }
            return w;
        }
    }

    public float LoadFraction => Cargo.Count == 0 ? 0f : Mathf.Clamp01(CargoWeight / Mathf.Max(1f, CargoCapacity));
    protected float CargoMass => Cargo.Count == 0 ? 0f : LoadFraction * (PayloadMass + (Trailer != null ? Trailer.Def.payload : 0f));

    protected void LoadCargo()
    {
        Cargo.Clear();
        foreach (var part in SaveData.GetString(CargoKey, "").Split(';'))
        {
            var kv = part.Split('=');
            if (kv.Length == 2 && float.TryParse(kv[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v > 0f) Cargo[kv[0]] = v;
        }
    }

    public string CargoString()
    {
        var parts = new List<string>();
        foreach (var kv in Cargo) parts.Add(kv.Key + "=" + kv.Value.ToString("R", CultureInfo.InvariantCulture));
        return string.Join(";", parts);
    }

    /// <summary>Persist the cargo (call after loading or selling).</summary>
    public void SaveCargo()
    {
        SaveData.SetString(CargoKey, CargoString());
        SaveData.Save();
    }

    public void ClearCargo()
    {
        if (Cargo.Count == 0 && string.IsNullOrEmpty(SaveData.GetString(CargoKey, ""))) return;
        Cargo.Clear(); SaveCargo();
    }

    // ---------------------------------------------------------------- crates in the bed
    private readonly List<GameObject> crates = new List<GameObject>();
    private int crateState = -1;

    private void UpdateCrates()
    {
        int want = Cargo.Count == 0 ? 0 : Mathf.Clamp(Mathf.CeilToInt(LoadFraction * 6f), 1, 6);
        int kind = want == 0 ? 0 : LoadKind();
        int state = (want * 2 + (Trailer != null ? 1 : 0)) * 3 + kind;
        if (state == crateState) return;
        crateState = state;
        foreach (var c in crates) if (c != null) Destroy(c);
        crates.Clear();
        Fill(cargoRoot, want, kind);
        if (Trailer != null) Fill(Trailer.Bed, want, kind);
    }

    /// <summary>What most of the load is: 0 crates, 1 loose grain, 2 bales.</summary>
    private int LoadKind()
    {
        string most = null; float top = 0f;
        foreach (var kv in Cargo) if (kv.Value > top) { top = kv.Value; most = kv.Key; }
        if (most == "straw" || most == "silage" || most == "alfalfa" || most == "berseem") return 2;
        var c = most != null ? FcData.Crop(most) : null;
        return c != null && c.family == "grain" && !c.forage ? 1 : 0;
    }

    private void Fill(Transform bed, int n, int kind)
    {
        if (bed == null || n == 0) return;
        if (kind == 1)
        {   // a heap that grows with the load, half of it below the floor
            var heap = Build.Part(PrimitiveType.Sphere, bed, new Vector3(0f, 0.04f, -0.15f), new Vector3(1.35f, 0.22f + n * 0.16f, 1.2f + n * 0.12f), Build.Mat(new Color(0.83f, 0.68f, 0.36f), 0.05f), "Grain");
            crates.Add(heap);
            return;
        }
        if (kind == 2)
        {
            for (int i = 0; i < n; i++)
                crates.Add(Build.Part(PrimitiveType.Cube, bed, new Vector3(0f, 0.2f + (i / 3) * 0.37f, -0.65f + (i % 3) * 0.48f), new Vector3(1.05f, 0.36f, 0.45f), Build.Mat(new Color(0.8f, 0.68f, 0.38f), 0.05f), "Bale"));
            return;
        }
        for (int i = 0; i < n; i++)
            crates.Add(Build.Part(PrimitiveType.Cube, bed, new Vector3(i % 2 == 0 ? -0.42f : 0.42f, 0.25f + (i / 4) * 0.5f, -0.55f + (i / 2 % 2) * 0.75f),
                new Vector3(0.75f, 0.45f, 0.65f), Build.Mat(new Color(0.62f, 0.45f, 0.26f), 0.1f), "Crate"));
    }

    // ---------------------------------------------------------------- trailer
    public VehicleTrailer Trailer { get; private set; }
    public virtual bool CanTow => Def != null && Def.tow;
    public float TrailerMass => Trailer != null ? Trailer.Def.mass : 0f;
    public float TrailerLength => Trailer != null ? Trailer.Def.length : 0f;
    public const float HitchRange = 2.6f;

    /// <summary>World position of the tow ball.</summary>
    public virtual Vector3 TowPoint
    {
        get
        {
            var a = Look != null ? Look.Anchor("hitch") : null;
            return a != null ? a.position : transform.TransformPoint(new Vector3(0f, 0.5f - rideHeight, BodyCenter.z - BodyHalfExtents.z - 0.12f));
        }
    }

    /// <summary>B: hitch the trailer behind the tow ball, or leave it here.</summary>
    public bool ToggleTrailer()
    {
        if (Trailer != null) return Unhitch(false);
        if (!CanTow) { Alert(Loc.T("This vehicle cannot pull a trailer")); return false; }
        if (Mathf.Abs(Speed) > 1.5f) { Alert(Loc.T("Stop to hitch or leave the trailer")); return false; }
        var t = VehicleTrailer.Nearest(TowPoint, HitchRange);
        if (t == null) { Alert(Loc.T("No trailer in reach - reverse up to its drawbar")); return false; }
        Hitch(t);
        Alert(Loc.T("Trailer hitched"));
        return true;
    }

    public void Hitch(VehicleTrailer t)
    {
        if (t == null || t.Tow != null) return;
        Trailer = t;
        t.Attach(this);
        RefreshSurface();
    }

    public bool Unhitch(bool force)
    {
        if (Trailer == null) return false;
        if (!force)
        {
            if (Mathf.Abs(Speed) > 1.5f) { Alert(Loc.T("Stop to hitch or leave the trailer")); return false; }
            if (CargoWeight > OwnCapacity + 0.5f) { Alert(Loc.T("Unload first: the load does not fit without the trailer")); return false; }
        }
        var t = Trailer;
        Trailer = null;
        t.Detach();
        if (!force) Alert(Loc.T("Trailer left here"));
        return true;
    }

    private void StepTrailer(float dt)
    {
        if (Trailer == null || dt <= 0f) return;
        // where the ball will be after this step (the body itself moves when physics runs), so there is no gap at speed
        Vector3 ball = rb.position + rb.linearVelocity * dt + chassis.Rotation(yaw) * transform.InverseTransformPoint(TowPoint);
        if (Trailer.Follow(ball, yaw, Speed, steerSmooth, dt)) return;
        Speed = 0f; chassis.Bump(0f);                                       // the trailer backed into something solid
        LastObstacleTime = Time.time;
    }

    private void PlaceTrailer() { if (Trailer != null) Trailer.PlaceBehind(TowPoint, yaw); }
    private void UnhitchOnDestroy() { if (Trailer != null && !quitting) Unhitch(true); }
}
