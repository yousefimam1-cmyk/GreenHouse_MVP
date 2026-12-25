using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

/// <summary>
/// Building with a see-through preview while you keep walking. B opens and closes (D-pad left on foot, the Build button on
/// a phone, or the pause menu). Seven tools; the main button does what the tool says to the thing you look at.
/// Mouse and keyboard: click = do, right click = pick the part you look at, wheel = part, Shift + wheel = turn 15°,
/// R = turn 90°, F = material (or one part / whole building), Q = style, X = snapping, PageUp / PageDown = higher /
/// lower, arrows = part / group, 1-7 = tool, Backspace = undo (Shift: redo), Esc = close.
/// Gamepad: A do, B close, X turn, Y material, LB / RB part, D-pad left / right tool, up / down group, left stick press
/// undo, right stick press snapping, LT / RT lower / higher. Touch: the big button, small ones and the ring (TouchControls). Every action is a public
/// method, so the three share one path.
/// </summary>
[MazraaSystem(67)]
public class BuildMode : MonoBehaviour
{
    public enum Tool { Build, Move, Upgrade, Repair, Remove, Copy, Blueprint }
    public static readonly string[] ToolNames = { "Build", "Move", "Improve", "Repair", "Take down", "Copy building", "Blueprint" };
    public const float Reach = 11f;
    private const string PlansKey = "mazraa.build.plans";
    public const int MaxPlans = 12;

    public static BuildMode Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.open;

    public Tool Current { get; private set; }
    public PartDef Part { get; private set; }
    public int Material { get; private set; } = 1;
    public int Kit { get; private set; }
    public bool Snapping { get; private set; } = true;
    public bool Whole { get; private set; }
    public float Turn { get; private set; }
    public float Lift { get; private set; }
    /// <summary>The previewed part (tool Build and Move), and why it can't stand there (translated) or "".</summary>
    public BuildPiece Ghost { get; private set; }
    public string Reason { get; private set; } = "";
    /// <summary>How to get the material that is missing, "" when nothing is.</summary>
    public string Hint { get; private set; } = "";
    private string hintItem;
    private void SetHint(string item) { if (item == hintItem) return; hintItem = item; Hint = item == null ? "" : BuildHint.For(item); }
    public BuildPiece Aimed { get; private set; }
    public readonly List<string> Plans = new List<string>();
    public int PlanIndex { get; private set; }

    private bool open, snapped;
    private int openedFrame, movingUid;
    private float refresh, planTimer, repeat;
    private Vector3 lastPlaced = new Vector3(0f, -9999f, 0f);
    private Canvas canvas;
    private RectTransform panelRt, toolRow;
    private TextMeshProUGUI text, status;
    private readonly List<Image> toolButtons = new List<Image>();
    private readonly List<TextMeshProUGUI> labels = new List<TextMeshProUGUI>();
    private readonly List<string> labelKeys = new List<string>();
    private GameObject ghost, mark;
    private Mesh ghostMesh, markMesh;
    private string ghostKey = "", markKey = "";
    private List<BuildPiece> plan, laid;
    private int planShown = -1;

    private void Awake() { Instance = this; }
    private void OnDestroy() { TouchPrompt.Remove(TouchKeysNow); if (Instance == this) Instance = null; if (ghost != null) Destroy(ghost); if (mark != null) Destroy(mark); }

    private void Start()
    {
        LoadPlans();
        if (BuildData.Parts.Length > 0) Part = BuildData.Parts[0];
        Kit = Regions.CurrentId == "nile_delta" ? 1 : 0;
        MakePanel();
        TouchPrompt.Add(TouchKeysNow);
    }

    // ------------------------------------------------------------------ open / close

    public void Open()
    {
        if (open || Buildings.Instance == null || Vehicle.Current != null) return;
        open = true; openedFrame = Time.frameCount; Current = Tool.Build; movingUid = 0; Lift = 0f;
        if (canvas != null) canvas.gameObject.SetActive(true);
        BackCamera(true); UiSounds.Play("ui_open");
        Refresh();
    }

    /// <summary>
    /// While building the camera stands behind you: next to a wall you see the wall, the roof line and yourself, not a
    /// screen full of plaster. V still switches, and closing brings back the view you had.
    /// </summary>
    private void BackCamera(bool on)
    {
        var v = ThirdPersonView.Instance;
        if (v == null) return;
        ThirdPersonView.Building = on;
        if (on) { cameraMine = !v.IsThirdPerson; if (cameraMine) v.Set(true); }
        else if (cameraMine) { cameraMine = false; if (v.IsThirdPerson && !GameSettings.ThirdPerson) v.Set(false); }
    }
    private bool cameraMine;

    public void Close()
    {
        if (open) UiSounds.Play("ui_back");
        open = false; movingUid = 0; BackCamera(false); Ghost = null; Aimed = null; Reason = "";
        if (canvas != null) canvas.gameObject.SetActive(false);
        Show(ghost, false); Show(mark, false);
        if (Buildings.Instance != null) Buildings.Instance.SaveNow();
    }
    private static void Show(GameObject g, bool on) { if (g != null && g.activeSelf != on) g.SetActive(on); }

    private static bool Busy => (UIManager.Instance != null && UIManager.Instance.IsUIOpened) || GameMenu.IsOpen || Time.timeScale == 0f || NetSession.Typing || IrrigationPlanner.IsOpen;
    private static bool K(KeyControl k) => k != null && k.wasPressedThisFrame;
    private static bool H(KeyControl k) => k != null && k.isPressed;
    private static bool B(ButtonControl b) => b != null && b.wasPressedThisFrame;

    private void Update()
    {
        var kb = Keyboard.current; var pad = Gamepad.current;
        if (!open)
        {
            if (Busy || Vehicle.Current != null || CozyFx.Player == null || !CozyFx.Player.gameObject.activeInHierarchy) return;
            if ((kb != null && K(kb.bKey)) || (pad != null && B(pad.dpad.left))) Open();
            return;
        }
        if (Vehicle.Current != null || Buildings.Instance == null) { Close(); return; }
        if (Busy) { Show(ghost, false); Show(mark, false); return; }
        if (Time.frameCount != openedFrame) Keys(kb, Mouse.current, pad);
        if (!open) return;
        var cam = Camera.main;
        if (cam != null) {
            var r = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            // the camera stands behind you: aim starts beside you, so nothing behind your back is picked
            var pl = CozyFx.Player; float ahead = pl != null ? Mathf.Clamp(Vector3.Dot(pl.position + Vector3.up * 1.5f - r.origin, r.direction) - 0.3f, 0f, 8f) : 0f;
            Look(r.origin + r.direction * ahead, r.direction);
        }
        refresh -= Time.unscaledDeltaTime;
        if (refresh <= 0f) { refresh = 0.2f; Refresh(); }
    }

    private void Keys(Keyboard kb, Mouse mouse, Gamepad pad)
    {
        if (MenuNav.Back() || (kb != null && K(kb.bKey))) { if (movingUid != 0) { movingUid = 0; return; } Close(); return; }
        bool shift = false, held = false;
        if (kb != null)
        {
            shift = H(kb.leftShiftKey) || H(kb.rightShiftKey);
            if (K(kb.rightArrowKey)) NextPart(1); if (K(kb.leftArrowKey)) NextPart(-1);
            if (K(kb.downArrowKey)) NextGroup(1); if (K(kb.upArrowKey)) NextGroup(-1);
            if (K(kb.rKey)) TurnBy(90f);
            if (K(kb.fKey)) NextMaterial();
            if (K(kb.qKey)) NextStyle();
            if (K(kb.xKey)) ToggleSnap();
            if (K(kb.pageUpKey)) Raise(1); if (K(kb.pageDownKey)) Raise(-1);
            if (K(kb.backspaceKey)) { if (shift) Redo(); else Undo(); }
            if (K(kb.enterKey) || K(kb.numpadEnterKey)) Do();
            if (K(kb.vKey) && Current == Tool.Blueprint) ImportCode(GUIUtility.systemCopyBuffer);
            held = H(kb.enterKey);
            int d = MenuNav.Digit();
            if (d >= 0 && d < ToolNames.Length) SetTool((Tool)d);
        }
        if (mouse != null)
        {
            float w = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(w) > 0.01f) { if (shift) TurnBy(w > 0f ? 15f : -15f); else NextPart(w > 0f ? -1 : 1); }
            bool ui = TouchOn;   // on a phone taps reach the panel buttons, not the world
            if (!ui && mouse.leftButton.wasPressedThisFrame) Do();
            if (!ui && mouse.rightButton.wasPressedThisFrame) Pick();
            held |= !ui && mouse.leftButton.isPressed;
        }
        if (pad != null)
        {
            if (B(pad.buttonSouth)) Do();
            if (B(pad.buttonWest)) TurnBy(90f);
            if (B(pad.buttonNorth)) NextMaterial();
            if (B(pad.leftShoulder)) NextPart(-1); if (B(pad.rightShoulder)) NextPart(1);
            if (B(pad.dpad.right)) SetTool((Tool)(((int)Current + 1) % ToolNames.Length));
            if (B(pad.dpad.left)) SetTool((Tool)(((int)Current + ToolNames.Length - 1) % ToolNames.Length));
            if (B(pad.dpad.down)) NextGroup(1); if (B(pad.dpad.up)) NextGroup(-1);
            if (B(pad.leftStickButton)) Undo(); if (B(pad.rightStickButton)) ToggleSnap();
            if (B(pad.rightTrigger)) Raise(1); if (B(pad.leftTrigger)) Raise(-1);
            held |= pad.buttonSouth != null && pad.buttonSouth.isPressed;
        }
        allKeys = shift || (pad != null && pad.leftTrigger != null && pad.leftTrigger.isPressed);
        // keep the button down and walk along: walls, floors and fences go on in a row
        repeat -= Time.unscaledDeltaTime;
        if (held && repeat <= 0f && Current == Tool.Build && snapped && Ghost != null && Reason.Length == 0 && (Ghost.pos - lastPlaced).sqrMagnitude > 1f && lastPlaced.y > -9000f) Do();
        if (!held) lastPlaced = new Vector3(0f, -9999f, 0f);
    }

    // ------------------------------------------------------------------ actions (keys, gamepad and touch buttons all end here)

    public void SetTool(Tool t) { Current = t; movingUid = 0; Whole = false; planShown = -1; Refresh(); }

    public void Select(string id) { var d = BuildData.Find(id); if (d == null) return; Part = d; Current = Tool.Build; Refresh(); }

    public void NextPart(int dir)
    {
        if (Current == Tool.Blueprint) { if (Plans.Count > 0) { PlanIndex = (PlanIndex + dir + Plans.Count) % Plans.Count; planShown = -1; } Refresh(); return; }
        if (Current != Tool.Build) SetTool(Tool.Build);
        var parts = BuildData.Parts; if (parts.Length == 0) return;
        Part = parts[((Part != null ? Part.index : 0) + dir + parts.Length) % parts.Length];
        Refresh();
    }

    public void NextGroup(int dir)
    {
        if (Current != Tool.Build) SetTool(Tool.Build);
        int c = System.Array.IndexOf(BuildData.Categories, Part != null ? Part.cat : "");
        string want = BuildData.Categories[(c + dir + BuildData.Categories.Length) % BuildData.Categories.Length];
        foreach (var p in BuildData.Parts) if (p.cat == want) { Part = p; break; }
        Refresh();
    }

    public void NextMaterial()
    {
        if (Current == Tool.Upgrade || Current == Tool.Repair) Whole = !Whole;
        else Material = (Material + 1) % BuildData.Tiers;
        Refresh();
    }
    public void NextStyle() { Kit = (Kit + 1) % BuildData.Kits; Refresh(); }
    public void ToggleSnap() { Snapping = !Snapping; Refresh(); }
    public void TurnBy(float deg) { Turn = Mathf.Repeat(Turn + deg, 360f); Refresh(); }
    public void Raise(int dir) { Lift = Mathf.Clamp(Mathf.Round((Lift + dir * 0.25f) * 4f) / 4f, -1.5f, 3f); Refresh(); }
    public void Undo() => Tell(BuildNet.Do("undo"), "Undone");
    public void Redo() => Tell(BuildNet.Do("redo"), "Done again");

    /// <summary>Take the part you look at as the next one to build (same material, style and angle).</summary>
    public void Pick()
    {
        if (Aimed == null) return;
        Part = Aimed.def; Kit = Aimed.kit; if (Part.Tiered) Material = Aimed.tier;
        SetTool(Tool.Build);
    }

    private string Refusal(string why) => BuildText.Reason(why, Buildings.Instance.Site.LastDetail);

    private bool Tell(string why, string ok)
    {
        if (why != null) { UiSounds.Play("ui_error"); Say(Refusal(why)); return false; }
        if (ok != null) Say(NetSession.IsClient ? "" : Loc.Raw(ok));
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX();
        Refresh();
        return true;
    }
    private string said = ""; private float saidUntil;
    private void Say(string s) { said = s; saidUntil = Time.unscaledTime + 3f; Refresh(); }

    private static string F(float v) => NetProtocol.F(v);

    /// <summary>The main button.</summary>
    public void Do()
    {
        var b = Buildings.Instance; if (b == null) return;
        repeat = 0.18f;
        switch (Current)
        {
            case Tool.Build:
                if (Ghost == null) return;
                if (Reason.Length > 0) { UiSounds.Play("ui_error"); Say(Reason); return; }
                var g = Ghost;
                if (Tell(BuildNet.Do("place", g.def.id, g.kit.ToString(), g.tier.ToString(), F(g.pos.x), F(g.pos.y), F(g.pos.z), F(g.yaw)), null))
                {
                    lastPlaced = g.pos;
                    LiftPlayer(g);
                    GameEvents.RaiseCustom("build", 1f); GameEvents.RaiseCustom("build_" + g.def.id, 1f);
                }
                Ghost = null;
                return;
            case Tool.Move:
                if (movingUid == 0) { if (Aimed == null) { Say(Loc.Raw("Aim at something you built")); return; } movingUid = Aimed.uid; Turn = Aimed.yaw; Refresh(); return; }
                if (Ghost == null) return;
                if (Reason.Length > 0) { Say(Reason); return; }
                if (Tell(BuildNet.Do("move", movingUid.ToString(), F(Ghost.pos.x), F(Ghost.pos.y), F(Ghost.pos.z), F(Ghost.yaw)), "Moved")) movingUid = 0;
                return;
            case Tool.Blueprint:
                if (plan == null || laid == null) { Say(Loc.Raw("No blueprint yet: copy a building, or press V to paste a code")); return; }
                if (Reason.Length > 0) { Say(Reason); return; }
                if (Tell(BuildNet.Do("plan", Plans[PlanIndex], F(planAt.x), F(planAt.y), F(planAt.z), F(Turn), F(Lift)), "Built")) { GameEvents.RaiseCustom("buildPlan", 1f); planTimer = 0f; }
                return;
        }
        if (Aimed == null) { Say(Loc.Raw("Aim at something you built")); return; }
        string uid = Aimed.uid.ToString();
        if (Current == Tool.Upgrade) Tell(BuildNet.Do("upgrade", uid, Whole ? "all" : ""), "Improved");
        else if (Current == Tool.Repair) Tell(BuildNet.Do("repair", uid, Whole ? "all" : ""), "Repaired");
        else if (Current == Tool.Remove) Tell(BuildNet.Do("remove", uid), "Taken down: materials returned");
        else if (Current == Tool.Copy) CopyBuilding(Aimed.uid);
    }

    /// <summary>Whoever stands where a floor appears is lifted onto it instead of being stuck inside.</summary>
    private static void LiftPlayer(BuildPiece g)
    {
        var p = CozyFx.Player;
        if (p == null || (g.def.type != PartClass.Foundation && g.def.type != PartClass.Slab)) return;
        var l = g.Local(p.position);
        if (Mathf.Abs(l.x) > 1.9f || Mathf.Abs(l.z) > 1.9f || l.y > 0f || l.y < -1.2f) return;
        var cc = p.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        p.position = new Vector3(p.position.x, g.pos.y + 0.06f, p.position.z);
        if (cc != null) cc.enabled = true;
    }

    // ------------------------------------------------------------------ blueprints

    private void LoadPlans()
    {
        Plans.Clear();
        foreach (var s in PlayerPrefs.GetString(PlansKey, "").Split('\n')) if (s.StartsWith(BuildCodec.BlueprintPrefix) && Plans.Count < MaxPlans) Plans.Add(s);
    }
    private void AddPlan(string code)
    {
        Plans.Remove(code); Plans.Insert(0, code);
        while (Plans.Count > MaxPlans) Plans.RemoveAt(Plans.Count - 1);
        PlanIndex = 0; planShown = -1;
        PlayerPrefs.SetString(PlansKey, string.Join("\n", Plans.ToArray())); PlayerPrefs.Save();   // the player's own library: kept across farms
    }

    public bool CopyBuilding(int uid)
    {
        var parts = Buildings.Instance.Site.Connected(uid);
        if (parts.Count > BuildSite.MaxBlueprint) { Say(BuildText.Reason("Too big for a blueprint (up to {0} parts)", BuildSite.MaxBlueprint.ToString())); return false; }
        string code = BuildCodec.ToCode(BuildCodec.Plan(parts));
        if (code.Length == 0) return false;
        AddPlan(code);
        GUIUtility.systemCopyBuffer = code;
        SetTool(Tool.Blueprint);
        Say(Loc.Raw("Blueprint saved. Its code is copied: send it to a friend") + " (" + parts.Count + ")");
        return true;
    }

    public bool ImportCode(string code)
    {
        var p = BuildCodec.FromCode(code);
        if (p == null) { Say(Loc.Raw("This blueprint code is not valid")); return false; }
        AddPlan((code ?? "").Trim());
        SetTool(Tool.Blueprint);
        Say(Loc.Raw("Blueprint added") + " (" + p.Count + ")");
        return true;
    }

    // ------------------------------------------------------------------ preview

    private Vector3 planAt;

    /// <summary>Update aim, preview and reason for a view ray (each frame; tests call it directly).</summary>
    public void Look(Vector3 origin, Vector3 dir)
    {
        var b = Buildings.Instance; var s = b.Site;
        bool ray = Physics.Raycast(origin, dir, out RaycastHit hit, Reach + 6f, Build.GroundMask | (1 << 7), QueryTriggerInteraction.Ignore);
        Vector3 at = ray && hit.distance <= Reach ? hit.point : origin + dir * 6f;
        Aimed = ray && hit.distance <= Reach ? b.At(hit.point) : null;
        bool placing = Current == Tool.Build || (Current == Tool.Move && movingUid != 0);
        if (placing)
        {
            Show(mark, false);
            BuildPiece moving = null;
            if (movingUid != 0 && !s.Pieces.TryGetValue(movingUid, out moving)) { movingUid = 0; return; }
            var def = moving != null ? moving.def : Part;
            if (def == null) return;
            Ghost = s.Aim(def, moving != null ? moving.kit : Kit, moving != null ? moving.tier : Material, origin, dir, at, Reach, Turn, Lift, Snapping, out snapped);
            var old = moving == null ? s.Replaceable(def, Ghost.pos, Ghost.yaw) : null;
            string why = s.BlockReason(Ghost, out string detail, moving != null ? moving.uid : old != null ? old.uid : 0);
            if (why == null && moving == null) { string miss = BuildWallet.Missing(BuildSite.Bill(def, Ghost.tier)); if (miss != null) { why = "Not enough: {0}"; detail = miss; } SetHint(miss != null ? BuildWallet.MissingItem(BuildSite.Bill(def, Ghost.tier)) : null); }
            else SetHint(null);
            Reason = why != null ? BuildText.Reason(why, detail) : "";
            string key = def.id + Ghost.kit + Ghost.tier + ":" + Mathf.RoundToInt(Ghost.ext * 4f);
            if (key != ghostKey)
            {
                ghostKey = key;
                var pm = BuildModels.Get(def, Ghost.kit, Ghost.tier, 15 & (def.type == PartClass.Foundation || def.type == PartClass.Slab ? 15 : 0), Ghost.ext);
                var leaf = def.use == "door" ? BuildModels.Leaf(def, Ghost.kit, Ghost.tier) : null;
                var l = new List<BuildPiece> { new BuildPiece { def = def } };
                if (leaf != null) l.Add(new BuildPiece { def = def, uid = 1, pos = new Vector3(-BuildModels.DoorHalf + 0.08f, 0.03f, 0f) });
                SetMesh(ref ghost, ref ghostMesh, BuildView.Single(l, x => x.uid == 1 ? leaf : pm, 0.004f), "Build preview");
            }
            ghost.transform.SetPositionAndRotation(Ghost.pos, Ghost.Rot);
            Paint(ghost, why == null ? (old != null ? 1 : 0) : 2);
            Show(ghost, true);
            return;
        }
        Ghost = null;
        if (Current == Tool.Blueprint) { LookPlan(s, at); return; }
        Show(ghost, false);
        Reason = ""; SetHint(null);
        if (Aimed == null) { Show(mark, false); return; }
        // the part (and what depends on it) you are about to change
        string mk = Current + ":" + Aimed.uid + ":" + Whole + ":" + s.Version;
        if (mk != markKey)
        {
            markKey = mk;
            var l = Current == Tool.Copy || Whole ? s.Connected(Aimed.uid) : Current == Tool.Remove ? s.WouldFall(Aimed.uid) : new List<BuildPiece>();
            if (!l.Contains(Aimed)) l.Add(Aimed);
            marked = l.Count;
            var rel = new List<BuildPiece>(); foreach (var p in l) { var c = p.Copy(); c.pos -= Aimed.pos; rel.Add(c); }
            SetMesh(ref mark, ref markMesh, BuildView.Single(rel, x => BuildView.MeshOf(null, x), 0.012f), "Build mark");
            mark.transform.SetPositionAndRotation(Aimed.pos, Quaternion.identity);
            Paint(mark, Current == Tool.Remove ? 2 : Current == Tool.Copy || Current == Tool.Move ? 0 : 1);
        }
        Show(mark, true);
    }
    private int marked;
    private bool allKeys;   // Shift (or left trigger on a gamepad) held: the full key list instead of the four main ones

    private void LookPlan(BuildSite s, Vector3 at)
    {
        Show(mark, false);
        if (Plans.Count == 0) { plan = laid = null; Show(ghost, false); Reason = ""; return; }
        if (planShown != PlanIndex)
        {
            planShown = PlanIndex; plan = BuildCodec.FromCode(Plans[PlanIndex]); laid = null; ghostKey = "plan"; planTimer = 0f;
            if (plan == null) { Show(ghost, false); return; }
            foreach (var p in plan) if (p.def.type == PartClass.Foundation) p.ext = 0.6f;
            SetMesh(ref ghost, ref ghostMesh, BuildView.Single(plan, x => BuildView.MeshOf(null, x)), "Build preview");
        }
        if (plan == null) return;
        planTimer -= Time.unscaledDeltaTime;
        if (planTimer <= 0f || laid == null)
        {   // a big plan is checked a few times a second, not each frame
            planTimer = 0.2f; planAt = new Vector3(Mathf.Round(at.x * 4f) / 4f, at.y, Mathf.Round(at.z * 4f) / 4f);
            laid = s.Lay(plan, planAt, Turn, Lift);
            float y = laid[0].pos.y - plan[0].pos.y;
            for (int i = 0; i < plan.Count; i++) if (plan[i].def.type == PartClass.Foundation) { y = laid[i].pos.y - plan[i].pos.y; break; }
            string why = s.CheckPlan(laid, out string detail);
            Reason = why != null ? BuildText.Reason(why, detail) : "";
            SetHint(why != null && why.StartsWith("Not enough") ? BuildWallet.MissingItem(BuildSite.PlanBill(laid)) : null);
            ghost.transform.SetPositionAndRotation(new Vector3(planAt.x, y, planAt.z), Quaternion.Euler(0f, Turn, 0f));
            Paint(ghost, why == null ? 0 : 2);
        }
        Show(ghost, true);
    }

    private static void SetMesh(ref GameObject go, ref Mesh mesh, Mesh now, string name)
    {
        if (go == null)
        {
            go = new GameObject(name) { layer = 2 };
            go.AddComponent<MeshFilter>();
            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        }
        if (mesh != null) Destroy(mesh);
        mesh = now;
        go.GetComponent<MeshFilter>().sharedMesh = now;
    }
    private static void Paint(GameObject go, int state) => go.GetComponent<MeshRenderer>().sharedMaterial = BuildMaterials.Ghost(state);

    // ------------------------------------------------------------------ panel

    private static bool TouchOn => TouchControls.Instance != null && TouchControls.Instance.Active;

    private void MakePanel()
    {
        canvas = MenuKit.Canvas("Build UI", transform, 57);
        var panel = MenuKit.Panel("Panel", canvas.transform, 1080f);
        panelRt = panel;
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0f);
        panel.anchoredPosition = new Vector2(0f, 18f);
        toolRow = Row(panel, 78f, r => { for (int i = 0; i < ToolNames.Length; i++) { int t = i; toolButtons.Add(Key(r, ToolNames[i], (i + 1) + " ", () => SetTool((Tool)t), ToolIcons[i])); } });
        text = MenuKit.Text(panel, UiTheme.Lead - 2f, UiTheme.Text);
        status = MenuKit.Text(panel, UiTheme.Body, UiTheme.Good, "Status");
        canvas.gameObject.SetActive(false);
    }

    private static RectTransform Row(Transform panel, float height, System.Action<RectTransform> fill)
    {
        var rt = MenuKit.Rect("Row", panel, typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        var h = rt.GetComponent<HorizontalLayoutGroup>();
        h.spacing = 8f; h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = true;
        rt.GetComponent<LayoutElement>().preferredHeight = height;
        fill(rt);
        return rt;
    }

    private static readonly string[] ToolIcons = { "poi_home", "arrow_right", "plus", "poi_workshop", "trash", "save", "journal" };   // the same pictures as the ring on a phone
    private readonly List<Image> toolIcons = new List<Image>();

    private Image Key(RectTransform row, string label, string prefix, System.Action act, string icon)
    {
        MenuKit.Button(row, label, act, out var bg);
        var pic = UiKit.IconImage(bg.transform, icon, 30f, UiTheme.TextDim);
        var pr = pic.rectTransform; pr.anchorMin = pr.anchorMax = pr.pivot = new Vector2(0.5f, 1f); pr.anchoredPosition = new Vector2(0f, -9f);
        toolIcons.Add(pic);
        var t = MenuKit.Text(bg.transform, UiTheme.Caption, UiTheme.Text, "Label");
        t.alignment = TextAlignmentOptions.Bottom; t.margin = new Vector4(4f, 0f, 4f, 7f); t.enableAutoSizing = true; t.fontSizeMin = 16f; t.fontSizeMax = UiTheme.Caption; t.textWrappingMode = TextWrappingModes.NoWrap;
        MenuKit.Stretch(t.rectTransform);
        labels.Add(t); labelKeys.Add(prefix + "|" + label);
        return bg;
    }

    private static string L(string key, string words) => Loc.Display("[" + key + "] " + Loc.Raw(words)) + "\n";
    /// <summary>Touch: the big button and the small ones (TouchControls); everything else is in its ring.</summary>
    private string TouchKeysNow()
    {
        if (!open) return null;
        return L("Enter", "Do it") + L("RightArrow", "Next") + L("R", "Turn") + L("Backspace", "Undo") + L("Esc", "Close");
    }
    /// <summary>The info card (TouchUi puts it above the thumbs).</summary>
    public RectTransform Panel => panelRt;

    private void Refresh()
    {
        if (text == null || !open) return;
        Show(toolRow.gameObject, !TouchOn);   // a phone picks the tool from the ring
        for (int i = 0; i < labels.Count; i++)
        {
            int c = labelKeys[i].IndexOf('|');
            Loc.ApplyFont(labels[i]);
            labels[i].text = Loc.Display((GameInput.UsingGamepad || TouchOn ? "" : labelKeys[i].Substring(0, c)) + Loc.Raw(labelKeys[i].Substring(c + 1)));
        }
        for (int i = 0; i < toolButtons.Count; i++) if (!MenuKit.RowStyle(toolButtons[i], i == (int)Current, false)) toolButtons[i].color = i == (int)Current ? MenuKit.RowSelected : MenuKit.RowColor;
        for (int i = 0; i < toolIcons.Count; i++) { bool on = i == (int)Current; toolIcons[i].color = on ? UiTheme.Ink : UiTheme.AccentHi; labels[i].color = on ? UiTheme.Ink : UiTheme.Text; }
        Loc.ApplyFont(text); Loc.ApplyFont(status);
        text.alignment = status.alignment = Loc.IsArabic ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft;
        text.text = PanelText();
        string line = StatusLine(out bool bad);
        status.color = bad ? UiTheme.Bad : UiTheme.Good;
        status.text = Loc.Display(line) + (bad && Hint.Length > 0 && Reason.Length > 0 ? "\n<size=88%><color=" + UiTheme.TextHex + ">" + Loc.Display(Hint) + "</color></size>" : "");
    }

    /// <summary>Why not / what will happen, one line (translated, not shaped).</summary>
    public string StatusLine(out bool bad)
    {
        bad = false;
        if (Time.unscaledTime < saidUntil && said.Length > 0) { bad = said == Reason; return said; }
        if (Reason.Length > 0) { bad = true; return Reason; }
        switch (Current)
        {
            case Tool.Build: return Ghost == null ? "" : Loc.Raw("Fits here");
            case Tool.Move: return Loc.Raw(movingUid != 0 ? "Choose the new place" : "Choose a part to move");
            case Tool.Remove: return Aimed == null ? Loc.Raw("Aim at something you built") : marked > 1 ? BuildText.Reason("{0} parts come down with it (materials are returned)", (marked - 1).ToString()) : Loc.Raw("Materials are returned");
            case Tool.Blueprint: return Plans.Count == 0 ? Loc.Raw("No blueprint yet: copy a building, or press V to paste a code") : Loc.Raw("Fits here");
            default: return Aimed == null ? Loc.Raw("Aim at something you built") : "";
        }
    }

    /// <summary>Part, material, price and keys (also read by tests).</summary>
    public string PanelText()
    {
        var sb = new StringBuilder(); var s = Buildings.Instance.Site;
        if (Current == Tool.Build && Part != null)
        {
            sb.Append(Loc.Display("<b><color=" + UiTheme.AccentHex + ">" + Part.Name + "</color></b>  ·  " + Loc.Raw(Part.cat) + (Part.Tiered ? "  ·  " + BuildData.TierName(Material) : "") + "  ·  " + Loc.Raw(BuildData.KitNames[Kit]) + (Snapping ? "" : "  ·  " + Loc.Raw("free placing"))));
            sb.Append('\n').Append(Loc.Display(BuildText.Bill(BuildSite.Bill(Part, Part.Tiered ? Material : 0)) + (Part.comfort > 0 ? "   ·   " + Loc.Raw("Comfort") + " +" + Part.comfort : "")));
        }
        else if (Current == Tool.Blueprint)
            sb.Append(Loc.Display(Plans.Count == 0 ? "" : Loc.Raw("Blueprint") + " " + (PlanIndex + 1) + "/" + Plans.Count + (plan != null ? "  ·  " + plan.Count + " " + Loc.Raw("parts") + "  ·  " + BuildText.Bill(BuildSite.PlanBill(plan)) : "")));
        else if (Aimed != null)
        {
            sb.Append(Loc.Display("<b>" + Aimed.def.Name + "</b>" + (Aimed.def.Tiered ? "  ·  " + BuildData.TierName(Aimed.tier) : "") + "  ·  " + Loc.Raw("Condition") + " " + Mathf.CeilToInt(Aimed.hp) + "%"));
            if (Current == Tool.Upgrade && Aimed.def.Tiered && Aimed.tier < BuildData.Tiers - 1) sb.Append('\n').Append(Loc.Display((Whole ? Loc.Raw("whole building") : Loc.Raw("one part")) + ": " + BuildData.TierName(Aimed.tier + 1) + (Whole ? "" : "  ·  " + BuildText.Bill(BuildSite.UpgradeBill(Aimed)))));
            if (Current == Tool.Repair) sb.Append('\n').Append(Loc.Display((Whole ? Loc.Raw("whole building") : Loc.Raw("one part")) + (Whole ? "" : ": " + BuildText.Bill(BuildSite.RepairBill(Aimed)))));
        }
        var h = BuildComfort.Home;
        sb.Append('\n').Append("<size=85%><color=" + UiTheme.DimHex + ">").Append(Loc.Display(Loc.Raw("Home") + ": " + Loc.Raw(h.Level) + " " + h.score + "/100" + Missing(h) + "   ·   " + s.Pieces.Count + " " + Loc.Raw("parts"))).Append("</color></size>");
        if (!TouchOn) sb.Append("\n<size=85%><color=" + UiTheme.DimHex + ">").Append(Loc.T(!allKeys ? (GameInput.UsingGamepad ? "A: do   X: turn   Y: material   LB / RB: part" : "Click: do   R: turn   Wheel: part   F: material   (hold Shift: all keys)") : GameInput.UsingGamepad
            ? "A: do   X: turn   Y: material   LB / RB: part   D-pad: tool, group   LT / RT: height   L3: undo   R3: snapping   B: close"
            : "Click: do   Right click: pick   Wheel: part   Shift + wheel, R: turn   F: material   Q: style   X: snapping   PgUp / PgDn: height   Backspace: undo   Esc: close")).Append("</color></size>");
        return sb.ToString();
    }

    /// <summary>The first thing that would make the home better.</summary>
    private static string Missing(BuildComfort.Report h)
    {
        string m = !h.bed && !h.seat ? "a bed or a majlis seat" : !h.roof ? "a roof" : !h.walls ? "walls all around" : !h.door ? "a door" : !h.light ? "a lamp" : !h.carpet ? "a carpet" : !h.seat ? "a majlis seat" : !h.coffee ? "a coffee hearth" : null;
        return m == null ? "" : "   ·   " + Loc.Raw("Better with") + ": " + Loc.Raw(m);
    }
}
