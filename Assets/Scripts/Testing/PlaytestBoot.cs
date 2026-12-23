#if UNITY_5_3_OR_NEWER
using System;
using System.Reflection;
using UnityEngine;

/// <summary>
/// Starts the robot playtester (SladePlaytest) only when the player runs with the command-line flag -mazraa-playtest.
/// Without the flag this does nothing. When the test rig has put a freshly compiled MazraaPlaytestHot.dll into the
/// game's own Managed folder, that copy of SladePlaytest is used, so new test steps need no new Unity build.
/// </summary>
public static class PlaytestBoot
{
    public const string Flag = "-mazraa-playtest";
    public static bool Active { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        string[] args;
        try { args = Environment.GetCommandLineArgs(); } catch (Exception) { return; }
        if (Array.IndexOf(args, Flag) < 0) return;
        Active = true;
        Type t = typeof(SladePlaytest);
        try
        {
            var hot = Assembly.Load("MazraaPlaytestHot").GetType("SladePlaytest");
            if (hot != null) t = hot;
        }
        catch (Exception e) { Debug.Log("[Playtest] built-in steps (" + e.GetType().Name + ")"); }
        var go = new GameObject("Slade Playtest");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent(t);
        Debug.Log("[Playtest] started from " + t.Assembly.GetName().Name);
    }
}
#endif
