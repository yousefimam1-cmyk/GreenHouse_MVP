using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Vehicles and trailers the farm bought: the dealer's shop pages (category "Vehicles", unlocked by farm level), delivery,
/// selling, and keeping them: each one has an id ("3") under which fuel, wear, paint, wheels, cargo and distance are saved,
/// and "mazraa.vehicles.owned" lists what stands where ("3|pickup_double|x|y|z|yaw;..."). Saves from before have no such
/// key and load as a farm with its first truck and tractor. StateString / ApplyState carry the same list to co-op guests.
/// </summary>
[MazraaSystem(54)]
public class VehicleGarage : MonoBehaviour
{
    public const string OwnedKey = "mazraa.vehicles.owned", NextKey = "mazraa.vehicles.next", Category = "Vehicles";
    public const int MaxOwned = 12;
    public static VehicleGarage Instance { get; private set; }

    public class Owned
    {
        public string uid; public VehicleDef def; public CatalogueVehicle vehicle; public VehicleTrailer trailer;
        public Vector3 pos; public float yaw; public bool leased;
        public Transform Body => vehicle != null ? vehicle.transform : trailer != null ? trailer.transform : null;
    }

    private readonly List<Owned> owned = new List<Owned>();
    private readonly List<string> unknown = new List<string>();      // entries of vehicles this version does not know: kept as they are
    public IReadOnlyList<Owned> OwnedList => owned;
    public bool Loaded { get; private set; }
    private float wait = 0.6f, saveTimer = 20f;

    private void Awake() => Instance = this;
    private void OnEnable() => GameEvents.NewGameStarted += OnNewGame;
    private void OnDisable() => GameEvents.NewGameStarted -= OnNewGame;
    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void Start()
    {
        foreach (var d in VehicleCatalogue.ForSale(Regions.CurrentId))
        {
            var def = d;
            ShopCatalog.Register(new ShopEntry
            {
                id = "vehicle_" + def.id, category = Category,
                name = () => def.Name,
                detail = () => Detail(def),
                info = () => def.Info + (FarmLevel.Instance != null && FarmLevel.Instance.Level < def.level ? "\n" + string.Format(Loc.Raw("Needs farm level {0}"), def.level) : ""),
                price = () => def.price,
                blockReason = () => Instance != null ? Instance.Block(def) : "Not available",
                onBought = () => { if (Instance != null) Instance.Deliver(def); },
            });
            ShopCatalog.Register(new ShopEntry
            {
                id = "lease_vehicle_" + def.id, category = "Leasing",
                name = () => FcText.R(LeasedOf(def.id) != null ? "Give back" : "Lease") + ": " + def.Name,
                detail = () => "(+" + DayFee(def) + " " + FcText.R("SAR") + "/" + FcText.R("day") + ")",
                info = () => def.Info,
                price = () => LeasedOf(def.id) != null ? 0 : StartFee(def),
                blockReason = () => Instance == null ? "Not available" : LeasedOf(def.id) != null ? Instance.ReturnBlock(LeasedOf(def.id)) : Instance.Block(def),
                onBought = () =>
                {
                    if (EconomyManager.Instance != null) EconomyManager.Instance.KeepBuy();
                    if (Instance == null) return;
                    var mine = LeasedOf(def.id);
                    if (mine != null) Instance.GiveBack(mine); else { var o = Instance.Deliver(def); o.leased = true; Instance.Save(); GameEvents.RaiseCustom("leaseMachine", 1f); }
                },
            });
        }
    }

    private static string Detail(VehicleDef d)
    {
        var p = new List<string>();
        if (d.cargo > 0f) p.Add(Mathf.RoundToInt(d.cargo) + " " + Loc.Raw("kg"));
        if (!d.IsTrailer) p.Add(Mathf.RoundToInt(d.top) + " " + Loc.Raw("km/h"));
        if (d.tow) p.Add(Loc.Raw("pulls a trailer"));
        return "(" + string.Join(", ", p) + ")";
    }

    /// <summary>English Loc key of why it can't be bought now (null = it can).</summary>
    public string Block(VehicleDef d)
    {
        if (Count(d.id) > 0) return "Already owned";
        if (owned.Count >= MaxOwned) return "The farm yard is full of vehicles";
        if (FarmLevel.Instance != null && FarmLevel.Instance.Level < d.level) return "Reach a higher farm level first";
        return null;
    }

    public int Count(string defId) { int n = 0; foreach (var o in owned) if (o.def.id == defId) n++; return n; }
    /// <summary>The newest one of this model you own (the shop sells it back), or null.</summary>
    public Owned LastOf(string defId) => owned.FindLast(o => o.def.id == defId);
    public Owned Find(string uid) => owned.Find(o => o.uid == uid);
    public Owned Of(Vehicle v) => v == null ? null : owned.Find(o => o.vehicle == v);

    /// <summary>Buy with farm money (the shop's own path; on a co-op guest the host buys).</summary>
    public bool Buy(string defId) => EconomyManager.Instance != null && EconomyManager.Instance.TryBuy("vehicle_" + defId);

    private Owned Deliver(VehicleDef d)
    {
        Load();
        int next = Mathf.Max(1, SaveData.GetInt(NextKey, 1));
        foreach (var x in owned) if (int.TryParse(x.uid, out int u) && u >= next) next = u + 1;
        SaveData.SetInt(NextKey, next + 1);
        string uid = next.ToString(CultureInfo.InvariantCulture);
        Forget(uid);
        Vector3 at = DeliverySpot(d, out float yaw);
        var o = Spawn(uid, d, at, yaw);
        Save();
        GameEvents.RaiseCustom("buyVehicle", 1f);
        GameEvents.RaiseCustom("buyVehicle_" + d.id, 1f);
        if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(Loc.Display(Loc.Raw("Bought") + ": " + d.Name + " - " + Loc.Raw(atDealer ? "it stands at the dealership" : "delivered to the farm")));
        return o;
    }

    private bool atDealer;
    /// <summary>Beside the dealership when you buy there, else near the farm's loading bay; always on free, level ground.</summary>
    private Vector3 DeliverySpot(VehicleDef d, out float yaw)
    {
        yaw = 0f; atDealer = false;
        var me = Minimap.Anchor();
        Vector3 c = VehicleSpawner.Instance != null ? VehicleSpawner.Instance.LoadingBay : me != null ? me.position : Vector3.zero;
        if (FarmTruck.Instance != null) yaw = FarmTruck.Instance.Yaw;
        if (me != null && VehicleSpawner.Instance != null && (me.position - c).sqrMagnitude > 200f * 200f) { c = me.position; atDealer = true; }
        float need = Mathf.Max(2f, d.length * 0.5f + 0.4f);
        for (float r = 7f; r <= 42f; r += 3f)
            for (int k = 0; k < 16; k++)
            {
                Vector3 q = Build.OnGround(c + Quaternion.Euler(0f, k * 22.5f, 0f) * Vector3.forward * r);
                if (Fits(q, need)) return q;
            }
        return Build.OnGround(c + Vector3.right * 9f);
    }

    private static bool Fits(Vector3 q, float need)
    {
        if (!StuckRescue.Clear(q, need)) return false;
        foreach (var v in FindObjectsByType<Vehicle>(FindObjectsSortMode.None)) if (Near(v.transform.position, q, need + v.BodyHalfExtents.z + 0.5f)) return false;
        foreach (var t in VehicleTrailer.All) if (t != null && Near(t.transform.position, q, need + 3f)) return false;
        foreach (var p in ParkedImplement.All) if (p != null && Near(p.transform.position, q, need + 2.5f)) return false;
        if (FarmFields.Instance != null) foreach (var f in FarmFields.Instance.Fields) if (f.Contains(q, need)) return false;
        var z = DeliveryZone.LoadingBay;
        return z == null || !Near(z.transform.position, q, z.radius + need);   // keep the pad free
    }

    private static bool Near(Vector3 a, Vector3 b, float r) { a.y = b.y = 0f; return (a - b).sqrMagnitude < r * r; }

    private Owned Spawn(string uid, VehicleDef d, Vector3 pos, float yaw)
    {
        var o = new Owned { uid = uid, def = d, pos = pos, yaw = yaw };
        if (d.IsTrailer) o.trailer = VehicleTrailer.Create(d, uid, pos, yaw);
        else { o.vehicle = CatalogueVehicle.Create(d, uid, pos, yaw); VehicleConfig.Apply(o.vehicle); }
        owned.Add(o);
        NetIds.Clear();                                                       // names changed: index again when needed
        return o;
    }

    // ---------------- leasing: a start fee, then a fee every morning; give it back in the shop at any time ----------------

    public static int StartFee(VehicleDef d) => Mathf.Max(50, Mathf.RoundToInt(d.price * FieldLeases.MachineStart));
    public static int DayFee(VehicleDef d) => Mathf.Max(20, Mathf.RoundToInt(d.price * FieldLeases.MachineDay));
    public static Owned LeasedOf(string defId) => Instance != null ? Instance.owned.Find(o => o.leased && o.def.id == defId) : null;

    /// <summary>English Loc key of why a leased one can't go back right now (null = it can).</summary>
    public string ReturnBlock(Owned o)
    {
        var v = o != null ? o.vehicle : null;
        if (v != null && (v.IsDriving || v.RemoteDriven)) return "Get out first";
        if (v != null && v.CargoWeight > 0.5f) return "Unload first";
        return null;
    }

    /// <summary>Back to the dealer (host). What is still loaded goes to the farm store, so nothing is lost.</summary>
    public void GiveBack(Owned o)
    {
        if (o == null || !o.leased || !owned.Contains(o) || NetSession.IsClient) return;
        var v = o.vehicle != null ? (Vehicle)o.vehicle : o.trailer != null ? o.trailer.Tow : null;
        if (v != null && v.Cargo.Count > 0 && EconomyManager.Instance != null)
        {
            foreach (var kv in v.Cargo) EconomyManager.Instance.AddGood(kv.Key, kv.Value);
            v.ClearCargo();
        }
        Remove(o); Forget(o.uid); Save();
    }

    /// <summary>A new day: pay each lease, or it goes back (the farm's own truck and tractor always stay).</summary>
    public void PayLeases()
    {
        var eco = EconomyManager.Instance;
        if (eco == null || NetSession.IsClient) return;
        Load();
        foreach (var o in owned.ToArray())
        {
            if (!o.leased) continue;
            bool ok; using (Ledger.As(Ledger.Purchases)) ok = eco.Spend(DayFee(o.def));
            if (ok) continue;
            string name = o.def.Name;
            GiveBack(o);
            FcText.Say(name + ": " + FcText.R("the lease was not paid, the machine went back"));
        }
    }

    /// <summary>What the dealer pays: 60 % of the price, less for wear.</summary>
    public int SellValue(Owned o)
    {
        if (o == null) return 0;
        float cond = o.vehicle != null ? (o.vehicle.EngineCondition * 0.7f + o.vehicle.TyreCondition * 0.3f) : 1f;
        return Mathf.RoundToInt(o.def.price * 0.6f * (0.5f + 0.5f * cond) / 10f) * 10;
    }

    /// <summary>English Loc key of why it can't be sold (null = it can).</summary>
    public string SellBlock(Vehicle v)
    {
        var o = Of(v);
        if (o == null) return "The farm needs this one";
        if (o.leased) return "It is leased - give it back in the shop";
        if (NetSession.IsClient) return "Only the farm's owner can sell vehicles";
        if (v.IsDriving || v.RemoteDriven) return "Get out first";
        if (v.CargoWeight > 0.5f) return "Unload first";
        return null;
    }

    public int Sell(Vehicle v) => SellBlock(v) == null ? Sell(Of(v)) : 0;

    public int Sell(Owned o)
    {
        if (o == null || o.leased || !owned.Contains(o) || NetSession.IsClient) return 0;
        int value = SellValue(o);
        Remove(o); Forget(o.uid); Save();
        if (EconomyManager.Instance != null) using (Ledger.As(Ledger.Sales)) EconomyManager.Instance.AddMoney(value);
        return value;
    }

    private void Remove(Owned o)
    {
        owned.Remove(o);
        if (o.vehicle != null) { if (o.vehicle.IsDriving) o.vehicle.Exit(); o.vehicle.Unhitch(true); Destroy(o.vehicle.gameObject); }
        if (o.trailer != null) { if (o.trailer.Tow != null) o.trailer.Tow.Unhitch(true); Destroy(o.trailer.gameObject); }
        NetIds.Clear();
    }

    /// <summary>No saved trace of an id is left for the next vehicle that gets it.</summary>
    private static void Forget(string uid)
    {
        string id = "own_" + uid;
        foreach (var k in new[] { "mazraa.fuel.", "mazraa.wear.engine.", "mazraa.wear.tyre.", "mazraa.cargo.", VehicleWear.DustKey, VehicleWear.MudKey, VehicleConfig.PaintKey, VehicleConfig.WheelKey, VehicleSwitcher.DistKey, VehicleSwitcher.TimeKey })
            SaveData.DeleteKey(k + id);
    }

    // ---------------------------------------------------------------- saving
    private void Update()
    {
        if (!Loaded)
        {   // after the farm and (when there is one) the open world's ground exist
            wait -= Time.deltaTime;
            if (wait > 0f || (OpenWorld.Instance != null && !OpenWorld.Instance.IsBuilt && wait > -6f)) return;
            Load();
            return;
        }
        saveTimer -= Time.unscaledDeltaTime;
        if (saveTimer <= 0f) { saveTimer = 20f; Save(); }
    }

    private void Load()
    {
        if (Loaded) return;
        Loaded = true;
        foreach (var part in SaveData.GetString(OwnedKey, "").Split(';'))
        {
            if (string.IsNullOrEmpty(part)) continue;
            var f = part.Split('|');
            var d = f.Length >= 6 ? VehicleCatalogue.Find(f[1]) : null;
            if (d == null) { unknown.Add(part); continue; }
            if (Find(f[0]) == null) Spawn(f[0], d, new Vector3(F(f[2]), F(f[3]), F(f[4])), F(f[5])).leased = f.Length > 6 && f[6] == "L";
        }
    }

    public void Save()
    {
        if (!Loaded) return;
        string s = StateString();
        if (unknown.Count > 0) s = (s.Length > 0 ? s + ";" : "") + string.Join(";", unknown);
        if (SaveData.GetString(OwnedKey, "") == s) return;
        SaveData.SetString(OwnedKey, s);
        SaveData.Save();
    }

    private static float F(string s) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && !float.IsNaN(v) && !float.IsInfinity(v) ? v : 0f;
    private static string S(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>All owned vehicles in one line: uid|definition|x|y|z|yaw;... (also what a co-op host sends).</summary>
    public string StateString()
    {
        var parts = new List<string>();
        foreach (var o in owned)
        {
            var b = o.Body;
            if (b != null) { o.pos = b.position; o.yaw = o.vehicle != null ? o.vehicle.Yaw : o.trailer.Yaw; }
            parts.Add(o.uid + "|" + o.def.id + "|" + S(o.pos.x) + "|" + S(o.pos.y) + "|" + S(o.pos.z) + "|" + S(Mathf.Repeat(o.yaw, 360f)) + (o.leased ? "|L" : ""));
        }
        return string.Join(";", parts);
    }

    /// <summary>Co-op guest: make the yard equal to the host's list. Vehicles that stay are not touched (poses come with the players).</summary>
    public void ApplyState(string state)
    {
        Loaded = true;
        var keep = new HashSet<string>();
        foreach (var part in (state ?? "").Split(';'))
        {
            var f = part.Split('|');
            if (f.Length < 6) continue;
            var d = VehicleCatalogue.Find(f[1]);
            if (d == null) continue;
            keep.Add(f[0]);
            var o = Find(f[0]);
            if (o != null && o.def.id != d.id) { Remove(o); o = null; }
            if (o == null) o = Spawn(f[0], d, new Vector3(F(f[2]), F(f[3]), F(f[4])), F(f[5]));
            o.leased = f.Length > 6 && f[6] == "L";
        }
        for (int i = owned.Count - 1; i >= 0; i--) if (!keep.Contains(owned[i].uid)) Remove(owned[i]);
    }

    /// <summary>Guest left the host's farm: back to the own yard from the own save.</summary>
    public void RestoreLocal() { ApplyState(""); Loaded = false; wait = 0.2f; }

    private void OnNewGame()
    {
        for (int i = owned.Count - 1; i >= 0; i--) { var o = owned[i]; Remove(o); Forget(o.uid); }
        unknown.Clear();
        SaveData.DeleteKey(OwnedKey); SaveData.DeleteKey(NextKey);
        Loaded = true;
    }
}
