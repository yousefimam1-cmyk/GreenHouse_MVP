using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The blurred world behind a full-screen page. When the first page opens, its canvas waits one frame, the game picture is
/// taken once, made very small and drawn big again: a soft blur that costs nothing while the page is open. Pages that
/// follow each other share the picture. Where no picture can be taken the page keeps its solid ink ground.
/// </summary>
public class WorldBlur : MonoBehaviour
{
    /// <summary>Headless tests switch it off (there is no picture to take).</summary>
    public static bool On = true;
    private static RenderTexture shot;
    private static int seen = -10;       // last frame on which any page stood in front of the world

    /// <summary>A picture of its own instead of the world (the map of the chosen farm in the main menu).</summary>
    public Texture photo;
    private RawImage img; private Image shade; private Canvas canvas; private bool waiting;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { shot = null; seen = -10; On = true; }

    public static WorldBlur Add(Transform canvasRoot, Image shade)
    {
        var rt = MenuKit.Rect("Backdrop World", canvasRoot, typeof(RawImage)); MenuKit.Stretch(rt); rt.SetSiblingIndex(shade.transform.GetSiblingIndex());
        var b = rt.gameObject.AddComponent<WorldBlur>();
        b.img = rt.GetComponent<RawImage>(); b.img.raycastTarget = false; b.img.enabled = false; b.shade = shade;
        b.Refresh();
        return b;
    }

    /// <summary>Show what there is: the own picture, the blurred world, or the plain ground.</summary>
    public void Refresh()
    {
        if (img == null) return;
        Texture t = photo != null ? photo : On ? shot : null;
        img.texture = t; img.enabled = t != null;
        if (t != null) MenuList.Crop(img, Mathf.Max(1f, Screen.width) / Mathf.Max(1f, Screen.height));
        var c = UiTheme.Scrim; c.a = GameSettings.HighContrast || t == null ? 1f : UiTheme.PageShade; shade.color = c;
    }

    private void OnEnable()
    {
        if (img == null) return;   // the canvas is still being built
        if (photo == null && On && Time.frameCount - seen > 2)
        {
            canvas = GetComponentInParent<Canvas>();
            if (canvas != null && canvas.enabled) { waiting = true; canvas.enabled = false; StartCoroutine(Take()); return; }
        }
        Refresh();
    }

    private void OnDisable() { if (waiting) { waiting = false; if (canvas != null) canvas.enabled = true; } }
    private void Update() { seen = Time.frameCount; }

    private IEnumerator Take()
    {
        yield return new WaitForEndOfFrame();
        Texture2D full = null;
        try { full = ScreenCapture.CaptureScreenshotAsTexture(); } catch (System.Exception e) { Debug.LogWarning("[WorldBlur] " + e.Message); }
        if (full != null && full.width > 8)
        {
            full.filterMode = FilterMode.Bilinear;
            // halves down, then up again: every step mixes neighbours
            RenderTexture a = Small(full.width / 4, full.height / 4); Graphics.Blit(full, a);
            foreach (int k in new[] { 8, 16, 32, 16, 8 }) { var b = Small(full.width / k, full.height / k); Graphics.Blit(a, b); RenderTexture.ReleaseTemporary(a); a = b; }
            if (shot == null || shot.width != a.width || shot.height != a.height) { if (shot != null) shot.Release(); shot = new RenderTexture(a.width, a.height, 0) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp }; }
            Graphics.Blit(a, shot); RenderTexture.ReleaseTemporary(a);
        }
        if (full != null) Destroy(full);
        waiting = false; seen = Time.frameCount;
        if (canvas != null) canvas.enabled = true;
        Refresh();
    }

    private static RenderTexture Small(int w, int h)
    {
        var t = RenderTexture.GetTemporary(Mathf.Max(4, w), Mathf.Max(4, h), 0); t.filterMode = FilterMode.Bilinear; t.wrapMode = TextureWrapMode.Clamp;
        return t;
    }
}
