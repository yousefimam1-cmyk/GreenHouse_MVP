using UnityEngine;

/// <summary>
/// Sleep through the night: from 18:00 the HUD offers [Z] (also in the pause menu, for gamepad and touch) to jump to 06:00.
/// The skipped hours still pass for crops, beds, animals and the power grid (WorldClock.Sleep). Staying up is a real
/// choice: the night can be worked or fished. Not available in co-op while others are on the farm (the day is shared).
/// </summary>
[MazraaSystem(71)]
public class SleepSystem : MonoBehaviour
{
    public static SleepSystem Instance { get; private set; }
    private static readonly System.Func<string> Line = () => Instance != null ? Instance.HudLine() : null;

    private void Awake()
    {
        Instance = this;
        if (!HudLines.Status.Contains(Line)) HudLines.Status.Add(Line);
    }
    private void OnDestroy() { if (Instance == this) Instance = null; HudLines.Status.Remove(Line); }

    private static bool Alone => !NetSession.IsClient && !NetSession.IsHost;

    /// <summary>From 18:00; from 17:00 once the house has its roof (project "house").</summary>
    public static bool CanSleepNow(WorldClock c) => c.IsNight || (c.DayProgress >= 11f / 24f && FarmProjects.Instance != null && FarmProjects.Instance.Ready("house") > 0);

    /// <summary>English Loc key why sleeping is not possible now, or null.</summary>
    public string BlockReason()
    {
        var c = WorldClock.Instance;
        if (c == null || !CanSleepNow(c)) return "You can sleep from 18:00";
        if (!Alone) return "You can't sleep while others are playing on the farm";
        return null;
    }

    public bool TrySleep()
    {
        string why = BlockReason();
        if (why != null) { Say(Loc.T(why)); return false; }
        if (!WorldClock.Instance.Sleep()) return false;
        Say(Loc.T("Good morning! You slept until 06:00"));
        return true;
    }

    private void Update()
    {
        if (!CozyKeys.Down("z") || BuildMode.IsOpen || Time.timeScale == 0f || NetSession.Typing || GameMenu.IsOpen || Vehicle.Current != null) return;
        if (UIManager.Instance != null && UIManager.Instance.IsUIOpened) return;
        TrySleep();
    }

    private string HudLine() => BlockReason() == null ? Loc.T("[{0}] Sleep until morning", "Z") : null;

    private static void Say(string msg) { if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(msg); }
}
