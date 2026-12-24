using System;
using UnityEngine;

/// <summary>
/// Phone manners: leaving the app saves the farm at once and pauses it (Android may close a hidden app without a word),
/// the back button goes one step back, the screen stays awake only while playing, and the battery saver halves the frame
/// rate. Runs everywhere, acts only where touch is available.
/// </summary>
[MazraaSystem(94)]
public class MobileLifecycle : MonoBehaviour
{
    public static MobileLifecycle Instance { get; private set; }
    /// <summary>Seconds without a touch until the screen may sleep.</summary>
    public const float AwakeSeconds = 180f;
    public const int NormalFps = 60, SaverFps = 30;
    public int Saves { get; private set; }
    public static bool Saving { get; private set; }

    private float checkTimer;
    private static float lastInput;

    private void Awake() => Instance = this;
    private void OnDestroy() { if (Instance == this) Instance = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Saving = false; lastInput = 0f; }

    private void OnApplicationPause(bool paused) { if (paused) { Leave(); leftAt = System.DateTime.UtcNow; } else { lastInput = Time.unscaledTime; if ((System.DateTime.UtcNow - leftAt).TotalSeconds > 60) greeted = false; } }
    private DateTime leftAt = DateTime.UtcNow;
    private bool greeted;
    private float playing;

    /// <summary>
    /// The one thing worth doing in the next five minutes, for somebody who plays in short breaks: ripe beds, thirsty
    /// animals, else the current goal. Translated.
    /// </summary>
    public static string NextThing()
    {
        int ripe = 0;
        if (GameManager.Instance != null)
            foreach (var g in GameManager.Instance.Greenhouses) if (g != null) foreach (var b in g.Cropbeds) if (b != null && b.IsReadyToHarvest) ripe++;
        if (ripe > 0) return Loc.T("Ready to harvest: {0} beds", ripe);
        var pen = AnimalPen.Instance; var herd = HerdManager.Instance;
        if (pen != null && herd != null && herd.Animals.Count > 0 && pen.WaterLevel < 0.2f) return Loc.T("The animals need water");
        var mm = MissionManager.Instance;
        return mm != null && mm.Current != null ? Loc.Display(Loc.Raw("Next") + ": " + MissionManager.Title(mm.Current)) : null;
    }

    // Two quiet seconds after coming back into the game: say it once.
    private void Greet()
    {
        if (greeted || !TouchInput.Active) return;
        bool free = Time.timeScale > 0f && !GameMenu.IsOpen && UIManager.Instance != null && !UIManager.Instance.IsUIOpened;
        playing = free ? playing + Time.unscaledDeltaTime : 0f;
        if (playing < 2f) return;
        greeted = true; playing = 0f;
        string s = NextThing();
        if (!string.IsNullOrEmpty(s)) UIManager.Instance.ShowAlertMessage(s);
    }

    /// <summary>The app goes to the background: let go of all buttons, save, pause.</summary>
    public void Leave()
    {
        if (!TouchInput.Available) return;
        if (TouchControls.Instance != null) TouchControls.Instance.LetGo();
        SaveNow();
        // a farm with visitors keeps running for them; the pause menu waits for the player either way
        if (!GameMenu.IsOpen && GameMenu.Instance != null && !NetSession.IsOnline && (UIManager.Instance == null || !UIManager.Instance.IsUIOpened)
            && (CutsceneDirector.Instance == null || !CutsceneDirector.Instance.IsPlaying)) GameMenu.Instance.Open(GameMenu.Mode.Pause);
    }

    /// <summary>Everything that is normally written later (fields, beds, power and water, slot), written now.</summary>
    public void SaveNow()
    {
        try
        {
            if (FarmFields.Instance != null) FarmFields.Instance.SaveAll();
            if (GameManager.Instance != null) GameManager.Instance.SaveBeds();
            if (UtilityGrid.Instance != null) UtilityGrid.Instance.Save();
        }
        catch (Exception e) { Debug.LogException(e); }   // one broken system must not lose the rest
        // the title screen has no farm in play yet: only the file, never a slot
        if (GameMenu.Instance != null && GameMenu.Instance.CurrentMode == GameMenu.Mode.Main) SaveData.Flush(true);
        else SaveSlots.Autosave();
        SaveData.WaitForWrite();
        PlayerPrefs.Save();
        Saves++;
    }

    public static void Touched() => lastInput = Time.unscaledTime;

    private void Update()
    {
        if (!TouchInput.Available) return;
        Greet();
        checkTimer -= Time.unscaledDeltaTime;
        if (checkTimer > 0f) return;
        checkTimer = 2f;
        int want = Time.timeScale > 0f && Time.unscaledTime - lastInput < AwakeSeconds ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
        if (Screen.sleepTimeout != want) Screen.sleepTimeout = want;
        bool saver = WantSaver(GameSettings.BatterySaver, SystemInfo.batteryLevel, SystemInfo.batteryStatus == BatteryStatus.Discharging);
        int fps = FrameRate(GameSettings.FpsLimit);
        if (saver != Saving || Application.targetFrameRate != fps) { Saving = saver; Application.targetFrameRate = FrameRate(GameSettings.FpsLimit); }
    }

    /// <summary>mode 0 auto, 1 off, 2 on. level -1 = unknown.</summary>
    public static bool WantSaver(int mode, float level, bool discharging) => mode == 2 || (mode == 0 && discharging && level >= 0f && level < 0.2f);

    /// <summary>Frame rate for the player's FPS limit on this device (SettingsApplier / GameSettings use it too).</summary>
    public static int FrameRate(int limit)
    {
        if (!TouchInput.Available) return limit > 0 ? limit : -1;
        int f = limit > 0 ? limit : NormalFps;
        return Saving ? Mathf.Min(f, SaverFps) : f;
    }

    /// <summary>Android's back button on the title screen: to the home screen, the game stays in memory.</summary>
    public static void ToBackground()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity")) activity.Call<bool>("moveTaskToBack", true);
        }
        catch (Exception e) { Debug.LogWarning("[Mobile] back: " + e.Message); }
#endif
    }
}

/// <summary>Short ticks of the phone's motor (Settings > Vibration). Handheld.Vibrate alone buzzes half a second.</summary>
public static class TouchHaptics
{
    public static int Count { get; private set; }
#if UNITY_ANDROID && !UNITY_EDITOR
    private static AndroidJavaObject motor;
    private static bool looked, effects;
#endif

    /// <summary>ms 10 = a tick on a button, 30 = a firm bump, 60 = a hit.</summary>
    public static void Play(int ms, float strength = 0.5f)
    {
        if (!TouchInput.Active || !GameSettings.Vibration || ms <= 0) return;
        Count++;
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            if (!looked)
            {
                looked = true;
                using (var version = new AndroidJavaClass("android.os.Build$VERSION")) effects = version.GetStatic<int>("SDK_INT") >= 26;
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity")) motor = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                if (motor != null && !motor.Call<bool>("hasVibrator")) motor = null;
            }
            if (motor == null) { if (ms >= 60) Handheld.Vibrate(); return; }   // also makes Unity add the VIBRATE permission to the manifest
            if (!effects) { motor.Call("vibrate", (long)ms); return; }
            using (var type = new AndroidJavaClass("android.os.VibrationEffect"))
            using (var effect = type.CallStatic<AndroidJavaObject>("createOneShot", (long)ms, Mathf.Clamp(Mathf.RoundToInt(strength * 255f), 1, 255))) motor.Call("vibrate", effect);
        }
        catch (Exception) { motor = null; }
#endif
    }
}

/// <summary>The phone's own keyboard for the few things that are typed (join code, address, chat).</summary>
public static class TouchTyping
{
    private static TouchScreenKeyboard board;
    private static Action<string> done;
    private static bool wasTyping;
    public static bool Open => board != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { board = null; done = null; }

    public static bool Supported => TouchInput.Available && TouchScreenKeyboard.isSupported;

    public static void Ask(string start, string hint, int max, TouchScreenKeyboardType type, Action<string> onDone)
    {
        if (!Supported || board != null) return;
        done = onDone;
        board = TouchScreenKeyboard.Open(start ?? "", type, false, false, false, false, hint ?? "", max);
        wasTyping = NetSession.Typing;
        NetSession.Typing = true;   // game keys wait
    }

    public static void Tick()
    {
        if (board == null || board.status == TouchScreenKeyboard.Status.Visible) return;
        string text = board.text; bool ok = board.status == TouchScreenKeyboard.Status.Done;
        var act = done;
        board = null; done = null;
        NetSession.Typing = wasTyping;
        if (ok && act != null) act(text ?? "");
    }

    /// <summary>"192.168.1.20" -> its four parts, or null.</summary>
    public static int[] Address(string typed)
    {
        string[] p = (typed ?? "").Trim().Split('.');
        if (p.Length != 4) return null;
        var r = new int[4];
        for (int i = 0; i < 4; i++) if (!int.TryParse(p[i], out r[i]) || r[i] < 0 || r[i] > 255) return null;
        return r;
    }

    /// <summary>What a friend sent ("Join: ab3 9kf") to a join code, or null when there is none in it.</summary>
    public static string Code(string typed)
    {
        string all = JoinCodes.Normalize(typed);
        if (JoinCodes.IsValid(all)) return all;
        string[] words = (typed ?? "").Split(' ', '\n', '\t', ':', ',', '.');
        for (int i = words.Length - 1; i >= 0; i--) if (JoinCodes.IsValid(words[i])) return JoinCodes.Normalize(words[i]);
        for (int i = words.Length - 2; i >= 0; i--) if (JoinCodes.IsValid(words[i] + words[i + 1])) return JoinCodes.Normalize(words[i] + words[i + 1]);
        return null;
    }
}
