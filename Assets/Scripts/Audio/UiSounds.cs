using UnityEngine;

/// <summary>Small wooden ticks for menus (Settings > Sound > Menus). Names: ui_move, ui_click, ui_back, ui_open, ui_error.</summary>
public static class UiSounds
{
    private static AudioSource source;
    private static float lastMove = -1f;
    /// <summary>For tests: what played last and how many.</summary>
    public static string Last { get; private set; } = "";
    public static int Count { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { source = null; lastMove = -1f; Last = ""; Count = 0; }

    public static void Play(string name)
    {
        float vol = GameSettings.UiVolume;
        if (vol <= 0f) return;
        if (name == "ui_move") { if (Time.unscaledTime - lastMove < 0.05f) return; lastMove = Time.unscaledTime; }   // a fast mouse sweep is not a rattle
        var clip = ProceduralAudio.Get(name);
        if (clip == null) return;
        if (source == null)
        {
            var go = new GameObject("Menu Sounds");
            go.transform.SetParent(MusicDirector.Ensure().transform, false);
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false; source.spatialBlend = 0f; source.priority = 10;
        }
        source.PlayOneShot(clip, vol);
        Last = name; Count++;
    }
}
