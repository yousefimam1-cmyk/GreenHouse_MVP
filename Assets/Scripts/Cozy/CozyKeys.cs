using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

/// <summary>
/// All keyboard reads of the cozy features in one place (C look, J book (journal), K learn, X place decor, 0-4 panel choices,
/// Up/Down in panels). Only one cozy panel is open at a time, so the panel keys never clash.
/// </summary>
public static class CozyKeys
{
    public static bool Down(string key)
    {
        if (PadDown(key)) return true;
        var kb = Keyboard.current;
        if (kb == null) return false;
        switch (key)
        {
            case "c": return kb.cKey != null && kb.cKey.wasPressedThisFrame;
            case "j": return kb.jKey != null && kb.jKey.wasPressedThisFrame;
            case "k": return kb.kKey != null && kb.kKey.wasPressedThisFrame;
            case "x": return kb.xKey != null && kb.xKey.wasPressedThisFrame;
            case "e": return kb.eKey != null && kb.eKey.wasPressedThisFrame;
            case "esc": return (kb.escapeKey != null && kb.escapeKey.wasPressedThisFrame) || (kb.tabKey != null && kb.tabKey.wasPressedThisFrame);
            case "z": return kb.zKey != null && kb.zKey.wasPressedThisFrame;
            case "0": return kb.digit0Key != null && kb.digit0Key.wasPressedThisFrame;
            case "1": return kb.digit1Key != null && kb.digit1Key.wasPressedThisFrame;
            case "2": return kb.digit2Key != null && kb.digit2Key.wasPressedThisFrame;
            case "3": return kb.digit3Key != null && kb.digit3Key.wasPressedThisFrame;
            case "4": return kb.digit4Key != null && kb.digit4Key.wasPressedThisFrame;
            case "up": return kb.upArrowKey != null && kb.upArrowKey.wasPressedThisFrame;
            case "down": return kb.downArrowKey != null && kb.downArrowKey.wasPressedThisFrame;
        }
        return false;
    }

    /// <summary>
    /// The same keys on a controller (these panels used to be keyboard only: opened with A, impossible to leave).
    /// B = Esc, A = E, D-pad up / right / down / left = 1 / 2 / 3 / 4 (PadLabels writes that on the panels).
    /// </summary>
    private static bool PadDown(string key)
    {
        var p = Gamepad.current;
        if (p == null) return false;
        switch (key)
        {
            case "esc": return P(p.buttonEast);
            case "e": return P(p.buttonSouth);
            case "1": return P(p.dpad.up);
            case "2": return P(p.dpad.right);
            case "3": return P(p.dpad.down);
            case "4": return P(p.dpad.left);
            case "0": return P(p.buttonWest);
            case "up": case "down": return false;   // LearnMode reads MenuNav for lists
        }
        return false;
    }

    private static bool P(ButtonControl b) => b != null && b.wasPressedThisFrame;

    /// <summary>Panel text for the device in use: on a pad "[1]", a leading "1  " / "1)" and "[Esc]" become the pad's buttons.</summary>
    public static string PadLabels(string text)
    {
        if (string.IsNullOrEmpty(text) || !GameInput.UsingGamepad) return text;
        for (int n = 1; n <= 4; n++)
        {
            string key = "[" + Pad(n) + "]";
            if (text.StartsWith(n + "  ") || text.StartsWith(n + ")  ")) return key + text.Substring(text.IndexOf(' '));
            text = text.Replace("[" + n + "]", key);
        }
        if (text.StartsWith("0  ")) return "[" + KeyPrompt.Plain(Glyphs.PadLabel(Glyphs.Pad.West)) + "]" + text.Substring(1);
        string ends = "[" + Pad(1) + Pad(2) + Pad(3) + "]", back = "[" + KeyPrompt.Plain(Glyphs.PadLabel(Glyphs.Pad.East)) + "]";
        return text.Replace("[1-3]", ends).Replace("[0]", "[" + KeyPrompt.Plain(Glyphs.PadLabel(Glyphs.Pad.West)) + "]").Replace("[Up/Down]", "[" + KeyPrompt.Plain(Glyphs.PadLabel(Glyphs.Pad.LStick)) + "]")
            .Replace("[C/Esc]", back).Replace("[K/Esc]", back).Replace("[J/Esc]", back).Replace("[E/Esc]", back).Replace("[U]", back).Replace("[Esc]", back);
    }

    private static string Pad(int digit) => digit == 1 ? "↑" : digit == 2 ? "→" : digit == 3 ? "↓" : "←";

    /// <summary>1..4 pressed this frame, else 0.</summary>
    public static int Digit()
    {
        if (Down("1")) return 1;
        if (Down("2")) return 2;
        if (Down("3")) return 3;
        if (Down("4")) return 4;
        return 0;
    }

    /// <summary>True when gameplay keys may open a cozy panel (no other panel open, not paused).</summary>
    public static bool Free => Time.timeScale > 0f && !BuildMode.IsOpen && (UIManager.Instance == null || !UIManager.Instance.IsUIOpened) && UIManager.PanelClosedFrame != Time.frameCount;
}
