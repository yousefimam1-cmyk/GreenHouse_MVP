using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Mazraa > UX: one-click helpers for the UX pass. Nothing has to be wired by hand: CutsceneDirector, DaySummary and
/// FirstDayGuide are [MazraaSystem]s that GameManager adds at start and that build their own UI. These items only
/// check the cutscene data, preview a cutscene in play mode, show the day summary and reset the "seen" flags.
/// </summary>
public static class MazraaUxMenu
{
    private static readonly string[] Ids = { "arrival", "first_harvest", "first_vehicle", "day_end", "sandstorm", "egypt_teaser" };

    [MenuItem("Mazraa/UX/Validate cutscene data")]
    public static void Validate()
    {
        var all = new List<CutsceneDef>();
        foreach (var f in DataPacks.LoadAs<CutsceneFile>("Cutscenes")) if (f.cutscenes != null) all.AddRange(f.cutscenes);
        var errors = CutsceneMath.Validate(all);
        if (errors.Count == 0) Debug.Log("[Cutscenes] " + all.Count + " cutscenes, no problems.");
        else foreach (var e in errors) Debug.LogError("[Cutscenes] " + e);
        foreach (var c in all) Debug.Log("[Cutscenes] " + c.id + ": " + c.shots.Length + " shots, " + CutsceneMath.TotalSeconds(c).ToString("F1") + " s, trigger '" + c.trigger + "'");
    }

    private static void Play(int i)
    {
        if (!EditorApplication.isPlaying || CutsceneDirector.Instance == null) { Debug.LogWarning("[Cutscenes] Enter play mode in Blak_Pulse_Main and close the main menu first."); return; }
        if (!CutsceneDirector.Instance.Play(Ids[i])) Debug.LogWarning("[Cutscenes] '" + Ids[i] + "' was not found in Resources/Data/Cutscenes.");
    }

    [MenuItem("Mazraa/UX/Play cutscene/1 Arrival")] public static void Play0() => Play(0);
    [MenuItem("Mazraa/UX/Play cutscene/2 First harvest")] public static void Play1() => Play(1);
    [MenuItem("Mazraa/UX/Play cutscene/3 First vehicle")] public static void Play2() => Play(2);
    [MenuItem("Mazraa/UX/Play cutscene/4 Day end")] public static void Play3() => Play(3);
    [MenuItem("Mazraa/UX/Play cutscene/5 Sandstorm")] public static void Play4() => Play(4);
    [MenuItem("Mazraa/UX/Play cutscene/6 Egypt teaser")] public static void Play5() => Play(5);

    [MenuItem("Mazraa/UX/Skip the running cutscene")]
    public static void Skip() { if (EditorApplication.isPlaying && CutsceneDirector.Instance != null) CutsceneDirector.Instance.Skip(); }

    [MenuItem("Mazraa/UX/Show the day summary now (play mode)")]
    public static void ShowSummary()
    {
        if (!EditorApplication.isPlaying || DaySummary.Instance == null || WorldClock.Instance == null) { Debug.LogWarning("[UX] Enter play mode first."); return; }
        WorldClock.Instance.NextDay();   // the card opens for the day that just ended
    }

    [MenuItem("Mazraa/UX/Reset cutscene + first-day flags (this save)")]
    public static void ResetFlags()
    {
        foreach (var id in Ids) SaveData.DeleteKey(CutsceneDirector.SeenPrefix + id);
        SaveData.DeleteKey(FirstDayGuide.MaskKey); SaveData.DeleteKey(FirstDayGuide.DoneKey);
        SaveData.DeleteKey("mazraa.introSeen");
        SaveData.Flush(true);
        Debug.Log("[UX] Cutscenes, the story card and the first-day guide will show again on this save.");
    }

    [MenuItem("Mazraa/UX/Toggle Reduce motion")]
    public static void ToggleReduceMotion()
    {
        GameSettings.ReduceMotion = !GameSettings.ReduceMotion;
        Debug.Log("[UX] Reduce motion: " + (GameSettings.ReduceMotion ? "on" : "off"));
    }
}
