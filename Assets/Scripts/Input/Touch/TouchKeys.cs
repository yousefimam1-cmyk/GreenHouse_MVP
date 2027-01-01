using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>
/// The touch buttons press the same keys as a keyboard, on a keyboard device of their own. So a tap runs exactly the
/// action system the PC uses (E, rebinding included) and every screen that reads keys works by touch without changes.
/// A tap shorter than a frame still reaches the game: each key stays down for at least one whole frame.
/// </summary>
public static class TouchKeys
{
    private class K { public Key key; public bool want, sent; public int sinceFrame; }
    private static readonly List<K> keys = new List<K>();
    private static readonly List<Key> down = new List<Key>();
    private static Keyboard device;

    /// <summary>The keyboard the touch layer types on (null until used). GameInput ignores it when it looks for a real one.</summary>
    public static Keyboard Device => device;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { keys.Clear(); down.Clear(); tapPending.Clear(); device = null; }

    /// <summary>Many screens read Keyboard.current and stop when there is none (a phone has none).</summary>
    public static void EnsureDevice()
    {
        if (device == null) device = InputSystem.AddDevice<Keyboard>();
    }

    private static K Slot(Key key)
    {
        for (int i = 0; i < keys.Count; i++) if (keys[i].key == key) return keys[i];
        var k = new K { key = key };
        keys.Add(k);
        return k;
    }

    public static void Down(Key key) { if (key == Key.None) return; Slot(key).want = true; }
    /// <summary>Let go. A press that was not sent yet is still sent for one frame.</summary>
    public static void Up(Key key)
    {
        if (key == Key.None) return;
        var k = Slot(key);
        if (k.want && !k.sent) { Tap(key); return; }
        k.want = false; tapPending.Remove(key);
    }
    private static readonly List<Key> tapPending = new List<Key>();
    /// <summary>Press and let go (one frame down).</summary>
    public static void Tap(Key key) { if (key == Key.None) return; Slot(key).want = true; if (!tapPending.Contains(key)) tapPending.Add(key); }
    public static void ReleaseAll() { tapPending.Clear(); for (int i = 0; i < keys.Count; i++) keys[i].want = false; }

    /// <summary>Once per frame: send what changed.</summary>
    public static void Tick(int frame)
    {
        bool changed = false;
        for (int i = 0; i < keys.Count; i++)
        {
            var k = keys[i];
            if (k.want && !k.sent) { k.sent = true; k.sinceFrame = frame; changed = true; }
            else if (k.sent && frame > k.sinceFrame)
            {
                int t = tapPending.IndexOf(k.key);
                if (t >= 0) { tapPending.RemoveAt(t); k.want = false; }
                if (!k.want) { k.sent = false; changed = true; }
            }
        }
        if (!changed) return;
        EnsureDevice();
        down.Clear();
        for (int i = 0; i < keys.Count; i++) if (keys[i].sent) down.Add(keys[i].key);
        InputSystem.QueueStateEvent(device, new KeyboardState(down.ToArray()));
    }

    // ---------------------------------------------------------------- names

    /// <summary>"&lt;Keyboard&gt;/leftCtrl", "leftCtrl", "Ctrl", "E", "1" -> the key (Key.None when unknown).</summary>
    public static Key Parse(string name)
    {
        if (string.IsNullOrEmpty(name)) return Key.None;
        int s = name[0] == '<' ? name.LastIndexOf('/') : -1;   // a binding path; "W/S" in a text is no key
        string n = s >= 0 && s < name.Length - 1 ? name.Substring(s + 1) : name;
        if (n.Length == 1 && n[0] >= '0' && n[0] <= '9') n = "Digit" + n;
        switch (n)
        {
            case "Esc": n = "Escape"; break;
            case "Ctrl": n = "LeftCtrl"; break;
            case "Shift": n = "LeftShift"; break;
            case ",": n = "Comma"; break;
            case ".": n = "Period"; break;
            case "Plus": n = "Period"; break;    // cruise + / - sit on . and ,
            case "Minus": n = "Comma"; break;
        }
        Key k;
        return char.IsLetter(n[0]) && Enum.TryParse(n, true, out k) && Enum.IsDefined(typeof(Key), k) ? k : Key.None;
    }

    /// <summary>Key of a game action as it is bound now.</summary>
    public static Key Of(GameAction a) => Parse(GameInput.KeyPath(a));

    /// <summary>Key of a prompt token ("E" in "[E] Harvest"): the game action's current key when it is one, else the key itself.</summary>
    public static Key OfToken(string token)
    {
        Key k = Parse(token);
        if (k == Key.None) return k;
        bool driving = Vehicle.Current != null;
        int found = -1;
        for (int i = 0; i < GameInput.Count; i++)
        {
            if (Parse(GameInput.DefaultKeyPath((GameAction)i)) != k) continue;
            bool forDriving = i >= (int)GameAction.EngineToggle;   // F, Z, V... mean something else in a vehicle
            if (found < 0 || forDriving == driving) found = i;
        }
        return found < 0 ? k : Of((GameAction)found);
    }
}
