using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Bales: the baler fills its chamber from the swath (or the straw behind the combine) and drops a bale where it is. A swath that
/// dried in the sun gives hay, one baled green is wrapped as silage. Bales lie on the field (saved) until they are fetched: with
/// the truck beside them they are loaded, on foot E carries one to the farm store, and the hired field hand brings them in.
/// </summary>
public static class FieldBales
{
    public class Bale { public Vector3 pos; public float yaw, kg; public string good; public GameObject go; }

    public const float HayDry = 0.6f, TruckReach = 3.4f;
    public const int Max = 240;
    /// <summary>Small square bales (the ones people carry) on small fields, big ones on large land.</summary>
    public static float BaleKg(FarmField f) => f.Area < 3000f ? 75f : 250f;

    public static readonly List<Bale> All = new List<Bale>();
    private static bool dirty;
    private static float timer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { All.Clear(); unfed.Clear(); dirty = false; timer = 0f; }

    /// <summary>Goods of one baler stroke on a field: into the chamber, full bales drop behind it.</summary>
    public static void Drop(FarmField f, Dictionary<string, float> got, Vector3 at)
    {
        bool dry = f.swathDry >= HayDry;
        foreach (var kv in got)
        {
            if (kv.Value <= 0f) continue;
            string good = kv.Key == "straw" || dry ? kv.Key : "silage";
            if (f.chamberGood != good) { if (f.chamberKg > 1f) Add(f.chamberGood, f.chamberKg, at, f.yaw); f.chamberKg = 0f; f.chamberGood = good; }
            f.chamberKg += kv.Value;
        }
        float size = BaleKg(f);
        int n = 0;
        while (f.chamberKg >= size) { f.chamberKg -= size; Add(f.chamberGood, size, at + f.Rotation * new Vector3((n % 3 - 1) * 0.9f, 0f, -0.9f * (n / 3)), f.yaw); n++; }
        int left;
        FieldWork.Done(f, FieldTool.Baler, null, out left);
        if (left == 0 && f.chamberKg > 1f) { Add(f.chamberGood, f.chamberKg, at, f.yaw); f.chamberKg = 0f; }   // the last, smaller one
        f.SaveDirty = true;
    }

    public static void Add(string good, float kg, Vector3 at, float yaw)
    {
        if (All.Count >= Max) { Store(good, kg); return; }
        var b = new Bale { good = good, kg = kg, pos = Build.OnGround(at), yaw = yaw };
        All.Add(b);
        FieldBale.Create(b);
        dirty = true;
        GameEvents.RaiseCustom("baleMade", 1f);
    }

    /// <summary>One bale into the farm store (fodder also fills the feed store).</summary>
    private static void Store(string good, float kg)
    {
        var eco = EconomyManager.Instance;
        if (eco == null) return;
        eco.AddGood(good, kg);
        Fodder(good, kg);
    }

    private static void Fodder(string good, float kg)
    {
        var eco = EconomyManager.Instance;
        if (eco == null) return;
        var c = FcData.Crop(good);
        float feed = good == "silage" ? 0.012f : c != null ? c.feedPerKg : 0f;
        if (feed > 0f) eco.AddFeed(kg * feed);
    }

    public static void Fetch(Bale b)
    {
        if (b == null || !All.Remove(b)) return;
        if (b.go != null) Object.Destroy(b.go);
        dirty = true;
        Store(b.good, b.kg);
        GameEvents.RaiseCustom("baleFetched", 1f);
    }

    public static float FetchAll() { float kg = 0f; while (All.Count > 0) { kg += All[All.Count - 1].kg; Fetch(All[All.Count - 1]); } return kg; }

    /// <summary>The hired field hand brings one bale in.</summary>
    public static bool HandPick(out Vector3 where)
    {
        where = Vector3.zero;
        if (All.Count == 0) return false;
        where = All[0].pos;
        Fetch(All[0]);
        return true;
    }

    /// <summary>The truck beside a bale loads it (4 times a second).</summary>
    public static void Tick()
    {
        timer -= Time.deltaTime;
        if (timer > 0f || All.Count == 0) return;
        timer = 0.25f;
        var truck = Vehicle.Current; var eco = EconomyManager.Instance;
        if (truck == null || eco == null || !truck.CanCarry) return;
        for (int i = All.Count - 1; i >= 0; i--)
        {
            var b = All[i];
            Vector3 d = b.pos - truck.transform.position; d.y = 0f;
            if (d.sqrMagnitude > TruckReach * TruckReach) continue;
            if (GrainFlow.Room(truck) < b.kg * GrainFlow.Weight(b.good)) { if (Time.time - fullSaid > 6f || Time.time < fullSaid) { fullSaid = Time.time; FcText.Say(FcText.R("The truck is full")); } return; }
            All.RemoveAt(i);
            if (b.go != null) Object.Destroy(b.go);
            float have; truck.Cargo.TryGetValue(b.good, out have);
            truck.Cargo[b.good] = have + b.kg;
            truck.SaveCargo();
            float owed; unfed.TryGetValue(b.good, out owed); unfed[b.good] = owed + b.kg;   // it is feed once it is home, not on the road to the market
            dirty = true;
            GameEvents.RaiseCustom("baleFetched", 1f);
            return;   // one after another
        }
    }
    private static float fullSaid = -10f;
    private static readonly Dictionary<string, float> unfed = new Dictionary<string, float>();

    /// <summary>Goods tipped at the farm: bales fetched from the field now fill the feed store. had = kg on the vehicle before.</summary>
    public static void Arrived(string good, float kg, float had)
    {
        float owed;
        if (!unfed.TryGetValue(good, out owed)) return;
        owed = Mathf.Min(owed, had);
        float take = Mathf.Min(owed, kg);
        Fodder(good, take);
        if (owed - take > 0.001f) unfed[good] = owed - take; else unfed.Remove(good);
        dirty = true;
    }

    public static void Save()
    {
        if (!dirty) return;
        dirty = false;
        var parts = new List<string>();
        foreach (var b in All) parts.Add(F(b.pos.x) + "," + F(b.pos.y) + "," + F(b.pos.z) + "," + F(b.yaw) + "," + b.good + "," + F(b.kg));
        SaveData.SetString(FarmFields.P + "bales", string.Join(";", parts.ToArray()));
        parts.Clear();
        foreach (var kv in unfed) parts.Add(kv.Key + "," + F(kv.Value));
        SaveData.SetString(FarmFields.P + "unfed", string.Join(";", parts.ToArray()));
    }

    public static void Load()
    {
        Drop();
        foreach (var s in SaveData.GetString(FarmFields.P + "bales", "").Split(';'))
        {
            var p = s.Split(',');
            float x, y, z, yaw, kg;
            if (p.Length != 6 || !P(p[0], out x) || !P(p[1], out y) || !P(p[2], out z) || !P(p[3], out yaw) || !P(p[5], out kg) || kg <= 0f) continue;
            var b = new Bale { pos = new Vector3(x, y, z), yaw = yaw, good = p[4], kg = kg };
            All.Add(b); FieldBale.Create(b);
        }
        unfed.Clear();
        foreach (var s in SaveData.GetString(FarmFields.P + "unfed", "").Split(';'))
        {
            var p = s.Split(','); float kg;
            if (p.Length == 2 && P(p[1], out kg) && kg > 0f) unfed[p[0]] = kg;
        }
        dirty = false;
    }

    private static void Drop() { foreach (var b in All) if (b.go != null) Object.Destroy(b.go); All.Clear(); }
    public static void Clear() { Drop(); unfed.Clear(); dirty = false; SaveData.DeleteKey(FarmFields.P + "bales"); SaveData.DeleteKey(FarmFields.P + "unfed"); }
    private static string F(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
    private static bool P(string s, out float v) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
}

/// <summary>Grain from the tank into the truck that is parked beside the harvester, with the levels of both to see.</summary>
public static class GrainFlow
{
    public const float Reach = 9f, KgPerSecond = 60f;
    private static float moved, said = -10f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { moved = 0f; said = ranAt = -10f; carrier = into = null; carrierAt = -10f; }

    /// <summary>Room one kg takes on a vehicle (the same as the loading bay counts).</summary>
    public static float Weight(string good) { var g = EconomyManager.Instance != null ? EconomyManager.Instance.Good(good) : null; return g != null ? Mathf.Max(0.05f, FarmProjects.RoomOf(g.id, g.weight)) : 1f; }

    /// <summary>The machine whose tank this is now: the combine or harvester you drive, else the one that was left standing.</summary>
    public static Vehicle Machine()
    {
        if (Vehicle.Current is CombineVehicle) return Vehicle.Current;
        foreach (var c in CombineVehicle.All) if (c != null && c.RemoteDriven) return c;   // a friend threshes
        var t = Tractor.Instance;
        if (t != null && t.ActiveImplement == Implement.Harvester && (Vehicle.Current == t || t.AutoPilot != null)) CombineVehicle.Forget();   // the tractor's harvester works now
        return CombineVehicle.Last != null ? CombineVehicle.Last : (Vehicle)t;
    }

    /// <summary>Grain is running over right now.</summary>
    public static bool Running => Time.time - ranAt < 0.3f && Time.time >= ranAt;
    private static float ranAt = -10f;

    public static float Room(Vehicle t) => t == null || EconomyManager.Instance == null ? 0f : Mathf.Max(0f, t.CargoCapacity - (t.RemoteDriven ? t.SeenKg * Weight(t.SeenGood) : t.CargoWeight));

    private static float carrierAt = -10f; private static Vehicle carrier;

    /// <summary>The nearest standing vehicle with a bed beside the machine, its trailer counts too (looked up four times a second).</summary>
    public static Vehicle Carrier(Vehicle from)
    {
        if (Time.time - carrierAt < 0.25f && Time.time >= carrierAt && carrier != null && Near(carrier, from) <= Reach) return carrier;
        carrierAt = Time.time; carrier = null;
        float best = Reach;
        Try(FarmTruck.Instance, from, ref best);
        var g = VehicleGarage.Instance;
        if (g != null) foreach (var o in g.OwnedList) Try(o.vehicle, from, ref best);
        return carrier;
    }

    private static void Try(Vehicle v, Vehicle from, ref float best)
    {
        if (v == null || v == from || !v.CanCarry) return;
        float d = Near(v, from);
        if (Mathf.Abs(v.Speed) > 0.5f && !Alongside(v, from)) return;
        if (d <= best) { best = d; carrier = v; }
    }

    /// <summary>Both roll side by side at the same pace: the grain may run while they drive.</summary>
    public static bool Alongside(Vehicle v, Vehicle from) => v != null && from is CombineVehicle && Mathf.Abs(v.Speed - from.Speed) < 1.6f && Mathf.Abs(from.Speed) < CombineVehicle.WorkSpeed + 1.5f
        && Mathf.Abs(Mathf.DeltaAngle(v.transform.eulerAngles.y, from.transform.eulerAngles.y)) < 35f && Near(v, from) < 7f;

    /// <summary>Both stand, or they drive alongside each other.</summary>
    public static bool Meet(Vehicle v, Vehicle from) => v != null && (Mathf.Abs(from.Speed) <= 1.2f && Mathf.Abs(v.Speed) <= 0.5f || Alongside(v, from));

    private static float Near(Vehicle v, Vehicle from)
    {
        Vector3 a = v.transform.position - from.transform.position; a.y = 0f;
        float d = a.magnitude;
        if (v.Trailer != null) { a = v.Trailer.transform.position - from.transform.position; a.y = 0f; d = Mathf.Min(d, a.magnitude); }
        return d;
    }

    public static string GoodName(string id) { var eco = EconomyManager.Instance; var g = eco != null ? eco.Good(id) : null; return g != null ? EconomyManager.GoodName(g) : id; }

    /// <summary>Pour for dt seconds into the vehicle (or its trailer) beside the machine. Returns kg moved; what leaves the tank arrives.</summary>
    public static float Pour(FarmFields ff, Vehicle t, float dt)
    {
        var tank = ff.Tank;
        if (t == null || !(t is CombineVehicle || (t is Tractor tr && tr.ActiveImplement == Implement.Harvester)) || tank.kg <= 0.01f) { Finish(into); return 0f; }
        var truck = Carrier(t);
        if (truck == null || !Meet(truck, t)) { Finish(into); return 0f; }
        var combine = t as CombineVehicle;
        if (combine != null && !combine.PipeReady) return 0f;   // first the pipe swings out
        into = truck;
        float weight = Weight(tank.crop);
        float kg = Mathf.Min(tank.kg, Mathf.Min(KgPerSecond * dt, Room(truck) / weight));
        if (kg <= 0.0001f)
        {
            Finish(truck);
            if (Time.time - said > 10f || Time.time < said) { said = Time.time; FcText.Say(FcText.R("The truck is full")); }
            return 0f;
        }
        if (truck.RemoteDriven) GuestLoad.Give(truck, tank.crop, kg);   // a friend's truck: he keeps his own load
        else { float have; truck.Cargo.TryGetValue(tank.crop, out have); truck.Cargo[tank.crop] = have + kg; }
        tank.kg -= kg; moved += kg; ranAt = Time.time;
        if (tank.kg <= 0.01f) { tank.kg = 0f; tank.crop = ""; Finish(truck); }
        return kg;
    }

    private static Vehicle into;

    private static void Finish(Vehicle truck)
    {
        if (moved <= 0f) return;
        float kg = moved; moved = 0f;
        GuestLoad.Flush();
        if (truck != null && !truck.RemoteDriven) truck.SaveCargo();
        if (kg >= 1f) FcText.Say(FcText.R("Loaded") + ": " + kg.ToString("F0") + " " + FcText.R("kg"));
    }
}
