using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// "Look here": the middle mouse button (or PingLook from a touch button) puts a marker with your name where you look; everyone
/// on the farm sees it for a few seconds. Two quick calls stand at your feet: "Come to me" and "I need help".
/// Only a kind and a position travel; each platform draws its own marker.
/// </summary>
[MazraaSystem(73)]
public class CoopPing : MonoBehaviour
{
    public enum Kind { Look = 0, Come = 1, Help = 2 }
    public static CoopPing Instance { get; private set; }
    public const float Seconds = 8f, Range = 250f;

    public class Marker { public Kind kind; public ulong from; public Vector3 position; public float until; public GameObject go; }
    public readonly List<Marker> Markers = new List<Marker>();
    private float nextAllowed;

    private void Awake() => Instance = this;
    private void OnDestroy() { Clear(); if (Instance == this) Instance = null; }

    /// <summary>English Loc key.</summary>
    public static string Text(Kind k) => k == Kind.Come ? "Come to me" : k == Kind.Help ? "I need help" : "Look here";

    private void Update()
    {
        for (int i = Markers.Count - 1; i >= 0; i--)
            if (Time.unscaledTime >= Markers[i].until) { if (Markers[i].go != null) Destroy(Markers[i].go); Markers.RemoveAt(i); }
        if (!NetSession.IsOnline) { if (Markers.Count > 0) Clear(); return; }
        var mouse = Mouse.current;
        if (mouse != null && mouse.middleButton != null && mouse.middleButton.wasPressedThisFrame && !NetSession.Typing && (UIManager.Instance == null || !UIManager.Instance.IsUIOpened)) PingLook();
    }

    /// <summary>Mark the point in the middle of the view. False when there is nothing there or it is too soon.</summary>
    public bool PingLook()
    {
        var cam = Camera.main;
        if (cam == null || !cam.enabled) foreach (var c in FindObjectsByType<Camera>(FindObjectsSortMode.None)) if (c != null && c.enabled) { cam = c; break; }   // driving: the chase camera
        if (cam == null) return false;
        RaycastHit hit;
        if (!Physics.Raycast(cam.transform.position, cam.transform.forward, out hit, Range, ~((1 << 2) | (1 << 8)), QueryTriggerInteraction.Ignore)) return false;
        return Send(Kind.Look, hit.point);
    }

    public bool Call(Kind k)
    {
        var mp = MultiplayerManager.Instance;
        return mp != null && Send(k, mp.LocalPose().position);
    }

    public bool Send(Kind k, Vector3 at)
    {
        var mp = MultiplayerManager.Instance;
        if (mp == null || !NetSession.IsOnline || Time.unscaledTime < nextAllowed) return false;
        nextAllowed = Time.unscaledTime + 0.7f;
        mp.SendPing(k, at);
        Show(NetSession.Backend.LocalId, k, at);
        return true;
    }

    /// <summary>Draw a marker (own or received). One per player.</summary>
    public void Show(ulong from, Kind k, Vector3 at)
    {
        for (int i = Markers.Count - 1; i >= 0; i--) if (Markers[i].from == from) { if (Markers[i].go != null) Destroy(Markers[i].go); Markers.RemoveAt(i); }
        var mp = MultiplayerManager.Instance;
        string n = "";
        if (mp != null) mp.Players.TryGetValue(from, out n);
        Color c = k == Kind.Help ? new Color(1f, 0.35f, 0.25f) : k == Kind.Come ? new Color(0.4f, 0.8f, 1f) : new Color(1f, 0.75f, 0.2f);
        var go = new GameObject("Ping");
        go.transform.SetParent(transform, false);
        go.transform.position = at;
        var mat = Build.Mat(c, 0.2f, 0f, c * 1.5f);
        Build.Part(PrimitiveType.Cylinder, go.transform, new Vector3(0f, 1.4f, 0f), new Vector3(0.07f, 1.4f, 0.07f), mat, "Pole");
        Build.Part(PrimitiveType.Sphere, go.transform, new Vector3(0f, 2.95f, 0f), Vector3.one * 0.38f, mat, "Head");
        var tag = new GameObject("Tag");
        tag.transform.SetParent(go.transform, false);
        tag.transform.localPosition = new Vector3(0f, 3.6f, 0f);
        var t = tag.AddComponent<TextMeshPro>();
        t.alignment = TextAlignmentOptions.Center; t.fontSize = 4f; t.color = c; t.richText = false; t.textWrappingMode = TextWrappingModes.NoWrap;
        Loc.ExcludeFromScene(t);
        string words = Mp.Tr(Text(k));
        if (Mp.HasArabic(words + n) && Loc.ArabicFont != null) t.font = Loc.ArabicFont;
        t.text = (string.IsNullOrEmpty(n) ? "" : Mp.UserText(PlayerNames.Display(n)) + "\n") + words;
        tag.AddComponent<Billboard>();
        Markers.Add(new Marker { kind = k, from = from, position = at, until = Time.unscaledTime + Seconds, go = go });
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX();
    }

    private void Clear() { foreach (var m in Markers) if (m.go != null) Destroy(m.go); Markers.Clear(); }
}
