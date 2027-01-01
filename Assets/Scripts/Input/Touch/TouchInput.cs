using UnityEngine;

/// <summary>Which hands-on device leads now. The game shows only what belongs to it (touch buttons, pad glyphs or keys).</summary>
public enum InputDeviceKind { KeyboardMouse, Gamepad, Touch }

/// <summary>
/// What the touch layer gives the game each frame. Discrete buttons go through TouchKeys (same keys, same actions);
/// sticks, look and pedals are read from here. All of it is zero while Active is false, so a PC never notices it.
/// </summary>
public static class TouchInput
{
    /// <summary>Touch is the device in use: buttons are on screen, prompts name no keys.</summary>
    public static bool Active { get; private set; }
    /// <summary>This device has a touch screen we use (phone, tablet, or forced for tests).</summary>
    public static bool Available { get; set; }

    public static Vector2 Move { get; internal set; }
    public static bool Sprint { get; internal set; }
    public static float Throttle { get; internal set; }   // + gas, - brake / reverse
    public static float Steer { get; internal set; }
    /// <summary>Frame in which a tap that was no button landed (title screen: "tap to start").</summary>
    public static int TapFrame { get; internal set; } = -10;
    public static bool Tapped => Active && Time.frameCount - TapFrame <= 1;
    /// <summary>The finger was moving a page: the row under it was not clicked.</summary>
    public static bool SwallowClick { get; internal set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Active = Available = SwallowClick = false; TapFrame = -10; Clear(); }

    public static void Clear() { Move = Vector2.zero; Sprint = false; Throttle = Steer = 0f; }

    /// <summary>
    /// The last device used wins. touched beats the rest (a finger also moves some mice). A phone starts on touch.
    /// Returns true when it changed.
    /// </summary>
    public static bool Track(bool touched, bool padUsed, bool keysUsed)
    {
        bool now = Active;
        if (!Available) now = false;
        else if (touched) now = true;
        else if (padUsed || keysUsed) now = false;
        if (now == Active) return false;
        Active = now;
        if (!now) { Clear(); TouchKeys.ReleaseAll(); }
        return true;
    }

    /// <summary>Phones and tablets start on touch before anything was pressed.</summary>
    public static void Begin(bool available) { Available = available; Active = available; if (!available) Clear(); }

    /// <summary>Finger drag (pixels) to look degrees: x right, y down, like the mouse values of the controller.</summary>
    public static Vector2 LookDegrees(Vector2 pixels, float density, float sensitivity, bool invertY)
    {
        float k = 0.3f * sensitivity / Mathf.Max(0.1f, density);   // a thumb's width of screen (~100 dp) turns 30 degrees
        return new Vector2(pixels.x * k, pixels.y * k * (invertY ? 1f : -1f));
    }
}
