using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "Your first day": a small checklist on the side of the screen for a new story farm that shows the whole first-day
/// loop at once (water, greenhouse, harvest, sell, see the next morning), while the mission panel shows one task at a
/// time. It shows for a moment at the start and after every tick, then steps aside. Steps tick by themselves from the game's events and are saved. It hides behind menus, panels, tutorials and
/// cutscenes, goes away when all five are done (or after day 3) and follows Settings > Game > Tutorials.
/// It takes no input and never blocks anything.
/// </summary>
[MazraaSystem(70)]
public class FirstDayGuide : MonoBehaviour
{
    public const string MaskKey = "mazraa.firstday.mask", DoneKey = "mazraa.firstday.done";
    public const int StepCount = 5;
    public enum StepId { Well, Tune, Harvest, Sell, Morning }

    // English Loc keys (Arabic in Resources/Data/Loc/9b_ux.json)
    private static readonly string[] Labels =
    {
        "Start the well", "Tune a greenhouse (2 modules)", "Harvest a ripe bed", "Sell a load at the market", "See the next morning",
    };

    public static FirstDayGuide Instance { get; private set; }
    public int Mask { get; private set; }
    public bool Finished { get; private set; }
    /// <summary>The card is on screen now.</summary>
    public bool Shown => canvas != null && shown;
    public int DoneCount { get { int n = 0; for (int i = 0; i < StepCount; i++) if (IsDone((StepId)i)) n++; return n; } }

    private Canvas canvas;
    private RectTransform panel;
    private TextMeshProUGUI title;
    private readonly TextMeshProUGUI[] rows = new TextMeshProUGUI[StepCount];
    private readonly Image[] ticks = new Image[StepCount];
    private int tuned;
    private float pollTimer, hideAt = -1f;
    /// <summary>Seconds the card still stays (counts only while nothing else is in the way).</summary>
    public float Glimpse { get; private set; } = FirstGlimpse;
    public const float FirstGlimpse = 9f, TickGlimpse = 4f;

    private void Awake() => Instance = this;
    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void OnEnable()
    {
        GameEvents.WellStarted += OnWell;
        GameEvents.ModuleOptimized += OnTuned;
        GameEvents.Harvested += OnHarvested;
        GameEvents.Delivered += OnDelivered;
        GameEvents.NewGameStarted += OnNewGame;
        WorldClock.DayStarted += OnDay;
        Loc.OnLanguageChanged += Refresh;
    }

    private void OnDisable()
    {
        GameEvents.WellStarted -= OnWell;
        GameEvents.ModuleOptimized -= OnTuned;
        GameEvents.Harvested -= OnHarvested;
        GameEvents.Delivered -= OnDelivered;
        GameEvents.NewGameStarted -= OnNewGame;
        WorldClock.DayStarted -= OnDay;
        Loc.OnLanguageChanged -= Refresh;
    }

    private void Start()
    {
        Mask = SaveData.GetInt(MaskKey, 0);
        Finished = SaveData.GetInt(DoneKey, 0) == 1;
        // an old farm loaded for the first time with this version: no first-day help
        if (WorldClock.Instance != null && WorldClock.Instance.Day > 3) Finished = true;
    }

    public bool IsDone(StepId s) => (Mask & (1 << (int)s)) != 0;

    private void OnWell(WellController w) => Complete(StepId.Well);
    private void OnTuned(GreenhouseManager g, ModuleType t) { if (++tuned >= 2) Complete(StepId.Tune); }
    private void OnHarvested(Cropbed b, float kg) => Complete(StepId.Harvest);
    private void OnDelivered(float kg, int money) => Complete(StepId.Sell);
    private void OnDay(int day)
    {
        if (day >= 2) Complete(StepId.Morning);
        if (day > 3 && !Finished) Finish(false);   // an old farm: stop offering first-day help
    }
    private void OnNewGame() { Mask = 0; tuned = 0; Finished = false; hideAt = -1f; Glimpse = FirstGlimpse; Refresh(); }

    /// <summary>Tick a step (events call this; a step can only be ticked once).</summary>
    public void Complete(StepId s)
    {
        if (Finished || IsDone(s) || SaveData.InSession) return;
        Mask |= 1 << (int)s;
        SaveData.SetInt(MaskKey, Mask);
        Glimpse = Mathf.Max(Glimpse, TickGlimpse);
        Refresh();
        if (Shown)
        {
            if (rows[(int)s] != null) UiTween.Pop(rows[(int)s].transform, 0.05f, 0.3f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX();
        }
        if (DoneCount >= StepCount) Finish(true);
    }

    private void Finish(bool celebrate)
    {
        Finished = true;
        SaveData.SetInt(DoneKey, 1); SaveData.Save();
        if (celebrate)
        {
            hideAt = Time.unscaledTime + 4f;   // leave the five ticks on screen for a moment
            if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(UiText.T("First day done - the farm is yours"));
        }
        else SetShown(false);
    }

    /// <summary>The guide wants to be on screen (a new story farm with tutorials on, nothing else in the way).</summary>
    public bool WantsToShow()
    {
        bool panel = GameMenu.IsOpen || (UIManager.Instance != null && UIManager.Instance.IsUIOpened);
        if (hideAt > 0f) return Time.unscaledTime < hideAt && !panel;
        if (Glimpse <= 0f) return false;
        if (Finished || !GameSettings.Tutorials || !GameModes.HasStory || SaveData.InSession) return false;
        if (SaveData.GetInt("mazraa.introSeen", 0) != 1) return false;   // after the story card / arrival
        if (GameMenu.IsOpen || LoadingScreen.Visible || CutsceneDirector.Busy || Time.timeScale == 0f) return false;
        if (UIManager.Instance != null && UIManager.Instance.IsUIOpened) return false;
        if (ControlsTutorial.Instance != null && ControlsTutorial.Instance.Showing) return false;
        if (TutorialOverlay.Instance != null && TutorialOverlay.Instance.Running) return false;
        return true;
    }

    private WellController well;
    private void Update()
    {
        pollTimer -= Time.unscaledDeltaTime;
        if (pollTimer > 0f) return;
        pollTimer = 0.25f;
        if (hideAt > 0f && Time.unscaledTime >= hideAt) hideAt = -1f;
        // things that were already true when the farm loaded (well running, a greenhouse already healthy)
        if (!Finished && !IsDone(StepId.Well))
        {
            if (well == null) well = FindAnyObjectByType<WellController>();
            var w = well;
            if (w != null && w.IsRunning) Complete(StepId.Well);
        }
        bool want = WantsToShow();
        if (want && hideAt < 0f) Glimpse -= 0.25f;
        SetShown(want);
    }

    private bool shown; private CanvasGroup fade;
    private void SetShown(bool on)
    {
        if (on && canvas == null) Build();
        if (canvas == null || shown == on) return;
        shown = on;
        if (fade == null) fade = canvas.gameObject.AddComponent<CanvasGroup>();
        if (!on && !GameMenu.IsOpen && (UIManager.Instance == null || !UIManager.Instance.IsUIOpened))
        {   // its time is up: fade out (it was cut off in one frame, a visible pop in the clips)
            UiTween.Fade(fade, 0f, 0.35f, () => { if (!shown && canvas != null) canvas.gameObject.SetActive(false); });
            return;
        }
        fade.alpha = 1f;
        UiTween.Fade(fade, 1f, 0.01f);   // ends a fade-out that is still running
        canvas.gameObject.SetActive(on);
        if (on) { Refresh(); UiTween.SlideIn(panel, new Vector2(Loc.IsArabic ? 40f : -40f, 0f)); }
    }

    private void Build()
    {
        canvas = MenuKit.Canvas("First Day UI", transform, 44);
        panel = MenuKit.Panel("First Day", canvas.transform, 440);
        var img = panel.GetComponent<Image>();
        if (img != null) { img.raycastTarget = false; if (!UiKit.Enabled) img.color = UiTheme.Glass; }
        title = MenuKit.Text(panel, UiTheme.Body, UiTheme.Text, "Title");
        for (int i = 0; i < StepCount; i++)
        {
            rows[i] = MenuKit.Text(panel, UiTheme.Small, UiTheme.Text, "Step " + (i + 1));
            var trt = MenuKit.Rect("Tick", rows[i].transform, typeof(Image));
            trt.sizeDelta = new Vector2(14f, 14f);
            ticks[i] = trt.GetComponent<Image>();
            ticks[i].raycastTarget = false;
        }
        canvas.gameObject.SetActive(false);
    }

    /// <summary>Row text of a step in the current language (unshaped; tests).</summary>
    public static string Label(StepId s) => UiText.Raw(Labels[(int)s]);

    private void Refresh()
    {
        if (canvas == null) return;
        bool rtl = Loc.IsArabic;
        // opposite the clock / status column (which is on the right in English and on the left in Arabic)
        float x = rtl ? 1f : 0f;
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(x, 0.56f);
        panel.anchoredPosition = new Vector2(rtl ? -(UiTheme.Margin - UiTheme.ShadowInset) : UiTheme.Margin - UiTheme.ShadowInset, 0f);
        Loc.ApplyFont(title);
        title.alignment = rtl ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft;
        title.text = UiKit.Eyebrow(UiText.T("Your first day")) + "  <size=80%><color=" + UiTheme.MutedHex + ">" + DoneCount + "/" + StepCount + "</color></size>";
        bool currentFound = false;
        for (int i = 0; i < StepCount; i++)
        {
            bool done = IsDone((StepId)i), current = !done && !currentFound;
            if (current) currentFound = true;
            var t = rows[i];
            Loc.ApplyFont(t);
            t.alignment = rtl ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft;
            t.margin = rtl ? new Vector4(0f, 0f, 26f, 0f) : new Vector4(26f, 0f, 0f, 0f);   // room for the tick
            t.color = done ? UiTheme.TextMuted : current ? UiTheme.Text : UiTheme.TextDim;
            t.text = (current ? "<b>" : "") + UiText.T(Labels[i]) + (current ? "</b>" : "");
            var trt = (RectTransform)ticks[i].transform;
            trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(rtl ? 1f : 0f, 0.5f);
            trt.anchoredPosition = Vector2.zero;
            ticks[i].color = done ? UiTheme.Good : current ? UiTheme.Accent : UiTheme.Stroke;
        }
    }
}
