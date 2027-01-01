using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Plays the data-driven cutscenes (Resources/Data/Cutscenes, CutsceneData.cs) on a camera of its own, so the player
/// camera, Cinemachine and the vehicle cameras are never touched: letterbox bars, one caption per shot (Arabic or
/// English, wrapped correctly), a fade between shots, [Enter] / A to skip. Settings > Game > Cutscenes turns the
/// automatic ones off; Reduce motion keeps the camera still on each shot's final framing.
/// Triggers: a new farm (arrival), the first harvest, the first vehicle, the first night (day end), a dust storm,
/// the last base mission (next-map teaser). Each plays once per farm (mazraa.cut.&lt;id&gt;). Never in a co-op session.
/// The world keeps running unless the cutscene asks for a pause or the player sits in a vehicle (always paused then).
/// </summary>
[MazraaSystem(67)]
public class CutsceneDirector : MonoBehaviour
{
    public const string SeenPrefix = "mazraa.cut.";
    /// <summary>Automatic triggers (the headless suites that count frames turn this off, like random farm events).</summary>
    public static bool AutoPlay = true;
    /// <summary>Loading a farm older than this many days: its "first time" cutscenes count as seen.</summary>
    public const int OldFarmDay = 3;
    private static readonly string[] FirstTimeTriggers = { "firstHarvest", "firstVehicle", "dayEnd" };
    /// <summary>A cutscene ended: id, true when it was skipped.</summary>
    public static event Action<string, bool> Ended;

    public static CutsceneDirector Instance { get; private set; }
    /// <summary>A cutscene is on screen or waiting for a free moment (other intro cards wait for this).</summary>
    public static bool Busy => Instance != null && (Instance.IsPlaying || Instance.queue.Count > 0);
    /// <summary>The arrival cutscene of this session told the opening story (the story card is not needed again).</summary>
    public static bool ToldStory => Instance != null && Instance.toldStory;

    public bool IsPlaying { get; private set; }
    public CutsceneDef Current { get; private set; }
    public int ShotIndex { get; private set; }
    public bool WorldPaused { get; private set; }
    /// <summary>The caption on screen, unshaped (tests).</summary>
    public string Caption { get; private set; } = "";
    public Camera Cam => cam;
    public int Queued => queue.Count;

    /// <summary>Letterbox bar height as a share of the screen. Captions sit ON the lower bar, never over the picture.</summary>
    public const float BarHeight = 0.14f;
    private enum Phase { Idle, Shots, Out, Back }
    private Phase phase;
    private readonly List<CutsceneDef> queue = new List<CutsceneDef>();
    private readonly List<float> queuedAt = new List<float>();
    private readonly List<Canvas> hiddenCanvases = new List<Canvas>();
    private readonly List<Camera> disabledCameras = new List<Camera>();
    private Canvas canvas;
    private RectTransform barTop, barBottom;
    private Image fade;
    private TextMeshProUGUI captionText;
    private KeyPrompt skipText;
    private Camera cam;
    private float shotT, shotLen, sinceStart, phaseT, freeFor, prevTimeScale = 1f;
    private Vector3 origin, lookOrigin;
    private float yaw;
    private bool skipped, toldStory, reduce;
    private int glyphVersion = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Ended = null; AutoPlay = true; }

    private void Awake() => Instance = this;
    private void OnDestroy() { if (IsPlaying) Finish(); if (Instance == this) Instance = null; }

    private void OnEnable()
    {
        GameEvents.NewGameStarted += OnNewGame;
        GameEvents.Harvested += OnHarvested;
        GameEvents.VehicleChanged += OnVehicle;
        GameEvents.Custom += OnCustom;
        GameEvents.MissionCompleted += OnMission;
        WorldClock.DayStarted += OnDay;
    }

    private void OnDisable()
    {
        GameEvents.NewGameStarted -= OnNewGame;
        GameEvents.Harvested -= OnHarvested;
        GameEvents.VehicleChanged -= OnVehicle;
        GameEvents.Custom -= OnCustom;
        GameEvents.MissionCompleted -= OnMission;
        WorldClock.DayStarted -= OnDay;
    }

    private void Start()
    {
        // a farm from before the cutscenes existed (or played with them off): "your first harvest" on day 40 would be wrong
        if (WorldClock.Instance != null && WorldClock.Instance.Day > OldFarmDay)
            foreach (var c in CutsceneLibrary.All)
                if (c.once && Array.IndexOf(FirstTimeTriggers, c.trigger) >= 0 && !Seen(c.id)) SaveData.SetInt(SeenPrefix + c.id, 1);
        // a farm that was never played: the arrival (a loaded farm has introSeen or the cutscene flag)
        if (GameModes.HasStory && SaveData.GetInt("mazraa.introSeen", 0) == 0) Request("newGame");
    }

    private void OnNewGame() { toldStory = false; if (GameModes.HasStory) Request("newGame"); }
    private void OnHarvested(Cropbed bed, float kg) => Request("firstHarvest");
    private void OnVehicle(bool entered) { if (entered && !(Party.Instance != null && Party.Instance.Running)) Request("firstVehicle"); }   // no film (black) at a game's start line
    private void OnMission(MissionDef m) { if (MissionManager.Instance != null && MissionManager.Instance.AllDone) Request("missionsDone"); }
    private void OnDay(int day) { if (day > 1) Request("dayEnd"); }
    private void OnCustom(string type, float amount)
    {
        if (type != "farmEvent") return;
        var ev = EventDirector.Instance != null ? EventDirector.Instance.Active : null;
        if (ev != null && ev.type == "haboob") Request("sandstorm");
    }

    public static bool Seen(string id) => SaveData.GetInt(SeenPrefix + id, 0) == 1;

    /// <summary>Queue the cutscene of a trigger for this map, if it should play (setting on, not seen, not in co-op).</summary>
    public bool Request(string trigger)
    {
        if (!AutoPlay || !GameSettings.Cutscenes || SaveData.InSession || NetSession.IsOnline) return false;
        var def = CutsceneLibrary.ForTrigger(trigger, Regions.CurrentId);
        if (def == null || def.shots == null || def.shots.Length == 0) return false;
        if (def.once && Seen(def.id)) return false;
        if (Current == def || queue.Contains(def)) return false;
        queue.Add(def); queuedAt.Add(Time.unscaledTime);
        return true;
    }

    /// <summary>Play a cutscene now by id (menus, the editor menu, tests), whatever the setting or the seen flag say.</summary>
    public bool Play(string id)
    {
        var def = CutsceneLibrary.Find(id);
        if (def == null || def.shots == null || def.shots.Length == 0) return false;
        if (IsPlaying) Finish();
        Begin(def);
        return true;
    }

    public void Skip() { if (IsPlaying && phase == Phase.Shots) { skipped = true; phase = Phase.Out; phaseT = 0f; } }

    private static bool ScreenFree()
    {
        if (GameMenu.IsOpen || LoadingScreen.Visible || Time.timeScale == 0f) return false;
        if (UIManager.Instance != null && UIManager.Instance.IsUIOpened) return false;
        return true;
    }

    private void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        if (!IsPlaying)
        {
            if (queue.Count == 0) return;
            // moments other than the arrival go stale: a first-harvest scene a minute later would only confuse
            for (int i = queue.Count - 1; i >= 0; i--)
                if (queue[i].trigger != "newGame" && Time.unscaledTime - queuedAt[i] > 30f)
                {
                    if (queue[i].once) SaveData.SetInt(SeenPrefix + queue[i].id, 1);
                    queue.RemoveAt(i); queuedAt.RemoveAt(i);
                }
            if (queue.Count == 0) return;
            freeFor = ScreenFree() ? freeFor + dt : 0f;
            if (freeFor < 0.4f) return;
            var def = queue[0]; queue.RemoveAt(0); queuedAt.RemoveAt(0);
            Begin(def);
            return;
        }

        sinceStart += Time.unscaledDeltaTime;   // real time: on a slow machine the short "no skipping yet" must not grow
        if (GameMenu.IsOpen) { skipped = true; Finish(); return; }   // the pause menu always wins
        if (glyphVersion != GameInput.Version) RefreshSkipHint();
        switch (phase)
        {
            case Phase.Shots:
                if (MenuNav.Confirm()) skipAsked = true;   // pressed a little early: still counts
                if (skipAsked && sinceStart > CutsceneMath.SkipGuard) { Skip(); break; }
                shotT += dt;
                ApplyPose();
                SetFade(ShotFade());
                if (shotT >= shotLen)
                {
                    if (ShotIndex + 1 < Current.shots.Length) StartShot(ShotIndex + 1);
                    else { phase = Phase.Out; phaseT = 0f; }
                }
                break;
            case Phase.Out:   // to black, then give the screen back behind the black
                phaseT += dt;
                SetFade(Mathf.Clamp01(phaseT / CutsceneMath.FadeSeconds));
                if (phaseT >= CutsceneMath.FadeSeconds) { Release(); phase = Phase.Back; phaseT = 0f; }
                break;
            case Phase.Back:
                phaseT += dt;
                SetFade(1f - Mathf.Clamp01(phaseT / CutsceneMath.FadeSeconds));
                if (phaseT >= CutsceneMath.FadeSeconds) Finish();
                break;
        }
    }

    // ------------------------------------------------------------------ playback

    private void Begin(CutsceneDef def)
    {
        BuildUi();
        Current = def; IsPlaying = true; skipped = skipAsked = false; sinceStart = 0f; freeFor = 0f;
        reduce = GameSettings.ReduceMotion;
        if (def.once) { SaveData.SetInt(SeenPrefix + def.id, 1); SaveData.Save(); }   // saved first: a crash never loops a cutscene
        if (def.trigger == "newGame") toldStory = true;   // (a DLC map keeps its own chapter card: StoryIntro checks that)

        hiddenCanvases.Clear();
        foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            if (c != null && c.enabled && c.isRootCanvas && c != canvas) { c.enabled = false; hiddenCanvases.Add(c); }
        if (UIManager.Instance != null) UIManager.Instance.SetExternalPanel(true);   // no walking / interacting
        Cursor.visible = false;
        WorldPaused = def.pauseWorld || Vehicle.Current != null;   // a moving vehicle is never left without its driver
        if (WorldPaused) { prevTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f; Time.timeScale = 0f; }

        var main = Camera.main;
        if (cam == null)
        {
            var go = new GameObject("Cutscene Camera");
            go.transform.SetParent(transform, false);
            cam = go.AddComponent<Camera>();
        }
        if (main != null) { cam.CopyFrom(main); cam.depth = main.depth + 10f; }
        cam.targetTexture = null; GraphicsEnhancer.ConfigureCamera(cam);   // same picture as the game: anti-aliasing, no black frames from a broken pixel
        // one camera renders at a time (two full HDRP views would halve the frame rate); same pattern as PhotoMode
        disabledCameras.Clear();
        foreach (var c in Camera.allCameras) if (c != cam && c.enabled) { c.enabled = false; disabledCameras.Add(c); }
        cam.gameObject.SetActive(true);
        cam.enabled = true;
        ThirdPersonView.Film(true);   // the farmer in his clothes, not the first-person capsule

        canvas.gameObject.SetActive(true);
        float bar = def.letterbox ? BarHeight : 0f;
        barTop.anchorMin = new Vector2(0f, 1f - bar); barBottom.anchorMax = new Vector2(1f, bar);
        RefreshSkipHint();
        phase = Phase.Shots;
        StartShot(0);
        SetFade(1f);
        ApplyPose();
    }

    private void StartShot(int index)
    {
        ShotIndex = index; shotT = 0f;
        var s = Current.shots[index];
        shotLen = CutsceneMath.ShotSeconds(s);
        Resolve(s.anchor, out origin, out yaw);
        yaw = ClearSide(s, origin, yaw, out near);
        if (string.IsNullOrEmpty(s.lookAnchor) || s.lookAnchor == s.anchor) lookOrigin = origin;
        else { float unused; Resolve(s.lookAnchor, out lookOrigin, out unused); }
        Caption = CutsceneMath.Caption(s, Loc.IsArabic);
        captionText.alignment = TextAlignmentOptions.Center;
        ArabicWrapText.Set(captionText, Caption);
    }

    /// <summary>The side of the subject the camera can see it from: a wall, a pane or a post in the way turns the whole shot
    /// around the subject in steps of 30 degrees; when every side is blocked it comes closer (inside a greenhouse).</summary>
    public static float ClearSide(CutShot s, Vector3 origin, float yaw, out float near)
    {
        // first a side where the whole move is clear with nothing beside the lens (a gate post halfway filled the picture), else one where both ends see
        for (int pass = 0; pass < 2; pass++)
            foreach (float k in new[] { 1f, 0.8f, 0.6f, 0.45f })
                for (int i = 0; i < 12; i++)
                {
                    float turn = (i % 2 == 0 ? 1f : -1f) * ((i + 1) / 2) * 30f;
                    var r = Quaternion.Euler(0f, yaw + turn, 0f); Vector3 look = origin + r * At(s.look);
                    near = k;
                    bool ok = true;
                    for (int j = 0; j <= (pass == 0 ? 8 : 1) && ok; j++)
                    {
                        Vector3 eye = look + (origin + r * Vector3.Lerp(At(s.from), At(s.to), j / (pass == 0 ? 8f : 1f)) - look) * k;
                        ok = Sees(eye, look) && (pass > 0 || Roomy(eye));
                    }
                    if (ok) return yaw + turn;
                }
        near = 1f;
        return yaw;
    }
    private float near = 1f;

    private static Vector3 At(CutVec v) => new Vector3(v.x, v.y, v.z);
    private static bool Roomy(Vector3 eye)
    {
        eye.y = Mathf.Max(eye.y, Build.GroundY(eye) + 0.5f);
        foreach (var c in Physics.OverlapSphere(eye, 2.2f)) if (c != null && !c.isTrigger && !(c is TerrainCollider) && c.bounds.max.y > eye.y - 0.5f) return false;
        return true;
    }
    private static bool Sees(Vector3 eye, Vector3 look)
    {
        eye.y = Mathf.Max(eye.y, Build.GroundY(eye) + 0.5f);
        Vector3 d = look - eye; float len = d.magnitude - (d.magnitude < 3f ? 0.7f : 1.6f);   // the subject itself may stop the ray; close shots stand between panes and beds
        return len <= 0f || !Physics.SphereCast(eye, 0.3f, d / d.magnitude, out _, len, ~0, QueryTriggerInteraction.Ignore);
    }

    /// <summary>Black level of the current shot: in at its start (a "cut" shot starts clear), nothing at its end.</summary>
    private float ShotFade()
    {
        var s = Current.shots[ShotIndex];
        bool fadeIn = ShotIndex == 0 || reduce || s.cut != "cut";
        return fadeIn ? 1f - Mathf.Clamp01(shotT / CutsceneMath.FadeSeconds) : 0f;
    }

    private void ApplyPose()
    {
        if (cam == null || Current == null) return;
        var s = Current.shots[ShotIndex];
        var p = CutsceneMath.Pose(s, shotLen > 0f ? shotT / shotLen : 1f, origin, yaw, lookOrigin, reduce);
        if (near < 1f) p.position = p.lookAt + (p.position - p.lookAt) * near;
        float ground = Build.GroundY(p.position) + 0.5f;   // never under the terrain
        if (p.position.y < ground) p.position.y = ground;
        cam.transform.position = p.position;
        Vector3 dir = p.lookAt - p.position;
        if (dir.sqrMagnitude > 0.0001f) cam.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
        cam.fieldOfView = p.fov;
    }

    private void SetFade(float a)
    {
        if (fade == null) return;
        var c = fade.color; if (Mathf.Abs(c.a - a) < 0.002f) return;
        c.a = a; fade.color = c;
        var tc = captionText.color; tc.a = 1f - a; captionText.color = tc;
    }

    /// <summary>Hand the screen and the controls back (the black fade may still be up).</summary>
    private void Release()
    {
        ThirdPersonView.Film(false);
        if (cam != null) { cam.enabled = false; cam.gameObject.SetActive(false); }
        foreach (var c in disabledCameras) if (c != null) c.enabled = true;
        disabledCameras.Clear();
        foreach (var c in hiddenCanvases) if (c != null) c.enabled = true;
        hiddenCanvases.Clear();
        if (WorldPaused) { if (!GameMenu.IsOpen && Time.timeScale == 0f) Time.timeScale = prevTimeScale; WorldPaused = false; }   // an open pause menu restores it itself
        if (UIManager.Instance != null) UIManager.Instance.SetExternalPanel(false);
        barTop.anchorMin = new Vector2(0f, 1f); barBottom.anchorMax = new Vector2(1f, 0f);
        captionText.text = ""; skipText.Set(""); Caption = "";
        released = true;
    }

    private bool released;
    private void Finish()
    {
        if (!IsPlaying) return;
        if (!released) Release();
        released = false;
        string id = Current != null ? Current.id : "";
        IsPlaying = false; Current = null; phase = Phase.Idle;
        if (canvas != null) canvas.gameObject.SetActive(false);
        Ended?.Invoke(id, skipped);
    }

    // ------------------------------------------------------------------ anchors

    /// <summary>World position and heading of an anchor; anything missing falls back to the player, then the origin.</summary>
    public static void Resolve(string anchor, out Vector3 pos, out float yawDegrees)
    {
        Transform t = null;
        switch (anchor)
        {
            case "yard":   // the walled home yard: +z looks out of its gate
                if (FarmYard.Instance != null) { pos = FarmYard.Instance.transform.position; yawDegrees = FarmYard.Instance.transform.eulerAngles.y; return; }
                break;
            case "world": pos = Vector3.zero; yawDegrees = 0f; return;
            case "farm":
                if (GameManager.Instance != null && GameManager.Instance.Greenhouses.Count > 0 && GameManager.Instance.Greenhouses[0] != null) t = GameManager.Instance.Greenhouses[0].transform;
                break;
            case "well": { var w = FindAnyObjectByType<WellController>(); if (w != null) t = w.transform; break; }
            case "market": if (DeliveryZone.Market != null) t = DeliveryZone.Market.transform; break;
            case "field":
                if (FarmFields.Instance != null && FarmFields.Instance.Fields.Count > 0 && FarmFields.Instance.Fields[0].View != null) t = FarmFields.Instance.Fields[0].View.transform;
                break;
            case "vehicle": t = Vehicle.Current != null ? Vehicle.Current.transform : Tractor.Instance != null ? Tractor.Instance.transform : null; break;
            case "truck": if (FarmTruck.Instance != null) t = FarmTruck.Instance.transform; break;
        }
        if (t == null) t = CozyFx.Player;
        if (t == null) { pos = Vector3.zero; yawDegrees = 0f; return; }
        pos = t.position;
        // buildings and pads keep a fixed frame (their own yaw can point anywhere); things that face somewhere use it
        yawDegrees = anchor == "player" || anchor == "vehicle" || anchor == "truck" ? t.eulerAngles.y : 0f;
    }

    // ------------------------------------------------------------------ UI

    private bool skipAsked;

    private void BuildUi()
    {
        if (canvas != null) return;
        canvas = MenuKit.Canvas("Cutscene UI", transform, 84);
        barTop = Bar("Letterbox Top"); barBottom = Bar("Letterbox Bottom");
        barTop.anchorMin = new Vector2(0f, 1f); barTop.anchorMax = new Vector2(1f, 1f);
        barBottom.anchorMin = new Vector2(0f, 0f); barBottom.anchorMax = new Vector2(1f, 0f);

        captionText = MenuKit.Text(canvas.transform, 34f, UiTheme.Text, "Caption");
        var crt = (RectTransform)captionText.transform;
        crt.anchorMin = new Vector2(0.1f, 0.005f); crt.anchorMax = new Vector2(0.9f, BarHeight - 0.005f);   // inside the lower bar (two lines fit)
        crt.offsetMin = crt.offsetMax = Vector2.zero;
        captionText.alignment = TextAlignmentOptions.Center;

        skipText = KeyPrompt.Create(canvas.transform, UiTheme.Small, "Skip Hint");
        var srt = (RectTransform)skipText.transform;
        srt.anchorMin = new Vector2(0.7f, 1f - BarHeight + 0.03f); srt.anchorMax = new Vector2(0.98f, 0.98f);   // top bar, away from the caption
        srt.offsetMin = srt.offsetMax = Vector2.zero;

        var frt = MenuKit.Rect("Fade", canvas.transform, typeof(Image));
        MenuKit.Stretch(frt);
        fade = frt.GetComponent<Image>();
        fade.color = new Color(0f, 0f, 0f, 0f);
        fade.raycastTarget = false;
        canvas.gameObject.SetActive(false);
    }

    private RectTransform Bar(string name)
    {
        var rt = MenuKit.Rect(name, canvas.transform, typeof(Image));
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var img = rt.GetComponent<Image>();
        img.color = Color.black; img.raycastTarget = false;
        return rt;
    }

    private void RefreshSkipHint()
    {
        glyphVersion = GameInput.Version;
        if (skipText == null) return;
        bool rtl = Loc.IsArabic;   // bottom corner on the reading side's far end: right in English, left in Arabic
        var srt = (RectTransform)skipText.transform;
        srt.anchorMin = new Vector2(rtl ? 0.02f : 0.7f, 1f - BarHeight + 0.03f); srt.anchorMax = new Vector2(rtl ? 0.3f : 0.98f, 0.98f);
        skipText.Set(Glyphs.Apply(UiText.T("[Enter] Skip")), rtl ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);
    }
}
