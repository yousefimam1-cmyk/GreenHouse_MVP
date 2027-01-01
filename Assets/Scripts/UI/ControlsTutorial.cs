using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "Mazraa Academy" - the controls, one short step at a time in the goal card's place: the action with its real key caps,
/// nothing else. A step ticks off by itself when the player does it (also when it was done before its turn), and a step
/// nobody does moves on after StepSeconds, so the card is never in the way for minutes. The tractor steps wait, hidden,
/// until the player gets in. A medal by time at the end, 150 SAR and a collection book entry (first time only).
/// Starts by itself the first time the farm is played (after the main menu closes) and from the menu
/// ("Controls tutorial"). [Enter] / D-pad right skips a step, [Backspace] / D-pad down closes.
/// </summary>
[MazraaSystem(66)]
public class ControlsTutorial : MonoBehaviour
{
    public const string SeenKey = "mazraa.academy.seen";
    public const string DoneKey = "mazraa.academy.done";
    public static int Reward => Prices.Reward(150);

    public enum StepId { Look, Walk, Sprint, Jump, View, Map, Interact, EnterVehicle, Drive, Brake, ExitVehicle }

    public static ControlsTutorial Instance { get; private set; }

    private const string GoldHex = "#FAC240", MintHex = "#9BE07A";
    /// <summary>A step nobody does moves on after this long.</summary>
    public const float StepSeconds = 14f;

    // English Loc keys. [X] tokens become the current device's key / button through Glyphs.Apply.
    private static readonly string[] Titles =
    {
        "Look around", "Walk", "Sprint", "Jump", "Switch camera", "Open the map", "Interact",
        "Get in the tractor", "Drive", "Brake", "Get out",
    };
    // only where the key alone does not say it
    private static readonly string[] Hints =
    {
        null, null, null, null, null, null, "Look at the well or a crop bed", "Walk to the tractor", null, null, null,
    };
    private static readonly string[] Cheers = { "Mashallah!", "Yalla, well done!", "Nice one!", "Like a pro!", "Ya salam!" };

    public bool Running { get; private set; }
    public StepId Step { get; private set; }
    public float Progress { get; private set; }   // 0..1 for the current step
    public float Elapsed { get; private set; }
    public int StepCount => hasVehicle ? Titles.Length : (int)StepId.EnterVehicle;

    private Canvas canvas;
    private RectTransform card, barFill;
    private TextMeshProUGUI header, body;
    private KeyPrompt action, footer;
    private StarterAssets.StarterAssetsInputs inputs;
    private Vector3 lastPos;
    private bool hasPos, hasVehicle, wasThird, stepDone;
    private float doneAt = -1f, lookSum, autoCheck = 2f, refreshTimer;
    private int shownPercent = -1, cheer, seen;
    private float idle;
    private Vehicle tractor;
    private bool finished, paid;
    /// <summary>Waiting, hidden, for the player to get in a vehicle.</summary>
    public bool Resting { get; private set; }
    /// <summary>The card is on screen now.</summary>
    public bool Showing => Running && canvas != null && canvas.gameObject.activeSelf && canvas.enabled;
    private string medal;

    private void Awake() { Instance = this; GameEvents.NewGameStarted += OnNewGame; }
    private void OnDestroy() { GameEvents.NewGameStarted -= OnNewGame; if (Instance == this) Instance = null; }

    /// <summary>Closed or finished: it never comes back by itself until a new farm is started. Kept on this computer and not only in
    /// the save: a career slot is written before the tutorial begins, so loading that slot brought the tutorial back.</summary>
    public const string ClosedKey = "mazraa.academy.closed";
    private static bool Closed { get => PlayerPrefs.GetInt(ClosedKey, 0) != 0; set => PlayerPrefs.SetInt(ClosedKey, value ? 1 : 0); }
    private void OnNewGame() { if (Running) Stop(); Closed = false; SaveData.DeleteKey(SeenKey); }

    private void Start() => Build();

    // ------------------------------------------------------------------ UI

    private void Build()
    {
        canvas = MenuKit.Canvas("Mazraa Academy UI", transform, 46);
        card = MenuKit.Panel("Academy Card", canvas.transform, GameHUD.ColumnWidth);
        card.GetComponent<Image>().raycastTarget = false;
        card.GetComponent<VerticalLayoutGroup>().spacing = UiTheme.S2;
        header = MenuKit.Text(card, UiTheme.Small, UiTheme.TextDim, "Header");
        action = KeyPrompt.Create(card, UiTheme.Lead, "Action");
        body = MenuKit.Text(card, UiTheme.Small, UiTheme.TextDim, "Body");
        var bar = MenuKit.Rect("Bar", card, typeof(Image), typeof(LayoutElement));
        bar.GetComponent<LayoutElement>().preferredHeight = 8f;
        Bar(bar.GetComponent<Image>(), "bar_track", UiTheme.Track, Color.white);
        barFill = MenuKit.Rect("Fill", bar, typeof(Image));
        Bar(barFill.GetComponent<Image>(), "bar_fill_white", UiTheme.Accent, UiTheme.Accent);
        barFill.anchorMin = Vector2.zero; barFill.anchorMax = new Vector2(0f, 1f);
        barFill.offsetMin = barFill.offsetMax = Vector2.zero;
        footer = KeyPrompt.Create(card, UiTheme.Body, "Footer");
        canvas.gameObject.SetActive(false);
    }

    private static void Bar(Image img, string sprite, Color flat, Color tint)
    {
        img.raycastTarget = false;
        if (!UiKit.Sliced(img, sprite, tint)) img.color = flat;
        img.pixelsPerUnitMultiplier = 4f;
    }

    // ------------------------------------------------------------------ flow

    /// <summary>Start (or restart) from the first step.</summary>
    public void Begin()
    {
        if (canvas == null) Build();
        Running = true;
        finished = false;
        medal = null;
        Elapsed = 0f;
        seen = 0;
        Resting = false;
        tractor = FindAnyObjectByType<Tractor>();
        hasVehicle = tractor != null || FindAnyObjectByType<Vehicle>() != null;
        if (tractor == null) tractor = FindAnyObjectByType<Vehicle>();
        SaveData.SetInt(SeenKey, 1);
        canvas.gameObject.SetActive(true);
        GameHUD.StepCard = card;
        GoTo(StepId.Look);
        if (TutorialOverlay.Instance != null && TutorialOverlay.Instance.Running) TutorialOverlay.Instance.Stop();
    }

    /// <summary>Close for good on this farm (the seen mark is written again: a new farm wipes the save after the first one).</summary>
    public void Stop()
    {
        Running = false;
        Closed = true;
        SaveData.SetInt(SeenKey, 1);
        finished = Resting = false;
        doneAt = -1f;
        if (canvas != null) canvas.gameObject.SetActive(false);
    }

    /// <summary>Skip the current step (counts as done, no medal speed bonus lost).</summary>
    public void Skip() { if (Running && !finished) Complete(); }

    private void GoTo(StepId s)
    {
        Step = s;
        idle = 0f;
        Progress = 0f;
        stepDone = false;
        doneAt = -1f;
        lookSum = 0f;
        hasPos = false;
        wasThird = ThirdPersonView.Instance != null && ThirdPersonView.Instance.IsThirdPerson;
        Refresh();
        UiTween.Pop(card, 0.04f, 0.2f);
    }

    private void Complete()
    {
        if (stepDone) return;
        stepDone = true;
        Progress = 1f;
        cheer = (cheer + 1) % Cheers.Length;
        doneAt = Time.unscaledTime + 0.7f;
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX();
        Refresh();
    }

    private void Advance()
    {
        int next = (int)Step + 1;
        while (next < StepCount && (seen & (1 << next)) != 0) next++;   // done before its turn: no need to teach it
        if (next >= StepCount) { Finish(); return; }
        GoTo((StepId)next);
    }

    private void Finish()
    {
        finished = true;
        medal = Elapsed < 120f ? "Gold" : Elapsed < 240f ? "Silver" : "Bronze";
        bool first = SaveData.GetInt(DoneKey, 0) == 0;
        paid = first;
        if (first)
        {
            SaveData.SetInt(DoneKey, 1);
            if (EconomyManager.Instance != null) { using (Ledger.As(Ledger.Rewards)) EconomyManager.Instance.AddMoney(Reward); }
            CollectionBook.Record("feats", "Mazraa Academy");
        }
        SaveData.Save();
        doneAt = Time.unscaledTime + 4f;
        if (AudioManager.Instance != null) AudioManager.Instance.PlayHarvest();
        Refresh();
    }

    // ------------------------------------------------------------------ per frame

    private void Update()
    {
        if (!Running)
        {
            AutoStart();
            return;
        }
        if (canvas == null) return;
        bool map = Minimap.Instance != null && Minimap.Instance.FullOpen;   // the card lies on the places list: over the map only while the map is the lesson
        bool blocked = Time.timeScale == 0f || GameMenu.IsOpen || (map ? Step != StepId.Map : UIManager.Instance != null && UIManager.Instance.IsUIOpened);
        canvas.enabled = !blocked;
        if (blocked) return;

        if (finished)
        {
            if (Time.unscaledTime >= doneAt || MenuNav.TutorialClose() || MenuNav.TutorialNext()) Stop();
            return;
        }
        Notice();
        if (Resting)
        {
            if (Vehicle.Current == null) return;
            Resting = false;
            canvas.gameObject.SetActive(true);
            Complete();
            return;
        }
        Elapsed += Time.unscaledDeltaTime;
        if (MenuNav.TutorialClose()) { Stop(); return; }
        if (MenuNav.TutorialNext()) Skip();

        if (stepDone) { if (Time.unscaledTime >= doneAt) Advance(); }
        else
        {
            Track();
            idle += Time.unscaledDeltaTime;
            if (!stepDone && idle >= StepSeconds)
            {
                if (Step == StepId.EnterVehicle) { Resting = true; canvas.gameObject.SetActive(false); return; }
                Advance();
                return;
            }
        }
        if ((int)(Progress * 20f) != shownPercent) Refresh();
    }

    /// <summary>Keys used before their step came up: those steps are left out.</summary>
    private void Notice()
    {
        var inp = Inputs();
        if (inp != null && inp.sprint && inp.move.x * inp.move.x + inp.move.y * inp.move.y > 0.01f) Seen(StepId.Sprint);
        if (inp != null && inp.jump) Seen(StepId.Jump);
        if (GameInput.Pressed(GameAction.View)) Seen(StepId.View);
        if (GameInput.Pressed(GameAction.Map)) Seen(StepId.Map);
        if (InteractionController.HasTarget && GameInput.Pressed(GameAction.Interact)) Seen(StepId.Interact);
        if (Vehicle.Current != null) Seen(StepId.EnterVehicle);
    }

    private void Seen(StepId s) { if (s > Step) seen |= 1 << (int)s; }

    // Starts once, the first time the player is on the farm with nothing else open.
    private void AutoStart()
    {
        autoCheck -= Time.unscaledDeltaTime;
        if (autoCheck > 0f) return;
        autoCheck = 1f;
        if (Closed || SaveData.GetInt(SeenKey, 0) != 0 || SaveData.InSession || !GameSettings.Tutorials) return;   // Settings > Game > Tutorials
        if (Time.timeScale == 0f || GameMenu.IsOpen || (UIManager.Instance != null && UIManager.Instance.IsUIOpened)) return;
        if (Player() == null) return;
        Begin();
    }

    private StarterAssets.StarterAssetsInputs Inputs()
    {
        if (inputs == null) inputs = FindAnyObjectByType<StarterAssets.StarterAssetsInputs>();
        return inputs;
    }

    private static Transform Player() => CozyFx.Player;

    private void Track()
    {
        var inp = Inputs();
        switch (Step)
        {
            case StepId.Look:
                if (inp != null) lookSum += Mathf.Sqrt(inp.look.x * inp.look.x + inp.look.y * inp.look.y);
                Progress = Mathf.Clamp01(lookSum / 400f);
                if (Progress >= 1f) Complete();
                break;
            case StepId.Walk:
                Distance(Player(), 10f);
                break;
            case StepId.Sprint:
                if (inp != null && inp.sprint && (inp.move.x * inp.move.x + inp.move.y * inp.move.y) > 0.01f) Progress += Time.unscaledDeltaTime / 1.5f;
                if (Progress >= 1f) Complete();
                break;
            case StepId.Jump:
                if (inp != null && inp.jump) Complete();
                break;
            case StepId.View:
                bool third = ThirdPersonView.Instance != null && ThirdPersonView.Instance.IsThirdPerson;
                if (third != wasThird || ThirdPersonView.Instance == null) Complete();
                break;
            case StepId.Map:
                if (GameInput.Pressed(GameAction.Map)) { Progress += 0.5f; if (Progress >= 1f) Complete(); }
                break;
            case StepId.Interact:
                if (GameInput.Pressed(GameAction.Interact)) Complete();   // any press shows the key is known
                break;
            case StepId.EnterVehicle:
                if (Vehicle.Current != null) Complete();
                break;
            case StepId.Drive:
                if (Vehicle.Current == null) { hasPos = false; break; }
                Distance(Vehicle.Current.transform, 25f);
                break;
            case StepId.Brake:
                if (Vehicle.Current == null || GameInput.Pressed(GameAction.Brake)) Complete();
                break;
            case StepId.ExitVehicle:
                if (Vehicle.Current == null) Complete();
                break;
        }
    }

    private void Distance(Transform t, float metres)
    {
        if (t == null) return;
        Vector3 p = t.position;
        if (!hasPos) { lastPos = p; hasPos = true; return; }
        Vector3 d = p - lastPos; d.y = 0f;
        float step = d.magnitude;
        if (step < 5f) Progress += step / metres;     // ignore teleports (respawn, vehicle reset)
        lastPos = p;
        if (Progress >= 1f) Complete();
    }

    // ------------------------------------------------------------------ text

    private static string Cap(string key) => "[" + key + "]";

    /// <summary>Key tokens of the step for the device in use ("[W] [A] [S] [D]"); KeyPrompt draws them as caps.</summary>
    public string Keys()
    {
        if (TouchInput.Active) return "";   // the buttons are on the screen
        bool pad = GameInput.UsingGamepad;
        switch (Step)
        {
            case StepId.Look: return Cap(pad ? "R" : Loc.T("Mouse"));
            case StepId.Walk: return pad ? Cap("L") : Cap("W") + Cap("A") + Cap("S") + Cap("D");
            case StepId.Sprint: return pad ? Cap("L3") : Cap("Shift") + Cap("W");
            case StepId.Jump: return Cap(pad ? Glyphs.PadLabel(Glyphs.Pad.South) : "Space");
            case StepId.View: return Cap(Glyphs.For(GameAction.View));
            case StepId.Map: return Cap(Glyphs.For(GameAction.Map));
            case StepId.Interact:
            case StepId.EnterVehicle:
            case StepId.ExitVehicle: return Cap(Glyphs.For(GameAction.Interact));
            case StepId.Drive: return pad ? Cap("L") + Cap("RT") : Cap("W") + Cap("A") + Cap("S") + Cap("D");
            case StepId.Brake: return Cap(Glyphs.For(GameAction.Brake));
            default: return "";
        }
    }

    public string HeaderText() => UiKit.Eyebrow(Loc.T("Controls")) + "  <size=80%>" + ((int)Step + 1) + "/" + StepCount + "</size>";

    /// <summary>The step in words with its key tokens, in screen order (Arabic: keys on the left of the words).</summary>
    public string ActionText()
    {
        if (finished) return Loc.T(medal + " medal");
        string title = Loc.T(Titles[(int)Step]);
        return Loc.IsArabic ? Keys() + " " + title : title + " " + Keys();
    }

    /// <summary>The small line under the action ("" when the keys say it all).</summary>
    public string BodyText()
    {
        if (finished) return paid ? "<color=" + GoldHex + ">" + Loc.T("+{0} SAR", Reward) + "</color>" : "";
        if (stepDone) return "<color=" + MintHex + "><b>" + Loc.T(Cheers[cheer]) + "</b></color>";
        string hint = Hints[(int)Step];
        return hint == null ? "" : Loc.T(hint);
    }

    private void Refresh()
    {
        if (!Running || header == null) return;
        shownPercent = (int)(Progress * 20f);
        bool rtl = Loc.IsArabic;
        var align = rtl ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft;
        var side = rtl ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(rtl ? 0f : 1f, 1f);
        card.anchoredPosition = new Vector2(rtl ? GameHUD.Edge : -GameHUD.Edge, card.anchoredPosition.y);   // y: GameHUD stacks it under the clock
        Loc.ApplyFont(header); Loc.ApplyFont(body);
        header.alignment = body.alignment = align;
        header.gameObject.SetActive(false);   // the bar says how far it is
        action.Set(ActionText(), side);
        string b = BodyText();
        body.gameObject.SetActive(b != "");
        body.text = b;
        footer.gameObject.SetActive(!finished && !TouchInput.Active);   // on a phone the yellow button goes on; there are no keys to name
        footer.Set(GameInput.UsingGamepad ? Loc.T("[D-pad right] Skip") : Loc.T("[Enter] Skip"), side);
        float p = finished ? 1f : Mathf.Clamp01(((int)Step + Progress) / StepCount);
        barFill.anchorMin = new Vector2(rtl ? 1f - p : 0f, 0f); barFill.anchorMax = new Vector2(rtl ? 1f : p, 1f);
    }

    private int glyphVersion = -1;
    private void LateUpdate() { if (Running && glyphVersion != GameInput.Version) { glyphVersion = GameInput.Version; Refresh(); } }
}
