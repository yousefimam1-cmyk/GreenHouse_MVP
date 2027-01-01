using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Navigation in the open world: the full map (N) frames the whole world and shows a list of places beside it
/// (owned / for-sale land, discovered places, fast travel fee). W / S or the D-pad pick a place, Enter / A sets (or
/// clears) a waypoint there, E / X fast-travels to it (Farming-Simulator style: only places you have visited, for a
/// small fee by distance). Clicking on the map sets a waypoint (snaps to a place), right click clears it, the mouse
/// wheel zooms. The waypoint shows as a beam with the distance in the world, a "W" on the minimap and a HUD line.
/// </summary>
[MazraaSystem(52)]
public class WorldMap : MonoBehaviour
{
    public static WorldMap Instance { get; private set; }

    public Vector3? Waypoint { get; private set; }
    public WorldPoi WaypointPoi { get; private set; }
    public int Selected { get; private set; }
    public bool PanelVisible => panel != null && panel.gameObject.activeSelf;
    public string ListText { get { var sb = new StringBuilder(); foreach (var c in cardsNow) sb.Append(c.title).Append(" ").Append(c.sub).Append("\n"); return sb.ToString(); } }

    public static int FeeBase => Prices.Cost(20);
    public static float FeePerMetre => 0.05f * Prices.Money.cost;
    public const float ReachedRadius = 12f;

    private Canvas canvas;
    private RectTransform panel;
    private GameObject marker;
    private TextMeshPro markerText;
    private float listTimer;

    private void Awake() => Instance = this;

    private void Start()
    {
        HudLines.Status.Add(HudLine);
        OpenWorld.Built += OnWorldBuilt;
        Loc.OnLanguageChanged += Refresh;
        BuildUI();
        BuildMarker();
    }

    private void OnDestroy()
    {
        HudLines.Status.Remove(HudLine);
        OpenWorld.Built -= OnWorldBuilt;
        Loc.OnLanguageChanged -= Refresh;
        if (Instance == this) Instance = null;
    }

    private void OnWorldBuilt() { ClearWaypoint(); Selected = 0; }

    private static OpenWorld World => OpenWorld.Instance;

    /// <summary>Places on the map list: your farm, then every place of the world (service places, neighbours, land).</summary>
    public List<WorldPoi> Entries
    {
        get
        {
            var w = World;
            return w != null && w.Layout != null ? w.Layout.Pois : new List<WorldPoi>();
        }
    }

    // ------------------------------------------------------------------ waypoint

    public void SetWaypoint(Vector3 p, WorldPoi poi = null)
    {
        Waypoint = new Vector3(p.x, World != null ? World.GroundY(p) : p.y, p.z);
        WaypointPoi = poi;
        if (marker != null) { marker.transform.position = Waypoint.Value; marker.SetActive(true); }
        Refresh();
    }

    public void ClearWaypoint()
    {
        Waypoint = null; WaypointPoi = null;
        if (marker != null) marker.SetActive(false);
        Refresh();
    }

    public float WaypointDistance(Vector3 from)
    {
        if (!Waypoint.HasValue) return -1f;
        Vector3 d = Waypoint.Value - from; d.y = 0f;
        return d.magnitude;
    }

    public static string Metres(float m) => m >= 1000f ? (m / 1000f).ToString("0.0") + " " + Loc.Raw("km") : Mathf.RoundToInt(m) + " m";

    /// <summary>Compass direction (N, NE, E...) from a to b, translated.</summary>
    public static string Compass(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        float a = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        if (a < 0f) a += 360f;
        string[] k = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };
        return Loc.Raw(k[Mathf.RoundToInt(a / 45f) % 8]);
    }

    private string HudLine()
    {
        if (!Waypoint.HasValue) return "";
        var a = Minimap.Anchor();
        if (a == null) return "";
        string name = WaypointPoi != null ? Loc.Raw(WaypointPoi.nameEn) : Loc.Raw("Waypoint");
        return Loc.Display(Loc.Raw("Waypoint") + ": " + name + " - " + Metres(WaypointDistance(a.position)) + " " + Compass(a.position, Waypoint.Value));
    }

    // ------------------------------------------------------------------ fast travel

    public int Fee(WorldPoi p, Vector3 from)
    {
        if (p == null) return 0;
        Vector3 d = p.arrival - from; d.y = 0f;
        return FeeBase + Mathf.RoundToInt(d.magnitude * FeePerMetre / 5f) * 5;
    }

    // ---------------- one press: the nearest town ----------------

    /// <summary>The fee of the nearest-town button: nothing when it cannot be paid (nobody is left stranded), nothing for a co-op guest (the farm's money changes on the host only).</summary>
    public int TownFee(WorldPoi p, Vector3 from)
    {
        int fee = Fee(p, from); var eco = EconomyManager.Instance;
        return NetSession.IsClient || eco == null || eco.Money < fee ? 0 : fee;
    }

    public static bool IsTown(WorldPoi p) => p != null && (p.kind == PoiKind.Town || p.kind == PoiKind.OldVillage || p.kind == PoiKind.Ezba);

    /// <summary>The nearest town from here that you are not already in, or null.</summary>
    public WorldPoi NearestTown(Vector3 from)
    {
        WorldPoi best = null; float near = float.MaxValue;
        foreach (var p in Entries)
        {
            if (!IsTown(p)) continue;
            float d = Flat(p.pos - from).magnitude;
            if (d < p.radius + 25f || Flat(p.arrival - from).magnitude < 25f) continue;   // you are there
            if (d < near) { near = d; best = p; }
        }
        return best;
    }

    /// <summary>"Town market, 1.2 km, 45 SAR" (translated, not shaped), or "" with nowhere to go.</summary>
    public string TownLine()
    {
        var a = Minimap.Anchor();
        var p = a != null ? NearestTown(a.position) : null;
        return p == null ? "" : Loc.Raw(p.nameEn) + " - " + Metres(Flat(p.arrival - a.position).magnitude) + " - " + TownFee(p, a.position).ToString("N0") + " " + Loc.Raw("SAR");
    }

    public bool GoToTown()
    {
        var a = Minimap.Anchor();
        var p = a != null ? NearestTown(a.position) : null;
        if (p == null) { Alert(Loc.T("Not available")); return false; }
        return FastTravel(p, false);
    }

    /// <summary>Something is being timed or played: nobody leaves in the middle of it (English key, or null).</summary>
    public static string BusyBlock()
    {
        if (ScenarioManager.Instance != null && ScenarioManager.Instance.Running) return "Finish the timed task first";
        if (StoryManager.Instance != null && StoryManager.Instance.TimeLeft >= 0f) return "Finish the timed task first";
        if (Party.Instance != null && Party.Instance.Running) return "Finish the game first";
        return null;
    }

    /// <summary>Free, level ground at the place's arrival, by the road: room for the vehicle and what it pulls.</summary>
    public Vector3 ArrivalSpot(WorldPoi p, Vehicle v, Quaternion rot)
    {
        var w = World;
        float need = v == null ? 0.5f : Mathf.Max(1.8f, v.BodyHalfExtents.z), back = v != null && v.Trailer != null ? v.TrailerLength + 1f : v is Tractor ? 2.5f : 0f;
        Vector3 fwd = rot * Vector3.forward;
        for (float r = 0f; r <= 36f; r += 3f)
            for (int k = 0; k < (r == 0f ? 1 : 16); k++)
            {
                Vector3 q = w.OnGround(p.arrival + Quaternion.Euler(0f, k * 22.5f, 0f) * Vector3.forward * r, 0f);
                if (!StuckRescue.Clear(q, need) || (back > 0f && !StuckRescue.Clear(w.OnGround(q - fwd * back, 0f), need))) continue;
                bool taken = false;
                foreach (var o in FindObjectsByType<Vehicle>(FindObjectsSortMode.None)) if (o != v && Flat(o.transform.position - q).magnitude < need + o.BodyHalfExtents.z) taken = true;
                if (!taken) return q;
            }
        return w.OnGround(p.arrival, 0f);
    }

    /// <summary>English Loc key of why fast travel there is not possible now (null = possible).</summary>
    public string FastTravelBlock(WorldPoi p, bool mustHaveSeen = true)
    {
        var w = World;
        if (w == null || p == null || w.Layout == null) return "Not available";
        if (mustHaveSeen && !w.Seen(p)) return "Visit it first to unlock fast travel";
        string busy = BusyBlock(); if (busy != null) return busy;
        var a = Minimap.Anchor();
        var eco = EconomyManager.Instance;
        if (a != null && Flat(a.position - p.arrival).magnitude < 25f) return "You are already here";
        if (mustHaveSeen && (eco == null || eco.Money < Fee(p, a != null ? a.position : p.arrival))) return "Not enough money";
        return null;
    }

    /// <summary>Move the player (or the vehicle being driven, with its load) to a place's arrival spot for a fee.</summary>
    public bool FastTravel(WorldPoi p, bool mustHaveSeen = true)
    {
        string why = FastTravelBlock(p, mustHaveSeen);
        if (why != null) { Alert(Loc.T(why)); return false; }
        var a = Minimap.Anchor();
        Vector3 from = a != null ? a.position : p.arrival;
        int fee = mustHaveSeen ? Fee(p, from) : TownFee(p, from);
        var w = World;
        Vector3 dest;
        Vector3 look = p.pos - p.arrival; look.y = 0f;
        Quaternion rot = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look.normalized) : Quaternion.identity;
        w.StreamNow(p.arrival);   // the place is there when the picture comes back
        var v = Vehicle.Current;
        dest = ArrivalSpot(p, v, rot);
        if (v != null)
        {
            v.RescueTo(dest, rot.eulerAngles.y);   // stands on its wheels
            var body = v.GetComponent<Rigidbody>();
            if (body != null) v.transform.SetPositionAndRotation(body.position, body.rotation);   // now, not at the next physics step: the tow ball is read from it
            if (v.Trailer != null) v.Trailer.PlaceBehind(v.TowPoint, v.Yaw);
        }
        else
        {
            var inputs = FindAnyObjectByType<StarterAssets.StarterAssetsInputs>();
            if (inputs == null) return false;
            var cc = inputs.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;   // the controller would snap the player back
            inputs.transform.SetPositionAndRotation(dest + Vector3.up * 0.1f, rot);
            if (cc != null) cc.enabled = true;
            AnimalRide.Moved();   // on a horse, the horse comes too
            foreach (var pet in FindObjectsByType<Actor>(FindObjectsSortMode.None)) if (pet.mode == ActorMode.FollowPlayer) pet.CatchUp(inputs.transform);
        }
        using (Ledger.As(Ledger.Other)) EconomyManager.Instance.AddMoney(-fee);
        if (Minimap.Instance != null && Minimap.Instance.FullOpen) Minimap.Instance.SetFull(false);
        if (WaypointPoi == p) ClearWaypoint();
        FadeIn();
        GameEvents.RaiseCustom("fastTravel", 1f);
        Alert(Loc.T("Fast travel to {0} for {1} SAR", Loc.Raw(p.nameEn), fee.ToString("N0")));
        return true;
    }

    // ------------------------------------------------------------------ UI

    private CanvasGroup veil;
    /// <summary>The new place comes up out of black.</summary>
    private void FadeIn()
    {
        if (veil == null)
        {
            var c = MenuKit.Canvas("Travel fade", transform, 70);
            var img = MenuKit.Rect("Black", c.transform, typeof(UnityEngine.UI.Image)); MenuKit.Stretch(img);
            var i = img.GetComponent<UnityEngine.UI.Image>(); i.color = Color.black; i.raycastTarget = false;
            veil = img.gameObject.AddComponent<CanvasGroup>(); veil.blocksRaycasts = false;
        }
        veil.alpha = 1f; veil.gameObject.SetActive(true);
    }

    private void TickFade()
    {
        if (veil == null || !veil.gameObject.activeSelf) return;
        veil.alpha = Mathf.Max(0f, veil.alpha - Mathf.Min(Time.unscaledDeltaTime, 0.05f) / 0.6f);
        if (veil.alpha <= 0f) veil.gameObject.SetActive(false);
    }

    private void BuildUI()
    {
        canvas = MenuKit.Canvas("World Map UI", transform, 42);   // until the map's own page is there
        panel = MenuKit.Rect("Places", canvas.transform);
        rows = new RowCards(panel, "Place cards", ListW, RowH);
        rows.onClick = i => { var e = Entries; if (i < e.Count) { if (Selected == i) ToggleWaypoint(e[i]); Selected = i; listTimer = 0f; } };
        rows.root.anchorMin = rows.root.anchorMax = rows.root.pivot = new Vector2(0f, 1f); rows.root.anchoredPosition = Vector2.zero;
        panel.gameObject.SetActive(false);
    }

    /// <summary>A button of the page's bottom bar.</summary>
    public void Key(string key)
    {
        var list = Entries; if (Selected < 0 || Selected >= list.Count) return;
        if (key == "Enter") ToggleWaypoint(list[Selected]); else if (key == "F") FastTravel(list[Selected]); else if (key == "9") GoToTown();
        listTimer = 0f;
    }


    private void BuildMarker()
    {
        marker = new GameObject("Waypoint");
        var glow = Build.Mat(new Color(0.3f, 0.85f, 1f), 0.6f, 0f, new Color(0.6f, 2.2f, 3f));
        Build.Part(PrimitiveType.Cylinder, marker.transform, new Vector3(0f, 20f, 0f), new Vector3(0.5f, 20f, 0.5f), glow, "Beam");
        var t = new GameObject("Distance");
        t.transform.SetParent(marker.transform, false);
        t.transform.localPosition = new Vector3(0f, 6f, 0f);
        markerText = t.AddComponent<TextMeshPro>();
        Loc.ApplyFont(markerText);   // the distance is in Arabic letters too
        markerText.alignment = TextAlignmentOptions.Center;
        markerText.fontSize = 8f;
        markerText.color = new Color(0.7f, 0.95f, 1f);
        Loc.ExcludeFromScene(markerText);
        t.AddComponent<Billboard>().keepText = true;
        var icon = MinimapIcon.Add(marker, MinimapIconKind.Custom, new Color(0.3f, 0.85f, 1f), "W", 18f);
        if (icon != null) icon.showOnMinimap = true;
        marker.SetActive(false);
    }

    private void Refresh() { listTimer = 0f; }

    private void Update()
    {
        var a = Minimap.Anchor();
        if (Waypoint.HasValue && a != null)
        {
            float d = WaypointDistance(a.position);
            if (markerText != null) markerText.text = Metres(d);
            if (marker != null) marker.transform.localScale = Vector3.one * Mathf.Clamp(d / 120f, 1f, 8f);
            if (d < ReachedRadius) { Alert(Loc.T("Waypoint reached")); ClearWaypoint(); }
        }
        TickFade();
        var map = Minimap.Instance;
        bool open = map != null && map.FullOpen && World != null && World.IsBuilt;
        if (panel != null && panel.gameObject.activeSelf != open) { panel.gameObject.SetActive(open); listTimer = 0f; }
        if (!open) return;
        var list = Entries;
        if (list.Count == 0) return;
        Selected = Mathf.Clamp(Selected, 0, list.Count - 1);
        int v = MenuNav.Vertical();
        if (v != 0) { Selected = (Selected + v + list.Count) % list.Count; listTimer = 0f; }
        if (MenuNav.Confirm()) ToggleWaypoint(list[Selected]);
        if (MenuNav.Extra()) FastTravel(list[Selected]);
        MouseInput(map, list);
        listTimer -= Time.unscaledDeltaTime;
        if (listTimer <= 0f) { listTimer = 0.5f; UpdateList(list, a); }
    }

    public void ToggleWaypoint(WorldPoi p)
    {
        if (p == null) return;
        if (WaypointPoi == p) ClearWaypoint(); else SetWaypoint(p.pos, p);
    }

    private void MouseInput(Minimap map, List<WorldPoi> list)
    {
        var mouse = Mouse.current;
        if (mouse == null || map.FullMapRect == null) return;
        float scroll = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(scroll) > 0.01f) map.SetFullView(map.Center, map.FullRange * (scroll > 0f ? 0.8f : 1.25f));
        bool left = mouse.leftButton.wasPressedThisFrame, right = mouse.rightButton.wasPressedThisFrame;
        if (!left && !right) return;
        if (right) { ClearWaypoint(); return; }
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(map.FullMapRect, mouse.position.ReadValue(), null, out Vector2 local)) return;
        float k = map.fullSize * 0.5f / map.FullRange;
        if (Mathf.Abs(local.x) > map.fullSize * 0.5f || Mathf.Abs(local.y) > map.fullSize * 0.5f) return;
        MapClick(local, k, map.Center, list);
    }

    /// <summary>A click on the full map at a pixel offset from its centre: waypoint there, snapped to a place within 24 px.</summary>
    public void MapClick(Vector2 local, float pixelsPerMetre, Vector3 center, List<WorldPoi> list)
    {
        Vector3 world = center + new Vector3(local.x / pixelsPerMetre, 0f, local.y / pixelsPerMetre);
        WorldPoi best = null; float bd = 24f / pixelsPerMetre;
        foreach (var p in list) { float d = Flat(p.pos - world).magnitude; if (d < bd) { bd = d; best = p; } }
        if (best != null) { Selected = list.IndexOf(best); SetWaypoint(best.pos, best); }
        else SetWaypoint(world);
    }

    private void UpdateList(List<WorldPoi> list, Transform anchor)
    {
        var w = World;
        var mm = Minimap.Instance; float h = mm.FullHeight, wide = Mathf.Clamp(mm.FullListWidth, 300f, 760f);
        if (mm.FullContent != null && panel.parent != mm.FullContent) panel.SetParent(mm.FullContent, false);
        MenuTable.Place(panel, 0f, 0f, wide, h, mm.FullContent != null ? mm.FullContent.sizeDelta.x : wide, Loc.IsArabic); rows.SetWidth(wide);
        int most = RowsThatFit(h);
        cardsNow.Clear();
        for (int i = 0; i < list.Count; i++)
        {
            var p = list[i];
            bool land = p.kind == PoiKind.Land, known = w.Known(p), seen = w.Seen(p);
            string name = known ? Loc.Pick(Loc.Raw(p.nameEn) , p.nameAr): Loc.Raw("Unknown place");
            string state;
            if (land) state = WorldLand.Instance != null && WorldLand.Instance.Owned(p.parcel) ? Loc.Raw("owned") : Loc.Raw("for sale") + " " + p.parcel.price.ToString("N0");
            else state = seen ? Loc.Raw("fast travel") + " " + Fee(p, anchor != null ? anchor.position : p.arrival).ToString("N0") : "";   // the grey name says it
            cardsNow.Add(new RowCard
            {
                icon = WaypointPoi == p ? "pin" : PoiIcon(p.kind), title = Loc.Display(ShopUI.CardName(name)), sub = Loc.Display(state), dim = !seen && !land,
                value = anchor != null ? Loc.Display(Metres(Flat(anchor.position - p.pos).magnitude)) : "",
            });
        }
        rows.Show(cardsNow, Selected, most);
    }

    private RowCards rows;
    private readonly List<RowCard> cardsNow = new List<RowCard>();
    private const float ListW = 470f, RowH = 64f;

    /// <summary>Rows of a list this high (tests).</summary>
    public static int RowsThatFit(float height) => Mathf.Max(2, (int)((height + 4f) / (RowH + 4f)));

    /// <summary>Picture of a place in the list.</summary>
    public static string PoiIcon(PoiKind k)
    {
        switch (k)
        {
            case PoiKind.Farm: return "poi_home";
            case PoiKind.Town: case PoiKind.OldVillage: case PoiKind.Ezba: return "poi_town";
            case PoiKind.Fuel: case PoiKind.RestStop: return "poi_fuel";
            case PoiKind.Dealer: return "poi_workshop";
            case PoiKind.Silo: return "poi_silo";
            case PoiKind.Dairy: return "milk";
            case PoiKind.Fodder: return "crop_alfalfa";
            case PoiKind.Port: case PoiKind.Ferry: return "poi_port";
            case PoiKind.Gin: return "crop_cotton";
            case PoiKind.RiceMill: return "crop_rice";
            case PoiKind.VillageSouq: case PoiKind.Moulid: return "poi_market";
            case PoiKind.Neighbour: return "poi_farm";
            case PoiKind.Land: case PoiKind.Pivots: return "poi_field";
            case PoiKind.Oasis: case PoiKind.Island: return "poi_oasis";
            case PoiKind.CamelMarket: return "animal_camel";
            case PoiKind.DateFactory: return "crop_dates";
            case PoiKind.WadiDam: case PoiKind.Barrage: return "poi_canal";
            case PoiKind.BridgeCafe: return "shop_jar";
            case PoiKind.FishLake: return "animal_fish";
            case PoiKind.SugarFactory: case PoiKind.BrickKiln: case PoiKind.Quarry: return "poi_cooperative";
            default: return "flag";
        }
    }

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    private static void Alert(string msg) { if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(msg); }
}
