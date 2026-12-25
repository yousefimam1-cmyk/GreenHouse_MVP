using System;
using UnityEngine;

/// <summary>
/// Calls Draw in OnGUI. Unity runs its old GUI system (two events and garbage every frame) for every enabled component
/// that has an OnGUI method, even when nothing is drawn: keep OnGUI here and switch this component off meanwhile.
/// </summary>
public class GuiHost : MonoBehaviour
{
    public Action Draw;
    private void Awake() => useGUILayout = false;   // GUI.* only, no GUILayout: skips the layout event
    private void OnGUI() => Draw?.Invoke();

    /// <summary>Make (once) and switch the host.</summary>
    public static void Show(ref GuiHost host, GameObject on, Action draw, bool visible)
    {
        if (host == null) { if (!visible) return; host = on.AddComponent<GuiHost>(); host.Draw = draw; }
        if (host.enabled != visible) host.enabled = visible;
    }
}
