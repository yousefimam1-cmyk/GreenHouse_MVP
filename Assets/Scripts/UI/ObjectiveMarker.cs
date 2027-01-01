using UnityEngine;

/// <summary>
/// Floating orange diamond above the place the current mission needs (well, control station, truck, shop, field...),
/// with the distance under it. Hidden while a panel is open.
/// </summary>
public class ObjectiveMarker : MonoBehaviour
{
    private Transform marker;
    private TMPro.TextMeshPro distanceText;
    private float retarget;
    private Transform target;
    private float height = 3f;
    private int shownMeters = -1;

    /// <summary>Where the current mission wants the player to go (null if nowhere). Used by the minimap.</summary>
    public static Transform CurrentTarget { get; private set; }

    // ---- open world (World/OpenWorld): targets for mission types this file doesn't know (town, dealership, land...)
    public delegate Transform TargetHook(MissionDef m, out float height);
    public static readonly System.Collections.Generic.List<TargetHook> TargetHooks = new System.Collections.Generic.List<TargetHook>();
    // ---- end open world

    private void Start()
    {
        var root = new GameObject("Objective Marker");
        marker = root.transform;
        // the same chevron as on the HUD, pointing down at the goal and always facing the player
        var amber = Build.Mat(UiTheme.Accent, 0.3f, 0f, new Color(UiTheme.Accent.r, UiTheme.Accent.g, UiTheme.Accent.b) * 0.9f);
        var arrow = new GameObject("Arrow").transform;
        arrow.SetParent(marker, false);
        Build.Part(PrimitiveType.Cube, arrow, new Vector3(-0.15f, 0f, 0f), new Vector3(0.11f, 0.5f, 0.05f), amber, "Left", new Vector3(0f, 0f, 40f));
        Build.Part(PrimitiveType.Cube, arrow, new Vector3(0.15f, 0f, 0f), new Vector3(0.11f, 0.5f, 0.05f), amber, "Right", new Vector3(0f, 0f, -40f));
        arrow.gameObject.AddComponent<Billboard>().keepText = true;
        var go = new GameObject("Distance");
        go.transform.SetParent(marker, false);
        go.transform.localPosition = new Vector3(0, 0.55f, 0);
        distanceText = go.AddComponent<TMPro.TextMeshPro>();
        distanceText.fontSize = 2.4f;
        distanceText.fontStyle = TMPro.FontStyles.Bold;
        distanceText.alignment = TMPro.TextAlignmentOptions.Center;
        distanceText.color = UiTheme.Text;
        Loc.ExcludeFromScene(distanceText);
        go.AddComponent<Billboard>().keepText = true;
        GameEvents.MissionStarted += OnMission;
    }

    private void OnDestroy() { GameEvents.MissionStarted -= OnMission; CurrentTarget = null; }
    private void OnMission(MissionDef m) => retarget = 0f;

    private void Update()
    {
        retarget -= Time.deltaTime;
        if (retarget <= 0f) { retarget = 1f; target = FindTarget(out height); CurrentTarget = target; }
        bool uiOpen = UIManager.Instance != null && UIManager.Instance.IsUIOpened;
        bool show = target != null && !uiOpen;
        if (marker.gameObject.activeSelf != show) marker.gameObject.SetActive(show);
        if (!show) return;

        marker.position = target.position + Vector3.up * (height + Mathf.Sin(Time.time * 2.5f) * 0.25f);
        var cam = Camera.main != null && Camera.main.isActiveAndEnabled ? Camera.main : FindViewCamera();
        if (cam != null)
        {
            float d = Vector3.Distance(cam.transform.position, target.position);
            int meters = Mathf.RoundToInt(d);
            if (meters != shownMeters) { shownMeters = meters; distanceText.text = meters < 8 ? "" : meters + " m"; }   // no new string (and text rebuild) every frame
            marker.localScale = Vector3.one * Mathf.Clamp(d / 18f, 1f, 6f);
        }
    }

    private static Camera FindViewCamera()
    {
        foreach (var c in Camera.allCameras) if (c.isActiveAndEnabled && c.targetTexture == null) return c; // skip the minimap camera
        return null;
    }

    private static Transform FindTarget(out float h)
    {
        h = 3f;
        var m = MissionManager.Instance?.Current;
        if (m == null) return null;
        switch (m.type)
        {
            case "startWell": h = 4f; return First<WellController>();
            case "optimize": h = 3f; return First<ControllStation>();
            case "healthyGreenhouse": case "allHealthy": case "harvestKg":
                h = 3f;
                foreach (var gh in FindObjectsByType<GreenhouseManager>(FindObjectsSortMode.None))
                    foreach (var b in gh.Cropbeds)
                        if (b != null && (m.type == "harvestKg" ? b.IsReadyToHarvest : !b.IsActive)) return b.transform;
                return m.type == "harvestKg" ? null : First<ControllStation>();
            case "enterVehicle": h = 4f; return Vehicle.Current == null && FarmTruck.Instance != null ? FarmTruck.Instance.transform : null;
            case "loadKg": h = 9f; return DeliveryZone.LoadingBay != null ? DeliveryZone.LoadingBay.transform : null;
            case "deliverKg": case "earnMoney": case "completeContract": h = 9f; return DeliveryZone.Market != null ? DeliveryZone.Market.transform : null;
            case "buyFeed": case "buyAnimal": case "buyUpgrade": case "hire_driver": case "project_house": h = 4.5f; return First<ShopStall>();
            case "collectProducts": h = 2.5f; return First<PenCrate>();
            case "cleanPen": h = 4f; foreach (var t in FindObjectsByType<PenTask>(FindObjectsSortMode.None)) if (t.kind == PenTaskKind.Clean) return t.transform; return null;
            case "plantField": case "harvestField":
                h = 2.5f;
                if (FarmFields.Instance != null) foreach (var f in FarmFields.Instance.Fields)
                {
                    var s = FarmSim.Summarize(f);
                    if (f.View != null && (m.type == "plantField" ? s.sown < s.cells : s.ripe > 0)) return f.View.transform;
                }
                return null;
            case "tractorWork": case "tractorPlow": case "tractorHarvest":
                h = 4f;
                if (Vehicle.Current is Tractor && FarmFields.Instance != null && FarmFields.Instance.Fields.Count > 0 && FarmFields.Instance.Fields[0].View != null) return FarmFields.Instance.Fields[0].View.transform;
                return Tractor.Instance != null ? Tractor.Instance.transform : null;
            default:
                foreach (var hook in TargetHooks) { var t = hook(m, out h); if (t != null) return t; }
                return null;
        }
    }

    private static Transform First<T>() where T : Component
    {
        var c = FindAnyObjectByType<T>();
        return c != null ? c.transform : null;
    }
}
