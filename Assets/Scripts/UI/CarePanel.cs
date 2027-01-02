using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// The touch screen of a smart greenhouse: the plant's face, the stars, one line with what to do next and five big icons.
/// Pressing an icon plays its action (seen in the house, CareView) and ends in a little burst of stars. Mouse, touch,
/// keyboard and gamepad. UIManager opens and closes it.
/// </summary>
public class CarePanel
{
    public static readonly string[] Names = { "Water", "Air", "Light", "Bees", "Plant care" };
    private static readonly string[] Next = { "Next: water the beds", "Next: open the roof windows", "Next: set the grow lights and shade", "Next: open the bumblebee box", "Next: treat the sick plant" };
    public static readonly float[] Seconds = { 0f, 3f, 2.5f, 5f, 4f };

    private readonly Canvas canvas;
    private readonly RectTransform root;
    private readonly TextMeshProUGUI titleEn, titleAr, nextLine, footer;
    private readonly Image face;
    private readonly Image[] stars = new Image[5], burst = new Image[8];
    private readonly Image[] plates = new Image[5], rings = new Image[5], marks = new Image[5], autoPlates = new Image[5];
    private readonly TextMeshProUGUI[] labels = new TextMeshProUGUI[5], autos = new TextMeshProUGUI[5];
    private readonly RectTransform[] cells = new RectTransform[5];
    private GreenhouseManager greenhouse;
    private int openedFrame, busy = -1;
    private float busyFrom, burstFrom = -10f, next;

    public bool IsOpen => greenhouse != null;
    public int Selected { get; private set; }
    public GreenhouseManager House => greenhouse;
    public bool OnAuto { get; private set; }
    public bool Busy => busy >= 0;

    public CarePanel(Transform host)
    {
        canvas = MenuKit.Canvas("Greenhouse Screen", host, 60);
        MenuKit.Backdrop(canvas.transform, 0.08f);   // the house stays in view: the action is the show
        root = Box(canvas.transform, "Screen", new Vector2(0f, -250f), new Vector2(1180f, 520f), UiTheme.GlassStrong);
        face = Box(root, "Face", new Vector2(0f, 190f), new Vector2(110f, 110f), Color.white).GetComponent<Image>();
        titleEn = Word(root, new Vector2(-330f, 205f), new Vector2(440f, 60f), 32f, TextAlignmentOptions.Left);
        titleAr = Word(root, new Vector2(330f, 205f), new Vector2(440f, 70f), 46f, TextAlignmentOptions.Right);
        for (int i = 0; i < 5; i++) stars[i] = Picture(root, "Star", new Vector2((i - 2) * 58f, 105f), 50f, CareArt.Star);
        nextLine = Word(root, new Vector2(0f, 50f), new Vector2(1100f, 56f), 34f, TextAlignmentOptions.Center);
        for (int i = 0; i < 5; i++)
        {
            int k = i;
            cells[i] = Box(root, Names[i], Vector2.zero, new Vector2(200f, 200f), new Color(0f, 0f, 0f, 0f));
            var b = MenuKit.Button(cells[i], "Do", () => { Selected = k; OnAuto = false; Press(k); }, out plates[i]);
            Place((RectTransform)b.transform, new Vector2(0f, 16f), new Vector2(190f, 168f));
            rings[i] = Picture(b.transform, "Ring", new Vector2(0f, 20f), 118f, CareArt.Disc);
            Picture(b.transform, "Icon", new Vector2(0f, 20f), 84f, CareArt.Icon((Care)i));
            marks[i] = Picture(b.transform, "Mark", new Vector2(70f, 60f), 40f, CareArt.Star);
            labels[i] = Word(b.transform, new Vector2(0f, -60f), new Vector2(186f, 40f), 28f, TextAlignmentOptions.Center);
            var a = MenuKit.Button(cells[i], "Auto", () => { Selected = k; OnAuto = true; Auto(k); }, out autoPlates[i]);
            Place((RectTransform)a.transform, new Vector2(0f, -96f), new Vector2(190f, 44f));
            autos[i] = Word(a.transform, Vector2.zero, new Vector2(188f, 42f), 22f, TextAlignmentOptions.Center);
            a.gameObject.SetActive(i != 0);   // water's own automation is the water kit
        }
        footer = Word(root, new Vector2(0f, -235f), new Vector2(1100f, 30f), 19f, TextAlignmentOptions.Center);
        for (int i = 0; i < burst.Length; i++) burst[i] = Picture(root, "Burst", Vector2.zero, 34f, CareArt.Star);
        canvas.gameObject.SetActive(false);
    }

    private static void Place(RectTransform rt, Vector2 at, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f); rt.anchoredPosition = at; rt.sizeDelta = size;
    }

    private static RectTransform Box(Transform parent, string name, Vector2 at, Vector2 size, Color c)
    {
        var rt = MenuKit.Rect(name, parent, typeof(Image)); Place(rt, at, size);
        var img = rt.GetComponent<Image>(); img.color = c; img.raycastTarget = c.a > 0.5f;
        return rt;
    }

    private static Image Picture(Transform parent, string name, Vector2 at, float size, Sprite s)
    {
        var img = Box(parent, name, at, new Vector2(size, size), Color.white).GetComponent<Image>();
        img.sprite = s; img.raycastTarget = false;
        return img;
    }

    private static TextMeshProUGUI Word(Transform parent, Vector2 at, Vector2 size, float font, TextAlignmentOptions align)
    {
        var t = MenuKit.Text(parent, font, UiTheme.Text); Place(t.rectTransform, at, size); t.alignment = align;
        t.enableAutoSizing = true; t.fontSizeMax = font; t.fontSizeMin = font * 0.55f;
        return t;
    }

    public void Open(GreenhouseManager gh)
    {
        if (greenhouse == null) UiSounds.Play("ui_open");
        greenhouse = gh; openedFrame = Time.frameCount; busy = -1; OnAuto = false;
        Selected = Mathf.Max(0, Needed());
        canvas.gameObject.SetActive(true);
        Refresh();
    }

    public void Close()
    {
        if (greenhouse != null) UiSounds.Play("ui_back");
        greenhouse = null;
        canvas.gameObject.SetActive(false);
    }

    /// <summary>The care that is missing (the airs and lights first, water when a bed is dry), or -1.</summary>
    public int Needed()
    {
        if (greenhouse == null) return -1;
        if (greenhouse.HealthyCount < greenhouse.Cropbeds.Count) return 0;
        if (VentsWrong) return (int)Care.Air;
        for (int i = 1; i <= 5; i++) if (!greenhouse.Good((Care)(i % 5))) return i % 5;
        return -1;
    }

    public void Press(int i)
    {
        if (greenhouse == null || Busy || UIManager.Instance == null) return;
        var c = (Care)i;
        if (c == Care.Water) { UIManager.Instance.ShowWaterUI(greenhouse.Water); return; }   // water has a page of its own
        bool had = greenhouse.Good(c), shut = Shut;
        string why = greenhouse.Press(c);
        if (why != null) { UiSounds.Play("ui_error"); UIManager.Instance.ShowAlertMessage(Loc.T(why)); return; }
        UiSounds.Play("ui_click");
        busy = i; busyFrom = Time.unscaledTime;
        var view = greenhouse.GetComponent<CareView>(); if (view != null) view.Play(c);
        UIManager.Instance.ShowAlertMessage(Shut != shut ? FinText.T(Shut ? "Vents closed - the greenhouse is sealed" : "Vents open") : Loc.T(c == Care.Air ? "The windows swing open" : c == Care.Light ? "Grow lights and shade are set" : c == Care.Bees ? "The bumblebees fly to the flowers"
            : view != null && view.Ladybirds ? "Ladybirds set loose on the pests" : "Soap spray on the sick leaves"));
        Refresh();
    }

    private bool Shut => EventDirector.Instance != null && EventDirector.Instance.IsClosed(greenhouse);
    /// <summary>The windows are the wrong way round for the weather: open before a storm, or still shut after it.</summary>
    private bool VentsWrong => EventDirector.Instance != null && EventDirector.Instance.StormSoon != Shut;

    public void Auto(int i)
    {
        if (greenhouse == null || i == 0) return;
        string why = greenhouse.Press((Care)i, true);
        UiSounds.Play(why == null ? "ui_click" : "ui_error");
        if (why != null && UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(Loc.T(why));
        Refresh();
    }

    public void Refresh()
    {
        if (!IsOpen) return;
        var gh = greenhouse; int have = gh.Stars, need = Needed();
        titleEn.text = "Smart house"; titleAr.text = Loc.Arabic("Smart house");
        for (int i = 0; i < 5; i++) stars[i].color = i < have ? new Color(1f, 0.8f, 0.2f) : new Color(1f, 1f, 1f, 0.16f);
        face.sprite = CareArt.Face(have >= 3 && gh.HealthyCount == gh.Cropbeds.Count);
        nextLine.text = Loc.T(need < 0 ? "All five stars, the plants are happy" : need == (int)Care.Air && VentsWrong ? (Shut ? "The storm has passed: press Air to open the windows" : "A dust storm is coming: press Air to close the windows") : Next[need]);
        footer.text = Application.isMobilePlatform ? "" : Loc.T("[Enter] Do   Left / Right: choose   Down: Auto   [Esc] Close");
        for (int i = 0; i < 5; i++)
        {
            var c = (Care)i; bool good = gh.Good(c), sel = i == Selected;
            cells[i].anchoredPosition = new Vector2((Loc.IsArabic ? 2 - i : i - 2) * 220f, -90f);
            MenuKit.RowStyle(plates[i], sel && !OnAuto, GameSettings.HighContrast);
            rings[i].color = good ? new Color(0.2f, 0.62f, 0.36f) : i == need ? new Color(0.86f, 0.52f, 0.16f) : new Color(0.3f, 0.36f, 0.34f);
            marks[i].color = good ? new Color(1f, 0.8f, 0.2f) : new Color(1f, 1f, 1f, 0.16f);
            labels[i].text = Loc.T(Names[i]);
            if (i == 0) continue;
            bool auto = gh.Sim.Auto(c);
            MenuKit.ButtonStyle(autoPlates[i], autos[i], sel && OnAuto, !auto);
            autos[i].text = auto ? Loc.T("Auto is on") : Loc.T("Auto {0}", WaterPanel.Money(CareSim.AutoPrice));
        }
    }

    public void Tick()
    {
        if (!IsOpen) return;
        float now = Time.unscaledTime;
        if (busy >= 0)
        {
            float t = (now - busyFrom) / Seconds[busy];
            cells[busy].localScale = Vector3.one * (1f + 0.08f * Mathf.Abs(Mathf.Sin(t * Mathf.PI * 4f)));
            if (t >= 1f) { cells[busy].localScale = Vector3.one; burstFrom = now; UiSounds.Play("ui_open"); burst[0].rectTransform.anchoredPosition = cells[busy].anchoredPosition; busy = -1; Refresh(); }
        }
        float b = (now - burstFrom) / 0.7f; Vector2 from = cells[Selected].anchoredPosition;
        for (int i = 0; i < burst.Length; i++)
        {
            float a = i * Mathf.PI * 2f / burst.Length;
            burst[i].rectTransform.anchoredPosition = from + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (40f + 150f * b);
            burst[i].color = new Color(1f, 0.85f, 0.3f, b >= 0f && b < 1f ? 1f - b : 0f);
        }
        if (now >= next) { next = now + 0.25f; Refresh(); }
        if (Time.frameCount == openedFrame || GameMenu.IsOpen) return;
        int h = MenuNav.Horizontal() * (Loc.IsArabic ? -1 : 1), v = MenuNav.Vertical();
        if (h != 0) { Selected = (Selected + h + 5) % 5; if (Selected == 0) OnAuto = false; UiSounds.Play("ui_move"); Refresh(); }
        if (v != 0 && Selected != 0) { OnAuto = v > 0; UiSounds.Play("ui_move"); Refresh(); }
        if (MenuNav.Confirm()) { if (OnAuto) Auto(Selected); else Press(Selected); }
    }
}
