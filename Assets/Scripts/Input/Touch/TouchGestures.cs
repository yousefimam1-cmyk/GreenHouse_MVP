using System.Collections.Generic;
using UnityEngine;

// Touch gesture maths without any Unity input: everything here is fed with positions (screen pixels, y up) and times,
// so the headless tests drive it with made-up fingers.

/// <summary>Floating stick: the centre is where the thumb lands; pushing far past the rim forwards runs.</summary>
public class FloatingStick
{
    public const float Dead = 0.12f, RunAt = 1.3f, WalkAt = 0.85f, FollowAt = 1.6f;
    public float radius = 100f;
    public bool Held { get; private set; }
    public Vector2 Origin { get; private set; }
    public Vector2 Knob { get; private set; }      // on screen, never outside the rim
    public Vector2 Value { get; private set; }     // -1..1 after the dead zone
    public bool Run { get; private set; }

    public void Down(Vector2 p) { Held = true; Origin = Knob = p; Value = Vector2.zero; Run = false; }

    public void Move(Vector2 p)
    {
        if (!Held) return;
        float dx = p.x - Origin.x, dy = p.y - Origin.y, d = Mathf.Sqrt(dx * dx + dy * dy), m = d / radius;
        if (d < 1e-3f) { Knob = Origin; Value = Vector2.zero; Run = false; return; }
        float nx = dx / d, ny = dy / d;
        if (m > FollowAt) { Origin = new Vector2(p.x - nx * radius * FollowAt, p.y - ny * radius * FollowAt); m = FollowAt; }   // the stick follows a long drag, so turning back answers at once
        float c = Mathf.Min(m, 1f), v = c <= Dead ? 0f : (c - Dead) / (1f - Dead);
        Knob = new Vector2(Origin.x + nx * c * radius, Origin.y + ny * c * radius);
        Value = new Vector2(nx * v, ny * v);
        bool forward = ny > 0.5f;
        if (!forward || m < WalkAt) Run = false; else if (m > RunAt) Run = true;
    }

    public void Up() { Held = false; Value = Vector2.zero; Run = false; Knob = Origin; }
}

/// <summary>Tap / long press on one button. With no hold action the press acts at once; with one it waits for the finger.</summary>
public class HoldPress
{
    public const float HoldSeconds = 0.45f;
    public enum Result { None, Tap, Hold }
    private float downAt = -1f;
    private bool fired;
    public bool Held => downAt >= 0f;
    /// <summary>Ring around the button: 0..1 towards the long press.</summary>
    public float Progress(float now) => Held && !fired ? Mathf.Clamp01((now - downAt) / HoldSeconds) : 0f;
    public void Down(float now) { downAt = now; fired = false; }
    public Result Tick(float now)
    {
        if (!Held || fired || now - downAt < HoldSeconds) return Result.None;
        fired = true;
        return Result.Hold;
    }
    public Result Up(bool inside)
    {
        bool tap = Held && !fired && inside;
        downAt = -1f; fired = false;
        return tap ? Result.Tap : Result.None;
    }
    public void Cancel() { downAt = -1f; fired = false; }
}

/// <summary>Two fingers: zoom factor and move of the middle point since the last frame.</summary>
public class PinchZoom
{
    private float dist; private Vector2 mid; private bool on;
    public bool Active => on;
    public void End() => on = false;
    public void Step(Vector2 a, Vector2 b, out float zoom, out Vector2 pan)
    {
        float dx = a.x - b.x, dy = a.y - b.y, d = Mathf.Max(1f, Mathf.Sqrt(dx * dx + dy * dy));
        var m = new Vector2((a.x + b.x) * 0.5f, (a.y + b.y) * 0.5f);
        zoom = on ? Mathf.Clamp(d / dist, 0.5f, 2f) : 1f;
        pan = on ? new Vector2(m.x - mid.x, m.y - mid.y) : Vector2.zero;
        dist = d; mid = m; on = true;
    }
}

/// <summary>Steering: slider (drag from where the thumb lands), buttons (ramped) or tilting the phone. Always eased back to straight.</summary>
public class TouchSteer
{
    public const float TiltFull = 0.42f, TiltDead = 0.04f, Rate = 4.5f, Back = 7f;
    public float Value { get; private set; }
    public void Reset() => Value = 0f;

    /// <summary>Finger offset / half width: fine around the middle, full lock at the edge.</summary>
    public static float Slider(float dx, float half)
    {
        float t = Mathf.Clamp(dx / Mathf.Max(1f, half), -1f, 1f), a = Mathf.Abs(t);
        return Mathf.Sign(t) * (0.45f * a + 0.55f * a * a);
    }

    /// <summary>Sideways gravity (-1..1 g) while the phone is held like a steering wheel.</summary>
    public static float Tilt(float gx)
    {
        float a = Mathf.Abs(gx);
        return a <= TiltDead ? 0f : Mathf.Sign(gx) * Mathf.Clamp01((a - TiltDead) / (TiltFull - TiltDead));
    }

    public float Step(float target, float dt, bool direct)
    {
        float rate = target == 0f || Mathf.Sign(target) != Mathf.Sign(Value) ? Back : direct ? 12f : Rate;
        Value = Mathf.MoveTowards(Value, target, rate * dt);
        return Value;
    }
}

/// <summary>A panel bigger than the phone's screen: readable size first, one finger moves it, two fingers zoom.</summary>
public class PanelReader
{
    public float Zoom { get; private set; } = 1f;
    public Vector2 Offset { get; private set; }
    public float Fit { get; private set; } = 1f;
    private Vector2 panel, view;
    public bool Bigger => panel.x * Zoom > view.x + 1f || panel.y * Zoom > view.y + 1f;

    /// <summary>panel and view in the same unit; starts at size 1 on the first words (top, on the reading side).</summary>
    public void Open(Vector2 panel, Vector2 view, bool rtl)
    {
        this.panel = panel; this.view = view;
        Fit = Mathf.Min(1f, Mathf.Min(view.x / Mathf.Max(1f, panel.x), view.y / Mathf.Max(1f, panel.y)));
        Zoom = 1f;
        Offset = new Vector2(rtl ? -1e6f : 1e6f, -1e6f);
        Clamp();
    }
    /// <summary>The page changed its height: keep the place.</summary>
    public void Resize(Vector2 panel) { if (panel.x == this.panel.x && panel.y == this.panel.y) return; this.panel = panel; Fit = Mathf.Min(1f, Mathf.Min(view.x / Mathf.Max(1f, panel.x), view.y / Mathf.Max(1f, panel.y))); Zoom = Mathf.Clamp(Zoom, Fit, 1.5f); Clamp(); }
    public void Pan(Vector2 d) { Offset = new Vector2(Offset.x + d.x, Offset.y + d.y); Clamp(); }
    public void Pinch(float k) { Zoom = Mathf.Clamp(Zoom * k, Fit, 1.5f); Clamp(); }
    private void Clamp()
    {
        float mx = Mathf.Max(0f, (panel.x * Zoom - view.x) * 0.5f), my = Mathf.Max(0f, (panel.y * Zoom - view.y) * 0.5f);
        Offset = new Vector2(Mathf.Clamp(Offset.x, -mx, mx), Mathf.Clamp(Offset.y, -my, my));
    }
}

public enum FingerPhase { Down, Move, Up }
public struct Finger { public int id; public Vector2 pos; public FingerPhase phase; public Finger(int id, Vector2 pos, FingerPhase phase) { this.id = id; this.pos = pos; this.phase = phase; } }

/// <summary>
/// Gives every finger one job from the moment it lands until it lifts (stick, look, a button, steering, panel), so two
/// thumbs never disturb each other, and turns that into move / look / pedals and button events.
/// </summary>
public class TouchCore
{
    public enum Event { Down, Tap, Hold, Up }
    private enum Job { Idle, Stick, Look, Button, Steer, Drag }
    private class Track { public int id; public Job job; public TouchButton button; public Vector2 start, last; public bool moved; }

    public TouchLayout Layout;
    /// <summary>Has this button a separate long press now? (false: the press acts at once)</summary>
    public System.Func<TouchButton, bool> HasHold = b => false;
    public System.Action<TouchButton, Event> OnButton;
    /// <summary>A tap that hit no button (map, title screen, cutscene).</summary>
    public System.Action<Vector2> OnTap;

    public readonly FloatingStick Stick = new FloatingStick();
    public Vector2 LookPixels { get; private set; }     // this frame
    public Vector2 DragPixels { get; private set; }     // one finger over a panel or map, this frame
    public float Pinch { get; private set; } = 1f;      // two fingers, this frame
    public float SteerTarget { get; private set; }
    public bool Steering { get; private set; }
    public float Gas { get; private set; }
    public float Reverse { get; private set; }
    /// <summary>The finger that just lifted had moved: a panel row under it must not count as clicked.</summary>
    public bool Swiped { get; private set; }
    public int Count => tracks.Count;

    private readonly List<Track> tracks = new List<Track>();
    private readonly Dictionary<TouchButton, HoldPress> presses = new Dictionary<TouchButton, HoldPress>();
    private readonly PinchZoom pinch = new PinchZoom();

    public HoldPress Press(TouchButton b) { HoldPress p; if (!presses.TryGetValue(b, out p)) presses[b] = p = new HoldPress(); return p; }
    public bool IsDown(TouchButton b) { for (int i = 0; i < tracks.Count; i++) if (tracks[i].job == Job.Button && tracks[i].button == b) return true; return false; }

    /// <summary>Let go of everything (screen changed, app in the background, a controller took over).</summary>
    public void Release()
    {
        for (int i = tracks.Count - 1; i >= 0; i--)
            if (tracks[i].job == Job.Button) { Press(tracks[i].button).Cancel(); Send(tracks[i].button, Event.Up); }
        foreach (var t in tracks) { t.job = Job.Idle; t.moved = true; }   // fingers still on the glass do nothing until they lift
        Stick.Up(); pinch.End();
        LookPixels = DragPixels = Vector2.zero; Pinch = 1f; Steering = false; SteerTarget = Gas = Reverse = 0f;
    }

    /// <summary>Forget fingers whose lift was never reported (focus lost).</summary>
    public void Forget() { Release(); tracks.Clear(); }

    private Track Find(int id) { for (int i = 0; i < tracks.Count; i++) if (tracks[i].id == id) return tracks[i]; return null; }
    private bool Busy(Job j) { for (int i = 0; i < tracks.Count; i++) if (tracks[i].job == j) return true; return false; }
    private void Send(TouchButton b, Event e) { if (OnButton != null) OnButton(b, e); }

    public void Process(List<Finger> fingers, float now)
    {
        LookPixels = DragPixels = Vector2.zero; Pinch = 1f;
        if (Layout == null) return;
        Stick.radius = Layout.Dp(56f);
        float slop = Layout.Dp(10f);
        for (int i = 0; i < fingers.Count; i++)
        {
            var f = fingers[i];
            var t = Find(f.id);
            if (f.phase == FingerPhase.Down)
            {
                if (t != null) { Lift(t, f.pos); tracks.Remove(t); }
                t = new Track { id = f.id, start = f.pos, last = f.pos };
                tracks.Add(t);
                Swiped = false;
                Begin(t, now);
                continue;
            }
            if (t == null) continue;
            float mx = f.pos.x - t.start.x, my = f.pos.y - t.start.y;
            if (!t.moved && mx * mx + my * my > slop * slop) t.moved = true;
            var d = new Vector2(f.pos.x - t.last.x, f.pos.y - t.last.y);
            if (t.job == Job.Stick) Stick.Move(f.pos);
            else if (t.job == Job.Look) LookPixels = new Vector2(LookPixels.x + d.x, LookPixels.y + d.y);
            else if (t.job == Job.Drag) DragPixels = new Vector2(DragPixels.x + d.x, DragPixels.y + d.y);
            t.last = f.pos;
            if (f.phase == FingerPhase.Up) { Lift(t, f.pos); tracks.Remove(t); }
        }
        Track a = null, b = null;
        for (int i = 0; i < tracks.Count; i++) if (tracks[i].job == Job.Drag) { if (a == null) a = tracks[i]; else if (b == null) b = tracks[i]; }
        if (b != null)
        {
            float z; Vector2 pan;
            pinch.Step(a.last, b.last, out z, out pan);
            Pinch = z; DragPixels = pan; a.moved = b.moved = true;
        }
        else pinch.End();
        Gas = Reverse = 0f; Steering = false; SteerTarget = 0f;
        for (int i = 0; i < tracks.Count; i++)
        {
            var t = tracks[i];
            if (t.job == Job.Steer) { Steering = true; SteerTarget = TouchSteer.Slider(t.last.x - t.start.x, Layout.Dp(80f)); }
            if (t.job != Job.Button) continue;
            if (t.button == TouchButton.Gas) Gas = Pedal(t); else if (t.button == TouchButton.Reverse) Reverse = Pedal(t);
            else if (t.button == TouchButton.SteerLeft) { Steering = true; SteerTarget -= 1f; }
            else if (t.button == TouchButton.SteerRight) { Steering = true; SteerTarget += 1f; }
            if (HasHold(t.button) && Press(t.button).Tick(now) == HoldPress.Result.Hold) Send(t.button, Event.Hold);
        }
    }

    // A pedal gives more the higher the thumb is on it; the lower third already moves the car.
    private float Pedal(Track t)
    {
        TouchRect r; if (!Layout.TryGet(t.button, out r)) return 1f;
        return Mathf.Clamp(0.4f + 0.75f * (t.last.y - r.y) / Mathf.Max(1f, r.h), 0.4f, 1f);
    }

    private void Begin(Track t, float now)
    {
        TouchButton b;
        if (Layout.Hit(t.start, out b))
        {
            t.job = Job.Button; t.button = b;
            Press(b).Down(now);
            Send(b, Event.Down);
            return;
        }
        if (Layout.HasStick && Layout.StickZone.Contains(t.start) && !Busy(Job.Stick)) { t.job = Job.Stick; Stick.Down(t.start); }
        else if (Layout.HasSlider && Layout.SteerZone.Contains(t.start) && !Busy(Job.Steer)) t.job = Job.Steer;
        else if (Layout.HasLook) t.job = Job.Look;
        else if (Layout.HasDrag) t.job = Job.Drag;
    }

    private void Lift(Track t, Vector2 p)
    {
        if (t.job == Job.Stick) Stick.Up();
        else if (t.job == Job.Button)
        {
            TouchRect r;
            bool inside = Layout.TryGet(t.button, out r) && r.Grow(Layout.Dp(14f)).Contains(p);
            if (Press(t.button).Up(inside) == HoldPress.Result.Tap) Send(t.button, Event.Tap);
            Send(t.button, Event.Up);
        }
        else
        {
            Swiped = t.moved;
            if (!t.moved && t.job != Job.Look && OnTap != null) OnTap(p);
        }
    }
}
