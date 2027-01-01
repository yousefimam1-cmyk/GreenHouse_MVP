using UnityEngine;

/// <summary>
/// A bought vehicle: everything it is comes from its catalogue entry (VehicleCatalogue) and its model (VehicleModel). It
/// drives, loads, sells, refuels, is repaired, painted and saved like the farm's first truck. Created by VehicleGarage.
/// </summary>
public class CatalogueVehicle : Vehicle
{
    private static VehicleDef pendingDef;
    private static string pendingUid;

    public string Uid { get; private set; }
    protected override string SaveId => "own_" + Uid;
    public override string InteractionPrompt => Loc.Display(Loc.Raw("[E] Drive") + " " + DisplayName);
    protected override float LoadMass => CargoMass;

    protected override void Awake()
    {
        Def = pendingDef; Uid = pendingUid;
        maxSpeed = Def.top / 3.6f; reverseSpeed = Def.reverse / 3.6f; acceleration = Def.accel; brakeForce = Def.brake; turnRate = Def.turn;
        rideHeight = Def.ride; camDistance = Def.camera; wheelbase = Def.wheelbase; springOmega = Def.spring;
        footprint = new Vector2(Mathf.Max(0.22f, Def.width * 0.46f), Mathf.Max(0.5f, Def.wheelbase * 0.5f));
        emptyMass = Def.mass; gears = Def.gears; fuelCapacity = Def.fuel; fuelPerSecond = Def.burn;
        repairCostScale = Mathf.Clamp(Def.price / Mathf.Max(1f, Prices.Of("veh.pickup_double", 12000f)), 0.4f, 3f);
        base.Awake();
        Chassis.maxSteerDeg = Def.steer; Chassis.tyreGrip = Def.road; Chassis.looseGrip = Def.loose;
        LoadCargo();
    }

    protected override void OnParked() { if (Uid == BorrowedCar.Uid) BorrowedCar.Parked(); else if (VehicleGarage.Instance != null) VehicleGarage.Instance.Save(); }

    public static CatalogueVehicle Create(VehicleDef d, string uid, Vector3 pos, float yaw, Color? paint = null)
    {
        VehicleModel.ApplyManifest(d);
        var root = new GameObject("Vehicle_" + uid);
        root.layer = 7;
        Transform t = root.transform;
        t.SetPositionAndRotation(Build.OnGround(pos, d.ride), Quaternion.Euler(0f, yaw, 0f));
        root.AddComponent<Rigidbody>();
        var col = root.AddComponent<BoxCollider>();
        float clear = Mathf.Clamp(d.wheelRadius * 0.7f, 0.18f, 0.4f), tall = d.IsBike ? d.height : d.height - clear;
        col.center = new Vector3(0f, clear + tall * 0.5f - d.ride, 0f); col.size = new Vector3(d.width, tall, d.length);
        col.material = new PhysicsMaterial("Vehicle") { dynamicFriction = 0f, staticFriction = 0f, frictionCombine = PhysicsMaterialCombine.Minimum };
        Transform body = new GameObject("Body").transform; body.SetParent(t, false);
        var look = VehicleModel.Build(d, body, -d.ride, true, paint);
        pendingDef = d; pendingUid = uid;
        var v = d.kind == "combine" ? root.AddComponent<CombineVehicle>() : root.AddComponent<CatalogueVehicle>();
        pendingDef = null;
        v.wheels = look.wheels.ToArray();
        v.rearSteer = d.kind == "combine";
        v.SetLook(look);
        v.cargoRoot = look.Anchor("bed");
        if (v.cargoRoot == null && (d.kind == "pickup" || d.kind == "truck") && d.cargo > 0f)
        {
            v.cargoRoot = new GameObject("Cargo").transform; v.cargoRoot.SetParent(body, false);
            v.cargoRoot.localPosition = new Vector3(0f, Mathf.Max(0.7f, d.height * 0.42f) - d.ride, -d.length * 0.27f);
        }
        var exit = look.Anchor("exit");
        if (exit == null) { exit = new GameObject("Exit").transform; exit.SetParent(t, false); exit.localPosition = new Vector3(-d.width * 0.5f - 0.75f, 0f, d.length * 0.08f); }
        v.exitPoint = exit;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = 7;
        VehicleVisuals.Setup(v, body, look.Layout(d, body, -d.ride), look);
        VehicleDriver.Seat(v);
        return v;
    }
}
