using UnityEngine;

/// <summary>
/// Farm truck: a Vehicle with a cargo bed. Loads farm storage at the green loading bay and sells at the
/// gold market (see DeliveryZone). Crates appear in the bed as it fills.
/// </summary>
public class FarmTruck : Vehicle
{
    public static FarmTruck Instance;

    protected override string SaveId => "truck";
    protected override string CargoKey => "mazraa.cargo";        // key of the first saves
    public override string DisplayName => Loc.Raw("Farm truck");
    public override string InteractionPrompt => Loc.T("[E] Drive truck");
    public override bool CanTow => true;

    /// <summary>Payload mass of a full bed (kg): a loaded truck accelerates, brakes and climbs slower.</summary>
    public const float FullPayloadMass = 4000f;
    protected override float PayloadMass => FullPayloadMass;
    protected override float OwnCapacity => EconomyManager.Instance != null ? Mathf.Max(1f, EconomyManager.Instance.TruckCapacity) : 150f;
    protected override float LoadMass => CargoMass;

    protected override void Awake()
    {
        base.Awake();
        Instance = this;
        emptyMass = 3000f;
        LoadCargo();
    }

    protected override void OnDestroy() { base.OnDestroy(); if (Instance == this) Instance = null; }
}
