using UnityEngine;

/// <summary>
/// Volumes shared by every sound. The listener volume is written only here (PushMaster): saved Master x Settings > Master
/// volume x "mute in the background". Ambience and Effects are multipliers on top of the Sound page's sliders.
/// Dialogue() ducks music and ambience while someone speaks.
/// </summary>
public static class MazraaAudio
{
    private const string MasterKey = "mazraa.vol.master", AmbienceKey = "mazraa.vol.ambience", EffectsKey = "mazraa.vol.effects";

    public static float Master { get { return SaveData.GetFloat(MasterKey, 1f); } }
    public static float Ambience { get { return SaveData.GetFloat(AmbienceKey, 1f) * Mathf.Lerp(1f, 0.5f, Ducked); } }
    public static float Effects { get { return SaveData.GetFloat(EffectsKey, 1f); } }

    public static event System.Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Changed = null; Ducked = 0f; talkLeft = 0f; Focused = true; }

    public static void SetMaster(float v) { SaveData.SetFloat(MasterKey, Mathf.Clamp01(v)); Apply(); }
    public static void SetAmbience(float v) { SaveData.SetFloat(AmbienceKey, Mathf.Clamp01(v)); Apply(); }
    public static void SetEffects(float v) { SaveData.SetFloat(EffectsKey, Mathf.Clamp01(v)); Apply(); }

    /// <summary>Push the master volume to the listener (called at startup and on every change).</summary>
    public static void Apply()
    {
        PushMaster();
        SaveData.Save();
        Changed?.Invoke();
    }

    // ------------------------------------------------------------------ window focus
    /// <summary>False while another window is in front.</summary>
    public static bool Focused { get; private set; } = true;
    public static void SetFocus(bool focused) { Focused = focused; PushMaster(); }

    public static void PushMaster() =>
        AudioListener.volume = !Focused && GameSettings.MuteInBackground ? 0f : Master * GameSettings.MasterVolume;

    // ------------------------------------------------------------------ ducking under speech
    /// <summary>0 = normal, 1 = fully ducked (someone is speaking).</summary>
    public static float Ducked { get; private set; }
    public static bool Speaking => talkLeft > 0f;
    private static float talkLeft;

    /// <summary>Someone speaks (or a moment of quiet is due) for this many seconds: music and ambience step back, no piece starts.</summary>
    public static void Dialogue(float seconds) => talkLeft = Mathf.Max(talkLeft, seconds);

    /// <summary>Called once a frame by MusicDirector.</summary>
    public static void StepDuck(float dt)
    {
        talkLeft = Mathf.Max(0f, talkLeft - dt);
        bool talking = Speaking || (CutsceneDirector.Instance != null && CutsceneDirector.Instance.IsPlaying);
        Ducked = Mathf.MoveTowards(Ducked, talking ? 1f : 0f, dt * (talking ? 3f : 0.8f));
    }
}
