using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

/// <summary>
/// Pallets of goods and the tractor's pallet forks. E at the pallet stand beside the silo stacks a pallet of what the store
/// holds most of. Reverse the forks under it and raise them (V) to lift it; lower them beside the truck or a trailer and it is
/// loaded, to be sold where that good sells; lower them anywhere else and it stands there. No physics: a carried pallet is a
/// child of the forks. Lives on the grain silo. The host decides (also for a co-op guest on the tractor); the goods are saved with the pallet.
/// </summary>
public class PalletYard : MonoBehaviour, INetSection
{
    public class Pallet { public string good; public float kg, yaw; public Vector3 pos; public bool carried; public GameObject go; }

    public const float PalletKg = 250f, MinKg = 20f, Reach = 1.7f, ForkBack = 1.05f, TruckReach = 3.4f;
    public const int Max = 12;
    private const string Key = "mazraa.pallets";

    public static PalletYard Instance { get; private set; }
    public readonly List<Pallet> All = new List<Pallet>();
    public Pallet Carried => All.Find(p => p.carried);
    private bool wasLowered = true, loaded; private PalletStand stand;

    string INetSection.Id => "pallets";
    float INetSection.Every => 0.5f;

    private void Awake()
    {
        Instance = this;
        NetWorld.Register(this);
        NetActions.Register("pallet.stack", NetPermission.Helper, (who, a) => Stack(), 2f);
        NetActions.Register("pallet.store", NetPermission.Helper, (who, a) => a.Length > 0 ? Store(NetText.PI(a[0])) : null, 4f);
    }
    private void OnEnable() => GameEvents.NewGameStarted += Clear;
    private void OnDisable() => GameEvents.NewGameStarted -= Clear;
    private void OnDestroy() { if (Instance == this) Instance = null; }

    /// <summary>Where the forks' load sits on the ground.</summary>
    public static Vector3 ForkPoint(Tractor t) => t.HitchPoint - t.transform.forward * ForkBack;

    // beside the pad, where the stand, the pallet and the tractor backing up to it are clear of the bin's legs and the tank
    private static PalletStand MakeStand(Transform silo)
    {
        Vector3[] sides = { new Vector3(-3.8f, 0f, 0f), new Vector3(0f, 0f, 4.8f), new Vector3(4.6f, 0f, 0f), new Vector3(0f, 0f, -5f), new Vector3(-5.5f, 0f, 3f), new Vector3(-5.5f, 0f, -3f) };
        foreach (float turn in new[] { 0f, 90f, 180f, -90f })
            foreach (var side in sides)
            {
                Vector3 at = Build.OnGround(silo.position + silo.rotation * side); var rot = Quaternion.Euler(0f, silo.eulerAngles.y + turn, 0f);
                if (StuckRescue.Clear(at, 0.5f) && StuckRescue.Clear(Build.OnGround(at + rot * new Vector3(0f, 0f, 1.6f)), 1.2f) && StuckRescue.Clear(Build.OnGround(at + rot * new Vector3(0f, 0f, 4.2f)), 1.2f))
                    return PalletStand.Create(at, rot.eulerAngles.y);
            }
        return PalletStand.Create(Build.OnGround(silo.position + silo.rotation * sides[0]), silo.eulerAngles.y);
    }

    private void Update()
    {
        if (!loaded)
        {   // after the silo has found its place
            if (GrainSilo.Instance == null || EconomyManager.Instance == null) return;
            loaded = true;
            var silo = GrainSilo.Instance.transform;
            stand = MakeStand(silo);
            if (!NetSession.IsClient) Read(SaveData.GetString(Key, ""));
        }
        Tick();
    }

    public void Tick()
    {
        var t = Tractor.Instance;
        if (t == null) return;
        bool forks = t.ActiveImplement == Implement.Forks, lowered = !forks || t.ImplementLowered;
        var c = Carried;
        if (!NetSession.IsClient)
        {
            if (c != null && (lowered || !forks)) PutDown(t, c, forks);
            else if (c == null && forks && wasLowered && !lowered) Lift(t);
        }
        wasLowered = lowered;
        c = Carried;
        if (c != null && c.go != null && forks)
        {
            var fork = t.Visual(Implement.Forks);
            if (fork != null && c.go.transform.parent != fork.transform)
            {
                c.go.transform.SetParent(fork.transform, false);
                c.go.transform.localPosition = new Vector3(0f, -ImplementModel.HitchHeight + 0.06f, -ForkBack); c.go.transform.localRotation = Quaternion.identity;
            }
        }
    }

    private void Lift(Tractor t)
    {
        Vector3 at = ForkPoint(t);
        Pallet best = null; float near = Reach;
        foreach (var p in All) { float d = Flat(p.pos, at); if (d < near) { near = d; best = p; } }
        if (best == null) return;
        best.carried = true; Save();
        Say(FcText.R("Pallet lifted") + ": " + Label(best));
    }

    private void PutDown(Tractor t, Pallet p, bool forks)
    {
        Vector3 at = forks ? ForkPoint(t) : t.HitchPoint - t.transform.forward * 1.6f;
        p.carried = false;
        var truck = forks ? TruckAt(t, at, p.kg) : null;
        if (truck != null)
        {
            float have; truck.Cargo.TryGetValue(p.good, out have);
            truck.Cargo[p.good] = have + p.kg; truck.SaveCargo();
            Remove(p);
            Say(FcText.R("Loaded into the truck") + ": " + Label(p));
            GameEvents.RaiseCustom("palletLoaded", p.kg);
            return;
        }
        p.pos = Build.OnGround(at); p.yaw = t.transform.eulerAngles.y;
        Place(p); Save();
    }

    /// <summary>The truck or trailer tow vehicle beside the forks with room for this much, or null.</summary>
    private static Vehicle TruckAt(Tractor t, Vector3 at, float kg)
    {
        foreach (var v in FindObjectsByType<Vehicle>(FindObjectsSortMode.None))
        {
            if (v == t || !v.CanCarry) continue;
            bool near = Flat(v.cargoRoot != null ? v.cargoRoot.position : v.transform.position, at) < TruckReach
                || (v.Trailer != null && Flat(v.Trailer.transform.position, at) < TruckReach);
            if (!near) continue;
            if (v.CargoCapacity - v.CargoWeight + 0.01f >= kg) return v;
            Say(FcText.R("The truck is full"));
        }
        return null;
    }

    /// <summary>The good the next pallet takes: the one the store holds most of.</summary>
    public static string NextGood(out float kg)
    {
        kg = 0f; string best = null;
        var eco = EconomyManager.Instance;
        if (eco == null) return null;
        foreach (var g in eco.Data.goods) { float s = eco.Stored(g.id); if (s >= MinKg && s > kg) { kg = s; best = g.id; } }
        kg = Mathf.Min(kg, PalletKg);
        return best;
    }

    /// <summary>Host: one pallet from the store onto the stand. Null when done, else the reason (English key).</summary>
    public string Stack()
    {
        if (stand == null) return "Nothing to do here";
        if (All.Count >= Max) return "There are too many pallets already";
        var spot = stand.transform.position + stand.transform.forward * 1.6f;
        if (All.Exists(p => !p.carried && Flat(p.pos, spot) < 1.2f)) return "Move the pallet on the stand first";
        float kg; string good = NextGood(out kg);
        if (good == null || !EconomyManager.Instance.TakeGood(good, kg)) return "Nothing in the store to put on a pallet";
        var pal = new Pallet { good = good, kg = kg, pos = Build.OnGround(spot), yaw = stand.transform.eulerAngles.y };
        All.Add(pal); Place(pal); Save();
        return null;
    }

    /// <summary>Host: a standing pallet back into the store.</summary>
    public string Store(int index)
    {
        if (index < 0 || index >= All.Count || All[index].carried) return "Nothing to do here";
        var p = All[index];
        EconomyManager.Instance.AddGood(p.good, p.kg);
        Remove(p);
        return null;
    }

    public static string Label(Pallet p) => GrainFlow.GoodName(p.good) + " " + p.kg.ToString("F0") + " " + FcText.R("kg");
    private static void Say(string s) => FcText.Say(s);
    private static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0f; return (a - b).magnitude; }

    private void Remove(Pallet p) { All.Remove(p); if (p.go != null) Destroy(p.go); Save(); }

    private static void Place(Pallet p)
    {
        if (p.go == null) p.go = PalletSpot.Create(p);
        p.go.transform.SetParent(null, false);
        p.go.transform.SetPositionAndRotation(p.pos, Quaternion.Euler(0f, p.yaw, 0f));
    }

    private string Write()
    {
        var sb = new StringBuilder();
        foreach (var p in All)
        {
            var pos = p.carried && p.go != null ? p.go.transform.position : p.pos;
            sb.Append(p.good).Append('|').Append(S(p.kg)).Append('|').Append(S(pos.x)).Append('|').Append(S(pos.y)).Append('|').Append(S(pos.z)).Append('|').Append(S(p.yaw)).Append(p.carried ? "|c" : "|").Append(';');
        }
        return sb.ToString();
    }

    private void Read(string state)
    {
        foreach (var p in All) if (p.go != null) Destroy(p.go);
        All.Clear();
        foreach (var part in (state ?? "").Split(';'))
        {
            var f = part.Split('|');
            if (f.Length < 6) continue;
            var p = new Pallet { good = f[0], kg = F(f[1]), pos = new Vector3(F(f[2]), F(f[3]), F(f[4])), yaw = F(f[5]) };
            if (p.kg <= 0f) continue;
            // a guest shows it on the forks as the host does; a loaded game finds it standing on the ground
            p.carried = NetSession.IsClient && f.Length > 6 && f[6] == "c";
            if (!p.carried) p.pos = Build.OnGround(p.pos);
            All.Add(p); Place(p);
        }
    }

    public void Save()
    {
        if (!loaded || NetSession.IsClient) return;
        SaveData.SetString(Key, Write()); SaveData.Save();
    }

    private void Clear() { Read(""); SaveData.DeleteKey(Key); wasLowered = true; }

    public string Capture() => Write();
    public void Apply(string data) => Read(data);
    public void OnEvent(string data) { }
    public void RestoreLocal() => Read(SaveData.GetString(Key, ""));

    private static float F(string s) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && !float.IsNaN(v) && !float.IsInfinity(v) ? v : 0f;
    private static string S(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
}
