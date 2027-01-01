using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Base for drivable vehicles: "hover" body that follows the ground (robust on any terrain), driven by a Drivetrain
/// (engine RPM + torque curve, automatic / manual / CVT gearbox, fuel by load, mass, surface grip, wheel slip, 4WD,
/// diff lock, tyre pressure, wear) and DriveAssist (cruise control / limiter, GPS straight line), its own chase camera,
/// fuel, enter/exit. E in/out, WASD drive, Space brake, R reset (on the loading bay: repair), F engine, Shift / Ctrl gears,
/// Y cruise, . / , cruise speed, Z 4WD / diff lock, / GPS line.
/// Gamepad: A / Cross in, B / Circle (or A) out, left stick steer, RT throttle, LT brake / reverse, X / Square reset,
/// L3 engine, RB / LB gears, D-pad up cruise, right / left cruise speed, down 4WD / diff lock, R3 GPS line.
/// Subclasses: FarmTruck (cargo), Tractor (implements).
/// Collisions: each physics step the body box is swept ahead (Rigidbody.SweepTest); fences, walls, buildings, trees and
/// stalls stop the vehicle or make it slide along them (VehicleObstacles decides what blocks), with a thump, lost speed
/// and a little wear. How it turns, slides and rides over the ground is VehicleChassis; cameras are VehicleCamera; horn,
/// lamps, doors and radio VehicleExtras.cs; cargo and trailer VehicleCargo.cs. People and animals are bumped instead (NpcBump). Wheels spin with speed and the front wheels steer.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public abstract partial class Vehicle : Interactable
{
    public static Vehicle Current { get; private set; }

    [Header("Driving")]
    public float maxSpeed = 16f;
    public float reverseSpeed = 6f;
    public float acceleration = 7f;
    public float brakeForce = 12f;
    public float turnRate = 70f;
    public float rideHeight = 0.55f;
    public Vector2 footprint = new Vector2(0.9f, 1.6f);   // half width, half length for ground probes
    public float camDistance = 7.5f;
    public float wheelbase = 2.9f;
    public float springOmega = 12f;

    [Header("Drivetrain")]
    public float emptyMass = 3000f;
    public int gears = 6;
    public float repairCostScale = 1f;

    [Header("Fuel")]
    public float fuelCapacity = 100f;
    public float fuelPerSecond = 0.35f;   // full load at rated RPM (idle burns ~8%)

    [Header("Parts (assigned by the spawner)")]
    public Transform[] wheels;
    public Transform exitPoint;

    public bool IsDriving { get; private set; }
    /// <summary>Pedals and wheel from a hired driver (FarmCore FieldDriver) while nobody sits in it.</summary>
    public struct PilotInput { public float throttle, steer; public bool brake; }
    public System.Func<Vehicle, float, PilotInput> AutoPilot;
    /// <summary>Somebody drives: the player, or a hired driver.</summary>
    public bool Operated => IsDriving || (AutoPilot != null && !RemoteDriven);
    public float Speed { get; protected set; }
    /// <summary>Raw driver input of the last step (lights and visuals): throttle -1..1, brake held.</summary>
    public float ThrottleInput { get; private set; }
    public bool BrakeInput { get; private set; }
    /// <summary>Smoothed steering -1..1 (front wheels, indicators).</summary>
    public float SteerInput => steerSmooth;
    /// <summary>Brake lights: braking, or throttle against the direction of travel.</summary>
    public bool BrakeLights => IsDriving && (BrakeInput || (Mathf.Abs(Speed) > 0.3f && ThrottleInput * Speed < -0.01f));
    /// <summary>Hits against solid obstacles (fences, walls, buildings...) and the speed into the last one (m/s).</summary>
    public int ImpactCount { get; private set; }
    public float LastImpactSpeed { get; private set; }
    /// <summary>Time.time of the last frame the body was held by an obstacle (StuckRescue: a wall is reversed away from, not rescued).</summary>
    public float LastObstacleTime { get; private set; } = -100f;
    public Collider LastObstacle { get; private set; }
    /// <summary>Half size and centre of the body box (from its BoxCollider) in vehicle space.</summary>
    public Vector3 BodyHalfExtents { get; private set; } = new Vector3(0.95f, 0.65f, 2.3f);
    public Vector3 BodyCenter { get; private set; } = new Vector3(0f, 0.62f, 0f);
    /// <summary>Gap kept to obstacles by the sweep (m).</summary>
    public const float Skin = 0.05f;
    private float impactCooldown;
    public float Fuel { get; protected set; }

    protected Rigidbody rb;
    protected readonly Drivetrain drive = new Drivetrain();
    public Drivetrain Drive => drive;
    public DriveAssist Assist { get; } = new DriveAssist();
    /// <summary>Tests / scripted scenes can pin the surface; null = detect it from the world.</summary>
    public DriveSurface? SurfaceOverride;
    public DriveSurface SurfaceNow => drive.Surface;
    public bool SurfaceWet => drive.Wet;
    public float TotalMass => drive.Mass;
    /// <summary>0 off, 1 4WD, 2 4WD + diff lock.</summary>
    public int TractionMode => drive.DiffLock ? 2 : drive.FourWD ? 1 : 0;
    private float surfaceTimer, steerSmooth;
    protected float yaw;
    private readonly VehicleChassis chassis = new VehicleChassis();
    /// <summary>Turning, grip and suspension state (body motion, skid, landing).</summary>
    public VehicleChassis Chassis => chassis;
    /// <summary>0..1 how much the tyres slide sideways or spin now (sound, dust, marks).</summary>
    public float Skid => Mathf.Max(chassis.Skid, Mathf.Abs(Speed) > 0.3f || ThrottleInput != 0f ? Mathf.Clamp01((drive.Slip - 0.15f) * 1.5f) : 0f);
    public float LandingImpact => chassis.LandingImpact;
    private Camera chaseCam, mainCam;
    private VehicleCamera rig;
    public VehicleCamera CameraRig => rig;
    private AudioListener mainListener;
    private GameObject player;
    private InteractionController interaction;
    private int enteredFrame;

    /// <summary>Co-op: another player is driving this vehicle; it follows their poses and can't be entered here.</summary>
    public bool RemoteDriven { get; private set; }

    protected abstract string SaveId { get; }
    /// <summary>Stable id of this vehicle ("truck", "tractor"): save keys, dealer configuration, statistics. (FS parity hook)</summary>
    public string Id => SaveId;
    public override bool CanInteract => !IsDriving && !RemoteDriven;

    protected override void Awake()
    {
        base.Awake();
        rb = GetComponent<Rigidbody>();
        rb.mass = 1400f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.freezeRotation = true;
        rb.useGravity = false;                 // VehicleChassis carries the weight
        rb.maxDepenetrationVelocity = 2f;      // something moved into it (a traffic car): eased apart, never thrown
        yaw = transform.eulerAngles.y;
        var box = GetComponent<BoxCollider>();
        if (box != null) { BodyHalfExtents = box.size * 0.5f; BodyCenter = box.center; }
        Fuel = SaveData.GetFloat("mazraa.fuel." + SaveId, fuelCapacity);
        LoadCondition();
        GameEvents.NewGameStarted += OnNewGame;
    }

    // ---------------------------------------------------------------- condition (wear) + repair

    private void LoadCondition()
    {
        drive.EngineWear = SaveData.GetFloat("mazraa.wear.engine." + SaveId, 0f);
        drive.TyreWear = SaveData.GetFloat("mazraa.wear.tyre." + SaveId, 0f);
    }

    protected void SaveCondition()
    {
        SaveData.SetFloat("mazraa.wear.engine." + SaveId, drive.EngineWear);
        SaveData.SetFloat("mazraa.wear.tyre." + SaveId, drive.TyreWear);
    }

    protected virtual void OnNewGame()
    {
        drive.EngineWear = drive.TyreWear = 0f;
        drive.FourWD = drive.DiffLock = false;
        Assist.Reset();
        SaveCondition();
        ClearCargo();
    }

    public float EngineCondition => 1f - drive.EngineWear;
    public float TyreCondition => 1f - drive.TyreWear;
    public int RepairCost { get { int c = drive.RepairCost(repairCostScale); return c <= 0 ? c : Prices.Cost(c); } }
    /// <summary>Worn enough that the workshop offers a repair (R / X on the loading bay repairs instead of resetting).</summary>
    public bool NeedsRepair => drive.EngineWear + drive.TyreWear > 0.01f;

    /// <summary>Open world (World/OpenWorld): the dealership's workshop yard also repairs.</summary>
    public static System.Func<Vector3, bool> WorkshopAt;

    /// <summary>Parked on the loading bay (the farm workshop) or in the dealership's workshop yard.</summary>
    public bool AtWorkshop
    {
        get
        {
            if (WorkshopAt != null && Mathf.Abs(Speed) <= 0.5f && WorkshopAt(transform.position)) return true;
            var bay = DeliveryZone.LoadingBay;
            if (bay == null || Mathf.Abs(Speed) > 0.5f) return false;
            Vector3 d = transform.position - bay.transform.position; d.y = 0f;
            return d.magnitude < bay.radius;
        }
    }

    /// <summary>Repair engine and tyres for RepairCost (paid like fuel). False if nothing to fix, not at the workshop or too poor.</summary>
    public bool TryRepair()
    {
        int cost = RepairCost;
        var eco = EconomyManager.Instance;
        if (cost <= 0 || eco == null || !AtWorkshop) return false;
        if (eco.Money < cost) { Alert(Loc.T("Not enough money")); return false; }
        using (Ledger.As(Ledger.Repairs)) eco.AddMoney(-cost);
        drive.EngineWear = drive.TyreWear = 0f;
        var skin = GetComponent<VehicleWear>(); if (skin != null) skin.Wash();
        SaveCondition();
        GameEvents.RaiseCustom("repairVehicle");
        Alert(Loc.T("Repaired engine and tyres for {0} SAR", cost.ToString("N0")));
        return true;
    }

    protected static void Alert(string msg) { if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(msg); }

    // ---------------------------------------------------------------- load (overridden by the truck / tractor)

    /// <summary>Cargo / implement / ballast mass on top of emptyMass (kg).</summary>
    protected virtual float LoadMass => 0f;
    protected virtual float BallastMass => 0f;
    /// <summary>Implement draft while working (N): plowing pulls much harder than seeding.</summary>
    protected virtual float DraftForce => 0f;
    protected virtual float WorkSpeedLimit => 0f;
    /// <summary>Mass at which `acceleration` is the classic feel (empty truck, tractor with its plow).</summary>
    protected virtual float ReferenceMass => emptyMass;

    private void SyncDrive(float dt)
    {
        drive.emptyMass = emptyMass; drive.refMass = ReferenceMass;
        drive.maxSpeed = maxSpeed; drive.reverseSpeed = reverseSpeed; drive.acceleration = acceleration; drive.brakeForce = brakeForce;
        drive.fuelPerSecond = fuelPerSecond; drive.gears = Mathf.Max(1, gears);
        drive.ExtraMass = LoadMass + TrailerMass; drive.BallastMass = BallastMass;
        drive.DraftForce = DraftForce; drive.WorkSpeedLimit = WorkSpeedLimit;
        drive.Mode = GameSettings.Gearbox; drive.LowPressure = VehicleConfig.LowPressure(SaveId, GameSettings.LowTyrePressure);   // FS parity hook: dealer wheel type
        chassis.wheelbase = wheelbase; chassis.maxYawRate = turnRate; chassis.rideHeight = rideHeight;
        chassis.halfBase = Mathf.Max(0.4f, footprint.y); chassis.halfTrack = Mathf.Max(0.2f, footprint.x); chassis.springOmega = springOmega;
        surfaceTimer -= dt;
        if (surfaceTimer <= 0f)
        {
            surfaceTimer = 0.2f;
            drive.Surface = SurfaceOverride ?? DriveSurfaces.At(transform.position);
            drive.Wet = DriveSurfaces.Raining || drive.Surface == DriveSurface.WetField;
            if (rb != null) rb.mass = drive.Mass;
        }
    }

    /// <summary>Force a surface refresh now (tests, teleports).</summary>
    public void RefreshSurface() { surfaceTimer = 0f; SyncDrive(0f); }

    public override void Interact()
    {
        if (IsDriving) return;
        if (Current != null && Current != this) return;
        base.Interact();
        Enter();
    }

    private void Enter()
    {
        var inputs = FindAnyObjectByType<StarterAssetsInputs>();
        player = inputs != null ? inputs.gameObject : GameObject.FindGameObjectWithTag("Player");
        interaction = FindAnyObjectByType<InteractionController>();
        mainCam = Camera.main;
        CameraHandover.Finish();               // a hand-over from the last vehicle still running
        Vector3 eye = mainCam != null ? mainCam.transform.position : transform.position; Quaternion look = mainCam != null ? mainCam.transform.rotation : transform.rotation;
        float lens = mainCam != null ? mainCam.fieldOfView : 60f;
        Wake();
        if (player != null) player.SetActive(false);
        if (interaction != null) interaction.enabled = false;
        if (mainCam != null)
        {
            mainCam.enabled = false;
            mainListener = mainCam.GetComponent<AudioListener>();
            if (mainListener != null) mainListener.enabled = false;
        }
        EnsureCamera();
        chaseCam.gameObject.SetActive(true);
        IsDriving = true;
        pedal = 0f;
        Current = this;
        enteredFrame = Time.frameCount;
        GraphicsEnhancer.ConfigureCamera(chaseCam);
        rig.Begin(this, eye, look, lens);
        MoveDriverDoor();
        Assist.Reset();
        if (GameSettings.AutoEngineStart && Fuel > 0f) drive.StartEngine(true);
        GameEvents.RaiseVehicleChanged(true);
        OnEntered();
    }

    public void Exit()
    {
        IsDriving = false;
        Speed = 0f;
        drive.StopEngine();
        Assist.Reset();
        SetHorn(false); SetRadio(0);
        MoveDriverDoor();
        if (Current == this) Current = null;
        Vector3 eye = chaseCam != null ? chaseCam.transform.position : transform.position; Quaternion look = chaseCam != null ? chaseCam.transform.rotation : transform.rotation;
        float lens = chaseCam != null ? chaseCam.fieldOfView : 60f;
        if (chaseCam != null) chaseCam.gameObject.SetActive(false);
        if (player != null)
        {
            Vector3 p = VehicleExits.Find(this);
            var cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            player.transform.position = p + Vector3.up * 0.06f;              // feet on the ground: no drop
            player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            player.SetActive(true);
            if (cc != null) cc.enabled = true;
        }
        if (mainCam != null) mainCam.enabled = true;
        if (mainListener != null) mainListener.enabled = true;
        CameraHandover.Begin(mainCam, eye, look, lens);
        if (interaction != null) interaction.enabled = true;
        SaveData.SetFloat("mazraa.fuel." + SaveId, Fuel);
        SaveCondition();
        OnParked();
        SaveData.Save();
        GameEvents.RaiseVehicleChanged(false);
    }

    /// <summary>The driver got out: remember where the vehicle stands (owned vehicles).</summary>
    protected virtual void OnParked() { }
    protected virtual void OnEntered() { }
    protected virtual void DrivingUpdate(Keyboard kb) { }

    private void EnsureCamera()
    {
        if (chaseCam != null) return;
        var go = new GameObject(name + " Camera");
        chaseCam = go.AddComponent<Camera>();
        chaseCam.fieldOfView = 62f;
        chaseCam.nearClipPlane = 0.2f;
        chaseCam.farClipPlane = mainCam != null ? mainCam.farClipPlane : 1000f;
        go.AddComponent<AudioListener>();
        rig = go.AddComponent<VehicleCamera>();
        go.SetActive(false);
    }

    protected virtual void Update()
    {
        UpdateWheels();
        UpdateDoors(Time.deltaTime);
        UpdateCrates();
        if (!IsDriving || Time.timeScale == 0f) return;
        var kb = Keyboard.current;
        if (Time.frameCount == enteredFrame || NetSession.Typing) return;
        // A menu closing this frame (e.g. Resume with A / Esc) must not also exit or reset the vehicle.
        if ((UIManager.Instance != null && UIManager.Instance.IsUIOpened) || UIManager.PanelClosedFrame == Time.frameCount) return;
        if ((GameInput.Pressed(GameAction.Interact) || (MenuNav.Back() && !TouchInput.Active)) && Mathf.Abs(Speed) < 4f) { Exit(); return; }
        FuelWatch();
        if (GameInput.Pressed(GameAction.VehicleAction)) { if (AtWorkshop && NeedsRepair) TryRepair(); else Recover(); }
        DriveControls();
        ExtraControls();
        DrivingUpdate(kb);
    }

    /// <summary>Engine key, gears, cruise, 4WD / diff lock, GPS line (keyboard and gamepad via GameInput).</summary>
    private void DriveControls()
    {
        if (GameInput.Pressed(GameAction.EngineToggle))
        {
            if (drive.EngineOn) { drive.StopEngine(); Assist.Reset(); Alert(Loc.T("Engine off")); }
            else if (Fuel > 0f) { drive.StartEngine(false); Alert(Loc.T("Engine starting")); }
            else Alert(Loc.T("Out of fuel"));
        }
        if (GameInput.Pressed(GameAction.GearUp) || GameInput.Pressed(GameAction.GearDown))
        {
            if (drive.Mode != GearboxMode.Manual) { if (!PadShoulder) Alert(Loc.T("Gearbox: {0} - choose Manual in Settings to shift", Loc.Raw(GameSettings.GearboxName(drive.Mode)))); }
            else if (GameInput.Pressed(GameAction.GearUp)) drive.ShiftUp();
            else drive.ShiftDown();
        }
        if (GameInput.Pressed(GameAction.Cruise))
        {
            var m = Assist.CycleCruise(Speed);
            Alert(m == CruiseMode.Off ? Loc.T("Cruise control off")
                : m == CruiseMode.Cruise ? Loc.T("Cruise control {0} km/h", Kmh(Assist.CruiseSpeed)) : Loc.T("Speed limiter {0} km/h", Kmh(Assist.CruiseSpeed)));
        }
        int step = (GameInput.Pressed(GameAction.CruiseFaster) ? 1 : 0) - (GameInput.Pressed(GameAction.CruiseSlower) ? 1 : 0);
        if (step != 0) { Assist.AdjustCruise(step); Alert(Loc.T("Set speed {0} km/h", Kmh(Assist.CruiseSpeed))); }
        if (GameInput.Pressed(GameAction.Traction))
        {
            int t = (TractionMode + 1) % 3;
            drive.FourWD = t >= 1; drive.DiffLock = t == 2;
            Alert(t == 0 ? Loc.T("2WD, diff lock off") : t == 1 ? Loc.T("4WD on") : Loc.T("4WD + diff lock on"));
        }
        if (GameInput.Pressed(GameAction.LaneAssist))
        {
            Assist.LaneWidth = WorkWidth;
            Assist.ToggleLane(transform.position, yaw);
            Alert(Assist.LaneAssist ? Loc.T("GPS straight line on (lanes {0} m)", WorkWidth.ToString("F0")) : Loc.T("GPS straight line off"));
        }
    }

    /// <summary>Lane spacing for the GPS line (the field implement's working width).</summary>
    protected virtual float WorkWidth => 6f;

    public static string Kmh(float ms) => Mathf.RoundToInt(Mathf.Abs(ms) * 3.6f).ToString();

    private int fuelWarned;
    public const float FuelLow = 0.15f, FuelVeryLow = 0.05f;
    /// <summary>One warning at 15 % and one at 5 %; the nearest fuel becomes the map marker unless the player has one of their own.</summary>
    public void FuelWatch()
    {
        float part = Fuel / Mathf.Max(1f, fuelCapacity);
        int level = part <= FuelVeryLow ? 2 : part <= FuelLow ? 1 : 0;
        if (level <= fuelWarned) { fuelWarned = level; return; }
        fuelWarned = level;
        var map = WorldMap.Instance; Vector3? at = NearestFuel(transform.position);
        bool marked = map != null && at.HasValue && !map.Waypoint.HasValue;
        if (marked) map.SetWaypoint(at.Value);
        string msg = level == 2 ? Loc.T("Fuel almost empty - refill now") : Loc.T("Fuel low - time to refill");
        Alert(marked ? msg + "\n" + Loc.T("The nearest fuel is marked on the map") : msg);
    }

    /// <summary>The closest place that sells fuel: the loading bay or a station's pumps.</summary>
    public static Vector3? NearestFuel(Vector3 p)
    {
        Vector3? best = null; float d = float.MaxValue;
        System.Action<Vector3> take = q => { float x = (q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z); if (x < d) { d = x; best = q; } };
        if (DeliveryZone.LoadingBay != null) take(DeliveryZone.LoadingBay.transform.position);
        var w = OpenWorld.Instance;
        if (w != null && w.Layout != null) { var f = w.Layout.Poi("fuel"); if (f != null) take(f.pos); if (w.Town != null && w.Town.fuel != null) take(w.Town.fuel.position); }
        return best;
    }

    /// <summary>Add fuel (returns litres added).</summary>
    public float Refuel(float maxLitres)
    {
        float add = Mathf.Min(maxLitres, fuelCapacity - Fuel);
        if (add <= 0f) return 0f;
        Fuel += add;
        SaveData.SetFloat("mazraa.fuel." + SaveId, Fuel);
        return add;
    }

    private void FixedUpdate()
    {
        if (RemoteDriven) return;
        float throttle = 0f, steer = 0f; bool brake = false;
        var kb = Keyboard.current;
        bool menu = UIManager.Instance != null && UIManager.Instance.IsUIOpened;   // the stick and the keys belong to the open page, not to the wheels
        if (IsDriving && !menu && kb != null && !NetSession.Typing)
        {
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) throttle += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) throttle -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) steer += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) steer -= 1f;
        }
        var pad = Gamepad.current;
        if (IsDriving && !menu) { throttle += TouchInput.Throttle; steer += TouchInput.Steer; }   // pedals and steering on the screen
        if (IsDriving && !menu && pad != null) throttle += pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue();   // LT brakes, then reverses
        pedal = Pedal(pedal, Mathf.Clamp(throttle, -1f, 1f), Time.fixedDeltaTime);   // one pedal for keys, screen and triggers: down in a quarter second
        throttle = pedal;
        if (IsDriving && !menu && pad != null) steer += pad.leftStick.ReadValue().x;
        if (IsDriving) brake = GameInput.Held(GameAction.Brake);
        throttle = Mathf.Clamp(throttle, -1f, 1f);
        steer = GameSettings.ShapeSteer(Mathf.Clamp(steer, -1f, 1f));   // Settings > Controls: dead zone, steering sensitivity
        float dt = Time.fixedDeltaTime;
        HoldParked(AutoPilot == null && !IsDriving && Mathf.Abs(Speed) < 0.01f);
        if (AutoPilot == null && Asleep()) { rb.linearVelocity = Vector3.zero; return; }
        if (!IsDriving && AutoPilot != null) { var p = AutoPilot(this, dt); throttle = p.throttle; steer = p.steer; brake = p.brake; }
        StepDrive(throttle, steer, brake, dt);

        Vector3 pos = rb.position;
        Vector3 f = Quaternion.Euler(0, yaw, 0) * Vector3.forward, r = Quaternion.Euler(0, yaw, 0) * Vector3.right;
        float fr = Probe(pos + f * footprint.y + r * footprint.x), fl = Probe(pos + f * footprint.y - r * footprint.x);
        float br = Probe(pos - f * footprint.y + r * footprint.x), bl = Probe(pos - f * footprint.y - r * footprint.x);
        bool lost = float.IsNaN(fr) && float.IsNaN(fl) && float.IsNaN(br) && float.IsNaN(bl);
        if (lost && !IsDriving) { rb.linearVelocity = Vector3.zero; return; }   // the ground under a parked vehicle is not loaded: wait for it
        // The middle: a crest or a road edge between the wheels is ridden over instead of high-centring.
        float rise = chassis.StepRide(pos.y, fr, fl, br, bl, lost ? float.NaN : Probe(pos), Speed, dt);
        drive.SlopeSin = chassis.SlopeSin;
        Quaternion pose = chassis.Rotation(yaw);
        rb.MoveRotation(pose);
        if (chassis.LandingImpact > 3f) OnLanded(chassis.LandingImpact);
        if (!lost) KeepHeights(pos.y, fr, fl, br, bl);

        if (Mathf.Abs(Speed) > NpcBump.MinVehicleSpeed && NpcBump.Instance != null) NpcBump.Instance.CheckVehicle(this);
        if (impactCooldown > 0f) impactCooldown -= dt;
        Vector3 vel = Collide(f * (Speed * Mathf.Cos(chassis.PitchDeg * Mathf.Deg2Rad)) + r * chassis.Lateral, dt, chassis.Grounded && !lost ? pos.y - rideHeight - chassis.Travel : pos.y - rideHeight);
        vel.y = rise;
        rb.linearVelocity = vel;
        StepTrailer(dt);
    }

    private float pedal;
    /// <summary>One step of an on / off pedal: down in a quarter second, up almost at once, never through the other direction.</summary>
    public static float Pedal(float now, float want, float dt)
    {
        if (now * want < 0f) now = 0f;
        return Mathf.MoveTowards(now, want, (Mathf.Abs(want) > Mathf.Abs(now) ? 4f : 12f) * dt);
    }

    /// <summary>Ground height under a point near the body (NaN = none within reach).</summary>
    private float Probe(Vector3 p)
    {
        return Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var h, 5f + rideHeight, Build.GroundMask, QueryTriggerInteraction.Ignore) ? h.point.y : float.NaN;
    }

    /// <summary>The parking brake: people, animals and workers that lean on a parked vehicle cannot shove it across the yard.</summary>
    private void HoldParked(bool on)
    {
        if (on == held) return;
        held = on; rb.constraints = on ? RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation : RigidbodyConstraints.FreezeRotation;
    }
    private bool held;

    // ---- parked vehicles sleep: no ground probes and no sweeps until something moves them
    private float still; private Vector3 stillAt;
    public bool Sleeping { get; private set; }
    private void Wake() { still = 0f; Sleeping = false; }
    private bool Asleep()
    {
        if (IsDriving || Mathf.Abs(Speed) > 0.01f) { Wake(); return false; }
        Vector3 p = rb.position;
        if ((p - stillAt).sqrMagnitude > 0.0004f) { stillAt = p; Wake(); return false; }
        if (Sleeping) return true;
        still += Time.fixedDeltaTime;
        if (still > 1.5f && Mathf.Abs(chassis.VerticalSpeed) < 0.02f) Sleeping = true;
        return Sleeping;
    }

    private void OnLanded(float speed)
    {
        if (AmbientAudio.Instance != null) AmbientAudio.Instance.PlayThump(transform.position, Mathf.Clamp01((speed - 2f) / 10f));
        if (speed > 7f) drive.TyreWear = Mathf.Clamp01(drive.TyreWear + 0.0008f * speed);
        if (IsDriving) GameSettings.Rumble(0.4f, 0.2f, 0.12f);
    }

    /// <summary>
    /// Sweep the body box along this step's motion. A solid obstacle ahead (VehicleObstacles.Blocks) stops the part of the
    /// motion that goes into it: head-on the vehicle stops (a hard hit bounces back a little), at an angle it slides along.
    /// Returns the velocity to apply.
    /// </summary>
    private Vector3 Collide(Vector3 vel, float dt, float groundY)
    {
        Vector3 flat = new Vector3(vel.x, 0f, vel.z);
        float v = flat.magnitude;
        if (v < 0.05f || dt <= 0f || rb == null || rb.isKinematic) return vel;
        Vector3 dir = flat / v;
        RaycastHit hit;
        float way = v * dt + Skin * 2f; bool met = rb.SweepTest(dir, out hit, way, QueryTriggerInteraction.Ignore);
        // the nearest thing may be a kerb, a crate or its own trailer (that looks out for itself) with a wall right behind it: look past it
        if (met && (OwnTrailer(hit.collider) || !VehicleObstacles.Blocks(hit, groundY))) met = Behind(transform.TransformPoint(BodyCenter), BodyHalfExtents * 0.98f, dir, way, groundY, out hit);
        if (!met && Speed < -0.05f) met = ImplementHits(dir, way, groundY, out hit);
        if (!met) return vel;
        Vector3 n = hit.normal; n.y = 0f;
        n = n.sqrMagnitude > 1e-4f ? n.normalized : -dir;
        float into = -Vector3.Dot(dir, n);          // 1 = head-on, 0 = grazing
        if (into <= 0.02f) return vel;
        // speed into the obstacle that still leaves the skin: the gap is measured along the motion, so only its part across the face counts
        float allowed = Mathf.Max(0f, hit.distance * into - Skin) / dt;
        Vector3 tangent = flat - n * Vector3.Dot(flat, n);
        Vector3 result = tangent * (1f - 0.35f * into) - n * Mathf.Min(allowed, v * into);
        float impact = Mathf.Abs(Speed) * into;
        // Rubbing along a wall or a fence: the nose is turned along it and only a little speed goes; it does not stick there.
        bool rubbing = into <= 0.75f && Time.time - touchTime < 0.1f;
        touchTime = Time.time;
        if (into <= 0.75f && tangent.sqrMagnitude > 0.01f)
        {
            float turn = Mathf.DeltaAngle(Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, Mathf.Atan2(tangent.x, tangent.z) * Mathf.Rad2Deg);
            turn = Mathf.Clamp(turn, -70f * dt, 70f * dt);
            yaw += turn;
            result += n * (Mathf.Abs(turn) * Mathf.Deg2Rad * BodyHalfExtents.z / dt);   // the tail swings in as the nose turns out
        }
        // Speed along the heading after the hit: what is left of the slide, or a small bounce back from a hard head-on hit.
        float slide = rubbing ? 1f - 0.8f * into * dt : Vector3.Dot(result, dir) / v;
        Speed = into > 0.75f && impact > 4f ? -Mathf.Sign(Speed) * Mathf.Min(1.5f, impact * 0.15f) : Speed * Mathf.Clamp01(slide);
        chassis.Bump(slide);
        OnImpact(hit.collider, rubbing ? 0f : impact, hit.point);
        vel.x = result.x; vel.z = result.z;
        return vel;
    }

    private float touchTime = -100f;
    private static readonly RaycastHit[] ahead = new RaycastHit[16];
    private bool OwnTrailer(Collider c) => Trailer != null && c != null && c.transform.IsChildOf(Trailer.transform);
    /// <summary>The nearest solid thing a box meets on its way, past everything that does not stop a vehicle.</summary>
    protected bool Behind(Vector3 centre, Vector3 half, Vector3 dir, float way, float groundY, out RaycastHit hit)
    {
        hit = default(RaycastHit); float best = float.MaxValue; int n = Physics.BoxCastNonAlloc(centre, half, dir, ahead, transform.rotation, way, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var h = ahead[i]; if (h.collider == null || h.distance <= 0f || h.distance >= best || h.collider.transform.IsChildOf(transform) || OwnTrailer(h.collider) || !VehicleObstacles.Blocks(h, groundY)) continue;
            best = h.distance; hit = h;
        }
        return best < float.MaxValue;
    }
    /// <summary>Reversing: what hangs on the hitch meets the wall before the wheels do.</summary>
    protected virtual bool ImplementHits(Vector3 dir, float way, float groundY, out RaycastHit hit) { hit = default(RaycastHit); return false; }

    /// <summary>Thump and a little engine / tyre wear (the speed loss is done by the caller) and a "Bump!" note. Rate-limited.</summary>
    private void OnImpact(Collider c, float impactSpeed, Vector3 point)
    {
        LastObstacle = c;
        LastObstacleTime = Time.time;
        if (impactCooldown > 0f || impactSpeed < 0.8f) return;
        impactCooldown = 0.4f;
        ImpactCount++;
        LastImpactSpeed = impactSpeed;
        drive.EngineWear = Mathf.Clamp01(drive.EngineWear + 0.003f * impactSpeed);   // bent bumper, knocked radiator
        drive.TyreWear = Mathf.Clamp01(drive.TyreWear + 0.0015f * impactSpeed);
        if (AmbientAudio.Instance != null) AmbientAudio.Instance.PlayThump(point, Mathf.Clamp01(impactSpeed / 10f));
        if (IsDriving && impactSpeed > 2.5f && UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(Loc.T("Bump!"));
    }

    /// <summary>A person or animal was bumped: the vehicle keeps only part of its speed.</summary>
    public void SlowFromBump(float keep) => Speed *= Mathf.Clamp01(keep);

    /// <summary>One drive step: assists -> drivetrain -> speed-sensitive steering. Public so tests can drive without input devices.</summary>
    public void StepDrive(float throttle, float steer, bool brake, float dt)
    {
        SyncDrive(dt);
        if (!Operated) { throttle = 0f; steer = 0f; brake = false; }
        ThrottleInput = throttle; BrakeInput = brake;
        if (Operated && throttle > 0.05f && !drive.EngineOn && GameSettings.AutoEngineStart && Fuel > 0f) drive.StartEngine(false);
        throttle = Assist.ApplyThrottle(throttle, brake, Speed, dt);
        float fuel = Fuel;
        Speed = drive.Step(Speed, throttle, brake, Operated, dt, ref fuel);
        Fuel = fuel;

        steer = Assist.Steer(steer, transform.position, yaw, Speed);
        // hands on the wheel: quick back to straight, calmer into a bend the faster you go
        float fast = Mathf.Clamp01(Mathf.Abs(Speed) / 22f);
        float rate = Mathf.Abs(steer) < Mathf.Abs(steerSmooth) || steer * steerSmooth < 0f ? 7f : Mathf.Lerp(6f, 3.2f, fast);
        steerSmooth = Mathf.MoveTowards(steerSmooth, steer, rate * dt);
        float push = 0.4f * drive.Slip + (drive.DiffLock ? 0.3f : 0f);       // spinning wheels and a locked diff push wide
        yaw += chassis.StepTurn(steerSmooth, Speed, drive.Surface, drive.Wet, push, brake, dt);
    }

    public float Yaw => yaw;

    /// <summary>How far the ground under the body's middle may rise above the wheels' average before the body lifts (m).</summary>
    public static float CrestClearance(float rideHeight) => Mathf.Max(0.05f, rideHeight * 0.45f);

    // The physics solver still reports contacts the sweep did not see (something moved into the vehicle, steep ground).
    // Terrain and walkable ground never bounce the vehicle back (that is what made it stick on dune crests and road edges).
    private void OnCollisionEnter(Collision c)
    {
        if (c.contactCount == 0 || c.collider == null || NpcBump.IsBumpable(c.collider.transform)) return;
        var contact = c.GetContact(0);
        if (c.collider is TerrainCollider || contact.normal.y > 0.55f || VehicleObstacles.IsWalkable(c.collider)) return;
        float into = -Vector3.Dot(contact.normal, transform.forward * Mathf.Sign(Speed));
        if (Mathf.Abs(Speed) > 3f && into > 0.4f)
        {
            float impact = Mathf.Abs(Speed) * into;
            Speed *= -0.2f;
            OnImpact(c.collider, impact, contact.point);
        }
    }

    public static int TowFee => Prices.Int("tow", 150);

    /// <summary>Stuck rescue (World/StuckRescue): put the vehicle down at p facing yaw, stopped, on its wheels.</summary>
    public void RescueTo(Vector3 p, float newYaw)
    {
        Speed = 0f;
        yaw = newYaw;
        chassis.Reset(); Wake();
        rb.position = Build.OnGround(p, rideHeight + 0.15f);
        rb.rotation = Quaternion.Euler(0, yaw, 0);
        rb.linearVelocity = Vector3.zero;
        Assist.Reset();
        PlaceTrailer();
        if (rig != null) rig.Cut();
    }

    /// <summary>Put the vehicle back on its wheels, on the nearest free road (or open ground). Out of fuel (or off the map): tow it to the loading bay for a fee.</summary>
    public void Recover()
    {
        Speed = 0f;
        Vector3 p = transform.position;
        bool tow = (Fuel <= 0.01f || p.y < -50f) && VehicleSpawner.Instance != null;
        if (tow)
        {
            p = VehicleSpawner.Instance.LoadingBay + transform.right * 3f;
            if (EconomyManager.Instance != null) using (Ledger.As(Ledger.Repairs)) EconomyManager.Instance.AddMoney(-TowFee);
            Fuel = Mathf.Max(Fuel, 5f);
            Assist.Reset();
            if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(Loc.T("Towed to the loading bay for {0} SAR", TowFee));
        }
        else
        {
            float to = yaw; Vector3 spot;
            bool fine = OpenWorld.Instance != null && OpenWorld.Instance.RoadNear(p, 0.5f) && Time.time - LastObstacleTime > 1f && StuckRescue.Clear(Build.OnGround(p), BodyHalfExtents.x + 0.3f);
            if (!fine && StuckRescue.FindSpot(p, Mathf.Min(2.2f, BodyHalfExtents.x + 0.6f), true, out spot, ref to)) { p = spot; yaw = to; }
        }
        RescueTo(p, yaw);
    }

    // ---------------------------------------------------------------- wheels: spin with speed, front wheels steer
    public const float MaxSteerDeg = 32f;
    private Quaternion[] wheelBase;
    /// <summary>Steers with the back wheels (combine).</summary>
    public bool rearSteer;
    private bool forkKnown; private Quaternion forkBase;
    private Vector3[] wheelUp, wheelRest;
    private float[] wheelDrop;
    private readonly float[] corner = new float[4];       // ground under each corner, relative to where the wheels rest
    private float[] wheelRadius, wheelSpin;
    private bool[] wheelFront;
    /// <summary>Spin of the first wheel (degrees, 0..360) and the front wheels' steering angle (degrees).</summary>
    public float WheelSpin => wheelSpin != null && wheelSpin.Length > 0 ? wheelSpin[0] : 0f;
    public float WheelSteer { get; private set; }
    public bool IsFrontWheel(int i) => wheelFront != null && i >= 0 && i < wheelFront.Length && wheelFront[i];
    public float WheelRadius(int i) => wheelRadius != null && i >= 0 && i < wheelRadius.Length ? wheelRadius[i] : 0.45f;

    private void InitWheels()
    {
        int n = wheels.Length;
        wheelBase = new Quaternion[n]; wheelRest = new Vector3[n]; wheelDrop = new float[n]; wheelUp = new Vector3[n]; wheelRadius = new float[n]; wheelSpin = new float[n]; wheelFront = new bool[n];
        for (int i = 0; i < n; i++)
        {
            var w = wheels[i];
            wheelRadius[i] = 0.45f;
            if (w == null) continue;
            wheelBase[i] = w.localRotation; wheelRest[i] = w.localPosition;
            Quaternion parentRot = w.parent != null ? w.parent.rotation : Quaternion.identity;
            wheelUp[i] = Quaternion.Inverse(parentRot) * (transform.rotation * Vector3.up);   // steering axis in the wheel's parent space
            string nm = w.name.ToLowerInvariant();
            wheelFront[i] = nm.Contains("front") || (!nm.Contains("back") && !nm.Contains("rear") && !nm.Contains("mid") && transform.InverseTransformPoint(w.position).z > 0.05f);
            float r = 0f;
            foreach (var rend in w.GetComponentsInChildren<Renderer>())
            {
                var b = rend.bounds.size;
                r = Mathf.Max(r, Mathf.Max(b.x, Mathf.Max(b.y, b.z)) * 0.5f);
            }
            if (r > 0.05f) wheelRadius[i] = Mathf.Clamp(r, 0.2f, 1.2f);
        }
    }

    private void UpdateWheels()
    {
        if (wheels == null || wheels.Length == 0) return;
        if (wheelBase == null || wheelBase.Length != wheels.Length) InitWheels();
        float dt = Time.deltaTime;
        WheelSteer = chassis.SteerAngle;
        if (steeringWheel != null) steeringWheel.localRotation = steeringBase * Quaternion.AngleAxis(-WheelSteer * (Def != null && Def.Open ? 1f : 9f), Vector3.forward);
        if (Look != null && Look.fork != null) { if (!forkKnown) { forkKnown = true; forkBase = Look.fork.localRotation; } Look.fork.localRotation = forkBase * Quaternion.AngleAxis(WheelSteer, Vector3.up); }
        for (int i = 0; i < wheels.Length; i++)
        {
            var w = wheels[i];
            if (w == null) continue;
            wheelSpin[i] = Mathf.Repeat(wheelSpin[i] + Speed / wheelRadius[i] * Mathf.Rad2Deg * dt, 360f);
            bool turns = rearSteer ? !wheelFront[i] : wheelFront[i];
            Quaternion steer = turns ? Quaternion.AngleAxis(rearSteer ? -WheelSteer : WheelSteer, wheelUp[i]) : Quaternion.identity;
            float drop = WheelDrop(i, w);
            wheelDrop[i] = Mathf.Lerp(wheelDrop[i], drop, 1f - Mathf.Exp(-30f * dt));
            w.localPosition = wheelRest[i] + wheelUp[i] * wheelDrop[i];
            w.localRotation = steer * wheelBase[i] * Quaternion.AngleAxis(wheelSpin[i], Vector3.right);
        }
    }

    private void KeepHeights(float y, float fr, float fl, float br, float bl)
    {
        float rest = y - rideHeight, nose = Mathf.Sin(chassis.PitchDeg * Mathf.Deg2Rad) * footprint.y, side = Mathf.Sin(chassis.RollDeg * Mathf.Deg2Rad) * footprint.x;
        corner[0] = Gap(fr, rest + nose + side); corner[1] = Gap(fl, rest + nose - side); corner[2] = Gap(br, rest - nose + side); corner[3] = Gap(bl, rest - nose - side);
    }

    private static float Gap(float ground, float wheel) => float.IsNaN(ground) ? -0.12f : Mathf.Clamp(ground - wheel, -0.12f, 0.14f);

    /// <summary>How far a wheel hangs down (-) or is pushed up (+) to touch its own piece of ground (m, in its parent's scale).</summary>
    private float WheelDrop(int i, Transform w)
    {
        if (RemoteDriven || Sleeping) return wheelDrop[i];
        Vector3 p = transform.InverseTransformPoint(w.position);
        float s = w.parent != null ? Mathf.Max(1e-3f, Mathf.Abs(w.parent.lossyScale.y)) : 1f;
        return corner[(p.z >= 0f ? 0 : 2) + (p.x >= 0f ? 0 : 1)] / s;
    }

    public void SetRemoteDriven(bool on)
    {
        if (RemoteDriven == on || (on && IsDriving)) return;
        RemoteDriven = on;
        Wake(); chassis.Reset();
        HoldParked(false); rb.isKinematic = on;
        if (!on) { Speed = 0f; rb.position = transform.position; rb.rotation = transform.rotation; }
    }

    /// <summary>Move to the pose another player's copy of this vehicle reported (smoothed).</summary>
    public void ApplyRemotePose(Vector3 pos, float newYaw, float speed)
    {
        if (!RemoteDriven) return;
        yaw = newYaw;
        Speed = speed;
        Vector3 p = (pos - transform.position).sqrMagnitude > 100f ? pos : Vector3.Lerp(transform.position, pos, 0.5f);
        Quaternion r = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, newYaw, 0f), 0.5f);
        transform.SetPositionAndRotation(p, r);
        rb.position = p; rb.rotation = r;
        if (Trailer != null) Trailer.Follow(TowPoint, newYaw, speed, 0f, Time.deltaTime);   // no physics step here: the trailer would stay behind
    }

    private static bool quitting;
    private void OnApplicationQuit() => quitting = true;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetQuitting() => quitting = false;   // play mode without domain reload

    protected virtual void OnDestroy()
    {
        GameEvents.NewGameStarted -= OnNewGame;
        // Removed while driving (sold, replaced, despawned): give the player back their body, camera and interactions,
        // otherwise they are left hidden with no active camera. Not while quitting (everything is going away);
        // a save-slot reload exits the vehicle first (SaveSlots.Load).
        if (IsDriving && !quitting)
        {
            if (mainCam != null) mainCam.enabled = true;
            if (mainListener != null) mainListener.enabled = true;
            if (player != null) player.SetActive(true);
            if (interaction != null) interaction.enabled = true;
            IsDriving = false;
        }
        UnhitchOnDestroy();
        if (chaseCam != null) Destroy(chaseCam.gameObject);
        if (Current == this) Current = null;
    }
}
