using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Round minimap at the bottom-left of the HUD (Farming Simulator layout; bottom-right in Arabic): an orthographic camera
/// looks straight down (UI layer culled) into a
/// RenderTexture, turning with the player's view; icons are drawn as UI on top (player arrow, vehicles, greenhouses,
/// field plots, pen, shop stalls, loading bay, market, current objective, plus any MinimapIcon a feature adds).
/// N (View / Share on a gamepad) opens a full-screen north-up map with a legend. Field plots carry their field number;
/// the GPS route to the waypoint (GpsRoute) is drawn as a dotted line on both maps.
/// </summary>
[MazraaSystem(50)]
public class Minimap : MonoBehaviour
{
    public static Minimap Instance { get; private set; }

    public float miniRange = 45f;          // metres from centre to the rim
    public float miniSize = 240f;          // pixels (diameter)
    public float fullSize = 880f;          // pixels
    public int textureSize = 512;

    public bool FullOpen { get; private set; }
    public Camera MapCamera => mapCam;
    public float ViewYaw { get; private set; }
    public Vector3 Center { get; private set; }
    public float FullRange { get; private set; } = 150f;

    // ---- open world (World/WorldMap): the full map can frame the whole world, zoom, and map clicks set waypoints
    /// <summary>Largest half-range of the full map (OpenWorld sets it to the world's half-size).</summary>
    public static float MaxFullRange = 400f;
    /// <summary>The full map's icon layer (same size and centre as the map image): map clicks are measured in it.</summary>
    public RectTransform FullMapRect => fullIcons;
    private MenuFrame frame;   // the map is the first page of the menu
    /// <summary>Free area beside the map for the list of places (WorldMap).</summary>
    public RectTransform FullContent => frame != null ? frame.content : null;
    public float FullListWidth => frame != null ? frame.Width - fullFrame.sizeDelta.x - UiTheme.S6 : 470f;
    public float FullHeight => frame != null ? frame.Height : 860f;
    /// <summary>Look at a part of the full map (zoom / pan), clamped to 40 m .. MaxFullRange.</summary>
    public void SetFullView(Vector3 center, float range) { Center = center; FullRange = Mathf.Clamp(range, 40f, MaxFullRange); }
    // ---- end open world

    private Camera mapCam;
    private float nextMapRender;
    /// <summary>Seconds between minimap camera renders (0 = every frame).</summary>
    public static float MiniRenderInterval = 1f, FullRenderInterval = 0.1f;
    /// <summary>
    /// The round map shows a north-up picture MiniOversize times larger than the circle and turns / slides that picture every
    /// frame. The camera (a whole extra HDRP render) only works again after MiniMoveShare of the range was walked, or once a second.
    /// </summary>
    public const float MiniOversize = 1.5f, MiniMoveShare = 0.3f;
    private RectTransform miniMap;
    private Vector3 shotAt; private bool haveShot;
    /// <summary>Minimap camera renders so far (tests, F3 overlay).</summary>
    public int MapRenders { get; private set; }
    /// <summary>The round map is on screen.</summary>
    public bool MiniShown => miniRoot != null && miniRoot.gameObject.activeSelf;

    /// <summary>True when a throttled render is due at time now; schedules the next one.</summary>
    public static bool RenderDue(ref float next, float now, float interval)
    {
        if (interval <= 0f) return true;
        if (now < next && next - now <= interval) return false;   // (a clock jump back re-arms it)
        next = now + interval;
        return true;
    }
    private RenderTexture rt;
    private Canvas canvas;
    private RectTransform miniRoot, miniIcons, fullRoot, fullIcons, miniArrow, fullArrow, northTag, fullFrame;
    
    private readonly List<RectTransform> miniPool = new List<RectTransform>(), fullPool = new List<RectTransform>();
    private RectTransform miniObjective, fullObjective;
    private readonly List<RectTransform> miniRoute = new List<RectTransform>(), fullRoute = new List<RectTransform>();
    private static readonly Color RouteColor = new Color(1f, 0.62f, 0.12f, 0.95f);
    private Texture2D circleTex;
    private float scanTimer;
    private int openedFrame;

    private static readonly Color Sand = new Color(0.78f, 0.68f, 0.5f);

    private void Awake() { Instance = this; }
    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        Loc.OnLanguageChanged -= RefreshTexts;
        if (rt != null) rt.Release();
    }

    private void Start()
    {
        BuildCamera();
        BuildUI();
        Loc.OnLanguageChanged += RefreshTexts;
        RefreshTexts();
        scanTimer = 0.5f;
    }

    // ------------------------------------------------------------------ build

    private void BuildCamera()
    {
        rt = new RenderTexture(textureSize, textureSize, 16);
        rt.name = "Minimap RT";
        var go = new GameObject("Minimap Camera");
        go.transform.SetParent(transform, false);
        mapCam = go.AddComponent<Camera>();
        mapCam.orthographic = true;
        mapCam.orthographicSize = miniRange;
        mapCam.nearClipPlane = 1f;
        mapCam.farClipPlane = 400f;
        mapCam.clearFlags = CameraClearFlags.SolidColor;
        mapCam.backgroundColor = Sand;
        mapCam.cullingMask = ~((1 << 5) | (1 << MazraaFx.Layer));        // everything but UI and weather effects
        mapCam.depth = -10f;
        mapCam.targetTexture = rt;
        // Top-down map needs no shadows, SSAO, SSR or volumetrics: saves a full shadow pass and the screen-space effects every frame.
        // HDRP clears with the sky unless the camera's clear mode says Color.
        var hd = mapCam.GetComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData>();
        if (hd == null) hd = mapCam.gameObject.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData>();
        if (hd != null)
        {
            hd.clearColorMode = UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData.ClearColorMode.Color;
            hd.backgroundColorHDR = Sand.linear;
            hd.stopNaNs = true;
            hd.customRenderingSettings = true;
            hd.hasPersistentHistory = true;   // the camera is off most frames: without this HDRP throws its buffers away and makes them again for every render
            foreach (var f in new[] { UnityEngine.Rendering.HighDefinition.FrameSettingsField.ShadowMaps, UnityEngine.Rendering.HighDefinition.FrameSettingsField.SSAO,
                UnityEngine.Rendering.HighDefinition.FrameSettingsField.SSR, UnityEngine.Rendering.HighDefinition.FrameSettingsField.Volumetrics,
                UnityEngine.Rendering.HighDefinition.FrameSettingsField.ContactShadows,
                UnityEngine.Rendering.HighDefinition.FrameSettingsField.Refraction, UnityEngine.Rendering.HighDefinition.FrameSettingsField.Distortion, UnityEngine.Rendering.HighDefinition.FrameSettingsField.MotionVectors,   // a flat picture from above: nothing to see through glass
                UnityEngine.Rendering.HighDefinition.FrameSettingsField.VolumetricClouds })
            {
                hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)f] = true;
                hd.renderingPathCustomFrameSettings.SetEnabled(f, false);
            }
        }
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
    }

    /// <summary>White disc with soft edge (mask and frame for the round minimap).</summary>
    public static Texture2D CircleTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var px = new Color[size * size];
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - r, dy = y + 0.5f - r;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(r - d));
            }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    private void BuildUI()
    {
        canvas = MenuKit.Canvas("Minimap UI", transform, 41);
        circleTex = CircleTexture(128);

        // Minimap: frame disc, masked disc with the map, icons, arrow.
        miniRoot = MenuKit.Rect("Minimap", canvas.transform);
        PlaceMini(false);
        miniRoot.sizeDelta = new Vector2(miniSize, miniSize);
        var frame = MenuKit.Rect("Frame", miniRoot, typeof(RawImage));
        MenuKit.Stretch(frame, -6f);
        var frameImg = frame.GetComponent<RawImage>(); frameImg.texture = circleTex; frameImg.color = UiTheme.GlassStrong; frameImg.raycastTarget = false;
        var bezel = MenuKit.Rect("Bezel", miniRoot, typeof(Image));   // thin light ring on top of the map edge
        MenuKit.Stretch(bezel, -3f);
        var bz = bezel.GetComponent<Image>(); bz.raycastTarget = false; bz.sprite = UiKit.Kit("ring_thin"); bz.color = UiTheme.Stroke; bz.enabled = bz.sprite != null;
        var maskRt = MenuKit.Rect("Mask", miniRoot, typeof(RawImage), typeof(Mask));
        MenuKit.Stretch(maskRt);
        var maskImg = maskRt.GetComponent<RawImage>(); maskImg.texture = circleTex; maskImg.raycastTarget = false;
        maskRt.GetComponent<Mask>().showMaskGraphic = false;
        var map = MenuKit.Rect("Map", maskRt, typeof(RawImage));
        map.anchorMin = map.anchorMax = map.pivot = new Vector2(0.5f, 0.5f);
        map.sizeDelta = new Vector2(miniSize, miniSize) * MiniOversize;
        miniMap = map;
        var mapImg = map.GetComponent<RawImage>(); mapImg.texture = rt; mapImg.raycastTarget = false;
        miniIcons = MenuKit.Rect("Icons", miniRoot);
        MenuKit.Stretch(miniIcons);
        miniObjective = MakeIcon(miniIcons, new Color(1f, 0.5f, 0.1f), 16f, true);
        miniArrow = MakeArrow(miniRoot, 0.8f);
        northTag = MenuKit.Rect("North", miniRoot);
        northTag.sizeDelta = new Vector2(30, 30);
        var n = MenuKit.Text(northTag, UiTheme.Small, UiTheme.Accent); MenuKit.Stretch(n.rectTransform); n.alignment = TextAlignmentOptions.Center; n.text = "<b>N</b>";

        // Full map
        fullRoot = (RectTransform)MenuKit.Canvas("Map Page UI", transform, 62).transform;   // its own canvas: scaled like every page, also on a phone
        this.frame = new MenuFrame(fullRoot, "Map Page") { onKey = MapKey };
        fullFrame = MenuKit.Rect("Frame", this.frame.content);
        var fmap = MenuKit.Rect("Map", fullFrame, typeof(RawImage));
        fmap.anchorMin = fmap.anchorMax = fmap.pivot = new Vector2(0.5f, 0.5f);
        fmap.sizeDelta = new Vector2(fullSize, fullSize);
        var fimg = fmap.GetComponent<RawImage>(); fimg.texture = rt; fimg.raycastTarget = false;
        fullIcons = MenuKit.Rect("Icons", fmap);
        MenuKit.Stretch(fullIcons);
        fullObjective = MakeIcon(fullIcons, new Color(1f, 0.5f, 0.1f), 22f, true);
        fullArrow = MakeArrow(fullIcons, 1.1f);
        fullRoot.gameObject.SetActive(false);
    }

    private static RectTransform MakeIcon(Transform parent, Color c, float size, bool diamond)
    {
        var rt = MenuKit.Rect("Icon", parent, typeof(Image));
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(size, size);
        var img = rt.GetComponent<Image>(); img.color = c; img.raycastTarget = false;
        if (diamond) rt.localRotation = Quaternion.Euler(0, 0, 45f);
        return rt;
    }

    // Chevron made of two bars, pointing up.
    private static RectTransform MakeArrow(Transform parent, float scale)
    {
        var holder = MenuKit.Rect("Player", parent);
        holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(0.5f, 0.5f);
        holder.sizeDelta = new Vector2(30, 30) * scale;
        foreach (float a in new[] { -35f, 35f })
        {
            var bar = MenuKit.Rect("Bar", holder, typeof(Image));
            bar.sizeDelta = new Vector2(6f, 22f) * scale;
            bar.anchoredPosition = new Vector2(a > 0 ? 5f : -5f, 0) * scale;
            bar.localRotation = Quaternion.Euler(0, 0, a);
            var img = bar.GetComponent<Image>(); img.color = new Color(1f, 1f, 1f, 0.95f); img.raycastTarget = false;
        }
        return holder;
    }

    /// <summary>Bottom-left corner (bottom-right for right-to-left reading), like Farming Simulator's minimap.</summary>
    private void PlaceMini(bool rtl)
    {
        float x = rtl ? 1f : 0f;
        miniRoot.anchorMin = miniRoot.anchorMax = miniRoot.pivot = new Vector2(x, 0f);
        miniRoot.anchoredPosition = new Vector2(rtl ? -30f : 30f, 30f);
    }

    public RectTransform MiniRoot => miniRoot;

    private void RefreshTexts()
    {
        if (miniRoot != null) PlaceMini(Loc.IsArabic);
        if (FullOpen) LayoutFull();
    }

    // page icons, sub pages and keys; the map as large as fits on the far side, the places beside it
    private void LayoutFull()
    {
        if (frame == null) return;
        frame.Layout(MenuFrame.Tab.Map, UiText.T("Map"), WithTown(GameMenu.KeyLine("[Enter] Waypoint", "[F] Fast travel", "[;] " + SizeName(SizeMode), "['] " + ColoursName(), "[Esc] Close")), new[] { UiText.T("Map"), UiText.T("Fields") }, 0,
            new System.Action[] { null, () => { SetFull(false); if (FarmInfoScreen.Instance != null) FarmInfoScreen.Instance.Show(FarmInfoScreen.Page.Fields); } });
        fullSize = Mathf.Min(frame.Height, frame.Width - 380f);
        ((RectTransform)fullIcons.parent).sizeDelta = new Vector2(fullSize, fullSize);
        MenuTable.Place(fullFrame, frame.Width - fullSize, 0f, fullSize, fullSize, frame.Width, Loc.IsArabic);
    }

    // one press to the nearest town, named with its distance and fee
    private static string WithTown(string keys)
    {
        var wm = WorldMap.Instance;
        string line = wm != null ? wm.TownLine() : "";
        if (line == "") return keys;
        string town = Loc.Display("[9] " + Loc.Raw("Nearest town") + ": " + line);
        return Loc.IsArabic ? town + "   " + keys : keys + "   " + town;
    }

    private static string ColoursName() => "Field colours: " + (FarmFields.Instance != null ? FarmFields.LayerName(FarmFields.Instance.MapLayer) : "Crop");

    public static string LegendText()
    {
        var sb = new System.Text.StringBuilder();
        sb.Append(MenuKit.Title(UiText.T("Legend")));
        Entry(sb, new Color(1f, 1f, 1f), UiText.Raw("You"));
        Entry(sb, new Color(1f, 0.5f, 0.1f), UiText.Raw("Objective"));
        Entry(sb, MinimapIcon.DefaultColor(MinimapIconKind.Vehicle), UiText.Raw("Vehicles"));
        Entry(sb, MinimapIcon.DefaultColor(MinimapIconKind.Greenhouse), UiText.Raw("Greenhouses"));
        Entry(sb, MinimapIcon.DefaultColor(MinimapIconKind.Field), UiText.Raw("Field plots"));
        Entry(sb, MinimapIcon.DefaultColor(MinimapIconKind.Pen), UiText.Raw("Animal pen"));
        Entry(sb, MinimapIcon.DefaultColor(MinimapIconKind.Shop), UiText.Raw("Shops"));
        Entry(sb, MinimapIcon.DefaultColor(MinimapIconKind.LoadingBay), UiText.Raw("Loading bay"));
        Entry(sb, MinimapIcon.DefaultColor(MinimapIconKind.Market), UiText.Raw("Market"));
        return sb.ToString();
    }

    private static void Entry(System.Text.StringBuilder sb, Color c, string name)
    {
        string sq = "<color=#" + ColorUtility.ToHtmlStringRGB(c) + ">■</color>";
        sb.Append('\n').Append(Loc.IsArabic ? Loc.Display(name) + "  " + sq : sq + "  " + name);
    }

    // ------------------------------------------------------------------ icons

    /// <summary>Tag the farm's places and vehicles (runs every 2 s; features can add MinimapIcon themselves).</summary>
    public void ScanWorld()
    {
        foreach (var v in FindObjectsByType<Vehicle>(FindObjectsSortMode.None)) Tag(v, MinimapIconKind.Vehicle, 16f);
        foreach (var g in FindObjectsByType<GreenhouseManager>(FindObjectsSortMode.None)) Tag(g, MinimapIconKind.Greenhouse, 22f);
        // FarmCore fields tag themselves (FarmFieldObject.RefreshIcon: field number, colour by the map layer)
        foreach (var s in FindObjectsByType<ShopStall>(FindObjectsSortMode.None)) Tag(s, MinimapIconKind.Shop, 15f);
        if (AnimalPen.Instance != null) Tag(AnimalPen.Instance, MinimapIconKind.Pen, 20f);
        if (DeliveryZone.LoadingBay != null) Tag(DeliveryZone.LoadingBay, MinimapIconKind.LoadingBay, 20f);
        if (DeliveryZone.Market != null) Tag(DeliveryZone.Market, MinimapIconKind.Market, 22f);
    }

    private static void Tag(Component c, MinimapIconKind kind, float size)
    {
        if (c == null || c.GetComponent<MinimapIcon>() != null) return;
        MinimapIcon.Add(c.gameObject, kind, MinimapIcon.DefaultColor(kind), "", size);
    }

    private RectTransform Pooled(List<RectTransform> pool, RectTransform parent, int i)
    {
        while (pool.Count <= i)
        {
            var icon = MakeIcon(parent, Color.white, 16f, false);
            var t = MenuKit.Text(icon, UiTheme.Caption, Color.black, "Letter");
            MenuKit.Stretch(t.rectTransform);
            t.alignment = TextAlignmentOptions.Center;
            pool.Add(icon);
        }
        return pool[i];
    }

    // ------------------------------------------------------------------ update

    // Anchor() runs several times a frame (map, world map, open world): the minimap of this scene remembers the player
    // instead of searching the whole scene on every call.
    private StarterAssets.StarterAssetsInputs cachedInputs;
    private static Transform PlayerTransform()
    {
        var mm = Instance;
        StarterAssets.StarterAssetsInputs inputs = mm != null ? mm.cachedInputs : null;
        if (inputs == null)
        {
            inputs = FindAnyObjectByType<StarterAssets.StarterAssetsInputs>();
            if (mm != null) mm.cachedInputs = inputs;
        }
        return inputs != null && inputs.gameObject.activeInHierarchy ? inputs.transform : null;
    }

    /// <summary>The thing the map follows: the vehicle being driven, else the player.</summary>
    public static Transform Anchor()
    {
        if (Vehicle.Current != null) return Vehicle.Current.transform;
        var p = PlayerTransform();
        if (p != null) return p;
        var cam = Camera.main;
        return cam != null ? cam.transform : null;
    }

    private static float ViewYawNow(Transform anchor)
    {
        var cam = Camera.main;
        if (cam != null && cam.isActiveAndEnabled && Vehicle.Current == null) return cam.transform.eulerAngles.y;
        return anchor != null ? anchor.eulerAngles.y : 0f;
    }

    private void Update()
    {
        scanTimer -= Time.unscaledDeltaTime;
        if (scanTimer <= 0f) { scanTimer = 2f; ScanWorld(); }
        if (miniRoot == null) return;
        if (FullOpen)
        {
            if (GameMenu.IsOpen || Time.frameCount == openedFrame) return;
            int turn = MenuFrame.TurnPressed();
            if (turn > 0) { SetFull(false); if (FarmInfoScreen.Instance != null) FarmInfoScreen.Instance.Show(FarmInfoScreen.Page.Fields); return; }
            if (turn < 0) { SetFull(false); if (FarmInfoScreen.Instance != null) FarmInfoScreen.Instance.Show(FarmInfoScreen.Page.Help); return; }
            if (Time.frameCount != openedFrame && (GameInput.Pressed(GameAction.Map) || MenuNav.Back())) SetFull(false);
            var pad = UnityEngine.InputSystem.Gamepad.current; var kb = UnityEngine.InputSystem.Keyboard.current;
            if (GameInput.Pressed(GameAction.MinimapSize) || (pad != null && pad.dpad.right.wasPressedThisFrame)) MapKey(";");
            else if ((kb != null && kb.digit9Key.wasPressedThisFrame) || (pad != null && pad.dpad.left.wasPressedThisFrame)) MapKey("9");
            else if ((kb != null && kb.quoteKey.wasPressedThisFrame) || (pad != null && pad.buttonWest.wasPressedThisFrame)) MapKey("'");
            return;
        }
        bool blocked = Time.timeScale == 0f || (UIManager.Instance != null && UIManager.Instance.IsUIOpened) || UIManager.PanelClosedFrame == Time.frameCount;
        if (!blocked && GameInput.Pressed(GameAction.Map)) SetFull(true);
        if (!blocked && GameInput.Pressed(GameAction.MinimapSize)) CycleSize();
    }

    // ---------------- size of the round map and the colours of the fields ----------------

    public const float NearRange = 45f, FarRange = 100f;
    private const string SizeKey = "mazraa.minimap";
    private int size = -1;
    /// <summary>0 = near, 1 = far (a wider area), 2 = hidden (not on a phone: the round map is its map button).</summary>
    public int SizeMode { get { if (size < 0) { size = Mathf.Clamp(PlayerPrefs.GetInt(SizeKey, 0), 0, 2); miniRange = size == 1 ? FarRange : NearRange; } return size; } }
    public bool MiniHidden => SizeMode == 2 && !TouchInput.Active;
    public static string SizeName(int mode) => mode == 1 ? "Minimap: far" : mode == 2 ? "Minimap: hidden" : "Minimap: near";

    public void CycleSize()
    {
        size = (SizeMode + 1) % (TouchInput.Active ? 2 : 3);
        miniRange = size == 1 ? FarRange : NearRange; haveShot = false;
        PlayerPrefs.SetInt(SizeKey, size);
        if (FullOpen) LayoutFull();
        else if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(Loc.T(SizeName(size)));
    }

    /// <summary>A key of the full map's bottom bar (pressed, clicked or tapped).</summary>
    public void MapKey(string k)
    {
        if (k == "Esc") { SetFull(false); return; }
        if (k == ";") CycleSize();
        else if (k == "'") { if (FarmFields.Instance != null) { FarmFields.Instance.CycleMapLayer(1); LayoutFull(); } }
        else if (WorldMap.Instance != null) WorldMap.Instance.Key(k);
    }

    public void SetFull(bool open)
    {
        if (fullRoot == null || open == FullOpen) return;
        FullOpen = open;
        openedFrame = Time.frameCount;
        fullRoot.gameObject.SetActive(open);
        miniRoot.gameObject.SetActive(!open && !MiniHidden);
        if (UIManager.Instance != null) UIManager.Instance.SetExternalPanel(open);
        if (open) { RefreshTexts(); FitFullMap(); namesDirty = true; }
    }

    // Frame every icon (and the player) on the north-up map.
    private void FitFullMap()
    {
        var anchor = Anchor();
        bool any = false; float minX = 0, maxX = 0, minZ = 0, maxZ = 0;
        System.Action<Vector3> add = p =>
        {
            if (!any) { minX = maxX = p.x; minZ = maxZ = p.z; any = true; return; }
            minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z);
        };
        if (anchor != null) add(anchor.position);
        foreach (var i in MinimapIcon.All) if (i != null && i.isActiveAndEnabled) add(i.transform.position);
        if (!any) return;
        Center = new Vector3((minX + maxX) * 0.5f, anchor != null ? anchor.position.y : 0f, (minZ + maxZ) * 0.5f);
        FullRange = Mathf.Clamp(Mathf.Max(maxX - minX, maxZ - minZ) * 0.5f + 25f, 60f, MaxFullRange);
    }

    private void LateUpdate()
    {
        if (mapCam == null || miniRoot == null) return;
        var anchor = Anchor();
        bool show = anchor != null && (FullOpen || UIManager.Instance == null || !UIManager.Instance.IsUIOpened);   // steps aside for panels, like the rest of the HUD
        if (!FullOpen && MiniHidden) show = false;   // hidden: no second camera to draw either
        if (miniRoot.gameObject.activeSelf != (show && !FullOpen)) miniRoot.gameObject.SetActive(show && !FullOpen);
        // Every skipped frame saves a whole extra HDRP camera render. The disabled camera keeps its last image in the
        // RenderTexture; icons, arrow and the picture itself still move every frame.
        if (!FullOpen && haveShot && anchor != null)
        {
            Vector3 moved = anchor.position - shotAt; moved.y = 0f;
            if (moved.sqrMagnitude > miniRange * miniRange * MiniMoveShare * MiniMoveShare) haveShot = false;
        }
        bool due = RenderDue(ref nextMapRender, Time.unscaledTime, FullOpen ? FullRenderInterval : MiniRenderInterval);
        mapCam.enabled = show && (due || (!FullOpen && !haveShot));
        if (mapCam.enabled) MapRenders++;
        if (!show) return;

        float yawAnchor = anchor.eulerAngles.y;
        if (FullOpen)
        {
            ViewYaw = 0f; haveShot = false;
            mapCam.orthographicSize = FullRange;
            mapCam.transform.position = new Vector3(Center.x, Center.y + 150f, Center.z);
            mapCam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            float k = fullSize * 0.5f / FullRange;
            PlaceIcons(fullPool, fullIcons, Center, 0f, k, fullSize * 0.5f, false);
            if (Time.frameCount != namesFrame && (namesDirty || Mathf.Abs(namesScale - k) > 1e-4f)) PlaceNames(k);
            PlaceObjective(fullObjective, Center, 0f, k, fullSize * 0.5f, false);
            PlaceRoute(fullRoute, fullIcons, Center, 0f, k, fullSize * 0.5f, false);
            fullArrow.anchoredPosition = ToMap(anchor.position, Center, 0f, k);
            fullArrow.localRotation = Quaternion.Euler(0, 0, -yawAnchor);
            fullArrow.SetAsLastSibling();
            return;
        }

        ViewYaw = ViewYawNow(anchor);
        Center = anchor.position;
        if (mapCam.enabled)
        {
            mapCam.orthographicSize = miniRange * MiniOversize;
            mapCam.transform.position = anchor.position + Vector3.up * 150f;
            mapCam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            shotAt = anchor.position; haveShot = true;
        }
        float km = miniSize * 0.5f / miniRange;
        miniMap.localRotation = Quaternion.Euler(0f, 0f, ViewYaw);   // image top = view direction
        miniMap.anchoredPosition = ToMap(shotAt, Center, ViewYaw, km);
        float radius = miniSize * 0.5f;
        PlaceIcons(miniPool, miniIcons, Center, ViewYaw, km, radius, true);
        PlaceObjective(miniObjective, Center, ViewYaw, km, radius, true);
        PlaceRoute(miniRoute, miniIcons, Center, ViewYaw, km, radius, true);
        miniArrow.localRotation = Quaternion.Euler(0, 0, -(yawAnchor - ViewYaw));
        miniArrow.SetAsLastSibling();
        // "N" on the rim, pointing to world north.
        Vector2 north = ToMap(Center + Vector3.forward * miniRange, Center, ViewYaw, km);
        float len = Mathf.Sqrt(north.x * north.x + north.y * north.y);
        if (len > 0.01f) northTag.anchoredPosition = new Vector2(north.x / len * (radius - 4f), north.y / len * (radius - 4f));
    }

    /// <summary>World position -> map pixels (relative to the map centre) for a map turned by viewYaw.</summary>
    public static Vector2 ToMap(Vector3 world, Vector3 center, float viewYaw, float pixelsPerMetre)
    {
        Vector3 off = world - center; off.y = 0f;
        Vector3 local = Quaternion.Euler(0f, -viewYaw, 0f) * off;
        return new Vector2(local.x * pixelsPerMetre, local.z * pixelsPerMetre);
    }

    private struct IconUi { public Image image; public TextMeshProUGUI letter; }
    private readonly Dictionary<RectTransform, IconUi> iconUi = new Dictionary<RectTransform, IconUi>();   // no component look-ups per icon and frame

    private void PlaceIcons(List<RectTransform> pool, RectTransform parent, Vector3 center, float yaw, float k, float half, bool round)
    {
        int used = 0, colours = GameSettings.ColorBlindMode, now = Time.frameCount; float away = miniRange * 1.7f;
        foreach (var icon in MinimapIcon.All)
        {
            if (round && icon != null && now - icon.seenFrame < 12 && now >= icon.seenFrame)
            {   // well outside the circle a moment ago: nothing drives 30 m in a fifth of a second
                float ax = icon.seenAt.x - center.x, az = icon.seenAt.z - center.z; if (ax * ax + az * az > away * away) continue;
            }
            if (icon == null || !icon.isActiveAndEnabled) continue;
            if (round && !icon.showOnMinimap) continue;
            Vector3 there = icon.transform.position; if (round) { icon.seenAt = there; icon.seenFrame = now; }
            Vector2 p = ToMap(there, center, yaw, k);
            float edge = half - icon.size * 0.35f;
            bool inside = round ? p.x * p.x + p.y * p.y <= edge * edge : Mathf.Abs(p.x) <= edge && Mathf.Abs(p.y) <= edge;
            if (!inside) continue;
            if (!round && icon.kind != MinimapIconKind.Custom)
            {   // zoomed out, the farm's own pictures would lie on each other: the first one stays, the rest come back when you zoom in
                bool crowded = false;
                for (int i = 0; i < used && !crowded; i++) { var q = pool[i].anchoredPosition; crowded = Mathf.Abs(q.x - p.x) < 15f && Mathf.Abs(q.y - p.y) < 15f; }
                if (crowded) continue;
            }
            var rt = Pooled(pool, parent, used++);
            if (!rt.gameObject.activeSelf) rt.gameObject.SetActive(true);
            rt.anchoredPosition = p;
            float s = round ? icon.size : icon.size * 1.3f;
            rt.sizeDelta = new Vector2(s, s);
            IconUi ui;
            if (!iconUi.TryGetValue(rt, out ui)) iconUi[rt] = ui = new IconUi { image = rt.GetComponent<Image>(), letter = rt.GetComponentInChildren<TextMeshProUGUI>() };
            if (ui.image != null) ui.image.sprite = string.IsNullOrEmpty(icon.picture) ? null : UiKit.Icon(icon.picture);
            if (ui.image != null) ui.image.color = GameSettings.Palette(icon.color, colours);   // Settings > Accessibility > Colour-blind mode
            if (ui.letter != null && ui.letter.text != icon.letter) ui.letter.text = icon.letter;
        }
        for (int i = used; i < pool.Count; i++) if (pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(false);
    }

    // ---- names of the places on the full map (written once when it opens or zooms, not every frame)
    private readonly List<TextMeshProUGUI> names = new List<TextMeshProUGUI>();
    private bool namesDirty;
    private float namesScale;
    private int namesFrame = -1;
    /// <summary>Place names on the full map now (tests).</summary>
    public int VisibleNames { get { int n = 0; foreach (var t in names) if (t.gameObject.activeSelf) n++; return n; } }

    private const float NameRoom = 210f;   // a two-word name in either language

    private void PlaceNames(float k)
    {
        namesDirty = false; namesScale = k; namesFrame = Time.frameCount;
        int used = 0;
        float half = fullSize * 0.5f;
        var map = WorldMap.Instance;
        if (map != null)
            foreach (var p in map.Entries)
            {
                Vector2 at = ToMap(p.pos, Center, 0f, k) + new Vector2(0f, -20f);
                if (Mathf.Abs(at.x) > half - 60f || Mathf.Abs(at.y) > half - 14f) continue;
                float reach = Loc.Display(Loc.Pick(p.nameEn, p.nameAr)).Length * 4f + 12f;
                if (OnIcon(at, reach)) { at.y += 40f; if (OnIcon(at, reach)) continue; }   // above its dot when a lettered dot stands under it
                bool crowded = false;   // two names on each other are no names: the first one stays
                for (int i = 0; i < used && !crowded; i++)
                {
                    var q = names[i].rectTransform.anchoredPosition;
                    crowded = Mathf.Abs(q.x - at.x) < NameRoom && Mathf.Abs(q.y - at.y) < 26f;
                }
                if (crowded) continue;
                if (used >= names.Count)
                {
                    var n = MenuKit.Text(fullIcons, UiTheme.Caption, UiTheme.Text, "Name");
                    n.rectTransform.anchorMin = n.rectTransform.anchorMax = n.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    n.rectTransform.sizeDelta = new Vector2(240f, 24f);
                    n.alignment = TextAlignmentOptions.Center;
                    n.textWrappingMode = TextWrappingModes.NoWrap;
                    names.Add(n);
                }
                var t = names[used++];
                Loc.ApplyFont(t);
                t.text = Loc.Display(Loc.Pick(p.nameEn, p.nameAr));
                t.rectTransform.anchoredPosition = at;
                t.gameObject.SetActive(true);
            }
        for (int i = used; i < names.Count; i++) names[i].gameObject.SetActive(false);
    }

    /// <summary>Is a dot of the big map (not a name) under a line of text at this place?</summary>
    private bool OnIcon(Vector2 at, float reach)
    {
        for (int i = 0; i < fullIcons.childCount; i++)
        {
            var c = fullIcons.GetChild(i) as RectTransform; if (c == null || !c.gameObject.activeSelf || c.childCount == 0) continue;   // only lettered dots
            Vector2 q = c.anchoredPosition; if (Mathf.Abs(q.x - at.x) < reach && Mathf.Abs(q.y - at.y) < 19f) return true;
        }
        return false;
    }

    /// <summary>GPS route (GpsRoute) as dots every ~9 px along the polyline, clipped to the map.</summary>
    private void PlaceRoute(List<RectTransform> pool, RectTransform parent, Vector3 center, float yaw, float k, float half, bool round)
    {
        int used = 0;
        var gps = GpsRoute.Instance;
        if (gps != null && gps.HasRoute && k > 0f)
        {
            var pts = gps.Points;
            float stepM = 9f / k, carry = 0f;
            float edge = half - 3f;
            for (int i = 1; i < pts.Count && used < 400; i++)
            {
                Vector3 a = pts[i - 1], b = pts[i];
                Vector3 d = b - a; d.y = 0f;
                float len = d.magnitude;
                for (float t = carry; t < len && used < 400; t += stepM)
                {
                    Vector2 p = ToMap(a + d * (t / Mathf.Max(1e-4f, len)), center, yaw, k);
                    bool inside = round ? p.x * p.x + p.y * p.y <= edge * edge : Mathf.Abs(p.x) <= edge && Mathf.Abs(p.y) <= edge;
                    if (!inside) continue;
                    while (pool.Count <= used) pool.Add(MakeIcon(parent, RouteColor, 5f, false));
                    var rt = pool[used++];
                    if (!rt.gameObject.activeSelf) rt.gameObject.SetActive(true);
                    rt.anchoredPosition = p;
                }
                carry = Mathf.Repeat(carry - len, stepM);
            }
        }
        for (int i = used; i < pool.Count; i++) if (pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(false);
    }

    /// <summary>Route dots drawn on the minimap right now (for tests).</summary>
    public int VisibleRouteDots { get { int n = 0; foreach (var p in miniRoute) if (p.gameObject.activeSelf) n++; return n; } }
    public int VisibleFullRouteDots { get { int n = 0; foreach (var p in fullRoute) if (p.gameObject.activeSelf) n++; return n; } }

    /// <summary>Icons drawn on the minimap right now (for tests).</summary>
    public int VisibleMiniIcons { get { int n = 0; foreach (var p in miniPool) if (p.gameObject.activeSelf) n++; return n; } }
    public RectTransform MiniObjective => miniObjective;

    // The objective stays on the rim of the minimap when it is out of range.
    private static void PlaceObjective(RectTransform rt, Vector3 center, float yaw, float k, float half, bool round)
    {
        var target = ObjectiveMarker.CurrentTarget;
        bool show = target != null && target.gameObject.activeInHierarchy;
        if (rt.gameObject.activeSelf != show) rt.gameObject.SetActive(show);
        if (!show) return;
        Vector2 p = ToMap(target.position, center, yaw, k);
        float edge = half - 8f;
        if (round)
        {
            float len = Mathf.Sqrt(p.x * p.x + p.y * p.y);
            if (len > edge) p = new Vector2(p.x / len * edge, p.y / len * edge);
        }
        else p = new Vector2(Mathf.Clamp(p.x, -edge, edge), Mathf.Clamp(p.y, -edge, edge));
        rt.anchoredPosition = p;
        rt.SetAsLastSibling();
    }
}
