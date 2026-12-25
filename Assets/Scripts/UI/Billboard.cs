using TMPro;
using UnityEngine;

/// <summary>
/// Turns a world object to the camera. Name labels (TextMeshPro) also behave like part of the interface: they fade with
/// distance, keep a readable, limited size on screen, step aside where the HUD is (the right column, the prompt) and hide
/// while a panel is open. Far markers (objective, waypoint) set keepText.
/// </summary>
public class Billboard : MonoBehaviour
{
    /// <summary>Leave the text alone (distance markers that must be seen from anywhere).</summary>
    public bool keepText;

    private static Camera cam;
    private static int camFrame = -1;
    private static float lookAgain;
    private static Camera[] cams = new Camera[4];
    private TextMeshPro label;
    private Renderer rend;
    private Vector3 baseScale;
    private float alpha = 1f, baseAlpha = 1f, check;

    private void Start()
    {
        if (keepText) return;
        label = GetComponent<TextMeshPro>();
        if (label == null) return;
        rend = label.GetComponent<Renderer>();
        baseScale = transform.localScale;
        baseAlpha = label.color.a;
        check = Random.value * 0.1f;   // labels do not all check in the same frame
    }

    // One camera look-up a frame for all labels: the player camera, or a vehicle's chase camera while driving.
    private static Camera View()
    {
        if (camFrame == Time.frameCount) return cam;
        camFrame = Time.frameCount;
        if (cam != null && cam.isActiveAndEnabled) return cam;
        if (Time.unscaledTime >= lookAgain || Time.unscaledTime < lookAgain - 1f)
        {   // no camera on (a cutscene, a loading picture): look twice a second, not every frame, and without a new array
            lookAgain = Time.unscaledTime + 0.5f;
            var main = Camera.main;
            cam = main != null && main.isActiveAndEnabled ? main : null;
            if (cam == null)
            {
                int n = Camera.GetAllCameras(cams);
                if (n == cams.Length) cams = new Camera[n * 2];   // full: there may be more, seen at the next look
                for (int i = 0; i < n && cam == null; i++) if (cams[i].isActiveAndEnabled && cams[i].targetTexture == null) cam = cams[i];
            }
        }
        return cam != null && cam.isActiveAndEnabled ? cam : null;
    }

    private void LateUpdate()
    {
        var c = View();
        if (c == null) return;
        if (label != null)
        {   // a label nobody sees only checks ten times a second whether that has changed
            check -= Time.unscaledDeltaTime;
            if (check > 0f && rend != null && !rend.enabled) return;
        }
        transform.forward = c.transform.forward;
        if (label == null || check > 0f) return;
        check = 0.1f;
        Vector3 v = c.WorldToViewportPoint(transform.position);
        bool panel = UIManager.Instance != null && UIManager.Instance.IsUIOpened;
        float a = panel ? 0f : LabelView.Alpha(v.z, v.x, v.y, Loc.IsArabic);
        if (rend != null && rend.enabled != a > 0f) rend.enabled = a > 0f;
        if (a <= 0f) return;
        if (Mathf.Abs(a - alpha) > 0.001f) { alpha = a; label.alpha = baseAlpha * a; }
        float s = LabelView.Scale(v.z);
        if (Mathf.Abs(transform.localScale.x - baseScale.x * s) > 0.02f * baseScale.x) transform.localScale = baseScale * s;
    }
}

/// <summary>Where and how strong a world name label shows (pure numbers, headless tests cover it).</summary>
public static class LabelView
{
    public const float Near = 1.2f, FadeFrom = 14f, Far = 20f, FullSizeAt = 9f;

    /// <summary>0..1 in steps of 0.2 (every step rebuilds the text mesh). x, y: viewport position; z: metres ahead of the camera.</summary>
    public static float Alpha(float z, float x, float y, bool rtl)
    {
        if (z < Near || z > Far) return 0f;
        float outer = rtl ? 1f - x : x;
        if (outer > 0.68f && y > 0.5f) return 0f;                    // clock and goal column
        if (y < 0.16f && x > 0.25f && x < 0.75f) return 0f;           // button prompt
        if (z <= FadeFrom) return 1f;
        return Mathf.Ceil((Far - z) / (Far - FadeFrom) * 5f) / 5f;
    }

    /// <summary>Closer than FullSizeAt a label shrinks with the distance, so it never fills the screen.</summary>
    public static float Scale(float z) => Mathf.Clamp(z / FullSizeAt, 0.15f, 1f);
}
