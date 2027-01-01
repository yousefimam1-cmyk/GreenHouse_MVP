using System.Collections.Generic;
using StarterAssets;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using ScreenTouch = UnityEngine.InputSystem.EnhancedTouch.Touch;

/// <summary>
/// The touch layer for phones and tablets: floating stick, drag to look, one big button that says what it will do, small
/// buttons for whatever else is possible right now, a tool / vehicle ring, pedals and steering, a pad for pages, pinch on
/// the map. It reads the game's own prompts and presses the same keys (TouchPrompt, TouchKeys), so new features get
/// buttons by writing a prompt. A controller or a mouse hides it, a touch brings it back. PC builds never build it.
/// </summary>
[MazraaSystem(95)]
[DefaultExecutionOrder(-60)]
public class TouchControls : MonoBehaviour
{
    /// <summary>Show it on a PC too (tests, editor; the mouse then works as a finger).</summary>
    public static bool ForceShow;
    public static TouchControls Instance { get; private set; }
    public bool Active => TouchInput.Active;

    public TouchLayout Layout { get; private set; }
    public readonly TouchCore Core = new TouchCore();
    public readonly List<TouchAction> Actions = new List<TouchAction>();   // [0] = the big button
    public TouchMode Mode => Layout != null ? Layout.Mode : TouchMode.None;
    /// <summary>Tests feed fingers here instead of the screen.</summary>
    public List<Finger> TestFingers;

    private class View { public RectTransform rt; public Image bg, icon; public TextMeshProUGUI label; public Image ring; public string text, iconName; }
    private readonly Dictionary<TouchButton, View> views = new Dictionary<TouchButton, View>();
    private Canvas canvas;
    private RectTransform root, stickRing, stickKnob, sliderBar, sliderKnob;
    private Sprite circle, pill;
    private readonly List<Finger> fingers = new List<Finger>();
    private readonly TouchSteer steer = new TouchSteer();
    private readonly PanelReader reader = new PanelReader();
    private RectTransform page;
    private Vector2 pagePos;
    private StarterAssetsInputs inputs;
    private float findTimer, actionTimer, canvasTimer;
    private bool ring, runLatch, ownsMove, feeding, detail, tiltOn;
    private int ringPage;
    private Key contextKey = Key.None;
    private readonly Key[] chipKeys = new Key[4];
    private TouchScreenInfo info;
    private float dragSteps;
    private int legendSeen = -1;
    private readonly List<Canvas> canvases = new List<Canvas>();

    private void Awake() => Instance = this;
    private void OnDestroy() { TouchInput.Clear(); if (Instance == this) Instance = null; }

    private void Start()
    {
        // "-mazraa-touch" on the command line shows the phone layer on a PC (pictures, robot runs)
        if (!ForceShow && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-mazraa-touch") >= 0) ForceShow = true;
        bool on = Application.isMobilePlatform || ForceShow;
        TouchInput.Begin(on);
        if (!on) { enabled = false; return; }
        EnhancedTouchSupport.Enable();
        if (!Application.isMobilePlatform) TouchSimulation.Enable();
        TouchKeys.EnsureDevice();
        Core.OnButton = OnButton;
        Core.OnTap = OnTap;
        Core.HasHold = HasHold;
        Build();
        SettingsApplier.ApplyNow();   // text size for this screen
    }

    private void OnDisable() => LetGo();
    private void OnApplicationFocus(bool focus) { if (!focus) LetGo(); }   // notification shade: no button stays pressed

    /// <summary>Release every finger, key and pedal.</summary>
    public void LetGo()
    {
        Core.Forget();
        TouchKeys.ReleaseAll();
        steer.Reset();
        TouchInput.Clear();
        runLatch = false;
        StopWalking();
    }

    // ================================================================== frame

    private void Update()
    {
        if (!TouchInput.Available) return;
        ReadFingers();
        if (fingers.Count > 0) MobileLifecycle.Touched();
        TouchTyping.Tick();
        BackButton();
        if (!TouchInput.Active)
        {
            if (canvas.enabled) { canvas.enabled = false; LetGo(); TouchUi.RestoreHud(); ClosePage(); }
            TouchKeys.Tick(Time.frameCount);
            return;
        }
        FindPlayer();
        CollectActions();
        Relayout();
        Core.Process(fingers, Time.unscaledTime);
        TouchInput.SwallowClick = Core.Swiped;
        Drive();
        Walk();
        Pages();
        TouchKeys.Tick(Time.frameCount);
        Draw();
    }

    private void LateUpdate()
    {
        if (!TouchInput.Available) return;
        canvasTimer -= Time.unscaledDeltaTime;
        if (canvasTimer <= 0f)
        {
            canvasTimer = 1f;
            canvases.Clear();
            canvases.AddRange(FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            foreach (var c in canvases) if (c != null && c != canvas && c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay) TouchUi.FitSafe(c, info);
        }
        if (!TouchInput.Active || Layout == null) return;
        if (!canvas.enabled) canvas.enabled = true;   // the menus switch every other canvas off
        if (Layout.Mode == TouchMode.Walk || Layout.Mode == TouchMode.Drive || Layout.Mode == TouchMode.Ring) TouchUi.PlaceHud(Layout, detail);
        else if (Layout.Mode == TouchMode.Panel) MovePage();
    }

    private void ReadFingers()
    {
        fingers.Clear();
        if (TestFingers != null) { fingers.AddRange(TestFingers); TestFingers.Clear(); return; }
        var touches = ScreenTouch.activeTouches;
        for (int i = 0; i < touches.Count; i++)
        {
            var t = touches[i];
            FingerPhase p;
            switch (t.phase)
            {
                case UnityEngine.InputSystem.TouchPhase.Began: p = FingerPhase.Down; break;
                case UnityEngine.InputSystem.TouchPhase.Ended: case UnityEngine.InputSystem.TouchPhase.Canceled: p = FingerPhase.Up; break;
                default: p = FingerPhase.Move; break;
            }
            fingers.Add(new Finger(t.touchId, t.screenPosition, p));
        }
    }

    /// <summary>A finger is on the glass (GameInput: touch leads again).</summary>
    public bool Touching => fingers.Count > 0;

    private void FindPlayer()
    {
        if (inputs != null) return;
        findTimer -= Time.unscaledDeltaTime;
        if (findTimer > 0f) return;
        findTimer = 1f;
        inputs = FindAnyObjectByType<StarterAssetsInputs>();
    }

    // ================================================================== mode and layout

    private static bool PanelOpen => UIManager.Instance != null && UIManager.Instance.IsUIOpened;
    private static bool Photo => PhotoMode.Instance != null && PhotoMode.Instance.Active;

    private TouchMode Want()
    {
        if (TouchTyping.Open) return TouchMode.None;
        if (GameMenu.IsOpen) return GameMenu.Instance.TitlePage ? TouchMode.Cinematic : TouchMode.Menu;
        if (CutsceneDirector.Instance != null && CutsceneDirector.Instance.IsPlaying) return TouchMode.Cinematic;
        if (Photo) return TouchMode.Walk;
        if (Minimap.Instance != null && Minimap.Instance.FullOpen) return TouchMode.Map;
        if (PanelOpen || IrrigationPlanner.IsOpen) return TouchMode.Panel;
        if (ring) return TouchMode.Ring;
        return Vehicle.Current != null ? TouchMode.Drive : TouchMode.Walk;
    }

    private void Relayout()
    {
        var mode = Want();
        if (mode != TouchMode.Ring && mode != TouchMode.Walk && mode != TouchMode.Drive) ring = false;
        var prefs = new TouchPrefs
        {
            leftHanded = GameSettings.LeftHanded, rtl = Loc.IsArabic, size = GameSettings.TouchSize, steer = GameSettings.TouchSteering,
            chips = mode == TouchMode.Walk ? Mathf.Max(0, Actions.Count - 1) : mode == TouchMode.Drive || mode == TouchMode.Panel ? Actions.Count : 0,
            ring = ring ? RingCount : 0, page = ringPage, noView = mode == TouchMode.Drive && !HasDriveCamera, chat = NetSession.IsOnline,
        };
        prefs.framed = mode == TouchMode.Panel ? FarmTabs || (ShopUI.Instance != null && ShopUI.Instance.IsOpen) : mode == TouchMode.Menu && GameMenu.Instance.CurrentMode == GameMenu.Mode.Pause;
        prefs.chips = prefs.framed ? 0 : Mathf.Min(4, prefs.chips);
        var now = TouchUi.Info;
        if (Layout != null && Layout.Mode == mode && now.Same(info) && Same(prefs, Layout.Prefs)) return;
        bool turned = !now.Same(info);
        info = now;
        bool newMode = Layout == null || Layout.Mode != mode || turned;
        // a stick or pedal under the thumb survives a new small button; a new screen lets go of everything
        if (newMode) { Core.Release(); TouchKeys.ReleaseAll(); steer.Reset(); StopWalking(); if (Layout != null && Layout.Mode == TouchMode.Panel) ClosePage(); if (mode != TouchMode.Panel) TouchPrompt.ClearLegend(); }
        Layout = new TouchLayout(info, mode, prefs);
        Core.Layout = Layout;
        if (turned) { SettingsApplier.ApplyNow(); canvasTimer = 0f; }
        Show();
    }

    private static bool Same(TouchPrefs a, TouchPrefs b)
        => a.leftHanded == b.leftHanded && a.rtl == b.rtl && a.size == b.size && a.steer == b.steer && a.chips == b.chips && a.ring == b.ring && a.page == b.page && a.noView == b.noView && a.chat == b.chat && a.framed == b.framed;

    // ================================================================== what can be done now

    private void CollectActions()
    {
        actionTimer -= Time.unscaledDeltaTime;
        if (actionTimer > 0f && legendSeen == TouchPrompt.LegendVersion) return;
        actionTimer = 0.1f;   // like the prompts themselves
        legendSeen = TouchPrompt.LegendVersion;
        bool rtl = Loc.IsArabic;
        merged.Clear(); detail = false;
        if (Photo) Merge(Loc.T("[F12] Take photo") + "\n" + Loc.T("[F] Filter") + "\n" + Loc.T("[Esc] Close"), rtl);
        else if (PanelOpen || IrrigationPlanner.IsOpen)
        {
            foreach (var a in TouchPrompt.Legend) merged.Add(a);
            if (IrrigationPlanner.IsOpen && merged.Count == 0) Merge(Loc.T("[Backspace] Remove"), rtl);
        }
        else
        {
            Merge(TouchPrompt.FromSources(), rtl);
            if (Vehicle.Current != null)
            {
                Merge(VehiclePrompt(), rtl); Merge(StuckRescue.Prompt, rtl);
                if (CardShown()) Merge(Loc.T("[Enter] Continue"), rtl);
            }
            else
            {
                bool own = !string.IsNullOrEmpty(TouchPrompt.FromSources());   // building: only its own buttons
                string p = own ? null : InteractionController.CurrentPrompt;
                Merge(p, rtl);
                if (!own) { Merge(AnimalRide.Prompt, rtl); Merge(BorrowedCar.Prompt, rtl); Merge(StuckRescue.Prompt, rtl); }
                detail = p != null ? p.IndexOf('\n') > 0 : !own && AnimalRide.Prompt == null && StuckRescue.Prompt == null && TreeNames.Line != null;   // the tree you look at has no button: its name needs the panel
                if (!own) Merge(HudLines.Top(), rtl);
                if (CardShown()) Merge(Loc.T("[Enter] Continue"), rtl);   // a card waits: never in front of what the hands are doing
                if (!own) Lead();
            }
        }
        bool same = merged.Count == Actions.Count;
        for (int i = 0; same && i < merged.Count; i++) same = merged[i].token == Actions[i].token && merged[i].label == Actions[i].label;
        if (same) return;
        Actions.Clear(); Actions.AddRange(merged);
        Show();
    }
    private readonly List<TouchAction> merged = new List<TouchAction>(), parsed = new List<TouchAction>();

    private void Merge(string prompt, bool rtl)
    {
        TouchPrompt.Parse(prompt, rtl, parsed);
        foreach (var a in parsed)
        {
            bool dup = false;
            for (int i = 0; i < merged.Count; i++) if (merged[i].token == a.token) dup = true;
            if (!dup) merged.Add(a);
        }
    }

    // The big button is always E when E does something; otherwise the first action, otherwise the tool in the hand.
    private void Lead()
    {
        for (int i = 1; i < merged.Count; i++)
            if (merged[i].token == "E") { var e = merged[i]; merged.RemoveAt(i); merged.Insert(0, e); break; }
        var life = PlayerLife.Instance;
        bool tool = life != null && life.Tool != HandTool.Hands;
        if (merged.Count == 0 && tool) merged.Add(new TouchAction { token = "Z", label = Loc.T(HandTools.Key(life.Tool)) });
        // nothing to use: a waiting E keeps the button's place, greyed out, so the small ones do not jump
        else if (merged.Count == 0 || merged[0].token != "E" && merged[0].token != "Enter") merged.Insert(0, new TouchAction { token = "", label = "" });
    }

    private static bool CardShown()
        => (CampaignManager.Instance != null && CampaignManager.Instance.CardOpen) || (DaySummary.Instance != null && DaySummary.Instance.IsOpen)
        || (TutorialOverlay.Instance != null && TutorialOverlay.Instance.Running) || (ControlsTutorial.Instance != null && ControlsTutorial.Instance.Showing);

    private string VehiclePrompt()
    {
        TouchPrompt.KeepKeys = true;
        try
        {
            string s = ContextHelp.Prompt() ?? "";
            var v = Vehicle.Current;
            if (FuelGuide.Active && !s.Contains("[Backspace]")) s += "\n" + Loc.T("[Backspace] Hide fuel guide");
            if (v is Tractor t && t.ActiveImplement != Implement.None)
                s += "\n" + Loc.T(t.ImplementLowered ? "[V] Raise" : "[V] Lower") + "\n" + Loc.T("[Q] Detach");
            if (v != null && v.Drive.Mode == GearboxMode.Manual) s += "\n" + Loc.T("[Shift] Gear up") + "\n" + Loc.T("[Ctrl] Gear down");
            return s;
        }
        finally { TouchPrompt.KeepKeys = false; }
    }

    // ================================================================== buttons

    private static Key KeyOf(TouchButton b)
    {
        switch (b)
        {
            case TouchButton.Map: return TouchKeys.Of(GameAction.Map);
            case TouchButton.View: return Vehicle.Current != null ? (HasDriveCamera ? TouchKeys.Of(DriveCamera) : Key.None) : TouchKeys.Of(GameAction.View);
            case TouchButton.HandBrake: return TouchKeys.Of(GameAction.Brake);
            case TouchButton.Exit: case TouchButton.Travel: return TouchKeys.Of(GameAction.Interact);
            case TouchButton.Close: return Key.Escape;
            case TouchButton.Up: return Key.UpArrow;
            case TouchButton.Down: return Key.DownArrow;
            case TouchButton.Left: return Key.LeftArrow;
            case TouchButton.Right: return Key.RightArrow;
            case TouchButton.Ok: return Key.Enter;
            case TouchButton.PagePrev: return FarmTabs ? Key.Q : Key.PageUp;
            case TouchButton.PageNext: return FarmTabs ? Key.E : Key.PageDown;
        }
        return Key.None;
    }
    private static bool FarmTabs => FarmInfoScreen.Instance != null && FarmInfoScreen.Instance.Open != FarmInfoScreen.Page.None;

    private bool HasHold(TouchButton b)
    {
        if (b == TouchButton.Tool) return true;
        // a second action next to E also answers to a long press on the big button
        return b == TouchButton.Context && Actions.Count > 1 && Actions[0].token == "E";
    }

    private string TokenOf(TouchButton b)
    {
        if (b == TouchButton.Context) return Actions.Count > 0 ? Actions[0].token : "";
        int i = b - TouchButton.Chip0 + (Mode == TouchMode.Walk ? 1 : 0);
        return i >= 0 && i < Actions.Count ? Actions[i].token : "";
    }

    private void OnButton(TouchButton b, TouchCore.Event e)
    {
        if (e == TouchCore.Event.Down && b != TouchButton.Gas && b != TouchButton.Reverse) TouchHaptics.Play(b == TouchButton.Context ? 14 : 8, 0.35f);
        if (e == TouchCore.Event.Hold) TouchHaptics.Play(25, 0.6f);
        if (b == TouchButton.Context)
        {
            bool two = HasHold(b);
            if (e == TouchCore.Event.Down && !two) { contextKey = TouchKeys.OfToken(TokenOf(b)); TouchKeys.Down(contextKey); }   // held down = key held down
            else if (e == TouchCore.Event.Tap && two) TouchKeys.Tap(TouchKeys.OfToken(TokenOf(b)));
            else if (e == TouchCore.Event.Hold && Actions.Count > 1) TouchKeys.Tap(TouchKeys.OfToken(Actions[1].token));
            else if (e == TouchCore.Event.Up && contextKey != Key.None) { TouchKeys.Up(contextKey); contextKey = Key.None; }
            return;
        }
        if (b >= TouchButton.Chip0 && b <= TouchButton.Chip3)
        {
            int i = b - TouchButton.Chip0;   // the key found on the way down is the one let go, even if the prompt changed
            if (e == TouchCore.Event.Down) { chipKeys[i] = TouchKeys.OfToken(TokenOf(b)); TouchKeys.Down(chipKeys[i]); }
            else if (e == TouchCore.Event.Up) { TouchKeys.Up(chipKeys[i]); chipKeys[i] = Key.None; }
            return;
        }
        if (b >= TouchButton.Ring0 && b <= TouchButton.Ring7) { if (e == TouchCore.Event.Tap) RingPick(b - TouchButton.Ring0); return; }
        switch (b)
        {
            case TouchButton.Jump: if (inputs != null) inputs.JumpInput(e == TouchCore.Event.Down); return;
            case TouchButton.Run: if (e == TouchCore.Event.Down) runLatch = !runLatch; return;
            case TouchButton.Tool:
                var life = PlayerLife.Instance;
                if (e == TouchCore.Event.Hold || (e == TouchCore.Event.Tap && (BuildMode.IsOpen || life == null || life.Tool == HandTool.Hands && life.Carried == null && !(Party.Instance != null && Party.Instance.HandsFull)))) OpenRing();
                else if (e == TouchCore.Event.Tap) TouchKeys.Tap(TouchKeys.Of(GameAction.UseTool));
                return;
            case TouchButton.Wheel: if (e == TouchCore.Event.Tap) OpenRing(); return;
            case TouchButton.Pause: if (e == TouchCore.Event.Tap && GameMenu.Instance != null) GameMenu.Instance.Open(GameMenu.Mode.Pause); return;
            case TouchButton.Chat:
                if (e == TouchCore.Event.Tap) TouchTyping.Ask("", Loc.T("Chat"), 80, TouchScreenKeyboardType.Default, s => { if (s.Trim().Length > 0 && MultiplayerManager.Instance != null) MultiplayerManager.Instance.SendChat(s); });
                return;
            case TouchButton.Town: if (e == TouchCore.Event.Tap && WorldMap.Instance != null) WorldMap.Instance.GoToTown(); return;
            case TouchButton.ZoomIn: if (e == TouchCore.Event.Down) MapZoom(1.25f); return;
            case TouchButton.ZoomOut: if (e == TouchCore.Event.Down) MapZoom(0.8f); return;
        }
        var k = KeyOf(b);
        if (k == Key.None) return;
        if (b == TouchButton.Map || b == TouchButton.Close || b == TouchButton.Exit || b == TouchButton.View) { if (e == TouchCore.Event.Tap) TouchKeys.Tap(k); }   // can slide off to cancel
        else if (e == TouchCore.Event.Down) { TouchKeys.Down(k); repeatAt = Time.unscaledTime + 0.4f; }
        else if (e == TouchCore.Event.Up) TouchKeys.Up(k);
    }

    private float repeatAt;
    private static readonly TouchButton[] Arrows = { TouchButton.Up, TouchButton.Down, TouchButton.Left, TouchButton.Right };

    private void OnTap(Vector2 p)
    {
        if (Mode == TouchMode.Cinematic) { if (GameMenu.IsOpen) TouchInput.TapFrame = Time.frameCount; else TouchKeys.Tap(Key.Enter); }
        else if (Mode == TouchMode.Ring) ring = false;
        else if (Mode == TouchMode.Map) MapTap(p);
        else if ((Mode == TouchMode.Walk || Mode == TouchMode.Drive) && GameHUD.Instance != null) GameHUD.Instance.TapGoal(p);
    }

    // Android's back button arrives as Escape. In the game it opens the menu; open screens handle it themselves.
    private void BackButton()
    {
        var kb = Keyboard.current;
        if (kb == null || kb == TouchKeys.Device || kb.escapeKey == null || !kb.escapeKey.wasPressedThisFrame || !Application.isMobilePlatform && !ForceShow) return;
        if (ring) { ring = false; return; }
        if (GameMenu.IsOpen || PanelOpen || IrrigationPlanner.IsOpen || Photo || NetSession.Typing || (CutsceneDirector.Instance != null && CutsceneDirector.Instance.IsPlaying)) return;
        if (UIManager.PanelClosedFrame == Time.frameCount) return;
        if (GameMenu.Instance != null) GameMenu.Instance.Open(GameMenu.Mode.Pause);
    }

    // ================================================================== ring (tools, vehicle switches, more)

    private struct RingItem { public string label, icon; public HandTool tool; public bool isTool; public GameAction action; public bool isAction; public Key key; public bool more; public System.Action act; }
    private static RingItem T(HandTool t, string icon) => new RingItem { label = HandTools.Key(t), icon = icon, tool = t, isTool = true };
    private static RingItem A(string label, GameAction a, string icon) => new RingItem { label = label, icon = icon, action = a, isAction = true };
    private static RingItem R(string label, Key k, string icon) => new RingItem { label = label, icon = icon, key = k };

    // Features that live on other branches show up here by themselves once their class or action is in the game.
    private static RingItem N(string label, string action, string icon) { GameAction a; return System.Enum.TryParse(action, out a) ? A(label, a, icon) : default(RingItem); }
    private static RingItem If(string type, RingItem item) => typeof(TouchControls).Assembly.GetType(type) != null ? item : default(RingItem);
    private static readonly RingItem More = new RingItem { label = "More", icon = "plus", more = true };
    private static RingItem[] Ring(params RingItem[] items) => System.Array.FindAll(items, x => x.label != null);

    private static readonly RingItem[][] FootRings =
    {
        Ring(T(HandTool.Hands, "cross"), T(HandTool.Hoe, "implement_cultivator"), T(HandTool.WateringCan, "water"), T(HandTool.Shovel, "implement_plow"), T(HandTool.Brush, "animal_horse"),
            A("Pick up / put down", GameAction.Carry, "warehouse"), A("Crouch / rest", GameAction.Crouch, "arrow_down"), More),
        Ring(If("BuildMode", R("Build", Key.B, "poi_home")), If("Crafting", A("Craft", GameAction.VehicleAction, "poi_workshop")), A("Inventory", GameAction.Inventory, "warehouse"), R("Prices", Key.M, "coins"),
            R("Utilities", Key.U, "electricity"), R("Decorate", Key.X, "home_menu"), R("Co-op Farm", Key.F8, "gamepad"), More),
        Ring(R("Collection book", Key.J, "journal"), R("Learn", Key.K, "help"), R("Look", Key.C, "friends"), R("Emotes", Key.Digit5, "friends")),
    };
    private static readonly RingItem[][] DriveRings =
    {
        Ring(A("Engine", GameAction.EngineToggle, "electricity"), A("Cruise", GameAction.Cruise, "clock"), A("Faster", GameAction.CruiseFaster, "plus"), A("Slower", GameAction.CruiseSlower, "minus"),
            A("4WD", GameAction.Traction, "settings"), A("Reset / tow", GameAction.VehicleAction, "poi_workshop"), A("Next vehicle", GameAction.SwitchVehicle, "vehicle_truck"), More),
        Ring(A("GPS line", GameAction.LaneAssist, "compass"), N("Horn", "Horn", "audio"), N("Lights", "VehicleLights", "weather_sun"), N("Radio", "Radio", "audio"), N("Trailer", "HitchTrailer", "implement_trailer"), N("Field driver", "HireDriver", "friends")),
    };
    private static RingItem B(string label, string icon, System.Action<BuildMode> act) => new RingItem { label = label, icon = icon, act = () => { if (BuildMode.Instance != null) act(BuildMode.Instance); } };
    private static RingItem Tool(int i, string icon) => B(BuildMode.ToolNames[i], icon, m => m.SetTool((BuildMode.Tool)i));
    private static readonly RingItem[][] BuildRings =
    {
        Ring(B("Group", "sort", m => m.NextGroup(1)), B("Back", "arrow_left", m => m.NextPart(-1)), B("Material", "implement_plow", m => m.NextMaterial()), B("Style", "star", m => m.NextStyle()),
            B("Higher", "arrow_up", m => m.Raise(1)), B("Lower", "arrow_down", m => m.Raise(-1)), B("Pick", "search", m => m.Pick()), More),
        Ring(Tool(0, "poi_home"), Tool(1, "arrow_right"), Tool(2, "plus"), Tool(3, "poi_workshop"), Tool(4, "trash"), Tool(5, "save"), Tool(6, "journal"), B("Snapping", "pin", m => m.ToggleSnap())),
    };
    private RingItem[] RingItems { get { var r = BuildMode.IsOpen ? BuildRings : Vehicle.Current != null ? DriveRings : FootRings; return r[Mathf.Clamp(ringPage, 0, r.Length - 1)]; } }
    private int RingCount => RingItems.Length;
    /// <summary>English names on the rings (Arabic check in tests).</summary>
    public static IEnumerable<string> RingLabels()
    {
        foreach (var set in new[] { FootRings, DriveRings, BuildRings }) foreach (var page in set) foreach (var r in page) yield return r.label;
        foreach (var s in new[] { "Build", "Craft", "Horn", "Lights", "Radio", "Trailer", "Field driver" }) yield return s;
    }

    // Camera button while driving: the vehicle camera action, once the driving branch has it.
    private static readonly bool HasDriveCamera = System.Enum.TryParse("VehicleCamera", out DriveCamera);
    private static GameAction DriveCamera;

    private void OpenRing() { ring = true; ringPage = 0; }

    private void RingPick(int i)
    {
        if (i < 0 || i >= RingCount) return;
        var r = RingItems[i];
        if (r.more) { ringPage++; return; }   // Relayout draws the next page
        ring = false;
        if (r.act != null) r.act();
        else if (r.isTool) { if (PlayerLife.Instance != null) PlayerLife.Instance.SetTool(r.tool); }
        else pendingKey = r.isAction ? TouchKeys.Of(r.action) : r.key;   // pressed once the ring is gone
    }
    private Key pendingKey = Key.None;

    // ================================================================== walking, driving

    private void Walk()
    {
        bool on = Mode == TouchMode.Walk && inputs != null;
        if (!on) { StopWalking(); return; }
        if (pendingKey != Key.None) { TouchKeys.Tap(pendingKey); pendingKey = Key.None; }
        var m = Core.Stick.Value;
        TouchInput.Move = m;
        if (!Core.Stick.Held) { if (runLatch && ownsMove) runLatch = false; }   // standing still ends the run
        TouchInput.Sprint = (runLatch || Core.Stick.Run) && m.y > 0.1f;
        if (Core.Stick.Held || ownsMove)
        {
            inputs.analogMovement = true;
            inputs.MoveInput(m);
            inputs.SprintInput(TouchInput.Sprint);
            ownsMove = Core.Stick.Held;
        }
        var look = TouchInput.LookDegrees(Core.LookPixels, info.Density, GameSettings.TouchLook, GameSettings.InvertY);
        if (Photo) { if (look.x != 0f || look.y != 0f) PhotoMode.Instance.Fly(Vector2.zero, new Vector2(look.x, -look.y), 0f, 0f); }
        else { inputs.LookInput(look); feeding = true; }
    }

    private void StopWalking()
    {
        TouchInput.Move = Vector2.zero; TouchInput.Sprint = false;
        if (inputs == null || (!ownsMove && !feeding)) return;
        ownsMove = feeding = false;
        inputs.MoveInput(Vector2.zero); inputs.LookInput(Vector2.zero); inputs.SprintInput(false); inputs.JumpInput(false);
        inputs.analogMovement = false;
    }

    private void Drive()
    {
        bool on = Mode == TouchMode.Drive || (Mode == TouchMode.Ring && Vehicle.Current != null);
        Tilt(on && GameSettings.TouchSteering == 2);
        if (!on) { if (TouchInput.Throttle != 0f || TouchInput.Steer != 0f) { TouchInput.Throttle = TouchInput.Steer = 0f; steer.Reset(); } return; }
        if (pendingKey != Key.None && Mode == TouchMode.Drive) { TouchKeys.Tap(pendingKey); pendingKey = Key.None; }
        TouchInput.Throttle = Core.Gas - Core.Reverse;
        float target = Core.Steering ? Core.SteerTarget : 0f;
        bool direct = GameSettings.TouchSteering != 1;
        if (GameSettings.TouchSteering == 2) target = TouchSteer.Tilt(Gravity());
        TouchInput.Steer = steer.Step(target, Time.unscaledDeltaTime, direct);
    }

    private void Tilt(bool on)
    {
        if (on == tiltOn) return;
        tiltOn = on;
        var a = Accelerometer.current;
        if (a == null) return;
        if (on) InputSystem.EnableDevice(a); else InputSystem.DisableDevice(a);   // off when not needed: battery
    }
    private static float Gravity() { var a = Accelerometer.current; return a != null ? a.acceleration.ReadValue().x : 0f; }

    // ================================================================== pages, lists, map

    private void Pages()
    {
        if (Mode == TouchMode.Panel || Mode == TouchMode.Menu || Mode == TouchMode.Map)
        {
            // a held arrow repeats
            foreach (var b in Arrows)
                if (Core.IsDown(b) && Time.unscaledTime >= repeatAt) { repeatAt = Time.unscaledTime + 0.12f; var k = KeyOf(b); TouchKeys.Up(k); TouchKeys.Tap(k); }
        }
        if (Mode == TouchMode.Menu || (Mode == TouchMode.Panel && page == null))
        {
            // dragging a list moves the selection, and the list scrolls with it
            dragSteps += Core.DragPixels.y / Mathf.Max(1f, Layout.Dp(44f));
            if (Core.Count == 0) dragSteps = 0f;
            if (dragSteps >= 1f) { dragSteps -= 1f; TouchKeys.Tap(Key.DownArrow); }
            else if (dragSteps <= -1f) { dragSteps += 1f; TouchKeys.Tap(Key.UpArrow); }
        }
        if (Mode == TouchMode.Map) MapGesture();
        else if (Mode == TouchMode.Panel && page != null)
        {
            float s = TouchUi.Unit(info) * TouchUi.ScaleFor(info, GameSettings.UiScale);
            if (Core.Pinch != 1f) reader.Pinch(Core.Pinch);
            if (Core.DragPixels.x != 0f || Core.DragPixels.y != 0f) reader.Pan(new Vector2(Core.DragPixels.x / s, Core.DragPixels.y / s));
        }
    }

    // The open page at a readable size; bigger than the screen: drag and pinch.
    private void MovePage()
    {
        var top = TouchUi.TopPanel(canvases);
        var view = TouchUi.CanvasSize(info, GameSettings.UiScale);
        if (top != page)
        {
            ClosePage();
            page = top;
            if (page != null) { pagePos = page.anchoredPosition; reader.Open(new Vector2(page.rect.width, page.rect.height), view, Loc.IsArabic); }
        }
        if (page == null) return;
        reader.Resize(new Vector2(page.rect.width, page.rect.height));
        if (page.localScale.x != reader.Zoom) page.localScale = Vector3.one * reader.Zoom;
        if (page.anchoredPosition.x != reader.Offset.x || page.anchoredPosition.y != reader.Offset.y) page.anchoredPosition = reader.Offset;
    }

    private void ClosePage()
    {
        if (page != null) { page.localScale = Vector3.one; page.anchoredPosition = pagePos; }
        page = null;
    }

    private void MapZoom(float k)
    {
        var mm = Minimap.Instance;
        if (mm != null) mm.SetFullView(mm.Center, mm.FullRange / k);
    }

    // Metres per screen pixel on the full map.
    private float MapScale(Minimap mm)
    {
        float frame = mm.FullMapRect != null && mm.FullMapRect.parent != null && mm.FullMapRect.parent.parent != null ? mm.FullMapRect.parent.parent.localScale.x : 1f;
        return mm.FullRange / Mathf.Max(1f, mm.fullSize * 0.5f * TouchUi.Unit(info) * TouchUi.ScaleFor(info, GameSettings.UiScale) * frame);
    }

    private void MapGesture()
    {
        var mm = Minimap.Instance;
        if (mm == null) return;
        var d = Core.DragPixels;
        if (Core.Pinch == 1f && d.x == 0f && d.y == 0f) return;
        float k = MapScale(mm);
        mm.SetFullView(new Vector3(mm.Center.x - d.x * k, mm.Center.y, mm.Center.z - d.y * k), mm.FullRange / Core.Pinch);
    }

    private void MapTap(Vector2 p)
    {
        var mm = Minimap.Instance; var wm = WorldMap.Instance;
        if (mm == null || wm == null || mm.FullMapRect == null) return;
        Vector2 local;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(mm.FullMapRect, p, null, out local)) return;
        float half = mm.fullSize * 0.5f;
        if (Mathf.Abs(local.x) > half || Mathf.Abs(local.y) > half) return;
        TouchHaptics.Play(14);
        wm.MapClick(local, half / mm.FullRange, mm.Center, wm.Entries);
    }

    // ================================================================== drawing

    private void Build()
    {
        if (FindAnyObjectByType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem (touch)");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }
        circle = Circle(96); pill = UiKit.Kit("button");
        var go = new GameObject("Touch Controls", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(transform, false);
        canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 95;   // above the menus: the close button
        go.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        root = (RectTransform)go.transform;
        stickRing = Shape("Stick ring", UiKit.Kit("ring_thin") ?? circle);
        stickKnob = Shape("Stick knob", circle);
        sliderBar = Shape("Steering", pill != null ? pill : circle);
        if (pill != null) sliderBar.GetComponent<Image>().type = Image.Type.Sliced;
        sliderKnob = Shape("Steering knob", circle);
    }

    private RectTransform Shape(string name, Sprite s)
    {
        var rt = MenuKit.Rect(name, root, typeof(Image));
        rt.anchorMin = rt.anchorMax = Vector2.zero; rt.pivot = new Vector2(0.5f, 0.5f);
        var img = rt.GetComponent<Image>(); img.sprite = s; img.raycastTarget = false;
        rt.gameObject.SetActive(false);
        return rt;
    }

    private View Make(TouchButton b)
    {
        View v;
        if (views.TryGetValue(b, out v)) return v;
        bool round = TouchLayout.Round(b);
        v = new View { rt = Shape(b.ToString(), round || pill == null ? circle : pill) };
        v.bg = v.rt.GetComponent<Image>();
        if (!round && pill != null) v.bg.type = Image.Type.Sliced;
        v.icon = UiKit.IconImage(v.rt, "", 10f, UiTheme.Text);
        v.icon.rectTransform.anchorMin = v.icon.rectTransform.anchorMax = v.icon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        v.label = MenuKit.Text(v.rt, 14f, UiTheme.Text, "Label");
        v.label.alignment = TextAlignmentOptions.Center;
        v.label.overflowMode = TextOverflowModes.Ellipsis;
        if (b == TouchButton.Context || b == TouchButton.Tool)
        {
            var r = MenuKit.Rect("Hold", v.rt, typeof(Image));
            MenuKit.Stretch(r);
            v.ring = r.GetComponent<Image>(); v.ring.sprite = UiKit.Kit("ring") ?? circle; v.ring.raycastTarget = false; v.ring.color = UiTheme.Accent;
            v.ring.type = Image.Type.Filled; v.ring.fillMethod = Image.FillMethod.Radial360; v.ring.fillAmount = 0f;
        }
        views[b] = v;
        return v;
    }

    private static string IconOf(TouchButton b)
    {
        switch (b)
        {
            case TouchButton.Jump: return "arrow_up";
            case TouchButton.Run: return "wind";
            case TouchButton.Pause: return "pause";
            case TouchButton.View: return "photo";
            case TouchButton.Chat: return "chat";
            case TouchButton.Gas: return "arrow_up";
            case TouchButton.Reverse: return "arrow_down";
            case TouchButton.HandBrake: return "lock";
            case TouchButton.SteerLeft: case TouchButton.Left: case TouchButton.PagePrev: return "chevron_left";
            case TouchButton.SteerRight: case TouchButton.Right: case TouchButton.PageNext: return "chevron_right";
            case TouchButton.Exit: return "quit";
            case TouchButton.Wheel: return "settings";
            case TouchButton.Close: return "cross";
            case TouchButton.Up: return "arrow_up";
            case TouchButton.Down: return "arrow_down";
            case TouchButton.Ok: return "check";
            case TouchButton.ZoomIn: return "plus";
            case TouchButton.ZoomOut: return "minus";
        }
        return null;
    }

    private static string ToolIcon()
    {
        var life = PlayerLife.Instance;
        if (life != null) foreach (var r in FootRings[0]) if (r.isTool && r.tool == life.Tool) return r.tool == HandTool.Hands ? "implement_cultivator" : r.icon;
        return "implement_cultivator";
    }

    private string LabelOf(TouchButton b)
    {
        if (b == TouchButton.Context) return Actions.Count > 0 ? Actions[0].label : "";
        if (b >= TouchButton.Chip0 && b <= TouchButton.Chip3) { int i = b - TouchButton.Chip0 + (Mode == TouchMode.Walk ? 1 : 0); return i < Actions.Count ? Actions[i].label : ""; }
        if (b >= TouchButton.Ring0) return Loc.T(RingItems[Mathf.Min(b - TouchButton.Ring0, RingCount - 1)].label);
        if (b == TouchButton.Travel) return Loc.T("Fast travel");
        if (b == TouchButton.Town) return Loc.T("Nearest town");
        return "";
    }

    /// <summary>Place and label everything of the current layout (only when something changed).</summary>
    private void Show()
    {
        if (Layout == null || root == null) return;
        foreach (var kv in views) if (!Layout.Buttons.Contains(kv.Key) && kv.Value.rt.gameObject.activeSelf) kv.Value.rt.gameObject.SetActive(false);
        bool overUi = Layout.HasDrag;
        foreach (var b in Layout.Buttons)
        {
            if (b == TouchButton.Map) continue;   // the minimap itself is the button
            var v = Make(b);
            var r = Layout.Get(b); var c = r.Center;
            v.rt.anchoredPosition = c;
            v.rt.sizeDelta = new Vector2(r.w, r.h);
            v.bg.raycastTarget = overUi;   // a row under a pad button is not clicked too
            bool isRing = b >= TouchButton.Ring0;
            string icon = isRing ? RingItems[Mathf.Min(b - TouchButton.Ring0, RingCount - 1)].icon : b == TouchButton.Tool ? (BuildMode.IsOpen ? "settings" : ToolIcon()) : IconOf(b);
            string label = LabelOf(b);
            if (v.iconName != icon) { v.iconName = icon; if (icon != null) UiKit.SetIcon(v.icon, icon, UiTheme.Text); else v.icon.enabled = false; }
            float s = Mathf.Min(r.w, r.h) * (isRing ? 0.4f : 0.5f);
            v.icon.rectTransform.sizeDelta = new Vector2(s, s);
            v.icon.rectTransform.anchoredPosition = isRing ? new Vector2(0f, r.h * 0.14f) : Vector2.zero;
            var lr = v.label.rectTransform;
            lr.anchorMin = new Vector2(0f, 0f); lr.anchorMax = new Vector2(1f, 1f);
            if (isRing) { lr.anchorMin = new Vector2(-0.25f, -0.35f); lr.anchorMax = new Vector2(1.25f, 0.36f); }
            float pad = Layout.Dp(isRing ? 0f : 5f);
            lr.offsetMin = new Vector2(pad, pad); lr.offsetMax = new Vector2(-pad, -pad);
            v.label.fontSize = Layout.Dp(b == TouchButton.Context ? 16f : TouchUi.MinTextSp);
            Loc.ApplyFont(v.label);
            v.label.text = v.text = label;
            v.label.gameObject.SetActive(label.Length > 0);
            v.rt.gameObject.SetActive(true);
            if (v.ring != null && b == TouchButton.Context) v.ring.rectTransform.SetAsLastSibling();
        }
        bool stick = Layout.HasStick, slider = Layout.HasSlider;
        stickRing.gameObject.SetActive(stick); stickKnob.gameObject.SetActive(stick);
        sliderBar.gameObject.SetActive(slider); sliderKnob.gameObject.SetActive(slider);
        if (slider) { sliderBar.anchoredPosition = Layout.SliderRest.Center; sliderBar.sizeDelta = new Vector2(Layout.SliderRest.w, Layout.SliderRest.h); float k = Layout.SliderRest.h * 0.8f; sliderKnob.sizeDelta = new Vector2(k, k); }
        if (stick) { stickRing.sizeDelta = new Vector2(Layout.StickRest.w, Layout.StickRest.h); stickKnob.sizeDelta = new Vector2(Layout.Dp(48f), Layout.Dp(48f)); }
    }

    private void Draw()
    {
        if (Layout == null) return;
        float strength = GameSettings.TouchOpacity / 100f;
        float now = Time.unscaledTime;
        for (int i = 0; i < Layout.Buttons.Count; i++)
        {
            var b = Layout.Buttons[i];
            View v;
            if (!views.TryGetValue(b, out v)) continue;
            bool down = Core.IsDown(b) || (b == TouchButton.Run && (runLatch || Core.Stick.Run));
            bool idle = b == TouchButton.Context && TokenOf(b) == "";
            bool lead = b == TouchButton.Context || b == TouchButton.Ok;
            var c = down ? UiTheme.Accent : lead && !idle ? UiTheme.AccentHi : UiTheme.Glass;
            c.a = (idle ? 0.25f : down ? 1f : lead ? 0.9f : 0.75f) * strength;
            Tint(v.bg, c);
            var ink = down || (lead && !idle) ? UiTheme.Ink : UiTheme.Text;
            Tint(v.label, ink); Tint(v.icon, ink);
            if (v.ring != null) { float f = HasHold(b) ? Core.Press(b).Progress(now) : 0f; if (v.ring.fillAmount != f) v.ring.fillAmount = f; }
        }
        if (Layout.HasStick)
        {
            var s = Core.Stick;
            Vector2 o = s.Held ? s.Origin : Layout.StickRest.Center, k = s.Held ? s.Knob : o;
            if (stickRing.anchoredPosition.x != o.x || stickRing.anchoredPosition.y != o.y) stickRing.anchoredPosition = o;
            if (stickKnob.anchoredPosition.x != k.x || stickKnob.anchoredPosition.y != k.y) stickKnob.anchoredPosition = k;
            var a = UiTheme.Text; a.a = (s.Held ? 0.7f : 0.3f) * strength;
            Tint(stickRing.GetComponent<Image>(), a); Tint(stickKnob.GetComponent<Image>(), a);
        }
        if (Layout.HasSlider)
        {
            var c = Layout.SliderRest.Center;
            var k = new Vector2(c.x + TouchInput.Steer * (Layout.SliderRest.w - Layout.SliderRest.h) * 0.5f, c.y);
            if (sliderKnob.anchoredPosition.x != k.x || sliderKnob.anchoredPosition.y != k.y) sliderKnob.anchoredPosition = k;
            var bar = UiTheme.Glass; bar.a = 0.7f * strength; Tint(sliderBar.GetComponent<Image>(), bar);
            var kc = Core.Steering ? UiTheme.Accent : UiTheme.Text; kc.a = 0.8f * strength; Tint(sliderKnob.GetComponent<Image>(), kc);
        }
    }

    private static void Tint(Graphic g, Color c) { var o = g.color; if (o.r != c.r || o.g != c.g || o.b != c.b || o.a != c.a) g.color = c; }

    private static Sprite Circle(int n)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x - n * 0.5f + 0.5f) / (n * 0.5f), dy = (y - n * 0.5f + 0.5f) / (n * 0.5f);
                px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01((1f - Mathf.Sqrt(dx * dx + dy * dy)) * n * 0.5f));
            }
        tex.SetPixels(px); tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 100f);
    }
}
