using System.Collections.Generic;
using UnityEngine;

public static partial class GameSettings
{
    // ================================================================== TOUCH (Settings > Controls on phones and tablets)
    public static bool LeftHanded { get => GetB("touchLeft", false); set => SetB("touchLeft", value); }
    public static readonly int[] TouchSizes = { 90, 100, 115, 130 };
    public static int TouchSize { get => Pick(TouchSizes, GetI("touchSize", 100), 100); set => SetI("touchSize", Pick(TouchSizes, value, 100)); }
    /// <summary>Touch button strength in percent (lower = more of the game shines through).</summary>
    public static readonly int[] TouchOpacities = { 40, 60, 80, 100 };
    public static int TouchOpacity { get => Pick(TouchOpacities, GetI("touchAlpha", 80), 80); set => SetI("touchAlpha", Pick(TouchOpacities, value, 80)); }
    public static readonly string[] TouchSteerNames = { "Slider", "Buttons", "Tilt" };
    public static int TouchSteering { get => Mathf.Clamp(GetI("touchSteer", 0), 0, 2); set => SetI("touchSteer", Mathf.Clamp(value, 0, 2)); }
    public static float TouchLook { get => Get("touchLook", 1f); set => Set("touchLook", Mathf.Clamp(Mathf.Round(value * 10f) / 10f, 0.3f, 3f)); }
    /// <summary>0 Auto (on under 20 % without a charger), 1 Off, 2 On.</summary>
    public static readonly string[] BatterySaverNames = { "Auto", "Off", "On" };
    public static int BatterySaver { get => Mathf.Clamp(GetI("battery", 0), 0, 2); set => SetI("battery", Mathf.Clamp(value, 0, 2)); }

    public static void ResetTouchDefaults() => Delete("touchLeft", "touchSize", "touchAlpha", "touchSteer", "touchLook", "battery");

    /// <summary>Settings > Controls on a touch screen: the touch rows first, mouse and key rows gone.</summary>
    public static List<MenuRow> TouchRows(List<MenuRow> rows)
    {
        if (!TouchInput.Active) return rows;
        var t = new List<MenuRow>
        {
            MenuRow.Setting(() => UiText.T("Left-handed layout"), () => UiText.T(LeftHanded ? "On" : "Off"), d => LeftHanded = !LeftHanded),
            MenuRow.Setting(() => UiText.T("Button size"), () => TouchSize + "%", d => TouchSize = Cycle(TouchSizes, TouchSize, d)),
            MenuRow.Setting(() => UiText.T("Button strength"), () => TouchOpacity + "%", d => TouchOpacity = Cycle(TouchOpacities, TouchOpacity, d)),
            MenuRow.Setting(() => UiText.T("Look speed"), () => "x" + TouchLook.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture), d => TouchLook = TouchLook + d * 0.1f),
            MenuRow.Setting(() => UiText.T("Steer with"), () => UiText.T(TouchSteerNames[TouchSteering]), d => TouchSteering = (TouchSteering + d + 3) % 3),
            MenuRow.Setting(() => UiText.T("Vibration"), () => UiText.T(Vibration ? "On" : "Off"), d => { Vibration = !Vibration; if (Vibration) TouchHaptics.Play(30); }),
            MenuRow.Setting(() => UiText.T("Battery saver"), () => UiText.T(BatterySaverNames[BatterySaver]), d => BatterySaver = (BatterySaver + d + 3) % 3),
            MenuRow.Setting(() => UiText.T("Invert Y axis"), () => UiText.T(InvertY ? "On" : "Off"), d => InvertY = !InvertY),
            MenuRow.Setting(() => UiText.T("Steering sensitivity"), () => "x" + SteeringSensitivity.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture), d => SteeringSensitivity = SteeringSensitivity + d * 0.1f),
            MenuRow.Setting(() => UiText.T("Camera"), () => UiText.T(ThirdPerson ? "Third person" : "First person"), d => ThirdPersonView.SetMode(!ThirdPerson)),
        };
        return t;
    }
}
