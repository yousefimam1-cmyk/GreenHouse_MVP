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
    public static float BaleKg(FarmField f) => f.Area < 3000f ? 20f : 250f;

    public static readonly List<Bale> All = new List<Bale>();
    private static bool dirty;
    private static float timer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { All.Clear(); dirty = false; timer = 0f; }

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
        var c = FcData.Crop(good);
        float feed = good == "silage" ? 0.12f : c != null ? c.feedPerKg : 0f;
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
        var truck = FarmTruck.Instance; var eco = EconomyManager.Instance;
        if (truck == null || eco == null || !truck.IsDriving) return;
        for (int i = All.Count - 1; i >= 0; i--)
        {
            var b = All[i];
            Vector3 d = b.pos - truck.transform.position; d.y = 0f;
            if (d.sqrMagnitude > TruckReach * TruckReach) continue;
            if (GrainFlow.Room(truck) < b.kg) { if (Time.time - fullSaid > 6f || Time.time < fullSaid) { fullSaid = Time.time; FcText.Say(FcText.R("The truck is full")); } return; }
            All.RemoveAt(i);
            if (b.go != null) Object.Destroy(b.go);
            float have; truck.Cargo.TryGetValue(b.good, out have);
            truck.Cargo[b.good] = have + b.kg;
            truck.SaveCargo();
            dirty = true;
            GameEvents.RaiseCustom("baleFetched", 1f);
            return;   // one after another
        }
    }
    private static float fullSaid = -10f;

    public static void Save()
    {
        if (!dirty) return;
        dirty = false;
        var parts = new List<string>();
        foreach (var b in All) parts.Add(F(b.pos.x) + "," + F(b.pos.y) + "," + F(b.pos.z) + "," + F(b.yaw) + "," + b.good + "," + F(b.kg));
        SaveData.SetString(FarmFields.P + "bales", string.Join(";", parts.ToArray()));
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
        dirty = false;
    }

    private static void Drop() { foreach (var b in All) if (b.go != null) Object.Destroy(b.go); All.Clear(); }
    public static void Clear() { Drop(); dirty = false; SaveData.DeleteKey(FarmFields.P + "bales"); }
    private static string F(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
    private static bool P(string s, out float v) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
}

/// <summary>A bale lying on the field: E carries it to the farm store.</summary>
public class FieldBale : Interactable
{
    private FieldBales.Bale bale;

    public static void Create(FieldBales.Bale b)
    {
        bool big = b.kg > 60f, wrapped = b.good == "silage";
        var go = new GameObject("Bale");
        go.transform.SetPositionAndRotation(b.pos, Quaternion.Euler(0f, b.yaw, 0f));
        go.layer = 7;
        var mat = wrapped ? Build.Mat(new Color(0.88f, 0.9f, 0.88f), 0.6f) : Build.Mat(b.good == "straw" ? new Color(0.82f, 0.7f, 0.38f) : new Color(0.52f, 0.56f, 0.28f), 0.05f);
        Vector3 size = big ? new Vector3(1.2f, 0.9f, 2.2f) : new Vector3(0.45f, 0.36f, 0.9f) * Mathf.Lerp(0.7f, 1f, b.kg / 20f);
        var body = Build.Part(PrimitiveType.Cube, go.transform, new Vector3(0f, size.y * 0.5f, 0f), size, mat, "Body");
        body.layer = 7;
        var c0 = body.GetComponent<Collider>(); if (c0 != null) Destroy(c0);
        if (!wrapped)
            for (int i = -1; i <= 1; i += 2)
            {
                var twine = Build.Part(PrimitiveType.Cube, go.transform, new Vector3(size.x * 0.25f * i, size.y * 0.5f, 0f), new Vector3(0.02f, size.y * 1.02f, size.z * 1.01f), Build.Mat(new Color(0.75f, 0.3f, 0.15f), 0.2f), "Twine");
                var c1 = twine.GetComponent<Collider>(); if (c1 != null) Destroy(c1);
            }
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;                       // looked at and picked up, never a wall for wheels
        box.center = new Vector3(0f, size.y * 0.5f, 0f); box.size = size;
        go.AddComponent<FieldBale>().bale = b;
        b.go = go;
    }

    public override string InteractionPrompt => bale == null ? "" : Loc.Display(FcText.R("[E] Carry to the store") + ": " + GrainFlow.GoodName(bale.good) + " " + bale.kg.ToString("F0") + " " + FcText.R("kg"));
    public override void Interact() { base.Interact(); FieldBales.Fetch(bale); }
}

/// <summary>Grain from the tank into the truck that is parked beside the harvester, with the levels of both to see.</summary>
public static class GrainFlow
{
    public const float Reach = 9f, KgPerSecond = 60f;
    private static float moved, said = -10f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { moved = 0f; said = -10f; }

    public static float Room(FarmTruck t) => t == null || EconomyManager.Instance == null ? 0f : Mathf.Max(0f, EconomyManager.Instance.TruckCapacity - t.CargoWeight);
    public static string GoodName(string id) { var eco = EconomyManager.Instance; var g = eco != null ? eco.Good(id) : null; return g != null ? EconomyManager.GoodName(g) : id; }

    /// <summary>Pour for dt seconds. Returns kg moved.</summary>
    public static float ToTruck(FarmFields ff, Tractor t, float dt)
    {
        var truck = FarmTruck.Instance;
        var tank = ff.Tank;
        if (truck == null || t == null || t.ActiveImplement != Implement.Harvester || tank.kg <= 0.01f || Mathf.Abs(t.Speed) > 1.2f || Mathf.Abs(truck.Speed) > 0.5f) { Finish(truck); return 0f; }
        Vector3 d = truck.transform.position - t.transform.position; d.y = 0f;
        if (d.sqrMagnitude > Reach * Reach) { Finish(truck); return 0f; }
        var good = EconomyManager.Instance != null ? EconomyManager.Instance.Good(tank.crop) : null;
        float weight = good != null ? Mathf.Max(0.05f, good.weight) : 1f;
        float kg = Mathf.Min(tank.kg, Mathf.Min(KgPerSecond * dt, Room(truck) / weight));
        if (kg <= 0.0001f)
        {
            Finish(truck);
            if (Time.time - said > 10f || Time.time < said) { said = Time.time; FcText.Say(FcText.R("The truck is full")); }
            return 0f;
        }
        float have; truck.Cargo.TryGetValue(tank.crop, out have);
        truck.Cargo[tank.crop] = have + kg;
        tank.kg -= kg; moved += kg;
        if (tank.kg <= 0.01f) { tank.kg = 0f; tank.crop = ""; Finish(truck); }
        return kg;
    }

    private static void Finish(FarmTruck truck)
    {
        if (moved <= 0f) return;
        float kg = moved; moved = 0f;
        if (truck != null) truck.SaveCargo();
        if (kg >= 1f) FcText.Say(FcText.R("Loaded into the truck") + ": " + kg.ToString("F0") + " " + FcText.R("kg"));
    }
}
