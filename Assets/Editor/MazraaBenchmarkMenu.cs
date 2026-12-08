using UnityEditor;
using UnityEngine;

/// <summary>
/// Mazraa > Benchmark: runs the 60 s fly-over benchmark (MazraaBenchmark) in play mode, entering play mode first when
/// needed. Results are appended to persistentDataPath/BENCHMARK.md (Mazraa > Benchmark results opens it).
/// Editor numbers include editor overhead; benchmark a Windows build (-mazraa-benchmark) for real figures.
/// </summary>
[InitializeOnLoad]
public static class MazraaBenchmarkMenu
{
    private const string Pending = "Mazraa.BenchmarkPending";

    static MazraaBenchmarkMenu()
    {
        EditorApplication.playModeStateChanged += s =>
        {
            if (s != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            SessionState.SetBool(Pending, false);
            MazraaBenchmark.Run(MazraaBenchmark.DefaultSeconds, 8f);   // give the scene time to build
        };
    }

    [MenuItem("Mazraa/Benchmark/Run 60 s fly-over")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) { MazraaBenchmark.Run(MazraaBenchmark.DefaultSeconds, 1f); return; }
        SessionState.SetBool(Pending, true);
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Mazraa/Benchmark/Open results (BENCHMARK.md)")]
    public static void Open()
    {
        if (System.IO.File.Exists(MazraaBenchmark.LogPath)) EditorUtility.OpenWithDefaultApp(MazraaBenchmark.LogPath);
        else Debug.Log("[Benchmark] No results yet: " + MazraaBenchmark.LogPath);
    }
}
