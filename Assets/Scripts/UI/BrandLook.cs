using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Mazraa brand v2 on the title and loading screens (plan BRAND.md): night-palm ink, bone type, one sun-gold accent,
/// and our own key art (Resources/Branding/KeyArt, graded game stills from Branding/make_keyart_v2.py) full-bleed with a
/// slow drift. Scrims are soft gradients from the reading side, never boxes.
/// </summary>
public static class BrandLook
{
    public static readonly Color Ink = new Color(0.055f, 0.078f, 0.071f);
    public static readonly Color Bone = new Color(0.957f, 0.937f, 0.894f);
    public static readonly Color BoneDim = new Color(0.788f, 0.769f, 0.714f);
    public static readonly Color Muted = new Color(0.580f, 0.561f, 0.510f);
    public static readonly Color Gold = new Color(0.965f, 0.725f, 0.231f);
    public const string GoldHex = "#F6B93B";
    /// <summary>Distance of the title blocks from the screen edge (BRAND.md: 96 on a desktop, 64 on a phone).</summary>
    public static float Margin => TouchUi.Narrow ? 64f : 96f;

    private static Texture2D side, foot;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { side = null; foot = null; }

    /// <summary>Key art of a region ("najd", "delta"), or null when the build has none.</summary>
    public static Texture2D KeyArt(string region) => Resources.Load<Texture2D>("Branding/KeyArt/" + region);
    public static string RegionKey => Regions.Current != null && Regions.Current.id == "nile_delta" ? "delta" : "najd";

    /// <summary>White texture whose alpha falls from one edge to nothing: the only gradient of the chrome.</summary>
    private static Texture2D Ramp(bool vertical, float power)
    {
        const int n = 128;
        var t = new Texture2D(vertical ? 1 : n, vertical ? n : 1, TextureFormat.RGBA32, false);
        var px = new Color[n];
        for (int i = 0; i < n; i++) px[i] = new Color(1f, 1f, 1f, Mathf.Pow(1f - i / (n - 1f), power));
        t.SetPixels(px); t.Apply();
        t.wrapMode = TextureWrapMode.Clamp;
        return t;
    }

    /// <summary>Full-bleed picture under everything else of a canvas.</summary>
    public static RawImage Backdrop(Transform canvas, string name)
    {
        var rt = MenuKit.Rect(name, canvas, typeof(RawImage));
        MenuKit.Stretch(rt);
        var img = rt.GetComponent<RawImage>(); img.raycastTarget = false; img.enabled = false;
        return img;
    }

    /// <summary>Ink gradient from the reading side (left, or right when mirrored), strength 0..1 at the edge.</summary>
    public static RawImage SideScrim(Transform canvas, string name, float strength)
    {
        if (side == null) side = Ramp(false, 1.6f);
        var img = Backdrop(canvas, name); img.texture = side; img.enabled = true;
        var c = Ink; c.a = strength; img.color = c;
        return img;
    }

    /// <summary>Ink gradient rising from the bottom edge.</summary>
    public static RawImage FootScrim(Transform canvas, string name, float strength, float height)
    {
        if (foot == null) foot = Ramp(true, 1.5f);
        var rt = MenuKit.Rect(name, canvas, typeof(RawImage));
        rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(1f, 0f); rt.pivot = new Vector2(0.5f, 0f);
        rt.sizeDelta = new Vector2(0f, height);
        var img = rt.GetComponent<RawImage>(); img.raycastTarget = false; img.texture = foot;
        var c = Ink; c.a = strength; img.color = c;
        return img;
    }

    /// <summary>Put a side scrim on the left or the right: it covers that part of the screen width.</summary>
    public static void PlaceSide(RawImage scrim, bool right, float part = 0.58f)
    {
        if (scrim == null) return;
        var rt = scrim.rectTransform;
        rt.anchorMin = new Vector2(right ? 1f - part : 0f, 0f); rt.anchorMax = new Vector2(right ? 1f : part, 1f);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        scrim.uvRect = right ? new Rect(1f, 0f, -1f, 1f) : new Rect(0f, 0f, 1f, 1f);
    }

    /// <summary>
    /// Show a picture so it covers the screen whatever its shape (16:9, a 19.5:9 phone), mirrored for right-to-left,
    /// with the slow drift of the title: a zoom of up to 6% and a small pan over 40 seconds (time 0 = at rest).
    /// </summary>
    public static void Cover(RawImage img, Texture tex, bool mirror, float time, float focusX = 0f)
    {
        if (img == null) return;
        img.texture = tex; img.enabled = tex != null;
        if (tex == null) return;
        float screen = Screen.width / (float)Mathf.Max(1, Screen.height), pic = tex.width / (float)Mathf.Max(1, tex.height);
        float w = Mathf.Min(1f, screen / pic), h = Mathf.Min(1f, pic / screen);
        float zoom = 1f - 0.06f * (0.5f - 0.5f * Mathf.Cos(time * Mathf.PI * 2f / 40f));
        w *= zoom; h *= zoom;
        float x = Mathf.Clamp01(focusX + 0.5f * Mathf.Sin(time * Mathf.PI * 2f / 80f) * 0.2f) * (1f - w), y = (1f - h) * 0.55f;
        img.uvRect = mirror ? new Rect(1f - x, y, -w, h) : new Rect(x, y, w, h);
    }
}
