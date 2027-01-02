using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Borrow an NPC's car: stand by it, ask politely, drive it like any other vehicle (a CatalogueVehicle with the same model
/// and paint), leave it anywhere (the owner fetches it) or bring it back for a thank-you. One car on a farm at a time.
/// The whole of it is one saved line; in co-op the host keeps that line and everybody draws it.
/// </summary>
public class BorrowedCar : MonoBehaviour
{
    public const string Uid = "borrow", Key = "mazraa.borrow", ThanksKey = "mazraa.borrow.thanks", AskKey = "mazraa.borrow.asks";
    public const float Reach = 3.6f, StopReach = 7f, AwayDistance = 150f, AwaySeconds = 45f, BackDistance = 15f;
    public const int Thanks = 40, FeeMost = 200;

    public static BorrowedCar Instance { get; private set; }
    public CatalogueVehicle Car { get; private set; }
    public Transform Owner { get; private set; }
    /// <summary>The line a guest was told by the host (a guest saves nothing).</summary>
    public string Remote = "";

    private static bool Guest => NetSession.IsClient;
    public string Record => Guest ? Remote : SaveData.GetString(Key, "");
    public bool Lent => Record.Length > 0;

    private TrafficVehicle near; private TownCar nearTown; private TrafficSim.Car nearCar;
    private readonly List<GameObject> hidden = new List<GameObject>();
    private TrafficSim.Car coming; private bool refusedLast; private float away, tick, ownerLook;
    private int impacts;

    private void Awake()
    {
        Instance = this;
        gameObject.AddComponent<NeighbourCars>();
        Vehicle.HornChanged += OnHorn;
        NetActions.Register("car.borrow", NetPermission.Helper, (who, a) => a.Length == 1 ? Lend(a[0]) : "This can't be done here");
        WorldClock.DayStarted += OnDay; GameEvents.NewGameStarted += OnNewGame;
    }

    private void OnDestroy() { Vehicle.HornChanged -= OnHorn; WorldClock.DayStarted -= OnDay; GameEvents.NewGameStarted -= OnNewGame; if (Instance == this) Instance = null; }

    private void OnHorn(Vehicle v, bool on) { if (on && v != null && v.IsDriving && !Lent) { var c = Coming(v.transform.position, 35f, false); if (c != null) Stop(c); } }

    /// <summary>The nearest moving car of the traffic around p (towards: only one that is on its way to p).</summary>
    private static TrafficSim.Car Coming(Vector3 p, float reach, bool towards)
    {
        var traffic = WorldTraffic.Instance;
        if (traffic == null || traffic.Sim == null) return null;
        TrafficSim.Car best = null;
        foreach (var c in traffic.Sim.Cars)
        {
            if (c.waited || c.speed < 1f) continue;
            float d = Flat(c.pos, p);
            if (d >= reach) continue;
            if (towards) { float ahead = Vector3.Dot(new Vector3(p.x - c.pos.x, 0f, p.z - c.pos.z), Quaternion.Euler(0f, c.yaw, 0f) * Vector3.forward); if (ahead < 4f || d * d - ahead * ahead > 144f) continue; }
            reach = d; best = c;
        }
        return best;
    }

    private void Stop(TrafficSim.Car c) { c.hold = 15f; c.waited = true; coming = null; }
    /// <summary>A hand up at a car on its way: it pulls up.</summary>
    public void Wave() { if (coming != null) Stop(coming); }
    /// <summary>Is the car that is out the one that stood here?</summary>
    public bool LentFrom(Vector3 p) { var f = Parts(Record); return f != null && Flat(p, new Vector3(F(f[6]), 0f, F(f[7]))) < 3f; }

    private void OnNewGame() { SaveData.DeleteKey(Key); SaveData.DeleteKey(ThanksKey); SaveData.DeleteKey(AskKey); Despawn(); }
    private void OnDay(int d) { if (!Guest && Lent && Car != null && Idle) End(false); }

    private bool Idle => Car != null && !Car.IsDriving && !Car.RemoteDriven;

    // ------------------------------------------------------------------ the record: region|model|paint|x|z|yaw|ox|oz|oyaw|away

    private static string N(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
    private static float F(string s) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && !float.IsNaN(v) && !float.IsInfinity(v) ? v : 0f;

    public static string Line(string region, VehicleDef d, Color? paint, Vector3 p, float yaw)
        => string.Join("|", new[] { region, d.id, paint.HasValue ? ColorUtility.ToHtmlStringRGB(paint.Value) : "", N(p.x), N(p.z), N(yaw), N(p.x), N(p.z), N(yaw), "0" });

    private static string[] Parts(string line) { var f = (line ?? "").Split('|'); return f.Length == 10 && VehicleCatalogue.Find(f[1]) != null ? f : null; }

    private void Write(string[] f)
    {
        string line = f == null ? "" : string.Join("|", f);
        if (line == SaveData.GetString(Key, "")) return;
        if (line.Length == 0) SaveData.DeleteKey(Key); else SaveData.SetString(Key, line);
        NetWorld.MarkDirty("borrow");
    }

    /// <summary>Host / alone: the owner agrees to lend (one car at a time). Null when done, else why not.</summary>
    public string Lend(string line)
    {
        if (Lent) return "A borrowed car is already out";
        var f = Parts(line);
        if (f == null) return "This can't be done here";
        var d = VehicleCatalogue.Find(f[1]);
        SaveData.SetFloat("mazraa.fuel.own_" + Uid, d.fuel * 0.35f);   // not much in it, never none
        SaveData.DeleteKey("mazraa.wear.engine.own_" + Uid); SaveData.DeleteKey("mazraa.wear.tyre.own_" + Uid);
        Write(f); away = 0f;
        Sync();
        SaveData.Save();
        return null;
    }

    /// <summary>Make the vehicle and its owner match the record (after a load, a host's message or a change).</summary>
    public void Sync()
    {
        var w = OpenWorld.Instance;
        if (w == null || !w.IsBuilt) return;
        var f = Parts(Record);
        if (f != null && f[0] != w.BuiltRegion) { if (!Guest) Write(null); f = null; }   // another map: the owner has it back
        if (f == null) { Despawn(); return; }
        var d = VehicleCatalogue.Find(f[1]);
        if (Car != null && Car.Def.id != d.id) Despawn();
        if (Car != null) return;
        Color? paint = ColorUtility.TryParseHtmlString("#" + f[2], out var c) ? c : (Color?)null;
        var p = new Vector3(F(f[3]), 0f, F(f[4])); p.y = w.GroundY(p);
        Car = CatalogueVehicle.Create(d, Uid, p, F(f[5]), paint);
        impacts = Car.ImpactCount;
    }

    private void Despawn()
    {
        if (Car != null)
        {
            if (Car.IsDriving) Car.Exit();
            Car.Unhitch(true);
            Car.gameObject.SetActive(false); Destroy(Car.gameObject); Car = null;
        }
        if (Owner != null) { Owner.gameObject.SetActive(false); Destroy(Owner.gameObject); Owner = null; }
        foreach (var g in hidden) if (g != null) g.SetActive(true);
        hidden.Clear();
    }

    /// <summary>The driver got out of the borrowed car.</summary>
    public static void Parked() { if (Instance != null) Instance.tick = 0f; }

    // ------------------------------------------------------------------ asking

    public static bool Borrowable(VehicleDef d) => d != null && d.kind != "bus" && d.id != "microbus" && d.id != "school_bus";

    /// <summary>The button beside a standing car, on foot and with nothing else to use.</summary>
    public static string Prompt => Instance == null ? null : Instance.near != null ? Glyphs.Apply(Loc.T("[E] Borrow the car")) : Instance.coming != null ? Glyphs.Apply(Loc.T("[E] Wave the car down")) : null;

    private static bool OnFoot(out Transform player)
    {
        player = null;
        if (Vehicle.Current != null || AnimalRide.Riding || UIManager.Instance != null && UIManager.Instance.IsUIOpened) return false;
        if (!string.IsNullOrEmpty(InteractionController.CurrentPrompt) || CutsceneDirector.Busy) return false;
        player = Minimap.Anchor();
        return player != null;
    }

    private static float Flat(Vector3 a, Vector3 b) { float x = a.x - b.x, z = a.z - b.z; return Mathf.Sqrt(x * x + z * z); }

    /// <summary>Who is beside the player: a moving car of the traffic stops for them (once), a standing one can be asked.</summary>
    public void Look(Transform player)
    {
        near = null; nearTown = null; nearCar = null; coming = null;
        if (player == null || Lent) return;
        Vector3 at = player.position; var traffic = WorldTraffic.Instance; float best = Reach;
        foreach (var t in TrafficVehicle.All)
        {
            if (t == null || !t.isActiveAndEnabled || !Borrowable(t.Def) || OnShow(t.transform)) continue;
            float d = Flat(t.transform.position, at);
            if (d > StopReach + t.Length * 0.5f) continue;
            var car = traffic != null ? traffic.CarOf(t.transform) : null;
            if (car != null && !car.waited && car.speed > 0.3f) { car.hold = 12f; car.waited = true; }
            var town = car == null ? t.GetComponentInParent<TownCar>() : null;
            if (town != null) town.Hold();
            // measured from the car's side, not its middle: a long one is asked at the door
            Vector3 local = t.transform.InverseTransformPoint(at); local.y = 0f;
            float gap = new Vector3(Mathf.Max(0f, Mathf.Abs(local.x) - t.Def.width * 0.5f), 0f, Mathf.Max(0f, Mathf.Abs(local.z) - t.Length * 0.5f)).magnitude;
            if (gap >= best || car != null && car.speed > 0.3f || town != null && town.Speed > 0.3f) continue;
            best = gap; near = t; nearCar = car; nearTown = town;
        }
        if (near == null) coming = Coming(at, 45f, true);
    }

    // the dealer's own machines (behind glass, for sale) are nobody's to lend
    private static bool OnShow(Transform t) { for (var p = t.parent; p != null; p = p.parent) if (p.name == "Place dealer") return true; return false; }

    /// <summary>Low on fuel or standing dry: nobody says no then.</summary>
    private static bool Needy()
    {
        foreach (var v in new Vehicle[] { FarmTruck.Instance, Tractor.Instance }) if (v != null && v.Fuel <= v.fuelCapacity * FuelGuide.Low) return true;
        return false;
    }

    /// <summary>A few owners are in a hurry: never two in a row, never to somebody in need, none after three thank-yous.</summary>
    public bool Refuses(int asks) => !refusedLast && !Needy() && SaveData.GetInt(ThanksKey, 0) < 3 && asks % 5 == 3;

    public void Ask()
    {
        if (near == null || Lent) return;
        var t = near; int asks = SaveData.GetInt(AskKey, 0) + 1; SaveData.SetInt(AskKey, asks);
        var w = OpenWorld.Instance;
        if (Refuses(asks))
        {
            refusedLast = true;
            VoiceLines.Say("bye", t.gameObject);
            Say("Sorry, I am in a hurry today");
            if (nearCar != null) nearCar.hold = 0f;
            near = null;
            return;
        }
        refusedLast = false;
        Vector3 p = t.transform.position; float yaw = t.transform.eulerAngles.y;
        string line = Line(w.BuiltRegion, t.Def, t.Paint, p, yaw);
        // the drawn car goes before the drivable one stands in its place
        var car = nearCar; var town = nearTown;
        if (car != null) WorldTraffic.Instance.Take(car);
        else { var g = town != null ? town.gameObject : t.gameObject; g.SetActive(false); hidden.Add(g); }
        near = null;
        if (!NetActions.Do("car.borrow", line)) { foreach (var g in hidden) if (g != null) g.SetActive(true); hidden.Clear(); return; }
        Step(p, yaw, t.Def);
        if (Owner != null) VoiceLines.Say("greet", Owner.gameObject);
        Say("Of course, take it and drive safely");
    }

    private static void Say(string key) { if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(Loc.T(key)); }

    // ------------------------------------------------------------------ the owner, standing aside

    /// <summary>A spot beside the car that is off the carriageway and inside nothing.</summary>
    public static Vector3 Aside(Vector3 car, float yaw, VehicleDef d)
    {
        var w = OpenWorld.Instance; Quaternion q = Quaternion.Euler(0f, yaw, 0f);
        Vector3 best = car + q * new Vector3(d.width * 0.5f + 1.2f, 0f, 0f); float score = float.MinValue;
        foreach (float r in new[] { 1.2f, 2.6f, 4.5f, 7f })
            foreach (var dir in new[] { Vector3.right, Vector3.left, Vector3.back, new Vector3(1f, 0f, -1f).normalized, new Vector3(-1f, 0f, -1f).normalized })
            {
                Vector3 p = car + q * (dir * (r + (Mathf.Abs(dir.x) > 0.5f ? d.width : d.length) * 0.5f));
                float off = w != null && w.Shape != null && !w.Layout.InCore(p) ? w.Shape.RoadDistance(p, out _, out float half) - half : 2f;
                bool solid = false;
                foreach (var c in Physics.OverlapSphere(new Vector3(p.x, (w != null ? w.GroundY(p) : p.y) + 1f, p.z), 0.45f)) if (c != null && !c.isTrigger && !(c is TerrainCollider)) solid = true;
                float s = (off > 0.8f ? 100f : off * 10f) + (solid ? -1000f : 0f) - r;
                if (s > score) { score = s; best = p; }
            }
        best.y = w != null ? w.GroundY(best) : car.y;
        return best;
    }

    private void Step(Vector3 car, float yaw, VehicleDef d)
    {
        if (Owner != null) return;
        Owner = Person(transform, "Car owner", Aside(car, yaw, d), car, SaveData.GetInt(AskKey, 0));
    }

    /// <summary>Somebody standing at p, looking at their car.</summary>
    public static Transform Person(Transform parent, string name, Vector3 p, Vector3 car, int seed)
    {
        var o = new GameObject(name).transform; o.SetParent(parent, false);
        Vector3 to = car - p; to.y = 0f;
        o.SetPositionAndRotation(p, Quaternion.LookRotation(to.sqrMagnitude > 0.01f ? to : Vector3.forward));
        if (People.Available)
        {
            var body = People.BodyOf(People.Create("Characters/character-male-a", o, 1.75f));
            if (body != null) { body.Wear(PersonLook.Regional(NpcWardrobe.EgyptianRegion, false, seed)); body.Play("idle", 0f); }
        }
        return o;
    }

    // ------------------------------------------------------------------ while it is out

    private void Update()
    {
        if ((tick -= Time.deltaTime) > 0f) return;
        tick = 0.5f;
        Keep(0.5f);
    }

    // after everything else has had the button: asked in Update, the same press also got into the car just lent
    private void LateUpdate()
    {
        if (!OnFoot(out var player)) { near = null; coming = null; return; }
        if ((ownerLook -= Time.deltaTime) <= 0f) { ownerLook = 0.2f; Look(player); }
        if (GameInput.Pressed(GameAction.Interact)) { if (near != null) Ask(); else Wave(); }
    }

    /// <summary>Twice a second: draw what the record says, and (host) follow the car, take it back and settle up.</summary>
    public void Keep(float dt)
    {
        Sync();
        var f = Parts(Record);
        if (f == null || Car == null) return;
        Vector3 origin = new Vector3(F(f[6]), 0f, F(f[7]));
        var anchor = Minimap.Anchor();
        if (Owner == null && anchor != null && Flat(anchor.position, origin) < 120f) Step(new Vector3(origin.x, Car.transform.position.y, origin.z), F(f[8]), Car.Def);
        if (Guest) return;
        Vector3 at = Car.transform.position;
        f[3] = N(at.x); f[4] = N(at.z); f[5] = N(Car.transform.eulerAngles.y);
        float from = Flat(at, origin);
        if (from > 60f) f[9] = "1";
        Write(f);
        if (!Idle) { away = 0f; return; }
        if (f[9] == "1" && from < BackDistance) { End(true); return; }
        away = anchor != null && Flat(anchor.position, at) > AwayDistance ? away + dt : 0f;
        if (away >= AwaySeconds) End(false);
    }

    /// <summary>The fee for what was done to it: knocks and wear, never more than the farm has.</summary>
    public static int Fee(int knocks, float wear, int money) => Mathf.Clamp(Mathf.Min(FeeMost, knocks * 15 + Mathf.FloorToInt(wear * 400f)), 0, Mathf.Max(0, money));

    /// <summary>Back with its owner. brought: the player drove it home.</summary>
    public void End(bool brought)
    {
        if (Guest || !Lent) return;
        var eco = EconomyManager.Instance;
        int fee = 0;
        if (Car != null && eco != null) fee = Fee(Car.ImpactCount - impacts, Mathf.Max(0f, 2f - Car.EngineCondition - Car.TyreCondition), eco.Money);
        Write(null);
        Despawn();
        SaveData.DeleteKey("mazraa.fuel.own_" + Uid); SaveData.DeleteKey("mazraa.wear.engine.own_" + Uid); SaveData.DeleteKey("mazraa.wear.tyre.own_" + Uid);
        if (eco != null && fee > 0) eco.AddMoney(-fee);
        if (brought)
        {
            SaveData.SetInt(ThanksKey, SaveData.GetInt(ThanksKey, 0) + 1);
            if (eco != null) eco.AddMoney(Thanks);
        }
        SaveData.Save();
        string msg = brought ? Loc.T("Thank you for bringing it back, here is a little something") : Loc.T("The owner picked up the car");
        if (fee > 0) msg += "\n" + Loc.T("Repairs paid to the owner: {0}", fee.ToString("N0"));
        if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(msg);
    }
}
