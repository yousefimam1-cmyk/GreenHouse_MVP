using UnityEngine;

/// <summary>Frame times as bars in a small texture (F3): green under 16.7 ms, yellow under 33 ms, red above; lines at 16.7 and 33 ms.</summary>
public sealed class FrameGraph
{
    public const float TopMs = 50f;
    private static readonly Color32 Back = new Color32(10, 12, 16, 170), Line = new Color32(255, 255, 255, 90),
        Good = new Color32(90, 210, 120, 255), Slow = new Color32(255, 200, 70, 255), Bad = new Color32(255, 80, 60, 255);
    private readonly int w, h;
    private readonly float[] ms;
    private readonly Color32[] px;
    private int head;
    public Texture2D Texture { get; }

    public FrameGraph(int width, int height)
    {
        w = width; h = height; ms = new float[w]; px = new Color32[w * h];
        Texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Frame graph", hideFlags = HideFlags.HideAndDontSave };
    }

    public static Color32 ColorFor(float ms) => ms <= 17.5f ? Good : ms <= 34f ? Slow : Bad;
    public int BarHeight(float v) => Mathf.Clamp(Mathf.CeilToInt(v / TopMs * h), 1, h);

    /// <summary>Add a frame: only the newest column and the gap after it are redrawn (a sweep, like a heart monitor).</summary>
    public void Add(float frameMs)
    {
        ms[head] = frameMs;
        Column(head, BarHeight(frameMs), ColorFor(frameMs));
        head = (head + 1) % w;
        Column(head, 0, Back);
        Texture.SetPixels32(px);
        Texture.Apply(false);
    }

    private void Column(int x, int bar, Color32 c)
    {
        int l1 = Mathf.RoundToInt(16.7f / TopMs * h), l2 = Mathf.RoundToInt(33.3f / TopMs * h);
        for (int y = 0; y < h; y++) px[y * w + x] = y < bar ? c : y == l1 || y == l2 ? Line : Back;
    }
}
