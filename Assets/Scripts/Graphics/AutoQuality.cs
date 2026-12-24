using System;
using UnityEngine;

/// <summary>
/// Picks the quality preset once, on the first start of a new player: first a guess from the graphics card's memory, then
/// 4 seconds of real frame times on the farm. A preset chosen in Settings (or with G) is never touched. Turns dynamic
/// resolution on for the 60 (or, on very slow PCs, 30) FPS target unless the player already chose something there.
/// </summary>
[MazraaSystem(97)]
public class AutoQuality : MonoBehaviour
{
    private const string DoneKey = "mazraa.settings.autoQuality", ChosenKey = "mazraa.settings.graphicsChosen";
    public const float SettleSeconds = 8f, MeasureSeconds = 4f, Budget60 = 14f;
    /// <summary>GPU cost of each preset compared with High (rough; the report from a real PC replaces these).</summary>
    public static readonly float[] Cost = { 0.4f, 0.65f, 1f, 1.5f };
    public static bool Done { get => PlayerPrefs.GetInt(DoneKey, 0) == 1; set { PlayerPrefs.SetInt(DoneKey, value ? 1 : 0); PlayerPrefs.Save(); } }

    /// <summary>Tests turn it off (the fake engine's frame times mean nothing).</summary>
    public static bool Enabled = true;

    private float settle = SettleSeconds, measured, sum; private int frames;

    /// <summary>First guess before anything was measured. Software renderers (test machines) keep High.</summary>
    public static int Guess()
    {
        try { return Guess(SystemInfo.graphicsMemorySize, SystemInfo.graphicsDeviceName); } catch (Exception) { return GraphicsEnhancer.PresetHigh; }
    }
    public static int Guess(int vramMb, string gpu)
    {
        if (vramMb <= 0 || Software(gpu)) return GraphicsEnhancer.PresetHigh;
        return vramMb < 2500 ? GraphicsEnhancer.PresetLow : vramMb < 5000 ? GraphicsEnhancer.PresetMedium : GraphicsEnhancer.PresetHigh;
    }
    public static bool Software(string gpu) => gpu != null && (gpu.IndexOf("llvmpipe", StringComparison.OrdinalIgnoreCase) >= 0 || gpu.IndexOf("Basic Render", StringComparison.OrdinalIgnoreCase) >= 0);

    /// <summary>Highest preset whose expected time fits the 60 FPS budget (with 15% air), from the time measured on one preset.</summary>
    public static int Choose(int preset, float ms, bool gpuTime)
    {
        float high = ms / Cost[Mathf.Clamp(preset, 0, Cost.Length - 1)];
        int best = 0;
        for (int p = 0; p < Cost.Length; p++) if (high * Cost[p] <= (p == GraphicsEnhancer.PresetUltra ? Budget60 * 0.8f : Budget60)) best = p;
        return gpuTime ? best : Mathf.Min(best, preset);   // a frame time held by vSync says nothing about headroom: only go down
    }

    /// <summary>Dynamic resolution target for the chosen preset: 30 when even Low cannot reach 60 at half resolution.</summary>
    public static int Target(int chosen, int measuredPreset, float ms) => ms / Cost[Mathf.Clamp(measuredPreset, 0, Cost.Length - 1)] * Cost[chosen] > Budget60 * 2f ? 30 : 60;

    private void Start()
    {
        bool robot = false;
        try { foreach (var a in Environment.GetCommandLineArgs()) if (a.StartsWith("-mazraa-")) robot = true; } catch (Exception) { }
        if (!Enabled || Done || robot || Application.isMobilePlatform || Software(SystemInfo.graphicsDeviceName) || PlayerPrefs.HasKey(ChosenKey) || GraphicsEnhancer.Preset != Guess()) enabled = false;
    }

    private void Update()
    {
        if (PlayerPrefs.HasKey(ChosenKey)) { enabled = false; return; }   // the player was faster
        bool playing = Time.timeScale > 0f && !GameMenu.IsOpen && !CutsceneDirector.Busy && !MazraaBenchmark.Running && (UIManager.Instance == null || !UIManager.Instance.IsUIOpened);
        if (!playing) { settle = Mathf.Max(settle, 2f); return; }
        float dt = Time.unscaledDeltaTime;
        if (settle > 0f) { settle -= Mathf.Min(dt, 0.1f); return; }
        float ms = PerfOverlay.GpuMsNow > 0f ? PerfOverlay.GpuMsNow : dt * 1000f;
        sum += Mathf.Min(ms, 100f); frames++;   // one loading hitch does not decide
        measured += dt;
        if (measured < MeasureSeconds || frames < 20) return;
        Apply(sum / frames, PerfOverlay.GpuMsNow > 0f);
        enabled = false;
    }

    public static void Apply(float ms, bool gpuTime)
    {
        int from = GraphicsEnhancer.Preset, to = Choose(from, ms, gpuTime);
        if (!PlayerPrefs.HasKey("mazraa.settings.dynRes")) GameSettings.DynamicResTarget = Target(to, from, ms);
        Done = true;
        Debug.Log("[AutoQuality] " + ms.ToString("0.0") + " ms " + (gpuTime ? "GPU" : "frame") + " on " + GameSettings.PresetName(from) + " -> " + GameSettings.PresetName(to));
        if (to == from) return;
        GraphicsEnhancer.SetPreset(to);
        if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(Loc.T("Graphics set for this PC: {0}", UiText.T(GameSettings.PresetName(to))));
    }

    /// <summary>Settings / G key: from now on this is the player's choice.</summary>
    public static void PlayerChose() { PlayerPrefs.SetInt(ChosenKey, 1); }
}
