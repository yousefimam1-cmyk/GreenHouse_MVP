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

    // ---------------------------------------------------------------- what lies on the beds
    private BedLoad ownBed, trailerBed; private VehicleTrailer trailerOf;
    /// <summary>The load seen on the vehicle's own bed / on its trailer (null: none was ever shown).</summary>
    public BedLoad OwnBed => ownBed;
    public BedLoad TrailerBed => trailerBed;

    /// <summary>Co-op: grain poured into a friend's vehicle as the others see it (the load itself is his).</summary>
    public string SeenGood { get; private set; } public float SeenKg { get; private set; }
    public void See(string good, float kg) { if (SeenGood != good) SeenKg = 0f; SeenGood = good; SeenKg += kg; }

    /// <summary>The own bed is filled first, what is over goes on the trailer.</summary>
    private void UpdateCrates()
    {
        if (Trailer != trailerOf) { if (trailerBed != null && trailerOf != null) trailerBed.Clear(); trailerBed = null; trailerOf = Trailer; }
        if (Cargo.Count == 0 && ownBed == null && trailerBed == null && SeenKg <= 0f) return;
        if (SeenKg > 0f && (!RemoteDriven || Mathf.Abs(Speed) < 3f && DeliveryZone.Over(transform.position))) SeenKg = 0f;   // tipped or sold, or he got out
        float w = RemoteDriven ? SeenKg * GrainFlow.Weight(SeenGood) : Cargo.Count == 0 ? 0f : CargoWeight, own = OwnCapacity, dt = Time.deltaTime;
        string most = null; float top = 0f;
        foreach (var kv in Cargo) if (kv.Value > top) { top = kv.Value; most = kv.Key; }
        if (RemoteDriven) most = SeenKg > 0f ? SeenGood : null;
        if (cargoRoot != null && own > 0f)
        {
            if (ownBed == null) ownBed = new BedLoad(cargoRoot, Def);
            ownBed.Show(most, Mathf.Clamp01(w / own), dt);
        }
        if (Trailer == null || Trailer.Bed == null) return;
        if (trailerBed == null) trailerBed = new BedLoad(Trailer.Bed, Trailer.Def);
        trailerBed.Show(most, Mathf.Clamp01((w - own) / Mathf.Max(1f, Trailer.Def.cargo)), dt);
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
        if (NetSession.IsClient) return AskHitch();   // the host decides; it comes back with the "hitch" section
        if (Trailer != null) return Unhitch(false);
        if (!CanTow) { Alert(Loc.T("This vehicle cannot pull a trailer")); return false; }
        if (Mathf.Abs(Speed) > 1.5f) { Alert(Loc.T("Stop to hitch or leave the trailer")); return false; }
        var t = VehicleTrailer.Nearest(TowPoint, HitchRange);
        if (t == null) { Alert(Loc.T("No trailer in reach - reverse up to its drawbar")); return false; }
        Hitch(t);
        Alert(Loc.T("Trailer hitched"));
        return true;
    }

    private bool AskHitch()
    {
        string uid = "";
        if (Trailer == null)
        {
            var near = CanTow ? VehicleTrailer.Nearest(TowPoint, HitchRange) : null;
            if (near == null) { Alert(Loc.T(CanTow ? "No trailer in reach - reverse up to its drawbar" : "This vehicle cannot pull a trailer")); return false; }
            uid = near.Uid;
        }
        return NetActions.Do("vehicle.hitch", NetIds.Of(this), uid);
    }

    /// <summary>Host: hitch trailer uid to v, or ("") leave the one it pulls. Null when done, else why not.</summary>
    public static string HitchFor(Vehicle v, string uid)
    {
        if (v == null) return "This can't be done here";
        if (Mathf.Abs(v.Speed) > 1.5f) return "Stop to hitch or leave the trailer";
        if (string.IsNullOrEmpty(uid))
        {
            if (v.CargoWeight > v.OwnCapacity + 0.5f) return "Unload first: the load does not fit without the trailer";
            v.Unhitch(true);
        }
        else
        {
            VehicleTrailer t = null;
            foreach (var x in VehicleTrailer.All) if (x.Uid == uid) t = x;
            if (!v.CanTow || v.Trailer != null || t == null || t.Tow != null || Vector3.Distance(t.Eye, v.TowPoint) > HitchRange + 3f) return "No trailer in reach - reverse up to its drawbar";
            v.Hitch(t);
        }
        NetWorld.MarkDirty("hitch");
        return null;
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
