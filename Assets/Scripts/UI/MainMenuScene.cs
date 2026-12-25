using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Front-end presentation in the style of modern farming sims (Mazraa's own look: palm green, sand and gold, Tajawal):
/// a slow cinematic camera circling the farm behind every front-end screen, and per screen (GameMenu.Front):
///  - Title: the big MAZRAA logo in the middle, "Press any key / A to start", studio and version at the bottom.
///  - Main menu, Career, new-farm wizard: the logo top-left over the menu column, the moving farm beside it, nothing else.
///  - Multiplayer: a small card (your name, the join code while hosting).
/// The pause menu needs nothing of this: it stands in the full-screen MenuFrame. Built in code: one canvas, flat Images
/// and texts, no textures except the logo (low RAM).
/// </summary>
[MazraaSystem(61)]
public class MainMenuScene : MonoBehaviour
{
    public const float TipSeconds = 7f;
    public static MainMenuScene Instance { get; private set; }
    public bool Showing { get; private set; }
    public bool PauseView { get; private set; }
    /// <summary>Front-end screen laid out right now.</summary>
    public GameMenu.FrontScreen Layout { get; private set; } = GameMenu.FrontScreen.None;

    // texts (also read by the tests)
    public string PromptText => prompt != null && prompt.gameObject.activeSelf ? prompt.text : "";
    public string NewsText => news != null && newsBg.gameObject.activeSelf ? news.text : "";
    public string DlcText => dlc != null && dlcBg.gameObject.activeSelf ? dlc.text : "";
    public string InfoText => info != null && infoBg.gameObject.activeSelf ? info.text : "";
    public string VersionText => version != null ? version.text : "";
    public bool LogoCentered { get; private set; }

    private Canvas canvas;
    private RawImage logo;
    private RectTransform titleShade;
    private RawImage keyArt, sideShade, footShade;
    private float drift;
    private TextMeshProUGUI brand, tagline, version, prompt, news, dlc, info, overview;
    private Image newsBg, dlcBg, dlcBar, infoBg, overviewBg;
    private float overviewTimer, textTimer, tipTimer, pulse;
    private int tipIndex;
    private Camera menuCam;
    private float angle, film;
    /// <summary>Side of the menu column and the logo: the reading side (right in Arabic).</summary>
    public static bool MenuRight => Loc.IsArabic;
    private bool MenuOnRight => MenuRight;
    /// <summary>The key art is up (the title picture); false when the build has none and the live farm shows instead.</summary>
    public bool KeyArtShown => keyArt != null && keyArt.enabled;
    private Vector3 focus;

    private void Awake() => Instance = this;
    private void OnDestroy() { if (Instance == this) Instance = null; Loc.OnLanguageChanged -= TurnRound; }

    private void Start()
    {
        Build();
        tipIndex = Random.Range(0, LoadingScreen.Tips.Length);
        Loc.OnLanguageChanged += TurnRound;
    }

    /// <summary>The title picture: our key art, full-bleed, drifting slowly (BrandLook.Cover). It replaces the live
    /// farm behind the title and the main menu, and the grey first seconds before the sky was lit.</summary>
    private void TickKeyArt(float dt)
    {
        if (keyArt == null) return;
        if (!GameSettings.ReduceMotion) drift += dt;
        BrandLook.Cover(keyArt, BrandLook.KeyArt(BrandLook.RegionKey) ?? BrandLook.KeyArt("najd"), MenuRight, drift);
    }

    private void Build()
    {
        canvas = MenuKit.Canvas("Main Menu Scene UI", transform, 89);   // under the menu (90): its scrim used to lie over the rows and dim them

        // Key art full-bleed, then two soft ink gradients (reading side, foot) so the words read: no boxes, no bars.
        keyArt = BrandLook.Backdrop(canvas.transform, "Key Art");
        sideShade = BrandLook.SideScrim(canvas.transform, "Side Shade", 0.86f);
        footShade = BrandLook.FootScrim(canvas.transform, "Foot Shade", 0.6f, 300f);
        TickKeyArt(0f);

        brand = Label(canvas.transform, "Brand", 76, BrandLook.Bone, new Vector2(0f, 1f), new Vector2(64f, -48f), new Vector2(700f, 100f));
        // Logo image (English / Arabic lockup, 512 px each); the text wordmark stays as a fallback.
        var lr = MenuKit.Rect("Logo", canvas.transform, typeof(RawImage));
        logo = lr.GetComponent<RawImage>();
        logo.raycastTarget = false;
        titleShade = MenuKit.Rect("Title Shade", canvas.transform, typeof(Image));
        MenuKit.Stretch(titleShade);
        Scrim(titleShade, 0.28f);
        titleShade.SetSiblingIndex(1);   // just over the key art
        tagline = Label(canvas.transform, "Tagline", UiTheme.Lead, BrandLook.BoneDim, new Vector2(0f, 1f), new Vector2(68f, -140f), new Vector2(700f, 36f));
        version = Label(canvas.transform, "Version", UiTheme.Caption, BrandLook.Muted, new Vector2(0f, 0f), new Vector2(UiTheme.S6, 12f), new Vector2(1200f, 24f));
        prompt = Label(canvas.transform, "Press Start", UiTheme.Heading, BrandLook.Bone, new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(1000f, 50f));
        prompt.alignment = TextAlignmentOptions.Center;

        // Right side: news / tips, the DLC card, and an info panel (Career slot, wizard summary, multiplayer).
        newsBg = Panel("News", new Vector2(-64f, -170f), new Vector2(540f, 350f), out news, UiTheme.Body);
        dlcBg = Panel("DLC Card", new Vector2(-64f, -530f), new Vector2(540f, 190f), out dlc, UiTheme.Body);
        var bar = MenuKit.Rect("Flag", dlcBg.rectTransform, typeof(Image));
        bar.anchorMin = new Vector2(0f, 0f); bar.anchorMax = new Vector2(0f, 1f); bar.pivot = new Vector2(0f, 0.5f);
        bar.offsetMin = new Vector2(UiTheme.ShadowInset + 10f, UiTheme.ShadowInset + 16f); bar.offsetMax = new Vector2(UiTheme.ShadowInset + 14f, -UiTheme.ShadowInset - 16f);
        dlcBar = Img(bar, GameMenu.FlagColor("nile_delta"));
        infoBg = Panel("Info", new Vector2(-64f, -170f), new Vector2(540f, 240f), out info, UiTheme.Body + 1f);
        // Pause menu: live farm overview on the right.
        overviewBg = Panel("Farm Overview", new Vector2(-64f, -170f), new Vector2(540f, 580f), out overview, UiTheme.Body + 1f);
        foreach (var t in new[] { brand, tagline, version, prompt }) Brand(t);
        canvas.gameObject.SetActive(false);
    }

    private Image Panel(string name, Vector2 pos, Vector2 size, out TextMeshProUGUI text, float fontSize)
    {
        var rt = MenuKit.Rect(name, canvas.transform, typeof(Image));
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        var bg = rt.GetComponent<Image>(); bg.raycastTarget = false;
        if (!UiKit.Sliced(bg, "card")) bg.color = UiTheme.Glass;   // glass card with the amber top rule
        text = MenuKit.Text(rt, fontSize, UiTheme.Text, "Text");
        var trt = text.rectTransform;
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        float pad = UiTheme.ShadowInset + UiTheme.S5;
        trt.offsetMin = new Vector2(pad + 4f, pad - 4f); trt.offsetMax = new Vector2(-pad, -pad);
        Brand(text);
        return bg;
    }

    /// <summary>Flat scrim in the theme colour.</summary>
    private static void Scrim(RectTransform rt, float alpha)
    {
        var img = rt.GetComponent<Image>(); img.raycastTarget = false;
        var c = BrandLook.Ink; c.a = alpha; img.color = c;
    }

    private static Image Img(RectTransform rt, Color c)
    {
        var img = rt.GetComponent<Image>();
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    private static TextMeshProUGUI Label(Transform parent, string name, float size, Color color, Vector2 anchor, Vector2 pos, Vector2 box)
    {
        var t = MenuKit.Text(parent, size, color, name);
        var rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = box;
        return t;
    }

    private static void Brand(TMP_Text t)
    {
        var f = Loc.ArabicFont;          // Tajawal Bold: Mazraa's font in both languages
        if (f != null) t.font = f;
        Loc.NoKerning(t);
        ArabicAutoWrap.Ensure(t);   // wrapped Arabic must read top-down (Loc.ApplyFont does this for everything else)
        t.raycastTarget = false;
    }

    // ------------------------------------------------------------------ show / hide

    private void LateUpdate()
    {
        var gm = GameMenu.Instance;
        var mode = gm != null ? gm.CurrentMode : GameMenu.Mode.Closed;
        bool want = mode != GameMenu.Mode.Closed;
        bool pause = mode == GameMenu.Mode.Pause;
        if (want != Showing || pause != PauseView) { if (Showing) SetShowing(false); PauseView = pause; if (want) SetShowing(true); }
        if (!Showing) return;
        if (PauseView) { overviewTimer -= Time.unscaledDeltaTime; if (overviewTimer <= 0f) { overviewTimer = 0.5f; overview.text = OverviewText(); } return; }

        var screen = gm != null ? gm.Front : GameMenu.FrontScreen.Main;
        if (screen != Layout) { Layout = screen; ApplyLayout(); Refresh(); }
        float dt = Time.unscaledDeltaTime; TickKeyArt(dt);
        tipTimer -= dt;
        if (tipTimer <= 0f) { tipTimer = TipSeconds; tipIndex = (tipIndex + 1) % LoadingScreen.Tips.Length; textTimer = 0f; }
        textTimer -= dt;
        if (textTimer <= 0f) { textTimer = 0.2f; RefreshTexts(); }
        if (Layout == GameMenu.FrontScreen.Title && prompt != null)
        {
            // "Press any key" breathes gently (still in Reduce motion: just steady).
            pulse += dt;
            var c = prompt.color; c.a = GameSettings.ReduceMotion ? 1f : 0.75f + 0.25f * Mathf.Abs(Mathf.Sin(pulse * 2f)); prompt.color = c;
        }
        if (menuCam == null) return;
        // The home yard at golden hour: a slow sway before the open gate, the yard right of the menu column.
        if (FarmYard.Instance != null)
        {
            var yard = FarmYard.Instance.transform; film += dt;
            float turn = Mathf.Sin(film * 0.045f) * 34f; Vector3 aim = yard.TransformPoint(new Vector3(-2f, 2.4f, -1f));
            Vector3 eye = aim + yard.rotation * Quaternion.Euler(0f, turn, 0f) * new Vector3(0f, 3.4f + 1.2f * Mathf.Cos(film * 0.045f), 29f);
            float ground; if (GroundLook.HeightAt(eye, out ground)) eye.y = Mathf.Max(eye.y, ground + 2.2f);
            menuCam.transform.position = eye; menuCam.transform.LookAt(aim);
            if (Layout != GameMenu.FrontScreen.Title && !TouchUi.Narrow) menuCam.transform.rotation = Quaternion.Euler(0f, MenuOnRight ? 11f : -11f, 0f) * menuCam.transform.rotation;
            return;
        }
        // No yard yet: slow orbit around the farm (unscaled: the game is paused under the menu).
        angle += dt * 3.5f;
        Quaternion rot = Quaternion.Euler(0f, angle, 0f);
        Vector3 pos = focus + rot * new Vector3(0f, 8.5f, -46f);   // low: the farm against the sky (from high up it was a map of bare ground)
        float gy; if (GroundLook.HeightAt(pos, out gy)) pos.y = Mathf.Max(pos.y, gy + 3f);
        menuCam.transform.position = pos;
        menuCam.transform.LookAt(focus + Vector3.up * 5f);
    }

    private void SetShowing(bool on)
    {
        Showing = on;
        if (canvas != null) canvas.gameObject.SetActive(on && !PauseView);
        HideGameUi(on);
        if (on)
        {
            Layout = PauseView ? GameMenu.FrontScreen.None : GameMenu.Instance != null ? GameMenu.Instance.Front : GameMenu.FrontScreen.Main;
            ApplyLayout();
            focus = CozyFx.FarmStart;
            if (PauseView) { if (overview != null) overview.text = OverviewText(); Refresh(); return; }   // pause: the frozen game stays behind, no orbit camera
            TickKeyArt(0f);
            if (menuCam == null && !KeyArtShown)   // no key art in this build: the live farm is the picture
            {
                var go = new GameObject("Main Menu Camera");
                menuCam = go.AddComponent<Camera>();
                menuCam.fieldOfView = 50f;
                menuCam.nearClipPlane = 0.3f;
                menuCam.farClipPlane = 1500f;
                menuCam.depth = 50f;              // draws over the player camera while the menu is up
                GraphicsEnhancer.ConfigureCamera(menuCam);
            }
            if (menuCam != null) menuCam.gameObject.SetActive(true);
            Refresh();
        }
        else if (menuCam != null) menuCam.gameObject.SetActive(false);
    }

    /// <summary>Another language: words, logo and the reading side with its menu change together.</summary>
    private void TurnRound() { Refresh(); ApplyLayout(); PlaceLogo(); BrandLook.Cover(keyArt, BrandLook.KeyArt(BrandLook.RegionKey) ?? BrandLook.KeyArt("najd"), MenuRight, drift); }

    /// <summary>Show the pieces of the current screen.</summary>
    private void ApplyLayout()
    {
        if (overviewBg == null) return;
        var s = Layout;
        bool front = !PauseView;
        bool title = front && s == GameMenu.FrontScreen.Title;
        overviewBg.gameObject.SetActive(false);   // paused: the frame of the menu covers the screen
        bool right = MenuRight, narrow = TouchUi.Narrow;
        float m = BrandLook.Margin;
        sideShade.gameObject.SetActive(!title);
        BrandLook.PlaceSide(sideShade, right);
        prompt.gameObject.SetActive(title); prompt.rectTransform.anchoredPosition = new Vector2(0f, narrow ? 48f : 120f);
        titleShade.gameObject.SetActive(title);
        version.gameObject.SetActive(!(title && narrow));   // no room next to "tap to start"
        newsBg.gameObject.SetActive(false);   // calm main menu: the picture and the words, nothing else
        dlcBg.gameObject.SetActive(false);
        infoBg.gameObject.SetActive(front && s == GameMenu.FrontScreen.Multiplayer && GameMenu.MultiplayerAvailable && !narrow);
        LogoCentered = title;
        logo.gameObject.SetActive(title || !narrow);   // a phone has room for the menu only
        tagline.gameObject.SetActive(title || (!narrow && s == GameMenu.FrontScreen.Main));
        // Title: the logo in the middle with air around it; elsewhere on top of the reading side, over the menu column.
        float sx = right ? 1f : 0f;
        var lr = logo.rectTransform;
        var anchor = title ? new Vector2(0.5f, 0.6f) : new Vector2(sx, 1f);
        lr.anchorMin = lr.anchorMax = lr.pivot = anchor;
        lr.anchoredPosition = title ? Vector2.zero : new Vector2(right ? -m : m, -76f);
        var brt = brand.rectTransform;
        brt.anchorMin = brt.anchorMax = brt.pivot = anchor;
        brt.anchoredPosition = title ? Vector2.zero : new Vector2(right ? -m : m, -76f);
        brt.sizeDelta = title ? new Vector2(1200f, 160f) : new Vector2(700f, 100f);
        brand.fontSize = title ? 120 : 76;
        brand.alignment = title ? TextAlignmentOptions.Center : right ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
        var trt = tagline.rectTransform;
        trt.anchorMin = trt.anchorMax = title ? new Vector2(0.5f, 0.6f) : new Vector2(sx, 1f); trt.pivot = title ? new Vector2(0.5f, 1f) : new Vector2(sx, 1f);
        tagline.alignment = title ? TextAlignmentOptions.Center : right ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
        // studio line: the foot of the side the menu is not on
        var vrt = version.rectTransform;
        vrt.anchorMin = vrt.anchorMax = vrt.pivot = new Vector2(right ? 0f : 1f, 0f);
        vrt.anchoredPosition = new Vector2(right ? m : -m, 40f);
        version.alignment = right ? TextAlignmentOptions.Left : TextAlignmentOptions.Right;
        PlaceLogo();
        tipTimer = TipSeconds;
    }

    /// <summary>Pause-menu overview: date/time/weather, money, play mode, campaign chapter and current mission.</summary>
    public static string OverviewText()
    {
        var sb = new StringBuilder(512);
        sb.Append("<size=120%><b><color=#F5F2EB>").Append(Loc.T("Farm overview")).Append("</color></b></size>\n");
        sb.Append("<size=85%><color=#FFFFFFAA>").Append(Loc.Display(GameModes.CurrentFarmNameRaw + "  -  " + Loc.Raw(GameModes.ModeName(GameModes.Current)))).Append("</color></size>\n\n");
        var clock = WorldClock.Instance;
        if (clock != null)
            sb.Append(Loc.Display(Loc.Raw("Day") + " " + clock.Day + "  -  " + clock.SeasonName() + "  -  " + clock.TimeText() + "  -  " + clock.WeatherName())).Append('\n');   // one line, shaped once: pieces shaped one by one stood in English order
        if (EconomyManager.Instance != null)
            sb.Append(Loc.Display(Loc.Raw("Money") + ": <color=#7CCB6B>" + EconomyManager.Instance.Money.ToString("N0") + " " + Loc.Raw("SAR") + "</color>")).Append('\n');
        var ch0 = GameModes.CurrentChallenge;
        if (ch0 != null) sb.Append("\n<color=#F2A93B><b>").Append(Loc.T(ch0.name)).Append("</b></color>\n<size=90%>").Append(GameModes.GoalText(ch0)).Append("</size>\n");
        var cm = CampaignManager.Instance;
        if (cm != null && cm.Chapters.Length > 0)
        {
            int ch = cm.CurrentChapter;
            sb.Append('\n').Append(Loc.Display("<color=#F2A93B><b>" + Loc.Raw("CHAPTER") + " " + (ch + 1) + ": " + CampaignManager.Title(cm.Chapters[ch]) + "</b></color>  " + Mathf.RoundToInt(cm.ChapterProgress(ch) * 100f) + "%")).Append('\n');
        }
        var mm = MissionManager.Instance;
        if (mm != null && mm.Current != null)
            sb.Append("<b>").Append(Loc.Display(MissionManager.Title(mm.Current))).Append("</b>\n<size=90%>")
              .Append(Loc.Display(MissionManager.Desc(mm.Current))).Append("</size>\n");
        else if (mm != null && mm.AllDone && GameModes.HasStory) sb.Append(Loc.T("Campaign complete!")).Append('\n');
        return sb.ToString();
    }

    // The farm HUD, minimap and hints stay hidden behind the main menu (restored when it closes).
    private readonly System.Collections.Generic.List<Canvas> hidden = new System.Collections.Generic.List<Canvas>();
    private void HideGameUi(bool hide)
    {
        if (hide)
        {
            hidden.Clear();
            Canvas menu = GameMenu.Instance != null ? GameMenu.Instance.MenuCanvas : null;
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (c == null || c == canvas || c == menu || !c.enabled || !c.isRootCanvas) continue;
                if (c.renderMode == RenderMode.WorldSpace) continue;
                c.enabled = false;
                hidden.Add(c);
            }
        }
        else
        {
            foreach (var c in hidden) if (c != null) c.enabled = true;
            hidden.Clear();
        }
    }

    // ------------------------------------------------------------------ text

    public void Refresh()
    {
        if (brand == null) return;
        bool ar = Loc.IsArabic;
        var logoTex = Resources.Load<Texture2D>(ar ? "Branding/mazraa_logo_ar_512" : "Branding/mazraa_logo_en_512");
        if (logo != null)
        {
            logo.texture = logoTex;
            logo.enabled = logoTex != null;
        }
        PlaceLogo();
        brand.enabled = logoTex == null;
        string arName = ArabicShaper.Shape("المزرعة");   // always shaped, also in English
        brand.text = ar ? arName : "MAZRAA  <size=55%><color=" + BrandLook.GoldHex + ">" + arName + "</color></size>";
        tagline.text = Loc.T("Grow, trade and build your farm");
        version.text = Loc.T("Almadarek Games") + "  -  " + Loc.T("Early access") + "  -  v" + Application.version;
        RefreshTexts();
    }

    /// <summary>Size the logo into its box (the Arabic lockup is taller than the English one) and hang the slogan under it.</summary>
    private void PlaceLogo()
    {
        if (logo == null || tagline == null) return;
        var tex = logo.texture; bool right = MenuRight; float h = 0f;
        if (tex != null)
        {
            bool ar = Loc.IsArabic;
            float bw = LogoCentered ? (ar ? 640f : 760f) : (ar ? 470f : 520f), bh = LogoCentered ? 340f : 250f; if (TouchUi.Narrow && LogoCentered) { bw *= 0.7f; bh = 210f; }   // a phone: half the height, so the words under it stay clear
            float k = Mathf.Min(bw / Mathf.Max(1, tex.width), bh / Mathf.Max(1, tex.height));
            logo.rectTransform.sizeDelta = new Vector2(tex.width * k, tex.height * k); h = tex.height * k;
        }
        else h = LogoCentered ? 160f : 100f;
        tagline.rectTransform.anchoredPosition = LogoCentered ? new Vector2(0f, -0.6f * h - 34f) : new Vector2(right ? -BrandLook.Margin : BrandLook.Margin, -76f - h - 30f);
    }

    private void RefreshTexts()
    {
        if (news == null) return;
        bool ar = Loc.IsArabic;
        var align = ar ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft;
        news.alignment = dlc.alignment = info.alignment = overview.alignment = align;
        prompt.text = GameInput.UsingGamepad ? UiKit.Keycaps(Glyphs.Apply(Loc.T("Press [Enter] to start"))) : Loc.T(TouchInput.Active ? "Tap to start" : "Press any key to start");
        switch (Layout)
        {
            case GameMenu.FrontScreen.Main: news.text = NewsPanelText(tipIndex); dlc.text = DlcCardText(); dlcBar.color = Dlc.Owns("nile_delta") ? GameMenu.FlagColor("nile_delta") : new Color(1f, 1f, 1f, 0.3f); break;
            case GameMenu.FrontScreen.Career: info.text = CareerInfo(); break;
            case GameMenu.FrontScreen.NewFarm: info.text = GameMenu.Instance != null ? GameMenu.Instance.WizardSummary() : ""; break;
            case GameMenu.FrontScreen.Multiplayer: info.text = MultiplayerInfo(); infoBg.rectTransform.sizeDelta = new Vector2(540f, Mathf.Clamp(info.preferredHeight + 96f, 160f, 560f)); break;
        }
    }

    /// <summary>News / tips panel of the main menu: a rotating tip and the last-played farm.</summary>
    public static string NewsPanelText(int tip)
    {
        var sb = new StringBuilder(512);
        sb.Append("<size=115%><b><color=#F5F2EB>").Append(Loc.T("News and tips")).Append("</color></b></size>\n\n");
        sb.Append("<color=#F2A93B><b>").Append(Loc.T("Tip")).Append("</b></color>\n").Append(Loc.T(LoadingScreen.Tips[((tip % LoadingScreen.Tips.Length) + LoadingScreen.Tips.Length) % LoadingScreen.Tips.Length])).Append("\n\n");
        sb.Append("<color=#F2A93B><b>").Append(Loc.T("Last played")).Append("</b></color>\n");
        int slot = SaveSlots.ActiveSlot;
        SaveSlots.Summary s;
        if (slot > 0 && SaveSlots.Info(slot, out s))
        {
            sb.Append(Loc.Display(s.FarmNameRaw + "  -  " + Regions.Name(s.Map))).Append('\n')
              .Append("<size=90%>").Append(Loc.Display(Loc.Raw("Day") + " " + s.day + "  -  " + s.money.ToString("N0") + "  -  " + Loc.Raw(GameModes.ModeName(s.mode)))).Append("</size>");
        }
        else if (SaveData.HasKey("mazraa.money"))
            sb.Append(GameModes.CurrentFarmName).Append("\n<size=90%>").Append(Loc.Display(Loc.Raw("Day") + " " + (WorldClock.Instance != null ? WorldClock.Instance.Day : 1))).Append("</size>");
        else sb.Append("<size=90%>").Append(Loc.T("No farm yet - open Career to start one")).Append("</size>");
        return sb.ToString();
    }

    /// <summary>DLC card of the main menu: Egypt's Nile Delta, owned or not.</summary>
    public static string DlcCardText()
    {
        bool owned = Dlc.Owns("nile_delta");
        return "<b>" + Loc.T(Dlc.AllMapsFree ? "Egypt: Nile Delta" : "Egypt: Nile Delta DLC") + "</b>   <size=80%>" + (Dlc.AllMapsFree ? "<color=#7CCB6B>" + Loc.T("In the game") + "</color>" : owned ? "<color=#7CCB6B>" + Loc.T("Owned") + "</color>" : "<color=#FFB070>" + Loc.T("Not owned") + "</color>")
             + "</size>\n<size=85%><color=#FFFFFFCC>" + Loc.T("Rice, cotton and berseem on the canals of the Delta, with its own story.") + "</color></size>";
    }

    /// <summary>Career: the selected slot in detail (or what an empty slot does).</summary>
    private static string CareerInfo()
    {
        var gm = GameMenu.Instance;
        if (gm == null) return "";
        int slot = gm.PageName == "Career" ? gm.List.Selected + 1 : gm.SelectedSlot;
        if (slot < 1 || slot > SaveSlots.Count) return "<b><color=#F5F2EB>" + Loc.T("Career") + "</color></b>\n\n" + Loc.T("Choose a slot: a saved farm to load or delete, an empty one to start a new farm.");
        var sb = new StringBuilder(512);
        SaveSlots.Summary s;
        if (!SaveSlots.Info(slot, out s))
        {
            sb.Append("<b><color=#F5F2EB>").Append(Loc.Display(Loc.Raw("Farm") + " " + slot)).Append("</color></b>\n\n").Append(Loc.T("Empty slot - start a new farm")).Append("\n\n")
              .Append("<size=90%>").Append(Loc.T("Campaign, free play or a challenge, on any map.")).Append("</size>");
            return sb.ToString();
        }
        var map = s.Map;
        sb.Append("<size=115%><b><color=#F5F2EB>").Append(s.FarmName).Append("</color></b></size>\n");
        sb.Append(Loc.Display(Regions.Name(map) + " - " + Regions.Country(map))).Append('\n');
        sb.Append("<color=#F2A93B>").Append(Loc.T(GameModes.ModeName(s.mode))).Append("</color>\n\n");
        sb.Append(Loc.Display(Loc.Raw("Day") + " " + s.day)).Append('\n');
        sb.Append(Loc.Display(Loc.Raw("Money") + ": <color=#7CCB6B>" + s.money.ToString("N0") + "</color>")).Append('\n');
        sb.Append(Loc.Display(Loc.Raw("Play time") + ": " + GameModes.PlayTimeRaw(s.playSeconds))).Append('\n');
        if (!string.IsNullOrEmpty(s.saved)) sb.Append(Loc.Display(Loc.Raw("Last saved") + ": " + s.saved)).Append('\n');
        return sb.ToString();
    }

    private static string MultiplayerInfo()
    {
        var sb = new StringBuilder(256);
        sb.Append("<b><color=#F5F2EB>").Append(Loc.T("Multiplayer")).Append("</color></b>\n\n");
        var mp = MultiplayerManager.Instance;
        if (!GameMenu.MultiplayerAvailable || mp == null)
        {
            sb.Append(Loc.T("Multiplayer is coming in a future update")).Append("\n\n<size=90%>").Append(Loc.T("Farm together with up to 3 friends - stay tuned!")).Append("</size>");
            return sb.ToString();
        }
        if (NetSession.IsHost && mp.IsOnlineSession)
        {
            // The join code, big: friends read it off the screen (Multiplayer > Join with a code).
            sb.Append(Loc.T("Join code")).Append("\n<size=260%><b><color=#F2A93B>").Append(JoinCodes.Pretty(mp.JoinCode)).Append("</color></b></size>\n\n");
            sb.Append(Loc.Display(Loc.Raw("Players") + ": " + mp.Players.Count + "/" + MultiplayerManager.MaxPlayers)).Append('\n');
            sb.Append(Loc.Display(Loc.Raw("Who can join") + ": " + Loc.Raw(MultiplayerManager.VisibilityLabel(MultiplayerManager.Visibility)))).Append('\n');
            sb.Append(Loc.Display(Loc.Raw("Chat") + ": " + Loc.Raw(ChatSafety.ChatModeLabel(ChatSafety.Chat)))).Append("\n\n<size=85%>");
            sb.Append(Loc.T("Only share the code with people you know. You can remove or ban players under Players.")).Append("</size>");
            return sb.ToString();
        }
        if (NetSession.IsOnline)
        {
            sb.Append(Loc.T(NetSession.IsHost ? "You are hosting - friends join with your IP address" : "You are visiting a friend's farm")).Append("\n\n");
            foreach (var kv in mp.Players) sb.Append("- ").Append(Mp.Name(kv.Value)).Append('\n');
            return sb.ToString();
        }
        if (mp.Busy != MultiplayerManager.OnlineStep.Idle || !string.IsNullOrEmpty(mp.Status))
            sb.Append("<color=#F2A93B>").Append(Mp.Tr(mp.Status)).Append("</color>\n\n");
        sb.Append(Loc.T(GameMenu.OnlineAvailable ? "Play with up to 3 friends by code" : "Play with up to 3 friends")).Append("\n\n")
          .Append(Loc.Display(Loc.Raw("Your name") + ": " + PlayerNames.Display(PlayerNames.Current)));
        return sb.ToString();
    }

    /// <summary>Text of one farm card (slot 1-3).</summary>
    public static string CardText(int slot) => GameMenu.SlotCard(slot);
}
