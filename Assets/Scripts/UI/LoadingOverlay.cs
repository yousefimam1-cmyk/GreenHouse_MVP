using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The loading screen's canvas (one object, DontDestroyOnLoad, so it survives the scene reload when a save loads).</summary>
public class LoadingOverlay : MonoBehaviour
{
    internal GameObject canvasGo;
    internal TextMeshProUGUI tip, status, title, place, country;
    internal float progress;
    private RectTransform bar, track;
    private CanvasGroup group;
    private RawImage logo, art, side;
    private string artRegion;
    private float shown, tipTimer, fade = -1f;
    private bool ready; private int skyWait;   // frames waited for the sky (never for ever)
    private int tipIndex, shownPct = -1;

    /// <summary>
    /// Brand v2 (BrandLook): the key art of the map being loaded, full-bleed and drifting; the logo small on the reading
    /// side; at the foot the country, the map's name in big type, one tip and a thin gold line that fills. No boxes.
    /// </summary>
    internal void Build()
    {
        var canvas = MenuKit.Canvas("Loading Canvas", transform, 200);
        canvasGo = canvas.gameObject;
        group = canvasGo.AddComponent<CanvasGroup>();
        group.alpha = 1f;

        var bg = MenuKit.Rect("Background", canvas.transform, typeof(Image));
        MenuKit.Stretch(bg);
        Img(bg, BrandLook.Ink);
        art = BrandLook.Backdrop(canvas.transform, "Key Art");
        side = BrandLook.SideScrim(canvas.transform, "Side Shade", 0.55f);
        BrandLook.FootScrim(canvas.transform, "Foot Shade", 0.94f, 460f);

        var lr = MenuKit.Rect("Logo", canvas.transform, typeof(RawImage));
        logo = lr.GetComponent<RawImage>();
        logo.raycastTarget = false;
        title = Label(canvas.transform, "Title", 64, BrandLook.Bone, 1300f, 90f);
        country = Label(canvas.transform, "Country", UiTheme.Small, BrandLook.Gold, 1300f, 30f);
        place = Label(canvas.transform, "Place", UiTheme.Hero, BrandLook.Bone, 1500f, 120f);
        tip = Label(canvas.transform, "Tip", UiTheme.Lead, BrandLook.BoneDim, 1400f, 76f);
        status = Label(canvas.transform, "Status", UiTheme.Small, BrandLook.Muted, 900f, 30f);

        // progress: one thin line across the foot
        track = MenuKit.Rect("Bar Track", canvas.transform, typeof(Image));
        track.anchorMin = new Vector2(0f, 0f); track.anchorMax = new Vector2(1f, 0f); track.pivot = new Vector2(0.5f, 0f);
        var c = BrandLook.Bone; c.a = 0.18f; Img(track, c);
        bar = MenuKit.Rect("Bar Fill", track, typeof(Image));
        bar.anchorMin = new Vector2(0f, 0f); bar.anchorMax = new Vector2(0f, 1f);
        bar.offsetMin = bar.offsetMax = Vector2.zero;
        Img(bar, BrandLook.Gold);

        canvasGo.SetActive(false);
    }

    /// <summary>Everything hangs on the reading side: left in English, right in Arabic.</summary>
    private void Place()
    {
        bool right = Loc.IsArabic; float m = BrandLook.Margin, sx = right ? 1f : 0f;
        BrandLook.PlaceSide(side, right, 0.5f);
        var lr = logo.rectTransform;
        lr.anchorMin = lr.anchorMax = lr.pivot = new Vector2(sx, 1f); lr.anchoredPosition = new Vector2(right ? -m : m, -64f);
        Hang(title, sx, 1f, right ? -m : m, -64f, right);
        Hang(country, sx, 0f, right ? -m : m, 342f, right);
        Hang(place, sx, 0f, right ? -m : m, 218f, right);
        Hang(tip, sx, 0f, right ? -m : m, 132f, right);
        Hang(status, sx, 0f, right ? -m : m, 48f, right);
        track.offsetMin = new Vector2(m, 92f); track.offsetMax = new Vector2(-m, 96f);
    }

    private static void Hang(TextMeshProUGUI t, float ax, float ay, float x, float y, bool right)
    {
        var rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(ax, ay);
        rt.anchoredPosition = new Vector2(x, y);
        t.alignment = ay > 0.5f ? (right ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft) : (right ? TextAlignmentOptions.BottomRight : TextAlignmentOptions.BottomLeft);
    }

    internal void Begin()
    {
        shown = 0f; progress = 0f; ready = false; fade = -1f; tipTimer = 0f; shownPct = -1;
        tipIndex = Random.Range(0, LoadingScreen.Tips.Length);
        if (group != null) group.alpha = 1f;
        canvasGo.SetActive(true);
        Refresh();
        NextTip();
        MusicDirector.Ensure();   // the title theme starts under the first loading screen
    }

    internal void SceneReady() { ready = true; skyWait = 0; HdrpLook.WaitForSky(); }

    /// <summary>Which illustration is shown ("najd", "delta") or "" for the flat bands.</summary>
    public string ArtRegion => artRegion ?? "";

    private void LoadArt()
    {
        string region = BrandLook.RegionKey;
        var tex = BrandLook.KeyArt(region);
        artRegion = tex != null ? region : "";
        BrandLook.Cover(art, tex, Loc.IsArabic, GameSettings.ReduceMotion ? 0f : shown, 0.5f);
    }

    private void Refresh()
    {
        bool ar = Loc.IsArabic;
        LoadArt();
        Place();
        var tex = Resources.Load<Texture2D>(ar ? "Branding/mazraa_logo_ar_512" : "Branding/mazraa_logo_en_512");
        if (logo != null)
        {
            logo.texture = tex;
            logo.enabled = tex != null;
            if (tex != null)
            {
                float k = Mathf.Min((ar ? 230f : 260f) / Mathf.Max(1, tex.width), 130f / Mathf.Max(1, tex.height));
                logo.rectTransform.sizeDelta = new Vector2(tex.width * k, tex.height * k);
            }
        }
        title.enabled = tex == null;
        title.text = ar ? ArabicShaper.Shape("المزرعة") : "MAZRAA";
        var r = Regions.Current;
        place.text = Loc.Display(Regions.Name(r));
        country.text = ar ? Loc.Display(Regions.Country(r)) : "<cspace=0.12em>" + (Regions.Country(r) ?? "").ToUpperInvariant() + "</cspace>";
    }

    private void NextTip()
    {
        tipIndex = (tipIndex + 1) % LoadingScreen.Tips.Length;
        string word = "<color=" + BrandLook.GoldHex + "><b>" + Loc.T("Tip") + "</b></color>", said = Loc.T(LoadingScreen.Tips[tipIndex]);
        tip.text = Loc.IsArabic ? said + "   " + word : word + "   " + said;   // shaped texts stand in screen order
        tipTimer = 6f;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (!canvasGo.activeSelf) return;
        shown += dt;
        if (!GameSettings.ReduceMotion && !string.IsNullOrEmpty(artRegion)) BrandLook.Cover(art, art.texture, Loc.IsArabic, shown, 0.5f);   // slow drift
        if (!ready && shown > 12f) ready = true;      // fail-safe: never stay stuck on the loading screen
        // Fill to 90% over the minimum time, the rest once the scene is ready.
        float target = Mathf.Clamp01(shown / LoadingScreen.MinSeconds) * 0.9f + (ready ? 0.1f : 0f);
        progress = Mathf.MoveTowards(progress, target, dt * 0.8f);
        bar.anchorMax = new Vector2(progress, 1f);
        int pct = Mathf.RoundToInt(progress * 100f), key = pct + (progress >= 0.999f ? 1000 : 0);
        if (key != shownPct) { shownPct = key; status.text = (progress >= 0.999f ? Loc.T("Ready") : Loc.T("Loading your farm")) + "  " + pct + "%"; }   // no new string + text rebuild every frame
        if (fade < 0f) ShaderPrewarm.Step();   // warm recorded shader variants while the screen is up (Graphics/ShaderPrewarm.cs)
        tipTimer -= dt;
        if (tipTimer <= 0f) NextTip();
        if (fade < 0f && ready && shown >= LoadingScreen.MinSeconds && progress >= 0.999f && (HdrpLook.SkyReady || ++skyWait > 240)) fade = LoadingScreen.FadeSeconds;
        if (fade >= 0f)
        {
            fade -= dt;
            group.alpha = Mathf.Clamp01(fade / LoadingScreen.FadeSeconds);
            if (fade <= 0f) canvasGo.SetActive(false);
        }
    }

    private static Image Img(RectTransform rt, Color c)
    {
        var img = rt.GetComponent<Image>();
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    private static TextMeshProUGUI Label(Transform parent, string name, float size, Color color, float w, float h)
    {
        var t = MenuKit.Text(parent, size, color, name);
        t.rectTransform.sizeDelta = new Vector2(w, h);
        Brand(t);
        return t;
    }

    private static void Brand(TMP_Text t)
    {
        var f = Loc.ArabicFont;
        if (f != null) t.font = f;
        ArabicAutoWrap.Ensure(t);   // wrapped Arabic must read top-down (Loc.ApplyFont does this for everything else)
        t.raycastTarget = false;
    }
}
