using System;
using System.IO;
using UnityEngine;

/// <summary>
/// One running copy of the game per save folder. The first copy holds mazraa.lock open while it runs (the system frees it
/// even after a crash); a second copy finds it taken, never writes a save, says so and closes. The co-op tests run two
/// copies on purpose and pass -mazraa-coop: those skip the lock.
/// </summary>
public static class SingleInstance
{
    public const string CoopFlag = "-mazraa-coop";
    private static FileStream held;

    /// <summary>True in a second copy: SaveData and SaveSlots must not touch the disk.</summary>
    public static bool IsSecondCopy { get; private set; }
    public static string LockPath => Path.Combine(Application.persistentDataPath, "mazraa.lock");

#if !UNITY_EDITOR && (UNITY_STANDALONE || UNITY_WSA)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Boot()
    {
        string[] args;
        try { args = Environment.GetCommandLineArgs(); } catch (Exception) { args = new string[0]; }
        Claim(args);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CloseSecondCopy()
    {
        if (!IsSecondCopy) return;
        Debug.LogWarning("[SingleInstance] The game is already running; this copy closes so the farm is not overwritten.");
#if UNITY_STANDALONE_WIN
        try { MessageBox(IntPtr.Zero, Loc.Raw("Mazraa is already running. Close the other window first."), "Mazraa", 0x40); } catch (Exception) { }
#endif
        Application.Quit();
    }
#endif
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, EntryPoint = "MessageBoxW")]
    private static extern int MessageBox(IntPtr window, string text, string title, uint type);
#endif

    /// <summary>Take the lock. False when another copy has it.</summary>
    public static bool Claim(string[] args)
    {
        IsSecondCopy = false;
        if (held != null || Array.IndexOf(args, CoopFlag) >= 0) return true;
        try { held = new FileStream(LockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException) { IsSecondCopy = File.Exists(LockPath); }   // taken; a folder that cannot be written at all is another problem
        catch (Exception e) { Debug.LogWarning("[SingleInstance] No lock: " + e.Message); }
        return !IsSecondCopy;
    }

    /// <summary>Let go of the lock (tests).</summary>
    public static void Release() { if (held != null) held.Dispose(); held = null; IsSecondCopy = false; }
}
